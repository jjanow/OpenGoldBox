using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Champions ports on a Death Knights record: each class runs once on a CoK record and once on its 436-byte twin,
/// made by the copy table of Death Knights' own import (docs/re/survey-dkk.md section 5), with CoK's tables; every field
/// the two records share then holds the same value.
/// </summary>
public sealed class KrynnRecordTests
{
    // tpov_005a:10d7: CoK offset, bytes, offset in the joined record (caster part from 0xD8). The slot lists follow apart.
    private static readonly (int From, int Count, int To)[] Copies =
    [
        (0x00, 30, 0x00), (0x58, 11, 0x1E), (0xCF, 8, 0x29), (0xDA, 12, 0x31), (0xF3, 39, 0x3F), (0x11A, 2, 0x6B),
        (0x130, 3, 0x6D), (0x135, 12, 0x70), (0x142, 70, 0x7C), (0x188, 17, 0xC7),
        (0x1E, 58, 0xD8), (0x63, 107, 0xD8 + 0x4A),
        (0x11C, 5, 0xD8 + 0xBC), (0x121, 5, 0xD8 + 0xC4), (0x126, 5, 0xD8 + 0xCC), (0x12B, 5, 0xD8 + 0xD4),
        (0xE7, 1, 0x3E), // the NPC byte: not copied by the import (it takes no NPCs), placed by the survey's section 5
    ];

    private static EclCharacter Twin(EclCharacter cok)
    {
        var r = new byte[0x1B4];
        foreach (var (from, count, to) in Copies)
            Array.Copy(cok.Record, from, r, to, count);
        DkkRecord.SetCaster(r, true); // Death Knights asks for a caster part before any spell rule
        var d = new EclCharacter(r, r.Length, CreatureLayout.Dkk);
        d.Items.AddRange(cok.Items.Select(i => (byte[])i.Clone()));
        d.Effects.AddRange(cok.Effects.Select(e => (byte[])e.Clone()));
        return d;
    }

    private static readonly CreatureField[] Shared =
        [.. CreatureField.All.Where(f => CreatureLayout.Cok.Has(f) && CreatureLayout.Dkk.Has(f))];

    private static void Same(EclCharacter cok, EclCharacter dkk, string what)
    {
        var bad = new List<string>();
        // camp sorts the memorised spells to the end of the list, 58 bytes in one record and 74 in the other
        Assert.Equal(Memorised(cok), Memorised(dkk));
        foreach (var f in Shared.Where(f => f != CreatureField.SpellsMemorised))
            // spell 0 of the book is no spell: its byte is another field's in both records
            for (int i = f == CreatureField.SpellsKnown ? 1 : 0; i < Math.Min(CreatureLayout.Cok.Count(f), CreatureLayout.Dkk.Count(f)); i++)
                if (cok[f + i] != dkk[f + i])
                    bad.Add($"{f}+{i}: CoK {cok[f + i]:X2} DKK {dkk[f + i]:X2}");
        Assert.True(bad.Count == 0, $"{what}: " + string.Join(", ", bad.Take(20)));
        Assert.Equal(cok.Items.Select(Convert.ToHexString), dkk.Items.Select(Convert.ToHexString));
        Assert.Equal(cok.Effects.Select(Convert.ToHexString), dkk.Effects.Select(Convert.ToHexString));
    }

    private static byte[] Memorised(EclCharacter c) =>
        [.. Enumerable.Range(0, c.Layout!.Count(CreatureField.SpellsMemorised)).Select(i => c[CreatureField.SpellsMemorised + i]).Where(b => b != 0)];

