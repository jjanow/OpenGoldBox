using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

public sealed partial class PodSpellProgramTests
{
    /// <summary>PoD's spell table from DS:6518 as the handlers read it (the handler oracle's private fixture).</summary>
    private static readonly Lazy<byte[]?> PodSpellTableBytes = new(() =>
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "handlers.json");
            if (File.Exists(p))
                return Convert.FromHexString(JsonDocument.Parse(File.ReadAllText(p)).RootElement.GetProperty("spellTable").GetString()!);
        }
        return null;
    });

    private static EclCharacter LoadWithEffects(JsonElement c)
    {
        var x = Load(c);
        if (c.TryGetProperty("effects", out var efs))
            foreach (var e in efs.EnumerateArray())
            {
                var r = new byte[EclCharacter.EffectRecordSize];
                Convert.FromHexString(e.GetString()!).CopyTo(r, 0);
                x.Effects.Add(r);
            }
        return x;
    }

    /// <summary>
    /// PoD: the plain routines of DS:AB3E (<see cref="FightSpells.PodPlain"/>) and those with their own damage or strength
    /// (<see cref="FightSpells.PodResolveRoutines"/>) run alone outside a fight, as the
    /// program's: the resolution tpov_00bb:0ed6, the saving throw tpov_00e2:12c9, the touch roll tpov_00e2:11c2 (the
    /// recalculation tpov_00ec:0ebf trapped in the oracle, not wired here), the effect add tpov_00e2:2039. Each
    /// creature's record bytes and effect records, and RandSeed, must be the program's.
    /// </summary>
    [OracleFact]
    public void Resolution_routines_match_tpov_00bb_0ed6()
    {
        var fails = new List<string>();
        int n = 0, skipped = 0;
        var seen = new HashSet<int>();
        foreach (var k in Of("routine"))
        {
            var all = k.GetProperty("creatures").EnumerateArray().Select(LoadWithEffects).ToList();
            int sp = k.GetProperty("spell").GetInt32();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var memory = new EclMemory(profile: EclProfiles.Pod110);
            Convert.FromHexString(k.GetProperty("area").GetString()!).CopyTo(memory.PodGlobals);
            var fx = new EffectHandlers(rng.Next) { Cotab = true, PodRolls = true, CurrentCharacter = () => all[0] };
            fx.List = () => all;
            var spells = new FightSpells(Table.Value, fx, rng.Next) { Pod = true, Cotab = true, PodMemory = memory };
            foreach (var t in k.GetProperty("targets").EnumerateArray())
                spells.Targets.Add(all[t.GetInt32()]);
            fx.Cells.Spell = (byte)sp;
            // the handler bodies (PoD tpov_007c, PodEffects) run on this engine; a call out of them with no host yet
            // (EffectHandlers.Diagnostics) leaves the case uncompared
            fx.Trigger(0, all[0], spells.PodState); // class 0 runs nothing: the engine's cells are the routine's (as in a fight)
            var pod = fx.UsePodEngine();
            pod.Mode = memory.PodGlobals[0x880C - 0x87F8];
            pod.SpellTable = PodSpellTableBytes.Value;
            var before = all.Select(c => (byte[])c.Record.Clone()).ToList();
            Assert.True(FightSpells.PodModelled(sp));
            spells.Routine(sp, all[0]);
            seen.Add(sp);
            if (fx.Diagnostics.Any(d => d.StartsWith("PoD handler call")))
            {
                skipped++;
                continue;
            }
            var res = k.GetProperty("result");
            var cs = res.GetProperty("creatures");
            for (int i = 0; i < all.Count; i++)
            {
                var want = (byte[])before[i].Clone();
                foreach (var ch in cs[i].GetProperty("changed").EnumerateArray())
                    want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
                var have = all[i].Record;
                var diff = Enumerable.Range(0, Rec).Where(j => j is < 0x143 or >= 0x147 && have[j] != want[j]).ToList();
                if (diff.Count > 0)
                    fails.Add($"case {n} spell {sp}: creature {i} bytes " + string.Join(" ", diff.Take(6).Select(j => $"{j:X}:{have[j]:X2}/{want[j]:X2}")));
                string effects = string.Join(" ", all[i].Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
                string wantEffects = string.Join(" ", cs[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
                if (effects != wantEffects)
                    fails.Add($"case {n} spell {sp}: creature {i} effects {effects} vs {wantEffects}");
            }
            // DS:A7E9 (the touch roll's high roll), DS:A7DE (its roll), DS:A7D6 (the damage dice's count)
            var fs = spells.PodState;
            if ((spells.PodTouchHigh ? 1 : 0) != res.GetProperty("a7e9").GetInt32() ||
                (byte)fs.AttackRoll != res.GetProperty("a7de").GetInt32() || fs.DamageDice != res.GetProperty("a7d6").GetInt32())
                fails.Add($"case {n} spell {sp}: A7E9 {spells.PodTouchHigh} A7DE {fs.AttackRoll} A7D6 {fs.DamageDice}");
            if (res.TryGetProperty("a7dc", out var a7) && spells.PodA7DC != a7.GetInt32())
                fails.Add($"case {n} spell {sp}: DS:A7DC {spells.PodA7DC}");
            if (rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n} spell {sp}: seed");
            n++;
        }
        Assert.Equal(47, seen.Count); // PoD 73 Dispel Evil tpov_00bb:412a added s176
        Assert.True(skipped == 0, $"{skipped} cases reach a handler call with no host");
        Done(fails, n, 615);
    }
}

public sealed partial class PodSpellProgramTests
{
    /// <summary>PoD tpov_00bb:10e6 (DS:AB3E entry 0, the pick outside a fight; <see cref="FightSpells.PodPick"/>) through
    /// <c>CampCast.PickFor</c>: done, the remembered target DS:9CE6 and the list DS:AD3A / DS:AD3B for every id 1..126,
    /// three times, the member pick answered from the case.</summary>
    [OracleFact]
    public void The_pick_matches_tpov_00bb_10e6()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("pick"))
        {
            var all = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
            int sp = k.GetProperty("spell").GetInt32(), cur = k.GetProperty("current").GetInt32();
            int rem = k.GetProperty("remembered").GetInt32(), member = k.GetProperty("member").GetInt32();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fx = new EffectHandlers(rng.Next) { Cotab = true, PodRolls = true, CurrentCharacter = () => all[cur] };
            var spells = new FightSpells(Table.Value, fx, rng.Next) { Pod = true, Cotab = true };
            spells.Globals.Ds6DB5 = rem >= 0 ? all[rem] : null;
            bool done = CampCast.PickFor(spells, sp, all[cur], all, _ => member >= 0 ? all[member] : null);
            var res = k.GetProperty("result");
            int Index(EclCharacter? c) => c is null ? -1 : all.IndexOf(c);
            var got = string.Join(",", spells.Targets.Select(Index));
            var want = string.Join(",", res.GetProperty("targets").EnumerateArray().Select(x => x.GetInt32()));
            if ((done ? 1 : 0) != res.GetProperty("done").GetInt32() || Index(spells.Globals.Ds6DB5) != res.GetProperty("remembered").GetInt32() || got != want)
                fails.Add($"case {n} spell {sp}: done {done} remembered {Index(spells.Globals.Ds6DB5)} targets {got} ({res})");
            n++;
        }
        Done(fails, n, 350);
    }
}

