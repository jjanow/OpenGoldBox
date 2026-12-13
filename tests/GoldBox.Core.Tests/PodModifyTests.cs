using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's Modify <c>tpov_0075:2668</c> (with the fewest / most hit points <c>tpov_0075:441e</c> / <c>tpov_00aa:3975</c>,
/// the Constitution routines <c>tpov_0075:439f</c> / <c>tpov_00ec:3d89</c> and the magic-user's spells
/// <c>tpov_0075:24e6</c> / <c>:21ee</c>) against the program itself: the private fixture <c>pod/program-v1.10/modify.json</c>
/// (<c>tools/scripts/pod_modify_oracle.py</c>, docs/re/pod-start-menu.md section 4) holds made-up characters and input
/// sequences. <see cref="PodModify"/> must make the same calls and leave the same record.
/// </summary>
public class PodModifyTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "modify.json");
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
                Skip = "needs the private fixture pod/program-v1.10/modify.json";
        }
    }

    private sealed class Calls(List<string> log) : IPodModifyCalls
    {
        public void Page() => log.Add("page");
        public void Draw(int field, bool lit) => log.Add($"draw {field} {(lit ? 1 : 0)}");
        public void Recalc(EclCharacter c) => log.Add("recalc");
        public void PagePart() => log.Add("page 0791");
        public void Kept(EclCharacter c) => log.Add("kept");
    }

    /// <summary>PoD tpov_0075:2668 driven input by input, equal to the program on every case.</summary>
    [OracleFact]
    public void Modify_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        var ds = Convert.FromHexString(root.GetProperty("ds").GetString()!);
        var fails = new List<string>();
        int n = 0, kept = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var o = k.GetProperty("out");
            Assert.False(o.TryGetProperty("error", out _), $"case {n} stopped");
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), 0x1FE);
            var inputs = k.GetProperty("inputs").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var log = new List<string>();
            int used = 0;
            int? lastKey = null;
            int? Next() => used < inputs.Count ? inputs[used++] : (used++ < 0 ? 0 : null);
            int ReadKey()
            {
                log.Add("key");
                int v = Next() ?? (lastKey == 0 ? 0x50 : 0);
                lastKey = v;
                return v & 0xFF; // ReadKey's AL
            }
            PodModify? m = null;
            log.Add("gate");
            if (k.GetProperty("gate").GetInt32() != 0)
            {
                if (!PodModify.Allowed(c.Record))
                    log.Add($"say 14 0 {System.Text.Encoding.Latin1.GetString(c.Record, 1, c.Record[0])} can't be modified.");
                else
                {
                    m = new PodModify(c, ds, new Calls(log)) { Mouse = k.GetProperty("mouse").GetInt32() != 0, FaithfulConDivision = true };
                    for (int guard = 0; !m.Done && guard < 500; guard++)
                    {
                        if (m.Field == PodModify.NameField)
                        {
                            var (key, ext) = m.NameKey(ReadKey(), ReadKey);
                            m.TypeKey(key, ext);
                        }
                        else
                        {
                            log.Add("window 3");
                            log.Add("menu");
                            int v = Next() ?? 3;
                            if (v >= 0x200)
                            {
                                m.ClickedField = (byte)(v - 0x200);
                                v = 0x147;
                            }
                            m.Menu(v & 0xFF, v >= 0x100);
                        }
                    }
                }
            }
            if (m?.WasKept == true)
                kept++;
            string what = $"case {n}";
            var want = o.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray().Select(x =>
                x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()))).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"{what}: log\n  want {string.Join("; ", want)}\n  got  {string.Join("; ", log)}");
            var rec = Convert.FromHexString(o.GetProperty("record").GetString()!);
            var at = Enumerable.Range(0, rec.Length).Where(i => rec[i] != c.Record[i]).ToList();
            if (at.Count > 0)
                fails.Add($"{what}: record at {string.Join(",", at.Select(i => $"{i:X}:{rec[i]:X2}/{c.Record[i]:X2}"))}");
        }
        Assert.True(n >= 900 && kept > 200, $"{n} cases, {kept} kept");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(5)));
    }

    private sealed class NoCalls : IPodModifyCalls
    {
        public void Page() { }
        public void Draw(int field, bool lit) { }
        public void Recalc(EclCharacter c) { }
        public void PagePart() { }
        public void Kept(EclCharacter c) { }
    }

    /// <summary>PoD tpov_0075:2668's Keep divides the summed Constitution adjustment unsigned: a cleric / magic-user
    /// 3 / 3 with Con 3 (−2 a level) gets rolled HP 0xB2 − 0xF4 / 2 = 0xB2 − 122 instead of 0xB2 + 6; fixed (signed).</summary>
    [OracleFact]
    public void Keep_divides_a_negative_constitution_sum_signed()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var ds = Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!);
        byte Rolled(bool faithful)
        {
            var c = new EclCharacter(new byte[0x1FE], 0x1FE);
            var r = c.Record;
            r[0x19] = 3;
            r[0x151] = 3;
            r[0x156] = 3;
            r[0xB2] = 20;
            var m = new PodModify(c, ds, new NoCalls()) { FaithfulConDivision = faithful };
            m.Menu(PodModify.Keep, false);
            Assert.True(m.WasKept);
            return r[0x17C];
        }
        Assert.Equal(unchecked((byte)(20 - 0xF4 / 2)), Rolled(true));
        Assert.Equal(26, Rolled(false)); // 20 − (−12 / 2)
    }
}
