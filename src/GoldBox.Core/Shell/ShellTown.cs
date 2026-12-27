namespace GoldBox.Core.Shell;

/// <summary>
/// The shell's money questions in town (backlog step 18b, merge step 8; docs/plan/one-engine-survey.md sections 2.9–2.11):
/// coins taken from the pool, dropped (or deposited in a vault) and traded, each a list of the coin kinds held with the
/// amount, then the amount asked. What a transfer does is the game's rule (PoR / Curse / SotSB <c>ShopRules</c> /
/// <c>Money</c>, PoD <c>PodMoney</c>): a rule answers null when done, else its refusal's text.
/// </summary>
public static class ShellMoney
{
    /// <summary>The coin list's word.</summary>
    public const string SelectWord = "SELECT";

    /// <summary>The rows: each kind above 0, "NAME AMOUNT", in kind order; <paramref name="kinds"/> the kind of each row.</summary>
    public static IReadOnlyList<string> Rows(IReadOnlyList<string> names, Func<int, long> held, out List<int> kinds)
    {
        kinds = [];
        var rows = new List<string>();
        for (int k = 0; k < names.Count; k++)
            if (held(k) > 0)
            {
                kinds.Add(k);
                rows.Add($"{names[k]} {held(k)}");
            }
        return rows;
    }

    /// <summary>
    /// Coins moved by <paramref name="move"/> until the player leaves the list or nothing is held any more: the list of
    /// what is held (<paramref name="held"/> by kind), the kind picked, "HOW MUCH (kind) WILL YOU (verb)?" with the held
    /// amount as the maximum, the move (a refusal shown). Nothing held: nothing asked.
    /// </summary>
    public static void Move(IShellUi ui, IReadOnlyList<string> names, Func<int, long> held, string verb,
        Func<int, long, string?> move)
    {
        while (true)
        {
            var rows = Rows(names, held, out var kinds);
            if (rows.Count == 0)
                return;
            if (ui.ListPage(null, rows, [SelectWord]) is not { Word: 0, Row: int row } || row < 0 || row >= kinds.Count)
                return; // the list left, or a word with no row
            int kind = kinds[row];
            if (ui.Amount($"HOW MUCH {names[kind]} WILL YOU {verb}?", held(kind)) is not { } n || n <= 0)
                continue;
            if (move(kind, n) is { Length: > 0 } refused)
            {
                ui.Print(refused, true);
                ui.Pause(ShellTreasure.RefusalPause);
            }
        }
    }

    /// <summary>Coins traded: the member they go to (null: none, nothing traded), then <see cref="Move"/>.</summary>
    public static void Trade(IShellUi ui, IReadOnlyList<string> names, Func<int, long> held, Func<int, int, long, string?> trade)
    {
        if (ui.ChooseMember("TRADE TO?") is not { } to)
            return;
        Move(ui, names, held, "TRADE", (k, n) => trade(to, k, n));
    }
}

/// <summary>What the shell's shop works on (merge step 8, survey section 2.9): the game's stock, prices and money rules.</summary>
public sealed record ShopVenue
{
    /// <summary>Money in the pool (TAKE and SHARE are offered only then; EXIT asks first).</summary>
    public required Func<bool> PoolMoney { get; init; }

    /// <summary>The stock's rows as Buy lists them (the game's names and prices).</summary>
    public required Func<IReadOnlyList<string>> Stock { get; init; }

    /// <summary>BUY of stock row <c>k</c> by the current member: the line to show (bought, not enough money,
    /// overloaded), or null.</summary>
    public required Func<int, string?> Buy { get; init; }

    public Action? View { get; init; }
    public Action? Take { get; init; }
    public Action? Pool { get; init; }
    public Action? Share { get; init; }
    public Action? Appraise { get; init; }

    /// <summary>AMMO (the 1992 MC command, standard: <see cref="Rules1992.AmmoRule"/>): the member's missile weapons and
    /// their CLIP / FILL purchases; null = not offered (a module that forbids it).</summary>
    public AmmoVenue? Ammo { get; init; }

