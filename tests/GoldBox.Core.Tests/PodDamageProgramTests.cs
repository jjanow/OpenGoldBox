using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's damage of a hit <c>tpov_00a1:019c</c> (<see cref="Fight.WeaponDamagePod"/>, docs/re/pod-combat.md section 6)
/// against the program run under emulation (<c>tools/scripts/pod_damage_oracle.py</c>, private fixture
/// <c>pod/program-v1.10/damage.json</c>): the damage, the dice count cell, the flags, RandSeed and the calls (classes 4 and
/// 5, the backstab test, the thief level). Damage above 255 (the program's word; the engine's cell a byte) is left out.
/// </summary>
public class PodDamageProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "damage.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class DamageFactAttribute : FactAttribute
    {
        public DamageFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/damage.json";
        }
    }

    private sealed class Log(List<string> log, int delta) : IFightEffects
    {
        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            log.Add($"trig {trigger}");
            if (trigger == FightRules.TriggerDamageAttacker)
                fight.PendingDamage = (byte)(fight.PendingDamage + delta);
        }
        public void Removed(EclCharacter c, byte[] effect) { }
    }

    [Fact]
    public void The_backstab_multiplier_is_capped_at_5()
    {
        Assert.Equal(1, Fight.PodBackstabTimes(0));
        Assert.Equal(2, Fight.PodBackstabTimes(1));
        Assert.Equal(3, Fight.PodBackstabTimes(5));
        Assert.Equal(5, Fight.PodBackstabTimes(13));
        Assert.Equal(5, Fight.PodBackstabTimes(30));
    }

    [DamageFact]
    public void The_damage_matches_PoD_tpov_00a1_019c()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, wide = 0, stabbed = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var o = k.GetProperty("out");
            if (o.GetProperty("damage").GetInt32() > 255)
            {
                wide++;
                continue;
            }
            int[] A(string name) => k.GetProperty(name).EnumerateArray().Select(v => v.GetInt32()).ToArray();
            var b = new byte[Rec];
            var dice = A("dice");
            var sides = A("sides");
            var bonus = A("bonus");
            for (int i = 0; i < 2; i++)
                (b[0x1F6 + i], b[0x1F8 + i], b[0x1FA + i]) = ((byte)dice[i], (byte)sides[i], (byte)bonus[i]);
            var att = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = "A" };
            var def = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod) { Name = "D" };
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var log = new List<string>();
            var fx = new Log(log, k.GetProperty("delta").GetInt32());
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next,
                new FightKit.AllQuickController(new MonsterAi(new byte[40])), new GridGeometry(), fx) { Sotsb = true, Pod = true };
            fight.State.DamageFlags = 0x77;
            int got = fight.WeaponDamagePod(att, def, k.GetProperty("phase").GetInt32(),
                () => { log.Add("backstab"); return k.GetProperty("backstab").GetInt32() != 0; },
                _ => { log.Add("level 6"); return (byte)k.GetProperty("level").GetInt32(); });
            var want = o.GetProperty("log").EnumerateArray()
                .Select(e => string.Join(" ", e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : $"{v.GetInt32()}")))
                .ToList();
            string diff = "";
            if (got != o.GetProperty("damage").GetInt32())
                diff += $" damage {got} program {o.GetProperty("damage").GetInt32()};";
            if (fight.State.DamageDice != o.GetProperty("count").GetInt32() || fight.State.DamageFlags != o.GetProperty("flags").GetInt32())
                diff += " cells;";
            if (rng.Seed != o.GetProperty("seed").GetUInt32())
                diff += " seed;";
            if (!want.SequenceEqual(log))
                diff += $" log [{string.Join(", ", log)}] program [{string.Join(", ", want)}];";
            if (diff.Length > 0)
                fails.Add($"case {n}:{diff}");
            stabbed += want.Contains("level 6") ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 800 && stabbed > 150 && wide < 80, $"{n} cases, {stabbed} backstabs, {wide} above 255 left out");
    }
}
