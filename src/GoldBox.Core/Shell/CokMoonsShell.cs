using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>
/// Krynn's MOONS (backlog step 4 G6, docs/re/cok-camp.md section 4): the shell's ruleset command for a Champions of
/// Krynn rules profile. The 1992 program has no such command: it draws the three moon icons across the top of its
/// screens (<c>tpov_00af:001e</c> redraws one when its phase moves) and lets the phases act on mages. The shell shows
/// the same facts on a text page: each moon's phase, the midnights until it changes, what the phase does, and which
/// party mages draw on it. The rules are <see cref="CokMoons"/>; the page is ours.
/// </summary>
public static class CokMoonsShell
{
    /// <summary>The command's word and hotkey (M is MEMORIZE's).</summary>
    public const string Word = "MOONS";
    public const char Hotkey = 'O';

    /// <summary>The rules profile ids that get MOONS (PorRulesProfiles.Cok12's and Dkk110's names).</summary>
    public static readonly IReadOnlySet<string> Profiles = new HashSet<string> { "cok-1.2", "dkk-1.10" };

    /// <summary>The Magic line's ruleset commands for <paramref name="rulesProfile"/> (<see cref="MagicRules.Ruleset"/>): MOONS for
    /// a Krynn profile, none otherwise.</summary>
    public static IReadOnlyList<ShellRulesetCommand> CampCommands(string? rulesProfile, IShellUi ui, EclMemory memory) =>
        rulesProfile is not null && Profiles.Contains(rulesProfile)
            ? [new ShellRulesetCommand(Word, Hotkey, () => ui.TextPage(Page(memory)))]
            : [];

    /// <summary>Midnights until moon 1..3 changes phase (<c>tpov_00af:001e</c>: the counter counts up to its limit, the
    /// next midnight after that moves the phase).</summary>
    public static int DaysToChange(EclMemory memory, int moon)
    {
        int left = CokMoons.CounterLimits[moon - 1] - CokMoons.Counter(memory, moon);
        return Math.Max(left, 0) + 1;
    }

    /// <summary>What a phase does to the mages of its moon (<see cref="CokMoons.SpellBonus"/>,
    /// <see cref="CokMoons.SaveModifier"/>, the casting level of <c>tpov_00e6:2b75</c>).</summary>
    public static string Effect(ushort phase) => phase switch
    {
        0 => "SAVES -1, CASTING LEVEL -1",
        1 => "+1 SPELL TO MEMORIZE",
        2 => "+2 SPELLS, SAVES +1, LEVEL +1 (6TH+)",
        _ => "NO CHANGE",
    };

    /// <summary>The page's lines (each within 40 columns).</summary>
    public static List<string> Page(EclMemory memory)
    {
        var lines = new List<string> { "THE MOONS OF KRYNN", "" };
        for (int m = CokMoons.Solinari; m <= CokMoons.Nuitari; m++)
        {
            ushort phase = CokMoons.Phase(memory, m);
            int days = DaysToChange(memory, m);
            lines.Add($"{CokMoons.Names[m - 1].ToUpperInvariant()} ({CokMoons.Robes[m - 1].ToUpperInvariant()} ROBES)");
            lines.Add($"  {CokMoons.PhaseName(phase).ToUpperInvariant()}, CHANGES IN {days} DAY{(days == 1 ? "" : "S")}");
            lines.Add("  " + Effect(phase));
        }
        if (memory.Party is { } party)
        {
            var mages = party.Members.Where(c => CokMoons.MoonOf(c) is >= 1 and <= 3).ToList();
            if (mages.Count > 0)
            {
                lines.Add("");
                foreach (var c in mages)
                {
                    int moon = CokMoons.MoonOf(c)!.Value;
                    string name = c.Name.Trim().ToUpperInvariant();
                    lines.Add($"{(name.Length > 15 ? name[..15] : name),-15} {CokMoons.Names[moon - 1].ToUpperInvariant()}");
                }
            }
        }
        return lines;
    }
}
