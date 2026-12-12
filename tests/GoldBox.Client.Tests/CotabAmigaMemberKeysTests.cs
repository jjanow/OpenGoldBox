using GoldBox.Client.Input;
using GoldBox.Client.Play;
using Microsoft.Xna.Framework.Input;
using Xunit;
using static GoldBox.Client.Tests.CotabCommandLineTests;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's Amiga menu helper <c>h0:d74c</c> (read s163, docs/re/cotab-amiga-art.md section 7): flagged keys go to the pick
/// <c>h0:237a2</c> (0x85 next, 0x87 previous, any other code the head). The program's keymap gives the keypad 0xB0–0xB9
/// and the key reader <c>h0:3e178</c> turns those into the directions, so keypad 7 is the previous member, keypad 1 the
/// next, keypad 3 (any other direction) the head, keypad 5 nothing (the filter <c>h0:2819c</c> drops 0x100) and the
/// digits' row no member. In game mode 3 (the overland) the helper reads the menu through <c>h0:29300</c> with no pick.
/// In the <see cref="AmigaViewStatic"/> collection: it sets <see cref="AmigaView.On"/>.
/// </summary>
[Collection(AmigaViewStatic.Name)]
public class CotabAmigaMemberKeysTests
{
    private static void Key(Rig r, Keys k)
    {
        r.Input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        Settle(r);
    }

    private static void Settle(Rig r)
    {
        for (int guard = 0; (r.Runner.Busy || r.Runner.Pending is not ChoiceRequest) && guard < 2000; guard++)
        {
            Thread.Sleep(2);
            Idle(r);
        }
    }

    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_helper_takes_the_keypad_only_and_no_member_key_on_the_overland()
    {
        bool was = AmigaView.On;
        var r = Start();
        try
        {
            AmigaView.On = true;
            var mem = r.Game.Memory;
            var party = mem.Party!;
            Assert.True(party.Members.Count > 1);
            int last = party.Members.Count - 1;
            if (mem.GameMode == 3)
                mem.GameMode = 0;
            party.CurrentIndex = 0;
            int? attitude = null, overland = null;
            r.Runner.Start(() =>
            {
                attitude = r.Player.ChooseParleyAttitude();
                mem.GameMode = 3;
                overland = r.Player.ChooseParleyAttitude();
            });
            Settle(r);
            var menu = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
            Assert.True(menu.ExtendedKeysPickFirst);
            Assert.False(menu.CotabOverlandHelper);
            Key(r, Keys.NumPad7);
            Assert.Equal(last, party.CurrentIndex);
            Key(r, Keys.NumPad1); // next from the last: the head
            Assert.Equal(0, party.CurrentIndex);
            Key(r, Keys.NumPad1);
            Assert.Equal(1, party.CurrentIndex);
            Key(r, Keys.D7); // the digits' row: a plain digit, no member (PoR's Amiga: the previous member)
            Key(r, Keys.D1);
            Key(r, Keys.NumPad5); // 0x100: dropped by the key filter
            Assert.Equal(1, party.CurrentIndex);
            Key(r, Keys.NumPad3); // 0x83: the head (keypad 8 / 2 / 4 / 6 are the Client's menu moves, the s50 rule)
            Assert.Equal(0, party.CurrentIndex);
            Key(r, Keys.NumPad1);
            Key(r, Keys.Tab); // 0x09, flagged: the head
            Assert.Equal(0, party.CurrentIndex);
            Key(r, Keys.NumPad1);
            Assert.Equal(1, party.CurrentIndex);
            r.Input.Update(new KeyboardState(Keys.LeftControl), default, default, TimeSpan.Zero, _ => null);
            r.Input.Update(new KeyboardState(Keys.LeftControl, Keys.B), default, default, TimeSpan.Zero, _ => null);
            r.Screen.Update(r.Input);
            r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
            Settle(r);
            Assert.Equal(0, party.CurrentIndex); // Ctrl-B, code 2 through the filter, flagged: the head (s173)
            Assert.Null(attitude);
            Press(r, GameAction.Confirm);
            Settle(r);
            Assert.Equal(0, attitude);

            // the Amiga keys rule, not the art: the DOS art with the Amiga keys forced on
            AmigaView.On = false;
            r.Input.AmigaKeys = true;
            menu = Assert.IsType<ChoiceRequest>(r.Runner.Pending);
            Assert.True(menu.CotabOverlandHelper);
            Key(r, Keys.NumPad7);
            Key(r, Keys.NumPad3);
            Key(r, Keys.Tab);
            Assert.Equal(0, party.CurrentIndex);
            Press(r, GameAction.PreviousMember); // the Client's Home stays
            Settle(r);
            Assert.Equal(last, party.CurrentIndex);
            Assert.Null(overland);
            Press(r, GameAction.Confirm);
            for (int k = 0; k < 400 && overland is null; k++)
                Thread.Sleep(5);
            Assert.Equal(0, overland);
        }
        finally
        {
            AmigaView.On = was;
            r.Runner.Dispose();
        }
    }
}
