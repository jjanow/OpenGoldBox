using GoldBox.Data.Por;

namespace GoldBox.Characters;

/// <summary>One kind of file a game keeps a character in: a save game's member or the party menu's roster file.</summary>
/// <param name="Id"><c>save</c> or <c>roster</c> (the tool's <c>--roster</c>).</param>
/// <param name="Label">What the Client's export page shows.</param>
/// <param name="RecordExtension">The record file's extension (<c>SAV</c>, <c>CHA</c>, <c>GUY</c>).</param>
/// <param name="Hint">What the player still has to do for the game to list the character, or null.</param>
/// <param name="ListFile">The list file the game's Add reads (PoR's <c>CHARLIST.TXT</c>), which the export adds the
/// character's name to; null when the game has none.</param>
/// <param name="ListLineEnd">How the game ends a line of its list file (DOS CR LF, the Amiga LF).</param>
/// <param name="StemOf">The file stem the game itself gives this record (the Amiga's roster: its stored name), or null
/// for the target's default.</param>
/// <param name="ListEntry">The list line the game writes for this record (the Amiga: its stored name), or null for the
/// character's name.</param>
public sealed record ExportKind(string Id, string Label, string RecordExtension, Func<CharacterDocument, string>? Hint = null,
    string? ListFile = null, string ListLineEnd = "\r\n", Func<NativeCharacter, string>? StemOf = null,
    Func<NativeCharacter, string>? ListEntry = null)
{
    public const string Save = "save", Roster = "roster";
}

/// <summary>
/// A game whose own character files the manager writes (docs/character-format.md section 4 "Export"): its format id, the
/// kinds of file, the default file stem and the extensions of the item and effect files beside the record.
/// </summary>
/// <param name="CasterExtension">Death Knights' fourth file, the record's caster part (<c>WIZ</c>); null: the record is one file.</param>
/// <param name="SaveFileExtension">The extension of the game's <c>SAVGAMx</c> file.</param>
public sealed record ExportTarget(string Format, string Label, IReadOnlyList<ExportKind> Kinds,
    Func<CharacterDocument, string> DefaultStem, string ItemExtension, string EffectExtension,
    string? CasterExtension = null, string SaveFileExtension = "DAT")
{
    public ExportKind Kind(string id) =>
        Kinds.FirstOrDefault(k => k.Id == id) ?? throw new ArgumentException($"{Format} has no '{id}' files");

    /// <summary>The files of a character: the record, then the item and effect files when not empty (the games write
    /// no empty file; an empty item file would load one stale record).</summary>
    public List<(string Name, byte[] Bytes)> Files(NativeCharacter n, string stem, ExportKind kind)
    {
        var files = new List<(string, byte[])>();
        if (CasterExtension is null)
            files.Add(($"{stem}.{kind.RecordExtension}", n.Record));
        else
        {
            var (record, caster) = GoldBox.Core.Ecl.DkkRecord.Split(n.Record);
            files.Add(($"{stem}.{kind.RecordExtension}", record));
            if (caster is not null)
                files.Add(($"{stem}.{CasterExtension}", caster));
        }
        if (n.Items.Count > 0)
            files.Add(($"{stem}.{ItemExtension}", [.. n.Items.SelectMany(x => x)]));
        byte[] effects = [.. n.Effects.SelectMany(x => x)];
        if (Format == PorCharacterCodec.FormatId)
            effects = GoldBox.Core.Game.PorKnights.ForDos(effects);
        if (effects.Length > 0)
            files.Add(($"{stem}.{EffectExtension}", effects));
        return files;
    }

    /// <summary>The side files a record of this stem may have (any of them is read with the record).</summary>
    public IEnumerable<string> SideFiles(string stem) =>
        new[] { CasterExtension, ItemExtension, EffectExtension }.OfType<string>().Select(e => $"{stem}.{e}");
}

/// <summary>One file an export writes: its name, bytes and the file of that name (any case) already there, or null.</summary>
public sealed record ExportFile(string Name, byte[] Bytes, string? Existing);

