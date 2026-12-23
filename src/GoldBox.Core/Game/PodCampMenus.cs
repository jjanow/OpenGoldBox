using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10's camp menu (docs/re/pod-camp.md "Menus"). The rest-time menu tpov_00b2:05f1, Alter tpov_006b:172b,
// the game speed menu :15fa and the difficulty menu :156e are the shell's (RestTimeMenu.Pod, ShellAlter, SpeedRule.Pod,
// DifficultyRule.Pod). The menu routine tpov_0108:1009 answers a pick: the word's code, or with DS:AAE6 set an extended
// key's scan code; the front end supplies the picks.

/// <summary>
/// PoD <c>tpov_006b:15fa</c>'s cell: the game speed in global byte 0x11 (VM $0012, 0 fastest .. 9 slowest). The menu is the
/// shell's (<see cref="Shell.ShellAlter.Speed"/> on <see cref="Shell.SpeedRule.Pod"/>: Faster −1 while above 0, Slower +1
/// while below 9, Down faster and Up slower, as the program's).
/// </summary>
public static class PodGameSpeed
{
    public const int SpeedGlobal = 0x11;
}

/// <summary>
/// PoD <c>tpov_006b:156e</c>'s cell: the difficulty in global byte 0x26 (VM $0027, 1 Novice .. 5 Champion; LOADMON's
/// difficulty). The menu is the shell's (<see cref="Shell.ShellAlter.Level"/> on <see cref="DifficultyRule.Pod"/>: a word
/// 0..4 sets difficulty = word + 1, Escape keeps it, a member key keeps it, as the program's one pick).
/// </summary>
public static class PodDifficulty
{
    public const int DifficultyGlobal = 0x26;
}

/// <summary>
/// PoD <c>tpov_006b:2829</c>(var ended): the camp's rules around the shell's camp (<see cref="Shell.ShellCamp"/>, backlog
/// step 18b merge step 6; the program's own menu loop is the shell's). On entry (<see cref="Enter"/>): game mode DS:880C :=
/// 2 (the old one kept), the heal count DS:AE7B := 0, the rest time cleared, the scroll marks off (<c>:0221</c>). Rest and
/// Fix are left out when the zone's rest encounter is certain (<see cref="RestCertain"/>: global 0x2B, the roll's percent,
/// at 100 or more and global 0x2A, the safe ticks, = 1). On leaving (<see cref="Leave"/>): the scroll marks off again, the
/// old game mode back. The program's codes (Save 0 .. Exit 6) name its words for the oracle.
/// </summary>
public sealed class PodCampMenu(EclMemory memory, CampState state)
{
    public EclMemory Memory { get; } = memory;
    public CampState State { get; } = state;

    public const int Save = 0, View = 1, Magic = 2, Rest = 3, Alter = 4, Fix = 5, Exit = 6;

    /// <summary>PoD <c>tpov_00bb:6c36</c>(item): readable (for the scroll marks).</summary>
    public Func<byte[], bool> Readable { get; init; } = _ => false;

    /// <summary>The zone's rest encounter is certain: Rest and Fix are not offered.</summary>
    public bool RestCertain()
    {
        var g = Memory.PodGlobals;
        return g[PodClock.InterruptPercentGlobal] >= 100 && g[PodClock.SafeTicksGlobal] == 1;
    }

    /// <summary>The program's codes offered this round.</summary>
    public IReadOnlyList<int> Offered()
    {
        bool certain = RestCertain();
        var l = new List<int>(7);
        for (int i = Save; i <= Exit; i++)
            if (!(certain && i is Rest or Fix))
                l.Add(i);
        return l;
    }

    /// <summary>PoD <c>tpov_006b:0221</c>: the scroll marks off for every party member (<c>:01a9</c>).</summary>
    public void ScrollMarksOff()
    {
        var magic = new PodCampMagic(_ => 0, _ => 0) { Readable = Readable };
        foreach (var c in Memory.Party?.Members ?? [])
            magic.ClearScrollMarks(c);
    }

    /// <summary>The camp's PIC block (<c>tpov_00ec:2ed1</c> mode 2, <c>:2f40</c>), left loaded when the camp ends.</summary>
    public const int CampPicture = 0x80;

    /// <summary>The camp's entry; returns the old game mode for <see cref="Leave"/>.</summary>
    public byte Enter()
    {
        byte oldMode = Memory.GameMode;
        Memory.GameMode = 2;
        Memory.PodView.LoadedPicture = CampPicture;
        State.HealTicks = 0;
        Array.Clear(State.RestTime);
        ScrollMarksOff();
        return oldMode;
    }

    /// <summary>The camp's exit.</summary>
    public void Leave(byte oldMode)
    {
        ScrollMarksOff();
        Memory.GameMode = oldMode;
    }

    /// <summary>The shell's camp between the entry and the exit; returns ended (an interrupted rest).</summary>
    public bool Run(Shell.IShellUi ui, Shell.CampRules rules)
    {
        byte old = Enter();
        try
        {
            return Shell.ShellCamp.Run(ui, rules);
        }
        finally
        {
            Leave(old);
        }
    }
}

/// <summary>PoD <c>tpov_006b:03be</c>(activity): may the current character act (1 cast, 2 memorise, 3 scribe)?</summary>
public static class PodCampCheck
{
    public enum Refusal { None, NoMagicHere, Unable }

    /// <summary>
    /// PoD <c>tpov_006b:03be</c>: activity 1 in an area that forbids magic (global byte 1 above 0): refused with the
    /// no-magic message; else a current character with status 1 or not in play (record 0x1EE = 0) is refused with
    /// the message for the activity (cast / memorise / scribe; another activity: the first part only); the message is
    /// a member message (<c>tpov_00ec:1b08</c>). Returns true when allowed.
    /// </summary>
    public static bool Allowed(EclMemory memory, EclCharacter current, int activity, out Refusal why)
    {
        why = Refusal.None;
        if (activity == 1 && memory.PodGlobals[1] > 0)
            why = Refusal.NoMagicHere;
        else if (current.PoolsRecord[0x1ED] == 1 || current.PoolsRecord[0x1EE] == 0)
            why = Refusal.Unable;
        return why == Refusal.None;
    }
}
