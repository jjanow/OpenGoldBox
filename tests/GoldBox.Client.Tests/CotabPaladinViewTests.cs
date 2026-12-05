using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's View → Heal / Cure (<c>tpov_00af:36d7</c> / <c>:37ec</c>, read s116 from the disassembly): the pick starts on
/// the party list's head DS:6524 under the pool's prompt; Heal's and Cure's result lines go to row 24 with the pause
/// (<c>tpov_00ed:172c</c>); Cure's "is not diseased" is the panel line under the name (<c>tpov_00ed:1788</c>), then the
/// yes/no "cure anyway: " alone. Our wordings (no game files).
/// </summary>
public class CotabPaladinViewTests
{
    private sealed record Run(TradeContext T, EclCharacter Paladin, EclCharacter Head, List<object?> Seen);

    private static Run Make(params int[] answers)
    {
        var p = new EclParty();
        var head = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab) { Name = "Bob" };
        var paladin = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab) { Name = "Ann" };
        paladin[CreatureField.Levels + 3] = 4;
        p.Members.Add(head);
        p.Members.Add(paladin);
        p.CurrentIndex = 1;
        var seen = new List<object?>();
        var queue = new Queue<int>(answers);
        TextWindow? w = null;
        var dialog = new Dialog(r =>
        {
            switch (r)
            {
                case ChoiceRequest c:
                    // the pick and the yes/no; the panel's rows at the time of the question
                    seen.Add(("choice", c.MenuPrompt, w!.Cell(18, 1).Char, w.Cell(19, 1).Char));
                    return queue.Dequeue();
                case DelayRequest { BottomLine: { } bl }:
                    seen.Add(("row24", bl.Text));
                    return null;
                default:
                    return null;
            }
        }, new TextWindow());
        w = dialog.Text;
        var t = new TradeContext
        {
            Dialog = dialog,
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = _ => 0,
            Memory = new EclMemory(),
            Cotab = true,
        };
        return new Run(t, paladin, head, seen);
    }

    [Fact]
    public void Heal_picks_from_the_partys_head_and_says_the_result_on_row_24()
    {
        var r = Make(0); // Return on the pick: the lit member, the head
        var x = new CombatText();
        var res = CharacterView.PaladinHeal(r.T, r.Paladin);
        Assert.NotEqual(CotabAbilityResult.NoTarget, res);
        var pick = ((string, string?, char, char))r.Seen[0]!;
        Assert.Equal(x[CombatMsg.ViewHealWhom] + " ", pick.Item2); // 2e23 adds a space
        var line = ((string, string))r.Seen[1]!;
        Assert.Equal("row24", line.Item1);
        Assert.StartsWith("BOB", line.Item2); // the head, not the paladin
        Assert.Equal(2, r.Seen.Count);
        Assert.NotNull(EffectHandlers.FindEffect(r.Paladin, FightItemScreens.HealedToday));
    }

    [Fact]
    public void Cure_of_a_healthy_member_shows_the_panel_line_then_asks_cure_anyway_alone()
    {
        var r = Make(0, 0); // the head; Yes
        var x = new CombatText();
        Assert.Equal(CotabAbilityResult.Cured, CharacterView.PaladinCure(r.T, r.Paladin));
        var ask = ((string, string?, char, char))r.Seen[1]!;
        Assert.Equal(x[CombatMsg.ViewCureAnyway].TrimEnd(), ask.Item2);
        Assert.Equal('B', ask.Item3); // the name on row 18
        Assert.Equal(x[CombatMsg.ViewNotDiseased][0], ask.Item4); // "is not diseased" from row 19
        Assert.Equal(("row24", "BOB" + x[CombatMsg.ViewCured]), ((string, string))r.Seen[2]!);
        Assert.Equal('\0', r.T.Dialog.Text.Cell(18, 1).Char); // tpov_00ed:186f cleared rows 18–22
    }

    [Fact]
    public void Cure_declined_says_nothing_more()
    {
        var r = Make(0, 1); // the head; No
        Assert.Equal(CotabAbilityResult.Declined, CharacterView.PaladinCure(r.T, r.Paladin));
        Assert.Equal(2, r.Seen.Count);
        Assert.Null(EffectHandlers.FindEffect(r.Paladin, FightItemScreens.CuredThisWeek));
    }
}

