using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The programs' own turn menu line read off the shell's line (backlog step 18b merge step 10): PoR's 0x9E6D, Curse's
/// <c>tpov_0057:0788</c> and SotSB's <c>tpov_0089:0d63</c> showed Move View Aim Use Cast Turn Quick Done, with Guard,
/// Delay, Quit (End), Bandage and Speed in the Done menu 0xA64C. The oracles keep checking which entries each program
/// offered (a rule) against the shell's line through these.
/// </summary>
public static class ProgramFightLine
{
    private static readonly FightCommand[] MainOrder =
        [FightCommand.Move, FightCommand.View, FightCommand.Aim, FightCommand.Use, FightCommand.Cast, FightCommand.Turn, FightCommand.Quick];

    /// <summary>The program's main line for the shell's <paramref name="entries"/>: its words in its order, then Done.</summary>
    public static IReadOnlyList<string> Main(IReadOnlyList<FightCommand> entries) =>
        [.. MainOrder.Where(entries.Contains).Select(e => e.ToString()), "Done"];

    /// <summary>The program's Done menu for the shell's <paramref name="entries"/>: Guard (when on the line), Delay, Quit,
    /// Bandage (when on the line), Speed, Exit.</summary>
    public static IReadOnlyList<string> Done(IReadOnlyList<FightCommand> entries)
    {
        var w = new List<string>();
        if (entries.Contains(FightCommand.Guard))
            w.Add("Guard");
        w.Add("Delay");
        w.Add("Quit");
        if (entries.Contains(FightCommand.Bandage))
            w.Add("Bandage");
        w.Add("Speed");
        w.Add("Exit");
        return w;
    }

    /// <summary>A Done-menu key (its hotkey letter) as the shell's command; null for Exit (back to the line: nothing).</summary>
    public static FightCommand? DoneKey(int key) => key switch
    {
        'G' => FightCommand.Guard,
        'D' => FightCommand.Delay,
        'Q' => FightCommand.End,
        'B' => FightCommand.Bandage,
        'S' => FightCommand.Speed,
        _ => null,
    };
}
