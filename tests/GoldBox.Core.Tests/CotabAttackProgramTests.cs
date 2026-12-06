using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's attack (unit <c>tpov_008d</c>) against the program itself: the private fixture <c>cotab/attack-oracle.json</c>
/// (<c>tools/scripts/cotab_attack_oracle.py</c>, docs/re/cotab-fight.md "The attack") holds made-up records, items,
/// effects and combat maps run under emulation through the note <c>:194d</c>, the backstab <c>:28d7</c>, the damage
/// <c>:0192</c> and the whole attack <c>:19db</c> (with <c>:14eb</c>, <c>:0318</c>, <c>:1ced</c>, the roll, the map
/// removal). <see cref="Fight"/> on a <see cref="FightProgram.Cotab"/> fight must leave the same records, combat
/// records, cells, items, effects, logged calls and RandSeed.
/// </summary>
public class CotabAttackProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "attack-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/attack-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private static readonly Lazy<FightKit> Kit = new(() => PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!);
    private static readonly Lazy<List<JsonElement>> Cases = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        return doc.RootElement.GetProperty("cases").EnumerateArray().Select(e => e.Clone()).ToList();
    });

    private static IEnumerable<JsonElement> Of(string kind) => Cases.Value.Where(c => c.GetProperty("kind").GetString() == kind);

    /// <summary>Logs the triggers and the removals as the oracle does: [trig, creature, id], [rm, creature, id]. The
    /// oracle's scripted handlers: with <paramref name="knock"/> a hit's trigger (2, 3) takes the attacker out of play;
    /// with <paramref name="revive"/> trigger 0x0D puts the defender back in play.</summary>
    private sealed class Recorder(List<EclCharacter> all, List<string> log, bool knock = false, bool revive = false) : IFightEffects
    {
        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            int i = all.IndexOf(c);
            log.Add($"trig {i} {trigger}");
            if (i == 0 && trigger is 2 or 3 && knock)
                c[FightRules.InPlay] = 0;
            if (i == 1 && trigger == 0x0D && revive)
                c[FightRules.InPlay] = 1;
            if (Fight is not null && i >= 0)
            {
                int other = trigger == 0 ? Fight.Record(c).Other is { } o ? all.IndexOf(o) : -1 : -1;
                if (Blocks.Any(b => b[0] == i && b[1] == trigger && b[2] == other))
                {
                    fight.TargetBlocked = 1;
                    log.Add($"block {i} {trigger} {other}");
                }
            }
        }

        /// <summary>The oracle's scripted refusals of the can-target test: [creature, trigger, other] sets DS:6FB5.</summary>
        public List<int[]> Blocks { get; } = [];
        public Fight? Fight { get; set; }

        public void Removed(EclCharacter c, byte[] effect) => log.Add($"rm {all.IndexOf(c)} {effect[0]}");
    }

    internal sealed class Case
    {
        public required Fight Fight;
        public required CombatMap Map;
        public required List<EclCharacter> All;
        public required TurboPascalRandom Rng;
        public required List<string> Log;
    }

    internal static Case Build(JsonElement k)
    {
        var kit = Kit.Value;
        var map = new CombatMap(kit.Tables);
        Convert.FromHexString(k.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var all = k.GetProperty("records").EnumerateArray()
            .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x1A6, CreatureLayout.Cotab)).ToList();
        var places = k.GetProperty("places").EnumerateArray().ToList();
        for (int i = 0; i < places.Count; i++)
        {
            map.SetSlotCreature(i + 1, all[i]);
            map.SetSlotPosition(i + 1, places[i][0].GetInt32(), places[i][1].GetInt32());
            map.SetSlotSize(i + 1, places[i][2].GetInt32());
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var log = new List<string>();
        var memory = new EclMemory(profile: EclProfiles.Cotab13) { Party = new EclParty() };
        memory.Party.Members.AddRange(all);
        if (k.TryGetProperty("partyMod", out var pm))
        {
            memory.StoreRaw(Fight.CotabPartyThac0Cell, (ushort)pm.GetInt32());
            memory.StoreRaw(Fight.CotabMonsterThac0Cell, (ushort)k.GetProperty("monsterMod").GetInt32());
        }
        var recorder = new Recorder(all, log, k.TryGetProperty("knock", out var kn) && kn.GetBoolean(),
            k.TryGetProperty("revive", out var rv) && rv.GetBoolean());
        var fight = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(), map, recorder)
        {
            Program = FightProgram.Cotab,
        };
        recorder.Fight = fight;
        if (k.TryGetProperty("blocks", out var bl))
            recorder.Blocks.AddRange(bl.EnumerateArray().Select(b => b.EnumerateArray().Select(x => x.GetInt32()).ToArray()));
        fight.Recalculate = c => log.Add($"recalc {all.IndexOf(c)}");
        fight.State.Flight = _ => log.Add("flight");
        var combats = k.GetProperty("combats").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
            Convert.FromHexString(combats[i].GetString()!).AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(all[i]).Bytes);
        var effs = k.GetProperty("effects").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
            foreach (var id in effs[i].EnumerateArray())
                all[i].Effects.Add([(byte)id.GetInt32(), 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        if (k.TryGetProperty("items", out var items))
            foreach (var it in items.EnumerateArray())
                all[0].Items.Add(Convert.FromHexString(it.GetString()!));
        if (k.TryGetProperty("dsBefore", out var ds))
        {
            var s = fight.State;
            byte B(string a) => (byte)ds.GetProperty(a).GetInt32();
            s.PendingDamage = B("6FAE");
            s.DamageFlags = B("6FAF");
            s.DamageDice = B("6FB2");
            s.AttackRoll = (sbyte)B("6FB9");
            s.HitsMade[1] = B("6FBA");
            s.HitsMade[2] = B("6FBB");
            s.AttacksMade[0] = B("75F0");
            s.AttacksMade[1] = B("75F1");
            s.AttacksMade[2] = B("75F2");
            s.RoundLimit = B("75A8");
            s.TeamCount[0] = B("6FAA");
            s.TeamCount[1] = B("6FAB");
            s.RoundCounter = (byte)k.GetProperty("round").GetInt32();
        }
        return new Case { Fight = fight, Map = map, All = all, Rng = rng, Log = log };
    }

    internal static void Check(List<string> fails, int n, string what, object got, object want)
    {
        if (!Equals(got, want))
            fails.Add($"case {n} {what}: {got} vs {want}");
    }

    internal static void Done(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    /// <summary>Records and combat records after (combat bytes 0x0A–0x0D, the far pointer, are compared as
    /// <see cref="CombatRecord.Other"/>); the expected combat bytes may be adjusted by <paramref name="fixCombat"/>.</summary>
    internal static void CompareState(List<string> fails, int n, JsonElement c, Case k, Action<int, byte[]>? fixCombat = null)
    {
        var recs = c.GetProperty("records").EnumerateArray().ToList();
        var combats = c.GetProperty("combats").EnumerateArray().ToList();
        for (int i = 0; i < k.All.Count; i++)
        {
            var want = c.GetProperty("recordsAfter").TryGetProperty(i.ToString(), out var ra) ? ra.GetString()! : recs[i].GetString()!;
            var got = Convert.ToHexString(k.All[i].Record).ToLowerInvariant();
            // the item list's and the readied slots' far pointers (+0x14D–0x184) are the program's heap: the items are
            // compared as lists below
            got = got[..(2 * 0x14D)] + want[(2 * 0x14D)..(2 * 0x185)] + got[(2 * 0x185)..];
            if (i == 0 && c.TryGetProperty("readied", out var rd))
            {
                // the readied weapon (slot 0) as an index into the items after; an item the program unlinked (-2)
                // leaves the slot at the recalculation that follows, as Core's has
                int want0 = rd[0].GetInt32() is var w && w == -2 ? -1 : rd[0].GetInt32();
                var weapon = FightRules.Equipment(k.All[0], k.Fight.Items)[FightRules.SlotWeapon];
                int got0 = weapon is null ? -1 : k.All[0].Items.IndexOf(weapon);
                if (got0 != want0)
                    fails.Add($"case {n} readied weapon: {got0} vs {want0}");
            }
            if (got != want)
            {
                int at = Enumerable.Range(0, got.Length / 2).First(j => got.Substring(2 * j, 2) != want.Substring(2 * j, 2));
                fails.Add($"case {n} record {i}: first difference at +0x{at:X} ({got.Substring(2 * at, 2)} vs {want.Substring(2 * at, 2)})");
            }
            var wc = Convert.FromHexString(c.GetProperty("combatsAfter").TryGetProperty(i.ToString(), out var ca)
                ? ca.GetString()! : combats[i].GetString()!);
            var wcBefore = Convert.FromHexString(combats[i].GetString()!);
            fixCombat?.Invoke(i, wc);
            var gc = (byte[])k.Fight.Record(k.All[i]).Bytes.Clone();
            bool otherSet = wc.AsSpan(0x0A, 4).SequenceEqual(wcBefore.AsSpan(0x0A, 4)) == false;
            for (int b = 0x0A; b < 0x0E; b++)
                gc[b] = wc[b] = 0;
            if (!gc.AsSpan().SequenceEqual(wc))
                fails.Add($"case {n} combat {i}: {Convert.ToHexString(gc)} vs {Convert.ToHexString(wc)}");
            if (otherSet && k.Fight.Record(k.All[i]).Other is null)
                fails.Add($"case {n} combat {i}: +0x0A not set");
        }
    }

    internal static List<string> OracleLog(JsonElement c, bool fly = false) => c.GetProperty("log").EnumerateArray()
        .Select(e => e.EnumerateArray().Select(x => x.ToString()).ToList())
        .Where(e => e[0] is "trig" or "rm" or "recalc" or "flight" or "block" || (fly && e[0] == "fly"))
        .Select(e => e[0] == "flight" ? "flight" : string.Join(' ', e)).ToList();

    [OracleFact]
    public void Note_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Of("note"))
        {
            n++;
            var k = Build(c);
            k.Fight.NoteAttackDirection(k.All[0], k.All[1]);
            CompareState(fails, n, c, k);
        }
        Done(fails, n, 100);
    }

    [OracleFact]
    public void Backstab_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, yes = 0;
        foreach (var c in Of("backstab"))
        {
            n++;
            var k = Build(c);
            bool r = k.Fight.IsBackstabCotab(k.All[0], k.All[1]);
            yes += r ? 1 : 0;
            Check(fails, n, "result", r ? 1 : 0, c.GetProperty("result").GetInt32());
        }
        Done(fails, n, 100);
        Assert.True(yes > 0, "no backstab case");
    }

    [OracleFact]
    public void Damage_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Of("damage"))
        {
            n++;
            var k = Build(c);
            k.Fight.WeaponDamageCotab(k.All[0], k.All[1], c.GetProperty("phase").GetInt32());
            CompareCells(fails, n, c, k);
            Check(fails, n, "seed", k.Rng.Seed, c.GetProperty("seedAfter").GetUInt32());
            Check(fails, n, "log", string.Join("; ", k.Log), string.Join("; ", OracleLog(c)));
        }
        Done(fails, n, 100);
    }

    internal static void CompareCells(List<string> fails, int n, JsonElement c, Case k)
    {
        var ds = c.GetProperty("ds");
        var s = k.Fight.State;
        byte B(string a) => (byte)ds.GetProperty(a).GetInt32();
        Check(fails, n, "cells", string.Join(' ', s.PendingDamage, s.DamageFlags, s.DamageDice, (byte)s.AttackRoll,
                s.HitsMade[1], s.HitsMade[2], s.AttacksMade[0], s.AttacksMade[1], s.AttacksMade[2], s.RoundLimit,
                s.TeamCount[0], s.TeamCount[1]),
            string.Join(' ', B("6FAE"), B("6FAF"), B("6FB2"), B("6FB9"), B("6FBA"), B("6FBB"), B("75F0"), B("75F1"),
                B("75F2"), B("75A8"), B("6FAA"), B("6FAB")));
    }

    /// <summary>What an attack leaves besides the records: the DS cells, the bodies, the arena cells and slot sizes, the
    /// effects, the attacker's items, the treasure and the thrown item.</summary>
    internal static void CompareWorld(List<string> fails, int n, JsonElement c, Case k)
    {
        CompareCells(fails, n, c, k);
        Check(fails, n, "bodies", k.Map.Bodies.Count, c.GetProperty("ds").GetProperty("6EAB").GetInt32());
        // the arena cells and slot sizes (the body left by a party member, the icon removed)
        var cells = Convert.FromHexString(c.GetProperty("cells").GetString()!);
        foreach (var p in c.GetProperty("cellsAfter").EnumerateObject())
            cells[int.Parse(p.Name)] = (byte)p.Value.GetInt32();
        Check(fails, n, "arena", Convert.ToHexString(k.Map.Arena.Bytes.AsSpan(CombatArena.HeaderSize, 1250)), Convert.ToHexString(cells));
        var sizes = c.GetProperty("sizesAfter").EnumerateArray().Select(x => x.GetInt32()).ToList();
        Check(fails, n, "sizes", string.Join(' ', Enumerable.Range(1, sizes.Count).Select(k.Map.SlotSize)), string.Join(' ', sizes));
        // the effects and the attacker's items (the next pointers +0x2A–0x2D are the program's own)
        var effs = c.GetProperty("effectsAfter").EnumerateArray().ToList();
        for (int i = 0; i < k.All.Count; i++)
            Check(fails, n, $"effects {i}", string.Join(' ', k.All[i].Effects.Select(e => e[0])),
                string.Join(' ', effs[i].EnumerateArray().Select(x => x.GetInt32())));
        static string Item(byte[] b) { var x = (byte[])b.Clone(); x.AsSpan(0x2A, 4).Clear(); return Convert.ToHexString(x); }
        Check(fails, n, "items", string.Join(' ', k.All[0].Items.Select(Item)),
            string.Join(' ', c.GetProperty("itemsAfter").EnumerateArray().Select(x => Item(Convert.FromHexString(x.GetString()!)))));
        var treasure = c.GetProperty("treasure");
        Check(fails, n, "treasure", k.Fight.Encounter.TreasureItems.Count > 0 ? Item(k.Fight.Encounter.TreasureItems[0]) : "",
            treasure.ValueKind == JsonValueKind.Null ? "" : Item(Convert.FromHexString(treasure.GetString()!)));
        Check(fails, n, "thrown", k.Fight.Encounter.LastThrownItem is not null, c.GetProperty("thrownSet").GetBoolean());
    }

    /// <summary>
    /// <c>tpov_008d:19db</c> whole. The defender's facing: the program leaves an off-screen defender that turns facing
    /// away (+4), an original bug fixed here (docs/re/original-bugs.md), so for those cases the expected facing is
    /// turned back.
    /// </summary>
    [OracleFact]
    public void Attack_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, fixedFacing = 0, hits = 0, downs = 0;
        foreach (var c in Of("attack"))
        {
            n++;
            var k = Build(c);
            int ammoIx = c.GetProperty("ammo").GetInt32();
            var ammo = ammoIx >= 0 ? k.All[0].Items[ammoIx] : null;
            bool behind = c.GetProperty("behind").GetInt32() != 0;
            var combats = c.GetProperty("combats").EnumerateArray().ToList();
            byte flank = Convert.FromHexString(combats[1].GetString()!)[CombatRecord.FlankCount];
            bool offScreenTurn = c.GetProperty("view").GetInt32() == 0 && flank < 2 && !behind;
            var outcome = k.Fight.MakeAttack(k.All[0], k.All[1], behind, ammo);
            hits += outcome.AnyHit ? 1 : 0;
            downs += outcome.DefenderDown ? 1 : 0;
            CompareState(fails, n, c, k, (i, wc) =>
            {
                if (i == 1 && offScreenTurn)
                {
                    wc[CombatRecord.Facing] = (byte)((wc[CombatRecord.Facing] + 4) % 8);
                    fixedFacing++;
                }
            });
            CompareWorld(fails, n, c, k);
            Check(fails, n, "seed", k.Rng.Seed, c.GetProperty("seedAfter").GetUInt32());
            Check(fails, n, "log", string.Join("; ", k.Log), string.Join("; ", OracleLog(c)));
            Check(fails, n, "done", outcome.ActionsDone ? 1 : 0, c.GetProperty("done").GetInt32() != 0 ? 1 : 0);
        }
        Done(fails, n, 300);
        Assert.True(fixedFacing > 0 && hits > 0 && downs > 0, $"cases too narrow: {fixedFacing} {hits} {downs}");
    }

    /// <summary><c>tpov_00ed:25e0</c> with the target list <c>tpov_011c:08d8</c> (its cone and line tests, the sort
    /// <c>5460:0033</c>): <see cref="CombatMap.CountTargets"/> and <see cref="FightSearch.EnemiesNear"/>.</summary>
    [OracleFact]
    public void Targets_match_the_program()
    {
        var fails = new List<string>();
        int n = 0, some = 0;
        foreach (var c in Of("targets"))
        {
            n++;
            var k = Build(c);
            var me = k.All[c.GetProperty("me").GetInt32()];
            int range = c.GetProperty("range").GetInt32();
            int count = k.Map.CountTargets(me, range);
            some += count > 0 ? 1 : 0;
            Check(fails, n, "count", count, c.GetProperty("result").GetInt32());
            Check(fails, n, "list", string.Join(' ', k.Map.Targets.Select(t => $"{t.Slot},{t.Dist},{t.Dir}")),
                string.Join(' ', c.GetProperty("list").EnumerateArray().Select(e => string.Join(',', e.EnumerateArray().Select(x => x.GetInt32())))));
            Check(fails, n, "slots", string.Join(' ', k.Map.PotentialTargets),
                string.Join(' ', c.GetProperty("slots").EnumerateArray().Select(x => x.GetInt32())));
            Check(fails, n, "enemies", string.Join(' ', FightSearch.EnemiesNear(k.Fight, me, range).Select(x => k.All.IndexOf(x) + 1)),
                string.Join(' ', c.GetProperty("slots").EnumerateArray().Select(x => x.GetInt32())));
        }
        Done(fails, n, 100);
        Assert.True(some > n / 4, $"only {some} cases with targets");
    }

    /// <summary><c>tpov_008d:1143</c>, the can-target test (<see cref="MonsterAi.CanTarget"/>,
    /// <see cref="FightMoves.CanTarget"/>), with the oracle's scripted refusals.</summary>
    [OracleFact]
    public void CanTarget_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, yes = 0;
        foreach (var c in Of("cantarget"))
        {
            n++;
            for (int pass = 0; pass < 2; pass++)
            {
                var k = Build(c);
                int t = c.GetProperty("target").GetInt32();
                var target = t >= 0 ? k.All[t] : null;
                bool r = pass == 0 ? MonsterAi.CanTarget(k.Fight, k.All[0], target) : FightMoves.CanTarget(k.Fight, k.All[0], target);
                yes += r && pass == 0 ? 1 : 0;
                Check(fails, n, $"result {pass}", r ? 1 : 0, c.GetProperty("result").GetInt32());
                Check(fails, n, $"log {pass}", string.Join("; ", k.Log), string.Join("; ", OracleLog(c)));
                CompareState(fails, n, c, k);
            }
        }
        Done(fails, n, 100);
        Assert.True(yes > 0 && yes < n, $"cases too narrow: {yes} of {n}");
    }

    /// <summary><c>tpov_008d:3e44</c>, the target search (<see cref="MonsterAi.AcquireTarget"/>), with 1143, 25e0,
    /// 08d8 and the dice run by the program.</summary>
    [OracleFact]
    public void Search_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, found = 0;
        foreach (var c in Of("search"))
        {
            n++;
            var k = Build(c);
            int t0 = c.GetProperty("target0").GetInt32();
            k.Fight.Record(k.All[0]).Other = t0 >= 0 ? k.All[t0] : null;
            bool r = MonsterAi.AcquireTarget(k.Fight, k.All[0], c.GetProperty("range").GetInt32(),
                c.GetProperty("relaxed").GetInt32() != 0, c.GetProperty("new").GetInt32() != 0);
            found += r ? 1 : 0;
            Check(fails, n, "result", r ? 1 : 0, c.GetProperty("result").GetInt32());
            var other = k.Fight.Record(k.All[0]).Other;
            Check(fails, n, "target", other is null ? -1 : k.All.IndexOf(other), c.GetProperty("target").GetInt32());
            Check(fails, n, "line mode", k.Map.Arena.LineMode, (byte)c.GetProperty("lineMode").GetInt32());
            Check(fails, n, "seed", k.Rng.Seed, c.GetProperty("seedAfter").GetUInt32());
            Check(fails, n, "log", string.Join("; ", k.Log), string.Join("; ", OracleLog(c)));
        }
        Done(fails, n, 100);
        Assert.True(found > 0 && found < n, $"cases too narrow: {found} of {n}");
    }

    /// <summary><c>tpov_008d:0f3d</c>, the sweep (<see cref="SweepAttack.Try"/>), with the distance, 25e0, 08d8 and
    /// <c>tpov_0121:0caa</c> run by the program and its note and attack calls logged: the same calls, in order, with the
    /// attacker's attacks left (+0x19C) at each, and the same slot list.</summary>
    [OracleFact]
    public void Sweep_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, swept = 0;
        foreach (var c in Of("sweep"))
        {
            n++;
            var k = Build(c);
            var calls = new List<string>();
            k.Fight.AttackStarting += (a, d) => calls.Add($"attack {k.All.IndexOf(a)} {k.All.IndexOf(d)} {a[CreatureField.Attacks]}");
            var enemies = FightSearch.EnemiesNear(k.Fight, k.All[0], 1).Select(x => k.All.IndexOf(x) + 1).Order().ToList();
            bool r = SweepAttack.Try(k.Fight, k.All[0], k.All[1]);
            swept += r ? 1 : 0;
            Check(fails, n, "result", r ? 1 : 0, c.GetProperty("result").GetInt32());
            var want = c.GetProperty("log").EnumerateArray().Select(e => e.EnumerateArray().Select(x => x.ToString()).ToList())
                .Where(e => e[0] == "attack").Select(e => $"attack {e[1]} {e[2]} {e[3]}");
            Check(fails, n, "attacks", string.Join("; ", calls), string.Join("; ", want));
            // the enemies the sweep found (the program swaps the defender to the front of its slot list DS:75A9;
            // Core swaps a copy of FightSearch.EnemiesNear's)
            if (r)
                Check(fails, n, "enemies", string.Join(' ', enemies),
                    string.Join(' ', c.GetProperty("slots").EnumerateArray().Select(x => x.GetInt32()).Order()));
        }
        Done(fails, n, 100);
        Assert.True(swept > 0 && swept < n, $"cases too narrow: {swept} of {n}");
    }

    /// <summary><c>tpov_008d:3b25</c>'s key dispatch (read from the decompilation and the sets CS:0x3AE5 / CS:0x3B05):
    /// the cursor keys and the menu routine's digits go to the cursor walk.</summary>
    [Fact]
    public void Aim_keys_follow_the_program()
    {
        Assert.Equal(CotabAimCommand.Next, FightMenu.CotabAimKey((byte)'N', false));
        Assert.Equal(CotabAimCommand.Prev, FightMenu.CotabAimKey((byte)'P', false));
        Assert.Equal(CotabAimCommand.Manual, FightMenu.CotabAimKey((byte)'M', false));
        Assert.Equal(CotabAimCommand.Target, FightMenu.CotabAimKey((byte)'T', false));
        Assert.Equal(CotabAimCommand.Center, FightMenu.CotabAimKey((byte)'C', false));
        Assert.Equal(CotabAimCommand.Exit, FightMenu.CotabAimKey((byte)'E', false));
        Assert.Equal(CotabAimCommand.Exit, FightMenu.CotabAimKey(0, false));
        foreach (byte k in new byte[] { 0x47, 0x48, 0x49, 0x4B, 0x4D, 0x4F, 0x50, 0x51 })
            Assert.Equal(CotabAimCommand.Manual, FightMenu.CotabAimKey(k, true));
        // the digits through DS:279F: 1–4 and 6–9 walk; 5 (0x20) and the backslash (0x37) do nothing
        foreach (char d in "12346789")
        {
            var (k, ext) = FightMenu.CotabMenuRead((byte)d, 0);
            Assert.Equal(CotabAimCommand.Manual, FightMenu.CotabAimKey(k, ext));
        }
        Assert.Equal(CotabAimCommand.None, FightMenu.CotabAimKey(0x20, true));
        Assert.Equal(CotabAimCommand.None, FightMenu.CotabAimKey(0x37, true));
        Assert.Equal(CotabAimCommand.None, FightMenu.CotabAimKey((byte)'X', false));
    }
}