public sealed partial class PodSpellProgramTests
{
    /// <summary>PoD tpov_00e2:04dd, the class dispatch (<see cref="EffectHandlers.PodClasses"/>) with the per-id call
    /// :026d (auras outside a fight), the magic-resistance test :0406 and the immunity test :0487: the handler calls
    /// tpov_00e2:00bd (id, creature, node, removed; trapped in the oracle), DS:A7D1, DS:A7D8 and RandSeed.</summary>
    [OracleFact]
    public void The_class_dispatch_matches_tpov_00e2_04dd()
    {
        var fails = new List<string>();
        int n = 0, calls = 0;
        foreach (var k in Of("trigger"))
        {
            var all = k.GetProperty("creatures").EnumerateArray().Select(LoadWithEffects).ToList();
            int cur = k.GetProperty("current").GetInt32();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fx = new EffectHandlers(rng.Next) { Cotab = true, PodRolls = true, CurrentCharacter = () => all[cur] };
            fx.List = () => all;
            var spells = new FightSpells(Table.Value, fx, rng.Next) { Pod = true, Cotab = true };
            var log = new List<string>();
            fx.PodHandler = (id, c, node, removed) =>
            {
                int ci = all.IndexOf(c);
                int owner = all.FindIndex(x => x.Effects.Any(e => ReferenceEquals(e, node)));
                int ni = owner < 0 ? -2 : all[owner].Effects.FindIndex(e => ReferenceEquals(e, node));
                log.Add($"{id},{ci},{owner},{ni},{(removed ? 1 : 0)}");
            };
            fx.Cells.Spell = (byte)k.GetProperty("spell").GetInt32();
            fx.Cells.PendingEffect = (byte)k.GetProperty("pending").GetInt32();
            var st = new FightState { DamageFlags = (byte)k.GetProperty("element").GetInt32(),
                PendingDamage = (byte)k.GetProperty("damage").GetInt32() };
            int wordHigh = k.GetProperty("damage").GetInt32() & 0xFF00;
            fx.Trigger(k.GetProperty("class").GetInt32(), all[k.GetProperty("target").GetInt32()], st);
            var res = k.GetProperty("result");
            var want = res.GetProperty("calls").EnumerateArray()
                .Select(c => $"{c[0].GetInt32()},{c[1].GetInt32()},{c[2][0].GetInt32()},{c[2][1].GetInt32()},{c[3].GetInt32()}").ToList();
            calls += want.Count;
            // DS:A7D8 is a word, Core's cell a byte: the high byte only survives untouched
            int damage = st.PendingDamage == 0 && (res.GetProperty("damage").GetInt32() == 0) ? 0 : st.PendingDamage | wordHigh;
            if (!log.SequenceEqual(want) || fx.Cells.PendingEffect != res.GetProperty("pending").GetInt32() ||
                damage != res.GetProperty("damage").GetInt32() || rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n} class {k.GetProperty("class").GetInt32()}: calls [{string.Join(" ", log)}] pending {fx.Cells.PendingEffect} damage {damage} ({res})");
            n++;
        }
        Assert.True(calls > 50, $"{calls} handler calls");
        Done(fails, n, 550);
    }
}