/// <summary>What an export would do: the files written and, of the same stem, the item / effect files that are there
/// but would not be written (a character now without items or effects): left beside the new record they would be read
/// with it, so an overwrite removes them. <see cref="ListName"/>: the name the kind's list file gets (null when the
/// kind has no list file or the name is listed already). <see cref="Character"/> is null for a plan made from a
/// record (<see cref="CharacterExport.PlanNative"/>).</summary>
public sealed record ExportPlan(CharacterDocument? Character, ExportTarget Target, ExportKind Kind, string Folder,
    IReadOnlyList<ExportFile> Files, IReadOnlyList<string> Stale, string? ListName = null)
{
    /// <summary>The files already there that an export would replace or remove.</summary>
    public IEnumerable<string> Existing => Files.Where(f => f.Existing is not null).Select(f => f.Existing!).Concat(Stale);

    public bool Overwrites => Existing.Any();

    /// <summary>The export report's lines for values the format cannot hold (HP above 255 written as 255,
    /// <see cref="CharacterExport.HpCuts"/>); empty when nothing was cut.</summary>
    public IReadOnlyList<string> Cuts { get; init; } = [];
}

/// <summary>
/// Export to the DOS games' own character files (docs/character-format.md section 4), shared by <c>goldbox-chars export</c>
/// and the Client's character manager, so both write the same bytes. <see cref="Plan"/> encodes the character and finds
/// what is in the folder; <see cref="Write"/> writes, refusing to replace a file unless told to.
/// </summary>
public static class CharacterExport
{
    /// <summary>
    /// The games exported to, in the Client's order. Hillsfar comes here once its codec exists (an entry per game: its
    /// format id, its file kinds and extensions, its stem rule).
    /// </summary>
    public static IReadOnlyList<ExportTarget> Targets { get; } =
    [
        new(PorCharacterCodec.FormatId, "POOL OF RADIANCE (DOS)",
        [
            new(ExportKind.Roster, "PARTY MENU ROSTER (NAME.CHA)", "CHA", ListFile: PorListFile),
            new(ExportKind.Save, "SAVE GAME MEMBER (NAME.SAV)", "SAV", SaveHint),
        ], c => PorRoster.DosStem(c.Name), "ITM", "SPC"),
        new(CotabCharacterCodec.FormatId, "CURSE OF THE AZURE BONDS (DOS)",
        [
            new(ExportKind.Roster, "ROSTER (NAME.GUY)", "GUY",
                _ => "Curse's Add lists every .GUY file in its save folder"),
            new(ExportKind.Save, "SAVE GAME MEMBER (NAME.SAV)", "SAV", SaveHint),
        ], c => CotabCharacterFiles.Stem(c.Name), "SWG", "FX"),
        new(GtsfCharacterCodec.FormatId, "GATEWAY TO THE SAVAGE FRONTIER (DOS)",
        [
            new(ExportKind.Roster, "ROSTER (NAME.GUY)", "GUY",
                _ => "Gateway's Add lists every .GUY file in its save folder"),
            new(ExportKind.Save, "SAVE GAME MEMBER (NAME.SAV)", "SAV", SaveHint),
        ], c => CotabCharacterFiles.Stem(c.Name), "SWG", "FX"),
        new(PorAmigaCharacterCodec.FormatId, "POOL OF RADIANCE (AMIGA)",
        [
            // the roster save (hunk 16 +0x49C): poolsave:<stored name>.cha, the name added to charlist.txt ("%s\n")
            new(ExportKind.Roster, "PARTY MENU ROSTER (NAME.cha)", "cha", ListFile: AmigaListFile, ListLineEnd: "\n",
                StemOf: PorAmigaCharacterFiles.RosterStem, ListEntry: PorAmigaCharacterFiles.RosterStem,
                Hint: _ => "copy the files onto the save disk (poolsave:)"),
            new(ExportKind.Save, "SAVE GAME MEMBER (NAME.sav)", "sav", SaveHint),
        ], c => PorRoster.DosStem(c.Name), "itm", "spc"),
        new(CokCharacterCodec.FormatId, "CHAMPIONS OF KRYNN (DOS)",
        [
            // the writer tpov_009e:0bed with an empty stem; Add's list tpov_009e:0453 scans *.who
            new(ExportKind.Roster, "ROSTER (NAME.WHO)", "WHO",
                _ => "Champions' Add lists every .WHO file in its save folder"),
            new(ExportKind.Save, "SAVE GAME MEMBER (NAME.SAV)", "SAV", SaveHint),
        ], c => CotabCharacterFiles.Stem(c.Name), "STF", "SFX"),
        new(SotsbCharacterCodec.FormatId, "SECRET OF THE SILVER BLADES (DOS)",
        [
            // the writer tpov_00f8:0da0 with an empty stem (:0c24); Add's list scans *.who (CS:0390)
            new(ExportKind.Roster, "ROSTER (NAME.WHO)", "WHO",
                _ => "Silver Blades' Add lists every .WHO file in its save folder"),
            new(ExportKind.Save, "SAVE GAME MEMBER (NAME.SAV)", "SAV", SaveHint),
        ], c => CotabCharacterFiles.Stem(c.Name), "STF", "SFX"),
        new(PodCharacterCodec.FormatId, "POOLS OF DARKNESS (DOS)",
        [
            // the writer tpov_006e:0ad8 with an empty stem (CS:0A8F); Add's list tpov_006e:0000 scans *.pc
            new(ExportKind.Roster, "ROSTER (NAME.PC)", "PC",
                _ => "Pools of Darkness' Add lists every .PC file in its save folder"),
            new(ExportKind.Save, "SAVE GAME MEMBER (NAME.SAV)", "SAV", SaveHint),
        ], c => CotabCharacterFiles.Stem(c.Name), "THG", "EFX", SaveFileExtension: "PTY"),
        new(DkkCharacterCodec.FormatId, "DEATH KNIGHTS OF KRYNN (DOS)",
        [
            // the writer tpov_005a:0abc with an empty stem; Add's list :0342 scans *.pc
            new(ExportKind.Roster, "ROSTER (NAME.PC)", "PC",
                _ => "Death Knights' Add lists every .PC file in its save folder"),
            new(ExportKind.Save, "SAVE GAME MEMBER (NAME.GAM)", "GAM", _ => SaveHintOf("GAM")),
        ], c => CotabCharacterFiles.Stem(c.Name), "JNK", "EFF", "WIZ", "PTY"),
    ];

