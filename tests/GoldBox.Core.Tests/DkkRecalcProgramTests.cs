using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights' record recalculations (<see cref="CokRecalc"/> on <see cref="KrynnTables.Dkk"/>: <c>tpov_00cf:0e46</c> with
/// <c>:1241</c>, <c>tpov_00e5:050b</c> with <c>:0000</c>, <c>:071e</c>, <c>:08ff</c>, <c>:0b3d</c>) against the program run under
/// emulation (<c>tools/scripts/dkk_party_oracle.py</c>, recalc.json).
/// </summary>
public class DkkRecalcProgramTests
{
    [DkkProgramFact("recalc.json")]
    public void Recalculations_match_the_program()
    {
        using var fx = new DkkProgramFixture("recalc.json");
        var failures = new List<string>();
        int n = 0;
        foreach (var k in fx.Cases)
        {
            n++;
            var ds = fx.Ds.ToArray();
            foreach (var t in k.GetProperty("table").EnumerateObject())
                Convert.FromHexString(t.Value.GetString()!).CopyTo(ds, KrynnTables.Dkk.ItemTable + 16 * int.Parse(t.Name));
            var recalc = DkkProgramFixture.Recalc(ds);
            byte move = (byte)k.GetProperty("move").GetInt32();
            recalc.PartyMovement = () => move;
            var c = DkkProgramFixture.Character(k);
            string mode = k.GetProperty("mode").GetString()!;
            if (mode is "stat" or "load")
                recalc.Stat(c);
            if (mode is "class" or "load")
                recalc.Class(c);
            var diff = DkkProgramFixture.Diff(k, c.Record);
            var readied = k.GetProperty("readied_after").EnumerateArray().Select(x => x.GetInt32());
            if (!readied.SequenceEqual(c.Items.Select(it => (int)it[0x34])))
                diff += " readied";
            if (mode != "class")
            {
                if (recalc.ReadiedWeight != k.GetProperty("weight").GetInt32())
                    diff += " readied weight";
                var eq = recalc.Equipment(c);
                for (int s = 0; s < 13; s++)
                {
                    int want = k.GetProperty("equipment").TryGetProperty(s.ToString(), out var e) ? e.GetInt32() : -1;
                    if ((eq[s] is { } item ? c.Items.IndexOf(item) : -1) != want)
                        diff += $" slot {s}";
                }
            }
            if (diff != "")
                failures.Add($"case {n} ({mode}): {diff}");
        }
        Assert.True(n >= 900, $"{n} cases");
        Assert.True(failures.Count == 0, $"{failures.Count} of {n} differ:\n" + string.Join("\n", failures.Take(20)));
    }
}
