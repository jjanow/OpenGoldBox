using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Client.Tests.Support;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>The read-only info panels (QoL COMBAT INFO and PARTY HUD, docs/info-panels.md).</summary>
public class InfoPanelsUnitTests
{
    private static EclCharacter Member(byte race, int cls, int level, byte str)
    {
        var c = new EclCharacter { Name = "TEST" };
        c[CreatureFacts.Race] = race;
        c[CreatureFacts.Levels + cls] = (byte)level;
        c[CreatureFacts.Abilities] = str;
        return c;
    }

    [Theory]
    [InlineData(2, 2, 5, 16, 5)]    // elf fighter: 5 below Strength 17, 6 with 17, 7 above
    [InlineData(2, 2, 3, 17, 6)]
    [InlineData(2, 2, 1, 18, 7)]
    [InlineData(4, 0, 2, 10, 5)]    // half-elf cleric: 5
    [InlineData(5, 2, 1, 18, 6)]    // halfling fighter: 6 with 18
    [InlineData(1, 2, 7, 17, 8)]    // dwarf fighter: 8 with 17
    public void The_race_limit_is_the_first_level_the_programs_test_stops(byte race, int cls, int level, byte str, int limit)
    {
        var c = Member(race, cls, level, str);
        var before = (byte[])c.Record.Clone();
        Assert.Equal(limit, NextLevel.LimitOf(c, cls));
        Assert.Equal(before, c.Record);   // tried on a copy
    }

    [Fact]
    public void Humans_and_unlimited_classes_have_no_limit()
    {
        Assert.Null(NextLevel.LimitOf(Member(7, 2, 3, 18), 2));
        Assert.Null(NextLevel.LimitOf(Member(2, 5, 3, 10), 5));   // elf magic-user: no limit in START 0x3AF7
    }

    [Fact]
    public void Effects_are_labelled_and_sorted_good_and_bad()
    {
        Assert.Equal(("BLESSED", EffectKind.Good), EffectLabels.Of(1));
        Assert.Equal(("HELD", EffectKind.Bad), EffectLabels.Of(CreatureFacts.HeldEffect));
        Assert.Equal(("ASLEEP", EffectKind.Bad), EffectLabels.Of(CreatureFacts.AsleepEffect));
        Assert.Equal(("EFFECT 5", EffectKind.Neutral), EffectLabels.Of(5));
        Assert.True(EffectLabels.IsResistance(20));
        Assert.False(EffectLabels.IsResistance(1));
        var c = new EclCharacter();
        c.Effects.Add([1, 0, 0, 255, 0, 0, 0, 0, 0]);
        c.Effects.Add([0x34, 5, 0, 1, 0, 0, 0, 0, 0]);
        c.Effects.Add([0x21, 5, 0, 1, 0, 0, 0, 0, 0]);
        Assert.Equal((1, 2), EffectLabels.Count(c));
        Assert.Equal('H', CreatureFacts.Mark(c));
        // Every label fits the page's column and uses only the font's characters (no lower case).
        for (int id = 0; id < 256; id++)
            Assert.Matches("^[A-Z0-9 .,'/+-]{1,14}$", EffectLabels.Of((byte)id).Name);
    }

    [Fact]
    public void Drain_255_is_a_monster_record_not_a_drain()
    {
        var c = new EclCharacter();
        c[CreatureFacts.DrainLevels] = 255;
        Assert.Equal(0, CreatureFacts.Drained(c));
        c[CreatureFacts.DrainLevels] = 2;
        Assert.Equal(2, CreatureFacts.Drained(c));
    }

    [Fact]
    public void Party_hud_is_on_by_default_and_saved_in_the_settings_file()
    {
        var s = new ClientSettings();
        Assert.True(s.PartyHud); // a layout preference, on by default since s207
        s.PartyHud = false;
        var back = ClientSettings.FromJson(s.ToJson());
        Assert.False(back.PartyHud);
        int saved = 0;
        bool? applied = null;
        var h = SettingToggle.PartyHud(back, v => applied = v, () => saved++);
        h.Flip();
        Assert.True(applied);
        Assert.Equal(1, saved);
    }