    /// <summary>On entry (the pool emptied, the stock named), on leaving, the screen redrawn after a command.</summary>
    public Action? Enter { get; init; }
    public Action? Leave { get; init; }
    public Action? Redraw { get; init; }

    public Action<int>? MemberKey { get; init; }

    public string MoneyLeft { get; init; } = "THERE IS STILL MONEY IN THE POOL.";
    public string GoBack { get; init; } = "DO YOU WANT TO GO BACK AND GET IT?";
}

/// <summary>
/// The shell's shop (backlog step 18b merge step 8; survey section 2.9): the 1992 line BUY VIEW TAKE POOL SHARE APPRAISE
/// (AMMO) EXIT on every game (PoR 0x7212, Curse <c>tpov_0048</c>, SotSB <c>tpov_0079:0804</c>, PoD <c>tpov_0052:071e</c>: the
/// same words, TAKE and SHARE only with money in the pool), the member keys picking the member, EXIT with money in the
/// pool asking first. Buy is the list page of the stock; the purchase is the game's rule.
/// </summary>
public static class ShellShop
{
    public enum Entry { Buy, View, Take, Pool, Share, Appraise, Ammo, Exit }

    public static readonly IReadOnlyList<string> Words = ["BUY", "VIEW", "TAKE", "POOL", "SHARE", "APPRAISE", "AMMO", "EXIT"];

    /// <summary>APPRAISE on a line that would run past the 40 columns (all eight words are 43).</summary>
    public const string ShortAppraise = "APPR";

    /// <summary>The words of <paramref name="offered"/>: <see cref="Words"/>, APPRAISE shortened when the line is too
    /// long for the screen. The first letters, and so the keys, stay.</summary>
    public static IReadOnlyList<string> Line(IReadOnlyList<Entry> offered)
    {
        bool tooLong = offered.Sum(o => Words[(int)o].Length + 1) - 1 > 40;
        return [.. offered.Select(o => tooLong && o == Entry.Appraise ? ShortAppraise : Words[(int)o])];
    }

    public const string BuyWord = "BUY", BuyPrompt = "BUY:";

    public static IReadOnlyList<Entry> Offered(bool money, bool ammo) =>
        [.. Enum.GetValues<Entry>().Where(e => e switch
        {
            Entry.Take or Entry.Share => money,
            Entry.Ammo => ammo,
            _ => true,
        })];

    public static void Run(IShellUi ui, ShopVenue v)
    {
        v.Enter?.Invoke();
        Entry? lit = null;
        while (true)
        {
            var offered = Offered(v.PoolMoney(), v.Ammo is not null);
            var line = Line(offered);
            var e = ShellVenue.Pick(ui, offered, o => line[offered.ToList().IndexOf(o)], lit, v.MemberKey);
            if (e is null)
                continue;
            lit = e;
            switch (e)
            {
                case Entry.Buy: Buy(ui, v); v.Redraw?.Invoke(); break;
                case Entry.View: v.View?.Invoke(); v.Redraw?.Invoke(); break;
                case Entry.Take: v.Take?.Invoke(); v.Redraw?.Invoke(); break;
                case Entry.Pool: v.Pool?.Invoke(); break;
                case Entry.Share: v.Share?.Invoke(); break;
                case Entry.Appraise: v.Appraise?.Invoke(); v.Redraw?.Invoke(); break;
                case Entry.Ammo:
                    if (v.Ammo is { } ammo)
                        ShellAmmo.Run(ui, ammo);
                    v.Redraw?.Invoke();
                    break;
                default:
                    if (v.PoolMoney() && ShellVenue.StayAtExit(ui, v.MoneyLeft, v.GoBack))
                        break;
                    v.Leave?.Invoke();
                    return;
            }
        }
    }

