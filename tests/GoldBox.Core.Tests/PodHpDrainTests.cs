using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's hit points <c>tpov_00aa:36ba</c>, the lowering path (a level drain), against the program: the private
/// fixture <c>pod/program-v1.10/hp_drain.json</c> (<c>tools/scripts/pod_hp_drain_oracle.py</c>; the most hit points
/// <c>tpov_00aa:3975</c> run for real there, <see cref="PodModify.MaxHp"/> here). With the program's unsigned
/// Constitution division (<see cref="PodTraining.FaithfulConDivision"/>) the record and RandSeed must be equal.
/// </summary>
public class PodHpDrainTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "hp_drain.json");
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
                Skip = "needs the private fixture pod/program-v1.10/hp_drain.json";
        }
    }

    private sealed class NoCalls : IPodModifyCalls
    {
        public void Page() { }
        public void Draw(int field, bool lit) { }
        public void Recalc(EclCharacter c) { }
        public void PagePart() { }
        public void Kept(EclCharacter c) { }
    }

    [OracleFact]
    public void Drain_matches_the_program_tpov_00aa_36ba_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var ds = Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!);
        var training = new PodTraining(ds) { FaithfulConDivision = true };
        int n = 0, bad = 0;
        string? first = null;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x1FE);
            var modify = new PodModify(ch, ds, new NoCalls()) { FaithfulConDivision = true };
            var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
            training.HitPointsLower(ch, (byte)c.GetProperty("count").GetInt32(), (byte)c.GetProperty("mask").GetInt32(),
                m => rng.Next((ushort)m), modify.MaxHp);
            var want = Convert.FromHexString(c.GetProperty("after").GetString()!);
            if (!want.AsSpan().SequenceEqual(ch.Record) || rng.Seed != c.GetProperty("seed_after").GetUInt32())
            {
                bad++;
                int at = 0;
                while (at < want.Length - 1 && want[at] == ch.Record[at])
                    at++;
                first ??= $"case {n}: byte {at:X} want {want[at]:X2} got {ch.Record[at]:X2}";
            }
        }
        Assert.True(n >= 600);
        Assert.True(bad == 0, $"{bad} of {n} differ; {first}");
    }
}
