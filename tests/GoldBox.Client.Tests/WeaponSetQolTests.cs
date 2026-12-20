using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Explore;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// The WEAPON SETS option in the Client (user s86; docs/qol-plan.md "Melee and missile weapons"): the engine save's
/// <c>weaponSets</c> section, the Items page's mark keys, the set letters, the sheet's second weapon line and FIRE's
/// place on the fight menu. Off: none of it shows. In the non-parallel collection: the option is static.
/// </summary>
public class WeaponSetQolTests
{
    private const byte Sword = 5, Shield = 12, LongBow = 43, Arrows = 0x49;

    private static BaseItemTable Items()
    {
        var t = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        t.Set(Sword, 1, 1); t.Set(Sword, 9, 1); t.Set(Sword, 10, 8); t.Set(Sword, 13, 0xFF);
        t.Set(Shield, BaseItemTable.Slot, 1); t.Set(Shield, 1, 1); t.Set(Shield, 13, 0xFF);
        t.Set(LongBow, 1, 2); t.Set(LongBow, 9, 1); t.Set(LongBow, 10, 6); t.Set(LongBow, 13, 0xFF);
        t.Set(LongBow, BaseItemTable.Range, 22); t.Set(LongBow, BaseItemTable.Flags, 0x0B); t.Set(LongBow, BaseItemTable.RateOfFire, 4);
        t.Set(Arrows, BaseItemTable.Slot, 10); t.Set(Arrows, 13, 0xFF);
        return t;
    }

    private static byte[] Item(byte type, bool readied)
    {
        var it = new byte[EclCharacter.ItemRecordSize];
        it[0x2E] = type;
        it[0x34] = (byte)(readied ? 1 : 0);
        it[0x39] = 1;
        return it;
    }

    private static EclCharacter Fighter(string name = "BRIN")
    {
        var c = new EclCharacter { Name = name };
        c[CreatureField.ItemUsability] = 0xFF;
        c[CreatureField.BaseDice] = 1;
        c[CreatureField.BaseSides] = 2;
        c.Items.Add(Item(Sword, true));
        c.Items.Add(Item(Shield, true));
        c.Items.Add(Item(LongBow, false));
        c.Items.Add(Item(Arrows, true));
        c[CreatureField.HandsUsed] = 2;
        return c;
    }

    private static void With(bool on, Action body)
    {
        // Weapon sets are standard (s207); off is a module that forbids them (features.weaponSets).
        var old = WeaponSetQol.Allowed;
        WeaponSetQol.Allowed = () => on;
        WeaponSetQol.Marks.Load([]);
        try
        {
            body();
        }
        finally
        {
            WeaponSetQol.Allowed = old;
            WeaponSetQol.Marks.Load([]);
        }
    }

    private static ActionInput Key(Keys k)
    {
        var input = new ActionInput(InputBindings.Defaults());
        input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        return input;
    }

    [Fact]
    public void The_save_section_round_trips_by_name_and_index_and_is_absent_with_no_marks()
    {
        With(true, () =>
        {
            var c = Fighter();
            Assert.Null(WeaponSetQol.Write([c]));
            WeaponSetQol.Marks.Mark(c, c.Items[2], WeaponRole.Missile);
            WeaponSetQol.Marks.Mark(c, c.Items[1], WeaponRole.Shield);
            var node = WeaponSetQol.Write([c]);
            Assert.Equal("""{"members":[{"name":"BRIN","shield":{"index":1,"item":"0C00000000"},"missile":{"index":2,"item":"2B00000000"}}]}""",
                node!.ToJsonString());
            var loaded = Fighter();
            WeaponSetQol.Read(node);
            Assert.Same(loaded.Items[2], WeaponSetQol.Marks.Marked(loaded, WeaponRole.Missile));
            Assert.Same(loaded.Items[1], WeaponSetQol.Marks.Marked(loaded, WeaponRole.Shield));
            WeaponSetQol.Read(null); // a save without the section (older, converted from the DOS files): no marks
            Assert.Null(WeaponSetQol.Marks.Marked(Fighter(), WeaponRole.Missile));
        });
    }

