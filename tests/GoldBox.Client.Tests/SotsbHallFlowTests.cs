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
        public readonly PartyMenuFlow Flow;
        public readonly SotsbMenuHooks Hooks;

        /// <param name="fromModule">The hooks from an imported module's rebuilt data segment
        /// (<c>SotsbProgram.StartMenuSegment</c>, <c>RecalcFor</c>) in place of the folder's START.EXE.</param>
        public Rig(bool fromModule = false)
        {
            var content = new SotsbGameDirectory(Dir()!);
            var art = PorViewArt.Load(content);
            PorGame? game = null;
            var player = new ClientPlayer(Runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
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
                Load = l => throw new InvalidOperationException("no load"),
                Save = (l, g) => null,
                RosterFolder = Path.Combine(Temp.FullName, "characters"),
                Texts = program.Texts(),
                Training = new SotsbTraining(ds),
                ChangeClass = new SotsbClassChange(ds),
                Recalc = recalc,
                ProgramDs = ds,
                Hall = game,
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
}
