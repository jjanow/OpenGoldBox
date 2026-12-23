using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>
/// What the shell's Items works on (backlog step 18b, merge step 9; docs/plan/one-engine-survey.md section 2.8): the member,
/// the game's rule for the entries (PoR <see cref="FightItemScreens.ItemsEntries"/>, Curse, SotSB, PoD
/// <see cref="PodTownScreens.ItemsEntries"/>: USE where items may be used, SELL and ID in a shop), the item rows (the
/// game's item names) and the game's command for each entry (its ready refusals, item handlers, use, let-go test, halve /
/// join, prices).
/// </summary>
public sealed class ItemsRules
{
    public required EclCharacter Member { get; init; }

    /// <summary>The entries offered this round (Exit, if listed, is the front end's own way out).</summary>
    public required Func<EclCharacter, IReadOnlyList<ItemsEntry>> Entries { get; init; }

    /// <summary>An item's row (the readied mark and the game's name for it).</summary>
    public required Func<byte[], string> Row { get; init; }

    /// <summary>The items listed, null for all of the member's (the Dark Queen's bundles hide their scrolls).</summary>
    public Func<EclCharacter, IReadOnlyList<byte[]>>? Shown { get; init; }

    /// <summary>The game's command on the item; given and answering done (an item's use that ends the fight turn).</summary>
    public required Func<ItemsEntry, EclCharacter, byte[], bool, bool> Command { get; init; }

    /// <summary>Whether the page stays (default: the member has items; PoD also tests its count byte 0x1A6).</summary>
    public Func<EclCharacter, bool>? Open { get; init; }

    /// <summary>After each answer, Exit too (the stat pass the programs run after every command).</summary>
    public Action<EclCharacter>? After { get; init; }

    /// <summary>A word other than the shell's for an entry (the vault's DEPOSIT for DROP), or null.</summary>
    public Func<ItemsEntry, string?>? Word { get; init; }

    /// <summary>Ours: an answer that is no entry's word (the front end's option marks: ITEM DETAILS, WEAPON SETS); true
    /// when it was taken (the page stays).</summary>
    public Func<EclCharacter, ShellListAnswer, bool>? Other { get; init; }
}

/// <summary>
/// The shell's Items (backlog step 18b, merge step 9): the member's items as the list page (<see cref="IShellUi.ListPage(ShellListPage)"/>)
/// with the 1992 words READY USE TRADE DROP HALVE JOIN (SELL ID) under it, the front end's Exit added; the lit row and the
/// lit word kept between commands. Each command is the game's rule (<see cref="ItemsRules.Command"/>). Returns done.
/// </summary>
public static class ShellItems
{
    /// <summary>The 1992 games' Items words, by <see cref="ItemsEntry"/>.</summary>
    public static string Word(ItemsEntry e) => e switch
    {
        ItemsEntry.Ready => "READY",
        ItemsEntry.Use => "USE",
        ItemsEntry.Trade => "TRADE",
        ItemsEntry.Drop => "DROP",
        ItemsEntry.Halve => "HALVE",
        ItemsEntry.Join => "JOIN",
        ItemsEntry.Sell => "SELL",
        ItemsEntry.Id => "ID",
        _ => "EXIT",
    };

    /// <summary>The page's title.</summary>
    public const string Title = "ITEMS";

    public static bool Run(IShellUi ui, ItemsRules rules)
    {
        var c = rules.Member;
        int row = 0;
        byte[]? kept = null; // the item last lit: the page may have sorted the pack since
        int? lit = null;
        bool done = false;
        while (!done && (rules.Open?.Invoke(c) ?? c.Items.Count > 0) && c.Items.Count > 0)
        {
            var entries = rules.Entries(c).Where(e => e != ItemsEntry.Exit).ToList();
            var words = entries.Select(e => rules.Word?.Invoke(e) ?? Word(e)).ToList();
            var shown = rules.Shown?.Invoke(c) ?? c.Items.ToList();
            var rows = shown.Select(rules.Row).ToList();
            for (int i = 0; kept is not null && i < shown.Count; i++)
                if (ReferenceEquals(shown[i], kept))
                    row = i;
            var a = ui.ListPage(new ShellListPage(Title, rows, words)
            {
                Member = c,
                Items = shown,
                Row = Math.Clamp(row, 0, rows.Count - 1),
                Lit = lit,
            });
            if (a is not { } pick)
            {
                rules.After?.Invoke(c); // the programs' stat pass also runs on the way out (PoD tpov_00aa:1067)
                break;
            }
            if (pick.Row is int r)
            {
                row = r;
                kept = shown.ElementAtOrDefault(r);
            }
            if (pick.Word < 0 || pick.Word >= entries.Count)
            {
                if (rules.Other?.Invoke(c, pick) == true)
                    continue;
                break;
            }
            lit = pick.Word;
            if (pick.Row is int at && at >= 0 && at < shown.Count)
                done = rules.Command(entries[pick.Word], c, shown[at], done);
            rules.After?.Invoke(c);
        }
        return done;
    }
}
