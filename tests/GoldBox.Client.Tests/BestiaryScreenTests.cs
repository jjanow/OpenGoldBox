using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>The bestiary behind the journal (POR-Q2; docs/journal.md "Bestiary").</summary>
public class BestiaryScreenTests
{
    private static readonly TextFont Font = new(new byte[177 * 8]);

    private static BestiaryEntry E(int n) => new(new((byte)n, 1, 0), $"MONSTER {n:00}", 4, 19, 9, 1, 5, ["1 FOR 1D6"], [13, 14, 15, 16, 17], 27);

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static EncounterState Encounter(params (int Slot, int Disk, byte Id, byte Picture)[] kinds)
    {
        var state = new EncounterState();
        foreach (var (slot, disk, id, picture) in kinds)
        {
            state.LoadedFrom[slot] = (disk, id, picture);
            for (int k = 0; k < 2; k++)
            {
                var c = new EclCharacter();
                c[CreatureField.IconOrder] = (byte)slot;
                state.Monsters.Add(c);
            }
        }
        return state;
    }

    [Fact]
    public void Who_was_fought_is_kept_in_the_save_and_an_older_save_has_none()
    {
        QolSaveSections a = new(), b = new();
        BestiaryLog log = new(), other = new();
        log.Follow(() => null, a);
        other.Follow(() => null, b);
        Assert.Null(a.Attach(Blank()).Qol); // nobody met: no section
        log.Fought(Encounter((8, 1, 12, 3))); // no game running
        Assert.Empty(log.Met);
        log.Add(Encounter((8, 1, 12, 3), (9, 1, 7, 4)));
        log.Add(Encounter((8, 2, 7, 5), (9, 2, 40, 6)));
        Assert.Equal([new(12, 1, 3), new(7, 1, 4), new(40, 2, 6)], log.Met);
        b.Restore(a.Attach(Blank()));
        Assert.Equal(log.Met, other.Met);
        b.Restore(Blank());
        Assert.Empty(other.Met);
    }

    [Fact]
    public void The_mirror_image_and_one_no_script_loaded_are_no_monsters()
    {
        var log = new BestiaryLog();
        var duel = Encounter((8, 1, 12, 3));
        duel.Duel = true;
        log.Add(duel);
        var unknown = Encounter((8, 1, 12, 3));
        unknown.LoadedFrom.Clear();
        log.Add(unknown);
        Assert.Empty(log.Met);
    }

    [Fact]
    public void A_damaged_section_loads_what_can_be_read()
    {
        QolSaveSections q = new();
        var log = new BestiaryLog();
        log.Follow(() => null, q);
        foreach (string json in new[] { "5", "{\"met\":7}", "{\"met\":[1,{\"id\":300,\"disk\":1,\"picture\":1},{\"id\":3,\"disk\":9,\"picture\":1},{\"id\":\"x\"}]}" })
        {
            q.Restore(Blank() with { Qol = new() { ["bestiary"] = System.Text.Json.Nodes.JsonNode.Parse(json) } });
            Assert.Empty(log.Met);
        }
        q.Restore(Blank() with { Qol = new() { ["bestiary"] = System.Text.Json.Nodes.JsonNode.Parse(
            "{\"met\":[{\"id\":3,\"disk\":2,\"picture\":1},{\"id\":3,\"disk\":4,\"picture\":1}]}") } });
        Assert.Equal([new(3, 2, 1)], log.Met);
    }

