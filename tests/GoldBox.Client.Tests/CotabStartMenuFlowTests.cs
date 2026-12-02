using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's start menu <c>tpov_00a7:01cc</c> in the Client (<see cref="PartyMenuFlow.Cotab"/>) with scripted answers:
/// Add from the Curse roster, Save, Load back into the menu, Remove to the roster, Exit's second question. Needs
/// GOLDBOX_COTAB_DIR.
/// </summary>
public class CotabStartMenuFlowTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class CotabDataFactAttribute : FactAttribute
    {
        public CotabDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private sealed class Rig : IDisposable
    {
        public required PartyMenuFlow Flow { get; init; }
        public required DirectoryInfo Temp { get; init; }
        public required ScriptRunner Runner { get; init; }
        public Queue<object?> Answers { get; } = new();
        public List<PlayerRequest> Asked { get; } = [];
        public bool Quit { get; set; }
        public string Roster => Path.Combine(Temp.FullName, "characters");
        public string Saves => Temp.FullName;

        public void Dispose()
        {
            Runner.Dispose();
            Temp.Delete(true);
        }
    }

    /// <summary>The menu's entries as shown on the last menu request.</summary>
    private static List<string> Shown(Rig r) => [.. r.Asked.OfType<PartyMenuRequest>().Last().Items.Select(i => i.Name)];

    private static Rig Start()
    {
        var content = new CotabGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        var temp = Directory.CreateTempSubdirectory("goldbox-cotab-menu-");
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
        player.SaveFolder = temp.FullName;
        var who = new PorPlayer(player, player, player, player, QuickFight: true,
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(Dir()!)));
        Rig? rig = null;
        object? Ask(PlayerRequest q)
        {
            rig!.Asked.Add(q);
            return rig.Answers.Count > 0 ? rig.Answers.Dequeue() : throw new InvalidOperationException("no answer for " + q.GetType().Name);
        }
        string SavePath(char l) => Path.Combine(temp.FullName, GoldBox.Data.Module.Por.PorEngineSave.FileName(l));
        var texts = new PartyMenuTexts(null, player.Resources);
        var flow = new PartyMenuFlow(Ask, texts, null, null, new PorRoster(Path.Combine(temp.FullName, "por")), 1)
        {
            Cotab = new CotabMenuHooks
            {
                NewGame = (party, st) => game = PorGame.CotabNewGame(content, art, party, who, 1, st),
                Load = l => game = PorGame.LoadCotabSave(content, art, SavePath(l), who, 1),
                Save = (l, g) => player.SaveCotab(l, g, "menu"),
                RosterFolder = Path.Combine(temp.FullName, "characters"),
                Texts = new Dictionary<string, string>(),
            },
            SaveSlots = () => [.. "ABCDEFGHIJ".Where(l => File.Exists(SavePath(l)))],
            SaveGame = (l, party, g) => player.SaveCotab(l, g!, "menu"),
            Quit = () => rig!.Quit = true,
        };
        rig = new Rig { Flow = flow, Temp = temp, Runner = runner };
        return rig;
    }

    /// <summary>Two of the shipped save's members as roster files (<c>NAME.GUY</c>), as Remove writes them.</summary>
    private static void Roster(Rig r, params int[] members)
    {
        var sg = new CotabSaveGame(File.ReadAllBytes(Path.Combine(Dir()!, "SAVGAMA.DAT")));
        foreach (int k in members)
        {
            var rec = File.ReadAllBytes(Path.Combine(Dir()!, sg.PartyFileStems[k] + ".SAV"));
            CotabRosterFiles.Write(r.Roster, new EclCharacter(rec, CotabSaveGame.RecordFileSize));
        }
    }

    [CotabDataFact]
    public void An_empty_menu_offers_four_entries_and_exit_quits_without_a_second_question()
    {
        using var r = Start();
        r.Answers.Enqueue(3); // Exit (Create, Add, Load, Exit)
        r.Answers.Enqueue(0); // yes
        r.Flow.Run();
        Assert.True(r.Quit);
        Assert.Equal(["Create", "Add", "Load", "Exit"], Shown(r));
        Assert.Single(r.Asked.OfType<ChoiceRequest>());
    }

    [CotabDataFact]
    public void Add_from_the_roster_then_save_then_exit_needs_no_second_question()
    {
        using var r = Start();
        Roster(r, 0, 1);
        // Add (index 1), source Curse (0), pick row 0, pick row 1, then the list's Exit; Save (the slot menu: C);
        // then Exit, yes: saved since, so no second question.
        r.Answers.Enqueue(1);
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 1));
        r.Answers.Enqueue(new ListAnswer(1, 0));
        // With a current member: Create Drop Modify View Add Remove Save Begin Exit.
        r.Answers.Enqueue(6); // Save
        r.Answers.Enqueue(2); // slot C (the camp's slot words A..J)
        r.Answers.Enqueue(8); // Exit
        r.Answers.Enqueue(0); // yes
        r.Flow.Run();
        Assert.True(r.Quit);
        Assert.Equal(2, r.Flow.Party.Members.Count);
        Assert.Equal(["Create", "Drop", "Modify", "View", "Add", "Remove", "Save", "Begin", "Exit"], Shown(r));
        Assert.True(File.Exists(Path.Combine(r.Saves, GoldBox.Data.Module.Por.PorEngineSave.FileName('C'))));
        // Exit asked once: Save's slot menu and Exit's question are the only choices.
        Assert.Equal(3, r.Asked.OfType<ChoiceRequest>().Count()); // Add's source, the save slot, Exit
    }

    [CotabDataFact]
    public void An_unsaved_party_asks_again_and_no_saves_and_stays()
    {
        using var r = Start();
        Roster(r, 0);
        r.Answers.Enqueue(1); // Add
        r.Answers.Enqueue(0); // Curse
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(1, 0)); // the list's Exit
        r.Answers.Enqueue(8); // Exit
        r.Answers.Enqueue(0); // quit: yes
        r.Answers.Enqueue(1); // quit unsaved: no → the save
        r.Answers.Enqueue(0); // slot A
        r.Answers.Enqueue(8); // Exit again
        r.Answers.Enqueue(0); // yes: saved, so it quits
        r.Flow.Run();
        Assert.True(r.Quit);
        Assert.True(File.Exists(Path.Combine(r.Saves, GoldBox.Data.Module.Por.PorEngineSave.FileName('A'))));
    }

    [CotabDataFact]
    public void A_menu_save_loads_back_into_the_menu_with_its_party()
    {
        using var r = Start();
        Roster(r, 0, 2);
        r.Answers.Enqueue(1); // Add
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 1));
        r.Answers.Enqueue(new ListAnswer(1, 0));
        r.Answers.Enqueue(6); // Save
        r.Answers.Enqueue(1); // slot B
        // Remove both (Remove = index 5), each written back to the roster (same name: overwrite? yes)
        r.Answers.Enqueue(5);
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(5);
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(2); // Load (Create Add Load Exit)
        r.Answers.Enqueue(0); // the only slot: B
        r.Answers.Enqueue(8); // Exit (the loaded party is up again)
        r.Answers.Enqueue(0); // yes
        r.Answers.Enqueue(0); // quit unsaved: yes
        r.Flow.Run();
        Assert.True(r.Quit);
        Assert.Equal(2, r.Flow.Party.Members.Count);
        Assert.Equal(2, CotabRosterFiles.List(r.Roster).Count);
    }
}
