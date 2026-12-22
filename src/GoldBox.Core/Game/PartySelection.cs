using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The party member selection GAME.OVR 0x23819 (key byte), read whole s49 (docs/re/shop-format.md "Party selection").
/// It walks the party list (head DS:5D96, links at record +0x104) and writes the current member DS:5D92.
/// </summary>
public static class PartySelection
{
    /// <summary>The keys the program tests: the scan codes of Home and End, which are also the letters G and O.</summary>
    public const byte Home = 0x47, End = 0x4F;

    /// <summary>
    /// 0x23819. An empty list (head nil) makes the current member nil (0x23834). Home (0x47): when the current member
    /// is the head, the last member; otherwise the member whose link is the current one, walked from the head; with no
    /// current member (nil) that is the last member (its link is nil); a current member not in the list ends the walk
    /// on nil, so none is current. End (0x4F): the current member's next, or the head when it is the last. Any other
    /// key: the head (the camp, Magic, Alter, Order, the HMENU helper and the command line pass every extended key).
    /// (b) degenerate: End with no current member reads the link at 0000:0104 (the interrupt table): not modelled, nothing changes.
    /// </summary>
    public static void Select(EclParty party, byte key)
    {
        var m = party.Members;
        if (m.Count == 0)
        {
            party.CurrentIndex = -1;
            return;
        }
        int cur = party.CurrentIndex >= 0 && party.CurrentIndex < m.Count ? party.CurrentIndex : -1;
        switch (key)
        {
            case Home:
                party.CurrentIndex = cur == 0 || cur < 0 ? m.Count - 1 : cur - 1;
                break;
            case End:
                if (cur >= 0)
                    party.CurrentIndex = cur + 1 < m.Count ? cur + 1 : 0;
                break;
            default:
                party.CurrentIndex = 0;
                break;
        }
    }

    /// <summary>SotSB's member keys (<see cref="SelectSotsb"/>): the extended scan codes of Up and Down.</summary>
    public const byte SotsbUp = 0x48, SotsbDown = 0x50;

    /// <summary>Whether a script menu's member keys pick a member in Death Knights (<c>tpov_0041:1631</c>): $4CF7 is 1 and the game
    /// mode is not 3. Else the menu only runs again. The other games always pick.</summary>
    public static bool DkkMenuPicks(EclMemory m) => m.GameMode != 3 && m.ReadByteAt(0x4CF7) == 1;

    /// <summary>
    /// Secret of the Silver Blades' member selection <c>tpov_0100:39ae</c> (extended key; s157,
    /// docs/re/sotsb-start-menu.md, <c>sotsb_member_oracle.py</c>): <see cref="Select"/>'s walk on the keys Up (0x48,
    /// PoR's Home) and Down (0x50, PoR's End); every other key, Home and End included, picks the head. The routine does
    /// nothing while DS:A602 and DS:A603 are both set: the mouse is on (root:73d0, int 33h found; or the set-up file
    /// BLADES.CFG's input line M, root:2ae8) and the key came from a mouse button (root:7083 sets A603, the key read root:7133 clears it), whose
    /// click the menu routine takes itself; the Client's mouse picks a member by its name, never through here.
    /// <b>Original bug, fixed</b>: Down with no current member reads the link at 0000:019D (the interrupt table, inside
    /// int 67h's vector at 0x19C) and makes that pointer current when it is not nil; here it picks the head, which is
    /// what the program does when those bytes are zero (docs/re/original-bugs.md).
    /// </summary>
    public static void SelectSotsb(EclParty party, byte key)
    {
        if (key == SotsbDown && party.Members.Count > 0 && (party.CurrentIndex < 0 || party.CurrentIndex >= party.Members.Count))
        {
            party.CurrentIndex = 0;
            return;
        }
        Select(party, key switch { SotsbUp => Home, SotsbDown => End, _ => 0 });
    }

    /// <summary>The Amiga SotSB pick's codes (<see cref="SelectSotsbAmiga"/>): the key reader's directions + 0x80.</summary>
    public const byte AmigaNext = 0x84, AmigaNextKeypad = 0x85, AmigaHead = 0x86, AmigaPrevKeypad = 0x87, AmigaPrev = 0x88;

    /// <summary>
    /// The Amiga SotSB member pick <c>h0:24b6a</c> (read whole s162, docs/re/sotsb-g9-gate.md "Result" 1): only the codes
    /// 0x84 / 0x85 (next: the current member's link, or the head from the last) and 0x87 / 0x88 (previous: from the head
    /// the last, otherwise the member whose link is the current one) do anything. 0x86 has a jump-table entry that would
    /// pick the head, but the guard before the switch lets only 0x84 / 0x85 / 0x87 / 0x88 in, so it and every other code
    /// change nothing (DOS's pick makes every other key the head). An empty list (head nil) changes nothing. The same
    /// walk as <see cref="Select"/>; with no current member the previous is the last, and next takes DOS's fix (the
    /// original reads the link at 0000:013A; here the head, docs/re/original-bugs.md).
    /// </summary>
    public static void SelectSotsbAmiga(EclParty party, byte code)
    {
        if (party.Members.Count == 0)
            return;
        switch (code)
        {
            case AmigaNext or AmigaNextKeypad:
                SelectSotsb(party, SotsbDown);
                break;
            case AmigaPrev or AmigaPrevKeypad:
                Select(party, Home);
                break;
        }
    }
}
