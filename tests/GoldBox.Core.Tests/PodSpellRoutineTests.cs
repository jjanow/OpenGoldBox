using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD: the routines of DS:AB3E (tpov_00bb, docs/re/pod-spells.md section 5) not covered by
/// <see cref="PodSpellProgramTests"/>, each called alone outside a fight on made-up creatures by the program under
/// unicorn (<c>tools/scripts/pod_spell_routines_oracle.py</c>, private fixture
/// <c>pod/program-v1.10/spell_routines.json</c>). Each modelled id is pinned (<see cref="PinnedModelled"/>); a case whose
/// program run calls an effect handler body (tpov_00e2:00bd, lane F's tpov_007c) is compared only when Core reaches
/// the same call and then stops there, else listed; a case the emulation could not finish is listed with its error.
/// </summary>
public sealed class PodSpellRoutineTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "spell_routines.json");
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
                Skip = "needs the private fixture pod/program-v1.10/spell_routines.json";
        }
    }

    private const int Rec = 0x1FE;

    /// <summary>PoD Restoration tpov_00bb:4eb8 (spell 102) as the host wires it (<see cref="FightSpells.PodWire"/>):
    /// lane R's port on the program's data segment (recalc.json.gz); the program's class pass tpov_0102:02f5 and the
    /// experience tpov_0102:12d1 run untrapped in the oracle.</summary>
    private static void WireRestoration(FightSpells spells)
    {
        if (PodRecalcTests.ProgramDs.Value is { } ds)
        {
            var recalc = new PodRecalc(ds) { FaithfulAttackRate = true, ThiefDexAsProgram = true };
            var training = recalc.Training();
            spells.PodRestore = c => PodRestoration.Restore(c, training, recalc);
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() => JsonDocument.Parse(File.ReadAllText(File_!)));

    private static readonly Lazy<SpellTable> Table = new(() => SpellTable.FromBytes(
        Convert.FromHexString(Doc.Value.RootElement.GetProperty("table").GetProperty("spells").GetString()!), FightSpells.PodLastId));

    private static EclCharacter Load(JsonElement c)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), Rec, CreatureLayout.Pod);
        if (c.TryGetProperty("effects", out var efs))
            foreach (var e in efs.EnumerateArray())
            {
                var r = new byte[EclCharacter.EffectRecordSize];
                Convert.FromHexString(e.GetString()!).CopyTo(r, 0);
                x.Effects.Add(r);
            }
        return x;
    }

    /// <summary>PoD's spell table from DS:6518 as the handlers read it (lane F's handler oracle fixture).</summary>
    private static readonly Lazy<byte[]?> SpellTableBytes = new(() =>
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "handlers.json");
            if (File.Exists(p))
                return Convert.FromHexString(JsonDocument.Parse(File.ReadAllText(p)).RootElement.GetProperty("spellTable").GetString()!);
        }
        return null;
    });

    /// <summary>The ids whose routine reads the first target DS:AD3B without testing the count DS:AD3A (PoD
    /// tpov_00bb:203f, :2b20, :3c06, :3ced, :429b, :495e, :4bce, :4e3d, :5142, :54d9, :560d, :57b2, :58e3, :5bc7): on an empty list the program works on a stale pointer.</summary>
    private static readonly HashSet<int> NoCountTest = [12, 35, 59, 62, 76, 86, 93, 99, 104, 111, 113, 114, 117, 121];

    /// <summary>The ids whose routine Core runs and every compared case matches (s176 lane E2).</summary>
    private const string PinnedModelled =
        "1,2,3,10,12,13,14,21,23,26,27,35,36,37,39,40,41,43,46,48,49,51,55,56,57,58,59,60,62,63,67,70,71,73,75,76,78,79,81,82,84,85,86,89,92,93,94,96,98,99,102,104,105,106,107,108,109,110,111,112,113,114,116,117,120,121,123,125,126";

    /// <summary>A case's run in Core: the per-case differences, whether a handler body was reached.</summary>
    private static (List<string> Diffs, bool Handler, bool Modelled) Run(JsonElement k)
    {
        var all = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
        int sp = k.GetProperty("spell").GetInt32();
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var memory = new EclMemory(profile: EclProfiles.Pod110);
        Convert.FromHexString(k.GetProperty("area").GetString()!).CopyTo(memory.PodGlobals);
        var fx = new EffectHandlers(rng.Next) { Cotab = true, PodRolls = true, HealWrapsAsProgram = true, CurrentCharacter = () => all[0] };
        fx.List = () => all;
        var spells = new FightSpells(Table.Value, fx, rng.Next) { Pod = true, Cotab = true, PodMemory = memory };
        spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
        foreach (var t in k.GetProperty("targets").EnumerateArray())
            spells.Targets.Add(all[t.GetInt32()]);
        fx.Cells.Spell = (byte)sp;
        var log = new List<string>();
        // the handler bodies (PoD tpov_007c, lane F's PodEffects) run on this engine; a call out of them with no host
        // yet (EffectHandlers.Diagnostics "PoD handler call") leaves the case uncompared (listed)
        fx.Trigger(0, all[0], spells.PodState);
        var pod = fx.UsePodEngine();
        pod.Mode = 0;
        pod.SpellTable = SpellTableBytes.Value;
        spells.PodRecalc = (flag, c) => log.Add($"e2:186e {all.IndexOf(c)} {flag}");
        spells.PodHeal = (c, amount, flag) =>
        {
            log.Add($"e2:212c {all.IndexOf(c)} {amount} {flag}");
            return true;
        };
        WireRestoration(spells);
        var before = all.Select(c => (byte[])c.Record.Clone()).ToList();
        if (!FightSpells.PodModelled(sp))
            return ([], false, false);
        // 68 outside a fight: the program runs class 9 through the nil combat record (low memory), rule (b)
        if (sp is 68 or 103) // 103 writes the caster's nil combat record outside a fight
            return ([], true, true);
        // 79 / 81: the hold loop's last target counts as saved whatever the pick did (Curse's lost-last-target bug, fixed
        // only for a pick over its budget): replay the program's way
        spells.CotabAsProgram = sp is 79 or 81;
        try
        {
            spells.Routine(sp, all[0]);
        }
        catch (InvalidOperationException x) when (x.Message == "no combat record")
        {
            return ([], true, true); // a handler body reading the combat record (lane F's host: in a fight only)
        }
        catch (Exception x)
        {
            return ([$"{x.GetType().Name}: {x.Message}"], false, true);
        }
        var res = k.GetProperty("result");
        var diffs = new List<string>();
        // 59 on a first target already at Strength 21: the program's effect code is an unset byte (rule (b))
        if (sp == 59 && spells.Targets.Count > 0 && spells.Targets[0] is { } s59 && !(s59[0x10] < 0x15))
            return ([], true, true);
        // 35 on a first target with no class level: the program adds an unset byte (original bug, fixed)
        if (sp == 35 && spells.Targets.Count > 0 && spells.Targets[0] is { } s35 &&
            new[] { 0x151, 0x153, 0x154, 0x155, 0x156, 0x157 }.All(o => s35[o] == 0))
            return ([], true, true);
        // a routine with no count test run on an empty list works on the stale DS:AD3B (nil here: a creature index -2
        // in the oracle's log): a machine artifact, rule (b); Core does nothing
        if (k.GetProperty("targets").GetArrayLength() == 0 && (NoCountTest.Contains(sp) ||
            res.GetProperty("log").EnumerateArray().Any(x => x.GetString()!.StartsWith("e2:") && x.GetString()!.Contains(" -2 "))))
            return ([], true, true);
        if (pod.Diagnostics.Count > 0 || fx.Diagnostics.Any(d => d.StartsWith("PoD handler call") || d.StartsWith("no PoD handler") || d.Contains("not ported")))
            return ([], true, true);
        var cs = res.GetProperty("creatures");
        for (int i = 0; i < all.Count; i++)
        {
            var want = (byte[])before[i].Clone();
            foreach (var ch in cs[i].GetProperty("changed").EnumerateArray())
                want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
            var have = all[i].Record;
            var diff = Enumerable.Range(0, Rec).Where(j => j is < 0x143 or >= 0x147 && j is < 0x1E3 or >= 0x1E7 && have[j] != want[j]).ToList();
            if (diff.Count > 0)
                diffs.Add($"creature {i} bytes " + string.Join(" ", diff.Take(6).Select(j => $"{j:X}:{have[j]:X2}/{want[j]:X2}")));
            string effects = string.Join(" ", all[i].Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
            string wantEffects = string.Join(" ", cs[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
            if (effects != wantEffects)
                diffs.Add($"creature {i} effects {effects} vs {wantEffects}");
        }
        var fs = spells.PodState;
        if ((spells.PodTouchHigh ? 1 : 0) != res.GetProperty("a7e9").GetInt32() ||
            (byte)fs.AttackRoll != res.GetProperty("a7de").GetInt32() || fs.DamageDice != res.GetProperty("a7d6").GetInt32())
            diffs.Add($"A7E9 {spells.PodTouchHigh} A7DE {fs.AttackRoll} A7D6 {fs.DamageDice}");
        if (spells.PodA7DC != res.GetProperty("a7dc").GetInt32())
            diffs.Add($"DS:A7DC {spells.PodA7DC}");
        // the calls into lane R's routines (the recalculation tpov_00e2:186e, the heal :212c), trapped in the oracle
        var wantCalls = res.GetProperty("log").EnumerateArray().Select(x => x.GetString()!).Where(x => x.StartsWith("e2:")).ToList();
        if (!log.Where(x => x.StartsWith("e2:")).SequenceEqual(wantCalls))
            diffs.Add($"calls [{string.Join(",", log)}] vs [{string.Join(",", wantCalls)}]");
        if (rng.Seed != res.GetProperty("seedAfter").GetUInt32())
            diffs.Add($"seed {string.Join("|", all.Select(c => $"{c[0x1ED]}:{c[0x1A5]:X}:{c.Effects.Count}"))} T{string.Join(",", k.GetProperty("targets").EnumerateArray())} D[{string.Join(";", fx.Diagnostics.Concat(pod.Diagnostics).Take(3))}]");
        return (diffs, false, true);
    }

    /// <summary>PoD: every routine of DS:AB3E outside a fight against the program (tpov_00bb routines, see
    /// <see cref="FightSpells.PodRoutines"/>); the modelled ids pinned.</summary>
    [OracleFact]
    public void Routines_match_the_program_outside_a_fight()
    {
        var fails = new List<string>();
        var compared = new SortedDictionary<int, int>();
        var bad = new HashSet<int>();
        var handlerOnly = new SortedDictionary<int, int>();
        var withTargets = new SortedDictionary<int, int>();
        var errors = new SortedDictionary<int, int>();
        foreach (var k in Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == "routine"))
        {
            int sp = k.GetProperty("spell").GetInt32();
            if (k.GetProperty("result").TryGetProperty("error", out _))
            {
                errors[sp] = errors.GetValueOrDefault(sp) + 1;
                continue;
            }
            var (diffs, handler, modelled) = Run(k);
            if (!modelled)
                continue;
            if (handler && diffs.Count == 0)
            {
                handlerOnly[sp] = handlerOnly.GetValueOrDefault(sp) + 1;
                continue;
            }
            compared[sp] = compared.GetValueOrDefault(sp) + 1;
            if (k.GetProperty("targets").GetArrayLength() > 0)
                withTargets[sp] = withTargets.GetValueOrDefault(sp) + 1;
            if (diffs.Count > 0)
            {
                bad.Add(sp);
                fails.Add($"spell {sp} (tpov_00bb:{FightSpells.PodRoutines[sp]:x4}): " + string.Join("; ", diffs));
            }
        }
        var clean = compared.Keys.Where(x => !bad.Contains(x)).ToList();
        string summary = $"clean {string.Join(",", clean)}\nskipped {string.Join(",", handlerOnly.Select(x => $"{x.Key}:{x.Value}"))}\n" +
                         $"errors {string.Join(",", errors.Select(x => $"{x.Key}:{x.Value}"))}";
        Assert.True(fails.Count == 0, $"{fails.Count} differ ({string.Join(",", bad.Order())}):\n{summary}\n" + string.Join("\n", fails.Take(600)));
        // pinned: each id compared on at least 5 cases with a target list (28: its cases reach handler 0x17's call out of
        // lane F's host, listed)
        var pinned = clean.Where(x => withTargets.GetValueOrDefault(x) >= 5).ToList();
        Assert.True(PinnedModelled == string.Join(",", pinned), summary + "\npinned " + string.Join(",", pinned));
    }

    /// <summary>
    /// PoD tpov_00bb:121c, the cast outside a fight (<c>CampCast.RunFor</c>): the combat-only question (table byte 7 = 0:
    /// yes loses the memorised copy, an item's yes sets done), the announce, the pick (DS:AB3E entry 0, :10e6), the
    /// caster's invisibility (tpov_00e2:1568), the memorised copy (tpov_00ec:186d), DS:A7D5 and the routine, DS:A7DC = 0.
    /// Every id 1..126 four times on made-up parties; ids whose routine Core does not run (or whose run reaches a handler
    /// with no host yet) are listed, not compared.
    /// </summary>
    [OracleFact]
    public void The_cast_matches_tpov_00bb_121c_outside_a_fight()
    {
        var fails = new List<string>();
        int n = 0, skipped = 0, done = 0;
        foreach (var k in Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == "cast"))
        {
            var all = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
            int sp = k.GetProperty("spell").GetInt32(), cur = k.GetProperty("current").GetInt32();
            int rem = k.GetProperty("remembered").GetInt32(), member = k.GetProperty("member").GetInt32();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var memory = new EclMemory(profile: EclProfiles.Pod110);
            Convert.FromHexString(k.GetProperty("area").GetString()!).CopyTo(memory.PodGlobals);
            var fx = new EffectHandlers(rng.Next) { Cotab = true, PodRolls = true, CurrentCharacter = () => all[cur] };
            fx.List = () => all;
            var spells = new FightSpells(Table.Value, fx, rng.Next) { Pod = true, Cotab = true, PodMemory = memory };
            spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
            fx.Trigger(0, all[cur], spells.PodState);
            var pod = fx.UsePodEngine();
            pod.Mode = 0;
            pod.SpellTable = SpellTableBytes.Value;
            spells.PodRecalc = (_, _) => { };
            spells.PodHeal = (_, _, _) => true;
            WireRestoration(spells);
            spells.Globals.Ds6DB5 = rem >= 0 ? all[rem] : null;
            spells.CotabAsProgram = sp is 79 or 81;
            var before = all.Select(c => (byte[])c.Record.Clone()).ToList();
            bool yes = k.GetProperty("yes").GetInt32() != 0;
            var hooks = new CampCast.Hooks { CombatOnly = (_, _) => yes, PickMember = _ => member >= 0 ? all[member] : null };
            bool got = false;
            var res = k.GetProperty("result");
            CampCast.Outcome outcome;
            try
            {
                outcome = CampCast.RunFor(spells, all[cur], all, sp, k.GetProperty("announce").GetInt32() != 0, hooks, ref got);
            }
            catch (InvalidOperationException x) when (x.Message == "no combat record")
            {
                skipped++;
                continue;
            }
            // not modelled, a handler call with no host, a lane-R call (recalculation, heal) the oracle answered
            // differently, or a routine reading a stale list: listed, not compared
            if (outcome == CampCast.Outcome.NotModelled || pod.Diagnostics.Count > 0 ||
                fx.Diagnostics.Any(d => d.StartsWith("PoD handler call")) ||
                res.GetProperty("log").EnumerateArray().Any(x => x.GetString()!.StartsWith("e2:")) || sp is 68 or 103)
            {
                skipped++;
                continue;
            }
            done += got ? 1 : 0;
            var diffs = new List<string>();
            if ((got ? 1 : 0) != res.GetProperty("done").GetInt32())
                diffs.Add($"done {got} ({outcome})");
            var cs = res.GetProperty("creatures");
            for (int i = 0; i < all.Count; i++)
            {
                var want = (byte[])before[i].Clone();
                foreach (var ch in cs[i].GetProperty("changed").EnumerateArray())
                    want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
                var have = all[i].Record;
                var diff = Enumerable.Range(0, Rec).Where(j => j is < 0x143 or >= 0x147 && j is < 0x1E3 or >= 0x1E7 && have[j] != want[j]).ToList();
                if (diff.Count > 0)
                    diffs.Add($"creature {i} bytes " + string.Join(" ", diff.Take(6).Select(j => $"{j:X}:{have[j]:X2}/{want[j]:X2}")));
                string effects = string.Join(" ", all[i].Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
                string wantEffects = string.Join(" ", cs[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
                if (effects != wantEffects)
                    diffs.Add($"creature {i} effects {effects} vs {wantEffects}");
            }
            int remGot = spells.Globals.Ds6DB5 is { } r ? all.IndexOf(r) : -1;
            if (remGot != res.GetProperty("remembered").GetInt32())
                diffs.Add($"remembered {remGot}");
            if (fx.Cells.MultiTarget != res.GetProperty("a7dc").GetInt32())
                diffs.Add($"DS:A7DC {fx.Cells.MultiTarget}");
            if (rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                diffs.Add("seed");
            if (diffs.Count > 0)
                fails.Add($"case {n} spell {sp} ({outcome}): " + string.Join("; ", diffs));
            n++;
        }
        Assert.True(done > 60, $"{done} cast");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ ({skipped} listed):\n" + string.Join("\n", fails.Take(40)));
        Assert.True(n > 300, $"only {n} compared ({skipped} listed)");
    }

    private static int ItemClass(byte type) =>
        Doc.Value.RootElement.GetProperty("table").GetProperty("itemClasses")[type].GetInt32();

    private static (EclCharacter C, List<byte[]> Items) WithItems(JsonElement k)
    {
        var c = Load(k.GetProperty("creatures")[0]);
        foreach (var it in k.GetProperty("items").EnumerateArray())
            c.Items.Add(Convert.FromHexString(it.GetString()!));
        return (c, c.Items.ToList());
    }

    /// <summary>PoD tpov_00bb:09de's scroll modes 2, 3, 6 and 7 (<see cref="PodScrolls.List"/>, the rows <c>:0858</c> /
    /// <c>:095a</c>, the row builder <c>:0335</c>): the node list (headings by level, rows with or without the star), the
    /// ids DS:83BF, the items of the rows (DS:844C, count DS:8510) and the items after (identified: +0x35).</summary>
    [OracleFact]
    public void The_scroll_lists_match_tpov_00bb_09de()
    {
        var fails = new List<string>();
        int n = 0, rows = 0;
        foreach (var k in Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == "scroll"))
        {
            var (c, items) = WithItems(k);
            int mode = k.GetProperty("mode").GetInt32(), one = k.GetProperty("one").GetInt32();
            if (mode == 2 && one < 0)
                continue; // mode 2 with no item: the program reads a nil DS:AB3A (low memory), rule (b)
            var list = PodScrolls.List(mode, c, Table.Value, one >= 0 ? items[one] : null, ItemClass);
            var res = k.GetProperty("result");
            var nodes = new List<string>();
            foreach (var r in list)
            {
                if (r.HeadingLevel is int h)
                    nodes.Add($"h{h}");
                nodes.Add(r.Pending ? "r1" : "r0");
            }
            var want = res.GetProperty("nodes").EnumerateArray().Select(x => $"{x[0].GetString()}{x[1].GetInt32()}").ToList();
            var ids = res.GetProperty("ids").EnumerateArray().Take(list.Count).Select(x => x.GetInt32());
            var rowItems = res.GetProperty("rowItems").EnumerateArray().Select(x => x.GetInt32());
            var after = res.GetProperty("items").EnumerateArray().Select(x => x.GetString()!.Substring(0x35 * 2, 2));
            rows += list.Count;
            if (!nodes.SequenceEqual(want) || !list.Select(r => r.Spell).SequenceEqual(ids) ||
                !list.Select(r => items.IndexOf(r.Scroll!)).SequenceEqual(rowItems) ||
                !c.Items.Select(i => i[0x35].ToString("x2")).SequenceEqual(after))
                fails.Add($"case {n} mode {mode}: [{string.Join(" ", nodes)}] vs [{string.Join(" ", want)}]");
            n++;
        }
        Assert.True(rows > 100, $"{rows} rows");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(30)));
        Assert.True(n >= 200, $"only {n}");
    }

    /// <summary>PoD tpov_00bb:6c6b (<see cref="PodScrolls.Spend"/>): the item list after a scroll is read.</summary>
    [OracleFact]
    public void The_scroll_spend_matches_tpov_00bb_6c6b()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == "spend"))
        {
            var (c, items) = WithItems(k);
            PodScrolls.Spend(c, items[k.GetProperty("one").GetInt32()], k.GetProperty("spell").GetInt32());
            // the list link +0x2A..+0x2D is the program's own pointer: compared without it
            static string Strip(string hex) => hex[..(0x2A * 2)] + hex[(0x2E * 2)..];
            var got = c.Items.Select(i => Strip(Convert.ToHexString(i).ToLowerInvariant()));
            var want = k.GetProperty("result").GetProperty("items").EnumerateArray().Select(x => Strip(x.GetString()!));
            if (!got.SequenceEqual(want))
                fails.Add($"case {n}");
            n++;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(30)));
        Assert.True(n >= 100, $"only {n}");
    }

    /// <summary>PoD: the handler table DS:A7E6 after the spell-table builder tpov_00bb:6dfb points ids 0x53–0x55, 0x5A,
    /// 0x5B, 0x60 and 0x7C into tpov_00bb (<see cref="EffectHandlers.PodSpellUnitHandlers"/>), and lane F's engine
    /// reaches them through <c>PodEffects.SpellUnit</c>.</summary>
    [OracleFact]
    public void The_spell_unit_handlers_are_the_builders()
    {
        var hs = Doc.Value.RootElement.GetProperty("table").GetProperty("spellUnitHandlers").EnumerateObject()
            .ToDictionary(p => int.Parse(p.Name), p => $"tpov_00bb:{p.Value.GetInt32():x4}");
        Assert.Equal(hs.OrderBy(x => x.Key), EffectHandlers.PodSpellUnitHandlers.OrderBy(x => x.Key));
        var fx = new EffectHandlers(new TurboPascalRandom(1).Next) { Cotab = true, PodRolls = true };
        var pod = fx.UsePodEngine();
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod);
        foreach (var id in hs.Keys)
            pod.Handler((byte)id, c, new byte[9], false);
        Assert.DoesNotContain(pod.Diagnostics, d => d.StartsWith("no PoD handler"));
    }

    /// <summary>A spell unit on <paramref name="all"/> outside a fight as the routine test builds it (no fight, no host).</summary>
    private static (FightSpells Spells, List<string> Log) Rig(List<EclCharacter> all)
    {
        var rng = new TurboPascalRandom(12345);
        var memory = new EclMemory(profile: EclProfiles.Pod110);
        var fx = new EffectHandlers(rng.Next) { Cotab = true, PodRolls = true, CurrentCharacter = () => all[0] };
        fx.List = () => all;
        var spells = new FightSpells(Table.Value, fx, rng.Next) { Pod = true, Cotab = true, PodMemory = memory };
        fx.Trigger(0, all[0], spells.PodState);
        var pod = fx.UsePodEngine();
        pod.Mode = 0;
        pod.SpellTable = SpellTableBytes.Value;
        var log = new List<string>();
        spells.PodRecalc = (flag, c) => log.Add($"recalc {all.IndexOf(c)} {flag}");
        spells.Event += (c, sp, e) => log.Add($"event {all.IndexOf(c)} {e}");
        return (spells, log);
    }

    private static EclCharacter Blank()
    {
        var b = new byte[Rec];
        b[0x1EE] = 1;
        b[0xB2] = 20;
        b[0x1FC] = 10;
        return new EclCharacter(b, Rec, CreatureLayout.Pod);
    }

    /// <summary>PoD tpov_00bb:2f08 (39 Cure Disease, s186 read): the cure tpov_00bb:2c67 on the first target, 0x2B
    /// taking 0x2C and 0x1F with it and the recalculation tpov_00e2:186e(target, 0), then the routine's own line
    /// (Curse's tpov_00c2:30dc, run before, had no recalculation and no closing line).</summary>
    [OracleFact]
    public void Cure_disease_is_PoDs_tpov_00bb_2f08()
    {
        var t = Blank();
        foreach (byte id in new byte[] { 0x2B, 0x2C, 0x1F, 0x05 })
            EffectHandlers.AddEffect(t, id, 60, 0, false);
        var all = new List<EclCharacter> { Blank(), t };
        var (spells, log) = Rig(all);
        spells.Targets.Add(t);
        spells.Routine(39, all[0]);
        Assert.Null(EffectHandlers.FindEffect(t, 0x2B));
        Assert.Null(EffectHandlers.FindEffect(t, 0x2C));
        Assert.Null(EffectHandlers.FindEffect(t, 0x1F));
        Assert.NotNull(EffectHandlers.FindEffect(t, 0x05));
        Assert.Equal(["event 1 Other", "recalc 1 0", "event 1 Other"], log);
    }

    /// <summary>PoD tpov_00bb:617e (125) and :5142 (104) say their own tpov_00e2:0000 lines (CS:6175, CS:5127; s188 lane T):
    /// the status event runs with the key in EffectHandlers.StatusText, cleared afterwards.</summary>
    [OracleFact]
    public void The_slaying_routines_say_their_own_lines()
    {
        foreach (var (spell, key, status) in new[] { (125, "PodFx.tpov_00bb:6175", 6), (104, "PodFx.tpov_00bb:5127", 8) })
        {
            var t = Blank();
            var all = new List<EclCharacter> { Blank(), t };
            var (spells, _) = Rig(all);
            var seen = new List<(EffectEvent, string?)>();
            spells.Effects.Event += (_, e) => seen.Add((e, spells.Effects.StatusText));
            spells.Targets.Add(t);
            spells.Routine(spell, all[0]);
            Assert.Contains((EffectEvent.FallsDead, key), seen);
            Assert.Equal(status, t[0x1ED]);
            Assert.Null(spells.Effects.StatusText);
        }
    }

    /// <summary>PoD tpov_00bb:51d1 (105 Resurrection) says its own line DS:4025 + CS:51C5 by tpov_00ec:1b08(target,
    /// text, 10, 1) (s188 lane T): the event runs with FightSpells.PodLineText set, cleared afterwards.</summary>
    [OracleFact]
    public void Resurrection_says_its_own_line_tpov_00bb_51d1()
    {
        var t = Blank();
        t[0x1ED] = 6;
        t[0x1EE] = 0;
        t[0x18] = 10;
        t[0xAD] = 1;
        var all = new List<EclCharacter> { Blank(), t };
        var (spells, _) = Rig(all);
        var seen = new List<(EffectEvent, string?, bool)>();
        spells.Event += (_, _, e) => seen.Add((e, spells.PodLineText, spells.PodLinePause));
        spells.Targets.Add(t);
        spells.Routine(105, all[0]);
        Assert.Equal([(EffectEvent.Revived, "PodFx.ds:4025+PodFx.tpov_00bb:51c5", true)], seen);
        Assert.Null(spells.PodLineText);
    }

    /// <summary>PoD tpov_00bb:2581 (26 Slow Poison, s186 read): a poisoned (0x37) dead target at 0 hit points is
    /// brought back in play (status 0, in play 1, 1 hit point) and gets effect 0x0F; no handler 0x4E (Curse's).</summary>
    [OracleFact]
    public void Slow_poison_is_PoDs_tpov_00bb_2581()
    {
        var t = Blank();
        t[0x1ED] = 2;
        t[0x1EE] = 0;
        t[0x1FC] = 0;
        EffectHandlers.AddEffect(t, 0x37, 60, 0, false);
        var all = new List<EclCharacter> { Blank(), t };
        var (spells, _) = Rig(all);
        spells.Targets.Add(t);
        spells.Routine(26, all[0]);
        Assert.Equal(0, t[0x1ED]);
        Assert.Equal(1, t[0x1EE]);
        Assert.Equal(1, t[0x1FC]);
        Assert.NotNull(EffectHandlers.FindEffect(t, 0x0F));
    }
}
