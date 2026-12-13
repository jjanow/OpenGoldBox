using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's icon editor <c>tpov_0075:3d36</c> (with <c>tpov_0075:39a6</c> and the recolour <c>tpov_0075:3b04</c>)
/// against the program itself: the private fixture <c>pod/program-v1.10/icon.json</c>
/// (<c>tools/scripts/pod_icon_oracle.py</c>, docs/re/pod-start-menu.md section 3). <see cref="PodIconEditor"/> must make
/// the same icon builds, window switches, menus and recolour maps in the same order and leave the same icon bytes.
/// </summary>
public class PodIconEditorTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "icon.json");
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
                Skip = "needs the private fixture pod/program-v1.10/icon.json";
        }
    }

    private static readonly int[] Kinds = [0x54, 4, 2, 7, 3, 3]; // DS:09B7
    private static readonly int[] Words = [0, 5, 3, 8, 4, 4];
    private static readonly int[] Exits = [0, 4, 2, 7, 3, 3];

    [OracleFact]
    public void Icon_editor_matches_the_program_tpov_0075_3d36_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var ds = new byte[0x8000];
        var t = doc.RootElement.GetProperty("ds6ddd").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
        t.CopyTo(ds, 0x6DDD);
        int n = 0, bad = 0;
        string? first = null;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rec = new byte[0x1FE];
            Convert.FromHexString(c.GetProperty("icon").GetString()!).CopyTo(rec, 0x19A);
            var ch = new EclCharacter(rec, 0x1FE);
            var ed = new PodIconEditor(ch);
            var log = new List<string>();
            ed.Built += () => log.Add("build,0");
            ed.Switched += m => log.Add("window," + Kinds[(int)m]);
            var answers = c.GetProperty("answers").EnumerateArray().Select(a => (a[0].GetInt32(), a[1].GetInt32() != 0))
                .ToList();
            var ok = c.GetProperty("ok").EnumerateArray().Select(a => a.GetInt32() != 0).ToList();
            int used = 0, asked = 0;
            void Map()
            {
                var m = "map," + string.Join(",", PodIconEditor.ColourMap(ch.Record, ds));
                log.Add(m);
                log.Add(m);
            }
            bool finished = false;
            while (!finished && used < 400)
            {
                ed.Restart();
                Map();
                log.Add("preview,1,2");
                while (true)
                {
                    log.Add("preview,1,4");
                    int st = (int)ed.State;
                    log.Add("menu," + st);
                    var (a, ext) = used < answers.Count ? answers[used] : (Exits[st], false);
                    used++;
                    if (!ext)
                        a %= Words[st];
                    bool done = ed.Key(a, ext);
                    Map();
                    if (done)
                        break;
                }
                Map();
                log.Add("ask,7502");
                finished = asked >= ok.Count || ok[asked];
                asked++;
            }
            var want = c.GetProperty("out").GetProperty("log").EnumerateArray()
                .Select(l => string.Join(",", l.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Array
                    ? string.Join(",", x.EnumerateArray().Select(y => y.ToString())) : x.ToString()))).ToList();
            string got = Convert.ToHexString(ch.Record, 0x19A, 10).ToLowerInvariant();
            if (!want.SequenceEqual(log) || got != c.GetProperty("out").GetProperty("icon").GetString())
            {
                bad++;
                int d = 0;
                while (d < Math.Min(want.Count, log.Count) && want[d] == log[d])
                    d++;
                first ??= $"case {n} at {d}: want [{string.Join("; ", want.Skip(Math.Max(0, d - 3)).Take(8))}] " +
                          $"got [{string.Join("; ", log.Skip(Math.Max(0, d - 3)).Take(8))}] icon {got}";
            }
        }
        Assert.True(n >= 600, $"{n} cases");
        Assert.True(bad == 0, $"{bad} of {n} differ; {first}");
    }
}
