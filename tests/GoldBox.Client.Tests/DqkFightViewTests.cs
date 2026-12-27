using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Qol;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>The fight's view follows the fighters in a Dark Queen fight (Pools of Darkness runs the same code), and the
/// automap's export holds the whole of a long map.</summary>
[Collection("PodHostScreens")]
public sealed class DqkFightViewTests
{
    private sealed class Left : Exception;

    private static void Fought(Action<Fight, CombatMap, CombatView, CombatChooser> run, Func<byte>? aiKey = null)
    {
        var dir = TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => DqkImporter.Import(g, o)).Dir;
        var module = DqkModule.Open(ClientOptions.Parse(["--module", dir]), null, Path.GetTempPath())!;
        module.Attach(null);
        using var runner = new ScriptRunner();
        PodGame game = null!;
        game = module.NewGame(module.NewPlayer(runner, () => game, new MenuHighlight()), 1,
            module.SavePath("A", Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves")));
        for (int k = 0; k < 2; k++)
        {
            var m = game.LoadMonster(1, 1, 8)!;
            game.Memory.Party!.Members.Add(m);
            game.Vm.PodMonsters.Add(m);
        }
        var before = PodHostScreens.RunFight;
        var oldKey = PodHostScreens.AiKey;
        var oldChooser = PodHostScreens.Chooser;
        var view = new CombatView { Speed = 0 };
        var player = new CombatChooser(_ => null, view);
        PodHostScreens.Chooser = player;
        PodHostScreens.AiKey = aiKey;
        bool ran = false;
        PodHostScreens.RunFight = f =>
        {
            ran = true;
            view.Fight = f;
            run(f, (CombatMap)f.Map!, view, player);
            throw new Left(); // what follows a fight asks the player, and nobody answers here
        };
        try
        {
            PodHostScreens.Fight(game);
        }
        catch (Left)
        {
        }
        finally
        {
            PodHostScreens.RunFight = before;
            PodHostScreens.AiKey = oldKey;
            PodHostScreens.Chooser = oldChooser;
        }
        Assert.True(ran);
    }

    private static void Origin(CombatMap map, int x, int y)
    {
        (map.Arena.ViewX, map.Arena.ViewY) = ((sbyte)x, (sbyte)y);
        map.PodSquares.ScreenOffsets();
    }

    private static ActionInput Press(Keys key)
    {
        var input = new ActionInput(InputBindings.Defaults());
        input.Update(new KeyboardState(key), default, default, TimeSpan.Zero, _ => null);
        return input;
    }

    [DqkFact]
    public void Aim_and_the_cursor_use_the_marked_target_letter() => Fought((f, map, view, _) =>
    {
        // Two entries start with Z. The second marks L instead.
        var text = new CombatText(PodModule.FightTexts(new Dictionary<string, string>
        {
            ["PodCombat.AimMenu"] = "W Z F abcL M E",
        }));
        var member = f.List.First(map.OnMap);
        var (x, y) = map.Position(member);
        using var runner = new ScriptRunner();
        var screen = new CombatScreen(view, new CombatArt(), new TextFont(new byte[64 * 8]), runner, text, _ => null);
        var player = new CombatChooser(runner.Ask, view) { Text = text, Pauses = false };
        var menu = new FightMenu(f, member, player);
        AimKey? aim = null;
        ManualInput? cursor = null;
        runner.Start(() =>
        {
            aim = player.ChooseAim(menu, new AimView(member, 0, 1, true));
            cursor = player.ChooseManual(menu, new ManualView(x, y, member, 0, 1, true, true));
        });
        Assert.IsType<ChoiceRequest>(runner.Pending);
        screen.Update(Press(Keys.L));
        Assert.Equal(AimKey.Target, aim);
        Assert.IsType<CombatCursorRequest>(runner.Pending);
        screen.Update(Press(Keys.L));
        Assert.Equal(ManualInput.Target, cursor);
    });

    [DqkFact]
    public void Space_restores_every_player_from_Quick_during_the_AI_turn_and_at_the_party_menu()
    {
        CombatScreen? screen = null;
        Fought((f, map, view, _) =>
        {
            var party = f.List.Where(c => c.Pools[PodAi.Npc] < 0x80).ToArray();
            var foe = f.List.First(c => c.Pools[PodAi.Npc] >= 0x80);
            Assert.True(party.Length >= 3);
            using var runner = new ScriptRunner();
            screen = new CombatScreen(view, new CombatArt(), new TextFont(new byte[177 * 8]), runner, new CombatText(), _ => null);

            var controller = Assert.IsType<MenuController>(f.Controller);
            var ai = Assert.IsType<PodAi>(Assert.IsType<MonsterAi>(controller.Ai).PodTurn);
            foe.Pools[PodAi.Auto] = 1;
            var inactive = party[^1];
            inactive.Pools[PodAi.Status] = 1; // the AI key check skips a downed member
            foreach (var actor in new[] { foe, party[0] })
            {
                foreach (var c in party)
                    FightMenu.MakeQuick(f, c);
                var duringTurn = Press(Keys.Space);
                duringTurn.ReadingKeys(false);
                screen.Update(duringTurn);
                Assert.Equal(actor == party[0], ai.Keys(actor));
                Assert.All(party.SkipLast(1), c => Assert.Equal(0, c.Pools[PodAi.Auto]));
                Assert.Equal(1, inactive.Pools[PodAi.Auto]);
                Assert.Equal(1, foe.Pools[PodAi.Auto]);
            }

            // Unlike the AI check, the turn menu's MANUAL command clears every non-NPC record, even status 1.
            foreach (var c in party.Skip(1))
                FightMenu.MakeQuick(f, c);
            var player = new CombatChooser(runner.Ask, view) { Pauses = false };
            var menu = new FightMenu(f, party[0], player);
            runner.Start(menu.PodRun);
            Assert.IsType<ChoiceRequest>(runner.Pending);
            screen.Update(Press(Keys.Space));
            Assert.IsType<ChoiceRequest>(runner.Pending);
            Assert.All(party, c => Assert.Equal(0, c.Pools[PodAi.Auto]));
            Assert.Equal(1, foe.Pools[PodAi.Auto]);
        }, () => screen?.TakeAiKey() ?? 0);
    }

    [DqkFact]
    public void Spell_messages_and_effect_frames_follow_their_respective_speed_controls() => Fought((f, map, view, _) =>
    {
        var member = f.List.First(map.OnMap);
        var (x, y) = map.Position(member);
        using var runner = new ScriptRunner();
        var player = new CombatChooser(runner.Ask, view) { Typing = () => false };
        List<DelayRequest> Play(byte speed, AnimationSpeed animation)
        {
            view.Speed = speed;
            runner.AnimationSpeed = animation;
            runner.Start(() =>
            {
                player.SpellEvent(member, 1, EffectEvent.BeginsCasting);
                player.Flight(FlightAnimation.Spell(x, y, x + 2, y));
                player.SpellEvent(member, 1, EffectEvent.SpellMagicDispelled);
            });
            List<DelayRequest> waits = [];
            while (runner.Pending is DelayRequest d)
            {
                waits.Add(d);
                runner.Answer(null);
            }
            Assert.Null(runner.Fault);
            Assert.False(runner.Busy);
            return waits;
        }

        var normal = Play(2, AnimationSpeed.Normal);
        Assert.Contains(normal, d => !d.Animation && d.Duration == ShellTiming.Message(2));
        Assert.Contains(normal, d => d.Animation && d.Chained && d.Duration > TimeSpan.Zero);
        Assert.Equal(12, normal.Count(d => d.Animation && !d.Chained)); // four frames per pass
        var fast = Play(2, AnimationSpeed.Faster);
        Assert.Equal(normal.Select(d => d.Animation ? d.Duration / 2 : d.Duration), fast.Select(d => d.Duration));
        Assert.Equal(4, Play(0, AnimationSpeed.Normal).Count(d => d.Animation && !d.Chained));
        var instant = Play(1, AnimationSpeed.Instant);
        Assert.DoesNotContain(instant, d => d.Animation);
        Assert.Contains(instant, d => d.Duration == ShellTiming.Message(1));
    });

    [DqkFact]
    public void A_large_creature_gets_one_mark_even_when_its_origin_scrolls_out_of_view() => Fought((f, map, view, _) =>
    {
        var foe = f.List.First(c => c[FightRules.Hostile] != 0 && map.OnMap(c));
        int slot = map.Slot(foe);
        map.SetSlotSize(slot, 4); // two by two
        map.SetSlotPosition(slot, 12, 12);
        foe.Effects.Clear();
        foe.Effects.Add([52]);
        var frame = new IndexedFrame(320, 200);
        var art = new CombatArt(); // no terrain or figure blocks
        view.ViewX = view.ViewY = 13;
        art.DrawPodMap(frame, view);
        Assert.Equal(14, frame[12, 10]);
        Assert.Equal(11, frame.Pixels.Count(p => p == 14)); // one star
        frame.Clear();
        view.ViewX = view.ViewY = 12;
        art.DrawPodMap(frame, view);
        Assert.Equal(11, frame.Pixels.Count(p => p == 14));
        frame.Clear();
        view.ViewX = 14;
        art.DrawPodMap(frame, view);
        Assert.DoesNotContain((byte)14, frame.Pixels);
    });

    [Fact]
    public void The_three_map_marks_stack_and_drop_as_the_effects_end()
    {
        var c = new EclCharacter();
        var frame = new IndexedFrame(24, 24);
        c.Effects.AddRange([[106], [130], [50], [112], [63]]);
        CombatArt.DrawDqkEffects(frame, c, 0, 0);
        Assert.Equal(14, frame[4, 2]);
        Assert.Equal(12, frame[11, 2]);
        Assert.Equal(11, frame[18, 2]);

        c.Effects.RemoveAll(e => e[0] is 106 or 130);
        frame.Clear(3);
        CombatArt.DrawDqkEffects(frame, c, 0, 0);
        Assert.Equal(12, frame[4, 2]);
        Assert.Equal(11, frame[11, 2]);
        Assert.Equal(3, frame[18, 2]);

        c.Effects.Clear();
        frame.Clear(3);
        CombatArt.DrawDqkEffects(frame, c, 0, 0);
        Assert.All(frame.Pixels, p => Assert.Equal(3, p));
    }

    /// <summary>0x272A3 passes - 1 to the list, which steps down past the headings (0x100D5): the first spell is lit, the first
    /// heading above it in the window.</summary>
    [DqkFact]
    public void The_cast_list_opens_on_the_first_spell() => Fought((f, map, view, _) =>
    {
        ListRequest? shown = null;
        var chooser = new CombatChooser(q =>
        {
            shown = q as ListRequest ?? shown;
            return null;
        }, view);
        var caster = f.List.First(c => c[FightRules.Hostile] == 0 && ((FightSpells)f.Spells!).Castable(f, c).Count > 1);
        Assert.Null(chooser.ChooseSpell(new FightMenu(f, caster, chooser), []));
        Assert.Contains(0, shown!.Labels);
        Assert.True(shown.Rows.Count > 3);
        var page = new ListPage { Shared = new MenuHighlight() };
        page.Sync(shown);
        Assert.Equal((1, 0), (page.SelectedRow, page.Top));
    });

    /// <summary>0x2B615(creature, 2) at a turn's start: a member off the view gets it; a foe nobody sees doesn't
    /// (DS:C3F5).</summary>
    [DqkFact]
    public void A_turn_brings_the_view_to_the_member_but_not_to_an_unseen_foe() => Fought((f, map, view, chooser) =>
    {
        var member = f.List.First(c => c[FightRules.Hostile] == 0 && map.OnMap(c));
        var foe = f.List.First(c => c[FightRules.Hostile] == 1 && map.OnMap(c));
        var (mx, my) = map.Position(member);
        int far = mx > 25 ? 0 : 43;
        Origin(map, far, 0);
        view.Rebuild(far + 3, 3, 3);
        Assert.False(view.InView(mx, my));

        chooser.TurnStarted(foe);
        Assert.Equal((far, 0), (view.ViewX, view.ViewY));

        chooser.TurnStarted(member);
        Assert.InRange(mx - view.ViewX, 1, 5);
        Assert.InRange(my - view.ViewY, 1, 5);
        Assert.True(map.PodSquares.IconInView(true, member)); // the slots' screen offsets came along
    });

    /// <summary>A spell's flight across the map takes the view with it, and the next turn brings it back.</summary>
    [DqkFact]
    public void A_turn_after_a_long_flight_is_in_view() => Fought((f, map, view, chooser) =>
    {
        var member = f.List.First(c => c[FightRules.Hostile] == 0 && map.OnMap(c));
        var (mx, my) = map.Position(member);
        chooser.TurnStarted(member);
        int tx = mx > 25 ? mx - 20 : mx + 20;
        chooser.Flight(FlightAnimation.Bolt(mx, my, tx, my));
        Assert.True(view.InView(tx, my));
        Assert.False(map.PodSquares.IconInView(false, member));
        chooser.TurnStarted(member);
        Assert.True(view.InView(mx, my));
    });

    /// <summary>The export of a 20 x 39 map (Kristophan) and of a 39 x 20 one is as wide and as high as the map.</summary>
    [Theory]
    [InlineData(20, 39)]
    [InlineData(39, 20)]
    public void The_map_export_is_as_big_as_its_map(int width, int height)
    {
        const int cell = 12;
        var map = new AreaMap(new byte[4 * width * height], width, height);
        var f = AutomapSession.ExportFrame(38, map, null, true, null, AutomapOverlay.None);
        Assert.Equal((width * cell + 128, height * cell + 8), (f.Width, f.Height));
        Assert.Equal(AutomapRender.DarkGrey, f[4 + width * cell - 1, 4 + height * cell - 1]); // its last square is drawn
    }
}
