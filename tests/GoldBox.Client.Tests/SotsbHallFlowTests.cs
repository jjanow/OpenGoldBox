using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using GoldBox.Data.Sotsb;

namespace GoldBox.Client.Tests;

/// <summary>
/// Secret of the Silver Blades' training hall (PROGRAM 0's start menu on a running game, docs/re/sotsb-town.md §8) with
/// scripted answers: Train (a refusal, the page, Yes, the level), H (the class change and its effects), Initialize's
/// notice, Begin back into the running script; Add from Curse (the import <c>tpov_00f8:13c3</c>).
/// </summary>
[Collection(AmigaViewStatic.Name)]
public class SotsbHallFlowTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_SOTSB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class SotsbDataFactAttribute : FactAttribute
    {
        public SotsbDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_SOTSB_DIR";
        }
    }

    private static readonly Lazy<string> ModuleDir =
        new(() => TestImportCache.Import("sotsb-module", Dir()!,
            importer: (g, o) => GoldBox.Data.Module.Sotsb.SotsbImporter.Import(g, o)).Dir);

    private sealed class Rig : IDisposable
    {
        public readonly ScriptRunner Runner = new();
        public readonly Queue<object?> Answers = new();
        public readonly List<PlayerRequest> Asked = [];
        public readonly DirectoryInfo Temp = Directory.CreateTempSubdirectory("goldbox-sotsb-hall-");
        public readonly PorGame Game;
        public readonly ClientPlayer Player;
        public readonly PartyMenuFlow Flow;
        public readonly SotsbMenuHooks Hooks;
        public Action<PlayerRequest>? OnAsk;

        /// <param name="fromModule">The hooks from an imported module's rebuilt data segment
        /// (<c>SotsbProgram.StartMenuSegment</c>, <c>RecalcFor</c>) in place of the folder's START.EXE.</param>
        /// <param name="amiga">The Amiga keys (<see cref="SotsbMenuHooks.AmigaKeys"/>); DOS's otherwise, whatever the art.</param>
        /// <param name="loads">Load reads the game folder's SAVGAM files (else it fails the test).</param>
        public Rig(bool fromModule = false, bool amiga = false, bool loads = false)
        {
            var content = new SotsbGameDirectory(Dir()!);
            var art = PorViewArt.Load(content);
            PorGame? game = null;
            var player = new ClientPlayer(Runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            Player = player;
            player.SaveFolder = Temp.FullName;
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            game = Game = PorGame.LoadSotsbSave(content, art, Path.Combine(Dir()!, "SAVGAMA.DAT"), who, 1);
            var program = SotsbProgram.Open(content)!;
            GoldBox.Data.Games.IGameContent tables = fromModule
                ? GoldBox.Data.Module.GameModule.OpenContent(ModuleDir.Value) : content;
            var recalc = SotsbProgram.RecalcFor(tables)!;
            var ds = SotsbProgram.StartMenuSegment(tables)!;
            Hooks = new SotsbMenuHooks
            {
                NewGame = (party, demo) => throw new InvalidOperationException("no new game in the hall"),
                Load = l => loads ? PorGame.LoadSotsbSave(content, art, Path.Combine(Dir()!, $"SAVGAM{l}.DAT"), who, 1)
                    : throw new InvalidOperationException("no load"),
                Save = (l, g) => null,
                RosterFolder = Path.Combine(Temp.FullName, "characters"),
                Texts = program.Texts(),
                Training = new SotsbTraining(ds),
                ChangeClass = new SotsbClassChange(ds),
                Recalc = recalc,
                ProgramDs = ds,
                Hall = game,
                AmigaKeys = () => amiga,
            };
            Flow = new PartyMenuFlow(Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(Temp.FullName, "por")), 1)
            {
                Sotsb = Hooks,
                SaveSlots = () => ['A'],
                Resources = player.Resources,
            };
        }

        private object? Ask(PlayerRequest q)
        {
            Asked.Add(q);
            OnAsk?.Invoke(q);
            return Answers.Count > 0 ? Answers.Dequeue() : throw new InvalidOperationException(
                "no answer for " + q.GetType().Name + " after " + string.Join(", ", Asked.Select(a => a.GetType().Name)));
        }

        public void Dispose()
        {
            Runner.Dispose();
            Temp.Delete(true);
        }
    }

    /// <summary>The menu with a party and the hall's flag: C D M T H V A R S B E.</summary>
    private const int TrainRow = 3, ChangeRow = 4, AddRow = 6, BeginRow = 9;

    [SotsbDataFact]
    public void Train_in_the_hall_raises_the_level_and_begin_goes_back() => TrainRaises(false);

    /// <summary>Train from an imported module's tables (rules/startMenu.json and the recalculations' files).</summary>
    [SotsbDataFact]
    public void Train_from_a_module_raises_the_level() => TrainRaises(true);

    private static void TrainRaises(bool fromModule)
    {
        using var rig = new Rig(fromModule);
        var g = rig.Game;
        g.Memory.Write(SotsbStartMenu.HallCell, 0xFF);
        var c = g.Memory.Party!.Members[0];
        g.Memory.Party.CurrentIndex = 0;
        int cls = Enumerable.Range(0, 7).First(k => (sbyte)c.Record[0x111 + k] > 0);
        byte before = c.Record[0x111 + cls];
        c.Record[0x1A6] = 0;
        BitConverter.GetBytes(int.MaxValue).CopyTo(c.Record, 0x12C); // far past the next level: the cap applies
        rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, TrainRow));
        rig.Answers.Enqueue(0); // the gate: Select
        rig.Answers.Enqueue(0); // Do you wish to train? Yes
        for (int i = 0; i < 8; i++)
            rig.Answers.Enqueue(null); // the messages' keys / holds, the learn list if any
        try
        {
            rig.Flow.Run();
        }
        catch (InvalidOperationException)
        {
            // the scripted answers ran out after the level-up: the menu asked again
        }
        Assert.True(c.Record[0x111 + cls] > before, string.Join(", ", rig.Asked.Select(a => a.GetType().Name)));
        Assert.True(BitConverter.ToInt32(c.Record, 0x12C) < int.MaxValue); // cut to one below the level after next
        Assert.Contains(rig.Asked.OfType<ChoiceRequest>(), q => q.MenuPrompt?.Contains("train", StringComparison.OrdinalIgnoreCase) == true);
    }

    /// <summary>
    /// A magic-user's level-up (DOSBox-X s173, save I: MORGAINE at 260,000 XP, magic-user 9 to 10): "Congratulations..."
    /// replaces the question over the "will become" page (the page stays), then the learn list <c>tpov_0100:3b5a(.., 4,
    /// 4)</c> in the window <c>root:1ec1</c> (no rule under the title) titled "NAME'S SPELLS TO CHOOSE" (kind 4's word,
    /// CS:3b32); Learn takes the lit spell.
    /// </summary>
    [SotsbDataFact]
    public void A_magic_users_level_up_keeps_the_page_and_titles_the_learn_list()
    {
        using var rig = new Rig();
        var g = rig.Game;
        g.Memory.Write(SotsbStartMenu.HallCell, 0xFF);
        var c = g.Memory.Party!.Members.First(m => (sbyte)m.Record[0x116] > 0 && m.Record[0x111..0x116].All(b => b == 0));
        g.Memory.Party.CurrentIndex = g.Memory.Party.Members.IndexOf(c);
        c.Record[0x1A6] = 0;
        byte level = c.Record[0x116];
        BitConverter.GetBytes(rig.Hooks.Training!.ExperienceFor(5, level + 1)).CopyTo(c.Record, 0x12C);
        bool pageAtCongratulations = false;
        ListRequest? learn = null;
        rig.OnAsk = q =>
        {
            if (q is DelayRequest && rig.Flow.Hall.Message is { } m && m.Text.StartsWith("CONGRAT", StringComparison.OrdinalIgnoreCase))
                pageAtCongratulations = rig.Flow.Hall.Page is { Count: > 0 } p && p.Exists(l => l.Text.Contains("WILL BECOME", StringComparison.OrdinalIgnoreCase));
            if (q is ListRequest { Spell: not null } l)
                learn ??= l;
        };
        rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, TrainRow));
        rig.Answers.Enqueue(0); // the gate: Select
        rig.Answers.Enqueue(0); // Do you wish to train? Yes
        rig.Answers.Enqueue(null); // "Congratulations..."'s hold
        rig.Answers.Enqueue(new ListAnswer(0, 1)); // Learn on the first spell (row 0 is the level heading)
        try
        {
            rig.Flow.Run();
        }
        catch (InvalidOperationException)
        {
            // the scripted answers ran out: the menu asked again
        }
        Assert.Equal(level + 1, c.Record[0x116]);
        Assert.True(pageAtCongratulations);
        Assert.NotNull(learn);
        Assert.True(learn!.Spell!.NoTitleRule);
        Assert.EndsWith("SPELLS TO CHOOSE", learn.Spell.Title, StringComparison.OrdinalIgnoreCase);
    }

    [SotsbDataFact]
    public void A_refusal_and_begin_back_into_the_script()
    {
        using var rig = new Rig();
        var g = rig.Game;
        g.Memory.Write(SotsbStartMenu.HallCell, 0xFF);
        g.Memory.Party!.CurrentIndex = 0;
        var c = g.Memory.Party.Members[0];
        c.Record[0x1A6] = 1; // not conscious
        c.Record.AsSpan(0x12C, 4).Clear();
        rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, TrainRow));
        rig.Answers.Enqueue(0); // the gate
        rig.Answers.Enqueue(null); // the refusal's hold
        rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, BeginRow));
        rig.Flow.Run(); // Begin with the hall's game: back to the running script
        Assert.Equal(0, g.Memory.Read(SotsbStartMenu.HallCell)); // $7EA8 = 0 at the routine's end
        Assert.Null(rig.Flow.Started);
        Assert.Equal(0, c.Record[0x12C]); // nothing trained
    }

    [SotsbDataFact]
    public void H_changes_a_humans_class_and_gives_a_paladin_effect_8() => HChanges(false);

    /// <summary>H from an imported module's tables.</summary>
    [SotsbDataFact]
    public void H_from_a_module_changes_the_class() => HChanges(true);

    private static void HChanges(bool fromModule)
    {
        using var rig = new Rig(fromModule);
        var g = rig.Game;
        g.Memory.Write(SotsbStartMenu.HallCell, 0xFF);
        g.Memory.Party!.CurrentIndex = 0;
        var c = g.Memory.Party.Members[0];
        var r = c.Record;
        r[0x6B] = 6;
        r.AsSpan(0x111, 14).Clear();
        r[0x111 + 2] = 5; // a level 5 fighter
        for (int a = 0; a < 6; a++)
            r[0x10 + 2 * a] = 18;
        var change = rig.Hooks.ChangeClass!;
        var choices = Enumerable.Range(0, 8).Select(al => { r[0x120] = (byte)al; return (al, change.Choices(r)); })
            .First(x => x.Item2.Contains(3));
        r[0x120] = (byte)choices.al;
        int row = choices.Item2.ToList().IndexOf(3);
        rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, ChangeRow));
        rig.Answers.Enqueue(0); // the gate
        rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, row)); // Paladin
        rig.Answers.Enqueue(null); // the message's hold
        rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, BeginRow));
        rig.Flow.Run();
        Assert.Equal(1, r[0x111 + 3]);
        Assert.Equal(0, r[0x111 + 2]);
        Assert.Equal(5, r[0x118 + 2]);
        Assert.Equal(3, r[0x6C]);
        Assert.True(c.HasEffect(8));
    }

    [SotsbDataFact]
    public void Add_takes_a_curse_character_without_its_items()
    {
        using var rig = new Rig();
        var g = rig.Game;
        var party = g.Memory.Party!;
        while (party.Members.Count > 5)
            party.Members.RemoveAt(party.Members.Count - 1);
        party.CurrentIndex = 0;
        // a Curse ranger record (.GUY, 0x1A6 bytes): the name, human, a level 3 ranger
        var guy = new byte[SotsbCurseImport.CurseSize];
        var name = "RANGERCURSE"u8.ToArray();
        guy[0] = (byte)name.Length;
        name.CopyTo(guy, 1);
        guy[0x74] = 7;
        guy[0x109 + 4] = 3;
        for (int a = 0; a < 6; a++)
            guy[0x10 + 2 * a] = guy[0x11 + 2 * a] = 15;
        guy[0x119] = 0;
        Directory.CreateDirectory(rig.Hooks.RosterFolder);
        File.WriteAllBytes(Path.Combine(rig.Hooks.RosterFolder, "RANGERCU.GUY"), guy);
        File.WriteAllBytes(Path.Combine(rig.Hooks.RosterFolder, "RANGERCU.SWG"), new byte[0x3F]);
        rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, AddRow - 2)); // no hall: C D M V A R S B E
        rig.Answers.Enqueue(1); // Curse
        rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // the one row; six members end the loop
        rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, BeginRow - 2));
        rig.Flow.Run();
        var added = party.Members.Last();
        Assert.Equal("RANGERCURSE", added.Name);
        Assert.Equal(6, added.Record[0x6B]); // human
        Assert.Equal(3, added.Record[0x111 + 4]);
        Assert.Empty(added.Items);
        Assert.True(added.HasEffect(0x69));
    }

    /// <summary>
    /// The Amiga hall (s163, <c>h0:17e7e</c>): Train on an unconscious member is refused ("we only train conscious
    /// people", h0:df28) with no WHO? gate and the menu steps to the next member (h0:18026); Human Change Class likewise
    /// steps after its refusal or its list (h0:180ea); Drop asks its own questions with no gate and keeps the member on
    /// No; View opens the current member's page with no gate.
    /// </summary>
    [SotsbDataFact]
    public void The_amiga_hall_trains_the_current_member_and_steps_on()
    {
        static void Run(Rig rig)
        {
            for (int i = 0; i < 8; i++)
                rig.Answers.Enqueue(null); // the messages' keys, the class list's Escape, then the menu's Escape
            try
            {
                rig.Flow.Run();
            }
            catch (InvalidOperationException)
            {
                // the scripted answers ran out on the menu
            }
            Assert.DoesNotContain(rig.Asked.OfType<ChoiceRequest>(), q => q.MenuPrompt?.StartsWith("WHO", StringComparison.OrdinalIgnoreCase) == true);
        }
        foreach (int entry in new[] { TrainRow, ChangeRow })
        {
            using var rig = new Rig(amiga: true);
            var g = rig.Game;
            g.Memory.Write(SotsbStartMenu.HallCell, 0xFF);
            g.Memory.Party!.CurrentIndex = 0;
            g.Memory.Party.Members[0].Record[0x1A6] = 1; // not conscious: Train's refusal
            rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, entry));
            Run(rig);
            Assert.Equal(1, g.Memory.Party.CurrentIndex);
            if (entry == TrainRow)
                Assert.DoesNotContain(rig.Asked.OfType<ChoiceRequest>(), q => q.MenuPrompt?.Contains("train", StringComparison.OrdinalIgnoreCase) == true);
        }
        {
            using var rig = new Rig(amiga: true);
            var party = rig.Game.Memory.Party!;
            party.CurrentIndex = 2;
            int count = party.Members.Count;
            rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 1)); // Drop (C D M V R L S B E: six PCs, no Add)
            rig.Answers.Enqueue(1);                                       // Drop forever? No
            rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 3)); // View
            Run(rig);
            Assert.Equal(count, party.Members.Count);
            Assert.Equal(2, party.CurrentIndex);                         // neither steps
            Assert.Contains(rig.Asked.OfType<SheetRequest>(), s => ReferenceEquals(s.Character, party.Members[2]));
        }
    }

    /// <summary>
    /// PROGRAM 0's Load under the Amiga keys (<c>h0:17e7e(0)</c>, s163): on with a party (six player characters: no Add,
    /// C D M V R L S B E), "load anyway?" while not saved (the module's quit question with Load); N keeps everything;
    /// Y removes every member (<c>h0:21724</c>, no roster write) and, the slot list given up, DS:67F5 stays set as the
    /// Amiga set it before leaving the menu (<c>h0:181ea</c>).
    /// </summary>
    [SotsbDataFact]
    public void The_amiga_hall_load_asks_and_leaves_the_area_when_given_up()
    {
        const int LoadRow = 5;
        foreach (bool yes in new[] { false, true })
        {
            using var rig = new Rig(amiga: true);
            var party = rig.Game.Memory.Party!;
            party.CurrentIndex = 0;
            int count = party.Members.Count;
            rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, LoadRow));
            rig.Answers.Enqueue(yes ? 0 : 1); // load anyway?
            if (yes)
                rig.Answers.Enqueue(null);     // the slot list given up
            try
            {
                rig.Flow.Run();
            }
            catch (InvalidOperationException)
            {
                // the scripted answers ran out on the menu
            }
            var menu = rig.Asked.OfType<PickRequest>().First();
            Assert.Equal(9, menu.Rows.Count);
            var question = Assert.IsType<ChoiceRequest>(rig.Asked[1]);
            Assert.Contains("load anyway", question.MenuPrompt!, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(yes ? 0 : count, party.Members.Count);
            Assert.Equal(yes, rig.Game.Vm.LeaveArea);
            Assert.False(Directory.Exists(rig.Hooks.RosterFolder));
        }
        {
            // a save loaded: the saved flag set (h0:27bde), so the next Load asks nothing; Begin enters the loaded game
            using var rig = new Rig(amiga: true, loads: true);
            rig.Game.Memory.Party!.CurrentIndex = 0;
            rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, LoadRow));
            rig.Answers.Enqueue(0);                                        // load anyway? Y
            rig.Answers.Enqueue(0);                                        // slot A
            rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, LoadRow)); // no question now
            rig.Answers.Enqueue(0);                                        // slot A
            rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 7)); // Begin (C D M V R L S B E)
            var begin = Assert.Throws<HallBeginLoadedException>(rig.Flow.Run);
            Assert.NotSame(rig.Game, begin.Game);
            Assert.Equal('A', begin.Slot);
            Assert.Equal(3, rig.Asked.OfType<ChoiceRequest>().Count());    // the question once, two slot lists
            Assert.False(rig.Game.Vm.LeaveArea);
        }
    }

    /// <summary>
    /// The Amiga camp's Load (<c>h0:2516</c>, its question asked in the camp): the menu on the running game opens with
    /// the area loop's removal and load (<c>h0:21718</c>–<c>2174a</c>), no question, then runs as the start-up menu
    /// <c>h0:17e7e(1)</c> (<c>h0:1773c</c>): Begin enters the loaded game; the slot list given up (the Amiga's program
    /// exit, fixed as the hall's) leaves the menu with nobody on the running game, DS:67F5 set.
    /// </summary>
    [SotsbDataFact]
    public void The_amiga_camp_load_removes_loads_and_runs_the_start_up_menu()
    {
        {
            using var rig = new Rig(amiga: true, loads: true);
            rig.Game.Memory.Party!.CurrentIndex = 0;
            rig.Hooks.CampLoad = true;
            rig.Answers.Enqueue(0);                                        // slot A
            rig.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 7)); // Begin (C D M V R L S B E)
            var begin = Assert.Throws<HallBeginLoadedException>(rig.Flow.Run);
            Assert.NotSame(rig.Game, begin.Game);
            Assert.Equal('A', begin.Slot);
            Assert.IsType<ChoiceRequest>(rig.Asked[0]);                    // the slot list first: no question
            Assert.Single(rig.Asked.OfType<ChoiceRequest>());
            Assert.False(rig.Hooks.CampLoad);
            Assert.False(Directory.Exists(rig.Hooks.RosterFolder));        // the removal writes no roster
        }
        {
            using var rig = new Rig(amiga: true);
            var party = rig.Game.Memory.Party!;
            party.CurrentIndex = 0;
            rig.Hooks.CampLoad = true;
            rig.Answers.Enqueue(null); // the slot list given up
            try
            {
                rig.Flow.Run();
            }
            catch (InvalidOperationException)
            {
                // the scripted answers ran out on the menu
            }
            Assert.Empty(party.Members);
            var menu = Assert.IsType<PickRequest>(rig.Asked[1]);
            Assert.True(menu.Rows.Count < 9); // nobody: the entries with no member (h0:17f80)
            Assert.True(rig.Game.Vm.LeaveArea); // as the hall's: the running game kept, DS:67F5 set
        }
    }

    /// <summary>
    /// The camp's wiring (<c>ClientPlayer.Camp</c>): under the Amiga art the line has Load (<c>h0:23fe</c>) and L, Y runs
    /// the host's camp Load once, after the camp has ended; under DOS's the line has no Load and nothing runs.
    /// </summary>
    [SotsbDataFact]
    public void The_camp_runs_the_amiga_load_after_it_ends_and_dos_has_none()
    {
        bool was = AmigaView.On;
        try
        {
            foreach (bool amiga in new[] { true, false })
            {
                AmigaView.On = amiga;
                using var rig = new Rig(amiga: amiga);
                rig.Game.Memory.Party!.CurrentIndex = 0;
                var p = rig.Player;
                int calls = 0;
                bool campOver = false;
                p.SotsbLoadQuestion = () => "Game not saved.  Load anyway? ";
                p.SotsbCampLoad = () =>
                {
                    calls++;
                    campOver = p.Interface != Venue.Camp;
                };
                var menus = new List<ChoiceRequest>();
                rig.Runner.Start(() => p.Camp());
                for (int guard = 0; rig.Runner.Pending is { } q && guard < 50; guard++)
                {
                    object? answer = null;
                    if (q is ChoiceRequest c && c.Items.Any(i => i.Equals("FIX", StringComparison.OrdinalIgnoreCase)))
                    {
                        menus.Add(c);
                        answer = c.Items.Count - (amiga ? 2 : 1); // Load (before Exit), or DOS's Exit
                    }
                    else if (q is ChoiceRequest)
                        answer = 0; // load anyway? Y
                    rig.Runner.Answer(answer);
                }
                Assert.Null(rig.Runner.Fault);
                Assert.False(rig.Runner.Busy);
                Assert.Single(menus);
                Assert.Equal(amiga, menus[0].Items.Any(i => i.Equals("LOAD", StringComparison.OrdinalIgnoreCase)));
                Assert.Equal(amiga ? 1 : 0, calls);
                Assert.Equal(amiga, campOver);
            }
        }
        finally
        {
            AmigaView.On = was;
        }
    }
}
