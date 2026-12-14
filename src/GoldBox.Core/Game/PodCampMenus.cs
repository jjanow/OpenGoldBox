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
/// PoD <c>tpov_006b:2829</c>(var ended): the camp menu. On entry: game mode DS:880C := 2 (the old one kept), the heal
/// count DS:AE7B := 0, the rest time cleared, the scroll marks off (<c>:0221</c>), ended := 0. Each round offers Save 0,
/// View 1, Magic 2, Rest 3, Alter 4, Fix 5, Exit 6, with Rest and Fix left out when the zone's rest encounter is certain
/// (global 0x2B, the roll's percent, at 100 or more and global 0x2A, the safe ticks, = 1). Save saves (<c>tpov_006e:2989</c>)
/// then asks whether to quit (yes: root 0670:0000); View, Magic (<c>:10ac</c>), Rest (the rest for preparation
/// <c>:07c0</c>), Alter (<c>:172b</c>), Fix (<c>:26f2</c>); an extended key: Escape = Exit, any other the hot-key handler.
/// The menu ends with Exit or when a command sets ended (an interrupted rest). On leaving: the scroll marks off again,
/// the old game mode back, the screen redrawn.
/// </summary>
public sealed class PodCampMenu(EclMemory memory, CampState state)
{
    public EclMemory Memory { get; } = memory;
    public CampState State { get; } = state;

    public const int Save = 0, View = 1, Magic = 2, Rest = 3, Alter = 4, Fix = 5, Exit = 6;

    /// <summary>PoD <c>tpov_00bb:6c36</c>(item): readable (for the scroll marks).</summary>
    public Func<byte[], bool> Readable { get; init; } = _ => false;

    /// <summary>The commands; the ones returning bool set ended (true: the camp ends).</summary>
    public Action? OnSave { get; init; }
    public Func<bool>? AskQuit { get; init; }
    public Action? OnQuit { get; init; }
    /// <summary>True once <see cref="OnQuit"/> has halted the program (root 0670:0000 never returns): the menu is not run
    /// again. Unset (the oracle's stub returns), the menu goes on.</summary>
    public Func<bool>? Halted { get; init; }
    public Action? OnView { get; init; }
    public Func<bool>? OnMagic { get; init; }
    public Func<bool>? OnRest { get; init; }
    public Action? OnAlter { get; init; }
    public Func<bool>? OnFix { get; init; }
    public Action<int>? OnHotKey { get; init; }

    /// <summary>The words offered this round.</summary>
    public IReadOnlyList<int> Offered()
    {
        var g = Memory.PodGlobals;
        bool certain = g[PodClock.InterruptPercentGlobal] >= 100 && g[PodClock.SafeTicksGlobal] == 1;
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

    /// <summary>Runs the menu with the front end's picks; returns ended.</summary>
    public bool Run(Func<IReadOnlyList<int>, (int Code, bool Extended)> pick)
    {
        byte oldMode = Memory.GameMode;
        Memory.GameMode = 2;
        State.HealTicks = 0;
        Array.Clear(State.RestTime);
        ScrollMarksOff();
        bool ended = false;
        int code = -1;
        while (!ended && code != Exit && Halted?.Invoke() != true)
        {
            (code, bool ext) = pick(Offered());
            if (ext)
            {
                if (code == 0x1B)
                    code = Exit;
                else
                    OnHotKey?.Invoke(code);
                continue;
            }
            switch (code)
            {
                case Save:
                    OnSave?.Invoke();
                    if (AskQuit?.Invoke() == true)
                        OnQuit?.Invoke();
                    break;
                case View:
                    OnView?.Invoke();
                    break;
                case Magic:
                    ended = OnMagic?.Invoke() ?? false;
                    break;
                case Rest:
                    ended = OnRest?.Invoke() ?? false;
                    break;
                case Alter:
                    OnAlter?.Invoke();
                    break;
                case Fix:
                    ended = OnFix?.Invoke() ?? false;
                    break;
            }
        }
        ScrollMarksOff();
        Memory.GameMode = oldMode;
        return ended;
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
        else if (current.Record[0x1ED] == 1 || current.Record[0x1EE] == 0)
            why = Refusal.Unable;
        return why == Refusal.None;
    }
}
