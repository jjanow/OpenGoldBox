using GoldBox.Client.Input;
using GoldBox.Client.Play;
using Microsoft.Xna.Framework.Input;
using Xunit;
using static GoldBox.Client.Tests.CotabCommandLineTests;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's Amiga shop, temple, loot, "Take:" and Appraise menus (read s164, docs/re/cotab-amiga-art.md §7.3): their
/// loops switch on the menu routine's byte without the flag, so only 0x85 / 0x87 (keypad 1 / 7) reach the pick
/// <c>h0:237a2</c>; no extended key answers as a letter, plain G / O and the digits' row are no gadget, the other
/// flagged codes do nothing (no head), and backtick (0, as Escape) leaves the loot menu. DOS keeps its s51 / s53 rules.
/// In the <see cref="AmigaViewStatic"/> collection: it sets <see cref="AmigaView.On"/>.
/// </summary>
[Collection(AmigaViewStatic.Name)]
public class CotabAmigaShopKeysTests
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
        for (int guard = 0; r.Runner.Busy && r.Runner.Pending is not ChoiceRequest && guard < 1000; guard++)
        {
            Thread.Sleep(2);
            Idle(r);
        }
    }

    private static string[] Words(Rig r) => r.Runner.Pending is ChoiceRequest c ? [.. c.Items] : [];

    [CotabStartMenuFlowTests.CotabDataFact]
    public void Venue_menus_take_keypad_7_and_1_only_and_backtick_leaves_the_loot()
    {
        bool was = AmigaView.On;
        var r = Start();
        try
        {
            AmigaView.On = true;
            var party = r.Game.Memory.Party!;
            Assert.True(party.Members.Count > 1);
            int last = party.Members.Count - 1;
            party.CurrentIndex = 0;

            // The shop h0:2ea60 (no money in the pool: Buy View Pool Appraise Exit).
            var t = r.Player.Trade(null)!;
            Assert.False(t.Sotsb);
            r.Runner.Start(() => VenueScreens.Shop(t));
            Settle(r);
            string[] shop = Words(r);
            Assert.Equal("BUY", shop[0]);
            Key(r, Keys.NumPad7);                                  // 0x87: the previous member, from the head the last
            Assert.Equal(last, party.CurrentIndex);
            Key(r, Keys.NumPad1);                                  // 0x85: the next, from the last the head
            Assert.Equal(0, party.CurrentIndex);
            Key(r, Keys.NumPad1);
            Assert.Equal(1, party.CurrentIndex);
            foreach (var k in new[] { Keys.G, Keys.O, Keys.D7, Keys.D1, Keys.NumPad3, Keys.NumPad9, Keys.Tab, Keys.F8, Keys.OemTilde })
            {
                Key(r, k);                                         // no gadget, or a flagged code the loop has no case for
                Assert.Equal(1, party.CurrentIndex);
                Assert.Equal(shop, Words(r));                      // F8 is no Buy (DOS's s53 rule), backtick no Exit
            }
            Key(r, Keys.E);
            for (int guard = 0; r.Runner.Busy && guard < 400; guard++)
                Thread.Sleep(5);
            Assert.False(r.Runner.Busy);

            // The loot menu h0:2d8d2 with nothing left (View Pool Exit): keypad 7 picks, backtick (0) leaves.
            t = r.Player.Trade(null)!;
            r.Runner.Start(() => VenueScreens.LootMenu(t));
            Settle(r);
            Assert.Equal(["VIEW", "POOL", "EXIT"], Words(r));
            Key(r, Keys.NumPad7);
            Assert.Equal(0, party.CurrentIndex);
            Key(r, Keys.NumPad3);
            Key(r, Keys.Tab);
            Assert.Equal(0, party.CurrentIndex);                  // no head key here (the helper's pick has one)
            Key(r, Keys.OemTilde);
            for (int guard = 0; r.Runner.Busy && guard < 400; guard++)
                Thread.Sleep(5);
            Assert.False(r.Runner.Busy);

            // DOS's keys: the loop's G (Home's scan code) picks the previous member; backtick does nothing.
            AmigaView.On = false;
            r.Input.AmigaKeys = false;
            t = r.Player.Trade(null)!;
            r.Runner.Start(() => VenueScreens.LootMenu(t));
            Settle(r);
            Key(r, Keys.G);
            Assert.Equal(last, party.CurrentIndex);
            Key(r, Keys.OemTilde);
            Assert.Equal(["VIEW", "POOL", "EXIT"], Words(r));
            Key(r, Keys.E);
            for (int guard = 0; r.Runner.Busy && guard < 400; guard++)
                Thread.Sleep(5);
            Assert.False(r.Runner.Busy);
        }
        finally
        {
            AmigaView.On = was;
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// The Select / Exit pick h0:1be70 (Heal / Cure whom, Trade, Cast on whom; menu h0:29090 with the filter): 0x85 /
    /// 0x87 (keypad 1 / 7) step the lit member, both wrapping; the digits' row is no gadget (DOS's keypad flag made it
    /// Home / End); S and Return end with the pick.
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void The_select_exit_pick_takes_keypad_7_and_1_only()
    {
        bool was = AmigaView.On;
        var r = Start();
        try
        {
            AmigaView.On = true;
            var party = r.Game.Memory.Party!;
            Assert.True(party.Members.Count > 1);
            int last = party.Members.Count - 1;
            var t = r.Player.Trade(null)!;
            GoldBox.Core.Ecl.EclCharacter? picked = null;
            bool done = false;
            r.Runner.Start(() =>
            {
                picked = MemberPick.Run(t, "HEAL WHOM?", party.Members[0], null, cotabPrompt: true);
                done = true;
            });
            Settle(r);
            Key(r, Keys.NumPad7);                                  // the last
            Key(r, Keys.D1);                                       // no gadget: nothing (DOS: End, the head)
            Key(r, Keys.NumPad3);                                  // a flagged code with no case: nothing
            Key(r, Keys.S);
            for (int guard = 0; !done && guard < 400; guard++)
                Thread.Sleep(5);
            Assert.True(done);
            Assert.Same(party.Members[last], picked);
        }
        finally
        {
            AmigaView.On = was;
            r.Runner.Dispose();
        }
    }

    /// <summary>
    /// ECL WHO (s165): the Amiga's WHO <c>h0:201bc</c> runs the same pick with b = 0, where E ends it with the member
    /// kept; DOS's WHO line is "Select" alone and E does nothing there.
    /// </summary>
    [CotabStartMenuFlowTests.CotabDataFact]
    public void Who_ends_on_e_with_the_pick_kept_under_the_amiga_keys_only()
    {
        bool was = AmigaView.On;
        var r = Start();
        try
        {
            var party = r.Game.Memory.Party!;
            Assert.True(party.Members.Count > 1);
            int last = party.Members.Count - 1;
            foreach (bool amiga in new[] { true, false })
            {
                AmigaView.On = amiga;
                r.Input.AmigaKeys = amiga;
                party.CurrentIndex = 0;
                int? picked = null;
                bool done = false;
                r.Runner.Start(() =>
                {
                    picked = r.Player.PickCharacter("WHO GOES?");
                    done = true;
                });
                Settle(r);
                Key(r, amiga ? Keys.NumPad7 : Keys.Home);           // the last member lit
                Key(r, Keys.E);
                for (int guard = 0; !done && guard < 100; guard++)
                    Thread.Sleep(5);
                Assert.Equal(amiga, done);                          // the Amiga: E ends; DOS: nothing
                if (!amiga)
                {
                    Key(r, Keys.Enter);
                    for (int guard = 0; !done && guard < 400; guard++)
                        Thread.Sleep(5);
                    Assert.True(done);
                }
                Assert.Equal(last, picked);
            }
        }
        finally
        {
            AmigaView.On = was;
            r.Runner.Dispose();
        }
    }
}
