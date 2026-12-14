using System.Text.Json;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's spell menu <c>tpov_00bb:0123</c> (<see cref="PodSpellMenu"/>) against the program: the private fixture
/// <c>pod/program-v1.10/spell_menu.json</c> made by <c>tools/scripts/pod_spell_menu_oracle.py</c> (s185 lane B): the
/// list DS:832E, the tables DS:83BF / DS:844C, DS:AE88 and the index set by the case, the list window
/// <c>tpov_0108:1d45</c> answered from the case's script. Compared: AL, the index, DS:AAE5, DS:AB3A and every call
/// with its arguments.
/// </summary>
public sealed class PodSpellMenuProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "spell_menu.json");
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
                Skip = "needs the private fixture pod/program-v1.10/spell_menu.json";
        }
    }

    private sealed class Calls(JsonElement c) : IPodSpellMenuCalls
    {
        private readonly byte[] spells = Convert.FromHexString(c.GetProperty("spells").GetString()!);
        private readonly byte[] items = Convert.FromHexString(c.GetProperty("items").GetString()!);
        private readonly List<JsonElement> script = c.GetProperty("script").EnumerateArray().ToList();
        public readonly List<string> Log = [];
        public byte Lit { get; set; } = (byte)c.GetProperty("lit").GetInt32();
        public byte Ae88 { get; } = (byte)c.GetProperty("ae88").GetInt32();
        public IReadOnlyList<bool> Labels { get; } = c.GetProperty("labels").EnumerateArray().Select(x => x.GetInt32() != 0).ToList();
        public uint Ab3a { get; set; } = c.GetProperty("ab3a").GetUInt32();
        public byte Spell(int k) => spells[k];
        public uint Item(int k) => BitConverter.ToUInt32(items, 4 * k);
        public void ListInit(byte n) => Log.Add($"00cb {n}");
        public void Release() => Log.Add("2363");

        public byte List(string prompt, string words, byte left, byte top, byte right, byte bottom, bool exit, byte last,
            ref byte redraw, ref short index, ref int picked)
        {
            Log.Add($"1d45 '{prompt}' '{words}' {left} {top} {right} {bottom} 1 {(exit ? 1 : 0)} {last} {redraw} {index}");
            int[] ans = [0x1B, -1, index, redraw];
            if (script.Count > 0)
            {
                ans = script[0].EnumerateArray().Select(x => x.GetInt32()).ToArray();
                script.RemoveAt(0);
            }
            if (ans[1] != -2)
                picked = ans[1] >= 0 && ans[1] < Labels.Count ? ans[1] : -1;
            index = (short)ans[2];
            redraw = (byte)ans[3];
            return (byte)ans[0];
        }
    }

    /// <summary>PoD <c>tpov_00bb:0123</c>: every case equal to the program.</summary>
    [OracleFact]
    public void Spell_menu_matches_the_program()
    {
        var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0;
        var actions = new SortedSet<int>();
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var r = c.GetProperty("result");
            Assert.False(r.TryGetProperty("error", out var err), err.ToString());
            var k = new Calls(c);
            short index = (short)c.GetProperty("index").GetInt32();
            int action = c.GetProperty("action").GetInt32();
            byte al = PodSpellMenu.Run(k, action, ref index);
            n++;
            actions.Add(action);
            var want = r.GetProperty("log").EnumerateArray().Select(x => x.GetString()!).ToList();
            var diffs = new List<string>();
            if (al != r.GetProperty("al").GetInt32())
                diffs.Add($"AL {al} vs {r.GetProperty("al").GetInt32()}");
            if (index != r.GetProperty("index").GetInt32())
                diffs.Add($"index {index} vs {r.GetProperty("index").GetInt32()}");
            if (k.Lit != r.GetProperty("lit").GetInt32())
                diffs.Add($"AAE5 {k.Lit} vs {r.GetProperty("lit").GetInt32()}");
            if (k.Ab3a != r.GetProperty("ab3a").GetUInt32())
                diffs.Add($"AB3A {k.Ab3a:X8} vs {r.GetProperty("ab3a").GetUInt32():X8}");
            if (!k.Log.SequenceEqual(want))
                diffs.Add($"calls [{string.Join(", ", k.Log)}] vs [{string.Join(", ", want)}]");
            if (diffs.Count > 0)
                fails.Add($"case {n} action {action}: {string.Join("; ", diffs)}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 300, $"only {n} cases");
        Assert.Equal("0,1,2,3,4,5,6,7,255", string.Join(",", actions));
    }
}
