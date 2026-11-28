using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The camp menu 0x196A0 against the program: the fixture <c>program-v1.3/camp_menu.json</c> (private, from
/// <c>tools/scripts/por_campmenu_oracle.py</c>) holds generated parties and key scripts run through the camp menu under
/// emulation with Save, View, Magic, Rest and Alter trapped and logged. <see cref="CampScreens.Camp"/> on the same party
/// and keys (each entry told by the request it raises and answered so it does nothing) must run the same entries, ask
/// the quit question after every Save, pick the same members with Home / End, leave on E with the remembered target
/// DS:6DB5 cleared, and quit when the program does.
/// </summary>
public class CampMenuProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "camp_menu.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/camp_menu.json";
        }
    }

    private sealed class Stop : Exception;

    private static string StateOf(EclParty p, List<EclCharacter> members) =>
        string.Join(",", p.Members.Select(m => members.IndexOf(m))) + "|" + (p.Current is { } c ? members.IndexOf(c) : -1);

    private static string StateOf(JsonElement s) =>
        string.Join(",", s.GetProperty("order").EnumerateArray().Select(x => x.GetInt32())) + "|"
        + (s.GetProperty("current").ValueKind == JsonValueKind.Null ? -1 : s.GetProperty("current").GetInt32());

    [OracleFact]
    public void The_camp_menu_0x196A0_runs_the_program_s_entries_for_each_key()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, calls = 0;
        var firsts = new Dictionary<string, string>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("kind").GetString() != "camp")
                continue;
            n++;
            var want = new List<string>();
            foreach (var x in k.GetProperty("log").EnumerateArray())
            {
                if (x.TryGetProperty("call", out var c))
                    want.Add("C:" + c.GetString() + "@" + StateOf(x.GetProperty("state")));
                else if (x.TryGetProperty("yesno", out var yn))
                    want.Add("Y:" + yn.GetString());
                else if (x.TryGetProperty("quit", out _))
                    want.Add("Q");
                else if (x.TryGetProperty("returned", out _))
                    want.Add("R@" + StateOf(x.GetProperty("state")));
            }

            var members = k.GetProperty("members").EnumerateArray().Select(h => new EclCharacter(Convert.FromHexString(h.GetString()!))).ToList();
            var keys = new Queue<(int Key, int Ext)>(k.GetProperty("keys").EnumerateArray().Select(a => (a[0].GetInt32(), a[1].GetInt32())));
            var answers = new Queue<int>(k.GetProperty("answers").EnumerateArray().Select(a => a.GetInt32()));
            int Pop() => answers.Count > 0 ? answers.Dequeue() : 0;
            var got = new List<string>();
            CampContext? camp = null;
            char? picked = null;
            string Here() => StateOf(camp!.Party, members);
            object? Ask(PlayerRequest r)
            {
                if (r is ChoiceRequest { Hotkeys: "SVMRAE" } menu)
                {
                    picked = null;
                    while (true)
                    {
                        if (keys.Count == 0)
                            throw new Stop();
                        var (key, ext) = keys.Dequeue();
                        if (ext != 0)
                            return key == 0x47 ? ChoiceRequest.PreviousMember : ChoiceRequest.NextMember;
                        if (key == 0)
                            return null; // Escape: the menu routine's 0 ends the loop (its set {0, E}); the Client's Exit
                        int i = menu.Hotkeys.IndexOf((char)key);
                        if (i < 0)
                            continue; // not an entry (space; Return lights the Client's word by design): the loop goes on
                        picked = (char)key;
                        string name = picked switch { 'S' => "save", 'V' => "view", 'M' => "magic", 'R' => "rest", 'A' => "alter", _ => "" };
                        if (name.Length > 0)
                            got.Add("C:" + name + "@" + Here());
                        return i;
                    }
                }
                // the entry's first request: what it is, to compare with the entry the key named
                if (picked is { } p)
                {
                    string kind = r is ChoiceRequest ch ? "choice " + ch.Hotkeys + " " + ch.MenuPrompt : r.GetType().Name;
                    if (firsts.TryGetValue(p.ToString(), out var seen) && seen != kind)
                        fails.Add($"case {n}: entry {p} raised {kind}, before {seen}");
                    firsts[p.ToString()] = kind;
                    picked = null;
                }
                switch (r)
                {
                    case ChoiceRequest c when c.Items.Count == 2 && c.Hotkeys is null or "YN":
                    {
                        bool yes = Pop() != 0;
                        got.Add(yes ? "Y:Y" : "Y:N");
                        return yes ? 0 : 1;
                    }
                    case ChoiceRequest c when c.Hotkeys is { } hk && hk.Contains('J'):
                        Pop(); // the program's save stub took its DS:557D value
                        return null;
                    case ChoiceRequest c:
                        return c.CancelIndex ?? c.Items.Count - 1;
                    case SheetRequest s:
                        return s.CancelAction;
                    default:
                        return null;
                }
            }
            var party = new EclParty();
            party.Members.AddRange(members);
            party.CurrentIndex = k.GetProperty("log")[0].GetProperty("state").GetProperty("current").GetInt32();
            var t = new TradeContext
            {
                Dialog = new Dialog(Ask, new TextWindow()),
                Text = new GameText(),
                Party = party,
                Pool = new uint[7],
                Treasure = [],
                Random = _ => 0,
            };
            var basis = CampScreenTests.Camp(t);
            camp = new CampContext
            {
                Trade = t, State = basis.State, Spells = basis.Spells, Rest = basis.Rest, Memory = basis.Memory, Cast = basis.Cast,
                Save = _ => null,
                Quit = () =>
                {
                    got.Add("Q");
                    throw new Stop();
                },
            };
            camp.Cast!.Remembered = members[0];
            bool ended = false;
            try
            {
                CampScreens.Camp(camp, null);
                ended = true;
                got.Add("R@" + Here());
            }
            catch (Stop)
            {
            }
            if (ended && camp.Cast.Remembered is not null)
                fails.Add($"case {n}: the remembered target stays after the camp");
            if (ended && k.GetProperty("target6DB5")[0].GetInt32() != 0)
                fails.Add($"case {n}: the program kept DS:6DB5");
            var a = string.Join(" / ", want);
            var b = string.Join(" / ", got);
            if (a != b)
                fails.Add($"case {n}: keys {string.Join(",", k.GetProperty("keys").EnumerateArray().Select(q => q[0].GetInt32()))}\n  program {a}\n  client  {b}");
            calls += want.Count(w => w.StartsWith("C:", StringComparison.Ordinal));
        }
        Assert.True(n >= 500 && calls > 700, $"{n} cases, {calls} entries");
        // each entry raised its own first request (the save's slot menu, View's page, the Magic, rest and Alter menus)
        Assert.Equal(5, firsts.Count);
        Assert.Equal(5, firsts.Values.Distinct().Count());
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(8)) + "\nfirst requests: "
            + string.Join("; ", firsts.Select(f => f.Key + " " + f.Value)));
    }

    /// <summary>
    /// Magic 0x18C22 (Cast 0x17CD2, Memorize 0x1813B, Scribe 0x1838C, Display 0x187ED, Rest 0x17FAB) and Alter 0x1948A
    /// (Order 0x18FB1, Drop 0x19116, Speed 0x192C8, the icon editor 0x1D1AC, the Pics loop on DS:49F5 / 49F6) against the
    /// program's runs in the same fixture: <see cref="CampScreens.Magic"/> and <see cref="CampScreens.Alter"/> on the same
    /// keys must run the same entries with the same member current, toggle the same picture flags and leave on the same
    /// key. Magic's entries are the ones <see cref="CampScreens.Magic"/> itself reports running
    /// (<see cref="CampContext.MagicEntry"/>), so Cast / Memorize / Scribe are told apart end to end (s68).
    /// </summary>
    [OracleFact]
    public void Magic_0x18C22_and_Alter_0x1948A_run_the_program_s_entries_for_each_key()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, calls = 0, toggles = 0;
        var firsts = new Dictionary<string, string>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string kind = k.GetProperty("kind").GetString()!;
            if (kind is not ("magic" or "alter"))
                continue;
            n++;
            var want = new List<string>();
            string? lastPics = null;
            foreach (var x in k.GetProperty("log").EnumerateArray())
            {
                if (x.TryGetProperty("call", out var c))
                    want.Add("C:" + c.GetString() + "@" + StateOf(x.GetProperty("state")));
                else if (x.TryGetProperty("menu", out _) && kind == "alter")
                {
                    var st = x.GetProperty("state");
                    string pics = "P:" + st.GetProperty("pics").GetInt32() + st.GetProperty("msgs").GetInt32();
                    if (pics != lastPics)
                        want.Add(pics);
                    lastPics = pics;
                }
                else if (x.TryGetProperty("returned", out _))
                    want.Add("R@" + StateOf(x.GetProperty("state")));
            }
            var members = k.GetProperty("members").EnumerateArray().Select(h => new EclCharacter(Convert.FromHexString(h.GetString()!))).ToList();
            var keys = new Queue<(int Key, int Ext)>(k.GetProperty("keys").EnumerateArray().Select(a => (a[0].GetInt32(), a[1].GetInt32())));
            var got = new List<string>();
            CampContext? camp = null;
            char? picked = null;
            string? lastGot = null;
            string Here() => StateOf(camp!.Party, members);
            string root = kind == "magic" ? "CMSDRE" : "ODSIPE";
            var names = kind == "magic"
                ? new Dictionary<char, string> { ['C'] = "cast", ['M'] = "memorize", ['S'] = "scribe", ['D'] = "display", ['R'] = "rest" }
                : new Dictionary<char, string> { ['O'] = "order", ['D'] = "drop", ['S'] = "speed", ['I'] = "icon" };
            object? Ask(PlayerRequest r)
            {
                bool rootMenu = r is ChoiceRequest { Hotkeys: { } h0 } && h0 == root;
                bool picsMenu = !rootMenu && picked == 'P' && r is ChoiceRequest { Hotkeys: { Length: 3 } h1 } && h1[2] == 'E';
                if (rootMenu || picsMenu)
                {
                    var menu = (ChoiceRequest)r;
                    if (kind == "alter")
                    {
                        string pics = "P:" + (CampSettings.Portraits(camp!.Memory) ? 1 : 0) + (CampSettings.MonsterPictures(camp.Memory) ? 1 : 0);
                        if (pics != lastGot)
                            got.Add(pics);
                        lastGot = pics;
                    }
                    if (rootMenu)
                        picked = null;
                    while (true)
                    {
                        if (keys.Count == 0)
                            throw new Stop();
                        var (key, ext) = keys.Dequeue();
                        if (ext != 0)
                        {
                            if (picsMenu)
                                continue; // the Pics line is read without the keypad flag: extended keys are ignored
                            return key == 0x47 ? ChoiceRequest.PreviousMember : ChoiceRequest.NextMember;
                        }
                        int i = menu.Hotkeys!.IndexOf((char)key);
                        if (i < 0)
                            continue; // not a hotkey of the line: the menu routine waits on
                        if (picsMenu && (char)key is 'M' or 'P')
                            toggles++;
                        if (rootMenu)
                        {
                            picked = (char)key;
                            // Magic's entries are logged by CampScreens.Magic itself (MagicEntry, s68: the dispatch
                            // end to end); Alter's by the key taken here.
                            if (kind == "alter" && names.TryGetValue((char)key, out var nm))
                                got.Add("C:" + nm + "@" + Here());
                        }
                        return i;
                    }
                }
                if (picked is { } p && p != 'P')
                {
                    string what = r is ChoiceRequest ch ? "choice " + ch.Hotkeys + " " + ch.MenuPrompt : r.GetType().Name;
                    // Cast, Memorize and Scribe open their spell list or refuse with a message (0x17B9D), by character
                    if (kind == "magic" && p is 'C' or 'M' or 'S' && r is DelayRequest or ListRequest)
                        what = "spell list or refusal " + p;
                    // Drop asks to remove the member, or with one member left whether to quit (0x19116)
                    if (kind == "alter" && p == 'D' && r is ChoiceRequest)
                        what = "drop's question";
                    string key2 = kind + p;
                    if (firsts.TryGetValue(key2, out var seen) && seen != what)
                        fails.Add($"case {n}: entry {p} raised {what}, before {seen}");
                    firsts[key2] = what;
                    picked = null;
                }
                return r switch
                {
                    ChoiceRequest c => c.CancelIndex ?? c.Items.Count - 1,
                    SheetRequest s => s.CancelAction,
                    _ => null,
                };
            }
            var party = new EclParty();
            party.Members.AddRange(members);
            party.CurrentIndex = k.GetProperty("log")[0].GetProperty("state").GetProperty("current").GetInt32();
            var t = new TradeContext
            {
                Dialog = new Dialog(Ask, new TextWindow()),
                Text = new GameText(),
                Party = party,
                Pool = new uint[7],
                Treasure = [],
                Random = _ => 0,
            };
            camp = CampScreenTests.Camp(t);
            if (kind == "magic")
                camp.MagicEntry = nm => got.Add("C:" + nm + "@" + Here());
            var st0 = k.GetProperty("log")[0].GetProperty("state");
            camp.Memory.Write(CampSettings.PicturesCell, (ushort)(st0.GetProperty("pics").GetInt32() | st0.GetProperty("msgs").GetInt32() << 1));
            try
            {
                if (kind == "magic")
                    CampScreens.Magic(camp);
                else
                    CampScreens.Alter(camp);
                got.Add("R@" + Here());
            }
            catch (Stop)
            {
            }
            var a = string.Join(" / ", want);
            var b = string.Join(" / ", got);
            if (a != b)
                fails.Add($"case {n} {kind}: keys {new string(k.GetProperty("keys").EnumerateArray().Select(q => (char)q[0].GetInt32()).ToArray())}\n  program {a}\n  client  {b}");
            calls += want.Count(w => w.StartsWith("C:", StringComparison.Ordinal));
        }
        Assert.True(n >= 600 && calls > 800 && toggles > 50, $"{n} cases, {calls} entries, {toggles} toggles");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(8)) + "\nfirst requests: "
            + string.Join("; ", firsts.Select(f => f.Key + " " + f.Value)));
        Assert.Equal(firsts.Count, firsts.Values.Distinct().Count());
    }

    /// <summary>
    /// Alter's entries run whole by the program (same fixture): Order 0x18FB1 (Select / Place, Home / End through 0x23819
    /// or the moves 0x18CDA / 0x18E32), Speed 0x192C8 (DS:49E2, Faster / Slower shown by the speed) and Drop 0x19116
    /// (the questions, 0x1CC10, the quit with one member). <see cref="CampScreens.Order"/>, <see cref="CampScreens.Speed"/>
    /// and <see cref="CampScreens.Drop"/> on the keys the menu routine returned in the program's run (the line's hotkeys)
    /// and the same yes/no answers must end with the same list, current member and speed, ask as often and quit alike.
    /// </summary>
    [OracleFact]
    public void Order_Speed_and_Drop_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, changed = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string kind = k.GetProperty("kind").GetString()!;
            if (kind is not ("order" or "speed" or "drop"))
                continue;
            n++;
            var log = k.GetProperty("log").EnumerateArray().ToList();
            var keys = new Queue<(int Key, int Ext)>(log.Where(x => x.TryGetProperty("key", out _))
                .Select(x => (x.GetProperty("key").GetInt32(), x.GetProperty("ext").GetInt32())));
            var answers = new Queue<int>(k.GetProperty("answers").EnumerateArray().Select(a => a.GetInt32()));
            var members = k.GetProperty("members").EnumerateArray().Select(h => new EclCharacter(Convert.FromHexString(h.GetString()!))).ToList();
            var start = log.First(x => x.TryGetProperty("state", out _)).GetProperty("state");
            int asked = 0;
            bool quit = false;
            object? Ask(PlayerRequest r)
            {
                switch (r)
                {
                    case ChoiceRequest c when c.Hotkeys is null or "YN":
                        asked++;
                        return answers.Count > 0 && answers.Dequeue() != 0 ? 0 : 1;
                    case ChoiceRequest c:
                    {
                        if (keys.Count == 0)
                            throw new Stop();
                        var (key, ext) = keys.Dequeue();
                        if (ext != 0 && kind == "speed")
                        {
                            // Up / Down as Slower / Faster (0x193xx: H / P with the extended byte); Home / End mean
                            // nothing there (the program reads them and loops on)
                            if (key is 0x48 && c.UpAnswer is { } up)
                                return up;
                            if (key is 0x50 && c.DownAnswer is { } down)
                                return down;
                            return Ask(r);
                        }
                        if (ext != 0)
                            return key == 0x47 ? ChoiceRequest.PreviousMember : ChoiceRequest.NextMember;
                        int i = c.Hotkeys!.IndexOf((char)key);
                        Assert.True(i >= 0, $"case {n}: {(char)key} not on the line {c.Hotkeys}");
                        return i;
                    }
                    default:
                        return null;
                }
            }
            var party = new EclParty();
            party.Members.AddRange(members);
            party.CurrentIndex = start.GetProperty("current").GetInt32();
            var t = new TradeContext
            {
                Dialog = new Dialog(Ask, new TextWindow()),
                Text = new GameText(),
                Party = party,
                Pool = new uint[7],
                Treasure = [],
                Random = _ => 0,
            };
            var basis = CampScreenTests.Camp(t);
            var camp = new CampContext
            {
                Trade = t, State = basis.State, Spells = basis.Spells, Rest = basis.Rest, Memory = basis.Memory, Cast = basis.Cast,
                Quit = () =>
                {
                    quit = true;
                    throw new Stop();
                },
            };
            camp.Memory.GameSpeed = (byte)start.GetProperty("speed").GetInt32();
            try
            {
                if (kind == "order")
                    CampScreens.Order(camp);
                else if (kind == "speed")
                    CampScreens.Speed(camp);
                else
                    CampScreens.Drop(camp);
            }
            catch (Stop)
            {
            }
            var end = k.GetProperty("end");
            int wantAsked = log.Count(x => x.TryGetProperty("yesno", out _));
            bool wantQuit = log.Any(x => x.TryGetProperty("quit", out _));
            // Drop's last member: the program takes it off the list (0x1CC10) and quits to DOS at once; nothing sees
            // the list after, so only the quit is compared there
            string exp = (wantQuit ? StateOf(party, members) : StateOf(end)) + " speed " + end.GetProperty("speed").GetInt32() + " asked " + wantAsked + " quit " + wantQuit;
            string got = StateOf(party, members) + " speed " + camp.Memory.GameSpeed + " asked " + asked + " quit " + quit;
            if (exp != got)
                fails.Add($"case {n} {kind}: program {exp}, client {got}");
            if (StateOf(end) != StateOf(start) || end.GetProperty("speed").GetInt32() != start.GetProperty("speed").GetInt32())
                changed++;
        }
        Assert.True(n >= 600 && changed > 250, $"{n} cases, {changed} changed");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(10)));
    }
}
