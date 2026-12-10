using System.Text.Json;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's slot-gain tables (<c>rules/levelStats.json</c> <c>slotGains</c>, docs/re/sotsb-program-tables.md §4) against
/// the routine that reads them, <c>tpov_0164:0000</c> run by the program itself (the private fixture
/// <c>sotsb/program-v1.30/slots.json</c>, <c>tools/scripts/sotsb_slots_oracle.py</c>): the record's slot bytes
/// +0x132..+0x14D rebuilt from the decoded rows and the routine's own steps (the first-level slot, the Wisdom bonuses,
/// the trims are code, not table).
/// </summary>
public sealed class SotsbSlotGainTests
{
    private static readonly string? Fixture = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "slots.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    /// <summary>The slot bytes +0x132..+0x14D (index 0 = +0x132) as <c>tpov_0164:0000</c> leaves them.</summary>
    private static int[] Expected(IReadOnlyList<SlotGainTable> gains, int[] levels, int[] old, int intel, int wis, bool dual)
    {
        var r = new int[0x1C];
        int At(int off) => off - 0x132;
        int[] Row(int cls, int level) => gains.Single(g => g.Class == cls).Levels.Single(v => v.Level == level).Gains;
        for (int k = 0; k <= 6; k++)
        {
            int level = (sbyte)(dual && old[k] != 0 ? old[k] : levels[k]);
            if (level <= 0)
                continue;
            switch (k)
            {
                case 0: // :062c, its own level: the cleric level plus the old one when the second class is on
                    int cl = (sbyte)(levels[0] + old[0] * (dual ? 1 : 0));
                    if (cl <= 0)
                        break;
                    for (int s = 2; s <= 7; s++)
                        r[At(0x131 + s)] = 0;
                    r[At(0x132)] = 1;
                    for (int l = 2; l <= cl; l++)
                        for (int s = 1; s <= 7; s++)
                            r[At(0x131 + s)] += Row(0, l)[s - 1];
                    if (wis > 12 && r[At(0x132)] != 0) r[At(0x132)]++;
                    if (wis > 13 && r[At(0x132)] != 0) r[At(0x132)]++;
                    if (wis > 14 && r[At(0x133)] != 0) r[At(0x133)]++;
                    if (wis > 15 && r[At(0x133)] != 0) r[At(0x133)]++;
                    if (wis > 16 && r[At(0x134)] != 0) r[At(0x134)]++;
                    if (wis > 17 && r[At(0x135)] != 0) r[At(0x135)]++;
                    if (wis < 17) r[At(0x137)] = 0;
                    if (wis < 18) r[At(0x138)] = 0;
                    break;
                case 3 when level > 8: // the paladin's cleric slots from level 9
                    for (int l = 9; l <= level; l++)
                        for (int s = 1; s <= 7; s++)
                            r[At(0x131 + s)] += Row(3, l)[s - 1];
                    break;
                case 4 when level > 7: // the ranger's druid slots (spell levels 1..3) and magic-user slots (4, 5 → 1, 2)
                    for (int l = 8; l <= level; l++)
                    {
                        for (int s = 1; s <= 3; s++)
                            r[At(0x138 + s)] += Row(4, l)[s - 1];
                        for (int s = 4; s <= 5; s++)
                            r[At(0x146 + s - 3)] += Row(4, l)[s - 1];
                    }
                    break;
                case 5:
                    r[At(0x147)]++;
                    for (int l = 2; l <= level; l++)
                        for (int s = 1; s <= 7; s++)
                            r[At(0x146 + s)] += Row(5, l)[s - 1];
                    if (intel < 12) r[At(0x14C)] = 0;
                    if (intel < 14) r[At(0x14D)] = 0;
                    break;
            }
        }
        return [.. r.Select(v => v & 0xFF)];
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (!SotsbData.Present)
                Skip = SotsbData.SkipReason;
            else if (Fixture is null)
                Skip = "needs the private fixture sotsb/program-v1.30/slots.json";
        }
    }

    [OracleFact]
    public void The_decoded_slot_gains_rebuild_the_programs_slots()
    {
        var set = SotsbProgramImport.Decode(SotsbProgram.Open(SotsbData.Open())!);
        var gains = set.LevelStats!.SlotGains!;
        var root = JsonDocument.Parse(File.ReadAllText(Fixture!)).RootElement;
        int n = 0, nonZero = 0;
        var bad = new List<string>();
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            int[] Ints(int i) => [.. c[i].EnumerateArray().Select(x => x.GetInt32())];
            var (levels, old, after) = (Ints(0), Ints(1), Ints(6));
            var want = Expected(gains, levels, old, c[2].GetInt32(), c[3].GetInt32(), c[5].GetInt32() != 0);
            if (!want.SequenceEqual(after) && bad.Count < 5)
                bad.Add($"case {n}: levels {string.Join(",", levels)} old {string.Join(",", old)} dual {c[5]}: " +
                        $"program {string.Join(",", after)}, rows {string.Join(",", want)}");
            nonZero += after.Any(v => v != 0) ? 1 : 0;
            n++;
        }
        Assert.Empty(bad);
        Assert.Equal(4000, n);
        Assert.True(nonZero > 3000); // 3335 of the cases have slots
    }
}