    /// <summary>BUY: the stock on the list page until the player leaves; each pick bought by the current member, the
    /// rule's line shown.</summary>
    public static void Buy(IShellUi ui, ShopVenue v)
    {
        while (true)
        {
            var rows = v.Stock();
            if (rows.Count == 0)
                return;
            if (ui.ListPage(BuyPrompt, rows, [BuyWord]) is not { Word: 0, Row: int row } || row < 0 || row >= rows.Count)
                return; // the list left, or a word with no row
            if (v.Buy(row) is { Length: > 0 } said)
            {
                ui.Print(said, true);
                ui.Pause(ShellTreasure.RefusalPause);
            }
        }
    }
}

/// <summary>What the shell's AMMO works on: the current member's missile weapons (MC <c>tpov_0067:08b6</c>'s list; the
/// AD&amp;D games' ammunition stacks) and the purchase (<see cref="Rules1992.AmmoRule"/>).</summary>
public sealed record AmmoVenue
{
    /// <summary>The rows: each weapon's name with the prices of its two choices (empty: none).</summary>
    public required Func<IReadOnlyList<string>> Rows { get; init; }

    /// <summary>The purchase of row <c>k</c>'s choice: the line to show.</summary>
    public required Func<int, Rules1992.AmmoRule.Choice, string> Buy { get; init; }

    /// <summary>The line when the member has no missile weapon ("NAME HAS NO MISSILE WEAPONS").</summary>
    public required Func<string> NoWeapons { get; init; }
}

/// <summary>The shell's AMMO (MC's, standard since merge step 8): the weapons on the list page with CLIP and FILL, the
/// purchase's line, the list again until the player leaves.</summary>
public static class ShellAmmo
{
    public static readonly IReadOnlyList<string> Words = ["CLIP", "FILL"];

    public static void Run(IShellUi ui, AmmoVenue v)
    {
        if (v.Rows().Count == 0)
        {
            ui.Print(v.NoWeapons(), true);
            ui.Pause(ShellTreasure.RefusalPause);
            return;
        }
        while (true)
        {
            var rows = v.Rows();
            if (rows.Count == 0 || ui.ListPage("AMMO:", rows, Words) is not { Word: >= 0 and <= 1, Row: int row } pick
                || row < 0 || row >= rows.Count)
                return; // the list left, or a word with no row
            ui.Print(v.Buy(row, (Rules1992.AmmoRule.Choice)pick.Word), true);
            ui.Pause(ShellTreasure.RefusalPause);
        }
    }
}

/// <summary>What the shell's temple works on (merge step 8, survey section 2.10): the game's cures and REPAIR.</summary>
public sealed record TempleVenue
{
    /// <summary>The cure list's rows (the game's cure names, with their prices where the game shows them).</summary>
    public required Func<IReadOnlyList<string>> Cures { get; init; }

    /// <summary>HEAL: cure <c>k</c> for the current member, the game's whole entry (its questions, payment and effect).</summary>
    public required Action<int> Heal { get; init; }

    /// <summary>The cure list's title (the current member and the question), null: none.</summary>
    public Func<string?>? HealTitle { get; init; }

    public Action? View { get; init; }

    /// <summary>REPAIR (TotSF / DQK: every healing the party needs at once, free; <see cref="Rules1992.RepairRule"/>): the
    /// game's steps (PoD's <c>PodTemple.Repair</c>; the others' <c>TempleRules.Repair</c> / <c>CotabVenues.Repair</c> /
    /// <c>SotsbTemple.Repair</c> with <c>RepairRule.Totsf</c>), null = not offered (a module that forbids it).</summary>
    public Action? Repair { get; init; }

    /// <summary>VAULT: the party's vault, where this temple keeps one (ours: New Phlan's temples), null = not offered.</summary>
    public Action? Vault { get; init; }

    public Action? Enter { get; init; }
    public Action? Leave { get; init; }
    public Action? Redraw { get; init; }
    public Action<int>? MemberKey { get; init; }
}

