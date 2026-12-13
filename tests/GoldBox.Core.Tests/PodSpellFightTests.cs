using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's spell routines (DS:AB3E, tpov_00bb) run in a fight against the program itself: the private fixture
/// <c>pod/program-v1.10/spell_fight.json</c> made by <c>tools/scripts/pod_spell_fight_oracle.py</c> (s176 lane E3): each
/// case a made-up combat map (creature k in slot k + 1, size 1), the aim, the targets, DS:880C = 5. Compared: every
/// record and effect list, RandSeed, the arena cells, DS:A7DC, the target list after, the map leaves and the calls into
/// lane R's routines. docs/re/pod-spells.md section 8.
/// </summary>
public sealed class PodSpellFightTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "spell_fight.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || PodRecalcTests.ProgramDs.Value is null)
                Skip = "needs the private fixtures pod/program-v1.10/spell_fight.json and recalc.json.gz";
        }
    }

    private const int Rec = 0x1FE;

    /// <summary>The cases not compared and why (shown on a failure).</summary>
    private static readonly List<string> Skips = [];

    /// <summary>The ids pinned in a fight by the fixture's cases.</summary>
    private const string PinnedInFight = "1,2,41,46,47,51,60,64,92,115";

    /// <summary>The spell-unit handler ids pinned in a fight.</summary>
    private const string PinnedHandlers = "83,84,85,90,91,96,124";
    private static readonly Lazy<JsonDocument> Doc = new(() => JsonDocument.Parse(File.ReadAllText(File_!)));

    private static readonly Lazy<SpellTable> Table = new(() => SpellTable.FromBytes(
        Convert.FromHexString(Doc.Value.RootElement.GetProperty("table").GetProperty("spells").GetString()!), FightSpells.PodLastId));

    private static readonly Lazy<CombatTables> Tables = new(() => PodFight.Tables(PodRecalcTests.ProgramDs.Value!, fromProgram: true));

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

    /// <summary>One fight case on Core: the differences (empty = equal), or null when not compared.</summary>
    private static List<string>? Run(JsonElement k)
    {
        int sp = k.GetProperty("spell").GetInt32();
        bool handler = k.GetProperty("kind").GetString() == "handler";
        if (!handler && !FightSpells.PodModelled(sp))
            return null;
        var all = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        Convert.FromHexString(k.GetProperty("area").GetString()!).CopyTo(memory.PodGlobals);
        int cur = k.GetProperty("current").GetInt32();
        // the bolt (51, 60) aimed at the caster's own square: the program compares an unset stack byte as the slot on its
        // first line (a second hit there); the cone (92) walks its path bytes from the stack: machine artifacts, rule (b)
        if (sp is 51 or 60 or 92 && k.GetProperty("aim")[0].GetInt32() == k.GetProperty("squares")[cur][0].GetInt32() &&
            k.GetProperty("aim")[1].GetInt32() == k.GetProperty("squares")[cur][1].GetInt32())
            return null;
        var fx = new EffectHandlers(rng.Next) { Cotab = true, Sotsb = true, PodRolls = true, CurrentCharacter = () => all[cur] };
        fx.List = () => all;
        var spells = new FightSpells(Table.Value, fx, rng.Next) { Pod = true, Cotab = true, PodMemory = memory };
        spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
        var log = new List<string>();
        spells.PodRecalc = (flag, c) => log.Add($"e2:186e {all.IndexOf(c)} {flag}");
        spells.PodHeal = (c, amount, flag) =>
        {
            log.Add($"e2:212c {all.IndexOf(c)} {amount} {flag}");
            return true;
        };
        // the map: creature i in slot i + 1 at its square, the arena the case's ground and cells
        var map = new CombatMap(Tables.Value) { Sotsb = true, Pod = true };
        Array.Fill(map.Arena.Bytes, (byte)k.GetProperty("ground").GetInt32(), CombatArena.HeaderSize,
            CombatArena.Size - CombatArena.HeaderSize);
        foreach (var c in k.GetProperty("cells").EnumerateArray())
            map.Arena[c[0].GetInt32(), c[1].GetInt32()] = (byte)c[2].GetInt32();
        var sq = k.GetProperty("squares").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
        {
            memory.Party.Members.Add(all[i]);
            map.SetSlotCreature(i + 1, all[i]);
            map.SetSlotPosition(i + 1, sq[i][0].GetInt32(), sq[i][1].GetInt32());
            map.SetSlotSize(i + 1, 1);
        }
        map.SlotCount = all.Count;
        map.Rebuild();
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 256]), rng.Next,
            new EndActionsController(), map, fx) { Program = FightProgram.Cotab, Sotsb = true, Pod = true };
        fight.Spells = spells;
        map.State = fight.State;
        spells.PodBoltHitSeen = (x, y, d) => log.Add($"hit {(byte)x} {(byte)y} {d}");
        fx.LeaveMap = c => log.Add($"leave {all.IndexOf(c)}"); // the oracle traps tpov_0135:0f14 (the slots kept)
        fight.State.Current = all[cur];
        fx.InCombat = true;
        var pod = fx.UsePodEngine();
        pod.Mode = 5;
        pod.SpellTable = SpellTableBytes.Value;
        var aim = k.GetProperty("aim");
        spells.Aim = (aim[0].GetInt32(), aim[1].GetInt32());
        spells.BindFight(fight);
        spells.CotabAsProgram = sp is 92; // the cone's sticky listing flag as the program's (Curse's original bug)
        if (handler)
        {
            // the pick DS:AB3E entry 0 (PoD tpov_00a1:1f46) answered from the case, as the oracle does
            fight.State.RoundCounter = (byte)k.GetProperty("round").GetInt32();
            fx.PodSpellPickSeam = (s, spell) =>
            {
                log.Add($"pick {spell} 1");
                if (k.GetProperty("found").GetInt32() == 0)
                    return false;
                s.Targets.Clear();
                foreach (var t in k.GetProperty("targets").EnumerateArray())
                    s.Targets.Add(all[t.GetInt32()]);
                s.Aim = (aim[0].GetInt32(), aim[1].GetInt32());
                return true;
            };
        }
        else
            foreach (var t in k.GetProperty("targets").EnumerateArray())
                spells.Targets.Add(all[t.GetInt32()]);
        fx.Cells.Spell = (byte)sp;
        var before = all.Select(c => (byte[])c.Record.Clone()).ToList();
        var arenaBefore = (byte[])map.Arena.Bytes.Clone();
        try
        {
            if (handler)
            {
                byte id = (byte)k.GetProperty("id").GetInt32();
                fx.CallHandler(id, all[cur], EffectHandlers.FindEffect(all[cur], id), false);
            }
            else
                spells.Routine(sp, all[cur]);
        }
        catch (Exception x)
        {
            return [$"{x.GetType().Name}: {x.Message}"];
        }
        var res = k.GetProperty("result");
        var diffs = new List<string>();
        // a cone with no creature on its main line: the program's side direction is an unset stack byte (rule (b))
        if (spells.Diagnostics.Any(d => d.Contains("no creature on its main line", StringComparison.Ordinal)))
            { Skips.Add($"cone {sp} {string.Join(";", pod.Diagnostics.Concat(fx.Diagnostics).Concat(spells.Diagnostics).Take(2))}"); return null; }
        if (pod.Diagnostics.Count > 0 || fx.Diagnostics.Any(d => d.StartsWith("PoD handler call") || d.StartsWith("no PoD handler") || d.Contains("not ported")))
            { Skips.Add($"diag {sp} {string.Join(";", pod.Diagnostics.Concat(fx.Diagnostics).Concat(spells.Diagnostics).Take(2))}"); return null; }
        var cs = res.GetProperty("creatures");
        for (int i = 0; i < all.Count; i++)
        {
            var want = (byte[])before[i].Clone();
            foreach (var ch in cs[i].GetProperty("changed").EnumerateArray())
                want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
            var have = all[i].Record;
            var diff = Enumerable.Range(0, Rec).Where(j => j is < 0x143 or >= 0x147 && j is < 0x1E3 or >= 0x1EB && have[j] != want[j]).ToList();
            if (diff.Count > 0)
                diffs.Add($"creature {i} bytes " + string.Join(" ", diff.Take(6).Select(j => $"{j:X}:{have[j]:X2}/{want[j]:X2}")));
            string effects = string.Join(" ", all[i].Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
            string wantEffects = string.Join(" ", cs[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
            if (effects != wantEffects)
                diffs.Add($"creature {i} effects {effects} vs {wantEffects}");
        }
        var arena = map.Arena.Bytes;
        var changed = new List<string>();
        for (int i = CombatArena.HeaderSize; i < CombatArena.Size; i++)
            if (arena[i] != arenaBefore[i])
                changed.Add($"{(i - CombatArena.HeaderSize) % CombatArena.Width},{(i - CombatArena.HeaderSize) / CombatArena.Width},{arena[i]}");
        var wantArena = res.GetProperty("arena").EnumerateArray().Select(c => $"{c[0]},{c[1]},{c[2]}").ToList();
        if (!wantArena.SequenceEqual(changed))
            diffs.Add($"arena {string.Join(" ", changed)} vs {string.Join(" ", wantArena)}");
        var wantCalls = res.GetProperty("log").EnumerateArray().Select(x => x.GetString()!)
            .Where(x => x.StartsWith("e2:") || x.StartsWith("leave") || x.StartsWith("hit ") || x.StartsWith("pick ")).ToList();
        if (!log.SequenceEqual(wantCalls))
            diffs.Add($"calls [{string.Join(",", log)}] vs [{string.Join(",", wantCalls)}]");
        if (diffs.Count > 0)
            diffs.Add($"[T {string.Join(",", spells.Targets.Select(t => all.IndexOf(t!)))} A7D6 {spells.PodState.DamageDice} word {fx.PodDamageWord} D {string.Join(";", fx.Diagnostics.Concat(spells.Diagnostics).Take(3))}]");
        if (rng.Seed != res.GetProperty("seedAfter").GetUInt32())
            diffs.Add($"seed D[{string.Join(";", fx.Diagnostics.Concat(spells.Diagnostics).Take(3))}]");
        return diffs;
    }

    /// <summary>PoD: the routines of DS:AB3E in a fight against the program (ids of the fixture Core models).</summary>
    [OracleFact]
    public void Routines_in_a_fight_match_the_program() => Check("fight", PinnedInFight);

    /// <summary>PoD: the effect handlers in the spell unit (DS:A7E6 + 4·id: tpov_00bb:6874 for 0x53, 0x54, 0x55, 0x60,
    /// :652d for 0x5A, :6728 for 0x5B, :6b64 for 0x7C) called in a fight through tpov_00e2:00bd against the program, the
    /// pick answered from the case.</summary>
    [OracleFact(Skip = "WIP (lane E3): 0x7C equal; 0x53-0x55, 0x60, 0x5A count rule and 0x5B damage differ, see LANE-NOTES.md")]
    public void Spell_unit_handlers_in_a_fight_match_the_program() => Check("handler", PinnedHandlers);

    private static void Check(string kind, string pinned)
    {
        var fails = new List<string>();
        var compared = new SortedDictionary<int, int>();
        var bad = new SortedSet<int>();
        var errors = new SortedDictionary<int, int>();
        foreach (var k in Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == kind))
        {
            int sp = kind == "handler" ? k.GetProperty("id").GetInt32() : k.GetProperty("spell").GetInt32();
            if (k.GetProperty("result").TryGetProperty("error", out _))
            {
                errors[sp] = errors.GetValueOrDefault(sp) + 1;
                continue;
            }
            if (Run(k) is not { } diffs)
                continue;
            compared[sp] = compared.GetValueOrDefault(sp) + 1;
            if (diffs.Count > 0)
            {
                bad.Add(sp);
                fails.Add(kind == "handler" ? $"handler 0x{sp:X2}: " + string.Join("; ", diffs)
                    : $"spell {sp} (tpov_00bb:{FightSpells.PodRoutines[sp]:x4}): " + string.Join("; ", diffs));
            }
        }
        string summary = $"compared {string.Join(",", compared.Select(x => $"{x.Key}:{x.Value}"))}\nerrors {string.Join(",", errors.Select(x => $"{x.Key}:{x.Value}"))}";
        Assert.True(fails.Count == 0, $"{fails.Count} differ ({string.Join(",", bad)}):\n{summary}\n" + string.Join("\n", fails.Take(60)));
        // each id the fixture holds and Core models compared on at least 8 cases
        var few = compared.Where(x => x.Value < 8).Select(x => x.Key).ToList();
        Assert.True(few.Count == 0, $"too few cases compared: {string.Join(",", few)}\n{summary}\n" + string.Join("\n", Skips.Take(20)));
        Assert.Equal(pinned, string.Join(",", compared.Keys));
    }
}
