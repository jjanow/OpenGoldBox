using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Sound;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's attacks <c>tpov_0088:1579</c> (<see cref="Fight.RollAttacksCok"/>) against the program itself: the private
/// fixture <c>cok/program-v1.2/attacks.json</c> (tools/scripts/cok_attacks_oracle.py, 800 cases on random records). The
/// backstab, range penalty, weapon damage and done step run as they are; the attack roll, helpless test, hit, death
/// throes, recalculation, triggers, invisibility removal and sound are answered by the case and logged, here through
/// the test seams. Records, combat records, the DS cells, the done flag, RandSeed and the call order are equal.
/// </summary>
public class CokAttacksProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "attacks.json");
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
                Skip = "needs the private fixture cok/program-v1.2/attacks.json";
        }
    }

    private sealed class Answers(EclCharacter attacker, int distance, int dir, int dir2) : IFightGeometry
    {
        public int DirectionToward(EclCharacter from, EclCharacter to) => ReferenceEquals(from, attacker) ? dir : dir2;
        public int Distance(EclCharacter a, EclCharacter b) => distance;
    }

    private sealed class Log(EclCharacter attacker, int bump, bool knock, List<string> lines) : IFightEffects
    {
        private int Who(EclCharacter c) => ReferenceEquals(c, attacker) ? 0 : 1;

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            lines.Add($"trig {Who(c)} {trigger}");
            if (trigger == 4)
            {
                fight.PendingDamage = (byte)(fight.PendingDamage + bump);
                fight.DamageFlags = 7;
            }
            if (trigger is 2 or 3 && knock && Who(c) == 0)
                c[FightRules.InPlay] = 0;
        }

        public void Removed(EclCharacter c, byte[] effect)
        {
            if (effect[0] == FightRules.InvisibilityEffect)
                lines.Add($"uninvis {Who(c)}");
        }
    }

    [OracleFact]
    public void Attacks_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var bad = new List<string>();
        int n = 0, hits = 0, helpless = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var a = new EclCharacter(Convert.FromHexString(c.GetProperty("attacker").GetString()!), 0x199, CreatureLayout.Cok);
            var d = new EclCharacter(Convert.FromHexString(c.GetProperty("defender").GetString()!), 0x199, CreatureLayout.Cok);
            var table = new byte[16 * 256];
            Convert.FromHexString(c.GetProperty("row").GetString()!).CopyTo(table, 16 * c.GetProperty("type").GetInt32());
            if (c.GetProperty("weapon").GetString() is { } w)
            {
                var item = Convert.FromHexString(w);
                item[CombatRules.ItemEquipped] = 1;
                a.Items.Add(item);
            }
            a.Effects.Add([FightRules.InvisibilityEffect, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
            if (c.GetProperty("helpless").GetInt32() != 0)
            {
                d.Effects.Add([0x33, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
                helpless++;
            }
            var rng = new TurboPascalRandom((uint)c.GetProperty("seed").GetInt64());
            var lines = new List<string>();
            var log = new Log(a, c.GetProperty("bump").GetInt32(), c.GetProperty("knock").GetBoolean(), lines);
            var fight = new Fight(new EclMemory(profile: EclProfiles.Cok12), new EncounterState(), new BaseItemTable(table),
                rng.Next, new EndActionsController(),
                new Answers(a, c.GetProperty("dist").GetInt32(), c.GetProperty("dir").GetInt32(), c.GetProperty("dir2").GetInt32()),
                log) { Cok = true };
            var sound = new SoundLog();
            fight.State.Sound = sound;
            Fill(fight.Record(a), c.GetProperty("acombat").GetString()!);
            Fill(fight.Record(d), c.GetProperty("dcombat").GetString()!);
            var cells = c.GetProperty("cells");
            byte Cell(JsonElement e, string k) => (byte)e.GetProperty(k).GetInt32();
            var s = fight.State;
            s.PendingDamage = Cell(cells, "6B30");
            s.DamageFlags = Cell(cells, "6B31");
            s.HitsMade[1] = Cell(cells, "6B3C");
            s.HitsMade[2] = Cell(cells, "6B3D");
            s.AttacksMade[0] = Cell(cells, "7194");
            s.AttacksMade[1] = Cell(cells, "7195");
            s.AttacksMade[2] = Cell(cells, "7196");
            var rolls = c.GetProperty("rolls").EnumerateArray().Select(x => x.GetInt32() != 0).ToList();
            int nroll = 0, nhit = 0, kill = c.GetProperty("kill").GetInt32();
            fight.Recalculate = x => lines.Add($"recalc {(ReferenceEquals(x, a) ? 0 : 1)}");
            fight.CokAttackRollSeam = (_, _, defense) =>
            {
                lines.Add($"roll {defense}");
                return rolls[nroll++ % rolls.Count];
            };
            fight.CokHitSeam = (_, _, hit, manner, damage, shown) =>
            {
                lines.Add($"hit {(hit ? 1 : 0)} {manner} {damage} {shown}");
                if (hit && ++nhit == kill)
                    d[FightRules.InPlay] = 0;
            };
            fight.CokDeathThroesSeam = () => lines.Add("throes");
            var outcome = fight.RollAttacksCok(a, d, c.GetProperty("behind").GetInt32() != 0);
            hits += outcome.AnyHit ? 1 : 0;

            var oracle = c.GetProperty("log").EnumerateArray().Select(l => l.EnumerateArray().Select(x => x.ToString()).ToList()).ToList();
            var want = oracle.Where(l => l[0] != "snd").Select(l => string.Join(' ', l)).ToList();
            var wantSound = oracle.Where(l => l[0] == "snd").Select(l => l[1]).ToList();
            var fails = new List<string>();
            if (!want.SequenceEqual(lines))
                fails.Add($"log [{string.Join(", ", lines)}] want [{string.Join(", ", want)}]");
            if (!wantSound.SequenceEqual(sound.Calls))
                fails.Add($"sound [{string.Join(", ", sound.Calls)}] want [{string.Join(", ", wantSound)}]");
            Diff(fails, "attacker", a.Record, c.GetProperty("attackerAfter").GetString()!);
            Diff(fails, "defender", d.Record, c.GetProperty("defenderAfter").GetString()!);
            Diff(fails, "acombat", fight.Record(a).Bytes.AsSpan(0, 0x16).ToArray(), c.GetProperty("acombatAfter").GetString()!);
            Diff(fails, "dcombat", fight.Record(d).Bytes.AsSpan(0, 0x16).ToArray(), c.GetProperty("dcombatAfter").GetString()!);
            var after = c.GetProperty("cellsAfter");
            string got = string.Join(' ', s.PendingDamage, s.DamageFlags, s.HitsMade[1], s.HitsMade[2], s.AttacksMade[0],
                s.AttacksMade[1], s.AttacksMade[2]);
            string wantCells = string.Join(' ', new[] { "6B30", "6B31", "6B3C", "6B3D", "7194", "7195", "7196" }.Select(k => Cell(after, k)));
            if (got != wantCells)
                fails.Add($"cells {got} want {wantCells}");
            if ((outcome.ActionsDone ? 1 : 0) != c.GetProperty("done").GetInt32())
                fails.Add($"done {outcome.ActionsDone}");
            if (rng.Seed != (uint)c.GetProperty("seedAfter").GetInt64())
                fails.Add("seed");
            if (fails.Count > 0)
                bad.Add($"case {n}: " + string.Join("; ", fails));
        }
        Assert.True(n == 800, $"{n} cases");
        Assert.True(hits > 100 && helpless > 50, $"cases too narrow: {hits} {helpless}");
        Assert.True(bad.Count == 0, $"{bad.Count} of {n} differ:\n" + string.Join("\n", bad.Take(15)));
    }

    private static void Diff(List<string> fails, string what, byte[] got, string wantHex)
    {
        var want = Convert.FromHexString(wantHex);
        for (int i = 0; i < want.Length; i++)
            if (got[i] != want[i])
            {
                fails.Add($"{what} +0x{i:X}: {got[i]:X2} want {want[i]:X2}");
                return;
            }
    }

    private static void Fill(CombatRecord r, string hex)
    {
        var b = Convert.FromHexString(hex);
        for (int i = 0; i < b.Length; i++)
            r[i] = b[i];
    }
}
