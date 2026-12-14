using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10's small camp menus (docs/re/pod-camp.md "Menus"): the rest-time menu tpov_00b2:05f1, the
// game speed menu tpov_006b:15fa and the difficulty menu tpov_006b:156e. The menu routine tpov_0108:1009 answers a
// pick: the word's code, or with DS:AAE6 set an extended key's scan code; the front end supplies the picks.

/// <summary>
/// PoD <c>tpov_00b2:05f1</c>: the rest-time menu. Words (codes) Rest 0, Days 1, Hours 2, Mins 3, Add 4, Subtract 5,
/// Exit 6; the highlighted rest-time word starts at ten minutes (2). Add: +5 minutes when minutes are highlighted,
/// else +1 on the word; Subtract: −5 minutes (<see cref="PodClock.Decrement"/> on minutes) or −1 on the word; both
/// then carry (<c>:02b5</c>). Extended keys: Up (0x48) = Add, Down (0x50) = Subtract, Left / Right (0x4B / 0x4D)
/// nothing, any other = Exit (PoR's Left / Right moved the highlight). Rest and Exit end the menu.
/// </summary>
public sealed class PodRestTimeMenu(CampState state, IList<EclCharacter> party)
{
    public CampState State { get; } = state;

    /// <summary>The highlighted rest-time word: <see cref="CampTime.TenMinutes"/> (minutes), Hours or Days.</summary>
    public int Selected { get; private set; } = CampTime.TenMinutes;

    public const int Rest = 0, Days = 1, Hours = 2, Mins = 3, Add = 4, Subtract = 5, Exit = 6;

    /// <summary>One pick; returns true (rest), false (leave) or null (the menu stays).</summary>
    public bool? Press(int code, bool extended)
    {
        if (extended)
            code = code switch { 0x48 => Add, 0x50 => Subtract, 0x4D or 0x4B => -1, _ => Exit };
        var t = State.RestTime;
        switch (code)
        {
            case Rest:
                return true;
            case Exit:
                return false;
            case Days:
                Selected = CampTime.Days;
                break;
            case Hours:
                Selected = CampTime.Hours;
                break;
            case Mins:
                Selected = CampTime.TenMinutes;
                break;
            case Add:
                if (Selected == CampTime.TenMinutes)
                    t[CampTime.Minutes] += 5;
                else
                    t[Selected]++;
                PodClock.Validate(State, party);
                break;
            case Subtract:
                if (Selected == CampTime.TenMinutes)
                    PodClock.Decrement(State, 5, CampTime.Minutes, party);
                else
                    PodClock.Decrement(State, 1, Selected, party);
                PodClock.Validate(State, party);
                break;
        }
        return null;
    }

    /// <summary>
    /// The menu loop: the rest time shown with the highlighted word (<c>:04fd</c>, through <paramref name="show"/>),
    /// a pick, until Rest or Exit. Returns true for Rest.
    /// </summary>
    public bool Run(Func<(int Code, bool Extended)> pick, Action<int>? show = null)
    {
        while (true)
        {
            show?.Invoke(Selected);
            var (code, ext) = pick();
            if (Press(code, ext) is { } r)
                return r;
        }
    }
}

/// <summary>
/// PoD <c>tpov_006b:15fa</c>: the game speed menu on global byte 0x11 (VM $0012, 0 fastest .. 9 slowest). Each round
/// offers Faster (code 0) when the speed is above 0, Slower (1) below 9, and Exit (2). Faster −1, Slower +1 (the
/// program trusts the menu: no bound test). Extended keys: Down (0x50) faster and Up (0x48) slower, each within
/// 0..9; Escape (0x1B) is Exit; others nothing. The message window is cleared at the end (the caller's).
/// </summary>
public static class PodGameSpeed
{
    public const int SpeedGlobal = 0x11, Faster = 0, Slower = 1, Exit = 2;

    /// <summary>The words offered at <paramref name="speed"/>.</summary>
    public static IReadOnlyList<int> Offered(byte speed)
    {
        var l = new List<int>(3);
        if (speed > 0)
            l.Add(Faster);
        if (speed < 9)
            l.Add(Slower);
        l.Add(Exit);
        return l;
    }

    public static void Run(EclMemory memory, Func<IReadOnlyList<int>, (int Code, bool Extended)> pick)
    {
        var g = memory.PodGlobals;
        int code;
        do
        {
            (code, bool ext) = pick(Offered(g[SpeedGlobal]));
            if (ext)
            {
                if (code == 0x50)
                {
                    if (g[SpeedGlobal] > 0)
                        g[SpeedGlobal]--;
                }
                else if (code == 0x48)
                {
                    if (g[SpeedGlobal] < 9)
                        g[SpeedGlobal]++;
                }
                else if (code == 0x1B)
                    code = Exit;
            }
            else if (code == Faster)
                g[SpeedGlobal]--;
            else if (code == Slower)
                g[SpeedGlobal]++;
        } while (code != Exit);
    }
}

/// <summary>
/// PoD <c>tpov_006b:156e</c>: the difficulty menu on global byte 0x26 (VM $0027, 1 Novice .. 5 Champion; LOADMON's
/// difficulty). One pick: a word 0..4 sets difficulty = code + 1; Exit (5) keeps it; an extended key goes to the hot
/// key handler <c>tpov_00aa:2f7b</c> (the current character's portrait taken down and put back around it) and keeps it.
/// </summary>
public static class PodDifficulty
{
    public const int DifficultyGlobal = 0x26;

    public static void Run(EclMemory memory, Func<(int Code, bool Extended)> pick, Action<int>? hotKey = null)
    {
        var g = memory.PodGlobals;
        byte d = g[DifficultyGlobal];
        var (code, ext) = pick();
        if (ext)
            hotKey?.Invoke(code);
        else if (code < 5)
            d = (byte)(code + 1);
        g[DifficultyGlobal] = d;
    }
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

/// <summary>
/// PoD <c>tpov_006b:172b</c>: the camp's Alter menu, until Exit (5; Escape): Order 0 (<c>:1445</c>), Drop 1 (only with
/// more than one member, global 0x1F; <c>tpov_0075:23ca</c>), Speed 2 (<see cref="PodGameSpeed"/>), Icon 3 (the icon editor
/// <c>tpov_0075:3d36</c>, then <c>tpov_00ec:2ed1</c>; the words DS:32F7 read s176), Difficulty 4 (<see cref="PodDifficulty"/>); another extended key goes to
/// the hot-key handler.
/// </summary>
public static class PodAlterMenu
{
    public const int Order = 0, Drop = 1, Speed = 2, Third = 3, Icon = 3, Difficulty = 4, Exit = 5;

    public static void Run(EclMemory memory, Func<(int Code, bool Extended)> pick, Action? order = null, Action? drop = null,
        Action? speed = null, Action? third = null, Action? difficulty = null, Action<int>? hotKey = null)
    {
        int code = -1;
        while (code != Exit)
        {
            (code, bool ext) = pick();
            if (ext)
            {
                if (code == 0x1B)
                    code = Exit;
                else
                    hotKey?.Invoke(code);
                continue;
            }
            switch (code)
            {
                case Order: order?.Invoke(); break;
                case Drop:
                    if (memory.PodGlobals[PodClock.PartySizeGlobal] > 1)
                        drop?.Invoke();
                    break;
                case Speed: speed?.Invoke(); break;
                case Third: third?.Invoke(); break;
                case Difficulty: difficulty?.Invoke(); break;
            }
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
        else if (current.Record[0x1ED] == 1 || current.Record[0x1EE] == 0)
            why = Refusal.Unable;
        return why == Refusal.None;
    }
}