    /// <summary>The Amiga's party-menu list on the save disk (hunk 16 +0x0 reads it, +0x136 writes it).</summary>
    public const string AmigaListFile = "charlist.txt";

    /// <summary>PoR's party-menu list (LoadCharlist 0x1DFF6 reads it, SaveChar 0x1E684 appends to it).</summary>
    public const string PorListFile = "CHARLIST.TXT";

    /// <summary>A save game loads its members by the file names it stores (CHRDATxn): a member file under another
    /// name is read only once renamed to one of them (the tool's <c>--stem</c>).</summary>
    private static string SaveHint(CharacterDocument c) => SaveHintOf("SAV");

    private static string SaveHintOf(string extension) =>
        $"a save game reads a member only under the name it stores (CHRDATxn.{extension}): rename the files to replace one";

    public static ExportTarget Target(string format) =>
        Targets.FirstOrDefault(t => t.Format == format) ?? throw new FormatException(
            $"no export to '{format}' (known: {string.Join(", ", Targets.Select(t => t.Format))})");

    /// <summary>The message when a character is of another game than the target, or null when it can go.</summary>
    public static string? NeedsTransfer(CharacterDocument c, string format) =>
        c.Native is not { } n || n.Format == format ? null
        : Transfers.NoneBetween(n.Format, format) is { } none ? $"{c.Name} is a {n.Format} character: {none}"
        : $"{c.Name} is a {n.Format} character: transfer it to {format} first";

    /// <summary>Encodes <paramref name="c"/> as <paramref name="format"/>'s files of <paramref name="kind"/> for
    /// <paramref name="folder"/> (stem: the game's file name of the character unless given). Throws
    /// <see cref="FormatException"/> when the character is of another game.</summary>
    public static ExportPlan Plan(CharacterDocument c, string format, string kind, string folder, string? stem = null)
    {
        if (NeedsTransfer(c, format) is { } why)
            throw new FormatException(why);
        var target = Target(format);
        var native = CharacterFormats.Get(format).Encode(c);
        stem ??= target.Kind(kind).StemOf is { } of ? of(native) : target.DefaultStem(c);
        return PlanNative(native, format, kind, folder, stem, c.Name) with { Character = c, Cuts = HpCuts(c) };
    }

    /// <summary>The report lines for HP above 255, which every DOS format writes as 255 (one byte; wide HP,
    /// docs/re/wide-hp.md section 3 point 8, decided s220: written, never silent).</summary>
    public static List<string> HpCuts(CharacterDocument c) =>
        GoldBox.Data.Module.SavedHitPoints.Cuts(c.Name, c.HitPoints.Current, c.HitPoints.Max, c.HitPoints.Rolled, DrainOf(c));

    /// <summary>The character's HP values when one is above 255 (what its record cannot hold), else null.</summary>
    public static GoldBox.Data.Module.SavedHitPoints? WideHp(CharacterDocument c) =>
        GoldBox.Data.Module.SavedHitPoints.Wide(c.HitPoints.Current, c.HitPoints.Max, c.HitPoints.Rolled, DrainOf(c));

