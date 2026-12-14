using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's menu helpers against the program under unicorn (tools/scripts/pod_menu_helpers_oracle.py →
/// tests/fixtures-private/pod/program-v1.10/menu-helpers.json, 900 cases): the '~' line tpov_0055:0e45, the one-line
/// wait menu tpov_0055:0f49 and the vertical menu's call tpov_0055:1031 (<see cref="PodMenuHelpers"/>).
/// </summary>
public class PodMenuHelpersTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "menu-helpers.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/menu-helpers.json";
        }
    }

    private static List<JsonElement> Cases(string kind)
    {
        var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        return [.. doc.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == kind)];
    }

    private static string Hex(IEnumerable<byte> b) => Convert.ToHexString([.. b]).ToLowerInvariant();

    private static string Pstr(byte[] buf) => Hex(buf.Skip(1).Take(buf[0]));

    /// <summary>PoD tpov_0055:0e45: the line buffer (all 256 bytes), the hotkeys and the count are the program's.</summary>
    [OracleFact]
    public void Tilde_line_matches_tpov_0055_0e45()
    {
        var fails = new List<string>();
        var cases = Cases("tilde");
        foreach (var c in cases)
        {
            var buf = Convert.FromHexString(c.GetProperty("buffer").GetString()!);
            var (hot, count) = PodMenuHelpers.TildeLine(buf);
            var r = c.GetProperty("result");
            if (Hex(buf) != r.GetProperty("buffer").GetString() || Hex(hot) != r.GetProperty("hotkeys").GetString()
                || count != r.GetProperty("count").GetInt32())
                fails.Add($"{c.GetProperty("buffer").GetString()![..20]}: {Hex(hot)} {count}");
        }
        Assert.True(cases.Count >= 500, $"only {cases.Count}");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(10)));
    }

    /// <summary>
    /// PoD tpov_0055:0f49: the window's argument, each menu call's line, the member-key calls and the answer (or, when
    /// the case's answers run out, none) are the program's.
    /// </summary>
    [OracleFact]
    public void Wait_menu_matches_tpov_0055_0f49()
    {
        var fails = new List<string>();
        var cases = Cases("wait");
        int answered = 0;
        foreach (var c in cases)
        {
            var memory = new EclMemory(profile: EclProfiles.Pod110) { GameMode = (byte)c.GetProperty("mode").GetInt32() };
            memory.PodGlobals[0x21] = (byte)c.GetProperty("g21").GetInt32();
            var answers = new Queue<(byte, bool)>(c.GetProperty("answers").EnumerateArray()
                .Select(a => ((byte)a[0].GetInt32(), a[1].GetInt32() != 0)));
            var log = new List<string>();
            string prompt = c.GetProperty("prompt").GetString()![2..];
            prompt = prompt[..Math.Min(prompt.Length, 80)]; // the String[40] copy
            int arg = c.GetProperty("arg").GetInt32();
            var line = Convert.FromHexString(c.GetProperty("line").GetString()!);
            int? got = null;
            try
            {
                got = PodMenuHelpers.Wait(memory, line, c.GetProperty("escape").GetInt32() != 0,
                    l =>
                    {
                        log.Add($"tpov_0108:1009 {prompt} {Pstr(l)} 1 {arg}");
                        if (answers.Count == 0)
                            throw new InvalidOperationException("out of answers");
                        return answers.Dequeue();
                    },
                    w => log.Add($"tpov_0108:00cb {w & 0xFFFF}"),
                    s =>
                    {
                        log.Add("tpov_00ec:0987 0 current");
                        log.Add($"tpov_00aa:2f7b {s}");
                        log.Add("tpov_00ec:0987 1 current");
                    });
            }
            catch (InvalidOperationException)
            {
            }
            var r = c.GetProperty("result");
            var want = r.GetProperty("calls").EnumerateArray()
                .Select(x => string.Join(" ", x.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText())))
                .ToList();
            int? wantAnswer = r.GetProperty("answer").ValueKind == JsonValueKind.Null ? null : r.GetProperty("answer").GetInt32();
            if (wantAnswer is not null)
                answered++;
            if (got != wantAnswer || !log.SequenceEqual(want) || answers.Count != r.GetProperty("left").GetInt32())
                fails.Add($"{c.GetProperty("line").GetString()![..16]}: {got}/{wantAnswer}\n  {string.Join(" | ", log)}\n  {string.Join(" | ", want)}");
        }
        Assert.True(cases.Count >= 300 && answered >= 50, $"only {cases.Count} / {answered}");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(6)));
    }

    /// <summary>
    /// PoD tpov_0055:1031: the window tpov_0108:00cb(1), then the list tpov_0108:1d45 with the prompt (String[40]), the
    /// text DS:2B8D, the caller's words, 0 and its three var parameters in order; the line plays no part.
    /// </summary>
    [OracleFact]
    public void Vertical_call_matches_tpov_0055_1031()
    {
        var fails = new List<string>();
        var cases = Cases("vertical");
        foreach (var c in cases)
        {
            var calls = c.GetProperty("result").GetProperty("calls");
            var pb = Convert.FromHexString(c.GetProperty("prompt").GetString()!);
            string prompt = new([.. pb.Skip(1).Take(pb[0]).Select(b => (char)b)]);
            var (window, p, _, extra) = PodMenuHelpers.VerticalCall(prompt);
            var words = c.GetProperty("words").EnumerateArray().Select(w => w.GetInt32()).Append(extra).ToList();
            bool ok = calls.GetArrayLength() == 2
                && calls[0][0].GetString() == "tpov_0108:00cb" && calls[0][1].GetInt32() == window
                && calls[1][0].GetString() == "tpov_0108:1d45"
                && calls[1][1].GetString() == Hex(p.Select(ch => (byte)ch))
                && calls[1][2].GetString() == "53656c656374" // DS:2B8D's six letters
                && calls[1][3].EnumerateArray().Select(w => w.GetInt32()).SequenceEqual(words)
                && calls[1][4].EnumerateArray().Select(w => w.GetInt32()).SequenceEqual([0, 1, 2]);
            if (!ok)
                fails.Add(calls.GetRawText());
        }
        Assert.True(cases.Count >= 100, $"only {cases.Count}");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(6)));
    }

    /// <summary>s186 lane R2: HMENU tpov_0040:0fe1 joins '~' + choice + ' ' and puts the line through tpov_0055:0e45: each
    /// script choice one word, its first letter the hotkey; the menu widget then shows every word (before: "HEAL T").</summary>
    [Fact]
    public void Hmenu_choices_become_one_word_each()
    {
        string[] choices = ["HEAL", "TRAIN", "STORAGE", "REST", "MOVE ON"];
        var words = GoldBox.Data.Pod.PodGameHost.HmenuWords(choices);
        Assert.Equal(["Heal", "Train", "Storage", "Rest", "Move on"], words);
        var state = GoldBox.Core.Game.PodMenuState.StartUp();
        state.ShowFirst((byte)(words.Count - 1));
        var menu = new GoldBox.Core.Game.PodMenu(state, "", string.Join(' ', words), false);
        Assert.Equal(words.Count, menu.Count);
        Assert.Equal("Heal Train Storage Rest Move on".Length,
            menu.Draws.Count(d => d.Kind == "glyph"));
    }
}