    /// <summary>A member of one or more classes (levels by class: cleric, -, fighter, paladin, ranger, mage, thief, knight).</summary>
    private static EclCharacter Member(int seed, params (int Class, int Level)[] levels)
    {
        var random = new Random(seed);
        var c = new EclCharacter(null, 0x199, CreatureLayout.Cok) { Name = "TWIN " + seed };
        for (int i = 0; i < 6; i++)
            c[CreatureField.Abilities + i] = c[CreatureField.AbilitiesPermanent + i] = (byte)random.Next(12, 19);
        c[CreatureField.Race] = (byte)(seed % 7);
        c[CreatureField.Deity] = (byte)(1 + seed % 7);
        c[CreatureField.Robe] = (byte)(1 + seed % 2);
        c[CreatureField.KnightOrder] = 1;
        c[CreatureField.Alignment] = (byte)(seed % 9);
        c[CreatureField.UndeadTurnIndex] = (byte)(seed % 11);
        foreach (var (cls, level) in levels)
            c[CreatureField.Levels + cls] = (byte)level;
        c[CreatureField.LevelHighest] = (byte)levels.Max(l => l.Level);
        c[CreatureField.InPlay] = 1;
        c[CreatureField.Size] = 1;
        c[CreatureField.AcBase] = 50;
        c[CreatureField.Thac0Base] = 40;
        c[CreatureField.MovementBase] = 12;
        c.HpMax = c.Hp = 30;
        c.HpRolled = 25;
        c.SetWord(CreatureField.Steel, 500);
        c.SetWord(CreatureField.Gems, 7);
        c.SetWord(CreatureField.Jewelry, 300);
        c.SetDWord(CreatureField.Experience, 60000);
        return c;
    }

    private static IEnumerable<EclCharacter> Members() =>
    [
        Member(1, (2, 5)), Member(2, (0, 6)), Member(3, (5, 7)), Member(4, (6, 6)), Member(5, (4, 9)), Member(6, (7, 4)),
        Member(7, (2, 4), (5, 4)), Member(8, (0, 3), (2, 3), (5, 3)), Member(9, (2, 5), (6, 5)), Member(13, (7, 7)),
    ];

    private static void Both(string what, Action<EclCharacter> run)
    {
        int n = 0;
        foreach (var cok in Members())
        {
            var dkk = Twin(cok);
            run(cok);
            run(dkk);
            Same(cok, dkk, $"{what}, member {n++}");
        }
    }

    /// <summary>The same with a value to compare.</summary>
    private static void Answers<T>(string what, Func<EclCharacter, T> ask) => Both(what, c => c.Name = Shorten(ask(c)));

