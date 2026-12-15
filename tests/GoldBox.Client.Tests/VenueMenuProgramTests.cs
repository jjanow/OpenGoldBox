using System.Text.Json;
using System.Text.RegularExpressions;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The temple and shop menu loops (GAME.OVR 0x5280, 0x7212), the heal list (0x4F4E), the cure-anyway question (0x458A),
/// the shop's stock page (0x6D04) and the camp's Cast menu (0x17CD2) against the program itself (shop-format.md, camp.md): the
/// private fixture <c>program-v1.3/venue_menus.json</c> (<c>tools/scripts/por_venuemenu_oracle.py</c>). The loops get
/// the program's keys through the Client's own menu requests (hotkeys, member letters, the extended-key map), their
/// sub-routines replaced as the oracle traps them (<see cref="TradeContext.SubRoutine"/>), and the order of what each
/// loop does (menu lines, sub-routines with the current member, redraws, party lists, the exit question and its texts,
/// the heal list's pages) is compared.
/// </summary>
public class VenueMenuProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "venue_menus.json") : null;

    private static string? GameDir => Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR") is { Length: > 0 } s && Directory.Exists(s) ? s : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/venue_menus.json";
            else if (GameDir is null)
                Skip = "needs GOLDBOX_POR_DIR (the program's texts)";
        }
    }

    private static readonly Lazy<(JsonElement Root, PorProgramData Program, GameText Text)> Data = new(() =>
    {
        var program = new PorGameDirectory(GameDir!).Program()!;
        return (JsonDocument.Parse(File.ReadAllText(File_!)).RootElement, program, new GameText(program));
    });

    private static string Norm(string s) => Regex.Replace(s.Replace('\0', ' ').ToUpperInvariant(), @"\s+", " ").Trim();

    private static EclParty Party(JsonElement k)
    {
        var party = new EclParty();
        foreach (var m in k.GetProperty("members").EnumerateArray())
            party.Members.Add(new EclCharacter(Convert.FromHexString(m.GetProperty("record").GetString()!)));
        party.CurrentIndex = k.GetProperty("current").GetInt32();
        return party;
    }

    /// <summary>One pass of the program's menu loop: the word it ran (null: none, the key did nothing; "EXIT" also when
    /// the loop ended), the member current on the next pass, the exit question's answers and the heal list's pages.</summary>
    private sealed record Round(string? Word, int MemberAfter, List<int> Exits, List<JsonElement> Pages);

    /// <summary>The program's passes of one case (the loop's own events; a sub-routine's inner events, tagged, left out).</summary>
    private static List<Round> Rounds(JsonElement log, int currentAfter)
    {
        var events = log.EnumerateArray().Where(e => !e[0].GetString()!.Contains(':') && e[0].GetString() != "appraiseMenu").ToList();
        var rounds = new List<Round>();
        for (int i = 0; i < events.Count; i++)
        {
            if (events[i][0].GetString() != "menu")
                continue;
            int j = i + 1;
            while (j < events.Count && events[j][0].GetString() != "menu")
                j++;
            var pass = events.Skip(i + 1).Take(j - i - 1).ToList();
            string? word = pass.FirstOrDefault(e => e[0].GetString() == "sub") is { ValueKind: JsonValueKind.Array } sub ? sub[1].GetString() : null;
            var exits = pass.Where(e => e[0].GetString() == "exitq").Select(e => e[2].GetInt32()).ToList();
            if (word is null && (exits.Count > 0 || j == events.Count))
                word = "EXIT"; // the exit question, or the loop's end with no money in the pool
            int after = j < events.Count ? events[j][4].GetInt32() : currentAfter;
            rounds.Add(new Round(word, after, exits, [.. pass.Where(e => e[0].GetString() == "page")]));
        }
        return rounds;
    }

    private sealed class Stop : Exception;

    /// <summary>
    /// The shell's temple and shop (backlog step 18b merge step 8: <see cref="GoldBox.Core.Shell.ShellTemple"/>,
    /// <see cref="GoldBox.Core.Shell.ShellShop"/>) on PoR's rules, driven by what the program's loops did: each pass's word
    /// (the program's keys taken as the program took them), the member it moved to, the exit question's answers and the
    /// heal list's picks (0x4F4E). Compared: the words run with the current member (the sub-routines trapped as the
    /// oracle traps them), the cures with their rows and member, the exit question's answers, the member and the pool after.
    /// The program's presentation (its menu lines and key maps, the party lists, redraws, boxes and list pages) is not
    /// compared. A case where the program ran a word the shell's line does not offer (the temple's Take, Pool, Share and
    /// Appraise, now the shop's and the View menu's; a fuzzed key reaching Take or Share with an empty pool) is counted
    /// and not compared.
    /// </summary>
    [OracleFact]
    public void The_temple_and_shop_loops_on_the_shell_match_0x5280_and_0x7212_with_the_heal_list_0x4F4E()
    {
        var (root, program, text) = Data.Value;
        var fails = new List<string>();
        int n = 0, compared = 0, offLine = 0, heals = 0, pages = 0;
        foreach (string section in new[] { "temple", "shop" })
        {
            bool shop = section == "shop";
            foreach (var k in root.GetProperty(section).EnumerateArray())
            {
                string what = $"{section} {n++}";
                var party = Party(k);
                var log = k.GetProperty("log");
                var rounds = new Queue<Round>(Rounds(log, k.GetProperty("currentAfter").GetInt32()));
                var want = log.EnumerateArray().Select(e => e[0].GetString() switch
                {
                    "sub" => $"sub {e[1].GetString()} @{e[2].GetInt32()}",
                    "cure" => $"cure {e[1].GetInt32()} @{e[2].GetInt32()}",
                    "exitq" => $"exitq {e[2].GetInt32()}",
                    _ => null,
                }).OfType<string>().ToList();
                var pools = new Queue<JsonElement>(log.EnumerateArray().Where(e => e[0].GetString() == "pool"));
                var got = new List<string>();
                uint[] pool = k.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).ToArray(); // the loop clears it
                Round? round = null;
                Queue<int> exits = new();
                Queue<JsonElement> heal = new();
                bool off = false;

                int asked = 0;
                object? Ask(PlayerRequest r)
                {
                    if (++asked > 5000)
                        throw new InvalidOperationException($"{what}: the shell keeps asking ({r.GetType().Name})"); // a loop
                    switch (r)
                    {
                        case ChoiceRequest { Items: ["YES", "NO"] }:
                        {
                            if (exits.Count == 0)
                                throw new Stop();
                            int a = exits.Dequeue();
                            got.Add($"exitq {a}");
                            return a;
                        }
                        case ChoiceRequest c:
                            while (true)
                            {
                                if (round is { MemberAfter: >= 0 } last && last.MemberAfter != party.CurrentIndex)
                                {
                                    // the key that moved the member (the program's Home / End / letters): a click on it
                                    round = last with { MemberAfter = -1 };
                                    return TradeContext.MemberPick - last.MemberAfter;
                                }
                                if (rounds.Count == 0)
                                    throw new Stop();
                                round = rounds.Dequeue();
                                exits = new Queue<int>(round.Exits);
                                heal = new Queue<JsonElement>(round.Pages);
                                if (round.Word is not { } w)
                                    continue; // the key did nothing: no pass on the shell's line
                                int at = c.Items.ToList().IndexOf(w);
                                if (at < 0)
                                {
                                    off = true;
                                    throw new Stop();
                                }
                                if (w is "BUY" or "HEAL")
                                    got.Add($"sub {w} @{party.CurrentIndex}"); // the oracle's trap (BUY: no stock here)
                                return at;
                            }
                        case ListRequest l:
                        {
                            if (heal.Count == 0)
                                throw new Stop();
                            var p = heal.Dequeue();
                            pages++;
                            int key = p[7].GetInt32();
                            int row = p[8].ValueKind == JsonValueKind.Null ? -1 : p[8].GetInt32();
                            // a pick of a cure row; any other key, or PoR's tenth row LEAVE, leaves the list (its Exit)
                            return key is 'H' or 13 && row >= 0 && row < l.Rows.Count ? new ListAnswer(0, row) : new ListAnswer(1, 0);
                        }
                        default:
                            return null;
                    }
                }

                var t = new TradeContext
                {
                    Dialog = new Dialog(Ask, new TextWindow()),
                    Text = text,
                    Party = party,
                    Pool = pool,
                    Treasure = [],
                    Random = x => x - 1,
                    TempleNames = program.TempleNames(),
                    Memory = new EclMemory { GameSpeed = 0 },
                    SubRoutine = (word, row) =>
                    {
                        if (word == "CURE")
                        {
                            heals++;
                            got.Add($"cure {row} @{party.CurrentIndex}");
                            return;
                        }
                        got.Add($"sub {word} @{party.CurrentIndex}");
                        if (word is "POOL" or "TAKE" or "SHARE")
                        {
                            if (pools.Count == 0)
                                throw new Stop();
                            var v = pools.Dequeue()[1].EnumerateArray().Select(x => x.GetUInt32()).ToArray();
                            Array.Copy(v, pool, 7);
                        }
                    },
                };
                bool ended = false;
                try
                {
                    if (shop)
                        VenueScreens.Shop(t);
                    else
                        VenueScreens.Temple(t);
                    ended = true;
                }
                catch (Stop)
                {
                }
                if (off)
                {
                    offLine++;
                    continue;
                }
                compared++;
                if (!ended)
                    fails.Add($"{what}: the shell asked for more than the program did");
                int same = 0;
                while (same < want.Count && same < got.Count && want[same] == got[same])
                    same++;
                if (same != want.Count || same != got.Count)
                    fails.Add($"{what} at event {same}: shell [{string.Join(" ; ", got.Skip(same).Take(4))}] vs program [{string.Join(" ; ", want.Skip(same).Take(4))}]");
                if (party.CurrentIndex != k.GetProperty("currentAfter").GetInt32())
                    fails.Add($"{what}: current {party.CurrentIndex} vs {k.GetProperty("currentAfter")}");
                var pa = k.GetProperty("poolAfter").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
                if (!pa.SequenceEqual(pool))
                    fails.Add($"{what}: pool {string.Join(",", pool)} vs {string.Join(",", pa)}");
                if (k.GetProperty("mode").GetInt32() != 1 || k.GetProperty("b6dc0").GetInt32() != 0)
                    fails.Add($"{what}: the program's DS:49F3 / DS:6DC0 not 1 / 0");
            }
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences of {compared}:\n" + string.Join("\n", fails.Take(30)));
        Assert.True(compared >= 450 && heals >= 150, $"{n} cases, {compared} compared, {offLine} off the line, {heals} cures, {pages} heal-list pages");
    }

    [OracleFact]
    public void The_cure_anyway_question_matches_0x458A()
    {
        var (root, program, text) = Data.Value;
        var names = program.TempleNames()!.ToList();
        var fails = new List<string>();
        int n = 0, asked = 0;
        foreach (var k in root.GetProperty("cureAnyway").EnumerateArray())
        {
            string what = $"cure {n++}";
            int entry = k.GetProperty("entry").GetInt32();
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!));
            foreach (var eff in k.GetProperty("effects").EnumerateArray())
            {
                var r = new byte[EclCharacter.EffectRecordSize];
                Convert.FromHexString(eff.GetString()!).CopyTo(r, 0);
                c.Effects.Add(r);
            }
            var log = k.GetProperty("log").EnumerateArray().ToList();
            var party = new EclParty { CurrentIndex = 0 };
            party.Members.Add(c);
            var window = new TextWindow();
            var got = new List<string>();
            var answers = new Queue<int>(k.GetProperty("answers").EnumerateArray().Select(v => v.GetInt32()));
            object? Ask(PlayerRequest r)
            {
                if (r is not ChoiceRequest q)
                    return null;
                if (q.MenuPrompt is { } p && Norm(p) == Norm(text[Msg.CureAnyway]))
                {
                    // 0x458A: the member's name on row 18, the text from row 19 (START 0x16EC with row 0, no pause)
                    string name = new(Enumerable.Range(TextWindow.Left, 20).Select(col => window.Cell(TextWindow.Top + 1, col).Char).ToArray());
                    string said = new(Enumerable.Range(TextWindow.Left, 38).Select(col => window.Cell(TextWindow.Top + 2, col).Char).ToArray());
                    got.Add($"message {Norm(said)} {(Norm(name) == Norm(c.Name) ? 1 : 0)}");
                    got.Add($"yesno {Norm(p)} {(q.MenuColours is null ? "13,10,15" : "other")}");
                    bool yes = answers.Count > 0 && answers.Dequeue() == 'Y';
                    return yes ? 0 : 1;
                }
                got.Add("pay");
                return 1; // the price question: No
            }
            var t = new TradeContext
            {
                Dialog = new Dialog(Ask, window), Text = text, Party = party, Pool = new uint[7], Treasure = [],
                Random = x => x - 1, Memory = new EclMemory { GameSpeed = 0 },
            };
            VenueScreens.Heal(t, c, names, c.Name, entry);
            var want = new List<string>();
            foreach (var e in log)
                switch (e[0].GetString())
                {
                    case "message":
                        asked++;
                        want.Add($"message {Norm(e[1].GetString()!)} {e[4].GetInt32()}");
                        if (e[2].GetInt32() != 0 || e[3].GetInt32() != 0)
                            fails.Add($"{what}: START 0x16EC with row {e[2]} / pause {e[3]}");
                        break;
                    case "yesno":
                        want.Add($"yesno {Norm(e[1].GetString()!)} {string.Join(",", e[2].EnumerateArray().Select(v => v.GetInt32()))}");
                        break;
                    case "pay":
                        want.Add("pay");
                        break;
                }
            if (!want.SequenceEqual(got))
                fails.Add($"{what} (entry {entry}): Client [{string.Join(" ; ", got)}] vs program [{string.Join(" ; ", want)}]");
        }
        Assert.True(asked >= 150, $"{asked} cure-anyway questions in {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
    }

    [OracleFact]
    public void The_stock_prices_and_rows_match_0x6D04()
    {
        var (root, _, text) = Data.Value;
        var fails = new List<string>();
        int n = 0;
        foreach (var k in root.GetProperty("page").EnumerateArray())
        {
            string what = $"page {n++}";
            var stock = k.GetProperty("stock").EnumerateArray().Select(v => Convert.FromHexString(v.GetString()!)).ToList();
            var names = stock.Select(it => System.Text.Encoding.Latin1.GetString(it, 1, Math.Min((int)it[0], 41))).ToList();
            var t = new TradeContext
            {
                Dialog = new Dialog(_ => null, new TextWindow()), Text = text, Party = new EclParty(), Pool = new uint[7],
                Treasure = stock, Random = x => x - 1,
            };
            ShopRules.PriceStock(stock);
            var after = k.GetProperty("stockAfter").EnumerateArray().Select(v => Convert.FromHexString(v.GetString()!)).ToList();
            for (int i = 0; i < stock.Count; i++)
                if (stock[i][0x3A] != after[i][0x3A] || stock[i][0x3B] != after[i][0x3B])
                    fails.Add($"{what} item {i}: value {stock[i][0x3A] | stock[i][0x3B] << 8} vs {after[i][0x3A] | after[i][0x3B] << 8}");
            var rows = stock.Select((it, i) => VenueScreens.PriceRow(names[i], it)).ToList();
            // Backlog step 18b merge step 8: the page itself (window, title, position, words) is the shell's list page,
            // not compared; the prices and the row text are the program's.
            var list = k.GetProperty("log").EnumerateArray().First(e => e[0].GetString() == "list");
            var prow = list[1].EnumerateArray().Select(v => v.GetString()!).ToList();
            for (int i = 0; i < Math.Max(prow.Count, rows.Count); i++)
                if (i >= prow.Count || i >= rows.Count || prow[i] != rows[i])
                    fails.Add($"{what} row {i}: '{(i < rows.Count ? rows[i] : "")}' vs '{(i < prow.Count ? prow[i] : "")}'");
            if (k.GetProperty("names").GetInt32() != stock.Count)
                fails.Add($"{what}: {k.GetProperty("names")} names built again for {stock.Count} items");
        }
        Assert.True(n >= 200, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
    }

    [OracleFact]
    public void The_camp_cast_menu_matches_0x17CD2()
    {
        var (root, _, text) = Data.Value;
        var fails = new List<string>();
        int n = 0, casts = 0;
        foreach (var k in root.GetProperty("campCast").EnumerateArray())
        {
            string what = $"campCast {n++}";
            var log = k.GetProperty("log").EnumerateArray().ToList();
            var party = new EclParty { CurrentIndex = 0 };
            foreach (var m in k.GetProperty("members").EnumerateArray())
                party.Members.Add(new EclCharacter(Convert.FromHexString(m.GetProperty("record").GetString()!)));
            var window = new TextWindow();
            var got = new List<string>();
            var pageLog = new Queue<JsonElement>(log.Where(e => e[0].GetString() == "page"));
            string Row19() => Norm(new string(Enumerable.Range(TextWindow.Left, 38).Select(col => window.Cell(TextWindow.Top + 2, col).Char).ToArray()));
            object? Ask(PlayerRequest r)
            {
                // the no-spells message (START 0x16EC with row 10, pause 1): the text from row 19, then the pause
                if (r is DelayRequest && Row19() is { Length: > 0 } said)
                    got.Add("message " + said);
                return null;
            }
            var t = new TradeContext
            {
                Dialog = new Dialog(Ask, window), Text = text, Party = party, Pool = new uint[7], Treasure = [],
                Random = x => x - 1, Memory = new EclMemory { GameSpeed = 0 },
                ShowPageUnder = p => { },
            };
            var basis = CampScreenTests.Camp(t);
            bool check = log[0][2].GetInt32() != 0;
            var camp = new CampContext
            {
                Trade = t, State = basis.State, Spells = basis.Spells, Rest = basis.Rest, Memory = basis.Memory, Cast = basis.Cast,
                InterfaceRedraw = () => got.Add("redraw"),
                CastCheck = () =>
                {
                    got.Add($"check {(check ? 1 : 0)}");
                    return check;
                },
                CastPage = () =>
                {
                    var p = pageLog.Dequeue();
                    got.Add("page");
                    return (p[4].GetInt32(), p[5].GetInt32() != 0);
                },
                CastSpell = (who, spell) =>
                {
                    casts++;
                    got.Add($"cast {spell} {(who == party.Members[0] ? 1 : 0)}");
                },
            };
            camp.Cast!.Remembered = party.Members[0];
            camp.Memory.GameSpeed = 1;
            CampScreens.CastMenu(camp);
            var want = new List<string>();
            foreach (var e in log)
                switch (e[0].GetString())
                {
                    case "check":
                        want.Add($"check {e[2].GetInt32()}");
                        if (e[1].GetInt32() != 1)
                            fails.Add($"{what}: check argument {e[1]}");
                        break;
                    case "page":
                        want.Add("page");
                        if (e[1].GetInt32() != 0xFFFF || e[2].GetInt32() != 1 || e[3].GetInt32() != 0)
                            fails.Add($"{what}: page position {e[1]} / {e[2]} / {e[3]} (a fresh page every time: −1, kind 1)");
                        break;
                    case "cast":
                        want.Add($"cast {e[1].GetInt32()} 1");
                        if (e[2].GetInt32() != 0 || e[3].GetInt32() != 1)
                            fails.Add($"{what}: cast arguments {e[2]} / {e[3]}");
                        break;
                    case "redraw":
                        want.Add("redraw");
                        break;
                    case "message":
                        if (e[2].GetInt32() != 10 || e[3].GetInt32() != 1)
                            fails.Add($"{what}: message row {e[2]} / pause {e[3]}");
                        break;
                }
            if (log.FirstOrDefault(e => e[0].GetString() == "message") is { ValueKind: JsonValueKind.Array } msg)
                want.Add("message " + Norm(msg[1].GetString()!));
            // the frame and box (START 0x3F10 / 0x4047 around (1, 17)-(38, 22)) come before each cast
            for (int i = 0; i < log.Count; i++)
                if (log[i][0].GetString() == "cast" && (i < 2 || log[i - 2][0].GetString() != "frame" || log[i - 1][0].GetString() != "box"))
                    fails.Add($"{what}: no frame / box before the cast");
            if (!want.SequenceEqual(got))
                fails.Add($"{what}: Client [{string.Join(" ; ", got)}] vs program [{string.Join(" ; ", want)}]");
            if (camp.Cast.Remembered is not null || k.GetProperty("remembered")[0].GetInt32() != 0 || k.GetProperty("remembered")[1].GetInt32() != 0)
                fails.Add($"{what}: the remembered target (DS:6DB5) not cleared");
        }
        Assert.True(n >= 200 && casts >= 100, $"{n} cases, {casts} casts");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
    }
}