    /// <summary>The drain value of the record: HP lost to drains (PoR to CoK), or the maximum before one (PoD, DKK).</summary>
    private static int DrainOf(CharacterDocument c) => c.HitPoints.BeforeDrain ?? c.Drain?.HitPoints ?? 0;

    /// <summary>A plan for a game record as it is (no document; test fixtures, the codec's own output). The list name
    /// is <paramref name="name"/>, else the record's own.</summary>
    public static ExportPlan PlanNative(NativeCharacter native, string format, string kind, string folder, string stem,
        string? name = null)
    {
        var target = Target(format);
        var k = target.Kind(kind);
        var files = target.Files(native, stem, k)
            .Select(f => new ExportFile(f.Name, f.Bytes, PorCharacterFiles.Find(folder, f.Name)))
            .ToList();
        var stale = target.SideFiles(stem)
            .Where(s => !files.Any(f => string.Equals(f.Name, s, StringComparison.OrdinalIgnoreCase)))
            .Select(s => PorCharacterFiles.Find(folder, s))
            .OfType<string>()
            .ToList();
        string? listName = null;
        if (k.ListFile is { } list)
        {
            name = k.ListEntry is { } entry ? entry(native) : name ?? CharacterFormats.Get(format).Decode(native).Name;
            if (!Listed(folder, list, name))
                listName = name;
        }
        return new ExportPlan(null, target, k, folder, files, stale, listName);
    }