/// <summary>
/// The shell's temple (merge step 8; survey sections 2.10 and 6 question 6): HEAL VIEW REPAIR EXIT on every game, REPAIR
/// where the game has its rule, VAULT before EXIT where the temple keeps one. Pooling, sharing and appraising live in the shop and the View menu (s193). HEAL is the list
/// page of the game's cures, until the player leaves it.
/// </summary>
public static class ShellTemple
{
    public enum Entry { Heal, View, Repair, Vault, Exit }

    public static readonly IReadOnlyList<string> Words = ["HEAL", "VIEW", "REPAIR", "VAULT", "EXIT"];

    public const string HealWord = "HEAL";

    public static IReadOnlyList<Entry> Offered(bool repair, bool vault = false) =>
        [.. Enum.GetValues<Entry>().Where(e => e switch
        {
            Entry.Repair => repair,
            Entry.Vault => vault,
            _ => true,
        })];

    public static void Run(IShellUi ui, TempleVenue v)
    {
        v.Enter?.Invoke();
        Entry? lit = null;
        while (true)
        {
            var e = ShellVenue.Pick(ui, Offered(v.Repair is not null, v.Vault is not null), o => Words[(int)o], lit, v.MemberKey);
            if (e is null)
                continue;
            lit = e;
            switch (e)
            {
                case Entry.Heal: Heal(ui, v); v.Redraw?.Invoke(); break;
                case Entry.View: v.View?.Invoke(); v.Redraw?.Invoke(); break;
                case Entry.Repair: v.Repair?.Invoke(); break;
                case Entry.Vault: v.Vault?.Invoke(); v.Redraw?.Invoke(); break;
                default:
                    v.Leave?.Invoke();
                    return;
            }
        }
    }

    /// <summary>HEAL: the cures on the list page; a pick runs the game's cure for the current member, then the list again
    /// until the player leaves it (null, Exit, Escape), as every program's list does (PoR 0x4F4E, Curse
    /// <c>tpov_0042:0b11</c>, SotSB <c>tpov_006c:09c5</c>, PoD <c>tpov_004c:062e</c>: back to <c>:06e0</c> after a cure,
    /// out at <c>:08f8</c> only on Exit or Escape).</summary>
    public static void Heal(IShellUi ui, TempleVenue v)
    {
        while (true)
        {
            var rows = v.Cures();
            if (rows.Count == 0)
                return;
            if (ui.ListPage(v.HealTitle?.Invoke(), rows, [HealWord]) is not { Word: 0, Row: int row } || row < 0 || row >= rows.Count)
                return; // the list left, or a word with no row
            v.Heal(row);
        }
    }
}

/// <summary>What the shell's vault works on (merge step 8, survey section 2.11): the vault's pool (its money and items),
/// read on entry and kept on leaving by the game's rule.</summary>
public sealed record VaultVenue
{
    /// <summary>Money or items in the vault (TAKE offered).</summary>
    public required Func<bool> HasTreasure { get; init; }

    /// <summary>VIEW (DEPOSIT within: the member's View in the vault's mode).</summary>
    public Action? View { get; init; }

    /// <summary>TAKE: the shell's Take (<see cref="ShellTreasure.Take"/>) on the vault's pool.</summary>
    public TreasureRules? Take { get; init; }

    public Action? Pool { get; init; }

    /// <summary>MONEY: coins deposited (offered while the member holds money; null: not offered).</summary>
    public Action? Money { get; init; }
    public Func<bool> MemberMoney { get; init; } = () => true;

    /// <summary>ITEMS: the member's items with DEPOSIT (offered while the member has items; null: not offered).</summary>
    public Action? Items { get; init; }
    public Func<bool> MemberItems { get; init; } = () => true;

    /// <summary>On entry (false: the vault is not entered) and on leaving (the vault kept).</summary>
    public Func<bool>? Enter { get; init; }
    public Action? Leave { get; init; }
    public Action? Redraw { get; init; }
    public Action<int>? MemberKey { get; init; }
}

