using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Doors;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// The party tools on Champions of Krynn (docs/party-tools.md section 6d) on the shipped party (save A): LEVEL UP by
/// CoK's training <c>tpov_00a4:4d9e</c>, FIX STATS by its recalculations, ENCAMP-FIX by its heal <c>tpov_00db:21ea</c>,
/// the race, ammunition, inventory and Quick tools on CoK's record, and the proof that CoK has no Restoration.
/// </summary>
public sealed class CokPartyToolsTests
{
    private const int Xp = 0x116, Levels = 0xF9;

    private sealed class NoUi : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    private static (PorGame Game, CokTraining Tr, CokRecalc Recalc) Load()
    {
        var content = GoldBox.Data.Module.GameModule.OpenContent(TestImportCache.Import("cok-module", CokData.Dir!,
            importer: (g, o) => GoldBox.Data.Module.Cok.CokImporter.Import(g, o)).Dir);
        var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi());
        var g = PorGame.LoadCokSave(content, PorViewArt.Load(content), Path.Combine(CokData.Dir!, "SAVGAMA.DAT"), player, 1);
        return (g, g.Kit!.CokTraining!, g.Kit.CokRecalc!);
    }

    private static int GetXp(EclCharacter c) => BitConverter.ToInt32(c.Record, Xp);
    private static void SetXp(EclCharacter c, int v) => BitConverter.GetBytes(v).CopyTo(c.Record, Xp);

    /// <summary>An unused record of one class: human, every ability 16, okay.</summary>
    private static EclCharacter Member(CokRecalc recalc, int cls, int level, int xp, byte race = 6)
    {
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok) { Name = "TESTER" };
        var r = c.Record;
        for (int k = 0x10; k <= 0x1B; k++)
            r[k] = 16;
        r[0x5A] = race;
        r[0x5B] = (byte)cls;
        r[Levels + cls] = (byte)level;
        r[0x189] = 1;
        c.HpMax = c.Hp = c.HpRolled = 10;
        SetXp(c, xp);
        CokPartyTools.Recalculate(c, recalc);
        return c;
    }

    [CokFact]
    public void Level_up_raises_each_member_of_the_shipped_party_and_loses_no_experience()
    {
        var (g, tr, recalc) = Load();
        var rng = new Random(3);
        foreach (var c in g.Memory.Party!.Members)
        {
            int[] before = [.. Enumerable.Range(0, 8).Select(k => (int)c.Record[Levels + k])];
            int most = Enumerable.Range(0, 8).Where(k => before[k] > 0)
                .Max(k => tr.Need(CokTraining.ExperienceRow(c.Record, k)!.Value, before[k] + 2)); // two levels up
            Assert.True(most > 0);
            SetXp(c, most);
            int hp = c.HpMax;
            int asked = 0;
            int n = CokPartyTools.LevelUp(c, tr, recalc, rng.Next, list =>
            {
                asked++;
                Assert.All(list, id => Assert.Equal(0, c.Record[0x62 + id]));
                return list[^1];
            });
            Assert.True(n >= 2, $"{c.Name}: {n}");
            Assert.Equal(most, GetXp(c)); // the hall's cut is not applied
            Assert.True(c.HpMax > hp);
            for (int k = 0; k < 8; k++)
                if (before[k] == 0)
                    Assert.Equal(0, c.Record[Levels + k]);
                else
                    Assert.True(c.Record[Levels + k] >= before[k] + 2, $"{c.Name} class {k}");
            Assert.Equal(before[5] > 0, asked > 0); // CoK's learn list: the mages (the rangers here stay below 9)
            Assert.Empty(CokPartyTools.CanRise(c, tr));
        }
    }

    [CokFact]
    public void Levels_stop_at_each_rows_table_end_and_at_the_kenders_limit()
    {
        var (_, tr, recalc) = Load();
        // rows by deity, order and robe: cleric 8, fighter 8, the knights 8, ranger 7, mages 8, thief 9 (DS:3C65)
        Assert.Equal([8, 8, 8, 8, 8, 8, 7, 8, 8, 9], Enumerable.Range(0, 10).Select(row => CokPartyTools.LastLevel(tr, row)));
        var rng = new Random(5);
        var f = Member(recalc, 2, 1, 5_000_000);
        Assert.Equal(7, CokPartyTools.LevelUp(f, tr, recalc, rng.Next, l => l[0]));
        Assert.Equal(8, f.Record[Levels + 2]);
        // an edited level past the row's end: the cells there are other data, some above 0
        var past = Member(recalc, 2, 12, 5_000_000);
        Assert.Equal(0, CokPartyTools.Trainable(past, tr));
        // a kender fighter with Strength 16 stops at 5; human by the race hack, it goes on
        var kender = Member(recalc, 2, 1, 5_000_000, race: 5);
        CokPartyTools.LevelUp(kender, tr, recalc, rng.Next, l => l[0]);
        Assert.Equal(5, kender.Record[Levels + 2]);
        Assert.Equal((byte)5, PartyTools.RaceHack(kender));
        Assert.Equal(3, CokPartyTools.LevelUp(kender, tr, recalc, rng.Next, l => l[0]));
        // the row by order: 12,000 makes a Sword knight 3 and a Crown knight 3, 24,000 only the Sword 4 and the Rose 3
        foreach (var (order, level) in new[] { (1, 4), (2, 4), (3, 3) })
        {
            var k = Member(recalc, 7, 1, 24_000);
            k.Record[0x5C] = (byte)order;
            CokPartyTools.LevelUp(k, tr, recalc, rng.Next, l => l[0]);
            Assert.Equal(level, k.Record[Levels + 7]);
        }
    }

    [CokFact]
    public void A_member_not_okay_does_not_rise_and_the_check_writes_nothing()
    {
        var (g, tr, recalc) = Load();
        var c = g.Memory.Party!.Members[0];
        SetXp(c, 5_000_000);
        var before = c.Record.ToArray();
        Assert.NotEmpty(CokPartyTools.CanRise(c, tr));
        Assert.Equal(before, c.Record);
        c.Record[0x188] = 4;
        Assert.Equal(0, CokPartyTools.LevelUp(c, tr, recalc, _ => 0, l => l[0]));
        Assert.Equal(5_000_000, GetXp(c));
    }

    [CokFact]
    public void Fix_stats_keeps_the_loaded_party_and_mends_damaged_numbers()
    {
        var (g, _, recalc) = Load();
        foreach (var c in g.Memory.Party!.Members)
        {
            var before = c.Record.ToArray();
            CokPartyTools.Recalculate(c, recalc);
            Assert.Equal(before, c.Record); // the loader ran the same pair
            c.Record[0x59] = 0;             // THAC0 base
            for (int k = 0; k < 5; k++)
                c.Record[0xD0 + k] = 0;     // saves
            c.Record[0x12B] = 9;            // a magic-user slot
            CokPartyTools.Recalculate(c, recalc);
            Assert.Equal(before, c.Record);
        }
    }

    [CokFact]
    public void Encamp_fix_heals_by_coks_heal_and_wakes_the_unconscious()
    {
        var (g, _, _) = Load();
        var m = g.Memory.Party!.Members;
        m[0].Hp = 1;
        m[1].Hp = 0;
        m[1].Record[0x188] = 5; // dying
        m[1].Record[0x189] = 0;
        m[2].Hp = 0;
        m[2].Record[0x188] = 6; // dead: refused
        m[2].Record[0x189] = 0;
        m[3].HpMax = 700;
        m[3].Hp = 3;
        bool Heal(EclCharacter c) => g.OutsideEffects.RestoreHitPoints(c, 1, false);
        Assert.Equal(m[0].HpMax - 1, PartyTools.EncampFix(m[0], Heal));
        Assert.Equal(m[0].HpMax, m[0].Hp);
        PartyTools.EncampFix(m[1], Heal);
        Assert.Equal((m[1].HpMax, 0, 1), (m[1].Hp, m[1].Record[0x188], m[1].Record[0x189]));
        Assert.Equal(0, PartyTools.EncampFix(m[2], Heal));
        Assert.Equal(697, PartyTools.EncampFix(m[3], Heal)); // past a byte
        Assert.Equal(700, m[3].Hp);
    }

    [CokFact]
    public void Race_codes_inventory_and_item_cheats_are_coks()
    {
        var (g, _, recalc) = Load();
        var m = g.Memory.Party!.Members;
        for (byte race = 0; race <= 7; race++)
        {
            var c = Member(recalc, 2, 1, 0, race);
            Assert.Equal(race < 6 ? race : null, PartyTools.RaceHack(c)); // 0 Silvanesti … 5 kender, 6 human
            Assert.Equal(race < 6 ? 6 : race, c.Record[0x5A]);
        }
        var to = Member(recalc, 2, 1, 0);
        while (to.Items.Count < 16 && PartyTools.CopyInventory(m[0], to) > 0) { }
        Assert.Equal(16, to.Items.Count);
        Assert.All(to.Items, it => Assert.Equal(0, it[0x34]));
        CokPartyTools.Recalculate(to, recalc);
        Assert.False(CokShop.CanCarry(to, to.Items[0], recalc.Stat)); // the program refuses the 17th too (0x142 > 15)

        var pack = Member(recalc, 2, 1, 0);
        foreach (byte type in new byte[] { 0x1E, 0x0C, 0x05, 0x1C, 0x49 })
        {
            var it = new byte[0x3F];
            it[0x2E] = type;
            it[0x37] = 1;
            it[0x39] = 3;
            it[0x35] = 6;
            pack.Items.Add(it);
        }
        var plus = (byte[])pack.Items[0].Clone();
        plus[0x32] = 1;
        pack.Items.Add(plus);
        Assert.Equal(3, PartyTools.TopUpAmmo(pack, 50, CokPartyTools.AutoAmmoMaxPlus)); // arrows, bolts, darts of plus 0
        Assert.Equal([50, 50, 50, 3, 3, 3], pack.Items.Select(i => (int)i[0x39]));
        Assert.Equal(6, PartyTools.IdentifyAll(pack));
        recalc.Stat(pack);
        Assert.Equal(159, pack.Word(0x17D)); // 3 × 50 + 3 × 3

        pack.Record[0x18B] = 1;
        var npc = Member(recalc, 2, 1, 0);
        npc.Record[0x18B] = 1;
        npc.Record[0xE7] = 0x80;
        Assert.Equal(1, PartyTools.QuickOff([pack, npc]));
        Assert.Equal((0, 1), (pack.Record[0x18B], npc.Record[0x18B]));

        pack.Items[4][0x34] = 1;
        Assert.True(PartyTools.SortItems(pack, g.Content.ItemTypes()!));
        Assert.Equal(0x49, pack.Items[0][0x2E]); // the readied one first
    }

    /// <summary>
    /// CoK has no Restoration. Its spell 56 keeps the name and a table row (cleric level 7; CoK's clerics have slots of
    /// levels 1 to 5), but the routine <c>tpov_00ba:3d8c</c> (GAME.OVR 0x31997) is push bp, mov bp,sp, pop bp, retf. The
    /// drained-level byte +0xD8 and its HP share +0xD9 have five direct accesses (es:[reg + offset]) in GAME.OVR, all in
    /// Train (<c>tpov_00a4:5419</c> to <c>:5445</c>); a pointer advanced to them first would not show here.
    /// </summary>
    [CokFact]
    public void Restoration_is_an_empty_routine_and_only_training_reads_the_drained_levels()
    {
        var ovr = File.ReadAllBytes(Path.Combine(CokData.Dir!, "GAME.OVR"));
        Assert.Equal([0x55, 0x89, 0xE5, 0x5D, 0xCB], ovr[0x31997..0x3199C]);
        var at = Enumerable.Range(0, ovr.Length - 4)
            .Where(i => ovr[i] == 0x26 && ovr[i + 2] >> 6 == 2 && ovr[i + 3] is 0xD8 or 0xD9 && ovr[i + 4] == 0).ToList();
        Assert.Equal([0x25622, 0x2562D, 0x25639, 0x25646, 0x2564E], at);
    }
}
