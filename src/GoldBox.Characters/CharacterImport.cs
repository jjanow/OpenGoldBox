using System.Text.Json;
using System.Text.Json.Nodes;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Characters;

/// <summary>The codecs the manager knows, by format id.</summary>
public static class CharacterFormats
{
    public static IReadOnlyList<ICharacterCodec> All { get; } =
        [new PorCharacterCodec(), new PorAmigaCharacterCodec(), new CotabCharacterCodec(), new GtsfCharacterCodec(), new SotsbCharacterCodec(),
         new PodCharacterCodec(), new CokCharacterCodec(), new DkkCharacterCodec(), new DqkCharacterCodec()];

    public static ICharacterCodec Get(string format) =>
        All.FirstOrDefault(c => c.Format == format) ?? throw new FormatException(
            $"unknown character format '{format}' (known: {string.Join(", ", All.Select(c => c.Format))})");

    /// <summary>The codec whose creature record is <paramref name="length"/> bytes, or null.</summary>
    public static ICharacterCodec? ByRecordSize(int length) => length switch
    {
        PorCharacterCodec.RecordSize => Get(PorCharacterCodec.FormatId),
        CotabCharacterCodec.RecordSize => Get(CotabCharacterCodec.FormatId),
        PorAmigaCharacterCodec.RecordSize => Get(PorAmigaCharacterCodec.FormatId),
        SotsbCharacterCodec.RecordSize => Get(SotsbCharacterCodec.FormatId),
        PodCharacterCodec.RecordSize => Get(PodCharacterCodec.FormatId),
        CokCharacterCodec.RecordSize => Get(CokCharacterCodec.FormatId),
        DkkCharacterCodec.RecordSize => Get(DkkCharacterCodec.FormatId),
        DqkCharacterCodec.RecordSize => Get(DqkCharacterCodec.FormatId),
        _ => null,
    };
}

/// <summary>
/// Reads characters from any file the manager accepts (docs/character-format.md "Import"): a canonical character or
/// party file, a game's character record (PoR <c>.SAV</c> / <c>.CHA</c> with its <c>.ITM</c> / <c>.SPC</c>; Curse
/// <c>.SAV</c> / <c>.GUY</c> with <c>.SWG</c> / <c>.FX</c>; PoR Amiga <c>.sav</c> / <c>.cha</c> with <c>.itm</c> /
/// <c>.spc</c>; Champions of Krynn <c>.SAV</c> / <c>.WHO</c> with <c>.STF</c> / <c>.SFX</c>; Death Knights <c>.GAM</c> /
/// <c>.PC</c> with <c>.WIZ</c> / <c>.JNK</c> / <c>.EFF</c>), a whole original save game of any of them (<c>SAVGAMx.DAT</c>:
/// its party; The Dark Queen of Krynn's <c>SAVGAMx.QSV</c> holds its party itself), the Client's engine saves and party-menu roster files.
/// </summary>
public static class CharacterImport
{
    /// <summary>
    /// The character files of a game's folder, in name order: the save games (<c>SAVGAMx.DAT</c>), their members
    /// (<c>CHRDATxn.SAV</c>), the roster files of PoR (<c>NAME.CHA</c>), Curse
    /// (<c>NAME.GUY</c>), Silver Blades and Champions of Krynn (<c>NAME.WHO</c>, told apart by size), any case; PoR Amiga's
    /// (the same names in lower case) are told from DOS's by their size when read.
    /// </summary>
    public static List<string> GameFolderFiles(string dir) =>
    [
        .. Directory.EnumerateFiles(dir)
            .Where(f => Path.GetFileName(f).ToUpperInvariant() is var n
                        && (n.StartsWith("SAVGAM", StringComparison.Ordinal) && n.EndsWith(".DAT", StringComparison.Ordinal)
                            || n.StartsWith("CHRDAT", StringComparison.Ordinal) && n.EndsWith(".GAM", StringComparison.Ordinal)
                            || n.StartsWith("CHRDAT", StringComparison.Ordinal) && n.EndsWith(".SAV", StringComparison.Ordinal)
                            || n.StartsWith("SAVGAM", StringComparison.Ordinal) && (n.EndsWith(".PTY", StringComparison.Ordinal) || n.EndsWith(".QSV", StringComparison.Ordinal))
                            || n.EndsWith(".PC", StringComparison.Ordinal) || n.EndsWith(".WHO", StringComparison.Ordinal)
                            || n.EndsWith(".CHA", StringComparison.Ordinal) || n.EndsWith(".GUY", StringComparison.Ordinal)))
            .Order(StringComparer.OrdinalIgnoreCase),
    ];

