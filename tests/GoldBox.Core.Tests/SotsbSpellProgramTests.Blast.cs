using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

// Delayed Blast Fireball's bead (tpov_0113:5d90) and its blast, the handler of effect 0x64 (tpov_00a4:30b1), against
// sotsb_cast_oracle.py's kind "blast" (docs/re/sotsb-spells.md section 11).
public sealed partial class SotsbSpellProgramTests
{
    /// <summary>The casts of each case run for real (the delay typed from the case), then handler 0x64 on the case's
    /// creature with its k-th 0x64 record (or a made-up one): records, effects, RandSeed, arena, cloud lists and bodies
    /// match the program's.</summary>
    [OracleFact]
    public void Delayed_blast_fireball_goes_off_as_tpov_00a4_30b1()
    {
        var fails = new List<string>();
        int n = 0, blasts = 0;
        foreach (var k in Of("blast"))
        {
            var r = Build(k);
            var map = FightOn(k, r);
            foreach (var b in k.GetProperty("bodies").EnumerateArray())
                map.Bodies.Add(new CombatMap.Body(r.All[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), (byte)b[3].GetInt32()));
            r.Effects.SotsbCloudBodyAsProgram = true;
            r.Spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
            r.Spells.Targets.Clear();
            foreach (var t in k.GetProperty("targets").EnumerateArray())
                r.Spells.Targets.Add(r.All[t.GetInt32()]);
            var arenaBefore = (byte[])map.Arena.Bytes.Clone();
            var before = r.All.Select(c => (byte[])c.Record.Clone()).ToList();
            var evs = new List<string>();
            r.Effects.Event += (c, e) => evs.Add($"{r.All.IndexOf(c)}:{e}");
            r.Rng.Drawn = (n2, v2) => evs.Add($"R{n2}={v2}");
            foreach (var cast in k.GetProperty("casts").EnumerateArray())
            {
                var caster = r.All[cast[0].GetInt32()];
                map.State!.Current = caster;
                r.Memory.Party.CurrentIndex = cast[0].GetInt32();
                r.Spells.Aim = (cast[1][0].GetInt32(), cast[1][1].GetInt32());
                r.Spells.SotsbNumbers = new Queue<int>([cast[2].GetInt32()]);
                r.Effects.Cells.Spell = 115;
                r.Spells.Routine(115, caster);
            }
            var h = r.All[k.GetProperty("handler").GetInt32()];
            var node = h.Effects.Where(e => e[0] == 0x64).Skip(k.GetProperty("node").GetInt32()).FirstOrDefault()
                       ?? [0x64, 1, 0, (byte)k.GetProperty("param").GetInt32(), 1];
            int beads = r.Effects.SotsbClouds3.Count;
            var sound = new GoldBox.Core.Sound.SoundLog();
            map.State!.Sound = sound;
            r.Effects.CallHandler(0x64, h, node, k.GetProperty("removed").GetInt32() != 0);
            bool blew = r.Effects.SotsbClouds3.Count != beads;
            if (blew)
                blasts++;
            // tpov_00a4:325a: the damage tune (cue DS:19CC) first, once, only when the bead goes off (then the deaths'
            // body cues)
            if (sound.Calls.Count(x => x == "Damage") != (blew ? 1 : 0) || blew && sound.Calls[0] != "Damage")
                fails.Add($"case {n}: sound {string.Join(",", sound.Calls)}");
            var res = k.GetProperty("result");
            string what = $"case {n}";
            var cs = res.GetProperty("creatures");
            for (int i = 0; i < r.All.Count; i++)
            {
                var want = (byte[])before[i].Clone();
                foreach (var ch in cs[i].GetProperty("changed").EnumerateArray())
                    want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
                var have = r.All[i].Record;
                var diff = Enumerable.Range(0, Rec).Where(j => !Pointer(j) && have[j] != want[j]).ToList();
                if (diff.Count > 0)
                    fails.Add($"{what}: creature {i} bytes " + string.Join(" ", diff.Take(6).Select(j => $"{j:X}:{have[j]:X2}/{want[j]:X2}")));
                string effects = string.Join(" ", r.All[i].Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
                string wantEffects = string.Join(" ", cs[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
                if (effects != wantEffects)
                    fails.Add($"{what}: creature {i} effects {effects} vs {wantEffects}");
            }
            foreach (var f in FightDifferences(res, r, map, arenaBefore))
                fails.Add($"{what}: {f}");
            if (r.Rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{what}: seed " + string.Join(" | ", r.Effects.Diagnostics.Concat(r.Spells.Diagnostics)) +
                          " ev=" + string.Join(",", evs));
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ\n" + string.Join("\n", fails.Take(40)));
        Assert.True(n >= 100 && blasts >= 20, $"only {n} cases, {blasts} blasts");
    }

    /// <summary>The beads taken through the end of round's minute (s157, kind "clock"): the casts as the blast kind's,
    /// then the clock <c>tpov_010c:033b(1, 1)</c> once per round (the engine's <see cref="FightKit.WireClock"/> path,
    /// <see cref="CampTime.AdvanceOutsideCamp"/> removing a record with one minute left through its handler): the beads
    /// left after each round, the records, effects, RandSeed, arena and cloud lists match the program's.</summary>
    [OracleFact]
    public void A_bead_goes_off_through_the_end_of_round_minute()
    {
        var fails = new List<string>();
        int n = 0, blasts = 0;
        foreach (var k in Of("clock"))
        {
            var r = Build(k);
            var map = FightOn(k, r);
            r.Spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
            var arenaBefore = (byte[])map.Arena.Bytes.Clone();
            var before = r.All.Select(c => (byte[])c.Record.Clone()).ToList();
            foreach (var cast in k.GetProperty("casts").EnumerateArray())
            {
                var caster = r.All[cast[0].GetInt32()];
                map.State!.Current = caster;
                r.Memory.Party.CurrentIndex = cast[0].GetInt32();
                r.Spells.Aim = (cast[1][0].GetInt32(), cast[1][1].GetInt32());
                r.Spells.SotsbNumbers = new Queue<int>([cast[2].GetInt32()]);
                r.Effects.Cells.Spell = 115;
                r.Spells.Routine(115, caster);
            }
            // the end of round's first step (Fight.EndOfRoundSotsb → MinutePassed), as FightKit wires it for a fight
            var clock = new Fight(r.Memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), r.Rng.Next, null!,
                new GridGeometry()) { Sotsb = true, Program = FightProgram.Cotab };
            FightKit.WireClock(clock, r.Effects, new CampState());
            var beads = new List<int>();
            for (int t = 0; t < k.GetProperty("ticks").GetInt32(); t++)
            {
                int had = r.Effects.SotsbClouds3.Count;
                clock.MinutePassed!();
                beads.Add(r.Effects.SotsbClouds3.Count);
                blasts += had - r.Effects.SotsbClouds3.Count;
            }
            var res = k.GetProperty("result");
            string what = $"case {n}";
            string wantBeads = string.Join(",", res.GetProperty("beads").EnumerateArray().Select(b => b.GetInt32()));
            if (string.Join(",", beads) != wantBeads)
                fails.Add($"{what}: beads {string.Join(",", beads)} vs {wantBeads}");
            var cs = res.GetProperty("creatures");
            for (int i = 0; i < r.All.Count; i++)
            {
                var want = (byte[])before[i].Clone();
                foreach (var ch in cs[i].GetProperty("changed").EnumerateArray())
                    want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
                var have = r.All[i].Record;
                var diff = Enumerable.Range(0, Rec).Where(j => !Pointer(j) && have[j] != want[j]).ToList();
                if (diff.Count > 0)
                    fails.Add($"{what}: creature {i} bytes " + string.Join(" ", diff.Take(6).Select(j => $"{j:X}:{have[j]:X2}/{want[j]:X2}")));
                string effects = string.Join(" ", r.All[i].Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
                string wantEffects = string.Join(" ", cs[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
                if (effects != wantEffects)
                    fails.Add($"{what}: creature {i} effects {effects} vs {wantEffects}");
            }
            foreach (var f in FightDifferences(res, r, map, arenaBefore))
                fails.Add($"{what}: {f}");
            if (r.Rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{what}: seed " + string.Join(" | ", r.Effects.Diagnostics.Concat(r.Spells.Diagnostics)));
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ\n" + string.Join("\n", fails.Take(40)));
        Assert.True(n >= 35 && blasts >= 15, $"only {n} cases, {blasts} blasts");
    }

    /// <summary>Original bug, fixed: at casting level 16 or more the program packs level + 16 × number into the bead's
    /// effect param, so the handler (param ÷ 16) looks for another number and the bead never goes off; the engine keeps
    /// the level's low nibble (docs/re/original-bugs.md).</summary>
    [OracleFact]
    public void A_bead_cast_at_level_16_or_more_still_goes_off()
    {
        foreach (bool asProgram in new[] { true, false })
        {
            var k = Of("blast").First();
            var r = Build(k);
            var map = FightOn(k, r);
            r.Spells.SotsbBlastAsProgram = asProgram;
            r.Spells.UsingItem = false;
            var caster = r.All[0];
            caster[0x111] = 0;
            caster[0x115] = 0;
            caster[0x116] = 17; // magic-user level 17: casting level 17
            caster[0x11D] = 0;
            map.State!.Current = caster;
            r.Memory.Party.CurrentIndex = 0;
            r.Spells.Aim = map.Position(caster);
            r.Spells.SotsbNumbers = new Queue<int>([10]);
            r.Spells.Routine(115, caster);
            var node = caster.Effects.Single(e => e[0] == 0x64);
            Assert.Single(r.Effects.SotsbClouds3);
            r.Effects.CallHandler(0x64, caster, node, true);
            Assert.Equal(asProgram ? 1 : 0, r.Effects.SotsbClouds3.Count);
        }
    }

    /// <summary>Decided (user, s156): the program asks the delay for every caster, monsters too; an AI-run caster
    /// (the auto-combat byte) now takes 0 with no question, and the player's caster is still asked.</summary>
    [OracleFact]
    public void An_ai_casters_bead_goes_off_at_once_without_asking()
    {
        foreach (bool auto in new[] { true, false })
        {
            var k = Of("blast").First();
            var r = Build(k);
            var map = FightOn(k, r);
            r.Spells.UsingItem = false;
            r.Spells.SotsbBlastAsProgram = false; // the oracle's set-up builds the program's way
            r.Spells.SotsbNumbers = null;
            var caster = r.All[0];
            caster[CombatRules.AutoCombat] = (byte)(auto ? 1 : 0);
            map.State!.Current = caster;
            r.Memory.Party.CurrentIndex = 0;
            r.Spells.Aim = map.Position(caster);
            int asked = 0;
            r.Spells.SotsbAskDelay = _ => { asked++; return 30; };
            r.Spells.Routine(115, caster);
            Assert.Equal(auto ? 0 : 1, asked);
            Assert.Equal(auto ? 0 : 1, r.Effects.SotsbClouds3.Count); // at once: no bead left on the list
        }
    }

    /// <summary>Original bug, fixed: spell 56 (<c>tpov_0113:3f02</c>) deals HP − 1d4 as a byte, so a target with fewer
    /// hit points than the roll takes a wrapped number and dies; the engine deals nothing then (docs/re/original-bugs.md).
    /// </summary>
    [OracleFact]
    public void Spell_56_leaves_a_weak_target_standing()
    {
        foreach (var k in Of("routine").Where(c => c.GetProperty("spell").GetInt32() == 56).Take(6))
        {
            var r = Build(k);
            r.Spells.SotsbHarmAsProgram = false;
            r.Memory.Party.CurrentIndex = k.GetProperty("current").GetInt32();
            r.Effects.InCombat = false;
            var t = r.All[k.GetProperty("targets")[0].GetInt32()];
            t[0x1A5] = 0; // no magic resistance
            t[0x1B5] = 1;
            t[0x1A6] = 0;
            t[0x1A7] = 1;
            r.Spells.Targets.Clear();
            r.Spells.Targets.Add(t);
            r.Spells.Routine(56, r.All[k.GetProperty("current").GetInt32()]);
            Assert.Equal(1, t[0x1B5]);
            Assert.Equal(1, t[0x1A7]);
        }
    }
}
