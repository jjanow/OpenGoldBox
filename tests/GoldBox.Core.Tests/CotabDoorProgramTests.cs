using System.Text.Json;
using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's door routines against the program itself: the private fixture <c>cotab/door-oracle.json</c>
/// (<c>tools/scripts/cotab_door_oracle.py</c>, docs/re/cotab-ecl.md §7 "Doors") holds made-up parties, squares, maps,
/// menu flags and RandSeed run under emulation: Bash <c>tpov_0099:02f3</c>, Pick <c>:05b6</c>, Knock <c>:0720</c>,
/// the class test <c>:0275</c>, the spell test <c>:06c6</c> and the face test <c>tpov_0116:0573</c>.
/// <see cref="DoorRules"/> with <see cref="DoorRuleSet.Cotab"/>, <see cref="DoorMap.Open"/> and
/// <see cref="AreaMap.Passage"/> must give the same results, records, barrier plane, flags and RandSeed.
/// </summary>
public class CotabDoorProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "door-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/door-oracle.json";
        }
    }

    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);

    [OracleFact]
    public void Door_routines_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        var kinds = new Dictionary<string, int>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string kind = k.GetProperty("kind").GetString()!;
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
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
                        records[a.Member][CreatureLayout.Cotab.Offset(DoorMember.SpellSlotsOffset) + a.KnockSlot] = 0;
                    got = a.Opened ? 1 : 0;
                    break;
                }
                case "class":
                {
                    // Only class 6 (thief) is asked by the menu; the old-class rule is modelled for it.
                    int cls = k.GetProperty("arg").GetInt32();
                    if (cls != 6)
                    {
                        got = records.Any(r => (sbyte)r[0x109 + cls] > 0 || ((sbyte)r[0x111 + cls] > 0 && OldActive(r))) ? 1 : 0;
                    }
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
                    var map = new AreaMap(planes) { Bounded = k.GetProperty("script").GetInt32() is 0 or 10 };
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

    // tpov_00fe:13d1 on a raw record (EclMemory.CotabSecondClassActive).
    private static bool OldActive(byte[] r)
    {
        int level = 0;
        if (r[0x74] == 7)
        {
            int i = 0;
            while (i < 7 && r[0x109 + i] == 0)
                i++;
            level = (sbyte)r[0x109 + i];
        }
        return level > (sbyte)r[0xE6];
    }

    [Fact]
    public void Curse_bash_rolls_above_18_on_a_locked_door()
    {
        var m = new DoorMember(25, 0, 0, 0, 0, 0, new byte[84]);
        var rng = new TurboPascalRandom(1);
        Assert.True(DoorRules.Bash(DoorBarrier.Locked, [m], rng, new DoorMenuFlags(), DoorRuleSet.Cotab).Opened);
        Assert.False(DoorRules.Bash(DoorBarrier.Locked, [m], rng, new DoorMenuFlags(), DoorRuleSet.PorAsProgram).Opened); // PoR's program: no roll
    }

    [Fact]
    public void Curse_lists_knock_on_a_barred_door_only_with_the_spell()
    {
        var mage = new DoorMember(10, 0, 0, 0, 5, 0, new byte[84]);
        Assert.DoesNotContain(DoorAction.Knock,
            DoorRules.MenuChoices(DoorBarrier.Barred, [mage], new DoorMenuFlags(), DoorRuleSet.Cotab));
        Assert.Contains(DoorAction.Knock, DoorRules.MenuChoices(DoorBarrier.Barred, [mage], new DoorMenuFlags()));
        var slots = new byte[84];
        slots[70] = DoorRules.KnockSpell;
        Assert.Contains(DoorAction.Knock,
            DoorRules.MenuChoices(DoorBarrier.Barred, [mage with { Memorised = slots }], new DoorMenuFlags(), DoorRuleSet.Cotab));
    }
}
