using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Data.Module;
using GoldBox.Client.Tests.Support;
using Xunit.Abstractions;

namespace GoldBox.Client.Tests;

/// <summary>
/// QoL JOURNAL (docs/journal.md): entries are read off the script texts as they are printed, recorded once each with
/// where and when only while the option is on, kept in the engine save's <c>qol.journal</c> section, and listed on the
/// journal screen.
/// </summary>
public class JournalTests(ITestOutputHelper output)
{
    private static readonly JournalPlace Here = new(1, 1, 15, 4, Facing.West, 0, 0, 2, 14, 5);

    private static JournalLog Log(bool on = true) => new() { Recording = on, Where = () => Here };

    [Theory]
    [InlineData("WRITE DOWN ENTRY 7.", new[] { 7 })]
    [InlineData("FILE THIS AS ENTRIES 23 AND 14.", new[] { 23, 14 })]
    [InlineData("SOME NOTE. (ENTRY 40)", new[] { 40 })]
    [InlineData("entries 5, 6 and 9", new[] { 5, 6, 9 })]
    [InlineData("ONE ENTRY SAYS 'ITEM 213'", new int[0])]
    [InlineData("THE ENTRY HAS TWO DOORS.", new int[0])]
    [InlineData("THE ENTRANCE IS SHUT. 12 MEN.", new int[0])]
    [InlineData("SEE ENTRIES 4, AND 5.", new[] { 4, 5 })]
    [InlineData("YOU NOTE PROCLAMATION CI.", new[] { -101 })]
    [InlineData("PROCLAMATIONS LXIV, LXXVIII, CIX, AND LIX.", new[] { -64, -78, -109, -59 })]
    [InlineData("PROCLAMATIONS HANG HERE", new int[0])]
    public void Entry_numbers_are_read_from_the_words_entry_and_entries(string text, int[] numbers) =>
        Assert.Equal(numbers, JournalLog.Find(text).Select(f => f.Kind == JournalKind.Proclamation ? -f.Number : f.Number));

    [Fact]
    public void Roman_numerals_read_and_write_in_their_usual_form()
    {
        Assert.Equal([101, 126, 204, 4, 9], new[] { "CI", "CXXVI", "CCIV", "IV", "ix" }.Select(r => JournalLog.FromRoman(r)!.Value));
        Assert.Null(JournalLog.FromRoman("IIII"));
        Assert.Null(JournalLog.FromRoman("MDX!"));
        Assert.Equal("CXXXIV", JournalLog.Roman(134));
    }

    [Fact]
    public void A_proclamation_or_tale_printed_from_a_variable_joins_the_message()
    {
        var log = Log();
        log.Printed("YOU NOTE ", clear: true);
        log.Printed("PROCLAMATION", clear: false);              // PoR prints no space before the numeral
        log.Printed("CXXVI AND CX.", clear: false);
        log.Printed("YOU HEAR TAVERN TALE ", clear: true);
        log.Printed("7", clear: false);
        log.Printed("SEE ENTRY 7.", clear: true);              // an entry 7 is not tale 7
        Assert.Equal(["PR CXXVI", "PR CX", "TALE 7", "7"], log.Entries.Select(e => e.Label));
        var back = new JournalLog();
        back.Reset(JournalLog.FromJson(log.ToJson()));
        Assert.Equal(log.Entries, back.Entries);
    }

    [Fact]
    public void A_number_printed_on_its_own_joins_the_message_and_each_entry_is_kept_once()
    {
        var log = Log();
        var added = new List<int>();
        log.Added += e => added.Add(e.Number);
        log.Printed("WRITE DOWN ENTRY ", clear: true);
        Assert.Empty(log.Entries);
        log.Printed("43", clear: false);
        log.Printed(".", clear: false);                        // the same message: not taken again
        Assert.Equal([43], added);
        log.Printed("AS ENTRY 43 AND 12.", clear: true);        // a new message: 43 is known, 12 is new
        Assert.Equal([43, 12], log.Entries.Select(e => e.Number));
        Assert.Equal(Here, log.Entries[0].Place);
        log.NewLine();
        log.Printed("ENTRY", clear: true);
        log.Printed("5", clear: false);                         // "ENTRY" + "5" with no space is no entry word
        Assert.Equal(2, log.Entries.Count);
    }

    [Fact]
    public void Off_records_nothing_and_keeps_the_list()
    {
        var log = Log(on: false);
        log.Printed("AS ENTRY 3.", clear: true);
        Assert.Empty(log.Entries);
        log.Recording = true;
        log.Printed("AS ENTRY 3.", clear: true);
        log.Recording = false;
        log.Printed("AS ENTRY 4.", clear: true);
        Assert.Equal([3], log.Entries.Select(e => e.Number));
    }

