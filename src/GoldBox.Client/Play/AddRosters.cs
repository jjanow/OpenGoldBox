using GoldBox.Characters;
using GoldBox.Core.Shell;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>A character held outside the running game: its name, the note Add shows beside it, and its own records.</summary>
public sealed record RosterCharacter(string Name, string Note, string Format, NativeCharacter Native);

/// <summary>
/// Where the hall's ADD FROM WHERE finds characters besides the game's own roster (<see cref="ShellAdd"/>): the Client's
/// rosters of the other games and the character manager's library. Read only: a character added stays where it was.
/// </summary>
public sealed record AddRosters
{
    /// <summary>Pool of Radiance's saves in the Client: its roster is <c>characters/</c> there.</summary>
    public string? PorSaves { get; init; }

    /// <summary>Curse's roster in the Client (<c>NAME.GUY</c>).</summary>
    public string? CotabRoster { get; init; }

    public CharacterLibrary? Library { get; init; }

    /// <summary>The icon pair bytes of the player's PoR Amiga program (its library characters' icon colours).</summary>
    public byte[]? AmigaIconPairs { get; init; }

    private const int PorNpc = 0x84;

    /// <summary>
    /// Pool of Radiance's characters in the Client: the roster's, then each save's party with its slot (Curse's own Add
    /// lists Pool's roster files and then its saved games' members the same way). NPCs and names in the party are left out.
    /// </summary>
    public List<RosterCharacter> Pool(IEnumerable<string> partyNames)
    {
        var list = new List<RosterCharacter>();
        if (PorSaves is null || !Directory.Exists(PorSaves))
            return list;
        var party = partyNames.ToHashSet(StringComparer.Ordinal);
        void Take(NativeCharacter n, string note)
        {
            var name = PorCharacterFiles.ToEcl(n).Name;
            if (n.Record.Length == PorCharacterCodec.RecordSize && n.Record[PorNpc] < 0x80 && !party.Contains(name))
                list.Add(new RosterCharacter(name, note, PorCharacterCodec.FormatId, n));
        }
        var roster = new PorRoster(Path.Combine(PorSaves, "characters"));
        foreach (var name in roster.Entries(null))
            if (Read(roster.Folder, () => PorCharacterFiles.ReadEngineRoster(roster.Folder, name)) is { } n)
                Take(n, "");
        for (char slot = 'A'; slot <= 'J'; slot++)
            if (Path.Combine(PorSaves, PorEngineSave.FileName(slot)) is var f && File.Exists(f))
                foreach (var n in Read(f, () => PorCharacterFiles.ReadEngineSaveParty(f)) ?? [])
                    Take(n, "from saved game " + slot);
        return list;
    }

    /// <summary>
    /// The character manager's characters a game takes: its own (<paramref name="own"/>) and those its program imports
    /// (<paramref name="imports"/>, the game before it; null: none), as that game's records. PoR also takes the manager's
    /// Amiga characters and those built there, as the manager's own page does.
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
            list.Add(new RosterCharacter(c.Name, format == own ? "" : importsFrom, format, n));
        }
        return list;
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
