using System.Text.Json;
using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// Champions of Krynn v1.2's door, to-hit, saving-throw and thief-skill routines against the program itself
/// (docs/re/cok-explore.md). Private fixtures in <c>cok/program-v1.2/</c>: <c>explore.json</c>
/// (<c>tools/scripts/cok_explore_oracle.py</c>: Bash <c>tpov_0092:02f3</c>, Pick <c>:05b6</c>, Knock <c>:0720</c>, the
/// class test <c>:0275</c>, the spell test <c>:06c6</c>, to-hit <c>tpov_00db:0ffb</c>, save <c>:113a</c>) and
/// <c>thief.json</c> (<c>tools/scripts/cok_race_oracle.py</c>: <c>tpov_00f7:0b9f</c>), made-up inputs run under emulation.
/// </summary>
public class CokExploreProgramTests
{
    private const int Rec = 0x199;

    private static string? Find(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    private static readonly string? Explore = Find("explore.json"), Thief = Find("thief.json");

    public sealed class ExploreFactAttribute : FactAttribute
    {
        public ExploreFactAttribute()
        {
            if (Explore is null)
                Skip = "needs the private fixture cok/program-v1.2/explore.json";
        }
    }

    public sealed class ThiefFactAttribute : FactAttribute
    {
        public ThiefFactAttribute()
        {
            if (Thief is null)
                Skip = "needs the private fixture cok/program-v1.2/thief.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);

    [ExploreFact]
    public void Door_and_roll_routines_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Explore!));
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
            uint seed = k.GetProperty("seed").GetUInt32();
            var rng = new TurboPascalRandom(seed);
            int result = k.GetProperty("result").GetInt32();
            int got;
            switch (kind)
            {
                case "bash":
                case "pick":
                {
                    var a = kind == "bash"
                        ? DoorRules.Bash(barrier, party, rng, flags, DoorRuleSet.Cotab)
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
                        records[a.Member][CreatureLayout.Cok.Offset(DoorMember.SpellSlotsOffset) + a.KnockSlot] = 0;
                    got = a.Opened ? 1 : 0;
                    break;
                }
                case "class":
                {
                    int cls = k.GetProperty("arg").GetInt32();
                    got = cls == 6
                        ? party.Any(m => m.HasThief) ? 1 : 0
                        : records.Any(r => (sbyte)r[0xF9 + cls] > 0
                            || ((sbyte)r[0x101 + cls] > 0 && CokRecalc.SecondClassActive(r))) ? 1 : 0;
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
                    var moons = k.GetProperty("moons").EnumerateArray().Select(v => v.GetInt32()).ToArray();
                    var rig = VmRig.Of(new EclAsm(), null, null, EclProfiles.Cok12);
                    for (int r = 1; r <= 3; r++)
                        rig.Memory.Write((ushort)(CokExploreRolls.MoonPhaseBase + r), (ushort)moons[r - 1]);
                    var rules = new EclPartyRules(rig.Memory, s => rng.Next((ushort)s));
                    var m = new EclCharacter(records[arg[^1]], Rec, CreatureLayout.Cok);
                    var triggers = new List<int>();
                    Func<EclCharacter, int, int, int> trig = (_, cls, roll) => { triggers.Add(cls); return roll; };
                    bool ok = kind == "hit"
                        ? CokExploreRolls.ToHit(rules, m, arg[0], trig)
                        : CokExploreRolls.Save(rules, m, arg[1], arg[0], trig);
                    got = ok ? 1 : 0;
                    var want = k.GetProperty("triggers").EnumerateArray().Select(v => v.GetInt32()).ToList();
                    if (!triggers.SequenceEqual(want))
                        fails.Add($"case {n} {kind}: triggers {string.Join(",", triggers)} vs {string.Join(",", want)}");
                    break;
                }
            }
            if (got != result)
                fails.Add($"case {n} {kind}: result {got} vs {result}" + (kind is "hit" or "save"
                    ? $" roll {new TurboPascalRandom(seed).Next(20) + 1} arg {k.GetProperty("arg")} rec {Convert.ToHexString(records[k.GetProperty("arg")[k.GetProperty("arg").GetArrayLength() - 1].GetInt32()], 0x17C, 1)} ac {records[k.GetProperty("arg")[k.GetProperty("arg").GetArrayLength() - 1].GetInt32()][0x18D]}" : ""));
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
        Assert.True(n >= 1600, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(30)));
    }

    [ThiefFact]
    public void Thief_skills_match_the_program()
    {
        var program = CokProgram.Open(CokData.Open())!.Program;
        using var doc = JsonDocument.Parse(File.ReadAllText(Thief!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var r = Hex(k.GetProperty("record"));
            var items = k.GetProperty("items").EnumerateArray().Select(Hex).ToList();
            var recalc = new CokRecalc(program.Ds)
            {
                ThiefResidue = (byte)k.GetProperty("residue").GetInt32(), FaithfulSpecialBonus = true,
                FaithfulThiefRaceRows = true, ThiefDexAsProgram = true,
            };
            recalc.ThiefSkills(r, items);
            string got = Convert.ToHexString(r, 0xDB, 8).ToLowerInvariant();
            string want = k.GetProperty("skills").GetString()!;
            if (got != want)
                fails.Add($"case {n}: {got} vs {want} (race {r[0x5A]}, residue {k.GetProperty("residue").GetInt32()})");
            n++;
        }
        Assert.True(n >= 600, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(30)));
    }

    [Fact]
    public void Cok_door_member_reads_the_krynn_offsets()
    {
        var r = new byte[Rec];
        r[0x5A] = 6;
        r[0xFF] = 3;
        r[0xDC] = 55;
        r[0x1E + 4] = DoorRules.KnockSpell;
        var m = DoorMember.FromRecord(r);
        Assert.True(m.HasThief);
        Assert.Equal(4, m.SlotOf(DoorRules.KnockSpell));
    }
}
