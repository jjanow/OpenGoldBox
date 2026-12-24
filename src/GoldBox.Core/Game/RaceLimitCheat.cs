namespace GoldBox.Core.Game;

/// <summary>
/// The cheat IGNORE RACE LIMITS (ours, off by default, docs/party-tools.md section 3): with it on, no race's level limit
/// stops a class from rising, and Create offers every race every class the game offers any race. The tables' ends stay:
/// the highest level of the game and of each class. The programs' own tests (<c>AtRaceLimit</c>, <c>RaceLimitStops</c>,
/// <c>ClassesFor</c>) are unchanged; the rules that act on them ask here. The switch flows with the caller's execution context
/// (the game threads get the one of the thread that starts them), so nothing else in the process sees it.
/// </summary>
public static class RaceLimitCheat
{
    private static readonly AsyncLocal<Func<bool>?> Switch = new();

    /// <summary>Reads the option from now on; null: the limits hold. Asked at every use, so a change takes effect at once.</summary>
    public static void IgnoreWhen(Func<bool>? ignore) => Switch.Value = ignore;

    /// <summary>The option is on.</summary>
    public static bool Ignored => Switch.Value?.Invoke() ?? false;

    /// <summary>What the character manager's rules check adds to a finding this option allows. A record carries no mark of the option it was
    /// made or trained with, so with the option on the check reports nothing of the kind, and with it off it names the option.</summary>
    public const string AllowsIt = " (IGNORE RACE LIMITS allows it)";

    /// <summary>The rules check's question on a class: null when the race is offered it (<see cref="Classes"/>), else what to add to the
    /// finding: <see cref="AllowsIt"/> when only this option offers it, or nothing.</summary>
    public static string? NotOffered(int cls, int race, int human, IEnumerable<int> races, Func<int, IReadOnlyList<int>> of) =>
        Classes(race, human, races, of).Contains(cls) ? null : (race != human || cls < 8) && races.Any(k => of(k).Contains(cls)) ? AllowsIt : "";

    /// <summary>Whether a limit the program's test found (<paramref name="atLimit"/>) holds.</summary>
    public static bool Stops(bool atLimit) => atLimit && !Ignored;

    /// <summary>The classes Create offers: the race's own list, then, with the option on, the classes the game offers any
    /// other race (<paramref name="races"/>), in code order. The <paramref name="human"/> gets no multi-class (codes from 8):
    /// from Curse on, a human with two classes is one who changed class, and the rules treat him so.</summary>
    public static IReadOnlyList<int> Classes(int race, int human, IEnumerable<int> races, Func<int, IReadOnlyList<int>> of)
    {
        var own = of(race);
        return Ignored ? [.. own, .. races.SelectMany(of).Distinct().Except(own).Where(c => race != human || c < 8).Order()] : own;
    }

    /// <summary>
    /// The class whose starting age is used: <paramref name="cls"/>, or, with the option on and no age in the program's table
    /// for it (<paramref name="baseAge"/> 0: the race may not take the class), fighter (2), which every race has an age for.
    /// </summary>
    public static int AgeClass(int cls, Func<int, int> baseAge) => Ignored && baseAge(cls) == 0 ? 2 : cls;
}