/// <summary>
/// The shell's vault (merge step 8; survey section 2.11): the 1992 line VIEW TAKE POOL MONEY ITEMS EXIT (DQK's; PoD
/// <c>tpov_0046:000e</c>'s words), TAKE with money or items in the vault, MONEY while the member holds money, ITEMS while
/// the member has items; EXIT keeps what is left (no question).
/// </summary>
public static class ShellVault
{
    public enum Entry { View, Take, Pool, Money, Items, Exit }

    public static readonly IReadOnlyList<string> Words = ["VIEW", "TAKE", "POOL", "MONEY", "ITEMS", "EXIT"];

    public static IReadOnlyList<Entry> Offered(VaultVenue v) =>
        [.. Enum.GetValues<Entry>().Where(e => e switch
        {
            Entry.Take => v.Take is not null && v.HasTreasure(),
            Entry.Money => v.Money is not null && v.MemberMoney(),
            Entry.Items => v.Items is not null && v.MemberItems(),
            _ => true,
        })];

    public static void Run(IShellUi ui, VaultVenue v)
    {
        if (v.Enter?.Invoke() == false)
            return;
        Entry? lit = Entry.Take;
        while (true)
        {
            var e = ShellVenue.Pick(ui, Offered(v), o => Words[(int)o], lit, v.MemberKey);
            if (e is null)
                continue;
            lit = e;
            switch (e)
            {
                case Entry.View: v.View?.Invoke(); v.Redraw?.Invoke(); break;
                case Entry.Take:
                    if (v.Take is { } take)
                        ShellTreasure.Take(ui, take with { MemberKey = take.MemberKey ?? v.MemberKey });
                    break;
                case Entry.Pool: v.Pool?.Invoke(); break;
                case Entry.Money: v.Money?.Invoke(); v.Redraw?.Invoke(); break;
                case Entry.Items: v.Items?.Invoke(); v.Redraw?.Invoke(); break;
                default:
                    v.Leave?.Invoke();
                    return;
            }
        }
    }
}

/// <summary>The venues' shared pieces: the menu line with the member keys, the exit question.</summary>
public static class ShellVenue
{
    /// <summary>
    /// The venue's line (<paramref name="offered"/>, the words by <paramref name="word"/>) with <paramref name="lit"/> lit
    /// and the member keys: the entry picked; Escape answers the last entry (EXIT); a member key is handed to
    /// <paramref name="memberKey"/> and answers null, as does an answer that is no word (the programs' loops: a key that
    /// is no word does nothing).
    /// </summary>
    public static T? Pick<T>(IShellUi ui, IReadOnlyList<T> offered, Func<T, string> word, T? lit, Action<int>? memberKey)
        where T : struct
    {
        var shown = offered.Select(word).ToList();
        int at = lit is { } l ? offered.ToList().IndexOf(l) : -1;
        var a = ui.MenuLine(null, shown, new ShellMenuKeys
        {
            Members = true,
            Lit = at > 0 ? at : null,
            Hotkeys = Hotkeys(shown),
        });
        if (ShellMenuKeys.IsMember(a, out int code))
        {
            memberKey?.Invoke(code);
            return null;
        }
        if (a is not int i)
            return offered[^1]; // Escape: the last entry (EXIT)
        return i >= 0 && i < offered.Count ? offered[i] : null; // an answer that is no word: nothing
    }

    /// <summary>Each word's hotkey: its first letter not taken by an earlier word (APPRAISE A, AMMO M).</summary>
    public static string Hotkeys(IReadOnlyList<string> words)
    {
        var keys = new List<char>();
        foreach (var w in words)
            keys.Add(w.FirstOrDefault(ch => !keys.Contains(ch)) is var c and not '\0' ? c : w[0]);
        return string.Concat(keys);
    }

    /// <summary>EXIT with something left: the two lines, yes goes back (true), no leaves.</summary>
    public static bool StayAtExit(IShellUi ui, string left, string goBack)
    {
        ui.Print(left, true);
        if (!ui.YesNo(goBack))
            return false;
        ui.Print("", true);
        return true;
    }
}
