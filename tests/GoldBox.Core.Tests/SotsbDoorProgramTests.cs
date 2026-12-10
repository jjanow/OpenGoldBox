using System.Text.Json;
using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's door routines against the program itself: the private fixture <c>sotsb/program-v1.30/door.json</c>
/// (<c>tools/scripts/sotsb_door_oracle.py</c>, docs/re/sotsb-party.md §7) holds made-up 439-byte parties, squares,
/// maps, menu flags and RandSeed run under emulation: Bash <c>tpov_00d6:02b7</c>, Pick <c>:0576</c>, Knock
/// <c>:06d6</c>, the class test <c>:023d</c>, the spell test <c>:0682</c> and the face test <c>tpov_017e:0568</c>.
/// <see cref="DoorRules"/> with <see cref="DoorRuleSet.Cotab"/> (the profile's rules), <see cref="DoorMap.Open"/> and
/// <see cref="AreaMap.Passage"/> must give the same results, records, barrier plane, flags and RandSeed.
/// </summary>
public class SotsbDoorProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "door.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/door.json";
        }
    }

    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);

    [Fact]
    public void The_sotsb_profile_runs_curses_door_rules() =>
        Assert.Same(DoorRuleSet.Cotab, EclProfiles.Sotsb13.AreaLoop!.Doors);

    [OracleFact]
    public void Door_routines_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var rules = EclProfiles.Sotsb13.AreaLoop!.Doors;
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string kind = k.GetProperty("kind").GetString()!;
            var records = k.GetProperty("records").EnumerateArray().Select(Hex).ToList();
            var party = records.Select(r => DoorMember.FromRecord(r)).ToList();
            var planes = Hex(k.GetProperty("planes"));
            int x = k.GetProperty("x").GetInt32(), y = k.GetProperty("y").GetInt32(), facing = k.GetProperty("facing").GetInt32();
            var barrier = (DoorBarrier)k.GetProperty("barrier").GetInt32();
            var f = k.GetProperty("flags").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            var flags = new DoorMenuFlags { Bash = f[0] != 0, Pick = f[1] != 0, Knock = f[2] != 0 };
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            int result = k.GetProperty("result").GetInt32();
            int got;
            switch (kind)
            {
                case "bash":
                case "pick":
                {
                    var a = kind == "bash"
                        ? DoorRules.Bash(barrier, party, rng, flags, rules)
                        : DoorRules.Pick(DoorBarrier.Locked, party, rng, flags);
                    if (a.Opened)
                        DoorMap.Open(planes, x, y, facing);
                    got = a.Opened ? 1 : 0;
                    break;
                }
                case "knock":
                {
                    var a = DoorRules.Knock(party);
                    if (a.Opened)
                        records[a.Member][CreatureLayout.Sotsb.Offset(DoorMember.SpellSlotsOffset) + a.KnockSlot] = 0;
                    got = a.Opened ? 1 : 0;
                    break;
                }
                case "class":
                {
                    // Only class 6 (thief) is asked by the menu; the old-class rule is modelled for it.
                    int cls = k.GetProperty("arg").GetInt32();
                    if (cls != 6)
                        got = records.Any(r => (sbyte)r[0x111 + cls] > 0 ||
                            ((sbyte)r[0x118 + cls] > 0 && EclMemory.SotsbSecondClassActive(new EclCharacter(r, 0x1B7)) != 0)) ? 1 : 0;
                    else
                        got = party.Any(m => m.HasThief) ? 1 : 0;
                    break;
                }
                case "spell":
                {
                    byte spell = (byte)k.GetProperty("arg").GetInt32();
                    int i = party.FindIndex(m => m.SlotOf(spell) >= 0);
                    got = i < 0 ? 0xFF : i;
                    break;
                }
                default:
                {
                    var arg = k.GetProperty("arg").EnumerateArray().Select(v => v.GetInt32()).ToArray();
                    // the off-map rule: scripts 0 and 80 (SotsbImporter.NoWrapScripts)
                    var map = new AreaMap(planes) { Bounded = k.GetProperty("script").GetInt32() is 0 or 80 };
                    got = (int)map.Passage((sbyte)(byte)arg[2], (sbyte)(byte)arg[1], arg[0]);
                    break;
                }
            }
            if (got != result)
                fails.Add($"case {n} {kind}: result {got} vs {result}");
            var after = k.GetProperty("recordsAfter");
            for (int i = 0; i < records.Count; i++)
            {
                byte[] want = after.TryGetProperty(i.ToString(), out var w) ? Hex(w) : Hex(k.GetProperty("records")[i]);
                if (!records[i].AsSpan().SequenceEqual(want))
                    fails.Add($"case {n} {kind}: record {i}");
            }
            if (!planes.AsSpan(DoorMap.BarrierPlane).SequenceEqual(Hex(k.GetProperty("planesAfter"))))
                fails.Add($"case {n} {kind}: barrier plane");
            var fa = k.GetProperty("flagsAfter").EnumerateArray().Select(v => v.GetInt32() != 0).ToArray();
            if (kind is "bash" or "pick" && (flags.Bash != fa[0] || flags.Pick != fa[1] || flags.Knock != fa[2]))
                fails.Add($"case {n} {kind}: flags {flags.Bash}/{flags.Pick}/{flags.Knock}");
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n} {kind}: RandSeed");
            n++;
        }
        Assert.True(n >= 1200, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(30)));
    }
}