/// <summary>
/// The Client's Heal / Cure screen calls against <c>tpov_00af:36d7</c> / <c>:37ec</c> run under unicorn
/// (<c>tools/scripts/cotab_items_oracle.py</c>'s 'display' list, s116; private fixture <c>cotab/items-oracle.json</c>):
/// the redraw, the pick's prompt, the panel line, the yes/no's text and the row-24 line, in order.
/// </summary>
public class CotabPaladinViewProgramTests
{
    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cotab", "items-oracle.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (Fixture() is null)
                Skip = "needs tests/fixtures-private/cotab/items-oracle.json";
        }
    }

    private static byte[] Sparse(System.Text.Json.JsonElement e)
    {
        var b = new byte[0x1A6];
        foreach (var p in e.EnumerateArray())
            b[p[0].GetInt32()] = (byte)p[1].GetInt32();
        return b;
    }

    [OracleFact]
    public void Heal_and_cure_screen_calls_match_the_program()
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Fixture()!));
        int n = 0;
        var fails = new List<string>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string kind = k.GetProperty("kind").GetString()!;
            if (kind is not ("heal" or "cure") || !k.TryGetProperty("display", out var disp))
                continue;
            var p = new EclParty();
            foreach (var r in k.GetProperty("records").EnumerateArray())
                p.Members.Add(new EclCharacter(Sparse(r), 0x1A6, CreatureLayout.Cotab));
            foreach (var e in k.GetProperty("effects").EnumerateObject())
                foreach (var id in e.Value.EnumerateArray())
                    p.Members[int.Parse(e.Name)].Effects.Add([(byte)id.GetInt32(), 0, 0, 0xFF, 0, 0, 0, 0, 0]);
            p.CurrentIndex = 0;
            int pick = k.GetProperty("pick").GetInt32();
            bool yes = kind == "cure" && k.GetProperty("answer").GetInt32() == 'Y';
            var got = new List<string>();
            TextWindow? w = null;
            int steps = pick; // the pick starts on the list's head (member 0): End moves on that many times
            bool picked = false;
            var dialog = new Dialog(r =>
            {
                switch (r)
                {
                    case ChoiceRequest c when !picked:
                        if (steps == pick)
                            got.Add("pick " + c.MenuPrompt);
                        if (pick < 0)
                        {
                            picked = true;
                            return c.Items.Count - 1; // Exit
                        }
                        if (steps-- > 0)
                            return ChoiceRequest.NextMember;
                        picked = true;
                        return 0; // Return: the lit member
                    case ChoiceRequest c:
                        string name = string.Concat(w!.Runs(18, 18).Select(x => x.Text)).Trim();
                        string line = string.Concat(w.Runs(19, 22).Select(x => x.Text)).Trim();
                        got.Add($"panel {name} {line}");
                        got.Add("ask " + c.MenuPrompt);
                        return yes ? 0 : 1;
                    case DelayRequest { BottomLine: { } bl }:
                        got.Add("row24 " + bl.Text);
                        return null;
                    default:
                        return null;
                }
            }, new TextWindow());
            w = dialog.Text;
            int redraws = 0;
            var t = new TradeContext
            {
                Dialog = dialog,
                Text = new GameText(),
                Party = p,
                Pool = new uint[7],
                Treasure = [],
                Random = _ => 0,
                Memory = new EclMemory(),
                Cotab = true,
                InterfaceRedraw = () => redraws++,
            };
            var paladin = p.Members[0];
            if (kind == "heal")
            {
                int healed = k.GetProperty("healed").GetInt32();
                CharacterView.PaladinHeal(t, paladin, (_, _) => healed != 0);
            }
            else
                CharacterView.PaladinCure(t, paladin);
            if (redraws == 1)
                got.Insert(0, "redraw");
            var want = new List<string>();
            foreach (var d in disp.EnumerateArray())
            {
                switch (d[0].GetString())
                {
                    case "redraw": want.Add("redraw"); break;
                    case "pick": want.Add("pick " + d[1].GetString()!.ToUpperInvariant() + " "); break;
                    case "panel":
                        want.Add($"panel {p.Members[d[1].GetInt32()].Name.ToUpperInvariant()} {d[2].GetString()!.ToUpperInvariant()}");
                        break;
                    case "ask": want.Add("ask " + d[1].GetString()!.TrimEnd().ToUpperInvariant()); break;
                    case "row24": want.Add("row24 " + d[1].GetString()!.ToUpperInvariant()); break;
                }
            }
            string g = string.Join(" | ", got), wnt = string.Join(" | ", want);
            if (g != wnt)
                fails.Add($"case {n} ({kind}): {g}  vs  {wnt}");
            n++;
        }
        Assert.True(n >= 600, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(10)));
    }
}
