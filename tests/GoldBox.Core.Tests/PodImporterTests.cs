using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Pools of Darkness' module import, records part (docs/re/pod-records.md): the folder class, the scripts, maps and areas
/// under <c>ecl-pod-1.10</c>, the 510-byte records (<see cref="PorRecordFields.PodCreature"/>,
/// <see cref="CreatureLayout.Pod"/>), the 17-byte item lists and templates, checked block for block against the
/// player's files (<c>GOLDBOX_POD_DIR</c>; skipped without).
/// </summary>
public sealed class PodImporterTests
{
    [Theory]
    [InlineData("Script 16", null)] // the importer's placeholder is no place
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("PHLAN", "PHLAN")]
    public void The_placeholder_name_is_no_place(string? name, string? shown) => Assert.Equal(shown, AreaDocument.PlaceName(name));

    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)));

    private static string File_(string name) =>
        Directory.EnumerateFiles(PodData.Dir!).First(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase));

    [PodFact]
    public void The_folder_class_reads_one_digit_and_17_byte_items()
    {
        var dir = new PodGameDirectory(PodData.Dir!);
        IGameContent content = dir;
        Assert.Same(GameProfiles.Pod, content.Game);
        Assert.Same(EclProfiles.Pod110, content.VmProfile);
        Assert.Equal([1], dir.EclFiles().Select(f => f.Disk));
        Assert.Equal(510, dir.Monster(1, 1)!.Record.Length);
        // MON1ITM block 12 holds one 17-byte record (survey section 5); the folder splits by 17, not 63.
        var items = dir.Monster(1, 12)!.Items;
        Assert.All(items, i => Assert.Equal(17, i.Length));
        Assert.Equal(dir.Dax("MON1ITM.DAX")!.Block(12)!.Length / 17, items.Count);
        Assert.Equal(254 * 17, dir.ItemTemplates()!.Length);
        Assert.Null(dir.Program());
    }

    [PodFact]
    public void PoD_imports_and_rebuilds_every_record_block()
    {
        var (dir, report) = Module.Value;
        Assert.Equal((56, 32, 56, 122), (report.Scripts, report.Maps, report.Areas, report.Monsters));
        Assert.Equal((42, 84, 0), (report.ItemLists, report.EffectLists, report.TreasureLists));
        Assert.DoesNotContain(report.Notes, n => n.Contains("raw only"));
        Assert.Equal(128, report.ItemTypes); // 2,048 bytes read whole into DS:94D6: 128 × 16, no header (PoR's has 2 bytes)
        var types = GameModule.OpenContent(dir).ItemTypesDocument()!;
        Assert.True(types.Header is null or { Length: 0 });
        Assert.Null(types.Trailing);
        Assert.All(types.Types[0].Raw, b => Assert.Equal(0, b)); // type 0 is empty
        // The usability bits DS:6DB2 and the class names DS:0E57 (GAME.EXE; tpov_0102:040c sums them into 0x17B).
        var bits = types.ClassBits!;
        Assert.Equal(["Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Magic-User", "Thief"], bits.Classes.Select(c => c.Name));
        Assert.Equal([0x02, 0x10, 0x08, 0x40, 0x40, 0x01, 0x04], bits.Classes.Select(c => c.Bit));
        Assert.Equal([0x20, 0x80], bits.Unowned);
        Assert.Equal((1, 8, 1, 8), ((int)types.Types[1].Fields!["damage_large"]!["dice"]!, (int)types.Types[1].Fields!["damage_large"]!["sides"]!,
            (int)types.Types[1].Fields!["damage_small_medium"]!["dice"]!, (int)types.Types[1].Fields!["damage_small_medium"]!["sides"]!));
        var manifest = ModuleManifest.Load(dir);
        Assert.Equal(("pod", "pod", "ecl-pod-1.10", "1.10"), (manifest.Id, manifest.Game, manifest.Vm, manifest.Source!.Release));

        var module = GameModule.OpenContent(dir);
        var check = PorRoundTrip.Check(new PodGameDirectory(PodData.Dir!), module);
        Assert.True(check.Mismatches.Count == 0, string.Join("\n", check.Mismatches.Take(8)) + $" ({check.Mismatches.Count})");
        // Every kind was compared, from the files and through the engine's path.
        foreach (var (kind, n) in new[] { ("ECL", 56), ("ECL (engine)", 56), ("GEO", 32), ("GEO (engine)", 32), ("MONCHA", 122),
                     ("MONCHA (engine)", 122), ("MONITM", 42), ("MONITM (engine)", 42), ("MONSPC", 84), ("ITEM0", 1), ("ITEMS", 1) })
            Assert.Equal(n, check.Checked.GetValueOrDefault(kind));
        // Area names (PodAreaNames): our own, where the script's text or the Clue Book names the place; the rest stay "Script n".
        var area16 = ModuleJson.Read<AreaDocument>(Path.Combine(dir, ResourceKey.Area(16).RelativePath(".json")));
        Assert.Equal("PHLAN", area16.Name);
        AreaNamesTests.Check(dir, new PodGameDirectory(PodData.Dir!).EclFiles().SelectMany(f => f.File.Entries.Select(e => (int)e.Id)),
            PodAreaNames.Scripts, PodAreaNames.Unnamed);
        Assert.Equal("PHLAN MAP 16", module.MapPlace(16)); // two maps of Phlan
        Assert.Equal("DARK PHLAN", module.MapPlace(64));
        Assert.Null(module.MapPlace(19)); // Zhentil Keep's and Mulmaster's
        // Playable since s185: the game host opens PoD's module.
        Assert.Equal(GoldBox.Data.Games.GameProfiles.Pod, GameModule.Open(dir).Game);
    }

    [PodFact]
    public void Every_decoded_field_writes_back_to_the_files_bytes()
    {
        var (dir, _) = Module.Value;
        var module = GameModule.OpenContent(dir);
        int monsters = 0, items = 0;
        foreach (var e in new PodGameDirectory(PodData.Dir!).Dax("MON1CHA.DAX")!.Entries)
        {
            var doc = ModuleJson.Read<MonsterDocument>(module.Modules.Main.Find(ResourceKey.Monster(0, e.Id), ".json")!);
            Assert.NotNull(doc.Fields);
            // Written over zeros, every byte a field covers comes back as the file's byte.
            var written = PorRecordFields.PodCreature.Encode(doc.Fields!, new byte[510]);
            Assert.Equal(doc.Raw.Where((_, i) => Covered(i)), written.Where((_, i) => Covered(i)));
            monsters++;
        }
        var templates = ModuleJson.Read<RecordListDocument>(Path.Combine(dir, PodImporter.ItemTemplatesPath));
        Assert.Equal((17, 254), (templates.RecordSize, templates.Records.Count));
        foreach (var r in templates.Records)
        {
            Assert.Equal(r.Raw, PorRecordFields.PodItem.Encode(r.Fields!, new byte[17]));
            items++;
        }
        Assert.Equal((122, 254), (monsters, items));
        // Template 1 (record 0): type 0x1E, 20 to a bundle, weight 2 (ITEM0.DAX).
        Assert.Equal((0x1E, 20, 2), ((int)templates.Records[0].Fields!["type"]!, (int)templates.Records[0].Fields!["count"]!,
            (int)templates.Records[0].Fields!["weight"]!));
    }

    /// <summary>True when a <see cref="PorRecordFields.PodCreature"/> field other than the name (whose padding is kept from
    /// the raw bytes) covers byte <paramref name="i"/>.</summary>
    private static bool Covered(int i) => PorRecordFields.PodCreature.Fields.Any(f => f.Type != FieldType.PString && i >= f.Offset && i < f.Offset + f.Type switch
    {
        FieldType.U16 => 2,
        FieldType.U32 => 4,
        FieldType.PString or FieldType.Bytes => f.Size,
        _ => 1,
    });

    [PodFact]
    public void The_shipped_party_decodes_through_the_same_layout()
    {
        var expected = new (string Name, int Race, int Class, int HpMax, int[] Levels, long Xp, int Items)[]
        {
            ("BINKY", 1, 14, 89, [0, 0, 8, 0, 0, 0, 13], 750000, 5),
            ("Guy de Valois ", 5, 3, 116, [0, 0, 0, 12, 0, 0, 0], 1500001, 5),
            ("CLARISSA", 5, 4, 120, [0, 0, 0, 0, 13, 0, 0], 1500001, 5),
            ("DOMINIC", 5, 0, 98, [14, 0, 0, 0, 0, 0, 0], 1500001, 6),
            ("ABAGAIL", 5, 5, 92, [0, 0, 0, 0, 0, 12, 0], 825000, 7),
            ("PAINE", 5, 5, 96, [0, 0, 0, 0, 0, 13, 0], 1275000, 5),
        };
        var layout = CreatureLayout.Pod;
        for (int n = 1; n <= 6; n++)
        {
            var raw = File.ReadAllBytes(File_($"CHRDATA{n}.SAV"));
            var x = expected[n - 1];
            Assert.Equal(510, raw.Length);
            var f = PorRecordFields.PodCreature.Decode(raw);
            Assert.Equal(raw, PorRecordFields.PodCreature.Encode(f, raw));
            Assert.Equal(x.Name, (string)f["name"]!);
            Assert.Equal((x.Race, x.Class, x.HpMax, x.HpMax), ((int)f["race"]!, (int)f["class"]!, (int)f["hp"]!["max"]!, (int)f["hp"]!["current"]!));
            Assert.Equal(x.Xp, (long)f["xp"]!);
            Assert.Equal(200, (int)f["money"]!["platinum"]!);
            // The same bytes through CreatureLayout.Pod (what Core reads).
            Assert.Equal(x.HpMax, raw[layout.Offset(CreatureField.HpMax)]);
            Assert.Equal(x.HpMax, raw[layout.Offset(CreatureField.Hp)]);
            Assert.Equal(x.Levels, Enumerable.Range(0, 7).Select(i => (int)raw[layout.Offset(CreatureField.Levels + i)]));
            Assert.Equal(x.Race, raw[layout.Offset(CreatureField.Race)]);
            Assert.Equal(x.Xp, BitConverter.ToUInt32(raw, layout.Offset(CreatureField.Experience)));
            // The item count equals the .THG file's 63-byte items.
            Assert.Equal(x.Items, raw[layout.Offset(CreatureField.ItemCount)]);
            Assert.Equal(x.Items * 63, new FileInfo(File_($"CHRDATA{n}.THG")).Length);
        }
    }

    [Fact]
    public void The_layout_and_the_codec_agree_on_every_shared_field()
    {
        var layout = CreatureLayout.Pod;
        Assert.Same(layout, CreatureLayout.ForSize(0x1FE));
        var codec = PorRecordFields.PodCreature.Fields.ToDictionary(f => f.Name, f => f.Offset);
        foreach (var (field, key) in new (CreatureField, string)[]
                 {
                     (CreatureField.Thac0Base, "thac0_base"), (CreatureField.Race, "race"), (CreatureField.Class, "class"),
                     (CreatureField.HpMax, "hp.max"), (CreatureField.Size, "size"), (CreatureField.MovementBase, "movement_base"),
                     (CreatureField.Npc, "npc.raw"), (CreatureField.Gender, "gender"), (CreatureField.Alignment, "alignment"),
                     (CreatureField.AcBase, "ac_base"), (CreatureField.Experience, "xp"), (CreatureField.HpRolled, "hp.rolled"),
                     (CreatureField.ItemCount, "item_count"), (CreatureField.Status, "combat.status"), (CreatureField.Hp, "hp.current"),
                     (CreatureField.Movement, "derived.movement"), (CreatureField.Thac0, "derived.thac0"), (CreatureField.IconHead, "icon.head"),
                 })
            Assert.Equal(codec[key], layout.Offset(field));
        Assert.Equal(codec["spells.memorized"], layout.Offset(CreatureField.SpellsMemorised));
        Assert.Equal(codec["levels.cleric"], layout.Offset(CreatureField.Levels));
        Assert.Equal(codec["spells.known"], layout.Offset(CreatureField.SpellsKnown + 1));
        // Money is three words (platinum, gems, jewelry), not the seven coin kinds Core indexes: absent from the layout.
        Assert.False(layout.Has(CreatureField.Money));
        Assert.Equal(0x1E3, layout.Offset(CreatureField.NextPointer));
        Assert.Equal(0x143, layout.Offset(CreatureField.EffectListPointer));
        Assert.Equal(0x1A7, layout.Offset(CreatureField.ItemListPointer));
    }
}
