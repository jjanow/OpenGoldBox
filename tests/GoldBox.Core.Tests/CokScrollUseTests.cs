using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's scrolls (types 0x27 / 0x28, base slot 10; <c>tpov_00ba:5728</c>) on each path that asks
/// <see cref="FightSpells.IsScroll"/>: Use in a fight and in camp (<c>tpov_00a8:24d7</c>), the letting go, the
/// computer's item choice. The camp's Scribe asks <see cref="CokSpellLists.IsScroll"/> (<see cref="CokCampMagicProgramTests"/>).
/// </summary>
public class CokScrollUseTests
{
    private static BaseItemTable Types()
    {
        var t = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        t.Set(0x27, BaseItemTable.Slot, 10);
        t.Set(0x28, BaseItemTable.Slot, 10);
        t.Set(0x20, BaseItemTable.Slot, 12); // a slot PoR and Curse take for a scroll
        return t.WithCokTypes();
    }

    private static byte[] Item(byte type, byte a, byte b, byte c)
    {
        var it = new byte[63];
        (it[0x2E], it[0x34], it[0x39], it[0x3C], it[0x3D], it[0x3E]) = (type, 1, 1, a, b, c);
        it[0x2F] = 102; // two spells left: below 100 the scroll goes
        return it;
    }

    private static EclCharacter Reader(byte mage)
    {
        var c = new EclCharacter(new byte[CreatureLayout.Cok.RecordSize], CreatureLayout.Cok.RecordSize, CreatureLayout.Cok);
        c[CreatureField.Race] = 2; // not human: no first class
        c[CreatureField.Levels + 5] = mage;
        return c;
    }

    [Fact]
    public void Scrolls_go_by_type_and_do_not_make_the_table_sotsbs()
    {
        var t = Types();
        foreach (byte type in new byte[] { 0x20, 0x27, 0x28, 0x49 })
            Assert.Equal(CokSpellLists.IsScroll(Item(type, 0, 0, 0)), FightSpells.IsScroll(t, Item(type, 0, 0, 0)));
        Assert.True(FightSpells.IsUsable(t, Item(0x27, 5, 0, 0)));
        Assert.False(t.Sotsb);
        Assert.True(t.WithSotsbTypes().Sotsb);
    }

    [CokFact]
    public void The_games_own_table_takes_its_scrolls()
    {
        var kit = new CokFightFixture().Kit;
        Assert.True(FightSpells.IsScroll(kit.Items, Item(0x27, 0, 0, 0)) && FightSpells.IsScroll(kit.Items, Item(0x28, 0, 0, 0)));
        Assert.False(kit.Items.Sotsb);
        Assert.True(FightSpells.IsScroll(new GoldBox.Data.Games.CokGameDirectory(CokData.Dir!).ItemTypes()!, Item(0x27, 0, 0, 0))); // the camp's
    }

    [CokFact]
    public void Use_in_a_fight_casts_the_picked_spell_and_takes_it_off_the_scroll()
    {
        var fight = new CokFightFixture().Create();
        var spells = Assert.IsType<FightSpells>(fight.Spells);
        var me = Reader(3);
        var scroll = Item(0x27, 15, 18, 0);
        me.Items.Add(scroll);
        var cast = new List<int>();
        Assert.True(spells.UseItemNow(fight, me, scroll, 18, cast: (s, _) => { cast.Add(s); return true; }));
        Assert.Equal([18], cast);
        Assert.Equal((15, 0), (scroll[0x3C], scroll[0x3D]));

        // no pick: nothing (before, the scroll was a wand of its second spell byte)
        cast.Clear();
        Assert.False(spells.UseItemNow(fight, me, scroll, 0, cast: (s, _) => { cast.Add(s); return true; }));
        Assert.Empty(cast);

        // no class to read it: the message, no cast; spell 15 has a casting time, so the turn ends and it is spent
        // all the same (DS:31BE + 16 * spell, tpov_00a8:24d7 at the join after the message)
        int oops = 0;
        spells.ScrollFailed = _ => oops++;
        Assert.True(spells.UseItemNow(fight, Reader(0), scroll, 15, cast: (s, _) => { cast.Add(s); return true; }));
        Assert.Equal((1, 0, 0), (oops, cast.Count, scroll[0x3C]));
    }

