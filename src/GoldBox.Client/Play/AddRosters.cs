using GoldBox.Characters;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>A character held outside the running game: its name, the note Add shows beside it, and its own records.</summary>
public sealed record RosterCharacter(string Name, string Note, string Format, NativeCharacter Native,
    SavedHitPoints? WideHp = null, bool Moved = false);

/// <summary>
/// Where the hall's ADD FROM WHERE finds characters besides the game's own roster (<see cref="ShellAdd"/>): the Client's
/// rosters of the other games and the character manager's library. Read only: a character added stays where it was.
/// </summary>
public sealed record AddRosters
{
    /// <summary>Pool of Radiance's saves in the Client: its roster is <c>characters/</c> there.</summary>
    public string? PorSaves { get; init; }

    /// <summary>The <c>saves/</c> folders of the imported Pool of Radiance modules, newest first: the game folder's own
    /// saved games, which PoR's Load in the Client offers when the player's own save of that letter is absent
    /// (<c>ClientOptions.ResolveSave</c>); Add takes a slot from them the same way.</summary>
    public IReadOnlyList<string> PorModuleSaves { get; init; } = [];

    /// <summary>Curse's roster in the Client (<c>NAME.GUY</c>).</summary>
    public string? CotabRoster { get; init; }

    public CharacterLibrary? Library { get; init; }

    /// <summary>The icon pair bytes of the player's PoR Amiga program (its library characters' icon colours).</summary>
    public byte[]? AmigaIconPairs { get; init; }

    private const int PorNpc = 0x84;

    /// <summary>
    /// The NPC byte the list of a game's Add tests on a record of <paramref name="format"/> (0x80 and above: left out):
    /// Curse's scan <c>tpov_00a1:008b</c> (0xF7, Pool's 0x84), Silver Blades' <c>tpov_00f8:0016</c> (0xFF, Curse's), Pools of
    /// Darkness' <c>tpov_006e:0000</c> (0x147, Silver Blades'), Champions' <c>tpov_009e:0453</c>, Death Knights' <c>tpov_005a:0000</c> (0x3E, and 0xE7 for Champions'); the programs' wrong bytes
    /// are fixed (docs/re/original-bugs.md).
    /// </summary>
    private static int? NpcByte(string format) => format switch
    {
        PorCharacterCodec.FormatId => PorNpc,
        CotabCharacterCodec.FormatId or GtsfCharacterCodec.FormatId => SotsbAddSources.NpcByte(SotsbAddSources.Mode.Curse),
        SotsbCharacterCodec.FormatId => SotsbAddSources.NpcByte(SotsbAddSources.Mode.Secret),
        PodCharacterCodec.FormatId => 0x147,
        CokCharacterCodec.FormatId => CokStartMenu.RosterNpcByte(),
        DkkCharacterCodec.FormatId => GoldBox.Data.Module.Dkk.DkkSaveGame.NpcByte,
        _ => null,
    };

    /// <summary>
    /// Pool of Radiance's characters in the Client: the roster's, then each save's party with its slot (Curse's own Add
    /// lists Pool's roster files and then its saved games' members the same way). NPCs and names in the party are left out.
    /// </summary>
    public List<RosterCharacter> Pool(IEnumerable<string> partyNames)
    {
        var list = new List<RosterCharacter>();
        if ((PorSaves is null || !Directory.Exists(PorSaves)) && PorModuleSaves.Count == 0)
            return list;
        var party = partyNames.ToHashSet(StringComparer.Ordinal);
        void Take(NativeCharacter n, string note)
        {
            var name = PorCharacterFiles.ToEcl(n).Name;
            if (n.Record.Length == PorCharacterCodec.RecordSize && n.Record[PorNpc] < 0x80 && !party.Contains(name))
                list.Add(new RosterCharacter(name, note, PorCharacterCodec.FormatId, n));
        }
        if (PorSaves is not null && Directory.Exists(PorSaves))
        {
            var roster = new PorRoster(Path.Combine(PorSaves, "characters"));
            foreach (var name in roster.Entries(null))
                if (Read(roster.Folder, () => PorCharacterFiles.ReadEngineRoster(roster.Folder, name)) is { } n)
                    Take(n, "");
        }
        for (char slot = 'A'; slot <= 'J'; slot++)
        {
            var folders = PorSaves is null ? PorModuleSaves : [PorSaves, .. PorModuleSaves];
            if (folders.Select(d => Path.Combine(d, PorEngineSave.FileName(slot))).FirstOrDefault(File.Exists) is { } f)
                foreach (var n in Read(f, () => PorCharacterFiles.ReadEngineSaveParty(f)) ?? [])
                    Take(n, "from saved game " + slot);
        }
        return list;
    }

    /// <summary>
    /// The character manager's characters a game takes: its own (<paramref name="own"/>) and those its program imports
    /// (<paramref name="imports"/>, the game before it; null: none), as that game's records. PoR also takes the manager's
    /// Amiga characters and those built there, as the manager's own page does. NPCs are left out as the program's own list
    /// leaves them out (<see cref="NpcByte"/>); PoR's Add (0x1C9EC) shows its list file's names and tests no NPC byte.
    /// </summary>
    public List<RosterCharacter> Manager(string own, string? imports, string importsFrom, IEnumerable<string> partyNames)
    {
        var list = new List<RosterCharacter>();
        if (Library is null)
            return list;
        var party = partyNames.ToHashSet(StringComparer.Ordinal);
        bool por = own == PorCharacterCodec.FormatId;
        var context = new TransferContext { AmigaIconPairs = AmigaIconPairs };
        foreach (var c in Read(Library.Folder, () => Library.List().ToList()) ?? [])
        {
            var from = c.Native?.Format;
            string? format = from == own || por && from is null or PorAmigaCharacterCodec.FormatId ? own : from is not null && from == imports ? imports : null;
            if (format is null || party.Contains(c.Name) || Read(c.Name, () => context.Codec(format).Encode(c)) is not { } n)
                continue;
            if (!por && NpcByte(format) is { } npc && n.Record[npc] >= 0x80)
                continue;
            list.Add(new RosterCharacter(c.Name, format == own ? "" : importsFrom, format, n,
                CharacterExport.WideHp(c), // the record holds 255
                c.History.LastOrDefault(h => h.Event is "import" or "transfer" or "created")?.Event == "transfer"));
        }
        return list;
    }

    /// <summary>
    /// The <c>saves/</c> folders of the modules below <paramref name="cacheRoot"/> (the Client's module cache) whose
    /// manifest names <paramref name="game"/>, the most recently written first. Unreadable manifests are skipped.
    /// </summary>
    public static IReadOnlyList<string> ModuleSaves(string cacheRoot, string game)
    {
        if (!Directory.Exists(cacheRoot))
            return [];
        return [.. Directory.EnumerateDirectories(cacheRoot)
            .Where(d => Directory.Exists(Path.Combine(d, "saves"))
                        && Read(d, () => ModuleManifest.Load(d)) is { } m && m.Game == game)
            .OrderByDescending(d => Directory.GetLastWriteTimeUtc(Path.Combine(d, "saves")))
            .Select(d => Path.Combine(d, "saves"))];
    }

    /// <summary>A damaged file is reported and left out, the rest of the list stands.</summary>
    private static T? Read<T>(string what, Func<T?> read) where T : class
    {
        try
        {
            return read();
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or ArgumentException
                                      or System.Text.Json.JsonException)
        {
            Console.Error.WriteLine($"add: {what}: {e.Message}");
            return null;
        }
    }
}