    /// <summary>The list file's lines (CR LF or LF ends, a DOS end-of-file mark ignored), empty when there is none.</summary>
    public static List<string> ListLines(string folder, string listFile) =>
        PorCharacterFiles.Find(folder, listFile) is { } path
            ? [.. System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(path)).TrimEnd('\x1A')
                .Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0)]
            : [];

    /// <summary>The name has a line of its own in the list file (whole line, as LoadCharlist compares).</summary>
    public static bool Listed(string folder, string listFile, string name) => ListLines(folder, listFile).Contains(name);

    /// <summary>
    /// Appends <paramref name="name"/> as a line of the list file, as SaveChar's write of the list ends it (the
    /// program's text-file line end, CR LF); the file is made when missing, its other lines are left as they are (a
    /// last line without its end gets one first). False when the name is listed already.
    /// </summary>
    public static bool AddToList(string folder, string listFile, string name, string lineEnd = "\r\n")
    {
        if (Listed(folder, listFile, name))
            return false;
        var path = PorCharacterFiles.Find(folder, listFile) ?? Path.Combine(folder, listFile);
        var old = File.Exists(path) ? File.ReadAllBytes(path) : [];
        int end = old.Length;
        while (end > 0 && old[end - 1] == 0x1A)
            end--;
        var bytes = new List<byte>(old[..end]);
        if (bytes.Count > 0 && bytes[^1] != (byte)'\n')
            bytes.AddRange(System.Text.Encoding.Latin1.GetBytes(lineEnd));
        bytes.AddRange(System.Text.Encoding.Latin1.GetBytes(name + lineEnd));
        File.WriteAllBytes(path, [.. bytes]);
        return true;
    }

    /// <summary>One member of a save game in a folder: the save's file, the member's file stem (<c>CHRDATxn</c>) and
    /// the name in its record (null when the record file is missing or unreadable).</summary>
    public sealed record SaveMember(string SaveFile, string Stem, string? Name);

    /// <summary>
    /// The members of the save games (<c>SAVGAMx.DAT</c>, Pools of Darkness' and Death Knights' <c>.PTY</c>, of <paramref name="format"/>'s size) in a folder, in file
    /// and party order, by the stems each save stores: the files a save-member export can replace.
    /// </summary>
    public static List<SaveMember> SaveMembers(string format, string folder)
    {
        var list = new List<SaveMember>();
        if (!Directory.Exists(folder))
            return list;
        var codec = CharacterFormats.Get(format);
        var target = Target(format);
        string recordExtension = "." + target.Kind(ExportKind.Save).RecordExtension;
        foreach (var f in Directory.EnumerateFiles(folder).Order(StringComparer.OrdinalIgnoreCase))
        {
            var n = Path.GetFileName(f).ToUpperInvariant();
            if (!n.StartsWith("SAVGAM", StringComparison.Ordinal) || !n.EndsWith("." + target.SaveFileExtension, StringComparison.Ordinal))
                continue;
            IEnumerable<string> stems;
            try
            {
                var b = File.ReadAllBytes(f);
                stems = format switch
                {
                    PorCharacterCodec.FormatId when b.Length == PorSaveGame.Size => [.. new PorSaveGame(b).PartyFileStems],
                    CotabCharacterCodec.FormatId or GtsfCharacterCodec.FormatId when b.Length == CotabCharacterFiles.SaveGameSize
                        && CharacterImport.IsGatewayFile(f) == (format == GtsfCharacterCodec.FormatId) => CotabCharacterFiles.PartyStems(b),
                    PorAmigaCharacterCodec.FormatId when b.Length == PorAmigaCharacterFiles.SaveGameSize => PorAmigaCharacterFiles.PartyStems(b),
                    CokCharacterCodec.FormatId when b.Length == GoldBox.Data.Module.Cok.CokSaveGame.Size =>
                        StemsOf(CokCharacterFiles.PartyStems(b), folder, CokCharacterCodec.RecordSize),
                    SotsbCharacterCodec.FormatId when b.Length == GoldBox.Data.Module.Sotsb.SotsbSaveGame.Size =>
                        StemsOf(new GoldBox.Data.Module.Sotsb.SotsbSaveGame(b).PartyFileStems, folder, SotsbCharacterCodec.RecordSize),
                    PodCharacterCodec.FormatId when b.Length == GoldBox.Data.Module.Pod.PodSaveGame.Size =>
                        new GoldBox.Data.Module.Pod.PodSaveGame(b).PartyFileStems,
                    DkkCharacterCodec.FormatId when b.Length == GoldBox.Data.Module.Dkk.DkkSaveGame.Size =>
                        new GoldBox.Data.Module.Dkk.DkkSaveGame(b).PartyFileStems,
                    _ => [],
                };
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue;
            }
            foreach (var stem in stems)
            {
                string? name = null;
                try
                {
                    if (PorCharacterFiles.Find(folder, stem + recordExtension) is { } rec)
                        name = codec.Decode(format == DkkCharacterCodec.FormatId ? DkkCharacterFiles.Read(rec)
                            : new NativeCharacter(File.ReadAllBytes(rec), [], [])).Name;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException
                                              or ArgumentException or IndexOutOfRangeException)
                {
                }
                list.Add(new SaveMember(f, stem, name));
            }
        }
        return list;
    }

    /// <summary>The stems of a save game, none when a member's record is another game's: Silver Blades' and Champions of
    /// Krynn's save games have the same size, name slots and file names, so the record's size tells them apart.</summary>
    private static IEnumerable<string> StemsOf(IReadOnlyList<string> stems, string folder, int recordSize) =>
        stems.Any(s => PorCharacterFiles.Find(folder, s + ".SAV") is { } f && new FileInfo(f).Length != recordSize) ? [] : stems;

    /// <summary>
    /// Writes the plan's files (over a file of the same name in any case, so no second copy is made), adds the name to
    /// the kind's list file (<see cref="AddToList"/>; then the list file is among the names returned) and records the
    /// export in the library. Without <paramref name="overwrite"/> any file already there (or a stale side file) stops
    /// it before anything is written; with it the stale side files are removed. Returns the names written.
    /// </summary>
    public static List<string> Write(ExportPlan plan, bool overwrite, CharacterLibrary? library = null)
    {
        // looked up again: a file may have come since the plan
        var paths = plan.Files.Select(f => f.Existing ?? PorCharacterFiles.Find(plan.Folder, f.Name)).ToList();
        if (!overwrite && paths.OfType<string>().Concat(plan.Stale.Where(File.Exists)).FirstOrDefault() is { } there)
            throw new IOException($"{there} exists");
        Directory.CreateDirectory(plan.Folder);
        foreach (var s in plan.Stale.Where(File.Exists))
            File.Delete(s);
        for (int i = 0; i < plan.Files.Count; i++)
            File.WriteAllBytes(paths[i] ?? Path.Combine(plan.Folder, plan.Files[i].Name), plan.Files[i].Bytes);
        var written = plan.Files.Select(f => f.Name).ToList();
        if (plan is { ListName: { } name, Kind.ListFile: { } list } && AddToList(plan.Folder, list, name, plan.Kind.ListLineEnd))
            written.Add(list);
        if (plan.Character is { } c)
            library?.Put(c, "export", plan.Target.Format, string.Join(" ", written));
        return written;
    }
}
