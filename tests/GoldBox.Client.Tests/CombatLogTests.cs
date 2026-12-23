using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>COMBAT LOG (ours, docs/info-panels.md): the fight's messages kept, and their page on every device.</summary>
public class CombatLogTests
{
    private sealed class Host : IScreenHost
    {
        public int Pops;
        public void Push(IScreen screen) { }
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static readonly ActionInput Input = new(InputBindings.Defaults());

    private static CombatLog Filled(int n)
    {
        var log = new CombatLog();
        for (int i = 1; i <= n; i++)
            log.Add("ORC", 14, $"message {i}");
        return log;
    }

    private static (CombatLogScreen Page, Host Host) Open(CombatLog log)
    {
        var host = new Host();
        return (new CombatLogScreen(null!, host, log), host);
    }

    private static void Key(CombatLogScreen page, Keys k)
    {
        Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        Input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        page.Update(Input);
    }

    private static void Pad(CombatLogScreen page, Buttons b)
    {
        Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        Input.Update(default, new GamePadState(default, default, new GamePadButtons(b), new GamePadDPad(
            b == Buttons.DPadUp ? ButtonState.Pressed : ButtonState.Released, b == Buttons.DPadDown ? ButtonState.Pressed : ButtonState.Released,
            b == Buttons.DPadLeft ? ButtonState.Pressed : ButtonState.Released, b == Buttons.DPadRight ? ButtonState.Pressed : ButtonState.Released)),
            default, TimeSpan.Zero, _ => null);
        page.Update(Input);
    }

    [Fact]
    public void The_log_keeps_the_newest_messages_up_to_its_limit_and_none_without_words()
    {
        var log = Filled(CombatLog.Limit + 5);
        Assert.Equal(CombatLog.Limit, log.Entries.Count);
        Assert.Equal("message 6", log.Entries[0].Text);
        Assert.Equal($"message {CombatLog.Limit + 5}", log.Entries[^1].Text);
        log.Clear();
        log.Add("ORC", 14, "  ");
        Assert.Empty(log.Entries);
    }

    [Fact]
    public void A_long_message_takes_as_many_rows_as_it_needs_with_the_name_first()
    {
        var rows = CombatLogScreen.Rows(new("Sir Longname IV", 11,
            "attacks a hill giant from behind, hitting for 12 points of damage")).ToList();
        Assert.True(rows.Count > 1);
        Assert.Equal(("SIR LONGNAME IV", 11), (rows[0].Name, rows[0].NameColour));
        Assert.All(rows, r => Assert.True(r.Name.Length + r.Text.Length <= CombatLogScreen.Width));
        Assert.All(rows.Skip(1), r => Assert.StartsWith("  ", r.Text));
        Assert.Equal("attacks a hill giant from behind, hitting for 12 points of damage",
            string.Join(' ', rows.Select(r => r.Text.Trim())), ignoreCase: true);
    }

    [Fact]
    public void Every_message_can_be_reached_by_key_pad_and_mouse()
    {
        var (page, _) = Open(Filled(60));
        int n = CombatLogScreen.PageRows;
        string First() => page.Shown[0];
        string Row(int i) => $"ORC message {i}";
        void AtNewest() => Assert.Equal(Row(60), page.Shown[^1], ignoreCase: true);
        void Top(int i) => Assert.Equal(Row(i), First(), ignoreCase: true);
        AtNewest();
        Key(page, Keys.Up);
        Top(60 - n);
        Key(page, Keys.Down);
        AtNewest();
        for (int i = 0; i < 5; i++)
            Key(page, Keys.Left);
        Top(1);
        for (int i = 0; i < 5; i++)
            Key(page, Keys.Right);
        AtNewest();
        Pad(page, Buttons.DPadUp);
        Top(60 - n);
        for (int i = 0; i < 5; i++)
            Pad(page, Buttons.DPadLeft);
        Top(1);
        page.MapClick(new ScreenClick(CombatLogScreen.NewerCol * 8, CombatLogScreen.PagerRow * 8 + 4, false));
        Top(1 + n);
        page.MapClick(new ScreenClick(2 * 8, CombatLogScreen.PagerRow * 8 + 4, false));
        Top(1);
    }

    [Fact]
    public void Each_device_closes_the_page()
    {
        var (page, host) = Open(Filled(3));
        Key(page, Keys.Escape);
        Key(page, Keys.F4);
        Pad(page, Buttons.B);
        Pad(page, Buttons.Start);
        Assert.Equal(4, host.Pops);
        Assert.Equal(GameAction.Cancel, page.MapClick(new ScreenClick(50, 50, true)));
    }

    [Fact]
    public void The_logs_key_and_button_clash_with_nothing_a_fight_reads()
    {
        var b = InputBindings.Defaults();
        Assert.Equal(["F4"], b.Keys(GameAction.CombatLog));
        Assert.Equal(["Start"], b.Buttons(GameAction.CombatLog));
        Assert.Equal([GameAction.CombatLog], b.ActionsFor(InputDevice.Keyboard, "F4"));
    }
}
