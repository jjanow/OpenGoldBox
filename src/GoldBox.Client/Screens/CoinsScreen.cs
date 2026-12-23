using System.Globalization;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Screens;

/// <summary>
/// SHARE COINS (ours, docs/saves-qol.md): the first page shows the party's coins and asks; Confirm or a click changes them to
/// the best kind and shares them (<see cref="PartyCoins"/>), then the page shows what each member carries. Cancel or a right
/// click on the first page, and any key, button or click on the second, goes back.
/// </summary>
public sealed class CoinsScreen : IScreen
{
    private const int FirstRow = 3, HelpAt = 14, PromptRow = 23, Width = 36, NameWidth = 16;
    private readonly TextFont _font;
    private readonly IScreenHost _host;
    private readonly EclParty _party;
    private readonly ClientResources _resources;
    private readonly Action<EclCharacter>? _recalculate;
    private readonly Action _changed;
    private bool _done;

    /// <summary>The page's lines under the title (tests).</summary>
    public IReadOnlyList<string> Lines { get; private set; }

    /// <summary>The page still asks: nothing has been changed.</summary>
    public bool Asking { get; private set; }

    /// <summary>What it does, under the first page's lines.</summary>
    internal const string Help = "SMALL COINS BECOME THE BEST COINS OF THE SAME WORTH AND EVERYONE CARRIES A SHARE. NOTHING IS LOST: "
        + "WHAT DOES NOT MAKE A BIG COIN STAYS SMALL. GEMS, JEWELRY AND THE POOL ARE LEFT ALONE.";

    /// <param name="recalculate">The game's recalculation of a member whose weight changed (null: none).</param>
    /// <param name="changed">Called once the coins have moved.</param>
    public CoinsScreen(TextFont font, IScreenHost host, EclParty party, ClientResources resources, Action<EclCharacter>? recalculate, Action changed)
    {
        (_font, _host, _party, _resources, _recalculate, _changed) = (font, host, party, resources, recalculate, changed);
        var carried = PartyCoins.Members(party.Members).SelectMany(PartyCoins.CoinsOf).GroupBy(k => k.Kind)
            .Select(g => (Kind: g.Key, Coins: g.Sum(k => (long)k.Coins))).Where(k => k.Coins > 0).ToList();
        Asking = carried.Count > 0;
        Lines = Asking ? ["THE PARTY CARRIES", "", .. carried.Select(k => Coins(k.Coins, k.Kind))] : ["NO COINS TO SHARE."];
    }

    private void Share()
    {
        Asking = false;
        var r = PartyCoins.Exchange(_party.Members, Carrying.StrengthAllowance);
        var members = PartyCoins.Members(_party.Members);
        if (r.Done)
        {
            foreach (var c in members)
                _recalculate?.Invoke(c);
            _changed();
        }
        var lines = new List<string> { r.Done ? $"{N(r.Before)} COINS ARE NOW {N(r.After)}." : "TOO MANY COINS: NOTHING WAS CHANGED.", "" };
        foreach (var c in members)
        {
            string name = c.Name.ToUpperInvariant();
            string start = (name.Length >= NameWidth ? name[..(NameWidth - 1)] : name).PadRight(NameWidth);
            foreach (string part in Rows(PartyCoins.CoinsOf(c).Where(k => k.Coins > 0).Select(k => Coins(k.Coins, k.Kind))))
            {
                lines.Add((start + part).TrimEnd());
                start = new string(' ', NameWidth);
            }
        }
        Lines = lines;
    }

    /// <summary>The coins on as many rows as they need beside the name (at least one).</summary>
    private static List<string> Rows(IEnumerable<string> coins)
    {
        var rows = new List<string> { "" };
        foreach (string s in coins)
            if (rows[^1].Length == 0)
                rows[^1] = s;
            else if (rows[^1].Length + 1 + s.Length <= Width - NameWidth)
                rows[^1] += " " + s;
            else
                rows.Add(s);
        return rows;
    }

    private string Coins(long n, int kind) => $"{N(n)} {SheetRules.CoinName(_resources, kind)}";

    private static string N(long n) => n.ToString(CultureInfo.InvariantCulture);

    public GameAction? MapClick(ScreenClick click) => click.Right ? GameAction.Cancel : GameAction.Confirm;

    public void Update(ActionInput input)
    {
        if (Asking)
        {
            if (input.Pressed(GameAction.Confirm))
            {
                Share();
                input.Swallow();
            }
            else if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.ShareCoins))
            {
                input.Swallow();
                Leave();
            }
        }
        else if (input.NewInput is not null || input.Clicks.Count > 0 || input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.Cancel))
        {
            input.Swallow();
            Leave();
        }
    }

    private void Leave()
    {
        if (_done)
            return;
        _done = true;
        _host.Pop();
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 24);
        Chrome.Text(f, _font, 2, 1, "SHARE COINS", Chrome.White);
        int row = FirstRow;
        foreach (string line in Lines.Take(PromptRow - 1 - FirstRow))
            Chrome.Text(f, _font, 2, row++, line.Length > Width ? line[..Width] : line, row == FirstRow + 1 ? Chrome.Yellow : Chrome.Cyan);
        string prompt = PromptLabels.Continue(null, input.Bindings, input.LastDevice);
        if (Asking)
        {
            row = HelpAt;
            foreach (string line in ScreenText.Wrap(Help, Width))
                Chrome.Text(f, _font, 2, row++, line, Chrome.Grey);
            var (b, d) = (input.Bindings, input.LastDevice);
            prompt = d == InputDevice.Mouse ? "CLICK: SHARE  RIGHT CLICK: BACK"
                : $"{PromptLabels.For(b, GameAction.Confirm, d)}: SHARE  {PromptLabels.For(b, GameAction.Cancel, d)}: BACK";
        }
        Chrome.Text(f, _font, 2, PromptRow, prompt, Chrome.White);
    }
}