    [Fact]
    public void The_page_scrolls_and_goes_back_with_keys_pad_and_mouse()
    {
        var host = new HostStub();
        var screen = new BestiaryScreen(Font, host, [.. Enumerable.Range(0, 20).Select(E)]);
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);
        Press(screen, input, GameAction.MenuDown);
        Assert.Equal(1, screen.Selected);
        Press(screen, input, GameAction.MenuRight);
        Assert.Equal(10, screen.Selected);
        screen.Draw(f, input);
        Assert.Null(screen.MapClick(new ScreenClick(20, 3 * 8 + 2, false)));
        Assert.Equal(2, screen.Selected); // the first row shown
        screen.Hover(20, 5 * 8 + 2);
        Assert.Equal(4, screen.Selected);
        Assert.Equal(GameAction.Cancel, screen.MapClick(new ScreenClick(20, 3 * 8 + 2, true)));
        foreach (var back in new[] { GameAction.Cancel, GameAction.Automap, GameAction.Journal, GameAction.Controls })
            Press(screen, input, back);
        Assert.Equal(4, host.Pops);
        var none = new BestiaryScreen(Font, host, []);
        Press(none, input, GameAction.MenuDown);
        none.Draw(f, input);
    }

    [Fact]
    public void The_journal_opens_it_with_M_the_left_stick_and_a_click()
    {
        var host = new HostStub();
        var journal = new JournalScreen(Font, host, new JournalLog());
        var screen = new JournalWithQuests(journal, Font, host, () => new QuestScreen(Font, host, () => [], () => []), () => new BestiaryScreen(Font, host, []));
        var input = new ActionInput(InputBindings.Defaults());
        screen.Draw(new IndexedFrame(320, 200), input);
        int y = JournalWithQuests.Line * 8 + 3;
        Assert.Equal(GameAction.View, screen.MapClick(new ScreenClick(20, y, false)));
        Assert.Equal(GameAction.Automap, screen.MapClick(new ScreenClick(JournalWithQuests.BestiaryColumn * 8 + 4, y, false)));
        Assert.Equal(GameAction.Cancel, screen.MapClick(new ScreenClick(JournalWithQuests.BestiaryColumn * 8 + 4, y, true)));
        Press(screen, input, GameAction.Automap);
        Assert.IsType<BestiaryScreen>(Assert.Single(host.Pushed));
        foreach (var d in new[] { InputDevice.Keyboard, InputDevice.Gamepad })
        {
            Assert.True(PromptLabels.For(input.Bindings, GameAction.View, d).Length + " QUESTS".Length < JournalWithQuests.BestiaryColumn - 2);
            Assert.True(JournalWithQuests.BestiaryColumn + PromptLabels.For(input.Bindings, GameAction.Automap, d).Length + " BESTIARY".Length <= 39);
        }
    }

    /// <summary>Every monster of the player's game: its lines fit the page and its icon is there; hit dice, hit points, saves and base values are the record's.</summary>
    [PorFact]
    public void Every_monster_of_the_game_fits_the_page()
    {
        var content = new PorGameDirectory(PorData.Dir!);
        var art = new CombatArt(content);
        var items = content.ItemTypes();
        Assert.NotNull(items);
        var ids = new HashSet<int>();
        int armed = 0;
        for (int disk = 1; disk <= 8; disk++)
            for (int id = 0; id < 256; id++)
            {
                if (content.Monster(disk, id) is not { } data)
                    continue;
                ids.Add(id);
                var met = new MetMonster((byte)id, disk, 0);
                var e = BestiaryEntry.Of(met, data, items);
                var plain = BestiaryEntry.Of(met, data, null);
                Assert.Equal((data.Record[0x73], data.Record[0x32]), ((byte)e.HitDice, (byte)e.HitPoints));
                Assert.Equal((60 - data.Record[0xA9], 60 - data.Record[0x2D], (int)data.Record[0x72]), (plain.ArmourClass, plain.Thac0, plain.Move));
                Assert.Equal(data.Record.Skip(0x6D).Take(5).Select(b => (int)b), e.Saves);
                Assert.InRange(e.ArmourClass, -12, 12);
                Assert.InRange(e.Thac0, -5, 21);
                Assert.InRange(e.Name.Length, 1, 15);
                var (beside, below) = BestiaryScreen.Figures(e);
                Assert.InRange(beside.Count, 3, 5);
                Assert.All(beside, l => Assert.True(l.Length <= 29, l));
                Assert.All(below, l => Assert.True(l.Length <= 36, l));
                armed += e.Attacks.SequenceEqual(plain.Attacks) ? 0 : 1;
            }
        Assert.Equal(116, ids.Count);
        Assert.True(armed > 10, $"{armed}"); // readied weapons count
        for (int p = 0; p < 128; p++)
            if (art.Monster(p, false) is { } icon)
                Assert.True(icon is { Width: <= 48, Height: <= 48 }, $"{p}: {icon.Width} x {icon.Height}");
    }

    private static EngineSaveDocument Blank() => new()
    {
        FormatVersion = EngineSaveDocument.CurrentFormatVersion, Module = null!, Vm = "", Memory = [], Position = null!, Script = null!,
    };

    private sealed class HostStub : IScreenHost
    {
        public int Pops;
        public List<IScreen> Pushed { get; } = [];
        public void Push(IScreen screen) => Pushed.Add(screen);
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }
}
