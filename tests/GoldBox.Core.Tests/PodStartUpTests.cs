using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's game start-up <c>tpov_0079:01d1</c> against the program itself: the private fixture
/// <c>pod/program-v1.10/startup_routine.json</c> (<c>tools/scripts/pod_startup_routine_oracle.py</c>, docs/re/pod-start-menu.md section
/// 10), four runs (video modes 0, 1, 2; mouse and joystick on once). <see cref="PodStartUp"/> must leave the same DS
/// bytes (GetMem's pointers aside), the same global area start and make the same calls in the same order.
/// </summary>
public class PodStartUpTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "startup_routine.json");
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
                Skip = "needs the private fixture pod/program-v1.10/startup_routine.json";
        }
    }

    private static readonly int[] Pointers = [0x87F8, 0x87FC, 0x9D86, 0xA9E6, 0xA9EA, 0x92C2, 0x92C6, 0x9CFF, 0xFB62];

    [OracleFact]
    public void Start_up_matches_the_program_tpov_0079_01d1_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int runs = 0;
        foreach (var r in doc.RootElement.GetProperty("runs").EnumerateArray())
        {
            runs++;
            int bss = r.GetProperty("bss").GetInt32();
            var ds = new byte[0x10000];
            Array.Fill(ds, (byte)0xA5, bss, 0x10000 - bss);
            var pal = r.GetProperty("pal").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            pal.CopyTo(ds, 0x9D6);
            ds[0x8834] = (byte)r.GetProperty("mode").GetInt32();
            ds[0xC5C4] = ds[0xC60C] = (byte)r.GetProperty("mouse").GetInt32();
            var before = (byte[])ds.Clone();
            var global = new byte[0x400];
            var calls = new List<string>();
            PodStartUp.Run(ds, global, c =>
            {
                calls.Add(c);
                return 0;
            }, size =>
            {
                calls.Add("root:848f," + size);
                return 0;
            });
            var skip = Pointers.SelectMany(p => Enumerable.Range(p, 4)).ToHashSet();
            var want = r.GetProperty("ds").EnumerateArray().Where(x => !skip.Contains(x[0].GetInt32()))
                .ToDictionary(x => x[0].GetInt32(), x => x[2].GetInt32());
            var got = Enumerable.Range(0, 0x10000).Where(k => !skip.Contains(k) && ds[k] != before[k])
                .ToDictionary(k => k, k => (int)ds[k]);
            foreach (var (k, v) in want)
                Assert.True(ds[k] == v, $"run {runs}: DS:{k:X4} {ds[k]:X2} want {v:X2}");
            foreach (var (k, v) in got)
                Assert.True(want.ContainsKey(k), $"run {runs}: DS:{k:X4} written {v:X2}, the program did not change it");
            var g = r.GetProperty("global").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            Assert.Equal(g, global[..0x40]);
            Assert.Equal(0x20, r.GetProperty("bios417").GetInt32() & PodStartUp.NumLock);
            var wantCalls = r.GetProperty("calls").EnumerateArray()
                .Select(c => c[0].GetString() == "root:848f" ? "root:848f," + c[1].GetInt32() : c[0].GetString()!).ToList();
            Assert.Equal(wantCalls, calls.Where(c => !c.StartsWith("bios:") && !c.StartsWith("zero:")).ToList());
        }
        Assert.Equal(4, runs);
    }
}
