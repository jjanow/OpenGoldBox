using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's backstab test <c>tpov_0088:2af0</c> and weapon damage <c>tpov_0088:01ba</c> and the range penalty <c>tpov_0088:1ddc</c>
/// (<see cref="FightRules.RangePenalty"/>, PoR's code) against the program itself: the
/// private fixture <c>cok/program-v1.2/backstab.json</c> (tools/scripts/cok_backstab_oracle.py, 1600 cases on random
/// records; the distance and direction answered by the case, the triggers logged, trigger 4 bumping the damage and
/// setting the flags). <see cref="Fight.IsBackstabCok"/> and <see cref="Fight.WeaponDamageCok"/> on CoK records give
/// the same answer, damage, flags, RandSeed and trigger order.
/// </summary>
public class CokBackstabProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "backstab.json");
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
                Skip = "needs the private fixture cok/program-v1.2/backstab.json";
        }
    }

    private sealed class Answers(int distance, int direction) : IFightGeometry
    {
        public int DirectionToward(EclCharacter from, EclCharacter to) => direction;
        public int Distance(EclCharacter a, EclCharacter b) => distance;
    }

    private sealed class Log(EclCharacter attacker, int bump) : IFightEffects
    {
        public readonly List<string> Lines = [];

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            Lines.Add($"trig {(ReferenceEquals(c, attacker) ? 0 : 1)} {trigger}");
            if (trigger == 4)
            {
                fight.PendingDamage = (byte)(fight.PendingDamage + bump);
                fight.DamageFlags = 7;
            }
        }

        public void Removed(EclCharacter c, byte[] effect) { }
    }

    [OracleFact]
    public void Backstab_and_weapon_damage_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var bad = new List<string>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var a = new EclCharacter(Convert.FromHexString(c.GetProperty("attacker").GetString()!), 0x199, CreatureLayout.Cok);
            var d = new EclCharacter(Convert.FromHexString(c.GetProperty("defender").GetString()!), 0x199, CreatureLayout.Cok);
            if (c.GetProperty("weapon").GetString() is { } w)
            {
                var item = Convert.FromHexString(w);
                item[CombatRules.ItemEquipped] = 1;
                a.Items.Add(item);
            }
            if (c.GetProperty("kind").GetString() == "range")
            {
                var table = new byte[16 * 256];
                if (c.GetProperty("weapon").GetString() is { } wt)
                    table[16 * Convert.FromHexString(wt)[0x2E] + BaseItemTable.Range] = (byte)c.GetProperty("range").GetInt32();
                byte got = FightRules.RangePenalty(a, d, (byte)c.GetProperty("defense").GetInt32(), new BaseItemTable(table),
                    new Answers(c.GetProperty("dist").GetInt32(), 0));
                if (got != c.GetProperty("result").GetInt32())
                    bad.Add($"case {n}: range defense {got} want {c.GetProperty("result")}");
                continue;
            }
            var rng = new TurboPascalRandom((uint)c.GetProperty("seed").GetInt64());
            var log = new Log(a, c.GetProperty("bump").GetInt32());
            var fight = new Fight(new EclMemory(profile: EclProfiles.Cok12), new EncounterState(),
                new BaseItemTable(new byte[16 * 256]), rng.Next, new EndActionsController(),
                new Answers(c.GetProperty("dist").GetInt32(), c.GetProperty("dir").GetInt32()), log) { Cok = true };
            Fill(fight.Record(a), c.GetProperty("acombat").GetString()!);
            Fill(fight.Record(d), c.GetProperty("dcombat").GetString()!);
            fight.State.PendingDamage = 0x5A;
            fight.State.DamageFlags = 0x33;
            var want = c.GetProperty("log").EnumerateArray().Where(l => l[0].GetString() == "trig")
                .Select(l => $"trig {l[1].GetInt32()} {l[2].GetInt32()}").ToList();
            if (c.GetProperty("kind").GetString() == "backstab")
            {
                bool got = fight.IsBackstabCok(a, d);
                if (got != (c.GetProperty("result").GetInt32() != 0))
                    bad.Add($"case {n}: backstab {got}");
            }
            else
            {
                byte dmg = fight.WeaponDamageCok(a, d, c.GetProperty("phase").GetInt32());
                if (dmg != c.GetProperty("damage").GetInt32() || fight.State.DamageFlags != c.GetProperty("flags").GetInt32() ||
                    rng.Seed != (uint)c.GetProperty("seedAfter").GetInt64() || !want.SequenceEqual(log.Lines))
                    bad.Add($"case {n}: damage {dmg} want {c.GetProperty("damage")} flags {fight.State.DamageFlags} " +
                            $"log [{string.Join(", ", log.Lines)}] want [{string.Join(", ", want)}]");
            }
        }
        Assert.True(n == 1600, $"{n} cases");
        Assert.True(bad.Count == 0, $"{bad.Count} of {n} differ:\n" + string.Join("\n", bad.Take(15)));
    }

    private static void Fill(CombatRecord r, string hex)
    {
        var b = Convert.FromHexString(hex);
        for (int i = 0; i < b.Length; i++)
            r[i] = b[i];
    }

    [Fact]
    public void Cok_backstab_weapons_are_the_cok_types()
    {
        foreach (byte t in new byte[] { 0x43, 3, 4, 0x11, 0x12, 0x13 })
            Assert.True(Fight.CokBackstabWeaponType(t));
        foreach (byte t in new byte[] { 0x61, 7, 8, 0x10, 0x14, 0x23 })
            Assert.False(Fight.CokBackstabWeaponType(t));
    }
}
