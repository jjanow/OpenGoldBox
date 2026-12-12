using GoldBox.Client.Input;
using GoldBox.Client.Play;
using Microsoft.Xna.Framework.Input;
using Xunit;
using static GoldBox.Client.Tests.CotabCommandLineTests;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's Amiga 3D command line <c>h0:2bcc4</c> (read s164, docs/re/cotab-amiga-art.md section 7.2): the menu routine
/// <c>h0:291fe</c> registers the key filter <c>h0:2819c</c>; flagged 0x82 / 0x84 / 0x86 / 0x88 turn and step, every
/// other flagged code goes to the pick <c>h0:237a2</c> (0x87 previous, 0x85 next, else the head). Order's Place mode
/// (<c>h0:1020</c>): 0x87 / 0x85 move the member up / down. In the <see cref="AmigaViewStatic"/> collection: it sets
/// <see cref="AmigaView.On"/>.
/// </summary>
[Collection(AmigaViewStatic.Name)]
public class CotabAmigaCommandLineTests
{
    private static void Key(Rig r, Keys k)
    {
        r.Input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
    }

    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_amiga_command_line_picks_with_the_keypad_and_gives_the_head_to_other_flagged_keys()
    {
        bool was = AmigaView.On;
        var r = Start();
        try
        {
            var party = r.Game.Memory.Party!;
            Assert.True(party.Members.Count > 2);
            int last = party.Members.Count - 1;
            // the Amiga art, then the DOS art with the Amiga keys forced on: the keys rule, not the art
            foreach (bool art in new[] { true, false })
            {
                AmigaView.On = art;
                r.Input.AmigaKeys = art ? null : true;
                party.CurrentIndex = 1;
                Key(r, Keys.NumPad1);                       // 0x85: the next
                Assert.Equal(2, party.CurrentIndex);
                party.CurrentIndex = 0;
                Key(r, Keys.NumPad7);                       // 0x87 from the head: the last
                Assert.Equal(last, party.CurrentIndex);
                Key(r, Keys.NumPad1);                       // the next from the last: the head
                Assert.Equal(0, party.CurrentIndex);
                party.CurrentIndex = 1;
                foreach (var k in new[] { Keys.D7, Keys.D1, Keys.D3, Keys.NumPad5, Keys.NumPad0 })
                {
                    Key(r, k);                              // the digits' row and keypad 5 / 0: nothing
                    Assert.Equal(1, party.CurrentIndex);
                }
                foreach (var k in new[] { Keys.NumPad3, Keys.NumPad9, Keys.Tab, Keys.Back, Keys.OemTilde })
                {
                    party.CurrentIndex = 1;
                    Key(r, k);                              // 0x83 / 0x81 / 0x09 / 0x08 / backtick's 0: the head
                    Assert.Equal(0, party.CurrentIndex);
                }
                party.CurrentIndex = 1;
                r.Input.Update(new KeyboardState(Keys.LeftControl), default, default, TimeSpan.Zero, _ => null);
                r.Input.Update(new KeyboardState(Keys.LeftControl, Keys.B), default, default, TimeSpan.Zero, _ => null);
                r.Screen.Update(r.Input);
                r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
                Assert.Equal(0, party.CurrentIndex);        // Ctrl-B: code 2 through the filter, flagged: the head (s173)
                party.CurrentIndex = 1;
                Press(r, GameAction.PreviousMember);        // the Client's Home stays
                Assert.Equal(0, party.CurrentIndex);
                Assert.Null(r.Runner.Pending);
            }

            // DOS's keys: the digits' row picks (0x17254), unchanged
            AmigaView.On = false;
            r.Input.AmigaKeys = false;
            party.CurrentIndex = 1;
            Key(r, Keys.D7);
            Assert.Equal(0, party.CurrentIndex);
        }
        finally
        {
            AmigaView.On = was;
            r.Input.AmigaKeys = null;
            r.Runner.Dispose();
        }
    }

    [CotabStartMenuFlowTests.CotabDataFact]
    public void Order_in_place_mode_takes_keypad_7_and_1_under_the_amiga_keys()
    {
        bool was = AmigaView.On;
        var r = Start();
        try
        {
            AmigaView.On = false;
            r.Input.AmigaKeys = true;
            var answers = new List<int>();
            r.Runner.Start(() =>
            {
                for (int i = 0; i < 3; i++)
                    answers.Add((int)r.Runner.Ask(new ChoiceRequest(null, ["PLACE", "EXIT"], false, 1)
                    {
                        PartySelect = true, CotabAmigaPlaceKeys = true,
                    })!);
            });
            Settle(r);
            Key(r, Keys.NumPad7);
            Settle(r);
            Key(r, Keys.NumPad3);                           // any other flagged code: nothing moves
            Key(r, Keys.D1);
            Key(r, Keys.NumPad1);
            Settle(r);
            Press(r, GameAction.NextMember);                // End stays
            for (int k = 0; k < 400 && answers.Count < 3; k++)
                Thread.Sleep(5);
            Assert.Equal([ChoiceRequest.PreviousMember, ChoiceRequest.NextMember, ChoiceRequest.NextMember], answers);
        }
        finally
        {
            AmigaView.On = was;
            r.Input.AmigaKeys = null;
            r.Runner.Dispose();
        }
    }

    private sealed class Stop : Exception;

    /// <summary>
    /// Curse's Amiga party-list click in Order's Place mode (h0:284ac with h0:e set): h0:fb2 (down one, the last to
    /// the head) until the clicked row is current, so the member lands on the clicked row. The DOS art keeps the
    /// Client's own click (one place towards the row).
    /// </summary>
    [Fact]
    public void Place_click_moves_the_member_to_the_clicked_row_on_the_amiga()
    {
        bool was = AmigaView.On;
        try
        {
            foreach (bool amiga in new[] { true, false })
            {
                AmigaView.On = amiga;
                var answers = new Queue<int>([0, TradeContext.MemberPick - 3, TradeContext.MemberPick - 0]);
                object? Ask(PlayerRequest r) => r is ChoiceRequest
                    ? answers.Count > 0 ? answers.Dequeue() : throw new Stop()
                    : null;
                var party = new GoldBox.Core.Ecl.EclParty();
                foreach (var n in new[] { "A", "B", "C", "D" })
                    party.Members.Add(new GoldBox.Core.Ecl.EclCharacter(null, 0x1A6, GoldBox.Core.Ecl.CreatureLayout.Cotab) { Name = n });
                party.CurrentIndex = 1;
                var t = new TradeContext
                {
                    Dialog = new Dialog(Ask, new TextWindow()), Text = new GameText(), Party = party, Pool = new uint[7],
                    Treasure = [], Random = _ => 0,
                };
                var basis = CampScreenTests.Camp(t);
                var camp = new CampContext
                {
                    Trade = t, State = basis.State, Spells = basis.Spells, Rest = basis.Rest, Memory = basis.Memory,
                    Cast = basis.Cast, CotabPics = true,
                };
                try
                {
                    CampScreens.Order(camp);
                }
                catch (Stop)
                {
                }
                string order = string.Concat(party.Members.Select(m => m.Name));
                Assert.Equal(amiga ? "BACD" : "ABCD", order); // Amiga: B to row 3 (ACDB), then row 0 (BACD); DOS art: down one, up one
                Assert.Equal(amiga ? 0 : 1, party.CurrentIndex);
            }
        }
        finally
        {
            AmigaView.On = was;
        }
    }
}
