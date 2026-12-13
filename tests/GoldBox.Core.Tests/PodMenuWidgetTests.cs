using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's menu widgets against the program itself: the private fixture <c>pod/program-v1.10/menu_widgets.json</c>
/// (<c>tools/scripts/pod_menu_widgets_oracle.py</c>, docs/re/pod-start-menu.md section 9). The horizontal menu PoD
/// <c>tpov_0108:1009</c> (with its nested <c>:0e07</c>, <c>:0135</c>, <c>:025a</c>, <c>:043c</c>, <c>:0d0f</c>,
/// <c>:0d42</c>, <c>:0d75</c>, <c>:0f5d</c>), the yes / no PoD <c>tpov_0108:2254</c> and the vertical list PoD
/// <c>tpov_0108:1d45</c> (with <c>:0000</c>, <c>:0067</c>, <c>:1693</c>, <c>:1726</c>, <c>:189b</c>, <c>:18e7</c>,
/// <c>:192d</c>, <c>:19cb</c>, <c>:1ac4</c>, <c>:1be8</c>, <c>:1c80</c>, <c>:1cfe</c>) must draw the same glyphs,
/// strings and clears in the same order and leave the same answer, DS:AAE5, DS:AAE6, DS:AAE3, DS:AB06 / AB07 and word
/// table (and for the list the index and the picked node).
/// </summary>
public class PodMenuWidgetTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "menu_widgets.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/menu_widgets.json";
        }
    }

    private static string Log(PodDraw d) => d.Kind switch
    {
        "text" => "s," + string.Join(",", d.Args) + "," + d.Text,
        "glyph" => "g," + string.Join(",", d.Args),
        "frame" => "f," + string.Join(",", d.Args),
        _ => "c," + string.Join(",", d.Args),
    };

    private static string Log(JsonElement row)
    {
        var parts = row.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString()! : x.GetInt32().ToString());
        return string.Join(",", parts);
    }

    private static PodMenuState State(JsonElement c)
    {
        var s = PodMenuState.StartUp();
        s.Lit = (byte)c.GetProperty("lit").GetInt32();
        s.Top = c.TryGetProperty("top", out var t) ? t.GetInt32() : 0;
        Convert.FromHexString(c.GetProperty("table").GetString()!).CopyTo(s.Table, 0);
        if (c.TryGetProperty("timeout", out var to))
        {
            s.TimeOut = to[0].GetInt32();
            s.TimeOutAnswer = (byte)to[1].GetInt32();
        }
        return s;
    }

    /// <summary>Feeds ReadKey's bytes (0 then the scan code for an extended key) while the widget reads.</summary>
    private static void Feed(int[] keys, Func<bool> done, Action<byte, byte> key)
    {
        for (int i = 0; i < keys.Length && !done(); i++)
        {
            if (keys[i] == 0)
            {
                key(0, (byte)keys[i + 1]);
                i++;
            }
            else
                key((byte)keys[i], 0);
        }
    }

    /// <summary>The wait loop with the picture's frames, on the oracle's clock (GetTime steps 7: six calls before the
    /// loop, the turn time from the fifth; each pass one call when ticking and one more after a turn).</summary>
    private static void Frames(PodMenu m, JsonElement fr, int wait)
    {
        var delays = fr.GetProperty("delays").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
        var f = new PodMenuFrames(delays, (byte)fr.GetProperty("loop").GetInt32(), (byte)fr.GetProperty("last").GetInt32(),
            (byte)fr.GetProperty("frame").GetInt32(), true, fr.GetProperty("aa15").GetInt32() != 0, m.Draws);
        long clock = 1000 + 6 * 7, start = 1000 + 5 * 7;
        for (int pass = 0; pass <= wait; pass++)
        {
            if (!f.Ticking)
                continue;
            clock += 7;
            if (f.Delay <= clock - start)
            {
                f.Step();
                clock += 7;
                start = clock;
            }
        }
    }

    [OracleFact]
    public void Menu_widgets_match_the_program_tpov_0108_1009_2254_1d45_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0, bad = 0, nil = 0;
        var kinds = new Dictionary<string, int>();
        string? first = null;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var o = c.GetProperty("out");
            if (o.TryGetProperty("error", out _))
                continue;
            n++;
            string kind = c.GetProperty("kind").GetString()!;
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
            var s = State(c);
            var keys = c.GetProperty("keys").EnumerateArray().Select(k => k.GetInt32()).ToArray();
            List<PodDraw> draws;
            byte? answer;
            var extra = new List<string>();
            if (kind == "menu")
            {
                var m = new PodMenu(s, c.GetProperty("prompt").GetString()!, c.GetProperty("words").GetString()!,
                    c.GetProperty("keypad").GetInt32() != 0);
                if (c.TryGetProperty("frames", out var fr))
                    Frames(m, fr, c.GetProperty("wait").GetInt32());
                Feed(keys, () => m.Done, m.Key);
                if (!m.Done && s.TimeOut > 0)
                    m.TimeOutAnswer();
                draws = m.Draws;
                answer = m.Answer;
            }
            else if (kind == "yesno")
            {
                var y = new PodYesNo(s, c.GetProperty("prompt").GetString()!, (byte)c.GetProperty("sel").GetInt32());
                Feed(keys, () => y.Answer is not null, y.Key);
                draws = y.Draws;
                answer = y.Answer;
            }
            else
            {
                var nodes = c.GetProperty("nodes").EnumerateArray()
                    .Select(x => new PodListEntry(x[0].GetString()!, x[1].GetInt32() != 0)).ToList();
                var r = c.GetProperty("rect").EnumerateArray().Select(x => x.GetInt32()).ToArray();
                var l = new PodListWindow(s, c.GetProperty("prompt").GetString()!, c.GetProperty("words").GetString()!,
                    r[0], r[1], r[2], r[3], nodes, c.GetProperty("exit").GetInt32() != 0,
                    (byte)c.GetProperty("last").GetInt32(), c.GetProperty("index").GetInt32(),
                    c.GetProperty("redraw").GetInt32() != 0);
                Feed(keys, () => l.Answer is not null, l.Key);
                if (l.NilRow)
                {
                    nil++;
                    continue;
                }
                draws = l.Draws;
                answer = l.Answer;
                extra.Add($"index {l.Index & 0xFFFF}/{o.GetProperty("index").GetInt32()}");
                extra.Add($"node {(l.Result ?? -1)}/{o.GetProperty("node").GetInt32()}");
                extra.Add($"redraw {(l.Redraw ? 1 : 0)}/{o.GetProperty("redraw").GetInt32()}");
            }
            var want = o.GetProperty("log").EnumerateArray().Select(Log).ToList();
            var got = draws.Select(Log).ToList();
            var diffs = new List<string>(extra.Where(e => e.Split(' ')[1].Split('/') is var p && p[0] != p[1]));
            if (!want.SequenceEqual(got))
            {
                int i = 0;
                while (i < want.Count && i < got.Count && want[i] == got[i])
                    i++;
                diffs.Add($"draw {i}: want {(i < want.Count ? want[i] : "-")} got {(i < got.Count ? got[i] : "-")}");
            }
            void Eq(string what, int w, int g)
            {
                if (w != g)
                    diffs.Add($"{what} {g} want {w}");
            }
            Eq("answer", o.GetProperty("ax").GetInt32(), answer ?? -1);
            Eq("AAE5", o.GetProperty("lit").GetInt32(), s.Lit);
            Eq("AAE6", o.GetProperty("ext").GetInt32(), s.Extended ? 1 : 0);
            Eq("AAE3", o.GetProperty("top").GetInt32(), s.Top & 0xFFFF);
            Eq("AB06", o.GetProperty("ab06").GetInt32(), kind == "list" ? s.ColumnFirst : o.GetProperty("ab06").GetInt32());
            Eq("AB07", o.GetProperty("ab07").GetInt32(), kind == "list" ? s.ColumnLast : o.GetProperty("ab07").GetInt32());
            if (o.GetProperty("table").GetString() != Convert.ToHexString(s.Table).ToLowerInvariant())
                diffs.Add("table " + Convert.ToHexString(s.Table) + " want " + o.GetProperty("table").GetString());
            if (diffs.Count > 0)
            {
                bad++;
                first ??= $"case {n} ({kind}): " + string.Join("; ", diffs);
            }
        }
        Assert.True(bad == 0, $"{bad} of {n} differ; first: {first}");
        Assert.True(kinds.GetValueOrDefault("menu") >= 350 && kinds.GetValueOrDefault("yesno") >= 250
            && kinds.GetValueOrDefault("list") - nil >= 200, $"cases {string.Join(", ", kinds)}, nil rows {nil}");
    }

    [Fact]
    public void Shown_words_and_entries_from_the_word_table_tpov_0108_0e07_0135_PoD()
    {
        var s = PodMenuState.StartUp();
        Assert.Equal((1, 1, 10, 13, 15), (s.Lit, s.Top, s.Words, s.Prompt, s.Bright)); // PoD tpov_0079:01d1's values
        s.ShowFirst(1); // tpov_0108:00cb(1): words 0 and 1 (n included)
        Assert.Equal([0, 0xFF, 1, 0xFF, 0xFF], s.Table[..5].Select(b => (int)b));
        var m = new PodMenu(s, "Pools: ", "Pools Secret Exit", false);
        Assert.Equal("Pools Secret", System.Text.Encoding.Latin1.GetString(m.Shown, 1, m.Shown[0]));
        Assert.Equal(2, m.Count);
        Assert.Equal((1, 5), m.Entry(1));
        Assert.Equal((7, 12), m.Entry(2));
        Assert.Equal((byte)'P', s.Table[1]);
        Assert.Equal((byte)'S', s.Table[3]);
        m.Key((byte)'s');
        Assert.Equal((byte)1, m.Answer); // the word index, not the hotkey
        Assert.Equal(2, s.Lit);
    }

    [Fact]
    public void Two_row_menu_and_keys_tpov_0108_1009_PoD()
    {
        var s = PodMenuState.StartUp();
        s.ShowFirst(5);
        var m = new PodMenu(s, "", "Rest Encamp Fix@View Magic Exit", true);
        Assert.True(m.TwoRows);
        Assert.Equal((byte)0x17, m.Row);
        Assert.Equal(3, m.PerRow);
        var screen = new PodScreen();
        screen.Apply(m.Draws);
        Assert.StartsWith("REST ENCAMP FIX", screen.Row(0x17));
        Assert.StartsWith("VIEW MAGIC EXIT", screen.Row(0x18));
        Assert.Equal(new PodCell((byte)'R' % 64, 0, 15), screen[0, 0x17]); // the lit word: ink 0 on 15
        Assert.Equal(new PodCell((byte)'V' % 64, 15, 0), screen[0, 0x18]); // a hotkey: ink 15
        Assert.Equal(new PodCell((byte)'I' % 64, 10, 0), screen[1, 0x18]); // the rest: ink 10
        m.Key(0, 0x50); // Down: the other row, the menu reads on
        Assert.False(m.Done);
        Assert.Equal(4, s.Lit);
        m.Key((byte)'6'); // '6' moves right, then answers as the extended Right (the keypad flag)
        Assert.Equal(5, s.Lit);
        Assert.True(s.Extended);
        Assert.Equal((byte)0x4D, m.Answer);
    }
}