    private static string Shorten<T>(T answer)
    {
        string s = System.Text.Json.JsonSerializer.Serialize(answer, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s)))[..15];
    }

    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);
    private static byte[] Ds => CokProgram.Open(CokData.Open())!.Program.Ds.ToArray();

    [Fact]
    public void The_layouts_place_every_shared_field_where_the_import_copies_it()
    {
        var r = new byte[0x199];
        new Random(5).NextBytes(r);
        var cok = new EclCharacter(r, r.Length, CreatureLayout.Cok);
        cok[CreatureField.EffectListPointer + 3] = 0; // the import's copy stops a byte short and it clears the pointer
        Same(cok, Twin(cok), "random record");
        Assert.True(Shared.Length > 60, $"{Shared.Length} shared fields");
    }

    // Recalculation, training and creation follow Death Knights' own rules: DkkRecalcProgramTests, DkkPartyProgramTests.

    [CokFact]
    public void Character_modify() => Both("modify", c =>
    {
        var m = new CokCharacterModify(c, Ds, Kit.Value.CokRecalc!, Kit.Value.CokTraining!);
        // Home, Down, Right and Left on the first fields, then Escape
        foreach (int key in new[] { 0x4B, 0x50, 0x4D, 0x50, 0x4B, 0x50, 0x4D, 0x50, 0x4B })
            if (!m.Done)
                m.Key(key, extended: true);
        if (!m.Done)
            m.Key(0x1B, extended: false);
        c[CreatureField.Age] = m.MaxHp(c.Record);
        c[CreatureField.Age + 1] = m.MinHp(c.Record);
    });

    [Fact]
    public void Constitution_adjustment() =>
        Answers("con", c => Enumerable.Range(0, 8).Select(k => CokModify.ConAdjust(c.Record, k)).ToArray());

    [CokFact]
    public void Ability_recount() => Both("abilities", c =>
    {
        c.Items.Add(Item(kind: 0x88, power: 4)); // Constitution
        c.Items.Add(Item(kind: 0x83, power: 0)); // Strength
        for (int a = 0; a < 6; a++)
            CokAbilities.Recalculate(a, c, CokAbilities.ClassLevels(Ds));
    });

    private static byte[] Item(byte kind, byte power, byte type = 1)
    {
        var it = new byte[EclCharacter.ItemRecordSize];
        it[0x2E] = type;
        it[0x34] = 1;
        it[0x3D] = power;
        it[0x3E] = kind;
        return it;
    }

    [CokFact]
    public void Ready() => Both("ready", c =>
    {
        c[CreatureField.ItemUsability] = 0xFF;
        foreach (byte type in new byte[] { 1, 0x27, 0x43, 0x1E, 0x0C })
        {
            var it = Item(0, 0, type);
            it[0x34] = 0;
            it[0x35] = 0x20;
            c.Items.Add(it);
            CokItems.ReadyInFight(c, it, Kit.Value.Items, null);
        }
    });

    [CokFact]
    public void Party_tools() => Both("party tools", c =>
    {
        CokPartyTools.LevelUp(c, Kit.Value.CokTraining!, Kit.Value.CokRecalc!, _ => 0, list => list[0]);
    });

    [Fact]
    public void Turning()
    {
        var table = Enumerable.Range(0, 200).Select(i => (byte)i).ToArray();
        Answers("turning", c => new int?[] { CokTurnUndead.Column(c.Record), CokTurnUndead.Value(table, c.Record, c.Record) });
    }

    [Fact]
    public void Record_rules() => Answers("record rules", c => new[]
    {
        CokRecordRules.FirstClass(c.Record, CokRecordRules.Levels), CokRecordRules.FirstClass(c.Record, CokRecordRules.OldLevels),
        CokRecordRules.SideZero(c.Record) ? 1 : 0,
    });

    private static SpellTable Spells() => new(Enumerable.Range(0, 0x80).ToDictionary(i => i,
        i => SpellInfo.From([(byte)(i % 4), (byte)(1 + i % 5), 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0])), 0x80);

    // Spell lists and slots: Death Knights keeps a cast spell in its slot (tpov_00cf:17c4); DkkSpellProgramTests, DkkCampProgramTests.

    [Fact]
    public void Start_menu_and_roster()
    {
        var other = Member(20, (3, 5));
        Answers("add", c =>
        {
            var party = new[] { c.Layout == CreatureLayout.Dkk ? Twin(other) : other };
            var t = CokStartMenu.AddTest(party, c, 1, new CokStartMenu.AddState());
            return (t.Joins, t.Refusal, t.Pcs, CokStartMenu.IsNpc(c), CokStartMenu.Drop(c, true));
        });
        Assert.Equal(0x3E, CokStartMenu.RosterNpcByte(layout: CreatureLayout.Dkk));
    }

    [Fact]
    public void Script_rules_and_rolls() => Both("script", c =>
    {
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.Add(c);
        c[CreatureField.SpellsMemorised + 40] = 9;
        c[CreatureField.ThiefSkills + 3] = 44;
        var rules = new EclPartyRules(memory, _ => 9);
        var cok = new CokEclRules(rules);
        cok.Rob(0, 25, 0);
        cok.AddEp(c, 900);
        c.Name = Shorten((new[] { 0x7C19, 0x7D1B, 0x7CA8 }.Select(s => cok.CheckParty((ushort)s, 0)).ToArray(), cok.Spell(9),
            CokExploreRolls.Save(rules, c, 4, 1, (_, _, roll) => roll), CokExploreRolls.ToHit(rules, c, 40, (_, _, roll) => roll),
            Enumerable.Range(0, 5).Select(k => FightSpells.CokCasterLevel(c, (byte)k, false, memory)).ToArray(),
            FightSpells.CokBudgetCost(1, c), FightSpells.CokBudgetCost(0x4F, c)));
    });

    [Fact]
    public void Monster_records_load_on_either_layout()
    {
        var cok = Member(3, (2, 8));
        var a = CokEclMonsters.Load(new MonsterData(cok.Record, [], []))!;
        var b = CokEclMonsters.Load(new MonsterData(Twin(cok).Record, [], []), CreatureLayout.Dkk)!;
        Same(a, b, "monster");
        Assert.Equal(CreatureLayout.Dkk, b.Layout);
    }
}
