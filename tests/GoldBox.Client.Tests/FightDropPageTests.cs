using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// The fight's View → Items / Drop pages against DOSBox-X (s69, save D's goblin fight from <c>money-fight</c>, Darkstar
/// with a scroll flagged for scribing): the box texts of Drop's warning and the scroll's warning type per character
/// (START 0x77F8 with DS:4A00 set, as the panel's texts); the coin pick after a drop shows the new encumbrance
/// (the program leaves the old one until the page is drawn again: fixed, s233).
/// </summary>
public class FightDropPageTests
{
    [Fact]
    public void Drops_warning_types_into_the_box_before_the_question()
    {
        var seen = new List<(PlayerRequest Q, bool Box)>();
        var view = new CombatView { Speed = 3 };
        var c = new EclCharacter { Name = "DARKSTAR" };
        byte[] darts = new byte[0x3F];
        darts[FightSpells.ItemCount] = 11;
        var chooser = new CombatChooser(q => { seen.Add((q, view.Page?.Box is not null)); return q is ChoiceRequest ? 1 : null; }, view)
        {
            Typing = () => true,
            TypingClock = () => TimeSpan.Zero,
        };
        view.Page = new CombatPage();
        Assert.False(chooser.ConfirmDrop(c, darts));
        var typing = seen.TakeWhile(s => s.Q is DelayRequest).ToList();
        Assert.True(typing.Count > 10, $"{typing.Count} typed characters");
        Assert.All(typing, s => Assert.True(s.Box));                    // the box is on the page while it types
        Assert.All(typing, s => Assert.Equal(TimeSpan.FromMilliseconds(9), ((DelayRequest)s.Q).Duration));
        Assert.IsType<ChoiceRequest>(seen[typing.Count].Q);               // then the question
    }

    [Fact]
    public void The_coin_pick_and_the_view_page_show_the_encumbrance_after_a_drop()
    {
        object? answer = null;
        var view = new CombatView();
        var chooser = new CombatChooser(_ => answer, view) { Pauses = false };
        var c = new EclCharacter { Name = "DARKSTAR" };
        c.SetWord(Money.Platinum, 2);
        c.SetWord(Money.Weight, 103);
        answer = new ListAnswer(0, 0);
        chooser.ChooseView(c, [ViewEntry.Drop, ViewEntry.Exit]);
        c.SetWord(Money.Platinum, 0);                                    // the drop
        c.SetWord(Money.Weight, 101);
        answer = new ListAnswer(1, 0);                                   // the coin pick's Exit
        chooser.ChooseCoins(c, []);
        Assert.Equal(["101"], Encumbrance());
        chooser.ChooseView(c, [ViewEntry.Drop, ViewEntry.Exit]);
        Assert.Equal(["101"], Encumbrance());

        List<string> Encumbrance() => [.. view.Page!.Texts.Where(t => t.Row == 17 && t.Col == 34).Select(t => t.Text.Trim())];
    }
}