    [Fact]
    public void The_save_section_round_trips_and_is_left_out_when_empty()
    {
        var sections = new QolSaveSections();
        var log = Log();
        log.Register(sections);
        var empty = sections.Attach(Blank());
        Assert.Null(empty.Qol);                                 // nothing recorded: the save is as without the option
        log.Printed("ENTRY 30. ", clear: true);
        log.Printed("ENTRIES 8 AND 21.", clear: false);
        var save = sections.Attach(Blank());
        Assert.NotNull(save.Qol?[JournalLog.SectionKey]);
        var other = Log();
        var back = new QolSaveSections();
        other.Register(back);
        back.Restore(save);
        Assert.Equal(log.Entries, other.Entries);
        back.Reset();                                           // a new game: empty
        Assert.Empty(other.Entries);
        back.Restore(save);
        back.Restore(Blank());                 // an old save without the section: empty
        Assert.Empty(other.Entries);
    }

    [Fact]
    public void The_screen_lists_the_entries_and_goes_back_with_keys_pad_and_mouse()
    {
        var log = Log();
        for (int i = 1; i <= 20; i++)
            log.Printed($"ENTRY {i}", clear: true);
        Assert.Equal("1         1 15,4 W    DAY 3 14:05", JournalScreen.Row(log.Entries[0]));
        Assert.All(log.Entries, e => Assert.True(JournalScreen.Row(e).Length <= 37));
        var host = new HostStub();
        var screen = new JournalScreen(new TextFont(new byte[177 * 8]), host, log);
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);
        screen.Draw(f, input);
        Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.Journal);               // F2 / right stick down closes it again
        Assert.Equal(1, host.Pops);
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        Assert.Null(screen.MapClick(new ScreenClick(20, 20 * 8 + 4, false)));   // MORE pages
        Assert.Equal(GameAction.Cancel, screen.MapClick(new ScreenClick(20, 50, true)));
        Assert.Equal(["F2"], InputBindings.Defaults().Keys(GameAction.Journal));
        Assert.Equal(["RightThumbstickDown"], InputBindings.Defaults().Buttons(GameAction.Journal));
    }

    [Fact]
    public void The_pads_right_stick_down_and_F2_press_journal()
    {
        var input = new ActionInput(InputBindings.Defaults());
        var pad = new Microsoft.Xna.Framework.Input.GamePadState(
            new Microsoft.Xna.Framework.Input.GamePadThumbSticks(Microsoft.Xna.Framework.Vector2.Zero, new Microsoft.Xna.Framework.Vector2(0, -1)),
            default, default, default);
        input.Update(default, pad, default, TimeSpan.Zero, _ => null);
        Assert.True(input.Pressed(GameAction.Journal));
        Assert.Equal(InputDevice.Gamepad, input.LastDevice);
        var keys = new ActionInput(InputBindings.Defaults());
        keys.Update(new Microsoft.Xna.Framework.Input.KeyboardState(Microsoft.Xna.Framework.Input.Keys.F2), default, default, TimeSpan.Zero, _ => null);
        Assert.True(keys.Pressed(GameAction.Journal));
    }

    /// <summary>The journal is standard since s207: no OPTIONS row, a new log records, an old settings file's key is ignored.</summary>
    [Fact]
    public void The_journal_has_no_switch_and_records_by_default()
    {
        Assert.True(new JournalLog().Recording);
        var groups = OptionGroups.Build(new ClientSettings(), new OptionHooks { Saved = () => { } });
        Assert.DoesNotContain(groups, g => g.Name == "JOURNAL");
        Assert.DoesNotContain(groups.SelectMany(g => g.Toggles), t => t.Label == "JOURNAL");
        Assert.DoesNotContain("Journal", ClientSettings.FromJson("{\"Journal\": false}").ToJson());
    }

    /// <summary>
    /// Every PRINT / PRINTCLR text of every PoR v1.3 block, in block order (a PRINTCLR starts a message, PRINTRET breaks
    /// a line, a PRINT of an immediate is that number, a GOSUB to a run of texts adds that run, as the shared "... UNDER
    /// ENTRY " of block 13 that its callers follow with the number): the journal items the detector finds. Texts printed
    /// from a string variable (block 0's proclamation of the day) are left out here. No game text is quoted.
    /// </summary>
    [PorFact]
    public void The_por_scripts_name_these_entries()
    {
        var dir = TestRig.PorDir()!;
        var game = new Data.Por.PorGameDirectory(dir);
        var entries = new SortedSet<int>();
        var proclamations = new SortedSet<int>();
        foreach (var (_, file) in game.EclFiles())
            foreach (var e in file.Entries)
            {
                var an = new EclAnalysis(file.Decode(e));
                var log = new JournalLog { Recording = true, Where = () => Here };
                var order = an.Instructions.Keys.Order().ToList();
                void Feed(EclInstruction insn, bool inSub)
                {
                    if (insn.Op == EclOpcodes.PrintRet)
                        log.NewLine();
                    if (!inSub && insn.Op == EclOpcodes.Gosub && insn.Operands is [{ Word: { } target }, ..])
                    {
                        int at = order.IndexOf(EclLayout.AddressToOffset(target));
                        for (int k = at; k >= 0 && k < order.Count; k++)
                        {
                            var sub = an.Instructions[order[k]];
                            if (sub.Op is not (EclOpcodes.Print or EclOpcodes.PrintClr or EclOpcodes.PrintRet))
                                break;
                            Feed(sub, true);
                        }
                    }
                    if (insn.Op is not (EclOpcodes.Print or EclOpcodes.PrintClr) || insn.Operands is not [var o, ..])
                        return;
                    string text = o.Text ?? (o.Type == 0 ? o.Lo.ToString(System.Globalization.CultureInfo.InvariantCulture) : "#");
                    log.Printed(text, insn.Op == EclOpcodes.PrintClr);
                }
                foreach (int off in order)
                    Feed(an.Instructions[off], false);
                entries.UnionWith(log.Entries.Where(j => j.Kind == JournalKind.Entry).Select(j => j.Number));
                proclamations.UnionWith(log.Entries.Where(j => j.Kind == JournalKind.Proclamation).Select(j => j.Number));
            }
        output.WriteLine("entries " + string.Join(",", entries));
        output.WriteLine("proclamations " + string.Join(",", proclamations.Select(JournalLog.Roman)));
        Assert.Equal(PorEntries, entries);
        Assert.Equal(PorProclamations, proclamations);
    }

    /// <summary>The entry numbers PoR v1.3's area texts name (read s76 with the test above).</summary>
    private static readonly int[] PorEntries =
        [3, 7, 8, 10, 11, 14, 16, 19, 20, 21, 23, 25, 26, 27, 28, 29, 30, 31, 33, 35, 37, 38, 40, 41, 42, 43, 46, 47, 48, 49,
         50, 51, 53, 55, 56, 57];

    /// <summary>The proclamations PoR v1.3's area texts name in a text of their own (the rest come from a string variable).</summary>
    private static readonly int[] PorProclamations = [59, 64, 78, 109];

    /// <summary>Save A on the real game: the place is read off the game (script, square, facing, clock), the Client
    /// player's PRINT feeds the journal, and a new game empties it (<see cref="QolSaveSections.Reset"/>).</summary>
    [PorFact]
    public void The_client_players_prints_record_with_the_games_place()
    {
        var d = TestRig.PorDir()!;
        var dir = new Data.Por.PorGameDirectory(d);
        var art = Data.Por.PorViewArt.Load(dir);
        var runner = new ScriptRunner();
        Data.Por.PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(dir), Game = () => game, TypesText = false };
        player.Journal.Register(player.Qol);
        game = Data.Por.PorGame.FromSave(dir, art, dir.Find("SAVGAMA.DAT")!, new Data.Por.PorPlayer(player, player, player, player, Qol: player.Qol), 7);
        var place = JournalPlace.Of(game);
        Assert.Equal((20, 15, 4, Facing.West, 10, 50), (place.Script, place.X, place.Y, place.Facing, place.Hours, place.Minutes));
        player.Journal.Where = () => JournalPlace.Of(game);
        player.Journal.Recording = false;                       // (tests only since s207) off: nothing
        player.Print("SEE ENTRY 9.", true);
        Assert.Empty(player.Journal.Entries);
        player.Journal.Recording = true;
        player.Print("WRITE DOWN ENTRY ", true);
        player.Print("7", false);
        player.PrintReturn();
        player.Print("TAVERN TALE 2", false);
        Assert.Equal(["7", "TALE 2"], player.Journal.Entries.Select(e => e.Label));
        Assert.Equal(place, player.Journal.Entries[0].Place);
        player.Qol.Reset();
        Assert.Empty(player.Journal.Entries);
    }

    /// <summary>A save document with nothing in it (the sections only are looked at).</summary>
    private static EngineSaveDocument Blank() => new()
    {
        FormatVersion = EngineSaveDocument.CurrentFormatVersion, Module = null!, Vm = "", Memory = [], Position = null!, Script = null!,
    };

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private sealed class HostStub : IScreenHost
    {
        public int Pops;
        public void Push(IScreen screen) { }
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }
}
