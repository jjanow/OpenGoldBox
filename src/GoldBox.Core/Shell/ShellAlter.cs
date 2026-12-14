using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>
/// What the shell's Alter works on (backlog step 18b, merge step 3; docs/plan/one-engine-survey.md section 2.6): the
/// front end's Order, Drop and Icon screens, and the game's rules for the speed, the difficulty level and the pictures'
/// animation.
/// </summary>
public sealed class AlterRules
{
    /// <summary>ORDER: the front end's party order screen.</summary>
    public Action? Order { get; init; }

    /// <summary>DROP: the front end's drop of the current member.</summary>
    public Action? Drop { get; init; }

    /// <summary>ICON: the icon editor on the current member (null: the word does nothing).</summary>
    public Action? Icon { get; init; }

    /// <summary>SPEED: the game's speed (0 fastest .. 9 slowest).</summary>
    public required SpeedRule Speed { get; init; }

    /// <summary>The speed shown before each speed pick (null: the shell's line in the text window).</summary>
    public Action<int>? ShowSpeed { get; init; }

    /// <summary>LEVEL: the game's difficulty level (null: no LEVEL, the module forbids it).</summary>
    public DifficultyRule? Level { get; init; }

    /// <summary>ANIM: the pictures' animation on / off.</summary>
    public required AnimationRule Animation { get; init; }

    /// <summary>A member key's answer on Alter's menus (<see cref="ShellMenuKeys.Members"/>): the front end's own code,
    /// which it applies to its party (the next / previous / clicked member made current).</summary>
    public Action<int>? MemberKey { get; init; }
}

/// <summary>The game speed's rule: its value (0 fastest .. 9 slowest) and the steps.</summary>
public sealed record SpeedRule(Func<int> Get, Action Faster, Action Slower)
{
    public const int Fastest = 0, Slowest = 9;

    /// <summary>The speed in the memory's game speed cell (PoR, Curse, SotSB: DS:4BF4 and the like, <see cref="CampSettings"/>).</summary>
    public static SpeedRule Memory(EclMemory m) => new(() => CampSettings.Speed(m), () => CampSettings.Faster(m), () => CampSettings.Slower(m));

    /// <summary>Pools of Darkness: global byte 0x11 (<c>tpov_006b:15fa</c>, <see cref="PodGameSpeed"/>).</summary>
    public static SpeedRule Pod(EclMemory m)
    {
        const int at = PodGameSpeed.SpeedGlobal;
        return new(() => m.PodGlobals[at],
            () => { if (m.PodGlobals[at] > Fastest) m.PodGlobals[at]--; },
            () => { if (m.PodGlobals[at] < Slowest) m.PodGlobals[at]++; });
    }
}

/// <summary>The pictures' animation on / off (the 1992 shell's ANIM).</summary>
public sealed record AnimationRule(Func<bool> Get, Action<bool> Set)
{
    /// <summary>The memory's animation byte (Curse's DS:4FD8, SotSB's half of $4BFF in the save; PoR and PoD keep it for
    /// the session): <see cref="EclMemory.CotabAnimationOn"/>.</summary>
    public static AnimationRule Memory(EclMemory m) => new(() => m.CotabAnimationOn != 0, on => m.CotabAnimationOn = (byte)(on ? 1 : 0));
}

/// <summary>
/// The shell's Alter (backlog step 18b, merge step 3; docs/plan/one-engine-survey.md section 2.6): the 1992 games' line
/// ORDER DROP SPEED ICON LEVEL ANIM EXIT on every game, asked through <see cref="IShellUi"/>. The member keys pick the
/// current member on the line (as every game's Alter did). The speed, the difficulty level and the animation are the
/// game's rules (<see cref="AlterRules"/>); Order, Drop and Icon stay the front end's screens until their own merge step.
/// </summary>
public static class ShellAlter
{
    public enum Entry { Order, Drop, Speed, Icon, Level, Anim, Exit }

    /// <summary>The 1992 games' Alter words (DQK, TotSF, MC; <c>docs/reference-experience.md</c> "Alter").</summary>
    public static readonly IReadOnlyList<string> Words = ["ORDER", "DROP", "SPEED", "ICON", "LEVEL", "ANIM", "EXIT"];

    /// <summary>The speed menu's words (Faster while above 0, Slower while below 9, Exit).</summary>
    public static readonly IReadOnlyList<string> SpeedWords = ["FASTER", "SLOWER", "EXIT"];

    /// <summary>The five levels' words in order (SotSB DS:0452, PoD DS:3320, DQK, TotSF): the level is the index.</summary>
    public static readonly IReadOnlyList<string> LevelWords = ["NOVICE", "SQUIRE", "VETERAN", "ADEPT", "CHAMPION"];

    /// <summary>The answers of Up and Down on the speed menu (no word's index).</summary>
    public const int SpeedUp = -20, SpeedDown = -21;