    private static CampCast Camp(EclCharacter user)
    {
        var table = new SpellTable(new Dictionary<int, SpellInfo>
        {
            [0x4A] = new(3, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0), // combat only: asks, which names the spell
            [0x33] = new(3, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0),
        });
        var p = new EclParty();
        p.Members.Add(user);
        p.SetCurrent(user);
        var fx = new EffectHandlers(_ => 0) { List = () => p.Members, CurrentCharacter = () => p.Current, Cotab = true, Cok = true };
        return new CampCast(new FightSpells(table, fx, _ => 0) { Cotab = true, Cok = true }, p);
    }

    [Fact]
    public void Use_in_camp_asks_the_scrolls_list_and_needs_a_reader()
    {
        var asked = new List<int>();
        var hooks = new CampCast.Hooks { CombatOnly = (s, _) => { asked.Add(s); return true; } };
        var me = Reader(3);
        var scroll = Item(0x28, 0x4A, 0x33, 0);
        me.Items.Add(scroll);
        Assert.True(Camp(me).UseItem(Types(), scroll, () => 0x4A, (_, _) => Assert.Fail("a scroll has no item message"), hooks));
        Assert.Equal([0x4A], asked);
        Assert.Equal((0, 0x33), (scroll[0x3C], scroll[0x3D]));

        asked.Clear();
        int oops = 0;
        var fighter = Reader(0);
        Assert.False(Camp(fighter).UseItem(Types(), scroll, () => 0x33, null, hooks, _ => oops++));
        Assert.Equal((1, 0, 0x33), (oops, asked.Count, scroll[0x3D]));
    }

    [Theory]
    [InlineData(0x4A)] // PoR's shift would make it 0x33
    [InlineData(0xCA)] // the low 7 bits
    public void An_items_power_in_camp_is_the_spell_itself(byte power)
    {
        var asked = new List<int>();
        var me = Reader(0);
        var wand = Item(0x01, 2, power, 0);
        me.Items.Add(wand);
        Assert.True(Camp(me).UseItem(Types(), wand, () => 0, null,
            new CampCast.Hooks { CombatOnly = (s, _) => { asked.Add(s); return true; } }));
        Assert.Equal([0x4A], asked);
        Assert.Equal(1, wand[0x3C]);
    }

    private sealed class Logged(FightSpells inner) : IFightSpells
    {
        public byte[]? Used { get; private set; }
        public IReadOnlyList<int> Castable(Fight fight, EclCharacter caster) => inner.Castable(fight, caster);
        bool IFightSpells.Cast(Fight fight, EclCharacter caster, int spell, EclCharacter? target, (int X, int Y)? square) => false;
        public (byte Priority, byte Targeted, byte Area) AiInfo(int spell) => inner.AiInfo(spell);
        public int Range(Fight fight, EclCharacter caster, int spell) => inner.Range(fight, caster, spell);
        public bool FindCureTarget(Fight fight, EclCharacter caster) => inner.FindCureTarget(fight, caster);
        public bool CastAuto(Fight fight, EclCharacter caster, int spell) => false;
        public void UseItem(Fight fight, EclCharacter user, byte[] item) => Used = item;
    }

    [CokFact]
    public void The_computer_uses_a_wand_but_never_a_scroll()
    {
        int Uses(byte type)
        {
            int used = 0;
            for (uint seed = 1; seed <= 40; seed++)
            {
                var fx = new CokFightFixture(seed: seed);
                var fight = fx.Create();
                var log = new Logged((FightSpells)fight.Spells);
                fight.Spells = log;
                var me = fx.Monsters[0];
                me.Items.Clear();
                me.Items.Add(Item(type, 3, 15, 0)); // charges 3 / a first spell; power 15 / a second one: Magic Missile
                fight.Record(me)[CombatRecord.ItemUseAllowed] = 1;
                new MonsterAi(fx.Kit.AiSteps).UseItem(fight, me);
                used += log.Used is null ? 0 : 1;
            }
            return used;
        }
        Assert.True(Uses(0x01) > 0);
        Assert.Equal(0, Uses(0x27));
        Assert.Equal(0, Uses(0x28));
    }
}
