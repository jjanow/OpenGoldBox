using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's ageing test at a fight's end <c>tpov_005f:03e1</c> (<see cref="PodAging"/>, docs/re/pod-combat.md section 5)
/// against the program run under emulation (<c>tools/scripts/pod_aging_oracle.py</c>, private fixture
/// <c>pod/program-v1.10/aging.json</c>): the warnings, the pages, the status 8 and the witness page per creature.
/// </summary>
public class PodAgingProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "aging.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class AgingFactAttribute : FactAttribute
    {
        public AgingFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/aging.json";
        }
    }

    /// <summary>The calls the ageing makes (the line, the status), logged; every other call answers its default.</summary>
    public class Calls : System.Reflection.DispatchProxy
    {
        public List<string> Log = [];
        public List<EclCharacter> All = [];

        protected override object? Invoke(System.Reflection.MethodInfo? m, object?[]? a)
        {
            switch (m!.Name)
            {
                case nameof(ISotsbEffectCalls.Status):
                    var c = (EclCharacter)a![0]!;
                    Log.Add($"status {All.IndexOf(c)} {(byte)a[1]!}");
                    c[CreatureField.Status] = (byte)a[1]!;
                    return null;
                case nameof(ISotsbEffectCalls.Line):
                    Log.Add($"warn {All.IndexOf((EclCharacter)a![0]!)}");
                    return null;
            }
            return m.ReturnType.IsValueType && m.ReturnType != typeof(void) ? Activator.CreateInstance(m.ReturnType) : null;
        }
    }

    [AgingFact]
    public void The_ageing_test_matches_PoD_tpov_005f_03e1()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, died = 0, warned = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var all = new List<EclCharacter>();
            var recs = new Dictionary<EclCharacter, CombatRecord>();
            foreach (var r in k.GetProperty("records").EnumerateArray())
            {
                int F(string name) => r.GetProperty(name).GetInt32();
                var b = new byte[Rec];
                b[0xAD] = (byte)F("race");
                b[0xB0] = (byte)F("age");
                b[0xB1] = (byte)(F("age") >> 8);
                b[0x166] = (byte)F("gender");
                (b[0x1ED], b[0x1EE], b[0x1EF]) = ((byte)F("status"), (byte)F("inplay"), (byte)F("side"));
                var c = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = $"C{all.Count}" };
                var raw = new byte[PodCombatRecord.Size];
                raw[0x12] = (byte)F("notparty");
                var rec = new CombatRecord();
                PodCombatRecord.Load(rec, raw);
                recs[c] = rec;
                all.Add(c);
            }
            var x = System.Reflection.DispatchProxy.Create<ISotsbEffectCalls, Calls>();
            var proxy = (Calls)(object)x;
            proxy.All = all;
            var log = proxy.Log;
            PodAging.AfterFight(all, c => recs[c], x, parts =>
            {
                if (parts.Count == 1 && parts[0] is string s && s == SotsbAging.NoWitness)
                    log.Add("witness 0");
                else if (parts.Count == 2 && parts[1] is string w && w == SotsbAging.Weeps)
                    log.Add("witness 1");
                else if (parts.Count == 3 && parts[0] is string g && g == SotsbAging.Grief)
                    log.Add("witness 2");
                log.Add("page");
            });
            var want = k.GetProperty("log").EnumerateArray()
                .Select(e => string.Join(" ", e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : $"{v.GetInt32()}")))
                .ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            var status = k.GetProperty("status_after").EnumerateArray().Select(v => v.GetInt32()).ToList();
            for (int i = 0; i < all.Count; i++)
                if (all[i].Record[0x1ED] != status[i])
                    fails.Add($"case {n}: creature {i} status");
            died += want.Count(s => s.StartsWith("status"));
            warned += want.Count(s => s.StartsWith("warn"));
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 800 && died > 300 && warned > 200, $"{n} cases, {died} died, {warned} warned");
    }
}
