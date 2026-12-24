using GoldBox.Data.Dax;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Por;

/// <summary>
/// The import passes every Gold Box DOS folder shares (docs/re/survey-cotab.md §8: the DAX container, the script and
/// map codecs and the item and effect records are PoR's): scripts, maps, the monster / item / effect / treasure
/// records and the DOS art, over the game's disks (<see cref="GameProfile.Disks"/>). Each game's importer
/// (<see cref="PorImporter"/>, <see cref="CotabImporter"/>) runs the passes it has and adds its own.
/// </summary>
internal sealed class DaxImport
{
    public DaxGameDirectory Game { get; }
    public string OutDir { get; }
    public PorImportReport Report { get; } = new();
    /// <summary>The files read (upper case), for the manifest's inputs.</summary>
    public SortedSet<string> Read { get; } = new(StringComparer.Ordinal);
    public Dictionary<int, int> ScriptDisk { get; } = [];
    public Dictionary<int, byte[]> ScriptBlocks { get; } = [];
    public Dictionary<int, int> MapDisk { get; } = [];

    private DaxImport(DaxGameDirectory game, string outDir)
    {
        Game = game;
        OutDir = outDir;
    }

    /// <summary>Starts an import into <paramref name="outDir"/>, which must not exist or be empty.</summary>
    public static DaxImport Begin(DaxGameDirectory game, string outDir)
    {
        if (Directory.Exists(outDir) && Directory.EnumerateFileSystemEntries(outDir).Any())
            throw new IOException($"{outDir} is not empty; the importer writes only into a new or empty folder");
        Directory.CreateDirectory(outDir);
        return new DaxImport(game, outDir);
    }

    /// <summary>
    /// Warns of each of <paramref name="names"/> (files every copy of the game has) that the folder lacks: without one the
    /// game runs up to the first area that needs it, so the import says so at once.
    /// </summary>
    public void Expect(IEnumerable<string> names)
    {
        foreach (var name in names)
            if (Game.Find(name) is null)
                Report.Warnings.Add($"{name} is missing: the parts of the game it holds cannot be played");
    }

    /// <summary>The names with each disk's digit in place of <c>#</c> (<c>ECL#.DAX</c>).</summary>
    public static IEnumerable<string> PerDisk(int first, int last, params string[] names) =>
        Enumerable.Range(first, last - first + 1).SelectMany(d => names.Select(n => n.Replace("#", d.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)));

    /// <summary>A DAX file of the folder, recorded as read.</summary>
    public DaxFile? Dax(string name)
    {
        var f = Game.Dax(name);
        if (f is not null)
            Read.Add(Path.GetFileName(Game.Find(name)!).ToUpperInvariant());
        return f;
    }

    public string Out(string rel) => Path.Combine(OutDir, rel.Replace('/', Path.DirectorySeparatorChar));

    /// <summary><c>scripts/</c>: every ECL block (bytecode + sidecar); ids must be unique over the disks (bank 0).</summary>
    public void Scripts()
    {
        for (int d = 1; d <= Game.Game.Disks; d++)
        {
            if (Dax($"ECL{d}.DAX") is not { } ecl)
                continue;
            foreach (var e in ecl.Entries)
            {
                if (ScriptDisk.TryGetValue(e.Id, out var other))
                    throw new FormatException($"ECL block {e.Id} is on disk {other} and disk {d}: script ids must be unique (bank 0)");
                var block = ecl.Decode(e);
                var (bytes, sidecar) = PorModuleCodec.SplitScript(block, d, e.Id);
                var key = ResourceKey.Script(e.Id);
                Directory.CreateDirectory(Path.GetDirectoryName(Out(key.RelativePath(".ecl")))!);
                File.WriteAllBytes(Out(key.RelativePath(".ecl")), bytes);
                ModuleJson.Write(Out(key.RelativePath(".json")), sidecar);
                ScriptDisk[e.Id] = d;
                ScriptBlocks[e.Id] = block;
                Report.Scripts++;
            }
        }
    }

    /// <summary><c>maps/</c>: every GEO block; ids must be unique over the disks (bank 0).</summary>
    public void Maps()
    {
        for (int d = 1; d <= Game.Game.Disks; d++)
        {
            if (Dax($"GEO{d}.DAX") is not { } geo)
                continue;
            foreach (var e in geo.Entries)
            {
                if (MapDisk.TryGetValue(e.Id, out var other))
                    throw new FormatException($"GEO block {e.Id} is on disk {other} and disk {d}: map ids must be unique (bank 0)");
                ModuleJson.Write(Out(ResourceKey.Map(e.Id).RelativePath(".json")), PorModuleCodec.MapFromGeo(geo.Decode(e), d, e.Id));
                MapDisk[e.Id] = d;
                Report.Maps++;
            }
        }
    }

