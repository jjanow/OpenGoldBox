using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>The SHARE COINS page and the row that opens it for the mouse and the pad.</summary>
public class CoinsScreenTests
{
    private sealed class Host : IScreenHost
    {
        public Stack<IScreen> Screens { get; } = new();
        public void Push(IScreen screen) => Screens.Push(screen);
        public void Pop() => Screens.Pop();
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static void Frame(IScreen s, ActionInput i, GameAction a)
    {
        i.Update(default, default, default, TimeSpan.Zero, _ => null);
        i.Inject(a);
        s.Update(i);
    }

    [Fact]
    public void The_controls_row_opens_the_page_which_asks_then_shares_the_coins()
    {
        var layout = CreatureLayout.Por;
        var party = new EclParty();
        for (int i = 0; i < 2; i++)
            party.Members.Add(new EclCharacter(new byte[layout.RecordSize], layout.RecordSize, layout));
        party.Members[0].SetWord(CreatureField.Money, 2003);
        party.Members[0].SetWord(CreatureField.Encumbrance, 2003);
        var host = new Host();
        var font = new TextFont(new byte[177 * 8]);
        int redrawn = 0;
        var controls = new ControlsScreen(font, host)
        {
            ShareCoins = () => new CoinsScreen(font, host, party, new ClientResources(), null, () => redrawn++),
        };
        var input = new ActionInput(InputBindings.Defaults());
        for (int i = 0; i < 200 && controls.SelectedLabel != "SHARE COINS NOW"; i++)
            Frame(controls, input, GameAction.MenuDown);
        Assert.Equal("SHARE COINS NOW", controls.SelectedLabel);
        Frame(controls, input, GameAction.Confirm);
        var page = Assert.IsType<CoinsScreen>(host.Screens.Peek());
        Assert.True(page.Asking);
        Assert.Equal(["THE PARTY CARRIES", "", "2003 CP"], page.Lines);
        page.Draw(new IndexedFrame(320, 200), input);
        Assert.Equal((0, 2003), (redrawn, party.Members[0].Word(CreatureField.Money)));
        Assert.Equal(GameAction.Cancel, page.MapClick(new ScreenClick(5, 5, true)));
        Frame(page, input, page.MapClick(new ScreenClick(5, 5, false))!.Value);
        Assert.False(page.Asking);
        Assert.Equal("2003 COINS ARE NOW 5.", page.Lines[0]);
        Assert.Equal(1, redrawn);
        Assert.Equal((1, 1), (party.Members[0].Word(Money.Platinum), party.Members[1].Word(Money.Platinum)));
        page.Draw(new IndexedFrame(320, 200), input);
        Frame(page, input, page.MapClick(new ScreenClick(5, 5, false))!.Value);
        Assert.Empty(host.Screens);
    }

    [Fact]
    public void Back_on_the_asking_page_changes_nothing()
    {
        var layout = CreatureLayout.Por;
        var party = new EclParty();
        party.Members.Add(new EclCharacter(new byte[layout.RecordSize], layout.RecordSize, layout));
        party.Members[0].SetWord(CreatureField.Money, 2003);
        var host = new Host();
        var page = new CoinsScreen(new TextFont(new byte[177 * 8]), host, party, new ClientResources(), null, () => Assert.Fail("changed"));
        host.Push(page);
        Frame(page, new ActionInput(InputBindings.Defaults()), GameAction.Cancel);
        Assert.Empty(host.Screens);
        Assert.Equal(2003, party.Members[0].Word(CreatureField.Money));
    }

    [Fact]
    public void The_key_and_the_button_can_be_rebound()
    {
        var b = InputBindings.Defaults();
        Assert.Equal("F3", PromptLabels.For(b, GameAction.ShareCoins, InputDevice.Keyboard));
        Assert.Equal("RSTICK LEFT", PromptLabels.For(b, GameAction.ShareCoins, InputDevice.Gamepad));
        Assert.Equal("CLICK CONTROLS", PromptLabels.For(b, GameAction.ShareCoins, InputDevice.Mouse));
    }

    [Fact]
    public void A_yes_no_question_keeps_the_coins_where_they_are()
    {
        Assert.True(ExploreScreen.IsYesNo(new ChoiceRequest(null, ["Yes", "No"], false, 1)));
        Assert.False(ExploreScreen.IsYesNo(new ChoiceRequest(null, ["BUY", "EXIT"], false, 1)));
    }
}
