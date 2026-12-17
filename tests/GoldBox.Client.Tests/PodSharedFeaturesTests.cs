using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>The engine's own features on Pools of Darkness (backlog step 18b): the automap, the journal, the save pages,
/// autosave, the side panels and the debug tools, through <see cref="GoldBox.Data.Games.IGameSession"/> as on every game.</summary>
[Collection("PodHostScreens")] // PodModule.Attach sets the host's static hooks
public class PodSharedFeaturesTests
{
    private sealed class Folder : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "goldbox-pod-features-" + Guid.NewGuid().ToString("N"));
        public Folder() => Directory.CreateDirectory(Path);
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    /// <summary>The shop's test save (in the 3D view, at its first command read), with the features on.</summary>
    private static PodRig Start(ClientSettings settings, string saves)
    {
        var r = PodRig.OnSave("shop", 20, saves, settings)!;
        Assert.True(r.AtCommands, $"no command prompt: {r.Runner.Pending}");
        Assert.True(r.Game.Walk.InView3D);
        return r;
    }

    private static void Run(PodRig r, Action a)
    {
        r.Runner.Start(a);
        Assert.Null(r.Runner.Fault);
    }

    /// <summary>The party set down on the first square of its map that has a free square ahead, in the 3D view.</summary>
    private static void FreeAhead(PodRig r)
    {
        var map = r.Game.Map!;
        for (int y = 1; y < 15; y++)
            for (int x = 1; x < 15; x++)
                foreach (int f in new[] { 0, 2, 4, 6 })
                    if (PodExplore.Passage(map, r.Game.Vm.CurrentScript, x, y, f) == 1)
                    {
                        r.Game.Walk.Land(x, y, f);
                        return;
                    }
        Assert.Fail("no free step on this map");
    }

    [PodFact]
    public void The_automap_records_steps_and_turns_and_the_save_keeps_it()
    {
        using var f = new Folder();
        var settings = new ClientSettings { Automap = true, AutomapEverywhere = true, AutomapPanel = true };
        using var r = Start(settings, f.Path);
        FreeAhead(r);
        var p = r.Game.Memory.Position;
        int id = r.Game.Map!.Id;
        var from = ((int)p.X, (int)p.Y);
        Assert.True(r.Automap.State.Map(id)!.Visited(from.Item1, from.Item2));
        r.Game.Vm.Memory.PodGlobals[PodExplore.CancelByte] = 0;
        PodExplore.Move3D(r.Game.Memory, r.Game.Map!, r.Game.Vm.CurrentScript);
        r.Game.Loop.Execute(PodCommand.TurnLeft);
        Assert.NotEqual(from, ((int)p.X, (int)p.Y));
        Assert.True(r.Automap.State.Map(id)!.Visited(p.X, p.Y));
        Assert.Equal(id, AutomapSession.CurrentMap(r.Game));
        Assert.NotNull(r.Automap.Panel(null));
        var screen = new AutomapScreen(r.Automap, r.Game, PodRig.Font(r.Module), new PodRig.Host());
        var frame = new IndexedFrame(320, 200);
        screen.Draw(frame, new ActionInput(InputBindings.Defaults()));
        Assert.Equal(id, screen.Shown);

        // kept in the save, and handed back to another session's game
        var path = r.Player.SaveModule(r.Game, 'B', "camp");
        var other = new AutomapSession(settings, new GoldBox.Data.Module.QolSaveSections() is var q ? q : null!);
        var g = new PodGame(r.Module.Content, r.Player, 1) { Qol = q };
        g.LoadSave(path);
        other.Attach(g);
        Assert.True(other.State.Map(id)!.Visited(from.Item1, from.Item2));
        g.NewAdventure();
        Assert.Null(other.State.Map(id));
    }

    [PodFact]
    public void The_journal_takes_the_JOURNAL_opcodes_entry_with_the_place_and_the_clock()
    {
        using var f = new Folder();
        using var r = Start(new ClientSettings { Journal = true }, f.Path);
        var g = r.Game;
        byte[] clock = [0, 5, 3, 14, 2, 1, 0];
        clock.CopyTo(g.Memory.PodGlobals[PodClock.FirstGlobal..]);
        (g.Memory.Position.X, g.Memory.Position.Y) = (7, 9);
        Run(r, () => new PodGameHost(g).Journal(42));
        var e = Assert.Single(r.Player.Journal.Entries);
        Assert.Equal((JournalKind.Entry, 42), (e.Kind, e.Number));
        Assert.Equal((g.Vm.CurrentScript, 7, 9), (e.Place.Script, e.Place.X, e.Place.Y));
        Assert.Equal("DAY 33 14:35", e.Place.WhenText);
        var save = PorEngineSave.Read(r.Player.SaveModule(g, 'A', "camp"));
        Assert.Equal(42, (int)save.Qol![JournalLog.SectionKey]!["entries"]![0]!["n"]!);
    }

    [PodFact]
    public void The_save_page_writes_and_loads_extra_slots()
    {
        using var f = new Folder();
        using var r = Start(new ClientSettings { SaveList = true, MoreSaveSlots = true, SaveBackups = true }, f.Path);
        r.Runner.Start(r.Player.SaveAnywhere);
        var page = Assert.IsType<ListRequest>(r.Runner.Pending);
        Assert.Equal(26, page.Rows.Count);
        r.Runner.Answer(new ListAnswer(0, 10)); // SAVE on K
        Assert.Null(r.Runner.Fault);
        var path = Path.Combine(f.Path, "pod", SaveBook.MoreFolder, "k.json");
        Assert.True(File.Exists(path));
        Assert.Equal("anywhere", (string)PorEngineSave.Read(path).Qol![SaveBook.QolKey]!["kind"]!);
        Assert.Equal(path, r.Module.SavePath("K", f.Path));
        Assert.Null(r.Module.SavePath("L", f.Path));
        Assert.DoesNotContain("UNREADABLE", r.Player.Saves!.Entry('K')!.Area);

        // the camp's LOAD: the list, then the screen is asked for that slot
        r.Runner.Start(() => r.Module.Hooks.CampLoad!(r.Game));
        page = Assert.IsType<ListRequest>(r.Runner.Pending);
        int row = page.Rows.ToList().FindIndex(x => x.StartsWith("K ", StringComparison.Ordinal));
        r.Runner.Answer(new ListAnswer(0, row));
        Assert.Equal('K', Assert.IsType<HallLoadException>(r.Runner.Fault).Slot);
        var g = r.Module.NewGame(r.Player, 1, r.Module.SavePath("K", f.Path));
        Assert.Equal(r.Game.Memory.Party!.Members.Select(c => c.Name), g.Memory.Party!.Members.Select(c => c.Name));
    }

    [PodFact]
    public void Autosave_writes_the_last_prompt_once_per_command()
    {
        using var f = new Folder();
        using var r = Start(new ClientSettings { Autosaves = 3 }, f.Path);
        string Auto(int n) => Path.Combine(f.Path, "pod", SaveBook.AutoFolder, $"auto-{n}.json");
        r.Player.CommandPrompt(r.Game);
        byte hp = r.Game.Memory.Party!.Members[0][CreatureField.Hp];
        r.Game.Memory.Party.Members[0][CreatureField.Hp] = (byte)(hp - 1); // after the prompt: not in its snapshot
        Assert.False(File.Exists(Auto(1)));
        r.Player.FightStarting!();
        r.Player.FightStarting!(); // once per command
        Assert.True(File.Exists(Auto(1)));
        Assert.False(File.Exists(Auto(2)));
        Assert.Equal("auto-fight", (string)PorEngineSave.Read(Auto(1)).Qol![SaveBook.QolKey]!["kind"]!);
        var g = r.Module.NewGame(r.Player, 1, r.Module.SavePath("1", f.Path));
        Assert.Equal(hp, g.Memory.Party!.Members[0][CreatureField.Hp]);
    }

    [PodFact]
    public void The_party_panel_and_page_read_pods_records()
    {
        using var f = new Folder();
        using var r = Start(new ClientSettings { PartyHud = true }, f.Path);
        var res = r.Player.Resources;
        var members = PartyHud.PartySide(r.Game.Memory.Party, null);
        Assert.NotEmpty(members);
        Assert.All(members, c =>
        {
            Assert.InRange((int)c[CreatureFacts.Hp], 1, c[CreatureFacts.HpMax]);
            Assert.False(string.IsNullOrWhiteSpace(res.Race(c[CreatureFacts.Race])));
            Assert.False(string.IsNullOrWhiteSpace(res.ClassName(c[CreatureFacts.Class])));
            Assert.False(string.IsNullOrWhiteSpace(res.StatusName(c[CreatureFacts.Status])));
            var n = res.NextLevelOf!(c);
            Assert.InRange(n.Class, 0, 6);
            Assert.Equal(c[CreatureFacts.Levels + n.Class], n.Level);
        });
        var font = PodRig.Font(r.Module);
        var hud = new PartyHud(() => font, () => true, () => members, () => res, () => members[0]);
        Assert.Contains(hud.Picture()!.Pixels, b => b != 0);
        new PartyHudScreen(font, new PodRig.Host(), members, res).Draw(new IndexedFrame(320, 200), new ActionInput(InputBindings.Defaults()));
    }

    [PodFact]
    public void The_debug_tools_teleport_set_an_event_and_list_the_script()
    {
        using var f = new Folder();
        using var r = Start(new ClientSettings { DebugTools = true }, f.Path);
        var d = new DebugSession(new ClientSettings { DebugTools = true }, r.Runner, () => r.Game, () => r.Player.FightView, () => { });
        Assert.Equal("AT 3,4 E", d.Teleport(r.Game, 3, 4, 2));
        var p = r.Game.Memory.Position;
        Assert.Equal((3, 4, 2), ((int)p.X, (int)p.Y, (int)p.Facing));
        Assert.Equal(r.Game.Map!.Wall(3, 4, 2), p.WallAhead);
        Assert.StartsWith("EVENT 3,4", d.SetEvent(r.Game, r.Game.Map.Id, 3, 4, 0x21), StringComparison.Ordinal);
        Assert.Equal(0x21, p.EventByte);
        Assert.All(d.Watch, a => Assert.NotNull(EclMonitor.Watch(r.Game.Memory, a)));
        Assert.Equal((3, 4), ((int)EclMonitor.Watch(r.Game.Memory, d.Watch[0])!, (int)EclMonitor.Watch(r.Game.Memory, d.Watch[1])!));
        Assert.NotEmpty(new EclMonitor().Listing(r.Game.Vm, EclMonitor.Focus(r.Game.Vm), 4, 8));
        new EclMonitorScreen(d, PodRig.Font(r.Module), new PodRig.Host()).Draw(new IndexedFrame(320, 200), new ActionInput(InputBindings.Defaults()));
    }

    /// <summary>The gate (trace gate_newecl's keys) to the overland: an autosave of the new area at its first prompt, the
    /// journal's place on the overland, no 16 x 16 map there.</summary>
    [PodFact]
    public void A_new_area_is_autosaved_and_the_overland_has_no_automap()
    {
        using var f = new Folder();
        using var r = PodRig.OnSave("gate", 20, f.Path, new ClientSettings { Autosaves = 3, Automap = true, AutomapPanel = true })!;
        while (!r.AtCommands)
        {
            r.Step(GameAction.Confirm);
            r.Until(() => r.AtCommands || r.Runner.Pending is ChoiceRequest or KeyRequest, "the area loop");
        }
        r.Step(GameAction.TurnLeft);
        r.Step(GameAction.TurnLeft);
        Assert.NotEmpty(r.Automap.State.MapIds);
        string auto = Path.Combine(f.Path, "pod", SaveBook.AutoFolder, "auto-1.json");
        Assert.False(File.Exists(auto));
        r.Step(GameAction.Forward);
        r.NextLine(null, "the gate's question");
        r.Step(GameAction.Confirm);
        r.Until(() => r.Game.Memory.GameMode == 3 && r.AtCommands, "the overland");
        r.Step(); // the prompt
        Assert.Equal("auto-area", (string)PorEngineSave.Read(auto).Qol![SaveBook.QolKey]!["kind"]!);
        Assert.Null(AutomapSession.CurrentMap(r.Game));
        Assert.NotNull(r.Automap.Panel(null));
        var place = JournalPlace.Of(r.Game);
        Assert.Equal((17, (int)r.Game.Memory.PodGlobals[PodExplore.OverlandXByte], (int)r.Game.Memory.PodGlobals[PodExplore.OverlandYByte]),
            (place.Script, place.X, place.Y));
    }

    /// <summary>The gate fight (save dragons): the autosave is told of it (this save fights before its first prompt, so it has
    /// nothing to write), the combat information page on every combatant, the debug tools'
    /// enemies to 1 HP.</summary>
    [PodFact]
    public void A_fight_tells_the_autosave_and_the_combat_page_reads_every_combatant()
    {
        using var f = new Folder();
        using var r = new PodRig(PodRig.Fixture("saves", "dragons", "SAVGAMA.PTY")!, 40, f.Path, settings: new ClientSettings { Autosaves = 3, DebugTools = true });
        int told = 0;
        r.Player.FightStarting += () => told++;
        try
        {
            var end = DateTime.UtcNow.AddSeconds(60);
            while (!(r.Player.FightView is { Active: true, Fight: not null } && r.Runner.Pending is ChoiceRequest))
            {
                Assert.True(DateTime.UtcNow < end && r.Runner.Fault is null, $"waiting for the fight, pending {r.Runner.Pending}, fault {r.Runner.Fault}");
                r.Step(r.Runner.Pending is KeyRequest or ChoiceRequest ? GameAction.Confirm : null);
                Thread.Sleep(2);
            }
            Assert.Equal(1, told);
            var view = r.Player.FightView;
            var page = new CombatInfoScreen(PodRig.Font(r.Module), new PodRig.Host(), view, r.Player.Resources, CombatInfoScreen.Opening(view));
            var input = new ActionInput(InputBindings.Defaults());
            for (int i = 0; i <= view.Fight!.List.Count; i++)
            {
                page.Draw(new IndexedFrame(320, 200), input);
                input.Inject(GameAction.MenuDown);
                page.Update(input);
                input.Update(default, default, default, TimeSpan.Zero, _ => null);
            }
            input.Inject(GameAction.Confirm);
            page.Update(input);
            Assert.True(page.MapView);
            page.Draw(new IndexedFrame(320, 200), input);
            var d = new DebugSession(new ClientSettings { DebugTools = true }, r.Runner, () => r.Game, () => view, () => { });
            Assert.EndsWith("TO 1 HP", d.EnemiesToOneHp(), StringComparison.Ordinal);
            Assert.All(view.Fight.List.Where(c => c[FightRules.Hostile] == 1 && c[FightRules.InPlay] != 0), c => Assert.Equal(1, c[FightRules.Hp]));
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
    }

    /// <summary>The ids whose routine PoD changed have PoD's label, the others SotSB's (docs/re/pod-effects.md).</summary>
    [Fact]
    public void Pods_effect_labels_follow_its_own_handlers()
    {
        var t = EffectLabels.PodTable([], []);
        var s = EffectLabels.SotsbTable([], []);
        Assert.Equal("FEAR AURA", t[0x64].Name);
        Assert.Equal("EYE RAYS", t[0x75].Name);
        Assert.Equal("POISON BREATH", t[0x5A].Name);
        Assert.Equal((EffectKind.Good, true), (t[0x7D].Kind, t[0x7D].Resist));
        Assert.Equal(s[0x3C], t[0x3C]);
        Assert.Equal(s[0x70], t[0x70]);
        Assert.All(t.Values, v => Assert.InRange(v.Name.Length, 1, 14));
    }

    /// <summary>Level 40 is every class's top; a human has no race limit, a dwarf fighter has.</summary>
    [PodFact]
    public void The_next_level_reads_pods_experience_table()
    {
        var t = PodProgram.TrainingFor(PodRig.Open().Content)!;
        EclCharacter C(byte race, int cls, byte level, int xp)
        {
            var c = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
            c.Record[0xAD] = race;
            c.Record[0x11] = 16;
            c.Record[0x151 + cls] = level;
            BitConverter.GetBytes(xp).CopyTo(c.Record, 0x172);
            return c;
        }
        var human = NextLevel.OfPod(C(5, 2, 12, 1000), t);
        Assert.Equal((t.ExperienceFor(2, 13) - 1000, 2, 12, (int?)null), (human.Needed!.Value, human.Class, human.Level, human.Limit));
        Assert.Null(NextLevel.OfPod(C(5, 2, 40, 1000), t).Needed);
        var dwarf = NextLevel.OfPod(C(2, 2, 6, 1000), t);
        Assert.Equal(7, dwarf.Limit);
        Assert.Null(NextLevel.OfPod(C(2, 2, 7, 1000), t).Needed);
    }
}