    /// <summary>The entries offered: every word, LEVEL only when the game has a level rule.</summary>
    public static IReadOnlyList<Entry> Offered(AlterRules rules) =>
        [.. Enum.GetValues<Entry>().Where(e => e != Entry.Level || rules.Level is not null)];

    /// <summary>
    /// Alter until EXIT or Escape: the line (<paramref name="words"/>, one per <see cref="Entry"/>; null:
    /// <see cref="Words"/>), each entry's screen or rule, then the line again. After LEVEL the line comes back with
    /// LEVEL lit (SotSB's Alter loop <c>tpov_00e1:2054</c> restores its lit word); a member key makes another member
    /// current and asks again. Otherwise the line opens where the front end opens its menus (null <see cref="ShellMenuKeys.Lit"/>).
    /// </summary>
    public static void Run(IShellUi ui, AlterRules rules, IReadOnlyList<string>? words = null, string? prompt = null)
    {
        if (words is null || words.Count != Words.Count)
            words = Words;
        var offered = Offered(rules);
        var shown = offered.Select(e => words[(int)e]).ToList();
        int lit = 0;
        while (true)
        {
            var a = ui.MenuLine(prompt, shown, new ShellMenuKeys { Members = true, Lit = lit > 0 ? lit : null });
            lit = 0;
            if (ShellMenuKeys.IsMember(a, out int code))
            {
                rules.MemberKey?.Invoke(code);
                continue;
            }
            if (a is not int i || i < 0 || i >= offered.Count)
                return;
            switch (offered[i])
            {
                case Entry.Order:
                    rules.Order?.Invoke();
                    break;
                case Entry.Drop:
                    rules.Drop?.Invoke();
                    break;
                case Entry.Speed:
                    Speed(ui, rules.Speed, rules.ShowSpeed);
                    break;
                case Entry.Icon:
                    rules.Icon?.Invoke();
                    break;
                case Entry.Level:
                    Level(ui, rules.Level!, rules.MemberKey);
                    lit = i;
                    break;
                case Entry.Anim:
                    Anim(ui, rules.Animation);
                    lit = i;
                    break;
                default:
                    return;
            }
        }
    }

    /// <summary>The speed words offered at <paramref name="speed"/>: Faster (0) above the fastest, Slower (1) below the
    /// slowest, Exit (2).</summary>
    public static IReadOnlyList<int> SpeedOffered(int speed)
    {
        var l = new List<int>(3);
        if (speed > SpeedRule.Fastest)
            l.Add(0);
        if (speed < SpeedRule.Slowest)
            l.Add(1);
        l.Add(2);
        return l;
    }

    /// <summary>
    /// SPEED until EXIT or Escape (every game's speed menu: PoR 0x192C8, Curse, SotSB, PoD <c>tpov_006b:15fa</c>): the speed
    /// shown (<paramref name="show"/>; null: a line in the text window), FASTER / SLOWER within 0..9, Down faster and Up
    /// slower as the arrows.
    /// </summary>
    public static void Speed(IShellUi ui, SpeedRule rule, Action<int>? show = null)
    {
        while (true)
        {
            int speed = rule.Get();
            if (show is not null)
                show(speed);
            else
                ui.Print($"GAME SPEED IS {speed} (0 FASTEST, 9 SLOWEST)", true);
            var offered = SpeedOffered(speed);
            var a = ui.MenuLine(null, [.. offered.Select(o => SpeedWords[o])], new ShellMenuKeys(Up: SpeedUp, Down: SpeedDown));
            switch (a)
            {
                case SpeedUp:
                    rule.Slower();
                    continue;
                case SpeedDown:
                    rule.Faster();
                    continue;
                case int i when i >= 0 && i < offered.Count && offered[i] == 0:
                    rule.Faster();
                    continue;
                case int i when i >= 0 && i < offered.Count && offered[i] == 1:
                    rule.Slower();
                    continue;
                default:
                    ui.Print("", true); // the speed line taken down (0x192C8's clear on Exit)
                    return;
            }
        }
    }

    /// <summary>
    /// LEVEL (SotSB <c>tpov_00e1:1db0</c>, PoD <c>tpov_006b:156e</c>, the 1992 games' LEVEL): the five levels with the current
    /// one lit; a pick sets it, Escape keeps it; a member key makes another member current and keeps the level.
    /// </summary>
    public static void Level(IShellUi ui, DifficultyRule rule, Action<int>? memberKey = null)
    {
        var a = ui.MenuLine(null, LevelWords, new ShellMenuKeys { Members = true, Lit = (int)rule.Get() });
        if (ShellMenuKeys.IsMember(a, out int code))
            memberKey?.Invoke(code);
        else if (a is int i && i >= 0 && i < LevelWords.Count)
            rule.Set((DifficultyLevel)i);
    }

    /// <summary>ANIM (the 1992 shell's, MC): the pictures' animation flipped, the new state said in the text window.</summary>
    public static void Anim(IShellUi ui, AnimationRule rule)
    {
        bool on = !rule.Get();
        rule.Set(on);
        ui.Print(on ? "ANIMATION ON" : "ANIMATION OFF", true);
    }
}