public sealed partial class PodSpellProgramTests
{
    /// <summary>PoD tpov_00e2:12c9 (the saving throw): Curse's with the dance test (effect 0x76 sets the roll to 1); the
    /// answer, DS:A7D0, the class 0x0C handler calls (tpov_00e2:00bd trapped) and RandSeed.</summary>
    [OracleFact]
    public void The_saving_throw_matches_tpov_00e2_12c9()
    {
        var fails = new List<string>();
        int n = 0, dance = 0;
        foreach (var k in Of("save"))
        {
            var c = LoadWithEffects(k.GetProperty("creatures")[0]);
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fx = new EffectHandlers(rng.Next) { Cotab = true, PodRolls = true, CurrentCharacter = () => c };
            fx.List = () => [c];
            var calls = new List<int>();
            fx.PodHandler = (id, _, _, _) => calls.Add(id);
            bool got = fx.SavingThrow(c, k.GetProperty("type").GetInt32(), (sbyte)(byte)k.GetProperty("mod").GetInt32());
            if (EffectHandlers.FindEffect(c, EffectHandlers.PodDanceEffect) is not null)
                dance++;
            var res = k.GetProperty("result");
            var want = res.GetProperty("calls").EnumerateArray().Select(x => x.GetInt32()).ToList();
            if ((got ? 1 : 0) != res.GetProperty("answer").GetInt32() || fx.Cells.SaveRoll != res.GetProperty("roll").GetInt32() ||
                !calls.SequenceEqual(want) || rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n}: {got} roll {fx.Cells.SaveRoll} calls [{string.Join(",", calls)}] ({res})");
            n++;
        }
        Assert.True(dance > 80, $"{dance} dancers");
        Done(fails, n, 380);
    }
}
