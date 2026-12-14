namespace GoldBox.Core.Explore;

/// <summary>
/// How a caller runs PoD's member pick <c>tpov_00ec:3497</c>(prompt, a, b, var member) (<see cref="PodMemberPick"/>).
/// </summary>
/// <param name="Start">The var's member on entry (list index): the lit member the pick starts from.</param>
/// <param name="NoneOnExit">The argument a: Exit and Escape answer nobody (nil); without it they answer the lit member.</param>
/// <param name="ClickLights">The argument b (DS:AADE): a click on a member lights it through DS:AADF; without it the click
/// goes through the mouse pick DS:9CF6 and also makes that member current (DS:9CEE).</param>
public readonly record struct PodPickArgs(int Start, bool NoneOnExit, bool ClickLights)
{
    /// <summary>WHO (<c>tpov_0040:1bb5</c>): (prompt, 0, 0, var DS:9CEE) from the current member.</summary>
    public static PodPickArgs Who(int current) => new(current, false, false);

    /// <summary>The (prompt, 1, 1, var) callers: Trade <c>tpov_00aa:1a95</c>, the coin Trade <c>tpov_00aa:2777</c>'s routine,
    /// the camp cast's target <c>tpov_00bb:10e6</c>.</summary>
    public static PodPickArgs Target(int start) => new(start, true, true);

    /// <summary>The paladin's Lay <c>tpov_00aa:3332</c> and Cure <c>tpov_00aa:3455</c>: (prompt, 1, 0, var) from the first
    /// member (DS:9CF2).</summary>
    public static PodPickArgs Paladin => new(0, true, false);
}

/// <summary>
/// Pools of Darkness v1.10's member pick <c>tpov_00ec:3497</c>(prompt, a, b, var member), read s186 (docs/re/pod-explore.md
/// section 11). The prompt (at most 40 characters) and one space (CS:3495) before the words DS:2BB6 on the menu
/// <c>tpov_0108:1009</c> (with the keypad: digits 8 / 2 are Up / Down too), the party list (<c>tpov_00ec:07c0</c>) drawn
/// on the lit member each pass, the word table <c>tpov_0108:00cb</c>(a) first: words 0..a shown, so Select and Exit
/// with a, Select alone without it (WHO); the move mode DS:C591 is off while it runs. Until the answer is a word (0 or 1)
/// or the extended Escape: Down (50h) the next member (the last wraps to the first), Up (48h) the previous one (the first
/// wraps to the last), any other extended key nothing; Select answers the lit member, Exit and Escape nobody with a,
/// else the lit member. The mouse (DS:C5C5): a click on a member other than the lit one lights it (b: DS:AADF; no b: the
/// mouse pick DS:9CF6, which also becomes the current member DS:9CEE), a click on the lit one answers the menu's lit
/// word (Select). Original bug fixed (docs/re/original-bugs.md): the program compares the click with the current member
/// and the entry member, not the lit one, so a click on either answered with whoever was lit.
/// </summary>
public static class PodMemberPick
{
    // PoD tpov_00ec:3497 the member pick

    /// <summary>PoD <c>tpov_0108:00cb</c>(a): the words shown, 0..a of <paramref name="words"/> (Select; Exit with a).</summary>
    public static IReadOnlyList<string> Shown(IReadOnlyList<string> words, PodPickArgs args) =>
        args.NoneOnExit ? words : words.Take(1).ToList();

    /// <summary>
    /// The pick over <paramref name="count"/> members. <paramref name="menu"/> is the key menu (word, or an extended key:
    /// a scan code or <see cref="PodMemberKeys.Click"/> + k for a click on member k); <paramref name="lit"/> is told the
    /// lit member before each menu; <paramref name="makeCurrent"/> runs on a click without b. The member picked, or null.
    /// </summary>
    public static int? Run(int count, PodPickArgs args, Func<(int Answer, bool Extended)> menu, Action<int> lit,
        Action<int>? makeCurrent = null)
    {
        if (count <= 0)
            return null;
        int pick = Math.Clamp(args.Start, 0, count - 1);
        while (true)
        {
            lit(pick); // tpov_00ec:07c0(member)
            var (answer, ext) = menu();
            if (!ext)
            {
                if (answer == 0)
                    return pick; // Select
                if (answer == 1)
                    return args.NoneOnExit ? null : pick; // Exit
                continue;
            }
            if (answer >= PodMemberKeys.Click)
            {
                int k = answer - PodMemberKeys.Click;
                if (k < 0 || k >= count)
                    continue;
                if (k == pick)
                    return pick; // tpov_0108:043c: the lit word answered
                pick = k;
                if (!args.ClickLights)
                    makeCurrent?.Invoke(k); // DS:9CEE := DS:9CF6
                continue;
            }
            switch (answer)
            {
                case 0x1B:
                    return args.NoneOnExit ? null : pick;
                case PodMemberKeys.Down:
                    pick = pick == count - 1 ? 0 : pick + 1;
                    break;
                case PodMemberKeys.Up:
                    pick = pick == 0 ? count - 1 : pick - 1;
                    break;
            }
        }
    }
}
