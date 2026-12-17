using GoldBox.Core.Shell;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// SotSB's Modify on the shell's screen (<see cref="ShellModify"/>): the gate, the fields, the name.
/// </summary>
public class SotsbModifyScreenTests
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

    [SotsbDataFact]
    public void The_sheet_lights_the_hit_points_and_the_name_fields()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var r = ClientResources.Load(content);
        var rec = new byte[GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13.RecordSize];
        rec[0] = 3;
        System.Text.Encoding.Latin1.GetBytes("Ann").CopyTo(rec, 1);
        rec[0x70] = 20;
        rec[0x1B5] = 20;
        rec[0x1A7] = 1;
        var c = new GoldBox.Core.Ecl.EclCharacter(rec, rec.Length);
        // the engine's page (merge step 9) of SotSB's rule
        byte ColourOf(int field, int row, int col)
        {
            var l = GoldBox.Core.Shell.ShellSheetPage.Cells(SheetRules.Sotsb(r, c, 0, [], _ => ""), field < 0 ? null : field);
            return l.First(t => t.Row == row && t.Col == col).Colour;
        }
        Assert.Equal(11, ColourOf(-1, 1, 1)); // the name as the page draws it
        Assert.Equal(13, ColourOf(GoldBox.Core.Shell.ShellSheetPage.NameField, 1, 1));
        Assert.Equal(13, ColourOf(GoldBox.Core.Shell.ShellSheetPage.HpField, 18, 4));
        Assert.Equal(10, ColourOf(-1, 18, 4));
    }

    /// <summary>
    /// Load save A, Modify Guy de Valois (Create's 200,000 experience) on the shell's screen: the gate takes Up / Down for the
    /// member; Up, Up to the name; RENAME asks the whole name; EXIT puts the old one back, KEEP keeps the new one.
    /// </summary>
    [SotsbDataFact]
    public void Modify_renames_and_exit_puts_the_name_back()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        var temp = Directory.CreateTempSubdirectory("goldbox-sotsb-modify-");
        try
        {
            using var runner = new ScriptRunner();
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            player.SaveFolder = temp.FullName;
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            var answers = new Queue<object?>();
            var asked = new List<PlayerRequest>();
            object? Ask(PlayerRequest q)
            {
                asked.Add(q);
                if (answers.Count == 0)
                    throw new InvalidOperationException("no answer for " + q.GetType().Name);
                var a = answers.Dequeue();
                return HallAnswers.Answer(q, a);
            }
            var flow = new PartyMenuFlow(Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(temp.FullName, "por")), 1)
            {
                Sotsb = new SotsbMenuHooks
                {
                    NewGame = (party, demo) => game = PorGame.SotsbNewGame(content, art, party, who, 1, demo),
                    Load = l => game = PorGame.LoadSotsbSave(content, art, Path.Combine(Dir()!, $"SAVGAM{l}.DAT"), who, 1),
                    Save = (l, g) => player.SaveSotsb(l, g, "menu"),
                    RosterFolder = Path.Combine(temp.FullName, "characters"),
                    ProgramDs = GoldBox.Data.Sotsb.SotsbProgram.StartMenuSegment(content),
                    Recalc = GoldBox.Data.Sotsb.SotsbProgram.RecalcFor(content),
                },
                SaveSlots = () => ['A'],
                Quit = () => { },
                SaveGame = (l, party, g) => null,
                Resources = player.Resources,
            };
            answers.Enqueue(HallEntry.Load);
            answers.Enqueue(0); // slot A
            foreach (bool keep in new[] { false, true })
            {
                answers.Enqueue(HallEntry.Modify);
                answers.Enqueue(0); // Pick Character: Select
                answers.Enqueue(ModifyKey.Up); // the hit points
                answers.Enqueue(ModifyKey.Up); // the name
                answers.Enqueue(ModifyKey.Right); // not a key of the name
                answers.Enqueue(new ShellModifyAnswer(ModifyKey.Other, Rename: true));
                answers.Enqueue("Zed");
                answers.Enqueue(keep ? ModifyKey.Keep : ModifyKey.Exit);
            }
            answers.Enqueue(HallEntry.Exit);
            answers.Enqueue(0); // Quit to DOS: yes
            answers.Enqueue(0); // Game NOT saved: quit anyway
            flow.Run();

            Assert.Contains(asked, q => q is ChoiceRequest { UpAnswer: ChoiceRequest.PreviousMember, DownAnswer: ChoiceRequest.NextMember });
            var pages = asked.OfType<ModifyRequest>().ToList();
            Assert.Equal(10, pages.Count);
            Assert.Equal([0, ShellSheetPage.HpField, ShellSheetPage.NameField, ShellSheetPage.NameField, ShellSheetPage.NameField],
                pages.Take(5).Select(p => p.Page.Field));
            Assert.Equal(["RENAME", "KEEP", "EXIT"], pages[2].Page.Words);
            Assert.Equal("ZED", pages[4].Page.Sheet.Name, ignoreCase: true);
            Assert.StartsWith("Guy", pages[5].Page.Sheet.Name, StringComparison.OrdinalIgnoreCase); // EXIT
            var guy = flow.Party.Members[0];
            Assert.Equal("ZED", guy.Name);
            Assert.Equal(1, guy.Record[0x100]); // Keep ran
        }
        finally
        {
            temp.Delete(true);
        }
    }
}
