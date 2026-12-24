using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Ecl;

/// <summary>
/// Gateway to the Savage Frontier's opcodes that are not Curse's (docs/re/gtsf-scripts.md; handlers in <c>tpov_0040</c>). The rest run
/// Curse's (<see cref="CotabHandlers"/> holds for it too).
/// </summary>
public sealed partial class EclVm
{
    private bool GtsfHandlers => EclProfiles.IsGtsf(Profile);

    /// <summary>The CALL ids the VM does itself: a wait for Return, yes / no, the coins, the sound of $03DE.</summary>
    public const ushort CallGtsfPressEnter = 0x0809, CallGtsfYesNo = 0x080C, CallGtsfCoins = 0x080F, CallGtsfSound = 0xB200;

    /// <summary>The cell of CALL $080C's answer (0 yes, 1 no).</summary>
    public const ushort GtsfAnswerCell = 0x7F79;

    /// <summary>CALL $0809's one menu word, in the engine's words (the program's own: <c>tpov_0040:312d</c>).</summary>
    public const string GtsfPressEnter = "Press Enter";

    private (byte Type, byte Name1, byte Name2, byte Name3) GtsfItemOperands() =>
        ((byte)Value(1), (byte)Value(2), (byte)Value(3), (byte)Value(4));

    /// <summary>FINDITEM (<c>tpov_0040:29bd</c>): the flags cleared and "≠" set; "=" instead when any member carries a match.</summary>
    private void DoFindItemGtsf()
    {
        var o = GtsfItemOperands();
        bool found = false;
        if (Memory.Party is { } party)
            found = party.Members.Any(m => m.Items.Any(it => EclPartyRules.GtsfItemMatches(it, o.Type, o.Name1, o.Name2, o.Name3)));
        else
        {
            Diag("FINDITEM with no party attached: host answer used");
            HostCall("FindItem", [Num(o.Type), Num(o.Name1), Num(o.Name2), Num(o.Name3)], () => found ? "1" : "0", () => found = Host.FindItem(o.Type));
        }
        Array.Clear(Flags);
        Flags[found ? FlagEq : FlagNe] = true;
    }

    /// <summary>
    /// DESTROYITEMS (<c>tpov_0040:361f</c>): the first match of the whole party is unlinked and freed (<c>tpov_00fe:1a22</c>), its
    /// owner alone recalculated (<c>:1081</c>, the twin of Curse's <c>tpov_00ed:0c20</c>), and the handler ends. No match: nothing. The
    /// flags stay.
    /// </summary>
    private void DoDestroyItemsGtsf()
    {
        var o = GtsfItemOperands();
        if (Memory.Party is not { } party)
        {
            Diag("DESTROYITEMS with no party attached: nothing removed");
            return;
        }
        foreach (var m in party.Members)
        {
            int i = m.Items.FindIndex(it => EclPartyRules.GtsfItemMatches(it, o.Type, o.Name1, o.Name2, o.Name3));
            if (i < 0)
                continue;
            byte type = m.Items[i][0x2E];
            m.Items.RemoveAt(i);
            _step?.HostCalls.Add(new EclTraceHostCall("ItemDestroyed", [m.Name, Num(type)], null));
            if (CotabStatRecalc is { } recalc)
                recalc(m);
            else
                Diag("DESTROYITEMS: the recalculation tpov_00fe:1081 not wired (the game's program needed)");
            return;
        }
    }

    /// <summary>
    /// ADDEP (<c>tpov_0040:3767</c>): who = operand 1's low byte (0 the current character, else every member), amount = operand 2 as a
    /// word. The message, then for each: amount div the number of class levels 0x109–0x10F above 0 (signed), unsigned,
    /// added to the experience 0x127 when 0x196 ≠ 0. The division comes before that test: a member with no level is a
    /// divide fault even out of play.
    /// </summary>
    private void DoAddEpGtsf()
    {
        ushort amount = Value16(2);
        bool all = (byte)Value(1) != 0;
        if (Memory.Party is not { } party)
        {
            Diag("ADDEP with no party attached: nothing added");
            return;
        }
        if (!all && party.Current is null)
        {
            Diag("(b) ADDEP for the current character with none current: the program reads through a nil pointer; nothing added");
            return;
        }
        string? name = all ? null : party.Current!.Name;
        HostCall("ExperienceMessage", [name ?? "party"], null, () => Host.ExperienceMessage(name, amount));
        foreach (var m in all ? party.Members.ToArray() : [party.Current!])
        {
            int classes = Enumerable.Range(0x109, 7).Count(k => (sbyte)m[k] > 0);
            if (classes == 0)
                throw new EclVmFault($"ADDEP: {m.Name} has no record byte 0x109–0x10F above 0: divide by zero (the original ends with run-time error 200)");
            if (m[0x196] == 0)
                continue;
            int share = amount / classes;
            uint after = (uint)(m.Word(0x127) | (m.Word(0x129) << 16)) + (uint)share;
            m.SetWord(0x127, (ushort)after);
            m.SetWord(0x129, (ushort)(after >> 16));
            _step?.HostCalls.Add(new EclTraceHostCall("ExperienceAdded", [m.Name, Num(share)], Num((int)after)));
        }
    }

    /// <summary>Gateway's own CALL ids (<c>tpov_0040:3150</c>); false: the id is the host's, as in Curse.</summary>
    private bool CallGtsf(ushort routine)
    {
        ushort r = 0;
        switch (routine)
        {
            case CallGtsfPressEnter:
                HostCall("HorizontalMenu", [GtsfPressEnter], () => Num(r), () => r = Host.HorizontalMenu([GtsfPressEnter]));
                HostCall("ClearTextWindow", [], null, Host.ClearTextWindow);
                return true;
            case CallGtsfYesNo:
                HostCall("HorizontalMenu", ["Yes", "No"], () => Num(r), () => r = Host.HorizontalMenu(["Yes", "No"]));
                Memory.StoreRaw(GtsfAnswerCell, r); // straight into the area
                HostCall("ClearTextWindow", [], null, Host.ClearTextWindow);
                SetFlags(r.CompareTo((ushort)1)); // tpov_0053:1b39(1, answer)
                return true;
            case CallGtsfCoins:
                ChangeCoinsGtsf();
                return true;
            case CallGtsfSound:
                Memory.SpecialWriteValues.TryGetValue(0x03DE, out var value);
                bool music = value >= 0x80;
                byte number = (byte)(music ? value & 0x7F : value);
                HostCall("Sound", [music ? "music" : "effect", Num(number)], null, () => Host.Sound(music, number));
                return true;
            default:
                return false;
        }
    }

    private void ChangeCoinsGtsf()
    {
        if (Memory.Party?.Current is { } c)
            EclPartyRules.GtsfChangeCoins(c);
        else
            Diag("(b) the coin change with no current character: the program works through a nil pointer; nothing changed");
    }

    /// <summary>Gateway's own PROGRAM ids (<c>tpov_0040:349f</c>); false: the host's (0, 3, 8, 9, 0x11).</summary>
    private bool ProgramGtsf(byte id)
    {
        switch (id)
        {
            case 6:
                ChangeCoinsGtsf();
                return true;
            case 0x12:
                if (Memory.Party is not { } party)
                {
                    Diag("PROGRAM 18 with no party attached: nobody healed");
                    return true;
                }
                bool any = PartyRules.GtsfHealParty();
                HostCall("ShowPartyList", [], null, () => Host.ShowPartyList(party.Current));
                SetFlags((any ? 1 : 0).CompareTo(1)); // tpov_0053:1b39(1, any)
                return true;
            default:
                return false;
        }
    }
}
