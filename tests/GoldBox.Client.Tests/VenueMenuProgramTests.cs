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

    /// <summary>The program's events of one loop case that the loop itself makes (inside a sub-routine: tagged, left out).</summary>
    private static List<string> ProgramEvents(JsonElement log)
    {
        var got = new List<string>();
        string? text = null;
        int colour = 0;
        foreach (var e in log.EnumerateArray())
        {
            string kind = e[0].GetString()!;
            if (kind.Contains(':') || kind is "appraiseMenu")
                continue;
            if (kind == "text")
            {
                text = (text is null ? "" : text + " ") + e[1].GetString();
                colour = e[3].GetInt32();
                continue;
            }
            if (text is not null)
            {
                got.Add($"text {Norm(text)} in {colour}");
                text = null;
            }
            got.Add(kind switch
            {
                "menu" => $"menu {Norm(e[1].GetString()!)} @{e[4].GetInt32()}",
                "sub" => $"sub {e[1].GetString()} @{e[2].GetInt32()}",
                "cure" => $"cure {e[1].GetInt32()} @{e[2].GetInt32()}",
                "pool" => "pool " + string.Join(",", e[1].EnumerateArray().Select(v => v.GetUInt32())),
                "exitq" => $"exitq {e[2].GetInt32()}",
                "page" => $"page [{string.Join("|", e[1].EnumerateArray().Select(v => Norm(v.GetString()!)))}] at {e[2].GetInt32()} '{Norm(e[3].GetString()!)}'",
                _ => kind,
            });
        }
        if (got.Count > 0 && got[0] == "redraw")
            got.RemoveAt(0); // the loop's entry redraw (START 0x3379 with DS:49F3 = 1): the Client's host draws the venue
        return got;
    }

    /// <summary>The Client's answer to the program's key at a bottom-line menu, as ExploreScreen maps a key (hotkeys,
    /// the member letters, the extended-key map; the arrows and Home / End keep their Client meaning), or null.</summary>
    private static int? MenuAnswer(ChoiceRequest c, int key, bool ext)
    {
        if (!ext)
        {
            for (int i = 0; i < c.Items.Count; i++)
                if (c.HotkeyOf(i) == (char)key)
                    return i;
            if (c.MemberLetters is { Length: 2 } ml)
                return (char)key == ml[0] ? ChoiceRequest.PreviousMember : (char)key == ml[1] ? ChoiceRequest.NextMember : null;
            return null;
        }
        return key switch
        {
            0x48 or 0x50 or 0x4B or 0x4D => null, // Up / Down / Left / Right: the Client's menu moves (none here)
            0x47 when c.PartySelect => ChoiceRequest.PreviousMember,
            0x4F when c.PartySelect => ChoiceRequest.NextMember,
            _ => c.ExtendedKeys?.Invoke((byte)key),
        };
    }

    private sealed class Stop : Exception;

    [OracleFact]
    public void The_temple_and_shop_loops_match_0x5280_and_0x7212_with_the_heal_list_0x4F4E()
    {
        var (root, program, text) = Data.Value;
        var fails = new List<string>();
        int n = 0, heals = 0, pages = 0;
        foreach (string section in new[] { "temple", "shop" })
        {
            bool shop = section == "shop";
            foreach (var k in root.GetProperty(section).EnumerateArray())
            {
                string what = $"{section} {n++}";
                var party = Party(k);
                var log = k.GetProperty("log");
                var want = ProgramEvents(log);
                var menus = new Queue<JsonElement>(log.EnumerateArray().Where(e => e[0].GetString() == "menu"));
                var exits = new Queue<JsonElement>(log.EnumerateArray().Where(e => e[0].GetString() == "exitq"));
                var pools = new Queue<JsonElement>(log.EnumerateArray().Where(e => e[0].GetString() == "pool"));
                var lists = new Queue<JsonElement>(log.EnumerateArray().Where(e => e[0].GetString() == "page"));
                var got = new List<string>();
                bool dropRedraw = false;
                uint[] pool = k.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).ToArray(); // the loop clears it
                TextWindow window = new();
                var caseFails = new List<string>();

                void Pass(string s) => got.Add(s);

                object? Ask(PlayerRequest r)
                {
                    switch (r)
                    {
                        case ChoiceRequest c when c.ExtendedKeysPickFirst:
                        {
                            // the exit question (0x8B57): the texts in the box before it
                            var rows = Enumerable.Range(TextWindow.Top, TextWindow.Bottom - TextWindow.Top + 1)
                                .Select(row => new string(Enumerable.Range(TextWindow.Left, TextWindow.Right - TextWindow.Left + 1)
                                    .Select(col => window.Cell(row, col).Char).ToArray()));
                            // the question's text runs on after the message: its colour is the last letter's
                            var last = Enumerable.Range(TextWindow.Top, TextWindow.Bottom - TextWindow.Top + 1)
                                .SelectMany(row => Enumerable.Range(TextWindow.Left, TextWindow.Right - TextWindow.Left + 1).Select(col => window.Cell(row, col)))
                                .LastOrDefault(cell => cell.Char is not (' ' or '\0'));
                            Pass($"text {Norm(string.Join(" ", rows))} in {last.Colour}");
                            if (exits.Count == 0)
                                throw new Stop();
                            int a = exits.Dequeue()[2].GetInt32();
                            Pass($"exitq {a}");
                            return a;
                        }
                        case ChoiceRequest c:
                            while (true)
                            {
                                if (menus.Count == 0)
                                    throw new Stop();
                                var m = menus.Dequeue();
                                Pass($"menu {Norm(string.Join(" ", c.Items))} @{party.CurrentIndex}");
                                int key = m[2].GetInt32();
                                bool ext = m[3].GetInt32() != 0;
                                if (MenuAnswer(c, key, ext) is { } ans)
                                {
                                    if (ans >= 0 && ans < c.Items.Count && c.Items[ans] == "HEAL")
                                    {
                                        Pass($"sub HEAL @{party.CurrentIndex}");
                                        dropRedraw = true;
                                    }
                                    return ans;
                                }
                                Pass("roster"); // a key the loop runs nothing for: the pass ends with the party list
                            }
                        case ListRequest l:
                        {
                            if (lists.Count == 0)
                                throw new Stop();
                            var p = lists.Dequeue();
                            pages++;
                            Pass($"page [{string.Join("|", l.Rows.Select(Norm))}] at {l.Selected} '{Norm(l.Spell?.Title ?? "")}'");
                            if (Norm(p[4].GetString()!) != string.Join(" ", l.Actions))
                                caseFails.Add($"{what}: list words {string.Join(" ", l.Actions)} vs '{p[4].GetString()}'");
                            int key = p[7].GetInt32();
                            int row = p[8].ValueKind == JsonValueKind.Null ? -1 : p[8].GetInt32();
                            return key is 'H' or 13 && row >= 0 ? new ListAnswer(0, row) : new ListAnswer(1, Math.Max(0, l.Selected));
                        }
                        default:
                            return null;
                    }
                }

                var t = new TradeContext
                {
                    Dialog = new Dialog(Ask, window),
                    Text = text,
                    Party = party,
                    Pool = pool,
                    Treasure = [],
                    Random = x => x - 1,
                    TempleNames = program.TempleNames(),
                    RosterDrawn = () =>
                    {
                        // a Yes to the exit question blanks the box (START 0x7E63 with 1, 17, 38, 22) before the pass's list
                        if (got.Count > 0 && got[^1] == "exitq 0" && Enumerable.Range(TextWindow.Top, TextWindow.Bottom - TextWindow.Top + 1)
                                .All(row => Enumerable.Range(TextWindow.Left, TextWindow.Right - TextWindow.Left + 1)
                                    .All(col => window.Cell(row, col).Char is ' ' or '\0')))
                            Pass("clear");
                        Pass("roster");
                    },
                    VenueRedrawn = () =>
                    {
                        if (dropRedraw)
                            dropRedraw = false; // View's and the heal list's own redraw (trapped / inside the routine)
                        else
                            Pass("redraw");
                    },
                    Memory = new EclMemory { GameSpeed = 0 },
                    SubRoutine = (word, row) =>
                    {
                        if (word == "CURE")
                        {
                            heals++;
                            Pass($"cure {row} @{party.CurrentIndex}");
                            return;
                        }
                        Pass($"sub {word} @{party.CurrentIndex}");
                        if (word == "VIEW")
                            dropRedraw = true;
                        if (word is "POOL" or "TAKE" or "SHARE")
                        {
                            if (pools.Count == 0)
                                throw new Stop();
                            var v = pools.Dequeue()[1].EnumerateArray().Select(x => x.GetUInt32()).ToArray();
                            Array.Copy(v, pool, 7);
                            Pass("pool " + string.Join(",", pool));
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
                fails.AddRange(caseFails);
                if (!ended)
                    fails.Add($"{what}: the Client asked for more than the program did");
                int same = 0;
                while (same < want.Count && same < got.Count && want[same] == got[same])
                    same++;
                if (same != want.Count || same != got.Count)
                    fails.Add($"{what} at event {same}: Client [{string.Join(" ; ", got.Skip(same).Take(4))}] vs program [{string.Join(" ; ", want.Skip(same).Take(4))}]");
                if (party.CurrentIndex != k.GetProperty("currentAfter").GetInt32())
                    fails.Add($"{what}: current {party.CurrentIndex} vs {k.GetProperty("currentAfter")}");
                var pa = k.GetProperty("poolAfter").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
                if (!pa.SequenceEqual(pool))
                    fails.Add($"{what}: pool {string.Join(",", pool)} vs {string.Join(",", pa)}");
                if (k.GetProperty("mode").GetInt32() != 1 || k.GetProperty("b6dc0").GetInt32() != 0)
                    fails.Add($"{what}: the program's DS:49F3 / DS:6DC0 not 1 / 0");
            }
        }
        Assert.True(n >= 800 && heals >= 50 && pages >= 100, $"{n} cases, {heals} heal-list entries, {pages} pages");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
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
    public void The_stock_page_matches_0x6D04()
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
            int position = k.GetProperty("position").GetInt32();
            var page = VenueScreens.ItemPage(t, text[Msg.ShopTitle], "BUY", rows, position);
            var log = k.GetProperty("log").EnumerateArray().ToList();
            var window = log.First(e => e[0].GetString() == "window");
            var list = log.First(e => e[0].GetString() == "list");
            if (Norm(window[1].GetString()!) != Norm(page.Spell!.Title) || !page.Spell.CentredTitle)
                fails.Add($"{what}: title '{page.Spell.Title}' vs '{window[1].GetString()}'");
            var wr = window[2].EnumerateArray().Select(v => v.GetInt32()).ToArray(); // colour, 0, bottom, right, top, left
            if (wr[0] != 15 || wr[2] != 22 || wr[3] != 38 || wr[4] != 1 || wr[5] != 1)
                fails.Add($"{what}: window {string.Join(",", wr)}");
            var prow = list[1].EnumerateArray().Select(v => v.GetString()!).ToList();
            for (int i = 0; i < Math.Max(prow.Count, rows.Count); i++)
                if (i >= prow.Count || i >= rows.Count || prow[i] != page.Rows[i])
                    fails.Add($"{what} row {i}: '{(i < page.Rows.Count ? page.Rows[i] : "")}' vs '{(i < prow.Count ? prow[i] : "")}'");
            if (list[2].GetInt32() != (page.Selected & 0xFFFF))
                fails.Add($"{what}: position {page.Selected} vs {list[2]}");
            if (Norm(list[3].GetString()!) != page.Actions[0] || Norm(list[4].GetString()!) != Norm(page.Spell.Prompt!))
                fails.Add($"{what}: word / prompt '{page.Actions[0]}' '{page.Spell.Prompt}' vs '{list[3]}' '{list[4]}'");
            var lw = list[5].EnumerateArray().Select(v => v.GetInt32()).ToArray(); // left, top, right, bottom
            if (lw[1] != page.FirstRow || lw[3] - lw[1] + 1 != VenueScreens.ItemPageRows || lw[0] != 1 || lw[2] != 38 || list[6].GetInt32() != 1)
                fails.Add($"{what}: list window {string.Join(",", lw)} flag {list[6]}");
            // what the page hands back: the key and the row's item (Buy then works on t.Treasure[row])
            if (k.GetProperty("item").GetInt32() != list[8].GetInt32() || k.GetProperty("key").GetInt32() != list[7].GetInt32()
                || k.GetProperty("positionAfter").GetInt32() != list[8].GetInt32())
                fails.Add($"{what}: item {k.GetProperty("item")} key {k.GetProperty("key")} vs row {list[8]} key {list[7]}");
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