    [Fact]
    public void A_module_that_forbids_weapon_sets_turns_them_off()
    {
        // features.weaponSets (step 18c): the fight menu's sets (FightMenu.WeaponSets) come from Current, null when off
        With(true, () =>
        {
            var old = WeaponSetQol.Allowed;
            try
            {
                Assert.NotNull(WeaponSetQol.Current());
                WeaponSetQol.Allowed = () => false;
                Assert.False(WeaponSetQol.On);
                Assert.Null(WeaponSetQol.Current());
            }
            finally
            {
                WeaponSetQol.Allowed = old;
            }
        });
    }

    [Fact]
    public void The_mark_keys_work_only_with_the_option_on()
    {
        With(false, () => Assert.Null(WeaponSetQol.MarkAction(Key(Keys.M))));
        With(true, () =>
        {
            Assert.Equal(WeaponSetQol.MarkMeleeAction, WeaponSetQol.MarkAction(Key(Keys.M)));
            Assert.Equal(WeaponSetQol.MarkMissileAction, WeaponSetQol.MarkAction(Key(Keys.F)));
            var pad = new ActionInput(InputBindings.Defaults());
            pad.Update(default, new GamePadState(default, default, new GamePadButtons(Buttons.LeftStick), default), default,
                TimeSpan.Zero, _ => null);
            Assert.Equal(WeaponSetQol.MarkCycleAction, WeaponSetQol.MarkAction(pad));
        });
    }

    [Fact]
    public void Marks_follow_the_item_kind_and_toggle_off()
    {
        With(true, () =>
        {
            var c = Fighter();
            var t = Items();
            WeaponSetQol.Apply(c, c.Items[0], WeaponSetQol.MarkMissileAction, t); // a sword is no missile weapon
            Assert.Equal(WeaponRole.None, WeaponSetQol.Marks.Role(c.Items[0]));
            WeaponSetQol.Apply(c, c.Items[1], WeaponSetQol.MarkMeleeAction, t);   // M on a shield: the melee set's shield
            Assert.Equal(WeaponRole.Shield, WeaponSetQol.Marks.Role(c.Items[1]));
            WeaponSetQol.Apply(c, c.Items[1], WeaponSetQol.MarkMeleeAction, t);   // again: cleared
            Assert.Equal(WeaponRole.None, WeaponSetQol.Marks.Role(c.Items[1]));
            // A bow is no melee weapon: M leaves it alone, the step goes missile, none.
            WeaponSetQol.Apply(c, c.Items[2], WeaponSetQol.MarkMeleeAction, t);
            Assert.Equal(WeaponRole.None, WeaponSetQol.Marks.Role(c.Items[2]));
            WeaponSetQol.Apply(c, c.Items[2], WeaponSetQol.MarkCycleAction, t);
            Assert.Equal(WeaponRole.Missile, WeaponSetQol.Marks.Role(c.Items[2]));
            WeaponSetQol.Apply(c, c.Items[2], WeaponSetQol.MarkCycleAction, t);
            Assert.Equal(WeaponRole.None, WeaponSetQol.Marks.Role(c.Items[2]));
            // The sword steps melee, none.
            WeaponSetQol.Apply(c, c.Items[0], WeaponSetQol.MarkCycleAction, t);
            Assert.Equal(WeaponRole.Melee, WeaponSetQol.Marks.Role(c.Items[0]));
            WeaponSetQol.Apply(c, c.Items[0], WeaponSetQol.MarkCycleAction, t);
            Assert.Equal(WeaponRole.None, WeaponSetQol.Marks.Role(c.Items[0]));
            Assert.Equal(new byte[] { Sword, Shield, LongBow, Arrows }, c.Items.Select(i => i[0x2E]));
        });
    }

