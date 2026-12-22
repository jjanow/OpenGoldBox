using GoldBox.Core.Ecl;

namespace GoldBox.Client.Play;

/// <summary>
/// START's member pick 0x37E8 (00BA:2C48): the camp Cast's target pick (0x27AA9, prompt "cast on whom") and View's
/// Trade (0x2276E and 0x23190, their own prompts; docs/re/camp.md "Trade"). Each pass draws the party list with the
/// pick lit (00BA:2CA1) and runs the menu with the prompt and Select / Exit (00BA:2C41, 2C19): End the next member, Home
/// the one before (both wrap, 00BA:2D29 / 2D57), Escape (the menu's 0) clears the pick (00BA:2DD6) and the loop goes
/// on with nobody lit; Return and S end with the pick, E with nobody. With no pick, Home walks to the last member
/// (00BA:2CBE); End reads the next pointer of a nil record: nobody (a Select then would act on that address: rule (b),
/// a nil read of the vector table; the Client keeps no pick, so Select ends there like Exit). A click on a name picks it (ours).
/// SotSB DOS's pick <c>tpov_0151:36a2</c> (sotsb13 s171) ends on the same keys, its set constant CS:3679 being
/// {Return, Escape, E, S} (the menu answers Escape with 0, which clears the pick and goes on when Exit is shown, else
/// does nothing; Return answers the lit word's hotkey, so Return on Exit ends with none), but moves on the
/// extended Down / Up (0x50 / 0x48: the next member, wrapping to the head; the previous, the head wrapping to the last
/// and no pick giving the last) and on no other extended key (<see cref="ChoiceRequest.SotsbMembers"/>); Home / End stay
/// the Client's member keys there too (decisions-log s157).
/// CoK's pick <c>tpov_00e6:32c7</c> (cok12, read s227) is SotSB's: the end set CS:329E is {Return, Escape, E, S}, the
/// extended keys 0x50 / 0x48, and the menu's 0 clears the pick only with Exit shown.
/// </summary>
public static class MemberPick
{
    /// <summary>The pick's answer to Escape (the program's menu answers 0).</summary>
    internal const int Escaped = -10;

    /// <summary>
    /// The pick on <paramref name="t"/>'s party, starting on <paramref name="start"/>; <paramref name="menu"/> is the
    /// program's item line (Select Exit) or null for ours; <paramref name="who"/> marks ECL WHO's pick
    /// (<see cref="ChoiceRequest.EndsOnE"/>). Returns the member picked, or null.
    /// </summary>
    public static EclCharacter? Run(TradeContext t, string prompt, EclCharacter? start, string? menu, bool cotabPrompt = false,
        bool who = false)
    {
        // Curse's tpov_00ed:2e23 prints its prompt + CS:2E1A (" ") before the menu, the prompt's own spaces kept: "Heal
        // whom? " puts Select at column 12 (DOSBox-X s116).
        var party = t.Party;
        var (items, keys) = CampScreens.ParseMenu(menu ?? "Select Exit");
        var pick = start;
        bool sotsb = t.Sotsb || t.CokMemberPick;
        while (true)
        {
            t.RosterDrawnLit(pick);
            int a = t.Dialog.Ask(new ChoiceRequest(null, items, false, Escaped)
            {
                MenuPrompt = cotabPrompt ? prompt + " " : prompt.TrimEnd(),
                PromptAsIs = cotabPrompt,
                PartySelect = true,
                EndsOnE = who,
                Hotkeys = keys,
                // Return gives 13, which ends the loop with the pick whatever word is lit (DOSBox-X s42: Exit lit from
                // the shared cell, Return traded); the pad's A is Return. A click on a word or its hotkey is that word.
                // SotSB's menu answers Return with the lit word's hotkey (sotsb-party.md "The menu routine"): Exit lit, no pick.
                ConfirmAnswer = sotsb ? null : 0,
                // The menu runs with the keypad flag (START 0x38A5) and 0x37E8 takes only Home / End's codes (0x38C9,
                // 0x38F7): the keypad's and the digits' row 7 / 1 move the pick as Home / End (s60).
                ExtendedKeys = sotsb
                    ? scan => scan switch { 0x48 or 0x47 => ChoiceRequest.PreviousMember, 0x50 or 0x4F => ChoiceRequest.NextMember, _ => null }
                    : scan => scan switch { 0x47 => ChoiceRequest.PreviousMember, 0x4F => ChoiceRequest.NextMember, _ => null },
            }.SotsbMembers(sotsb)) is int x ? x : items.Count - 1;
            int n = party.Members.Count;
            if (a == Escaped)
            {
                // 00BA:2DD6, and the loop goes on; SotSB's :36a2 clears it only when Exit is shown, else Escape does nothing
                if (!sotsb || items.Count > 1)
                    pick = null;
            }
            else if (a == ChoiceRequest.NextMember)
                pick = n == 0 || pick is null ? null : party.Members[(party.Members.IndexOf(pick) + 1) % n];
            else if (a == ChoiceRequest.PreviousMember)
                pick = n == 0 ? null : party.Members[pick is null ? n - 1 : (party.Members.IndexOf(pick) + n - 1) % n];
            else if (a <= TradeContext.MemberPick && TradeContext.MemberPick - a < n)
                pick = party.Members[TradeContext.MemberPick - a]; // a click on a name (ours)
            else
                return a == 0 ? pick : null;
        }
    }
}
