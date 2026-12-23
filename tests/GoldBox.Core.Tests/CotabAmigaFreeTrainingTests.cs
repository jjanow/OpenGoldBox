using System.Text.Json;
using GoldBox.Characters;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's Amiga free training (A4 −0x2484, the start menu's J; Train h0:168e8, read s164, docs/re/cotab-amiga-art.md
/// §7.2) over the train oracle's records: no status, gold or hall refusal; a held class short of its next level is
/// trained and its XP raised to that level's; the mask is the trained class whatever the hall.
/// </summary>
public class CotabAmigaFreeTrainingTests
{
    [CotabFact]
    public void Free_training_refuses_nothing_and_raises_a_short_xp()
    {
        string? file = CotabData.Fixtures is { } d ? Path.Combine(d, "train-oracle.json") : null;
        Assert.True(file is not null && File.Exists(file), "train-oracle.json missing");
        var ds = CotabProgram.Open(CotabData.Dir!);
        using var doc = JsonDocument.Parse(File.ReadAllText(file!));
        int refusedBefore = 0, raised = 0, n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var before = Convert.FromHexString(k.GetProperty("before").GetString()!);
            int hall = k.GetProperty("hall").GetInt32();
            var plain = (byte[])before.Clone();
            var (dosRefusal, _, _) = CotabTraining.Check(plain, ds, hall);
            var r = (byte[])before.Clone();
            r[0x195] = 1; // a status the hall refuses
            var (refusal, mask, _) = CotabTraining.Check(r, ds, hall, freeTraining: true);
            Assert.Equal(CotabTraining.Refusal.None, refusal);
            if (dosRefusal != CotabTraining.Refusal.None)
                refusedBefore++;
            if (mask != 0)
                foreach (var (cls, level) in CotabTraining.Lines(r, ds, mask))
                {
                    long next = CotabTraining.XpFor(ds, cls, level);
                    if (next > 0)
                        Assert.True(CotabTraining.Xp(r) >= next || CotabTraining.Xp(r) == CotabTraining.XpFor(ds, cls, level + 1) - 1,
                            $"case {n}: class {cls} XP {CotabTraining.Xp(r)} under {next}");
                    if (CotabTraining.Xp(before) < next)
                        raised++;
                }
            n++;
        }
        Assert.True(n >= 900 && refusedBefore > 50 && raised > 10, $"{n} cases, {refusedBefore} refused under DOS's rules, {raised} raised");
    }
}