    /// <summary>
    /// <c>records/</c>: the monsters with their item and effect lists, and the placed treasure, banked by disk. A
    /// monster whose block is not <paramref name="creature"/>'s size (or every monster, without a field set) is kept
    /// raw only, with a note. <paramref name="item"/> is the item record of the lists (PoR's 63 bytes by default; PoD's
    /// 17-byte <see cref="PorRecordFields.PodItem"/>).
    /// </summary>
    public void Records(RecordFieldCodec? creature, RecordFieldCodec? item = null)
    {
        item ??= PorRecordFields.Item;
        int rawOnly = 0;
        // A kind the VM profile does not bank (SotSB's monsters: always MON1) is keyed under bank 0, as GameModule reads it.
        int Bank(string kind, int d) => Game.VmProfile.BankedKinds.Contains(kind) ? d : 0;
        for (int d = 1; d <= Game.Game.Disks; d++)
        {
            var cha = Dax($"MON{d}CHA.DAX");
            var itm = Dax($"MON{d}ITM.DAX");
            var spc = Dax($"MON{d}SPC.DAX");
            var treasure = Dax($"ITEM{d}.DAX");
            var itmIds = itm?.Entries.Select(e => (int)e.Id).ToHashSet() ?? [];
            var spcIds = spc?.Entries.Select(e => (int)e.Id).ToHashSet() ?? [];

            if (itm is not null)
                foreach (var e in itm.Entries)
                {
                    ModuleJson.Write(Out(ResourceKey.ItemList(Bank("itemList", d), e.Id).RelativePath(".json")),
                        PorModuleCodec.RecordList(itm.Decode(e), item, new SourceRef { Container = $"MON{d}ITM.DAX", Block = e.Id }));
                    Report.ItemLists++;
                }
            if (spc is not null)
                foreach (var e in spc.Entries)
                {
                    ModuleJson.Write(Out(ResourceKey.EffectList(Bank("effectList", d), e.Id).RelativePath(".json")),
                        PorModuleCodec.RecordList(spc.Decode(e), PorRecordFields.Effect, new SourceRef { Container = $"MON{d}SPC.DAX", Block = e.Id }));
                    Report.EffectLists++;
                }
            if (cha is not null)
                foreach (var e in cha.Entries)
                {
                    var raw = Game is DkkGameDirectory ? Game.MonsterRecord(d, e.Id)! : cha.Decode(e); // DKoK: MON1CHA + MON1WIZ
                    var doc = new MonsterDocument
                    {
                        Fields = creature is not null && raw.Length == creature.RecordSize ? creature.Decode(raw) : null,
                        Raw = raw,
                        Items = itmIds.Contains(e.Id) ? KeyRef.Of(ResourceKey.ItemList(Bank("itemList", d), e.Id)) : null,
                        Effects = spcIds.Contains(e.Id) ? KeyRef.Of(ResourceKey.EffectList(Bank("effectList", d), e.Id)) : null,
                        Source = new SourceRef { Container = $"MON{d}CHA.DAX", Block = e.Id },
                    };
                    if (doc.Fields is null && creature is not null)
                        Report.Notes.Add($"MON{d}CHA block {e.Id} is {raw.Length} bytes, not a {creature.RecordSize}-byte record: raw only");
                    else if (doc.Fields is null)
                        rawOnly++;
                    ModuleJson.Write(Out(ResourceKey.Monster(Bank("monster", d), e.Id).RelativePath(".json")), doc);
                    Report.Monsters++;
                }
            if (treasure is not null)
            {
                foreach (var e in treasure.Entries)
                {
                    var block = treasure.Decode(e);
                    ModuleJson.Write(Out(ResourceKey.TreasureList(Bank("treasureList", d), e.Id).RelativePath(".json")),
                        PorModuleCodec.RecordList(block, item, new SourceRef { Container = $"ITEM{d}.DAX", Block = e.Id }));
                    Report.TreasureLists++;
                    if (itmIds.Contains(e.Id))
                    {
                        if (!Report.ItemIdCollisions.TryGetValue(d, out var list))
                            Report.ItemIdCollisions[d] = list = [];
                        list.Add(e.Id);
                        if (!itm!.Block(e.Id)!.AsSpan().SequenceEqual(block))
                            Report.CollisionsWithDifferentContent++;
                    }
                }
            }
        }
        if (rawOnly > 0)
            Report.Notes.Add($"{rawOnly} monsters kept raw only: no {Game.Game.RecordSize}-byte creature field set yet");
    }

    /// <summary>
    /// <c>art/dos/</c>: every DAX block that is not a script, map or record, as a picture or a data block. DAX names
    /// (no extension) <paramref name="skip"/> holds are left out (CoK's dead TILES and its sound files).
    /// </summary>
    public void Art(IReadOnlySet<string>? skip = null)
    {
        foreach (var path in Directory.EnumerateFiles(Game.Root).Order(StringComparer.Ordinal))
        {
            var file = Path.GetFileName(path).ToUpperInvariant();
            if (!file.EndsWith(".DAX", StringComparison.Ordinal))
                continue;
            var name = file[..^4];
            if (PorImporter.IsNotArt(name) || skip?.Contains(name) == true)
                continue;
            var dax = Dax(file)!;
            bool data = name.StartsWith("WALLDEF", StringComparison.Ordinal);
            // A file may list an id twice (CoK: PIC1 34 and SPRIT3 35 identical, SPRIT2 14 two sprites): the first entry is kept, as DaxFile.Block
            // reads it. So does the program's DAX loader (CoK root:724e stops at the first index entry with the id, read s228).
            var seen = new HashSet<int>();
            foreach (var e in dax.Entries)
                if (!seen.Add(e.Id))
                    Report.Notes.Add($"{file} lists block {e.Id} twice: the first kept");
                else if (PorArtCodec.Write(OutDir, "dos", name, e.Id, dax.Decode(e), tryPicture: !data, planes: Game.Game == GameProfiles.Gtsf))
                    Report.Pictures++;
                else
                    Report.ArtData++;
        }
    }

    /// <summary>The manifest's inputs: every file read, by hash.</summary>
    public void Inputs()
    {
        foreach (var name in Read)
            Report.Inputs.Add(new ModuleInput { File = name, Sha256 = PorImporter.Sha256(Game.Find(name)!) });
    }
}