    /// <summary>Every character <see cref="GameFolderFiles"/> holds, with the file it came from; a file the manager
    /// cannot read (another game's, damaged) is left out.</summary>
    public static List<(string File, CharacterDocument Character)> ReadGameFolder(string dir)
    {
        var list = new List<(string, CharacterDocument)>();
        foreach (var f in GameFolderFiles(dir))
        {
            try
            {
                list.AddRange(Read(f).Select(c => (f, c)));
            }
            catch (Exception e) when (e is FormatException or IOException or ArgumentException or UnauthorizedAccessException)
            {
            }
        }
        return list;
    }

    /// <summary>
    /// Whether a character or save file of Curse's sizes is Gateway to the Savage Frontier's: it lies in Gateway's game folder,
    /// beside a <c>VAULT.x</c> (a Gateway save's third file), or in the Client's Gateway saves (<c>gtsf/characters</c>).
    /// </summary>
    public static bool IsGatewayFile(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir is null || !Directory.Exists(dir))
            return false;
        if (string.Equals(Path.GetFileName(dir), "characters", StringComparison.OrdinalIgnoreCase)
            && string.Equals(Path.GetFileName(Path.GetDirectoryName(dir)), GoldBox.Data.Games.GameProfiles.Gtsf.Id, StringComparison.OrdinalIgnoreCase))
            return true;
        return GoldBox.Data.Games.GameDetector.Detect(dir).Game == GoldBox.Data.Games.GameProfiles.Gtsf
            || Directory.EnumerateFiles(dir).Any(f => Path.GetFileName(f) is { Length: 7 } n && n.StartsWith("VAULT.", StringComparison.OrdinalIgnoreCase));
    }

    private static string CurseOrGateway(string path) =>
        IsGatewayFile(path) ? GtsfCharacterCodec.FormatId : CotabCharacterCodec.FormatId;

    public static List<CharacterDocument> Read(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"{path}: no such file");
        var name = Path.GetFileName(path);
        if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return ReadJson(path);
        long size = new FileInfo(path).Length;
        if (size == PorSaveGame.Size && name.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase))
            return [.. PorCharacterFiles.ReadSaveGameParty(path).Select(n => Decode(PorCharacterCodec.FormatId, n))];
        if (size == CotabCharacterFiles.SaveGameSize && name.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase))
            return [.. CotabCharacterFiles.ReadSaveGameParty(path).Select(n => Decode(CurseOrGateway(path), n))];
        if (size == PorAmigaCharacterFiles.SaveGameSize && name.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase))
            return [.. PorAmigaCharacterFiles.ReadSaveGameParty(path).Select(n => Decode(PorAmigaCharacterCodec.FormatId, n))];
        if (size == GoldBox.Data.Module.Pod.PodSaveGame.Size && name.EndsWith(".PTY", StringComparison.OrdinalIgnoreCase))
            return [.. PodCharacterFiles.ReadSaveGameParty(path).Select(n => Decode(PodCharacterCodec.FormatId, n))];
        if (size == GoldBox.Data.Module.Dkk.DkkSaveGame.Size && name.EndsWith(".PTY", StringComparison.OrdinalIgnoreCase))
            return [.. DkkCharacterFiles.ReadSaveGameParty(path).Select(n => Decode(DkkCharacterCodec.FormatId, n))];
        if (name.EndsWith(".QSV", StringComparison.OrdinalIgnoreCase))
            return [.. DqkCharacterFiles.ReadSaveGameParty(path).Select(n => Decode(DqkCharacterCodec.FormatId, n))];
        if (size == GoldBox.Core.Ecl.DkkRecord.CharacterSize) // on disk without its caster part
            return [Decode(DkkCharacterCodec.FormatId, DkkCharacterFiles.Read(path))];
        if (size == CokSaveGame.Size && name.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase))
            // Silver Blades' save has the same size: each member's record size names its game
            return [.. CokCharacterFiles.MemberFiles(path).SelectMany(Read)];
        if (CharacterFormats.ByRecordSize((int)size) is { Format: CokCharacterCodec.FormatId })
            return [Decode(CokCharacterCodec.FormatId, CokCharacterFiles.Read(path))];
        if (CharacterFormats.ByRecordSize((int)size) is { Format: SotsbCharacterCodec.FormatId })
        {
            var (who, stf, sfx) = PodCharacterFiles.ReadSotsbFiles(path);
            return [Decode(SotsbCharacterCodec.FormatId, new NativeCharacter(who,
                PodCharacterFiles.Split(stf, SotsbCharacterCodec.ItemSize), PodCharacterFiles.Split(sfx, PorCharacterCodec.EffectSize)))];
        }
        if (CharacterFormats.ByRecordSize((int)size) is { Format: PodCharacterCodec.FormatId })
            return [Decode(PodCharacterCodec.FormatId, PodCharacterFiles.Read(path))];
        if (CharacterFormats.ByRecordSize((int)size) is { Format: PorAmigaCharacterCodec.FormatId })
            return [Decode(PorAmigaCharacterCodec.FormatId, PorAmigaCharacterFiles.Read(path))];
        if (CharacterFormats.ByRecordSize((int)size) is { Format: PorCharacterCodec.FormatId })
            return [Decode(PorCharacterCodec.FormatId, PorCharacterFiles.Read(path))];
        if (CharacterFormats.ByRecordSize((int)size) is { Format: CotabCharacterCodec.FormatId })
            return [Decode(CurseOrGateway(path), CotabCharacterFiles.Read(path))];
        throw new FormatException($"{path}: not a character file the manager knows ({size} bytes)");
    }

    /// <summary>A member of an engine save or a file of the party menu's roster, of the game its record size names; hit
    /// points above 255 (<see cref="SavedCharacter.HitPoints"/>) come back whole.</summary>
    /// <param name="gateway">The save is Gateway's (its records have Curse's size).</param>
    public static CharacterDocument FromSaved(SavedCharacter m, bool gateway = false)
    {
        var codec = (gateway && m.Raw.Length == CotabCharacterCodec.RecordSize ? CharacterFormats.Get(GtsfCharacterCodec.FormatId)
                : CharacterFormats.ByRecordSize(m.Raw.Length))
            ?? throw new FormatException($"a {m.Raw.Length}-byte character record is of no game the manager knows");
        var c = codec.Decode(new NativeCharacter([.. m.Raw], [.. (m.Items ?? []).Select(i => i.Raw.ToArray())],
            [.. (m.Effects ?? []).Select(e => e.Raw.ToArray())]));
        return m.HitPoints is { } hp
            ? c with
            {
                HitPoints = new HitPoints
                {
                    Current = hp.Current, Max = hp.Max, Rolled = hp.Rolled, BeforeDrain = c.Drain is null ? hp.Drain : null,
                },
                Drain = c.Drain is { } d && hp.Drain is { } lost ? d with { HitPoints = lost } : c.Drain,
            } : c;
    }

    private static CharacterDocument Decode(string format, NativeCharacter n) => CharacterFormats.Get(format).Decode(n);

    private static List<CharacterDocument> ReadJson(string path)
    {
        var node = JsonNode.Parse(File.ReadAllText(path)) as JsonObject
            ?? throw new FormatException($"{path}: not a JSON object");
        var format = node["format"]?.GetValue<string>();
        if (format == CharacterDocument.CurrentFormat)
            return [CharacterLibrary.Read(path)];
        if (format == PartyDocument.CurrentFormat)
            return CharacterLibrary.ReadParty(path).Members;
        if (node.ContainsKey("party") && node.ContainsKey("module"))
        {
            var save = PorEngineSave.Read(path);
            bool gateway = save.Vm == GoldBox.Core.Ecl.Profiles.EclProfiles.Gtsf12Name;
            return [.. (save.Party ?? []).Select(m => FromSaved(m, gateway))];
        }
        if (node.ContainsKey("raw"))
            return [FromSaved(JsonSerializer.Deserialize<SavedCharacter>(node, ModuleJson.Options)!)];
        throw new FormatException($"{path}: not a character, party, engine save or roster file");
    }
}
