using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// Death Knights of Krynn's hall (<c>tpov_0061:010b</c>, docs/re/dkk-party.md) with scripted answers, on an imported module
/// alone: a character created into the save folder's own roster files, added, seen, modified, trained and raised in order.
/// </summary>
public sealed class DkkHallFlowTests
{
    private static readonly Lazy<string> ModuleDir =
        new(() => TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)).Dir);

    /// <summary>A row of a list by its words.</summary>
    private sealed record Row(string Text);

    private sealed class Rig : IDisposable
    {
        public readonly ScriptRunner Runner = new();
        public readonly Queue<object?> Answers = new();
        public readonly List<PlayerRequest> Asked = [];
        public readonly DirectoryInfo Temp = Directory.CreateTempSubdirectory("goldbox-dkk-hall-");
        public readonly PorGame Game;
        public readonly PartyMenuFlow Flow;
        public bool Keep;
        public string Roster => Path.Combine(Temp.FullName, "characters");

        public Rig()
        {
            var content = GameModule.OpenContent(ModuleDir.Value);
            PorGame? game = null;
            var player = new ClientPlayer(Runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            player.SaveFolder = Temp.FullName;
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            game = Game = PorGame.CokNewGame(content, PorViewArt.Load(content), new EclParty(), who, 1);
            game.Memory.Write(CokStartMenu.HallCell, 127);
            var tables = CokModule.TablesOf(content, null); // the live module's own
            Assert.NotNull(tables);
            Assert.Same(KrynnTables.Dkk, tables.Recalc.Tables);
            var templates = new PorEncounterData(content);
            Flow = new PartyMenuFlow(Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(Temp.FullName, "por")), 1)
            {
                Cok = new CokMenuHooks
                {
                    Dkk = true,
                    ItemTemplate = id => templates.DkkItemTemplate((byte)id),
                    NewGame = _ => throw new InvalidOperationException("no new game in the hall"),
                    Load = _ => throw new InvalidOperationException("no load"),
                    Save = (_, _) => null,
                    RosterFolder = Roster,
                    Texts = content.ModuleTexts()!,
                    Program = () => tables,
                    Hall = game,
                },
                KeepTrainingExperience = () => Keep,
                SaveSlots = () => ['A'],
                Resources = player.Resources,
            };
        }

        private object? Ask(PlayerRequest q)
        {
            Asked.Add(q);
            Assert.True(Asked.Count < 200, "the flow asks without end");
            if (q is IconRequest icon)
                return icon.Hotkeys == "P12SE" ? 4 : 0; // Exit, then "is this icon ok": yes
            object? a = Answers.Count > 0 ? Answers.Dequeue() : throw new InvalidOperationException("no answer");
            if (a is Row row)
            {
                var rows = Assert.IsType<PickRequest>(q).Rows;
                int i = rows.Select(r => r.Trim().ToUpperInvariant()).ToList().IndexOf(row.Text);
                Assert.True(i >= 0, row.Text + " not in: " + string.Join(", ", rows));
                return new ListAnswer(PickRequest.RowChosen, i);
            }
            return HallAnswers.Answer(q, a);
        }

        public void Run(params object?[] answers)
        {
            foreach (var a in answers)
                Answers.Enqueue(a);
            try
            {
                Flow.Run();
            }
            catch (InvalidOperationException e) when (e.Message == "no answer")
            {
                // the scripted answers ran out: the menu asked again
            }
            Assert.Empty(Answers);
        }

        /// <summary>A human knight made and added.</summary>
        public EclCharacter Knight()
        {
            Run(HallEntry.Create, new Row("HUMAN"), new ListAnswer(PickRequest.RowChosen, 0), new Row("KNIGHT"),
                new ListAnswer(PickRequest.RowChosen, 0), 0, 1, "Sturm", 0);
            Run(HallEntry.Add, new ListAnswer(PickRequest.RowChosen, 0), new ListAnswer(1, 0));
            Assert.True(Flow.Party.Members.Count == 1, string.Join("\n", Asked.Select(q => q switch
            {
                PartyMenuRequest => "hall",
                PickRequest p => p.Title + ": " + string.Join(",", p.Rows),
                _ => q.ToString(),
            })));
            return Flow.Party.Members[0];
        }

        public void Dispose()
        {
            Runner.Dispose();
            Temp.Delete(true);
        }
    }

    [DkkFact]
    public void Create_writes_the_roster_files_and_Add_joins_the_character_with_its_kit()
    {
        using var rig = new Rig();
        var c = rig.Knight();
        Assert.Equal(["STURM.JNK", "STURM.PC", "STURM.WIZ"], Directory.EnumerateFiles(rig.Roster).Select(f => Path.GetFileName(f)!).Order());
        Assert.Equal(DkkRecord.CharacterSize, new FileInfo(Path.Combine(rig.Roster, "STURM.PC")).Length);
        Assert.Equal(CreatureLayout.Dkk, c.Layout);
        Assert.Equal("STURM", c.Name);
        Assert.Equal(CokCharacterCreation.DkkXpOne, BitConverter.ToInt32(c.Record, 0x62));
        Assert.Equal(500, BitConverter.ToUInt16(c.Record, 0x3F));
        Assert.NotEmpty(c.Items);
        Assert.True(c.Record[0x4C] > 1, "knight level " + c.Record[0x4C]);   // trained to the start experience
        Assert.True(c.HpMax > 0);
        Assert.Equal(1, SotsbCell(rig, DkkSaveGame.PartySizeCell));
    }

    private static int SotsbCell(Rig rig, ushort cell) => GoldBox.Data.Module.Sotsb.SotsbSaveGame.Stored(rig.Game.Memory, cell);

    [DkkFact]
    public void The_sheet_shows_the_records_fields()
    {
        using var rig = new Rig();
        var c = rig.Knight();
        rig.Run(HallEntry.View);
        var sheet = rig.Flow.Sheet(c);
        var words = string.Join("|", ShellSheetPage.Cells(sheet).Select(x => x.Text)).ToUpperInvariant();
        Assert.Contains("STURM", words);
        Assert.Contains("HUMAN", words);
        Assert.Contains("KNIGHT", words);
        Assert.Contains("500", words);
    }

    [DkkFact]
    public void The_halls_recalculation_reads_the_area_movement_cell()
    {
        using var rig = new Rig();
        var c = rig.Knight();
        var recalc = rig.Flow.Cok!.Program!()!.Recalc;
        recalc.Stat(c);
        int before = c[CreatureField.Movement];
        rig.Game.Memory.Write(CokRecalc.PartyMovementCell, 3);
        recalc.Stat(c);
        Assert.Equal(before + 3, c[CreatureField.Movement]);
    }

    [DkkFact]
    public void Modify_changes_an_ability_and_keeps_it()
    {
        using var rig = new Rig();
        var c = rig.Knight();
        int before = c.Record[0x12]; // Intelligence: Strength 18 steps its hundredths first
        rig.Run(HallEntry.Modify, 0, ModifyKey.Down, before == 18 ? ModifyKey.Left : ModifyKey.Right, ModifyKey.Keep);
        Assert.Equal(before == 18 ? 17 : before + 1, c.Record[0x12]);
    }

    [DkkFact]
    public void Train_raises_the_level_and_the_petition_the_order()
    {
        using var rig = new Rig();
        var c = rig.Knight();
        int level = c.Record[0x4C];
        for (int k = 0; k < 6; k++)
            c.Record[0x10 + 2 * k] = c.Record[0x11 + 2 * k] = 18;
        BitConverter.GetBytes(3_000_000).CopyTo(c.Record, 0x62);
        rig.Run(HallEntry.Train, 0, 0, null, null);
        Assert.Equal(level + 1, c.Record[0x4C]);
        Assert.Equal(1, c.Record[0x22]);
        rig.Run(HallEntry.ChangeClass, 0, 0);
        Assert.Equal(2, c.Record[0x22]);
    }

    /// <summary>The experience above one level (docs/re/original-bugs.md): No and a refusal cost nothing; the option keeps
    /// it on Yes too, and one visit still gives no second level; the next visit does. Without the option Yes cuts it.</summary>
    [DkkFact]
    public void Training_cuts_the_experience_only_on_yes_and_the_option_keeps_it()
    {
        foreach (bool keep in new[] { false, true })
        {
            using var rig = new Rig { Keep = keep };
            var c = rig.Knight();
            BitConverter.GetBytes(3_000_000).CopyTo(c.Record, 0x62);
            int level = c.Record[0x4C];
            rig.Run(HallEntry.Train, 0, 1); // No
            Assert.Equal(3_000_000, BitConverter.ToInt32(c.Record, 0x62));
            Assert.Equal(level, c.Record[0x4C]);
            rig.Run(HallEntry.Train, 0, 0, null, null, HallEntry.Train, 0, null, null);
            Assert.Equal(level + 1, c.Record[0x4C]);
            Assert.Equal(keep, BitConverter.ToInt32(c.Record, 0x62) == 3_000_000);
            rig.Run(HallEntry.Train, 0, 0, null, null);
            Assert.Equal(keep ? level + 2 : level + 1, c.Record[0x4C]);
        }
    }

    /// <summary>A click on a name at the hall's WHO? prompt makes that member current and the prompt stays.</summary>
    [DkkFact]
    public void A_click_on_a_name_answers_who()
    {
        using var rig = new Rig();
        var c = rig.Knight();
        rig.Flow.Party.Members.Add(new EclCharacter(c.Record, c.Record.Length, c.Layout));
        rig.Flow.Party.CurrentIndex = 0;
        rig.Run(HallEntry.Train, TradeContext.MemberPick - 1, 1); // the second name, then EXIT
        Assert.Equal(1, rig.Flow.Party.CurrentIndex);
    }

    [DkkFact]
    public void Drop_leaves_an_empty_party()
    {
        using var rig = new Rig();
        rig.Knight();
        rig.Run(HallEntry.Remove, 0, 0);
        Assert.Empty(rig.Flow.Party.Members);
    }
}
