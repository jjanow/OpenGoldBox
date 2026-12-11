using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's casting time <c>tpov_00c9:2558</c> (<see cref="FightSpells.CombatCastStep"/> and <see cref="Fight.Postpone"/>,
/// the reinsertion into the turn order) against the program run under emulation on made-up turn orders
/// (<c>tools/scripts/sotsb_round_oracle.py --postpone</c>, private fixture <c>sotsb/program-v1.30/round-postpone.json</c>;
/// docs/re/sotsb-party.md §4b).
/// </summary>
public class SotsbPostponeProgramTests
{
    private const int Rec = 0x1B7;
    private static readonly string? Fixture = Find("round-postpone.json");

    private static string? Find(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class PostponeFactAttribute : FactAttribute
    {
        public PostponeFactAttribute()
        {
            if (Fixture is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-postpone.json";
        }
    }

    /// <summary>The case's spell table bytes: usable in a fight (DS:44A8 + 16 × id), the casting time (DS:44A9).</summary>
    private sealed class Spells(int usable, int time) : IFightSpells
    {
        public IReadOnlyList<int> Castable(Fight fight, EclCharacter caster) => [];
        public bool Cast(Fight fight, EclCharacter caster, int spell, EclCharacter? target, (int X, int Y)? square) => true;
        public bool UsableInCombat(int spell) => usable != 0;
        public int CastingTime(int spell) => time / 3;
    }

    private sealed class Ends : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) => fight.EndActions(creature);
    }

