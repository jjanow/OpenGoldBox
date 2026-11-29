using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// The PAD option (docs/qol-plan.md "Lane I: PAD", user s80): which pad drives the game (<see cref="PadSelection"/>),
/// the switch between pads (no press of its own), the setting in the settings file, the row's value and the picker by
/// keys, mouse, the driving pad and another pad's A.
/// </summary>
public class PadSelectionTests
{
    private const string Xbox = "X360 Controller", XboxId = "b8810003-045e-0000-8e02-000010010000";

    private static PadInfo Pad(int slot, string name = Xbox, string id = XboxId) => new(slot, true, name, id);
    private static PadInfo Empty(int slot) => new(slot, false, "", "");

    private static GamePadState Down(params Buttons[] b) => new(default, default, new GamePadButtons(b.Aggregate((Buttons)0, (x, y) => x | y)), default);

    [Fact]
    public void Auto_reads_the_first_connected_pad_as_before()
    {
        PadInfo[] pads = [Empty(0), Pad(1), Pad(2, "Other", "1234")];
        Assert.Equal(1, PadSelection.Select(pads, null));
        Assert.Null(PadSelection.Select([Empty(0), Empty(1)], null));
        Assert.Null(PadSelection.Select([], null));
        // The same pad as FirstConnectedPad's.
        var states = pads.Select(p => p.Connected ? Down(Buttons.A) : default).ToArray();
        Assert.True(GoldBoxGame.FirstConnectedPad(pads.Length, i => states[i]).IsConnected);
        // An empty setting (no name, no identifier) is AUTO.
        Assert.Equal(1, PadSelection.Select(pads, new PadChoice("", "", 2)));
    }

    [Fact]
    public void The_chosen_pad_is_found_in_whatever_slot_it_sits()
    {
        var choice = new PadChoice("Other", "1234", 0);
        Assert.Equal(2, PadSelection.Select([Pad(0), Empty(1), Pad(2, "Other", "1234")], choice));
        Assert.Equal(3, PadSelection.Select([Pad(0), Pad(1), Empty(2), Pad(3, "Other", "1234")], choice));
    }

    [Fact]
    public void Two_pads_of_one_model_are_told_apart_by_the_remembered_slot()
    {
        var second = new PadChoice(Xbox, XboxId, 1);
        Assert.Equal(1, PadSelection.Select([Pad(0), Pad(1)], second));
        Assert.Equal(0, PadSelection.Select([Pad(0), Pad(1)], second with { Slot = 0 }));
        // Several match and none sits in the slot: they cannot be told apart, AUTO's pick.
        Assert.Equal(0, PadSelection.Select([Pad(0), Empty(1), Pad(2), Pad(3)], second));
    }

    [Fact]
    public void A_pad_that_is_not_connected_gives_way_to_autos_pick_and_is_taken_again_when_back()
    {
        var choice = new PadChoice("Other", "1234", 1);
        PadInfo[] both = [Pad(0), Pad(1, "Other", "1234")], unplugged = [Pad(0), Empty(1)], back = [Pad(0), Empty(1), Pad(2, "Other", "1234")];
        Assert.Equal(1, PadSelection.Select(both, choice));
        Assert.Equal(0, PadSelection.Select(unplugged, choice));
        Assert.Equal(2, PadSelection.Select(back, choice));
        Assert.Null(PadSelection.Select([Empty(0), Empty(1)], choice));
        // Two of one model, the second chosen, it unplugged: the one left drives (AUTO's pick too).
        Assert.Equal(0, PadSelection.Select([Pad(0), Empty(1)], new PadChoice(Xbox, XboxId, 1)));
    }

    [Fact]
    public void The_rows_value_numbers_the_connected_pads_in_slot_order()
    {
        PadInfo[] pads = [Empty(0), Pad(1), Pad(2)];
        Assert.Equal("AUTO", PadSelection.Shown(pads, null));
        Assert.Equal("2 X360 CONTROLLER", PadSelection.Shown(pads, new PadChoice(Xbox, XboxId, 2)));
        Assert.Equal("OTHER (NOT CONNECTED)", PadSelection.Shown(pads, new PadChoice("Other", "1234", 0)));
        Assert.Equal("PAD", PadSelection.Label("éé"));
        Assert.Equal([(1, pads[1]), (2, pads[2])], PadSelection.Numbered(pads));
    }

    [Fact]
    public void The_setting_is_kept_by_name_identifier_and_slot_and_defaults_to_auto()
    {
        var fresh = new ClientSettings();
        Assert.Null(fresh.Pad);
        Assert.Null(fresh.PadChoice);
        fresh.Pad = new PadChoice(Xbox, XboxId, 1);
        string json = fresh.ToJson();
        Assert.DoesNotContain("Empty", json);
        Assert.Equal(new PadChoice(Xbox, XboxId, 1), ClientSettings.FromJson(json).PadChoice);
        Assert.Null(ClientSettings.FromJson("{}").PadChoice);
        Assert.Null(ClientSettings.FromJson("""{"Pad": {"Name": "", "Identifier": "", "Slot": 3}}""").PadChoice);
    }

