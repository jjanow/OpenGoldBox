using GoldBox.Core.Ecl;

namespace GoldBox.Core.Shell;

/// <summary>
/// The game's FIX rule (backlog step 18b, merge step 5; docs/plan/one-engine-survey.md section 2.4): which cures the
/// party's casters may use, how long the rests take and what they heal. Every game keeps its program's FIX as its rule,
/// each with its oracle: Curse's <c>tpov_009d:2338</c> (<see cref="Game.CampFix"/>; on Pool of Radiance's records, which
/// have no cleric slots above level 3, it casts Cure Light Wounds only), Secret of the Silver Blades'
/// <c>tpov_00e1:2f86</c> (<see cref="Game.SotsbCampFix"/>: the cures and its other curing spells) and Pools of
/// Darkness's <c>tpov_006b:26f2</c> (<see cref="Game.PodCampFix"/>: its healing list). Each casts the cures the okay
/// casters can memorise over a quiet rest and leaves their memorised spells as they were: the 1992 FIX ("memorize as
/// many healing spells as they can, cast them on the party, and then rememorize their previous spells").
/// </summary>
public sealed class FixRules
{
    /// <summary>The hit points the party misses (every program's first test: nothing at all at 0).</summary>
    public required Func<int> Missing { get; init; }

    /// <summary>Whether FIX may run here (Pools of Darkness: not where the area forbids magic, its global byte 1).</summary>
    public Func<bool> Allowed { get; init; } = () => true;

    /// <summary>
    /// The game's FIX: its casts, its quiet rests (an encounter can interrupt them) and its heals. The argument is the
    /// shell's member message (the member and the game's text for the cure). True when a rest was interrupted.
    /// </summary>
    public required Func<Action<EclCharacter, string>, bool> Run { get; init; }
}

/// <summary>
/// The shell's FIX (backlog step 18b, merge step 5): standard on every game (s193; a module's manifest may forbid it,
/// step 18c). Nothing happens while nobody is hurt or the game does not allow it here; else the game's FIX runs
/// (<see cref="FixRules.Run"/>), each cure named in the text window for a moment, and the text window is cleared at the
/// end. One FIX is one round of the game's rule: the party picks FIX again while it is still hurt and its casters have
/// cures left (the 1992 rule books: "you may need to select FIX more than once").
/// </summary>
public static class ShellFix
{
    /// <summary>How long a cure's message stays (the shell's own pace; the programs' was the game speed's).</summary>
    public const int MessageMilliseconds = 900;

    /// <summary>What a FIX did.</summary>
    public enum Outcome { NotHurt, NotAllowed, Done, Interrupted }

    /// <summary>Whether FIX would do anything now: someone is hurt and the game allows it here.</summary>
    public static Outcome Check(FixRules rules) =>
        rules.Missing() == 0 ? Outcome.NotHurt : !rules.Allowed() ? Outcome.NotAllowed : Outcome.Done;

    /// <summary>One FIX: true when a rest was interrupted (the camp ends, an encounter follows).</summary>
    public static bool Run(IShellUi ui, FixRules rules) => Fix(ui, rules) == Outcome.Interrupted;

    /// <summary>One FIX with its outcome.</summary>
    public static Outcome Fix(IShellUi ui, FixRules rules)
    {
        if (Check(rules) is not Outcome.Done and var refused)
            return refused;
        bool interrupted = rules.Run((who, text) => Say(ui, who, text));
        ui.Print("", true);
        return interrupted ? Outcome.Interrupted : Outcome.Done;
    }

    /// <summary>A cure's message: the member's name and the game's text, held a moment.</summary>
    public static void Say(IShellUi ui, EclCharacter who, string text)
    {
        ui.Print($"{who.NameInText} {text}", true);
        ui.Pause(MessageMilliseconds);
    }
}