    [Theory]
    [InlineData(1344, 600, new[] { 128 }, 3, 1)]          // the window the Client opens with PARTY HUD on (scale 3)
    [InlineData(960, 600, new[] { 128 }, 3, 0)]           // no room: the frame alone, as without panels
    [InlineData(1944, 600, new[] { 128, 200 }, 3, 2)]    // HUD and automap side by side (648 × 3)
    [InlineData(1943, 600, new[] { 128, 200 }, 3, 1)]    // room for the first only
    [InlineData(1920, 1080, new[] { 128 }, 5, 0)]         // a maximised 16:9 window: the frame keeps scale 5, no room
    [InlineData(1560, 600, new[] { 200 }, 3, 1)]          // the automap alone, as lane B's rule (520 × 3)
    public void Side_panels_take_the_room_beside_the_frame_in_order(int vw, int vh, int[] widths, int scale, int shown)
    {
        Assert.Equal((scale, shown), GoldBoxGame.PanelLayout(vw, vh, GoldBoxGame.FrameHeight, widths));
    }

    [Fact]
    public void The_pads_guide_button_is_the_party_page_and_y_the_fight_info()
    {
        var i = new ActionInput(InputBindings.Defaults());
        i.Update(default, new GamePadState(default, default, new GamePadButtons(Buttons.BigButton), default), default, TimeSpan.Zero, _ => null);
        Assert.True(i.Pressed(GameAction.PartyInfo));
        Assert.False(i.Pressed(GameAction.CombatInfo));
        var j = new ActionInput(InputBindings.Defaults());
        j.Update(new KeyboardState(Keys.Tab), default, default, TimeSpan.Zero, _ => null);
        Assert.True(j.Pressed(GameAction.PartyInfo) && j.Pressed(GameAction.CombatInfo));
    }

    [Fact]
    public void The_info_keys_do_not_clash_with_the_fight_and_explore_keys()
    {
        var b = InputBindings.Defaults();
        // Tab: no fight or explore action takes it; pad Y is the area map's (not read in a fight); Guide is shared only
        // with the debug monitor (DEBUG TOOLS on, docs/debug-tools.md), Y with the debug keys (the fight's 1 HP gives Y
        // to this page when COMBAT INFO is on; teleport is the automap's).
        foreach (var a in Enum.GetValues<GameAction>().Where(a => a is not (GameAction.CombatInfo or GameAction.PartyInfo)))
        {
            Assert.DoesNotContain("Tab", b.Keys(a));
            if (a != GameAction.DebugMonitor)
                Assert.DoesNotContain("BigButton", b.Buttons(a));
        }
        Assert.Equal(["Y"], b.Buttons(GameAction.CombatInfo));
        Assert.Equal([GameAction.AreaMap, GameAction.CombatInfo, GameAction.DebugEnemiesOneHp, GameAction.DebugTeleport],
            b.ActionsFor(InputDevice.Gamepad, "Y").Order());
    }
}

/// <summary>
/// The info pages in the Client on the player's files: the fight's information page opens on keys, pad and mouse and
/// leaves the fight exactly as it would have gone (the same seed, the same answers: the same records, the same draws),
/// and the party HUD reads the party without writing a byte.
/// </summary>
public class InfoPanelsGameTests
{
    private static string? Dir() => TestRig.PorDir();

    /// <summary>A host with a real screen stack (the rig's explore screen at the bottom).</summary>
    private sealed class StackHost : IScreenHost
    {
        public readonly Stack<IScreen> Screens = new();
        public int Pushes;
        public void Push(IScreen screen)
        {
            Screens.Push(screen);
            Pushes++;
        }
        public void Pop()
        {
            if (Screens.Count > 0)
                Screens.Pop();
        }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private sealed record Rig(ExploreScreen Screen, PorGame Game, ScriptRunner Runner, ActionInput Input, ClientPlayer Player,
        StackHost Host, ClientSettings Settings, ClientResources Resources);