    [Fact]
    public void Switching_pads_gives_no_press_for_a_button_already_down_on_the_new_one()
    {
        var input = new ActionInput(InputBindings.Defaults());
        var t = TimeSpan.Zero;
        void Frame(GamePadState pad, int? slot)
        {
            t += TimeSpan.FromMilliseconds(16);
            input.Update(default, pad, slot, default, t, _ => null);
        }
        Frame(default, 0);
        Frame(Down(Buttons.A), 0);
        Assert.True(input.Pressed(GameAction.Confirm));
        Frame(default, 0);
        // The other pad holds A as the game switches to it: no press.
        Frame(Down(Buttons.A), 1);
        Assert.False(input.Pressed(GameAction.Confirm));
        Frame(default, 1);
        Frame(Down(Buttons.A), 1);
        Assert.True(input.Pressed(GameAction.Confirm));
        // Back held across a switch: no Controls tap when let go.
        Frame(default, 1);
        Frame(Down(Buttons.Back), 0);
        Frame(default, 0);
        Assert.False(input.Pressed(GameAction.Controls));
        Frame(Down(Buttons.Back), 0);
        Frame(default, 0);
        Assert.True(input.Pressed(GameAction.Controls));
    }

    private sealed class Host : IScreenHost
    {
        public int Pops;
        public void Push(IScreen screen) { }
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    private sealed class Rig
    {
        public PadInfo[] Pads = [Pad(0), Pad(1)];
        public GamePadState[] States = [Down(), Down()]; // connected, nothing pressed
        public int? Active = 0;
        public List<PadChoice?> Picks = [];
        public Host Host = new();
        public ActionInput Input = new(InputBindings.Defaults());
        public PadPickerScreen Screen;

        public Rig(PadChoice? current) =>
            Screen = new PadPickerScreen(new TextFont(new byte[177 * 8]), Host, () => Pads, i => States[i], () => Active, current, Picks.Add);

        public void Frame(params GameAction[] actions)
        {
            Input.Update(default, default, default, TimeSpan.Zero, _ => null);
            foreach (var a in actions)
                Input.Inject(a);
            Screen.Update(Input);
        }

        public void Click(int row, bool right = false)
        {
            Input.Update(default, default, default, TimeSpan.Zero, _ => null);
            if (Screen.MapClick(new ScreenClick(40, row * 8 + 4, right)) is { } a)
                Input.Inject(a);
            Screen.Update(Input);
        }
    }

    [Fact]
    public void The_picker_starts_on_the_setting_and_picks_by_keys()
    {
        var rig = new Rig(null);
        rig.Frame(GameAction.MenuDown);
        rig.Frame(GameAction.MenuDown);
        rig.Frame(GameAction.Confirm);
        Assert.Equal([new PadChoice(Xbox, XboxId, 1)], rig.Picks);
        Assert.Equal(1, rig.Host.Pops);

        var back = new Rig(new PadChoice(Xbox, XboxId, 1));
        back.Frame(GameAction.MenuUp);
        back.Frame(GameAction.MenuUp);
        back.Frame(GameAction.Confirm);
        Assert.Equal([null], back.Picks); // AUTO

        var cancel = new Rig(null);
        cancel.Frame(GameAction.MenuDown);
        cancel.Frame(GameAction.Cancel);
        Assert.Empty(cancel.Picks);
        Assert.Equal(1, cancel.Host.Pops);
    }

    [Fact]
    public void The_picker_picks_by_mouse_and_keeps_a_chosen_pad_that_is_not_connected()
    {
        var rig = new Rig(null);
        rig.Click(4); // rows from 3: AUTO, 1, 2
        Assert.Equal([new PadChoice(Xbox, XboxId, 0)], rig.Picks);

        var gone = new Rig(new PadChoice("Other", "1234", 5));
        gone.Click(5, right: true);
        Assert.Empty(gone.Picks);
        var keep = new Rig(new PadChoice("Other", "1234", 5));
        keep.Click(6); // AUTO, 1, 2, OTHER (NOT CONNECTED)
        Assert.Equal([new PadChoice("Other", "1234", 5)], keep.Picks);
    }

    [Fact]
    public void A_or_start_on_a_pad_that_does_not_drive_the_game_picks_it()
    {
        var rig = new Rig(null);
        rig.Frame();
        // The driving pad's A is Confirm through the actions, not a pick of its own.
        rig.States[0] = Down(Buttons.A);
        rig.Frame();
        Assert.Empty(rig.Picks);
        rig.States[1] = Down(Buttons.A);
        rig.Frame();
        Assert.Equal([new PadChoice(Xbox, XboxId, 1)], rig.Picks);

        // A button held when the picker opens is no pick.
        var held = new Rig(null);
        held.States[1] = Down(Buttons.Start);
        held.Frame();
        held.Frame();
        Assert.Empty(held.Picks);
        held.States[1] = Down();
        held.Frame();
        held.States[1] = Down(Buttons.Start);
        held.Frame();
        Assert.Single(held.Picks);
    }
}