    [Fact]
    public void The_items_page_shows_the_set_letters_and_the_sets_word_only_with_the_option()
    {
        var c = Fighter();
        var t = Items();
        With(true, () =>
        {
            var page = ItemsPages.Build(new CombatText(), c, c.Items, _ => "X", 0, false,
                it => WeaponSetQol.MarkLetter(c, it, t));
            Assert.Equal([" YES  X (M)", " YES  X (S)", " NO   X (F)", " YES  X"], page.Rows);
            Assert.Contains(page.Texts, x => x.Text == WeaponSetQol.SetsWord && x.Col == WeaponSetQol.SetsColumn && x.Row == 3);
        });
        var off = ItemsPages.Build(new CombatText(), c, c.Items, _ => "X", 0, false);
        Assert.Equal([" YES  X", " YES  X", " NO   X", " YES  X"], off.Rows);
        Assert.DoesNotContain(off.Texts, x => x.Text == WeaponSetQol.SetsWord);
    }

    /// <summary>s211: a member's only melee weapon is the default's pick already, so its mark shows in the brackets
    /// (&lt;M&gt; marked, (M) the default), and M again clears it back to (M).</summary>
    [Fact]
    public void A_mark_on_the_only_weapon_shows_in_angle_brackets()
    {
        var c = Fighter();
        var t = Items();
        With(true, () =>
        {
            string Row(int i) => ItemsPages.Build(new CombatText(), c, c.Items, _ => "X", 0, false,
                it => WeaponSetQol.MarkLetter(c, it, t)).Rows[i];
            Assert.Equal(" YES  X (M)", Row(0));
            WeaponSetQol.Apply(c, c.Items[0], WeaponSetQol.MarkMeleeAction, t);
            Assert.Equal(" YES  X <M>", Row(0));
            WeaponSetQol.Apply(c, c.Items[0], WeaponSetQol.MarkMeleeAction, t);
            Assert.Equal(" YES  X (M)", Row(0));
        });
    }

    [Fact]
    public void The_sheet_shows_the_other_sets_weapon_on_row_19()
    {
        var c = Fighter();
        var t = Items();
        With(true, () =>
        {
            var spare = WeaponSetQol.Spare(c, c.Items[0], t);
            Assert.Equal(("FIRE", c.Items[2]), spare);
            var l = GoldBox.Core.Shell.ShellSheetPage.Cells(SheetRules.Por(new ClientResources(), c, c.Items[0], null, i => i[0x2E] == LongBow ? "LONG BOW" : "SWORD", spare));
            Assert.Contains(l, x => x is { Row: 19, Col: 1, Text: "FIRE" });
            Assert.Contains(l, x => x is { Row: 19, Col: 8, Text: "LONG BOW" });
            Assert.Equal(("MELEE", c.Items[0]), WeaponSetQol.Spare(c, c.Items[2], t));
        });
        With(false, () => Assert.Null(WeaponSetQol.Spare(c, c.Items[0], t)));
    }