    private static Rig Start(uint seed, bool on)
    {
        var dir = new PorGameDirectory(Dir()!);
        var art = PorViewArt.Load(dir);
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = TestRig.Player(runner, () => game!.Memory);
        player.Chooser.Text = new CombatText(dir.Program());
        player.Chooser.Pauses = false;
        game = PorGame.FromSave(dir, art, dir.Find("SAVGAMA.DAT")!,
            new PorPlayer(player, player, player, player, FightMenu: player.Chooser, QuickFight: true), seed);
        var input = new ActionInput(InputBindings.Defaults());
        var highlight = new MenuHighlight { Index = ExploreScreen.LoadMenuIndex(game.Content.SaveFolder, 'A') };
        var host = new StackHost();
        var settings = new ClientSettings { PartyHud = on };
        var g = game;
        var resources = ClientResources.Load(dir);
        var screen = new ExploreScreen(game, player, runner, host, highlight: highlight)
        {
            Info = new InfoPanels(game.Art.Font, host, resources, () => settings.PartyHud)
            {
                Fight = player.FightView,
                Party = () => g.Memory.Party,
            },
        };
        host.Screens.Push(screen);
        return new Rig(screen, game, runner, input, player, host, settings, resources);
    }

    private static IScreen Top(Rig r) => r.Host.Screens.Peek();

    private static void Press(Rig r, GameAction a)
    {
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        r.Input.Inject(a);
        Top(r).Update(r.Input);
    }

    private static void Key(Rig r, Keys k)
    {
        r.Input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        Top(r).Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
    }

    private static void Pad(Rig r, Buttons b)
    {
        var pressed = new GamePadState(default, default, new GamePadButtons(b), default);
        r.Input.Update(default, pressed, default, TimeSpan.Zero, _ => null);
        Top(r).Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
    }

    private static void Click(Rig r, int x, int y, bool right = false)
    {
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (Top(r).MapClick(new ScreenClick(x, y, right)) is { } a)
            r.Input.Inject(a);
        Top(r).Update(r.Input);
    }

    private static bool AtMainMenu(Rig r) =>
        r.Player.FightView.Active && r.Runner.Pending is ChoiceRequest && r.Player.FightView.Mode == CombatMode.Menu;

    /// <summary>Save A to the goblin fight behind the Slums door (as CombatScreenGameTests.ToFight), with a fixed seed.</summary>
    private static Rig? ToFight(uint seed, bool on)
    {
        var r = Start(seed, on);
        GameAction[] route =
        [
            GameAction.Forward, GameAction.TurnLeft, GameAction.Forward, GameAction.Forward, GameAction.Forward,
            GameAction.TurnRight, GameAction.Forward, GameAction.TurnRight, GameAction.Forward, GameAction.Forward,
            GameAction.Forward, GameAction.Forward, GameAction.Forward, GameAction.TurnLeft, GameAction.Forward,
            GameAction.Forward, GameAction.Forward, GameAction.TurnRight, GameAction.Forward,
        ];
        bool clean = true;
        foreach (var a in route)
        {
            Press(r, a);
            if (r.Runner.Pending is not null && a != route[^1])
                clean = false;
        }
        if (!clean || r.Runner.Pending is not ChoiceRequest door || door.Items[0] != "BASH")
        {
            r.Runner.Dispose();
            return null;
        }
        Press(r, GameAction.Confirm);
        for (int g = 0; g < 50 && r.Runner.Pending is not null && !r.Player.FightView.Active; g++)
            Press(r, GameAction.Confirm);
        if (AtMainMenu(r))
            return r;
        r.Runner.Dispose();
        return null;
    }

