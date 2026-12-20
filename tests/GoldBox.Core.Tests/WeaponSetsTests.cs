using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// QoL option WEAPON SETS (user s86; docs/qol-plan.md "Melee and missile weapons"): the sets (marks or 0xBF8A's
/// defaults), the swaps through Ready 0x2250A, FIRE's show rule, and the marks' save form. Off = no
/// <see cref="WeaponSets"/> on the menu, the original.
/// </summary>
public class WeaponSetsTests
{
    private const byte Sword = 5, Shield = 12, Spear = 31, LongBow = 43, Arrows = 0x49, Dagger = 8,
        HeavyCrossbow = 45, LightCrossbow = 46, Bolts = 0x1C;

    private static BaseItemTable Items()
    {
        var t = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        void Weapon(byte type, byte hands, byte dice, byte sides, byte range = 0, byte flags = 0, byte rof = 2)
        {
            t.Set(type, BaseItemTable.Slot, 0);
            t.Set(type, 1, hands);
            t.Set(type, 9, dice);
            t.Set(type, 10, sides);
            t.Set(type, BaseItemTable.Range, range);
            t.Set(type, BaseItemTable.Flags, flags);
            t.Set(type, BaseItemTable.RateOfFire, rof);
            t.Set(type, 13, 0xFF);
        }
        Weapon(Sword, 1, 1, 8);
        Weapon(Dagger, 1, 1, 4);
        Weapon(Spear, 2, 1, 6, range: 4, flags: 0x14);
        Weapon(LongBow, 2, 1, 6, range: 22, flags: 0x0B, rof: 4);
        // PoR's ITEMS (v1.3): the Heavy Crossbow (word 45) is flagged 0x0F, arrows (bit 0) not bolts (bit 7), at a bow's
        // rate; the Light Crossbow 0x8A, bolts.
        Weapon(HeavyCrossbow, 2, 1, 4, range: 20, flags: 0x0F, rof: 4);
        Weapon(LightCrossbow, 2, 1, 4, range: 19, flags: 0x8A, rof: 2);
        t.Set(Bolts, BaseItemTable.Slot, 10);
        t.Set(Bolts, 13, 0xFF);
        t.Set(Shield, BaseItemTable.Slot, 1);
        t.Set(Shield, 1, 1);
        t.Set(Shield, 13, 0xFF);
        t.Set(Arrows, BaseItemTable.Slot, 10);
        t.Set(Arrows, 13, 0xFF);
        return t;
    }

    private static byte[] Item(byte type, bool readied, byte count = 1, bool cursed = false)
    {
        var it = new byte[EclCharacter.ItemRecordSize];
        it[0x2E] = type;
        it[0x34] = (byte)(readied ? 1 : 0);
        it[0x36] = (byte)(cursed ? 1 : 0);
        it[0x39] = count;
        return it;
    }

    private static EclCharacter Fighter(string name, params byte[][] items) => Fighter(false, name, items);