    [Fact]
    public void A_click_on_the_fight_sheets_other_weapon_line_readies_that_set()
    {
        With(true, () =>
        {
            var c = Fighter();
            c[FightRules.InPlay] = 1;
            c[FightRules.BaseAttacksPrimary] = 2;
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.Add(c);
            var geo = new GridGeometry();
            geo.Place(c, 1, 1);
            var fight = new Fight(memory, new EncounterState(), Items(), _ => 0, new EndActionsController(), geo);
            fight.RecalculateStats(c);
            var view = new CombatView { Fight = fight };
            var asked = new List<PageRequest>();
            var answers = new Queue<object?>([new ListAnswer(WeaponSetQol.SwapSetAction, 0), new ListAnswer(WeaponSetQol.SwapSetAction, 0),
                new ListAnswer(1, 0)]);
            var chooser = new CombatChooser(q =>
            {
                if (q is PageRequest pr)
                    asked.Add(pr);
                return answers.Dequeue();
            }, view) { Pauses = false };
            chooser.OpenMenu = new FightMenu(fight, c, chooser) { WeaponSets = WeaponSetQol.Current() };
            Assert.Equal(ViewEntry.Exit, chooser.ChooseView(c, [ViewEntry.Items, ViewEntry.Exit]));
            // Sword and shield in hand: the FIRE line is row 19 (the hint moves to 16), a click readies bow and arrows.
            Assert.Equal(GoldBox.Core.Shell.ShellSheetPage.SpareRow, asked[0].SwapRow);
            Assert.Equal(16, view.Page!.HintRow);
            Assert.Equal(3, asked.Count);
            // The second click (MELEE then) gave the sword and shield back.
            Assert.Equal(1, c.Items[0][0x34]);
            Assert.Equal(1, c.Items[1][0x34]);
            Assert.Equal(0, c.Items[2][0x34]);
        });
        // Off: no line, no click.
        With(false, () =>
        {
            var view = new CombatView();
            PageRequest? asked = null;
            var chooser = new CombatChooser(q => { asked ??= q as PageRequest; return new ListAnswer(1, 0); }, view) { Pauses = false };
            chooser.ChooseView(Fighter(), [ViewEntry.Items, ViewEntry.Exit]);
            Assert.Null(asked!.SwapRow);
            Assert.Equal(19, view.Page!.HintRow);
        });
    }

    [Fact]
    public void The_sets_swap_from_the_sheet_one_way_then_back()
    {
        With(true, () =>
        {
            var c = Fighter();
            c[FightRules.InPlay] = 1;
            c[FightRules.BaseAttacksPrimary] = 2;
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.Add(c);
            var geo = new GridGeometry();
            geo.Place(c, 1, 1);
            var fight = new Fight(memory, new EncounterState(), Items(), _ => 0, new EndActionsController(), geo);
            fight.RecalculateStats(c);
            var view = new CombatView { Fight = fight };
            var spares = new List<string?>();
            var answers = new Queue<object?>([new ListAnswer(WeaponSetQol.SwapSetAction, 0), new ListAnswer(1, 0)]);
            var chooser = new CombatChooser(q =>
            {
                spares.Add(view.Page?.Texts.FirstOrDefault(t => t is { Row: 19, Col: 1 }).Text);
                return answers.Dequeue();
            }, view) { Pauses = false };
            chooser.OpenMenu = new FightMenu(fight, c, chooser) { WeaponSets = WeaponSetQol.Current() };
            chooser.ChooseView(c, [ViewEntry.Items, ViewEntry.Exit]);
            Assert.Equal(["FIRE", "MELEE"], spares);
            Assert.Equal(1, c.Items[2][0x34]);                  // the bow in hand
            Assert.Equal(0, c.Items[0][0x34]);
        });
    }

    [Fact]
    public void Fire_stands_after_aim_on_the_first_row_of_the_line_which_fits_40_columns()
    {
        FightCommand[] full = [FightCommand.Move, FightCommand.Aim, FightCommand.Fire, FightCommand.Use, FightCommand.Cast,
            FightCommand.Turn, FightCommand.Guard, FightCommand.Quick, FightCommand.Delay, FightCommand.Bandage,
            FightCommand.View, FightCommand.Speed, FightCommand.End];
        int second = CombatChooser.SecondRow(full)!.Value;
        Assert.True(string.Join(' ', full[..second].Select(CombatChooser.Word)).Length <= 40);
        Assert.True(string.Join(' ', full[second..].Select(CombatChooser.Word)).Length <= 40);
        Assert.Equal("FIRE", CombatChooser.Word(FightCommand.Fire));
        // the hotkeys (first letters) are all different
        Assert.Equal(full.Length, full.Select(e => CombatChooser.Word(e)[0]).Distinct().Count());
    }
}
