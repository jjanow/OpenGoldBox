using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>
/// What the shell's Treasure works on (backlog step 18b, merge step 7; docs/plan/one-engine-survey.md section 2.14): the
/// game's treasure pool (its money and items), the item names, the copy step, the money commands and Detect's spell.
/// PoR, Curse and SotSB: the Client's <c>VenueScreens.TreasureRulesOf</c> on <see cref="LootRules"/> /
/// <see cref="ShopRules"/>; Pools of Darkness: <c>PodHostScreens</c>' after-combat player on
/// <see cref="PodAfterCombat"/> / <see cref="PodShop"/> / <see cref="PodMoney"/>.
/// </summary>
public sealed record TreasureRules
{
    /// <summary>Money in the pool (any coin kind not 0).</summary>
    public required Func<bool> Money { get; init; }

    /// <summary>The number of items in the pool.</summary>
    public required Func<int> ItemCount { get; init; }

    /// <summary>The pool's items as the list shows them, in pool order (the game's item names; asked on every pass of the
    /// list, so a game that names its items then does it there).</summary>
    public required Func<IReadOnlyList<string>> ItemNames { get; init; }

    /// <summary>The spell DETECT casts for the current member this round (0: none, DETECT not offered). Asked only while
    /// the pool holds items (PoR 0x64A6, Curse <c>tpov_0045:10c3</c>, PoD <c>tpov_004f:107c</c>).</summary>
    public Func<int> DetectSpell { get; init; } = () => 0;

    /// <summary>VIEW: the current member's view.</summary>
    public Action? View { get; init; }

    /// <summary>POOL: the party's money into the pool.</summary>
    public Action? Pool { get; init; }

    /// <summary>SHARE: the pool's money shared out.</summary>
    public Action? Share { get; init; }

    /// <summary>DETECT: the current member casts the spell (<see cref="DetectSpell"/>'s).</summary>
    public Action<int>? Detect { get; init; }

    /// <summary>TAKE's MONEY: the current member takes coins from the pool (the game's coin take).</summary>
    public Action? TakeMoney { get; init; }

    /// <summary>TAKE's ITEMS: the current member takes a copy of item <c>k</c>; taken, the item leaves the pool and the
    /// answer is null; refused, the refusal's text (empty: nothing shown).</summary>
    public required Func<int, string?> TakeItem { get; init; }

    /// <summary>The treasure screen redrawn: on entry, after a coin take and after the item list (the games' START 0x3379,
    /// <c>tpov_00ec:2ed1</c>).</summary>
    public Action? Redraw { get; init; }

    /// <summary>The party list drawn again after each TAKE pick (PoR START 0x1307, PoD <c>tpov_00ec:07c0</c>).</summary>
    public Action? PartyList { get; init; }

    /// <summary>A member key's answer (<see cref="ShellMenuKeys.Members"/>): the front end's own code.</summary>
    public Action<int>? MemberKey { get; init; }

    /// <summary>The two lines asked on EXIT with treasure left (the second is the yes / no question: yes goes back).</summary>
    public string TreasureLeft { get; init; } = "THERE IS STILL TREASURE LEFT.";
    public string ClaimIt { get; init; } = "DO YOU WANT TO GO BACK AND CLAIM IT?";
}

/// <summary>
/// The shell's Treasure (backlog step 18b, merge step 7; docs/plan/one-engine-survey.md section 2.14): the 1992 games'
/// line VIEW TAKE POOL SHARE DETECT EXIT after a fight, asked through <see cref="IShellUi"/> on both front ends, the member
/// keys picking the current member on it. Every game's loop has this shape (PoR 0x644B with Take 0x62B6 and the item take
/// 0x6184, Curse <c>tpov_0045</c>, SotSB <c>tpov_0072:0fb0</c> / <c>:0dee</c>, PoD <c>tpov_004f:107c</c> / <c>:0f77</c> /
/// <c>:0e4b</c>): TAKE only with money or items, SHARE only with money, DETECT only with items and the spell memorised;
/// EXIT with treasure left asks first. TAKE: no money, the item list; no items, the coins; both, the menu ITEMS MONEY EXIT
/// until EXIT or either runs out. What each command does is the game's rule (<see cref="TreasureRules"/>).
/// </summary>
public static class ShellTreasure
{
    public enum Entry { View, Take, Pool, Share, Detect, Exit }

    /// <summary>The 1992 games' treasure words (<c>docs/reference-experience.md</c> "Encounters and combat").</summary>
    public static readonly IReadOnlyList<string> Words = ["VIEW", "TAKE", "POOL", "SHARE", "DETECT", "EXIT"];

    public enum TakeEntry { Items, Money, Exit }

    /// <summary>The Take menu's words.</summary>
    public static readonly IReadOnlyList<string> TakeWords = ["ITEMS", "MONEY", "EXIT"];

    /// <summary>The Take menu's prompt and the item list's.</summary>
    public const string TakePrompt = "TAKE:";

    /// <summary>The item list's word.</summary>
    public const string TakeWord = "TAKE";

    /// <summary>A refusal's time on the screen.</summary>
    public const int RefusalPause = 1000;