    private static EclCharacter Fighter(bool pod, string name, params byte[][] items)
    {
        var c = pod ? new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod) { Name = name } : new EclCharacter { Name = name };
        c[FightRules.InPlay] = 1;
        c[FightRules.BaseAttacksPrimary] = 2;
        c[CreatureField.ItemUsability] = 0xFF;
        c[CreatureField.BaseDice] = 1;
        c[CreatureField.BaseSides] = 2;
        foreach (var it in items)
            c.Items.Add(it);
        return c;
    }

    private static (Fight F, GridGeometry G) FightWith(params (EclCharacter C, int X, int Y)[] who) => FightWith(false, who);

    private static (Fight F, GridGeometry G) FightWith(bool pod, params (EclCharacter C, int X, int Y)[] who)
    {
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        var geo = new GridGeometry();
        var state = new EncounterState();
        foreach (var (c, x, y) in who)
        {
            memory.Party.Members.Add(c);
            geo.Place(c, x, y);
            if (c[FightRules.Hostile] != 0)
                state.NotParty.Add(c);
        }
        var f = new Fight(memory, state, Items(), _ => 0, new EndActionsController(), geo) { Pod = pod };
        foreach (var (c, _, _) in who)
            f.RecalculateStats(c);
        return (f, geo);
    }

    private static EclCharacter Orc()
    {
        var o = new EclCharacter { Name = "ORC" };
        o[FightRules.InPlay] = 1;
        o[FightRules.Hostile] = 1;
        return o;
    }

    private static bool Readied(byte[] it) => it[0x34] != 0;

    [Fact]
    public void With_no_marks_the_sets_are_the_originals_best_weapon_picks()
    {
        var sword = Item(Sword, true);
        var shield = Item(Shield, true);
        var bow = Item(LongBow, false);
        var c = Fighter("A", Item(Dagger, false), sword, shield, bow, Item(Arrows, true, 20));
        var (f, _) = FightWith((c, 1, 1));
        var sets = new WeaponSets(new WeaponSetMarks()).Sets(f.Items, c);
        Assert.Same(sword, sets.Melee);
        Assert.Same(shield, sets.Shield);
        Assert.Same(bow, sets.Missile);
    }

    [Fact]
    public void A_mark_overrides_the_default_and_is_kept_off_the_record_bytes()
    {
        var dagger = Item(Dagger, false);
        var c = Fighter("A", dagger, Item(Sword, true), Item(LongBow, false));
        var raw = (byte[])dagger.Clone();
        var ws = new WeaponSets(new WeaponSetMarks());
        ws.Marks.Mark(c, dagger, WeaponRole.Melee);
        var (f, _) = FightWith((c, 1, 1));
        Assert.Same(dagger, ws.Sets(f.Items, c).Melee);
        Assert.Equal(raw, dagger); // nothing of the mark in the record (DOS exports write the record bytes only)
        // A second melee mark moves the mark; None clears it.
        ws.Marks.Mark(c, c.Items[1], WeaponRole.Melee);
        Assert.Equal(WeaponRole.None, ws.Marks.Role(dagger));
        ws.Marks.Mark(c, c.Items[1], WeaponRole.None);
        Assert.Null(ws.Marks.Marked(c, WeaponRole.Melee));
    }

    /// <summary>
    /// The s86 `[?]` read (s136): PoR's Heavy Crossbow (type 45, flags 0x0F) takes the arrows slot, as the program's
    /// own ammunition routine START 0x3A2B does for Aim (<see cref="FightRules.FindRangedAmmo"/>): the swap readies
    /// arrows for it and bolts are no ammunition for it; the Light Crossbow (0x8A) takes the bolts slot. Matches the
    /// program (s126 (a): which ammunition a weapon shoots is play).
    /// </summary>
    [Fact]
    public void The_heavy_crossbow_shoots_arrows_as_the_program_and_the_light_one_bolts()
    {
        var heavy = Item(HeavyCrossbow, false);
        var arrows = Item(Arrows, false, 20);
        var bolts = Item(Bolts, false, 20);
        var c = Fighter("A", Item(Sword, true), heavy, bolts, arrows);
        var (f, _) = FightWith((c, 1, 1), (Orc(), 8, 8));
        var ws = new WeaponSets(new WeaponSetMarks());
        Assert.True(WeaponSets.AmmoFor(f.Items, c, heavy, out var ammo, out var toReady));
        Assert.Same(arrows, ammo);
        Assert.Same(arrows, toReady);
        Assert.True(ws.ReadyMissile(f, c));
        Assert.True(Readied(heavy) && Readied(arrows));
        Assert.False(Readied(bolts));
        Assert.True(FightRules.FindRangedAmmo(c, f.Items, out var shot));
        Assert.Same(arrows, shot);

        var heavy2 = Item(HeavyCrossbow, false);
        var d = Fighter("B", Item(Sword, true), heavy2, Item(Bolts, false, 20));
        var (g, _) = FightWith((d, 1, 1), (Orc(), 8, 8));
        Assert.False(WeaponSets.AmmoFor(g.Items, d, heavy2, out _, out _));
        Assert.False(ws.FireOffered(g, d));

        var light = Item(LightCrossbow, false);
        var lightBolts = Item(Bolts, false, 20);
        var e = Fighter("C", Item(Sword, true), light, lightBolts, Item(Arrows, false, 20));
        var (h, _) = FightWith((e, 1, 1), (Orc(), 8, 8));
        Assert.True(WeaponSets.AmmoFor(h.Items, e, light, out var lightAmmo, out _));
        Assert.Same(lightBolts, lightAmmo);
    }

    [Fact]
    public void Sword_and_shield_swap_to_the_bow_and_back_with_the_arrows_readied_throughout()
    {
        var sword = Item(Sword, true);
        var shield = Item(Shield, true);
        var bow = Item(LongBow, false);
        var arrows = Item(Arrows, true, 20);
        var c = Fighter("A", sword, shield, bow, arrows);
        var (f, _) = FightWith((c, 1, 1), (Orc(), 8, 8));
        var ws = new WeaponSets(new WeaponSetMarks());
        Assert.True(ws.FireOffered(f, c));
        Assert.True(ws.ReadyMissile(f, c));
        Assert.True(Readied(bow) && Readied(arrows));
        Assert.False(Readied(sword) || Readied(shield));
        Assert.Equal(2, c[CreatureField.HandsUsed]);
        Assert.Equal(2, c[CreatureField.Attacks]); // 0x1351E: the bow's rate (4 halves, even round), before an attack
        Assert.True(ws.ReadyMelee(f, c));
        Assert.True(Readied(sword) && Readied(shield) && Readied(arrows));
        Assert.False(Readied(bow));
        Assert.Equal(2, c[CreatureField.HandsUsed]);
    }

    [Fact]
    public void Arrows_in_the_pack_are_readied_by_the_swap_and_count_for_fire()
    {
        var arrows = Item(Arrows, false, 10);
        var c = Fighter("A", Item(Sword, true), Item(LongBow, false), arrows);
        var (f, _) = FightWith((c, 1, 1));
        var ws = new WeaponSets(new WeaponSetMarks());
        Assert.True(ws.FireOffered(f, c));
        Assert.True(ws.ReadyMissile(f, c));
        Assert.True(Readied(arrows));
    }

    [Fact]
    public void A_cursed_weapon_in_hand_blocks_the_swap_with_the_originals_message()
    {
        var sword = Item(Sword, true, cursed: true);
        var bow = Item(LongBow, false);
        var c = Fighter("A", sword, bow, Item(Arrows, true, 20));
        var (f, _) = FightWith((c, 1, 1));
        var notices = new List<(ItemNotice N, byte[]? It)>();
        var ws = new WeaponSets(new WeaponSetMarks()) { Notice = (_, n, it) => notices.Add((n, it)) };
        Assert.False(ws.ReadyMissile(f, c));
        Assert.Equal([(ItemNotice.Cursed, sword)], notices);
        Assert.True(Readied(sword));
        Assert.False(Readied(bow));
    }

    [Fact]
    public void A_cursed_shield_blocks_a_two_handed_bow_and_nothing_changes()
    {
        var sword = Item(Sword, true);
        var shield = Item(Shield, true, cursed: true);
        var bow = Item(LongBow, false);
        var c = Fighter("A", sword, shield, bow, Item(Arrows, true, 20));
        var (f, _) = FightWith((c, 1, 1));
        var notices = new List<ItemNotice>();
        var ws = new WeaponSets(new WeaponSetMarks()) { Notice = (_, n, _) => notices.Add(n) };
        Assert.False(ws.ReadyMissile(f, c));
        Assert.Equal([ItemNotice.Cursed], notices);
        Assert.True(Readied(sword) && Readied(shield));
        Assert.False(Readied(bow));
    }

    [Fact]
    public void A_bow_the_class_cannot_use_is_refused_and_the_sword_and_shield_go_back()
    {
        var sword = Item(Sword, true);
        var shield = Item(Shield, true);
        var bow = Item(LongBow, false);
        var c = Fighter("A", sword, shield, bow, Item(Arrows, true, 20));
        var (f, _) = FightWith((c, 1, 1));
        f.Items.Set(LongBow, 13, 0); // no class may use it; marked by the player all the same
        var notices = new List<ItemNotice>();
        var ws = new WeaponSets(new WeaponSetMarks()) { Notice = (_, n, _) => notices.Add(n) };
        ws.Marks.Mark(c, bow, WeaponRole.Missile);
        Assert.False(ws.ReadyMissile(f, c));
        Assert.Equal([ItemNotice.WrongClass], notices);
        Assert.True(Readied(sword) && Readied(shield));
        Assert.False(Readied(bow));
        Assert.Equal(2, c[CreatureField.HandsUsed]);
    }

    [Fact]
    public void A_two_handed_melee_weapon_leaves_the_shield_off()
    {
        var spear = Item(Spear, false);
        var shield = Item(Shield, false);
        var bow = Item(LongBow, true);
        var c = Fighter("A", spear, shield, bow, Item(Arrows, true, 20));
        var (f, _) = FightWith((c, 1, 1), (Orc(), 2, 1));
        var ws = new WeaponSets(new WeaponSetMarks());
        ws.Marks.Mark(c, spear, WeaponRole.Melee);
        ws.Marks.Mark(c, shield, WeaponRole.Shield);
        Assert.True(ws.ReadyMelee(f, c));
        Assert.True(Readied(spear));
        Assert.False(Readied(shield) || Readied(bow));
        Assert.Equal(2, c[CreatureField.HandsUsed]);
    }

    [Fact]
    public void A_bow_marked_melee_is_not_taken_as_the_melee_weapon()
    {
        var sword = Item(Sword, true);
        var bow = Item(LongBow, false);
        var c = Fighter("A", sword, bow, Item(Arrows, true, 20));
        var (f, _) = FightWith((c, 1, 1));
        var ws = new WeaponSets(new WeaponSetMarks());
        ws.Marks.Mark(c, bow, WeaponRole.Melee);
        var sets = ws.Sets(f.Items, c);
        Assert.Same(sword, sets.Melee); // a bow cannot strike next to an enemy: the default stands
        Assert.Same(bow, sets.Missile);
    }

    [Fact]
    public void A_thrown_melee_weapon_needs_no_fire()
    {
        // The spear is the best melee weapon and the best ranged one: both sets are the spear, so FIRE is not shown
        // (Aim throws it at range and strikes with it next to an enemy).
        var c = Fighter("A", Item(Spear, true));
        var (f, _) = FightWith((c, 1, 1), (Orc(), 6, 1));
        var ws = new WeaponSets(new WeaponSetMarks());
        var sets = ws.Sets(f.Items, c);
        Assert.Same(sets.Melee, sets.Missile);
        Assert.False(ws.FireOffered(f, c));
    }

    [Fact]
    public void Fire_is_hidden_next_to_an_enemy_and_without_ammunition()
    {
        var c = Fighter("A", Item(Sword, true), Item(LongBow, false), Item(Arrows, true, 20));
        var orc = Orc();
        var (f, g) = FightWith((c, 1, 1), (orc, 2, 2));
        var ws = new WeaponSets(new WeaponSetMarks());
        Assert.False(ws.FireOffered(f, c)); // an enemy adjacent: a bow cannot shoot (0x1529B)
        g.Place(orc, 6, 6);
        Assert.True(ws.FireOffered(f, c));
        c.Items.RemoveAt(2); // no arrows
        Assert.False(ws.FireOffered(f, c));
    }

    [Fact]
    public void The_menu_shows_fire_after_aim_only_with_the_option()
    {
        var c = Fighter("A", Item(Sword, true), Item(LongBow, false), Item(Arrows, true, 20));
        var (f, _) = FightWith((c, 1, 1), (Orc(), 7, 7));
        f.Record(c)[CombatRecord.Movement] = 0;
        var off = new FightMenu(f, c, new NullChooser());
        Assert.DoesNotContain(FightCommand.Fire, off.Entries());
        var on = new FightMenu(f, c, new NullChooser()) { WeaponSets = new WeaponSets(new WeaponSetMarks()) };
        var e = on.Entries();
        Assert.Equal(e.ToList().IndexOf(FightCommand.Aim) + 1, e.ToList().IndexOf(FightCommand.Fire));
    }

    /// <summary>PoD (s211): FIRE sits right after Aim on PoD's line too, as our code 12 past the program's twelve words,
    /// only with the option; picking it readies the missile set.</summary>
    [Fact]
    public void Pod_shows_fire_after_aim_only_with_the_option()
    {
        var bow = Item(LongBow, false);
        var c = Fighter(true, "A", Item(Sword, true), bow, Item(Arrows, true, 20));
        var (f, _) = FightWith(true, (c, 1, 1), (Orc(), 7, 7));
        Assert.DoesNotContain(FightMenu.PodFire, new FightMenu(f, c, new NullChooser()).PodEntries());
        var on = new FightMenu(f, c, new NullChooser()) { WeaponSets = new WeaponSets(new WeaponSetMarks()) };
        var e = on.PodEntries();
        Assert.Equal(e.IndexOf(FightMenu.PodAim) + 1, e.IndexOf(FightMenu.PodFire));
        Assert.Equal(FightMenu.PodFire, FightMenu.PodCode(FightCommand.Fire));
    }

    /// <summary>A game with its own in-fight Ready (PoD's tpov_00aa:1845, set as <see cref="Fight.ReadyItem"/>) does the
    /// swap's readying through it, not through PoR's 0x2250A.</summary>
    [Fact]
    public void The_swap_readies_through_the_games_own_ready()
    {
        var bow = Item(LongBow, false);
        var c = Fighter("A", Item(Sword, true), bow, Item(Arrows, true, 20));
        var (f, _) = FightWith((c, 1, 1), (Orc(), 7, 7));
        var seen = new List<byte[]>();
        f.ReadyItem = (who, it) => { seen.Add(it); return ItemCommands.Ready(f.Items, who, it, FightItemScreens.InFight, null); };
        Assert.True(new WeaponSets(new WeaponSetMarks()).ReadyMissile(f, c));
        Assert.Contains(bow, seen);
        Assert.True(Readied(bow));
    }

    [Fact]
    public void Aim_next_to_an_enemy_with_the_bow_in_hand_readies_the_melee_set()
    {
        var sword = Item(Sword, false);
        var bow = Item(LongBow, true);
        var c = Fighter("A", sword, bow, Item(Arrows, true, 20));
        var (f, _) = FightWith((c, 1, 1), (Orc(), 2, 1));
        var menu = new FightMenu(f, c, new NullChooser()) { WeaponSets = new WeaponSets(new WeaponSetMarks()) };
        menu.Perform(FightCommand.Aim); // the chooser exits the aim at once
        Assert.True(Readied(sword));
        Assert.False(Readied(bow));
        // Without the option nothing is swapped.
        var c2 = Fighter("B", Item(Sword, false), Item(LongBow, true), Item(Arrows, true, 20));
        var (f2, _) = FightWith((c2, 1, 1), (Orc(), 2, 1));
        new FightMenu(f2, c2, new NullChooser()).Perform(FightCommand.Aim);
        Assert.True(Readied(c2.Items[1]));
    }

    [Fact]
    public void Marks_round_trip_through_the_save_form_by_name_and_index_and_survive_a_sort()
    {
        var dagger = Item(Dagger, false);
        var bow = Item(LongBow, false);
        var c = Fighter("BRIN", Item(Sword, true), dagger, bow);
        var marks = new WeaponSetMarks();
        marks.Mark(c, dagger, WeaponRole.Melee);
        marks.Mark(c, bow, WeaponRole.Missile);
        c.Items.Reverse(); // a sort keeps the marks (they are on the records)
        Assert.Same(dagger, marks.Marked(c, WeaponRole.Melee));
        var saved = marks.Snapshot([c]);
        Assert.Equal([new WeaponSetMarks.MemberMarks("BRIN", new(1, WeaponSetMarks.KeyOf(dagger)), null,
            new(0, WeaponSetMarks.KeyOf(bow)))], saved);
        // A load onto a fresh party (new records, same order).
        var copy = Fighter("BRIN", [.. c.Items.Select(i => (byte[])i.Clone())]);
        var loaded = new WeaponSetMarks();
        loaded.Load(saved);
        Assert.Same(copy.Items[1], loaded.Marked(copy, WeaponRole.Melee));
        Assert.Same(copy.Items[0], loaded.Marked(copy, WeaponRole.Missile));
        // A pack re-sorted (or changed) after the load and before the member is first looked at: the keys find the items.
        var sorted = Fighter("BRIN", [.. c.Items.Select(i => (byte[])i.Clone())]);
        sorted.Items.Reverse();
        var resorted = new WeaponSetMarks();
        resorted.Load(saved);
        Assert.Equal(Dagger, resorted.Marked(sorted, WeaponRole.Melee)![0x2E]);
        Assert.Equal(LongBow, resorted.Marked(sorted, WeaponRole.Missile)![0x2E]);
        // A marked item gone since: that mark is dropped (the default applies).
        var lost = Fighter("BRIN", [.. c.Items.Where(i => i[0x2E] != LongBow).Select(i => (byte[])i.Clone())]);
        var dropped = new WeaponSetMarks();
        dropped.Load(saved);
        Assert.Null(dropped.Marked(lost, WeaponRole.Missile));
        Assert.Equal(Dagger, dropped.Marked(lost, WeaponRole.Melee)![0x2E]);
        // Members not met since the load keep their marks in the next save.
        var again = new WeaponSetMarks();
        again.Load(saved);
        Assert.Equal(saved, again.Snapshot([]));
    }

    private sealed class NullChooser : IFightMenuChooser
    {
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => FightCommand.End;
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => default;
        public AimKey ChooseAim(FightMenu menu, AimView view) => AimKey.Exit;
        public bool ConfirmFlee(FightMenu menu) => false;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => false;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
    }
}