    [PostponeFact]
    public void The_casting_time_matches_tpov_00c9_2558()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Fixture!));
        var fails = new List<string>();
        int n = 0, begun = 0, now = 0, camp = 0, again = 0, moved = 0, ties = 0, fulls = 0, strayRead = 0, strayMoved = 0,
            strayEqual = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var inits = k.GetProperty("initiatives").EnumerateArray().Select(v => v.GetInt32()).ToList();
            int slot = k.GetProperty("slot").GetInt32();
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            var all = new List<EclCharacter>();
            foreach (var _ in inits)
            {
                var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
                all.Add(c);
                memory.Party.Members.Add(c);
            }
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next, new Ends(),
                new GridGeometry()) { Sotsb = true, Program = FightProgram.Cotab };
            for (int i = 0; i < all.Count; i++)
            {
                fight.Record(all[i]).InitiativeValue = (sbyte)inits[i];
                fight.Record(all[i])[CombatRecord.SpellCast] = 0xEE;
            }
            var caster = all[slot - 1];
            fight.SetSotsbTurn([.. all], slot - 1);
            int spell = k.GetProperty("spell").GetInt32();
            var spells = new Spells(k.GetProperty("usable").GetInt32(), k.GetProperty("time").GetInt32());
            var rec = fight.Record(caster);
            var outcome = FightSpells.CombatCastStep(spells, rec, spell, out sbyte initiative);
            var log = k.GetProperty("log").EnumerateArray().Select(e => e[0].GetString()).ToList();
            var want = log.Contains("print") ? CombatCastOutcome.CampOnly
                : log.Contains("castnow") ? CombatCastOutcome.CastNow
                : log.Contains("line") ? CombatCastOutcome.Begun : CombatCastOutcome.None;
            if (outcome != want)
            {
                fails.Add($"case {n}: outcome {outcome} != {want}");
                continue;
            }
            switch (outcome)
            {
                case CombatCastOutcome.Begun:
                    begun++;
                    fight.Postpone(caster, initiative);
                    break;
                case CombatCastOutcome.CastNow:
                    now++;
                    FightRules.EndActions(rec); // tpov_0151:2dec after the cast tpov_0113:1403
                    break;
                default:
                    camp++;
                    break;
            }
            if (k.GetProperty("result").GetInt32() != (outcome == CombatCastOutcome.CampOnly ? 0 : 1))
                fails.Add($"case {n}: result {k.GetProperty("result").GetInt32()}");
            // A full order of 0x48 whose caster walks to slot 0x48: the program reads slot 0x49, which is DS:8F4A-8F4D
            // (original-bugs.md). Read as a creature below the caster it stops there as the port does; equal or above
            // it rolls an extra 1d2 or moves the stray pointer in and the caster onto DS:8F4A-8F4D. The port stops at
            // slot 0x48 (the fix): checked against the program's order up to slot 0x47 and its dice.
            string stray = k.TryGetProperty("stray_kind", out var sk) ? sk.GetString()! : "";
            bool reached = outcome == CombatCastOutcome.Begun && all.Count == 0x48 && fight.SotsbOrder[0x47] == caster;
            fulls += stray != "" ? 1 : 0;
            if (reached && stray is "equal" or "above")
            {
                strayRead++;
                var wantAll = k.GetProperty("slots_after").EnumerateArray().Select(v => v.GetInt32()).ToList();
                var gotAll = fight.SotsbOrder.Select(c => all.IndexOf(c)).ToList();
                if (!gotAll.Take(0x47).Skip(slot - 1).SequenceEqual(wantAll.Take(0x47).Skip(slot - 1)))
                    fails.Add($"case {n}: full order before slot 0x48 differs");
                bool strayIn = wantAll[0x47] == -2;
                strayMoved += strayIn ? 1 : 0;
                if (!strayIn && wantAll[0x47] != slot - 1)
                    fails.Add($"case {n}: slot 0x48 {wantAll[0x47]}");
                if (strayIn == (k.GetProperty("ds8f4a_after").GetInt32() == slot - 1))
                    fails.Add($"case {n}: DS:8F4A after {k.GetProperty("ds8f4a_after").GetInt32()} (stray in: {strayIn})");
                if (!fight.SotsbSlotAgain)
                    fails.Add($"case {n}: the port's slot is not run again");
                if (stray == "equal")
                    FightRules.Dice(rng.Next, 1, 2); // the program's extra 1d2 on the stray's equal initiative
                if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                    fails.Add($"case {n}: seed (stray {stray})");
                var cafter2 = k.GetProperty("combat_after").EnumerateArray().Select(v => v.GetString()!).ToList();
                for (int i = 0; i < all.Count; i++)
                    if (Convert.ToHexString(fight.Record(all[i]).Bytes.AsSpan(0, 22)).ToLowerInvariant() != cafter2[i])
                        fails.Add($"case {n}: creature {i} combat");
                continue;
            }
            strayEqual += reached && stray == "below" ? 1 : 0;
            // the order from the caster's slot on (the slots before it are not read)
            var wantOrder = k.GetProperty("slots_after").EnumerateArray().Select(v => v.GetInt32()).Skip(slot - 1)
                .TakeWhile(v => v != -1).ToList();
            var gotOrder = outcome == CombatCastOutcome.Begun
                ? fight.SotsbOrder.Skip(slot - 1).Select(c => all.IndexOf(c)).ToList()
                : Enumerable.Range(slot - 1, all.Count - slot + 1).ToList();
            if (!gotOrder.SequenceEqual(wantOrder))
                fails.Add($"case {n}: order [{string.Join(",", gotOrder)}] != [{string.Join(",", wantOrder)}]");
            bool slotAgain = k.GetProperty("ds8f4a_after").GetInt32() == slot - 1;
            if ((outcome == CombatCastOutcome.Begun && fight.SotsbSlotAgain) != slotAgain)
                fails.Add($"case {n}: DS:8F4A after {k.GetProperty("ds8f4a_after").GetInt32()}, slot {slot}");
            again += slotAgain ? 1 : 0;
            moved += wantOrder.Count > 0 && wantOrder[0] != slot - 1 ? 1 : 0;
            ties += outcome == CombatCastOutcome.Begun && rng.Seed != k.GetProperty("seed").GetUInt32() ? 1 : 0;
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            var cafter = k.GetProperty("combat_after").EnumerateArray().Select(v => v.GetString()!).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                string got = Convert.ToHexString(fight.Record(all[i]).Bytes.AsSpan(0, 22)).ToLowerInvariant();
                if (got != cafter[i])
                    fails.Add($"case {n}: creature {i} combat {got} != {cafter[i]}");
            }
        }
        Assert.True(n >= 1300 && begun > 300 && now > 100 && camp > 50 && moved > 100 && ties > 50 && again > 300
            && fulls >= 300 && strayRead > 30 && strayMoved > 20 && strayEqual > 50,
            $"{n} cases: begun {begun}, now {now}, camp only {camp}, moved {moved}, dice rolled {ties}, slot again {again}; "
            + $"full orders {fulls}: slot 0x49 read below {strayEqual}, equal / above {strayRead} (moved in {strayMoved})");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
}
