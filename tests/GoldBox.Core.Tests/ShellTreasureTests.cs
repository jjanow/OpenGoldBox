using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>The shell's Treasure (<see cref="ShellTreasure"/>, backlog step 18b merge step 7) on a made-up pool.</summary>
public class ShellTreasureTests
{
    private sealed class Pool
    {
        public uint Money;
        public List<string> Items = [];
        public List<string> Log = [];

        public TreasureRules Rules(int detect = 0) => new()
        {
            Money = () => Money != 0,
            ItemCount = () => Items.Count,
            ItemNames = () => [.. Items],
            DetectSpell = () => detect,
            View = () => Log.Add("view"),
            Pool = () => Log.Add("pool"),
            Share = () => { Log.Add("share"); Money = 0; },
            Detect = s => Log.Add($"detect {s}"),
            TakeMoney = () => { Log.Add("coins"); Money = 0; },
            TakeItem = k =>
            {
                if (Items[k] == "HEAVY")
                    return "OVERLOADED";
                Log.Add("take " + Items[k]);
                Items.RemoveAt(k);
                return null;
            },
            Redraw = () => Log.Add("redraw"),
            PartyList = () => Log.Add("party"),
            MemberKey = c => Log.Add($"member {c}"),
        };
    }

    [Theory]
    [InlineData(true, true, true, "VIEW TAKE POOL SHARE DETECT EXIT")]
    [InlineData(false, true, false, "VIEW TAKE POOL EXIT")]
    [InlineData(true, false, false, "VIEW TAKE POOL SHARE EXIT")]
    [InlineData(false, false, false, "VIEW POOL EXIT")]
    public void The_line_offers_take_share_and_detect_by_the_pool(bool money, bool items, bool detect, string line) =>
        Assert.Equal(line, string.Join(" ", ShellTreasure.Offered(money, items, detect).Select(e => ShellTreasure.Words[(int)e])));

    [Fact]
    public void Detect_is_offered_only_with_items_and_casts_the_rules_spell()
    {
        var pool = new Pool { Items = ["SWORD"] };
        var lines = new List<string>();
        var answers = new Queue<int?>([3, null, null]); // DETECT, then Escape (Exit; no to the question)
        var shell = new ScriptShell
        {
            OnMenuLine = (_, words, _) => { lines.Add(string.Join(" ", words)); return answers.Dequeue(); },
            OnYesNo = _ => false,
        };
        ShellTreasure.Run(shell, pool.Rules(detect: 11));
        Assert.Equal("VIEW TAKE POOL DETECT EXIT", lines[0]);
        Assert.Contains("detect 11", pool.Log);
    }

    [Fact]
    public void Take_with_money_and_items_asks_until_either_is_gone_and_exit_asks_with_treasure_left()
    {
        var pool = new Pool { Money = 50, Items = ["HEAVY", "SWORD"] };
        var shell = new ScriptShell
        {
            // the loot line: Take; the Take menu: a member key, Items; the list: the heavy one (refused), the sword, then
            // leave; Money (the coins, then no money: Take ends); the line: Exit with the heavy item left, yes (back), Exit, no
            OnMenuLine = (prompt, words, keys) => prompt == ShellTreasure.TakePrompt
                ? pool.Log.Count(l => l.StartsWith("ask take", StringComparison.Ordinal)) switch
                {
                    0 => Log(ShellMenuKeys.Member(7), "ask take"),
                    1 => Log((int)ShellTreasure.TakeEntry.Items, "ask take"),
                    _ => Log((int)ShellTreasure.TakeEntry.Money, "ask take"),
                }
                : pool.Log.Count(l => l.StartsWith("ask line", StringComparison.Ordinal)) == 0
                    ? Log(1, "ask line")
                    : Log(words.Count - 1, "ask line"),
            OnListPage = (_, rows, _) => pool.Log.Count(l => l == "list") switch
            {
                0 => Log(new ShellListAnswer(0, 0), "list"),
                1 => Log(new ShellListAnswer(0, 1), "list"),
                _ => Log<ShellListAnswer?>(null, "list"),
            },
            OnYesNo = _ => pool.Log.Count(l => l == "yesno") == 0 ? Log(true, "yesno") : Log(false, "yesno"),
        };
        T Log<T>(T answer, string what)
        {
            pool.Log.Add(what);
            return answer;
        }
        ShellTreasure.Run(shell, pool.Rules());
        Assert.Equal(["HEAVY"], pool.Items);
        Assert.Equal(0u, pool.Money);
        Assert.Contains("member 7", pool.Log);
        Assert.Contains("take SWORD", pool.Log);
        Assert.Contains("OVERLOADED", shell.Printed);
        Assert.Equal(2, pool.Log.Count(l => l == "yesno"));
        // after the coins the Take menu ends (no money left): the party list drawn after each of its three answers
        Assert.Equal(3, pool.Log.Count(l => l == "party"));
    }
}
