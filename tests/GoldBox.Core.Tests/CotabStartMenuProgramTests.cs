using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's start menu against the program itself: the private fixture <c>cotab/startmenu-oracle.json</c>
/// (<c>tools/scripts/cotab_startmenu_oracle.py</c>: <c>tpov_00a7:01cc</c> run under emulation on made-up parties, flags
/// and key sequences, every entry's routine trapped and logged). The loop below is the one the Client runs
/// (<c>PartyMenuFlow.RunCotab</c>) on <see cref="CotabStartMenu"/>'s rules: every menu call's enabled bytes, DS:5D0B
/// and current member, every entry routine called, and how the run ends must be the program's.
/// </summary>
public class CotabStartMenuProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "startmenu-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/startmenu-oracle.json";
        }
    }

    private static readonly Dictionary<char, CotabMenuEntry> ByKey = Enumerable.Range(0, CotabStartMenu.Count)
        .ToDictionary(i => CotabStartMenu.Hotkeys[i], i => (CotabMenuEntry)i);

    private static readonly Dictionary<CotabMenuEntry, string> Routine = new()
    {
        [CotabMenuEntry.Create] = "create", [CotabMenuEntry.Drop] = "drop", [CotabMenuEntry.Modify] = "modify",
        [CotabMenuEntry.Train] = "train", [CotabMenuEntry.HumanChange] = "human", [CotabMenuEntry.View] = "view",
        [CotabMenuEntry.Add] = "add", [CotabMenuEntry.Load] = "load",
    };

    /// <summary>The run as the Client's loop makes it: the events the oracle logs (menu states and entry calls).</summary>
    private static (List<string> Log, string Ended, int? ModeAfter) Replay(JsonElement k)
    {
        var members = k.GetProperty("members").EnumerateArray()
            .Select(m => new EclCharacter(Convert.FromHexString(m.GetString()!), 0x1A6)).ToList();
        var index = members.Select((m, i) => (m, i)).ToDictionary(x => x.m, x => x.i);
        var party = new EclParty();
        party.Members.AddRange(members);
        party.CurrentIndex = k.GetProperty("current").GetInt32();
        int hall = k.GetProperty("hall").GetInt32(), endGame = k.GetProperty("end_game").GetInt32();
        bool demo = k.GetProperty("demo").GetInt32() != 0;
        bool saved = k.GetProperty("saved").GetInt32() != 0;
        var enabled = k.GetProperty("initial_enabled").EnumerateArray().Select(e => e.GetInt32() != 0).ToArray();
        var answers = k.GetProperty("answers").EnumerateArray().Select(a => a.GetString()![0]).ToList();
        int a = 0;
        char YesNo() => answers[a++ % answers.Count];
        var log = new List<string>();
        bool redraw = true;
        foreach (var key in k.GetProperty("keys").EnumerateArray())
        {
            if (redraw)
                enabled = CotabStartMenu.Enabled(party.Current, hall != 0, enabled);
            log.Add(Menu(enabled, saved, party.Current is { } c ? index[c] : -1));
            int code = key[0].GetInt32();
            bool ext = key[1].GetInt32() != 0;
            if (ext)
            {
                // Home / End go to the selection (trapped in the oracle: the current member stays), others do nothing;
                // with the current member unchanged, H's state cannot change, so no redraw.
                if (code is 0x47 or 0x4F)
                    log.Add("select " + code);
                redraw = false;
                continue;
            }
            redraw = true;
            char ch = (char)code;
            if (CotabStartMenu.ClearsSaved(ch))
                saved = false;
            if (!ByKey.TryGetValue(ch, out var entry) || !enabled[(int)entry])
                continue;
            switch (entry)
            {
                case CotabMenuEntry.Remove when party.Current is { } cur:
                    if (CotabStartMenu.RemoveDrops(cur))
                        log.Add("call drop");
                    else
                    {
                        log.Add("call roster");
                        log.Add("call remove 1 0");
                        int i = party.CurrentIndex;
                        party.Members.RemoveAt(i);
                        party.CurrentIndex = party.Members.Count == 0 ? -1 : i > 0 ? i - 1 : 0;
                    }
                    break;
                case CotabMenuEntry.Remove:
                    break;
                case CotabMenuEntry.Save:
                    if (party.Members.Count > 0)
                    {
                        log.Add("call save");
                        saved = true;
                    }
                    break;
                case CotabMenuEntry.Begin:
                    if (CotabStartMenu.BeginAllowed(party.Members.Count, (ushort)endGame, demo))
                        return (log, "begin", k.GetProperty("mode").GetInt32());
                    break;
                case CotabMenuEntry.Exit:
                {
                    char q = YesNo();
                    log.Add("yesno " + q);
                    bool? unsaved = null;
                    if (q == 'Y' && CotabStartMenu.AsksQuitUnsaved(party.Members.Count, saved))
                    {
                        char u = YesNo();
                        log.Add("yesno " + u);
                        unsaved = u == 'Y';
                    }
                    switch (CotabStartMenu.Exit(q == 'Y', party.Members.Count, saved, unsaved))
                    {
                        case CotabExit.Quit:
                            return (log, "quit", null);
                        case CotabExit.SaveAndStay:
                            log.Add("call save");
                            saved = true;
                            break;
                    }
                    break;
                }
                default:
                    log.Add("call " + Routine[entry]);
                    break;
            }
        }
        if (redraw)
            enabled = CotabStartMenu.Enabled(party.Current, hall != 0, enabled);
        log.Add(Menu(enabled, saved, party.Current is { } last ? index[last] : -1));
        return (log, "keys", null);
    }

    private static string Menu(bool[] enabled, bool saved, int current) =>
        $"menu {string.Concat(enabled.Select(e => e ? '1' : '0'))} {(saved ? 1 : 0)} {current}";

    /// <summary>The oracle's log in the same words (drawing calls left out).</summary>
    private static List<string> Logged(JsonElement k)
    {
        var log = new List<string>();
        foreach (var e in k.GetProperty("log").EnumerateArray())
        {
            string kind = e[0].GetString()!;
            if (kind == "menu")
                log.Add(Menu([.. e[1].EnumerateArray().Select(x => x.GetInt32() != 0)], e[2].GetInt32() != 0, e[3].GetInt32()));
            else if (kind == "select")
                log.Add("select " + e[1].GetInt32());
            else if (kind == "yesno")
                log.Add("yesno " + e[1].GetString());
            else if (kind == "call" && e[1].GetString() is var name && name is not ("partylist" or "message"))
                log.Add(e.GetArrayLength() > 2 ? $"call {name} {e[2].GetInt32()} {e[3].GetInt32()}" : "call " + name);
        }
        return log;
    }

    [OracleFact]
    public void The_menu_offers_and_runs_what_the_program_does()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0;
        var ends = new Dictionary<string, int>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var (log, ended, mode) = Replay(k);
            var want = Logged(k);
            string end = k.GetProperty("ended").GetString()!;
            ends[end] = ends.GetValueOrDefault(end) + 1;
            if (!log.SequenceEqual(want) || ended != end
                || (end == "begin" && (mode != k.GetProperty("mode_after").GetInt32() || k.GetProperty("hall_after").GetInt32() != 0)))
                fails.Add($"case {n}: ended {ended}/{end}\n  ours:    {string.Join(" | ", log)}\n  program: {string.Join(" | ", want)}");
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(5)));
        Assert.True(n >= 600);
        Assert.All(new[] { "begin", "quit", "keys" }, e => Assert.True(ends.GetValueOrDefault(e) > 20, e));
    }
}
