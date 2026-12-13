using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The thirteen commands of PoD's party menu (string[40] names at DS:11B9 + 0x2A·k, enabled bytes DS:11E2 + 0x2A·k).</summary>
public enum PodMenuEntry
{
    Create, Drop, Modify, Train, HumanChangeClass, View, Add, Remove, Load, Save, Begin, InitializeInput, Exit,
}

/// <summary>What Exit does (PoD <c>tpov_0075:05bb</c>–<c>:0616</c>).</summary>
public enum PodExit { Stay, Quit, SaveThenQuit }

/// <summary>Which start routine Begin runs (PoD <c>tpov_0075:052f</c>–<c>:0592</c>).</summary>
public enum PodBeginStart { None, Root153b, Root1557 }

/// <summary>
/// Pools of Darkness's party menu, PoD <c>tpov_0075:011f</c> (docs/re/pod-start-menu.md section 1; SotSB's
/// <c>tpov_00ef:01a1</c> is <see cref="SotsbStartMenu"/>): the enabled bytes written on each pass, the list of the
/// enabled names (the list window PoD <c>tpov_0108 @1d45</c>, column 9, rows 12..0x16, right edge 0x26), the picked name
/// matched back to its command, the saved-flag rule, and the rules of the commands the routine runs itself (H, Remove,
/// Begin, Exit, the start-over after Drop / Remove). Confirmed by <c>tools/scripts/pod_menu_oracle.py</c>
/// (<c>PodStartMenuTests</c>).
/// </summary>
public static class PodStartMenu
{
    public const int Count = 13, Names = 0x11B9, EnabledBytes = 0x11E2, Stride = 0x2A, NameLength = 40;

    /// <summary>The list window's arguments (PoD <c>tpov_0075:0289</c>–<c>:0292</c>): column 9, top row 12, right 0x26,
    /// bottom 0x16; the word DS:2B8D ("Select") and an empty title DS:278C.</summary>
    public const int Column = 9, FirstRow = 12, Right = 0x26, LastRow = 0x16, SelectWord = 0x2B8D;

    /// <summary>The global byte (in the area DS:87F8, VM $0030) that turns Train and H on.</summary>
    public const int TrainGlobal = 0x2F;

    /// <summary>The global byte (VM $0024) Begin tests with DS:880C = 3.</summary>
    public const int BeginGlobal = 0x23;

    /// <summary>
    /// The enabled bytes as PoD <c>tpov_0075:014b</c>–<c>:01d7</c> writes them before each list. Create, Add and Exit
    /// (0, 6, 12) are never written (the image's 1, or <paramref name="previous"/>). With a current character
    /// (DS:9CEE not nil): Drop, Modify, View, Remove, Save, Begin on; Train and H on when the global byte 0x2F is above
    /// 0; Load and Initialize off. With none: Load and Initialize on, the rest off. The party list redraw PoD
    /// <c>tpov_00ec @07c0</c> runs too (with a current character).
    /// </summary>
    public static bool[] Enabled(bool current, byte trainGlobal, bool[]? previous = null)
    {
        var e = previous is null ? Enumerable.Repeat(true, Count).ToArray() : (bool[])previous.Clone();
        bool train = current && trainGlobal > 0;
        e[(int)PodMenuEntry.Drop] = current;
        e[(int)PodMenuEntry.Modify] = current;
        e[(int)PodMenuEntry.Train] = train;
        e[(int)PodMenuEntry.HumanChangeClass] = train;
        e[(int)PodMenuEntry.View] = current;
        e[(int)PodMenuEntry.Remove] = current;
        e[(int)PodMenuEntry.Load] = !current;
        e[(int)PodMenuEntry.Save] = current;
        e[(int)PodMenuEntry.Begin] = current;
        e[(int)PodMenuEntry.InitializeInput] = !current;
        return e;
    }

    /// <summary>The list (PoD <c>tpov_0075:01dc</c>–<c>:0271</c>): the enabled names in command order, built through
    /// PoD <c>tpov_0108 @22b0</c> (one 0x2E-byte node each) and freed after the pick (<c>tpov_0108 @2363</c>).</summary>
    public static IReadOnlyList<int> Listed(bool[] enabled)
    {
        var list = new List<int>();
        for (int k = 0; k < Count; k++)
            if (enabled[k])
                list.Add(k);
        return list;
    }

    /// <summary>
    /// The picked name matched back (PoD <c>tpov_0075:02b8</c>–<c>:02f9</c>): the first of the 13 names (enabled or not)
    /// equal to the picked node's string; 13 when none is (the list's exit leaves the node pointer where it was).
    /// </summary>
    public static int Match(IReadOnlyList<string> names, string? picked)
    {
        if (picked is null)
            return Count;
        for (int k = 0; k < Count; k++)
            if (names[k] == picked)
                return k;
        return Count;
    }

    /// <summary>Every result but Save (9) and Exit (12), even no command (13), clears the saved flag DS:94D5
    /// (PoD <c>tpov_0075:030b</c>–<c>:0317</c>).</summary>
    public static bool ClearsSaved(int k) => k != (int)PodMenuEntry.Save && k != (int)PodMenuEntry.Exit;

    /// <summary>The command runs only when its own enabled byte is set (PoD <c>tpov_0075:031c</c>–<c>:05c4</c>); Save
    /// and Remove also need a party / a current character, H and View the gate PoD <c>tpov_00aa @3594</c>.</summary>
    public static bool Runs(int k, bool[] enabled) => k < Count && enabled[k];

