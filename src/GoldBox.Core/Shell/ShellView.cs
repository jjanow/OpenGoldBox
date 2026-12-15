using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>
/// What the shell's View works on (backlog step 18b, merge step 9; docs/plan/one-engine-survey.md section 2.8): the member,
/// the game's rule for which entries it offers (PoR <see cref="FightItemScreens.ViewEntries"/>, Curse
/// <see cref="FightItemScreens.ViewEntriesCotab"/>, SotSB <see cref="FightItemScreens.ViewEntriesSotsb"/>, PoD
/// <see cref="PodTownScreens.ViewEntries"/>: LAY and CURE only for a paladin who may), its character page
/// (<see cref="ShellSheet"/>) and its commands.
/// </summary>
public sealed class ViewRules
{
    public required EclCharacter Member { get; init; }

    /// <summary>The entries offered this round (the game's availability rule), in the line's order.</summary>
    public required Func<EclCharacter, IReadOnlyList<ViewEntry>> Entries { get; init; }

    /// <summary>The character page of the member as the game reads its record.</summary>
    public required Func<EclCharacter, ShellSheet> Sheet { get; init; }

    /// <summary>The game's command for an entry (Items, Spells, Trade, Drop, Heal = LAY, Cure); true: done (an Items
    /// use that ended the fight turn).</summary>
    public required Func<ViewEntry, EclCharacter, bool> Command { get; init; }

    /// <summary>The stat recalculation each full page runs (on entry and after Items, Spells, Trade; the programs'
    /// 0x21084 / <c>tpov_00aa:0791</c>).</summary>
    public Action<EclCharacter>? Recalculate { get; init; }

    /// <summary>A word other than the shell's for an entry (the vault's DEPOSIT for DROP), or null.</summary>
    public Func<ViewEntry, string?>? Word { get; init; }

    /// <summary>Run as View ends (the party list drawn again, the page taken down).</summary>
    public Action<EclCharacter>? Leave { get; init; }
}

/// <summary>
/// The shell's View (backlog step 18b, merge step 9): the engine's character page (<see cref="ShellSheet"/>) with the 1992
/// line ITEMS SPELLS TRADE DROP LAY CURE EXIT under it (the entries the game offers, <see cref="ViewRules.Entries"/>),
/// asked through <see cref="IShellUi.SheetMenu"/> on both front ends. Each entry is the game's command; after one the
/// line comes back with it lit. The page recalculates the member on entry and after ITEMS, SPELLS and TRADE (the
/// programs' redraw set, <see cref="FightItemScreens.RedrawsViewPage"/>).
/// </summary>
public static class ShellView
{
    /// <summary>The 1992 games' View words, by <see cref="ViewEntry"/> (Heal is LAY, the paladin's lay on hands).</summary>
    public static string Word(ViewEntry e) => e switch
    {
        ViewEntry.Items => "ITEMS",
        ViewEntry.Spells => "SPELLS",
        ViewEntry.Trade => "TRADE",
        ViewEntry.Drop => "DROP",
        ViewEntry.Heal => "LAY",
        ViewEntry.Cure => "CURE",
        ViewEntry.Rename => "RENAME",
        _ => "EXIT",
    };

    /// <summary>The 1992 line in order.</summary>
    public static readonly IReadOnlyList<ViewEntry> Line =
        [ViewEntry.Items, ViewEntry.Spells, ViewEntry.Trade, ViewEntry.Drop, ViewEntry.Heal, ViewEntry.Cure, ViewEntry.Exit];

    /// <summary>The entries in the line's order with EXIT last (the games' lists, Rename dropped: the Amiga program's own,
    /// not the 1992 line).</summary>
    public static IReadOnlyList<ViewEntry> Ordered(IEnumerable<ViewEntry> entries)
    {
        var set = entries.ToHashSet();
        return [.. Line.Where(e => e == ViewEntry.Exit || set.Contains(e))];
    }

    /// <summary>View until EXIT, Escape or done. Returns done.</summary>
    public static bool Run(IShellUi ui, ViewRules rules)
    {
        var c = rules.Member;
        bool done = false, recalc = true;
        ViewEntry? lit = null;
        while (!done)
        {
            if (recalc)
                rules.Recalculate?.Invoke(c);
            var entries = Ordered(rules.Entries(c));
            var words = entries.Select(e => rules.Word?.Invoke(e) ?? Word(e)).ToList();
            int at = lit is { } l ? entries.ToList().IndexOf(l) : -1;
            var a = ui.SheetMenu(c, rules.Sheet(c), words, new ShellMenuKeys
            {
                Lit = at > 0 ? at : null,
                Hotkeys = string.Concat(words.Select(w => char.ToUpperInvariant(w[0]))),
            });
            if (a is not int i || i < 0 || i >= entries.Count || entries[i] == ViewEntry.Exit)
                break;
            lit = entries[i];
            done = rules.Command(entries[i], c);
            recalc = FightItemScreens.RedrawsViewPage(entries[i]);
        }
        rules.Leave?.Invoke(c);
        return done;
    }
}
