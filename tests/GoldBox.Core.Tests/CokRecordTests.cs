using System.Text.Json.Nodes;
using GoldBox.Core.Ecl;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's 409-byte creature record (docs/re/cok-records.md): the codec and <see cref="CreatureLayout.Cok"/> agree, and the
/// shipped pre-made party (CHRDATA1–6.SAV) decodes to what the character sheet shows (<c>GOLDBOX_COK_DIR</c> for those).
/// </summary>
public sealed class CokRecordTests
{
    private static JsonNode? At(JsonObject o, string path) =>
        path.Split('.').Aggregate((JsonNode?)o, (n, k) => n?[k]);

    [Fact]
    public void The_layout_and_the_codec_agree_on_every_shared_field()
    {
        var layout = CreatureLayout.Cok;
        Assert.Same(layout, CreatureLayout.ForSize(0x199));
        Assert.Equal(0x199, PorRecordFields.CokCreature.RecordSize);
        var codec = PorRecordFields.CokCreature.Fields.ToDictionary(f => f.Name, f => f.Offset);
        foreach (var (field, key) in new (CreatureField, string)[]
                 {
                     (CreatureField.Thac0Base, "thac0_base"), (CreatureField.Race, "race"), (CreatureField.Class, "class"),
                     (CreatureField.HpMax, "hp.max"), (CreatureField.Size, "size"), (CreatureField.MovementBase, "movement_base"),
                     (CreatureField.Npc, "npc.raw"), (CreatureField.Gender, "gender"), (CreatureField.Alignment, "alignment"),
                     (CreatureField.AcBase, "ac_base"), (CreatureField.Experience, "xp"), (CreatureField.HpRolled, "hp.rolled"),
                     (CreatureField.ItemCount, "item_count"), (CreatureField.Status, "combat.status"), (CreatureField.Hp, "hp.current"),
                     (CreatureField.Movement, "derived.movement"), (CreatureField.Thac0, "derived.thac0"), (CreatureField.IconHead, "icon.head"),
                     (CreatureField.XpBase, "monster.xp_base"), (CreatureField.XpPerRolledHp, "monster.xp_per_rolled_hp"),
                 })
            Assert.Equal(codec[key], layout.Offset(field));
        Assert.Equal(codec["spells.memorized"], layout.Offset(CreatureField.SpellsMemorised));
        Assert.Equal(codec["levels.cleric"], layout.Offset(CreatureField.Levels));
        Assert.Equal(codec["levels.knight"], layout.Offset(CreatureField.Levels + 7));
        Assert.Equal(codec["levels_old.cleric"], layout.Offset(CreatureField.LevelsOld));
        // Seven coin kinds, but Krynn's (silver … jewelry), not the ones Core indexes: absent from the layout.
        Assert.False(layout.Has(CreatureField.Money));
        // No field overlaps another, and every one lies inside the record.
        var spans = PorRecordFields.CokCreature.Fields.Select(f => (f.Offset, End: f.Offset + (f.Type switch
        {
            FieldType.U16 => 2, FieldType.U32 => 4, FieldType.PString or FieldType.Bytes => f.Size, _ => 1,
        }))).OrderBy(s => s.Offset).ToList();
        for (int i = 1; i < spans.Count; i++)
            Assert.True(spans[i].Offset >= spans[i - 1].End, $"field at 0x{spans[i].Offset:X} overlaps the one before");
        Assert.True(spans[^1].End <= 0x199);
    }

    // The pre-made party as the character sheet shows it (names as stored: "GARIN " keeps its space) (tpov_00a8:00a3): race (DS:1140), class (DS:0F5A), knight order,
    // deity (DS:1259), robe (DS:12B9), the eight levels (cleric, druid, fighter, paladin, ranger, magic-user, thief, knight).
    public static IEnumerable<object[]> Party =>
    [
        [1, "SIR STRONGSWORD", 6, 7, 1, 0, 0, new[] { 0, 0, 0, 0, 0, 0, 0, 1 }, 2500L, 27, 22],
        [2, "ISTAN HORBIN", 2, 4, 0, 0, 0, new[] { 0, 0, 0, 0, 2, 0, 0, 0 }, 2251L, 30, 28],
        [3, "GARIN ", 2, 13, 0, 0, 2, new[] { 0, 0, 3, 0, 0, 2, 0, 0 }, 5000L, 22, 58],
        [4, "MOLLY", 5, 14, 0, 0, 0, new[] { 0, 0, 2, 0, 0, 0, 2, 0 }, 2001L, 22, 34],
        [5, "KAL", 1, 11, 0, 4, 1, new[] { 2, 0, 0, 0, 0, 2, 0, 0 }, 5000L, 21, 350],
        [6, "SIRRION", 1, 9, 0, 2, 1, new[] { 2, 0, 3, 0, 0, 2, 0, 0 }, 5000L, 20, 350],
    ];

    [CokTheory]
    [MemberData(nameof(Party))]
    public void The_shipped_party_decodes_as_the_sheet_shows_it(int n, string name, int race, int cls, int order, int deity,
        int robe, int[] levels, long xp, int hp, int age)
    {
        var raw = File.ReadAllBytes(Directory.EnumerateFiles(CokData.Dir!)
            .Single(f => Path.GetFileName(f).Equals($"CHRDATA{n}.SAV", StringComparison.OrdinalIgnoreCase)));
        var codec = PorRecordFields.CokCreature;
        var f = codec.Decode(raw);
        Assert.Equal(name, (string)f["name"]!);
        Assert.Equal((race, cls, order, deity, robe),
            ((int)f["race"]!, (int)f["class"]!, (int)f["knight_order"]!, (int)f["deity"]!, (int)f["robe"]!));
        string[] classes = ["cleric", "druid", "fighter", "paladin", "ranger", "magic-user", "thief", "knight"];
        Assert.Equal(levels, classes.Select(c => (int)f["levels"]![c]!));
        Assert.Equal(xp, (long)f["xp"]!);
        Assert.Equal((hp, hp, age), ((int)At(f, "hp.max")!, (int)At(f, "hp.current")!, (int)f["age"]!));
        Assert.Equal(n <= 2 ? 2 : 1, (int)At(f, "money.steel")!);
        Assert.Equal(0, (int)At(f, "combat.status")!);
        // The codec writes the record back byte for byte, and Core reads the same bytes through the layout.
        Assert.Equal(raw, codec.Encode(f, raw));
        var layout = CreatureLayout.Cok;
        Assert.Equal(race, raw[layout.Offset(CreatureField.Race)]);
        Assert.Equal(levels, Enumerable.Range(0, 8).Select(i => (int)raw[layout.Offset(CreatureField.Levels + i)]));
        Assert.Equal(xp, BitConverter.ToUInt32(raw, layout.Offset(CreatureField.Experience)));
    }
}