    /// <summary>The entries offered: VIEW, TAKE with money or items, POOL, SHARE with money, DETECT with
    /// <paramref name="detect"/>, EXIT.</summary>
    public static IReadOnlyList<Entry> Offered(bool money, bool items, bool detect) =>
    [
        Entry.View,
        .. money || items ? [Entry.Take] : Array.Empty<Entry>(),
        Entry.Pool,
        .. money ? [Entry.Share] : Array.Empty<Entry>(),
        .. detect ? [Entry.Detect] : Array.Empty<Entry>(),
        Entry.Exit,
    ];

    /// <summary>
    /// The treasure menu until EXIT (or Escape) with nothing left or the player's choice to leave what is left. The
    /// screen redrawn first; each round the pool and Detect's spell asked again, the line with the last command lit.
    /// </summary>
    public static void Run(IShellUi ui, TreasureRules rules)
    {
        rules.Redraw?.Invoke();
        Entry? lit = Entry.Take;
        while (true)
        {
            bool money = rules.Money(), items = rules.ItemCount() > 0;
            int spell = items ? rules.DetectSpell() : 0;
            var offered = Offered(money, items, spell != 0);
            var shown = offered.Select(e => Words[(int)e]).ToList();
            int at = lit is { } l ? offered.ToList().IndexOf(l) : -1;
            var a = ui.MenuLine(null, shown, new ShellMenuKeys
            {
                Members = true,
                Lit = at > 0 ? at : null,
                Hotkeys = string.Concat(shown.Select(w => w[0])),
            });
            if (ShellMenuKeys.IsMember(a, out int code))
            {
                rules.MemberKey?.Invoke(code);
                continue;
            }
            var e = a is int i && i >= 0 && i < offered.Count ? offered[i] : Entry.Exit;
            lit = e;
            switch (e)
            {
                case Entry.View:
                    rules.View?.Invoke();
                    break;
                case Entry.Take:
                    Take(ui, rules);
                    break;
                case Entry.Pool:
                    rules.Pool?.Invoke();
                    break;
                case Entry.Share:
                    rules.Share?.Invoke();
                    break;
                case Entry.Detect:
                    rules.Detect?.Invoke(spell);
                    break;
                default:
                    if ((rules.Money() || rules.ItemCount() > 0) && StayAtExit(ui, rules))
                        break;
                    return;
            }
        }
    }

    /// <summary>
    /// EXIT with treasure left: both lines in the text window (the question running on, as PoR tpov_0025:10dc-1120
    /// and PoD tpov_0108 DS:2525/DS:254E print them), then yes/no with an empty prompt (the 47-character question
    /// would be cut at column 40 on the prompt row, s211); yes goes back (true), no leaves.
    /// </summary>
    public static bool StayAtExit(IShellUi ui, TreasureRules rules)
    {
        ui.Print(rules.TreasureLeft, true);
        ui.Print(" " + rules.ClaimIt, false);
        if (!ui.YesNo(""))
            return false;
        ui.Print("", true);
        return true;
    }

    /// <summary>
    /// TAKE: no money, the item list (<see cref="TakeItems"/>); money but no items, the coins and the screen redrawn; both,
    /// the menu ITEMS MONEY EXIT (the member keys pick the member) with the party list drawn after every answer, until
    /// EXIT (or Escape) or until either the money or the items are gone; an answer that is no word does nothing.
    /// </summary>
    public static void Take(IShellUi ui, TreasureRules rules)
    {
        if (!rules.Money())
        {
            TakeItems(ui, rules);
            return;
        }
        if (rules.ItemCount() == 0)
        {
            rules.TakeMoney?.Invoke();
            rules.Redraw?.Invoke();
            return;
        }
        while (true)
        {
            var a = ui.MenuLine(TakePrompt, TakeWords, new ShellMenuKeys { Members = true, Hotkeys = "IME" });
            bool done = false;
            if (ShellMenuKeys.IsMember(a, out int code))
                rules.MemberKey?.Invoke(code);
            else if (a == (int)TakeEntry.Money)
            {
                rules.TakeMoney?.Invoke();
                rules.Redraw?.Invoke();
            }
            else if (a == (int)TakeEntry.Items)
                TakeItems(ui, rules);
            else if (a is null || a == (int)TakeEntry.Exit)
                done = true;
            // any other answer does nothing (the programs' loops: a key that is no word)
            rules.PartyList?.Invoke();
            if (done || !rules.Money() || rules.ItemCount() == 0)
                return;
        }
    }

    /// <summary>
    /// TAKE's ITEMS: the pool's items on the list page (TAKE:, the word TAKE) until the player leaves or the pool is empty;
    /// the lit item taken by the current member leaves the pool (a refusal shown, the list again). Then the screen
    /// redrawn.
    /// </summary>
    public static void TakeItems(IShellUi ui, TreasureRules rules)
    {
        while (true)
        {
            if (rules.ItemCount() == 0)
                break;
            var rows = rules.ItemNames();
            if (ui.ListPage(TakePrompt, rows, [TakeWord]) is not { Word: 0 } pick)
                break;
            int row = Math.Clamp(pick.Row ?? 0, 0, rows.Count - 1);
            if (rules.TakeItem(row) is { } refused)
            {
                if (refused.Length > 0)
                {
                    ui.Print(refused, true);
                    ui.Pause(RefusalPause);
                }
                continue;
            }
            if (rules.ItemCount() == 0)
                break;
        }
        rules.Redraw?.Invoke();
    }
}