    /// <summary>Remove (PoD <c>tpov_0075:0470</c>–<c>:04c2</c>): an NPC (record 0x147 ≥ 0x80) goes through Drop
    /// <c>tpov_0075:23ca</c>; the others are written out (PoD <c>tpov_006e @0ad8</c>(record, "")) and taken out of the
    /// party with <see cref="PodPartyList.Remove"/> (count down, free the icon).</summary>
    public static bool RemoveDrops(EclCharacter c) => c[0x147] >= 0x80;

    /// <summary>
    /// H (PoD <c>tpov_0075:036e</c>–<c>:043a</c>): after the gate, the class change PoD <c>tpov_0102 @0e0c</c>(record)
    /// answers the new class; 0x11 changes nothing. Otherwise effects 8 and 0x69 are removed when present
    /// (<c>tpov_00ec @27c1</c>, <c>tpov_00e2 @0104</c>), and the new class's is added (<c>tpov_00e2 @13e5</c>(0, 0xFF, 0,
    /// id)): 3 (paladin) 8, 4 (ranger) 0x69. Returns the effect ids to remove and the one to add (0: none).
    /// </summary>
    public static (byte[] Remove, byte Add) ClassChangeEffects(byte newClass) => newClass == 0x11
        ? ([], 0)
        : ([8, 0x69], newClass switch { 3 => 8, 4 => 0x69, _ => 0 });

    /// <summary>
    /// Begin (PoD <c>tpov_0075:0507</c>–<c>:05a5</c>): DS:C5C3 := 1; nothing more without a party unless DS:880E.
    /// Otherwise DS:880C := DS:880D, and the start routine: with DS:8811 = 0 or DS:AAD5 = 9, root:1557 when DS:880C = 3
    /// and the global byte 0x23 is 1, else root:153b, both followed by the party list redraw; otherwise root:153b (and
    /// the redraw) for DS:880C 0 or 4, root:1557 (no redraw) for 3, nothing else. Then PoD <c>tpov_0108 @167d</c>, the
    /// global byte 0x2F := 0 (training off), the position line <c>tpov_00ec @301c</c>, and the menu returns.
    /// </summary>
    public static (bool Leaves, PodBeginStart Start, bool Redraw) Begin(bool party, bool ds880E, byte ds880D,
        bool ds8811, byte dsAAD5, byte global23)
    {
        if (!party && !ds880E)
            return (false, PodBeginStart.None, false);
        if (!ds8811 || dsAAD5 == 9)
            return (true, ds880D == 3 && global23 == 1 ? PodBeginStart.Root1557 : PodBeginStart.Root153b, true);
        return ds880D switch
        {
            0 or 4 => (true, PodBeginStart.Root153b, true),
            3 => (true, PodBeginStart.Root1557, false),
            _ => (true, PodBeginStart.None, false),
        };
    }

    /// <summary>
    /// Exit (PoD <c>tpov_0075:05bb</c>–<c>:0616</c>): the question DS:199F (default the No key DS:5363); any answer but
    /// the Yes key DS:5362 stays. With a party and the saved flag DS:94D5 clear, the second question DS:19C8 (default
    /// No): its No key saves (<c>tpov_006e @2989</c>(0, 0)) and quits, any other answer quits (root:6700(0)).
    /// </summary>
    public static PodExit Exit(bool quitYes, bool party, bool saved, bool unsavedAnswerNo)
    {
        if (!quitYes)
            return PodExit.Stay;
        if (party && !saved && unsavedAnswerNo)
            return PodExit.SaveThenQuit;
        return PodExit.Quit;
    }

    /// <summary>After Drop or Remove (k 1 or 7) with no current character and no party, the menu starts over
    /// (PoD <c>tpov_0075:061b</c>–<c>:064e</c>): <c>tpov_0079 @08a7</c>, DS:C5C3 := 0, DS:880D := DS:880C,
    /// DS:880C := 0, DS:C594 := 1.</summary>
    public static bool StartsOver(int k, bool current, bool party) =>
        (k == (int)PodMenuEntry.Drop || k == (int)PodMenuEntry.Remove) && !current && !party;
}

/// <summary>
/// The party list's removal, PoD <c>tpov_0075:3770(keepCount, freeIcon)</c> (docs/re/pod-start-menu.md section 1.2; Drop and Remove pass
/// (0, 1)):
/// the current character taken out of the list (DS:9CF2, next 0x1E3) and freed (<c>tpov_0075 @0015</c>). At the head,
/// the next member becomes head and current; inside, its predecessor becomes current; a current character not in the
/// list changes nothing. With <c>freeIcon</c> its icon slot is released first (PoD <c>tpov_013e @0101</c>(slot)); with
/// <c>keepCount</c> 0 the party size global byte 0x1F counts down. A nil current then takes the head.
/// </summary>
public static class PodPartyList
{
    /// <summary>Removes the current member; returns the removed one (null when nothing changed). <paramref name="iconFreed"/>
    /// gets the slot handed to the icon release.</summary>
    public static EclCharacter? Remove(EclParty party, Span<byte> globals, bool keepCount, bool freeIcon,
        Action<byte>? iconFreed = null)
    {
        var c = party.Current;
        if (c is null || party.Members.Count == 0)
            return null;
        int i = party.Members.IndexOf(c);
        if (i < 0)
            return null;
        if (freeIcon)
            iconFreed?.Invoke(c[PodJoin.IconSlot]);
        party.Members.RemoveAt(i);
        party.CurrentIndex = i == 0 ? (party.Members.Count > 0 ? 0 : -1) : i - 1;
        if (!keepCount)
            globals[PodJoin.PartySizeGlobal]--;
        return c;
    }
}