    /// <summary>Everything the fight's outcome is made of: every creature's record and effects, the map, the draws.</summary>
    private static string Snapshot(Rig r, Fight fight)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var c in fight.List.Concat(r.Game.Memory.Party?.Members ?? []))
        {
            sb.Append(Convert.ToHexString(c.Record)).Append('|');
            foreach (var e in c.Effects)
                sb.Append(Convert.ToHexString(e)).Append(',');
            sb.Append('|');
            if (fight.Map is CombatMap m)
                sb.Append(m.Position(c)).Append(m.OnMap(c));
            sb.Append('\n');
        }
        sb.Append($"rounds {fight.Rounds} seed {r.Game.Rng.Seed} draws {r.Game.Rng.Draws} ");
        sb.Append($"view {r.Player.FightView.ViewX},{r.Player.FightView.ViewY} pending {r.Runner.Pending?.GetType().Name}");
        return sb.ToString();
    }

    /// <summary>
    /// Plays the fight to its end the same way each time: Move then Escape, Aim and Next then Exit, then everyone on Quick
    /// and no to going on. With <paramref name="look"/> the info page is opened at every request on the way (keys, pad and
    /// mouse in turn), paged, switched to the map, hovered and closed before the same answer is given.
    /// </summary>
    private static (List<string> Steps, string End, int Opened) Play(Rig r, bool look)
    {
        var v = r.Player.FightView;
        var fight = v.Fight!;
        var steps = new List<string>();
        int opened = 0, k = 0;
        void Look()
        {
            if (!look || !v.Active || r.Runner.Pending is null)
                return;
            int depth = r.Host.Screens.Count;
            switch (k++ % 3)
            {
                case 0: Key(r, Keys.Tab); break;
                case 1: Pad(r, Buttons.Y); break;
                default:
                    // The panel's name row, when the combat screen shows it (no list or page over it).
                    if (v.Page is not null || v.KeptList is not null || r.Runner.Pending is ListRequest)
                        Key(r, Keys.Tab);
                    else
                        Click(r, CombatScreen.PanelCol * 8 + 4, 8 + 4);
                    break;
            }
            var page = Assert.IsType<CombatInfoScreen>(Top(r));
            opened++;
            // The party strip reads the same records every frame of the fight.
            Assert.NotNull(new PartyHud(() => r.Game.Art.Font, () => true, () => PartyHud.PartySide(r.Game.Memory.Party, v.Fight),
                () => r.Resources, () => v.Current).Picture());
            var f = new IndexedFrame(320, 200);
            page.Draw(f, r.Input);
            Key(r, Keys.Right);
            Key(r, Keys.Enter);
            Assert.True(page.MapView);
            page.Draw(f, r.Input);
            for (int y = 10; y < 200; y += 6)
                page.Hover(160, y);
            page.Draw(f, r.Input);
            Key(r, Keys.Down);
            Key(r, Keys.Enter);
            page.Draw(f, r.Input);
            if (k % 2 == 0)
                Key(r, Keys.Escape);
            else
                Click(r, 100, 100, right: true);
            Assert.Equal(depth, r.Host.Screens.Count);
        }
        void Do(Action a)
        {
            Look();
            steps.Add($"{r.Runner.Pending?.GetType().Name} {v.Mode} {v.Current?.Name} {v.Shown?.Name}");
            a();
        }
        Do(() => Key(r, Keys.M));
        Do(() => Key(r, Keys.Escape));
        Do(() => Key(r, Keys.A));
        Do(() => Key(r, Keys.N));
        Do(() => Press(r, GameAction.Cancel));
        // The first menus: Guard, or End without it (the monsters get their rounds of attacks and draws), then
        // everyone on Quick.
        int menus = 0;
        for (int g = 0; g < 600 && v.Active; g++)
        {
            if (AtMainMenu(r))
                Do(() => Key(r, menus++ >= 12 ? Keys.Q
                    : r.Runner.Pending is ChoiceRequest line && line.Items.Any(i => i.StartsWith('G')) ? Keys.G : Keys.E));
            else if (r.Runner.Pending is ChoiceRequest { CancelIndex: not null } && v.Mode is CombatMode.Question or CombatMode.Aim)
                Do(() => Press(r, GameAction.Cancel));
            else
                Do(() => Press(r, GameAction.Confirm));
        }
        Assert.False(v.Active);
        return (steps, Snapshot(r, fight), opened);
    }

    [PorFact]
    public void Looking_at_the_fight_with_combat_info_on_changes_nothing_in_it()
    {
        Rig? off = null;
        uint seed = 1;
        for (; seed < 40 && off is null; seed++)
            off = ToFight(seed, on: false);
        Assert.NotNull(off);
        seed--;
        var (stepsOff, endOff, openedOff) = Play(off!, look: false);
        off!.Runner.Dispose();
        Assert.Equal(0, openedOff);

        var on = ToFight(seed, on: true);
        Assert.NotNull(on);
        var (stepsOn, endOn, openedOn) = Play(on!, look: true);
        on!.Runner.Dispose();

        Assert.True(openedOn >= 20 && openedOn * 2 >= stepsOn.Count, $"the page opened {openedOn} times in {stepsOn.Count} steps");
        Assert.Contains(stepsOn, s => s.Contains(" Menu ", StringComparison.Ordinal));
        Assert.Equal(stepsOff, stepsOn);
        Assert.Equal(endOff, endOn);
    }

    [PorFact]
    public void The_combat_page_opens_on_the_aimed_creature_and_shows_its_numbers()
    {
        Rig? r = null;
        for (uint seed = 1; seed < 40 && r is null; seed++)
            r = ToFight(seed, on: true);
        Assert.NotNull(r);
        var v = r!.Player.FightView;
        Key(r, Keys.A);
        Assert.Equal(CombatMode.Aim, v.Mode);
        var aimed = v.Fight!.Map!.At(v.Cursor!.Value.X, v.Cursor.Value.Y);
        Assert.NotNull(aimed);
        Key(r, Keys.Tab);
        var page = Assert.IsType<CombatInfoScreen>(Top(r));
        Assert.Same(aimed, page.Selected);
        Assert.False(page.MapView);
        var f = new IndexedFrame(320, 200);
        page.Draw(f, r.Input);
        // The name in its side's colour (the aim's first candidate may be on the party's side).
        Assert.Contains(f.Pixels.Skip(8 * 320).Take(8 * 320), p => p == (aimed![CreatureFacts.Hostile] != 0 ? Chrome.LightRed : Chrome.Cyan));
        Key(r, Keys.Right);
        Assert.NotSame(aimed, page.Selected);
        // The bottom row's words with the mouse: MAP, then EXIT.
        Click(r, (2 + "<PREV".Length + 2 + "NEXT>".Length + 2) * 8 + 4, 23 * 8 + 4);
        Assert.True(page.MapView);
        page.Draw(f, r.Input);
        Assert.Contains(f.Pixels.Skip(12 * 320).Take(100 * 320), p => p == Chrome.Cyan);   // the party on the arena
        Click(r, (2 + "<PREV".Length + 2 + "NEXT>".Length + 2 + "CREATURE".Length + 2) * 8 + 4, 23 * 8 + 4);
        Assert.IsType<ExploreScreen>(Top(r));
        Assert.Equal(CombatMode.Aim, v.Mode);
        r.Runner.Dispose();
    }

    [PorFact]
    public void The_combat_log_opens_on_every_device_and_holds_what_the_fight_printed()
    {
        Rig? r = null;
        for (uint seed = 1; seed < 40 && r is null; seed++)
            r = ToFight(seed, on: true);
        Assert.NotNull(r);
        using var _ = r!.Runner;
        var v = r.Player.FightView;
        for (int g = 0; g < 200 && v.Active && !(AtMainMenu(r) && v.Log.Entries.Any(e => e.Text.Contains("attacks", StringComparison.OrdinalIgnoreCase))); g++)
            if (AtMainMenu(r))
                Key(r, r.Runner.Pending is ChoiceRequest line && line.Items.Any(i => i.StartsWith('G')) ? Keys.G : Keys.E);
            else
                Press(r, GameAction.Confirm);
        Assert.True(AtMainMenu(r));
        Assert.All(v.Log.Entries, e => Assert.False(string.IsNullOrWhiteSpace(e.Text)));
        // An attack is one line: the attacker, the word, the defender, and what came of it.
        var hit = v.Log.Entries.First(e => e.Text.Contains("attacks", StringComparison.OrdinalIgnoreCase));
        Assert.NotEqual("", hit.Name);
        Assert.Contains(v.Fight!.List, c => hit.Text.Contains(c.NameInText, StringComparison.OrdinalIgnoreCase));
        int kept = v.Log.Entries.Count;
        void Opened()
        {
            Assert.IsType<CombatLogScreen>(Top(r)).Draw(new IndexedFrame(320, 200), r.Input);
            Key(r, Keys.Escape);
            Assert.IsType<ExploreScreen>(Top(r));
            Assert.True(AtMainMenu(r));
        }
        Key(r, Keys.F4);
        Opened();
        Pad(r, Buttons.Start);
        Opened();
        Click(r, CombatScreen.PanelCol * 8 + 4, CombatView.MessageTop * 8 + 4);
        Opened();
        r.Host.Push(r.Screen.QuickMenuEntries().Single(e => e.Label == "COMBAT LOG").Open!()!);
        Opened();
        Assert.Equal(kept, v.Log.Entries.Count);
        v.Log.Add("", 0, "the last fight's");
        r.Player.Chooser.Attach(v.Fight!); // the next fight starts with none
        Assert.Empty(v.Log.Entries);
    }

    [PorFact]
    public void The_party_hud_reads_the_party_and_the_programs_tables_without_writing()
    {
        var r = Start(1, on: true);
        var party = r.Game.Memory.Party!;
        var before = party.Members.Select(m => Convert.ToHexString(m.Record)).ToList();
        var t = r.Resources.Training!;
        foreach (var m in party.Members)
        {
            var n = NextLevel.Of(m, t);
            if (n.Needed is { } need)
                Assert.Equal(t.Threshold(n.Class, n.Level + 1) - CreatureFacts.Experience(m), need);
        }
        var hud = new PartyHud(() => r.Game.Art.Font, () => r.Settings.PartyHud, () => PartyHud.PartySide(party, null),
            () => r.Resources, () => party.Current);
        Assert.True(hud.Shown);
        var f = hud.Picture()!;
        Assert.Contains(f.Pixels, p => p == Chrome.Green);   // the HP bars
        r.Settings.PartyHud = false;
        Assert.False(hud.Shown);
        Assert.Null(hud.Picture());
        r.Settings.PartyHud = true;
        // The page: Tab on the command line, then any key back; a right click on the party list opens it too.
        Key(r, Keys.Tab);
        var page = Assert.IsType<PartyHudScreen>(Top(r));
        page.Draw(new IndexedFrame(320, 200), r.Input);
        Key(r, Keys.Escape);
        Assert.IsType<ExploreScreen>(Top(r));
        Click(r, 20 * 8, 5 * 8, right: true);
        Assert.IsType<PartyHudScreen>(Top(r));
        Press(r, GameAction.Cancel);
        Assert.IsType<ExploreScreen>(Top(r));
        Assert.Equal(before, party.Members.Select(m => Convert.ToHexString(m.Record)).ToList());
        r.Runner.Dispose();
    }

    [PorFact]
    public void At_the_party_menu_the_hud_shows_that_menus_party_not_the_destroyed_games()
    {
        var r = Start(1, on: true);
        var dead = r.Game.Memory.Party!; // the game in memory after a wipe
        GoldBox.Core.Ecl.EclParty? menu = new(); // the party menu after the wipe: a fresh, empty party
        var hud = new PartyHud(() => r.Game.Art.Font, () => r.Settings.PartyHud,
            () => PartyHud.PartyShown(menu, dead, null), () => r.Resources);
        Assert.False(hud.Shown);
        Assert.Null(hud.Picture());
        menu.Members.Add(dead.Members[0]); // Add (or Create) puts a member in the menu's party
        Assert.True(hud.Shown);
        Assert.Same(dead.Members[0], Assert.Single(PartyHud.PartyShown(menu, dead, null)));
        menu = null; // a game begun or loaded: its party again
        Assert.Equal(dead.Members.Count, PartyHud.PartyShown(menu, dead, null).Count);
        r.Runner.Dispose();
    }

    [PorFact]
    public void Hold_person_and_sleep_add_the_effects_the_marks_read()
    {
        var spells = new PorGameDirectory(Dir()!).Program()!.Spells()!;
        Assert.Equal(CreatureFacts.HeldEffect, spells[23].Effect);   // Hold Person (cleric)
        Assert.Equal(CreatureFacts.AsleepEffect, spells[21].Effect); // Sleep
    }
}
