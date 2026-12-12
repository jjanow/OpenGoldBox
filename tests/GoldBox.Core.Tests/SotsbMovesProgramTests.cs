using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's step routines on a real map against the program under emulation (<c>sotsb_round_oracle.py --free /
/// --guards / --flee</c>, private fixtures <c>round-free.json</c>, <c>round-guards.json</c>, <c>round-flee.json</c>):
/// the free attacks <c>tpov_00c9:0902</c> (<see cref="FightMoves.FreeAttacksSotsb"/>), the guards <c>:060e</c>
/// (<see cref="FightMoves.GuardsAttack"/>) and the flee <c>:0d3b</c> (<see cref="FightMoves.FleeSotsb"/>).
/// </summary>
public partial class SotsbMovesProgramTests
{
    private const int Rec = 0x1B7;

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

    public sealed class MovesFactAttribute : FactAttribute
    {
        public MovesFactAttribute()
        {
            if (Find("round-free.json") is null || Find("round-guards.json") is null || Find("round-flee.json") is null)
                Skip = "needs the private fixtures sotsb/program-v1.30/round-free.json, round-guards.json, round-flee.json";
        }
    }

    public sealed class TargetFactAttribute : FactAttribute
    {
        public TargetFactAttribute()
        {
            if (Find("round-target.json") is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-target.json";
        }
    }

    private sealed class AskChooser(bool answer, List<string> log) : IFightMenuChooser
    {
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => throw new InvalidOperationException();
        public DoneCommand ChooseDone(FightMenu menu, IReadOnlyList<DoneCommand> entries) => throw new InvalidOperationException();
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => throw new InvalidOperationException();
        public AimKey ChooseAim(FightMenu menu, AimView view) => throw new InvalidOperationException();
        public bool ConfirmFlee(FightMenu menu) => throw new InvalidOperationException();
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => throw new InvalidOperationException();
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally)
        {
            log.Add("ask");
            return answer;
        }
        public void Notice(FightNotice notice, EclCharacter? who) => log.Add("line");
    }

    public sealed class PickFactAttribute : FactAttribute
    {
        public PickFactAttribute()
        {
            if (Find("round-pick.json") is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-pick.json";
        }
    }

    public sealed class AttackFactAttribute : FactAttribute
    {
        public AttackFactAttribute()
        {
            if (Find("round-attack.json") is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-attack.json";
        }
    }

    public sealed class SwallowFactAttribute : FactAttribute
    {
        public SwallowFactAttribute()
        {
            if (Find("round-swallow.json") is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-swallow.json";
        }
    }

    private sealed class Rig : IFightEffects
    {
        public required Fight Fight;
        public required List<EclCharacter> All;
        public required List<string> Log;
        public HashSet<int> Block = [];
        public Action<EclCharacter, bool>? Terrain;
        private int _calls;

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            Log.Add($"trig {trigger} {All.IndexOf(c)}");
            if (trigger == 1 && Block.Contains(_calls++))
                fight.TargetBlocked = 1;
        }

        public void Removed(EclCharacter c, byte[] effect) { }
    }

    private static (Rig Rig, FightMoves Moves, TurboPascalRandom Rng) Build(JsonElement k)
    {
        var log = new List<string>();
        var poked = Convert.FromHexString(k.GetProperty("tables").GetString()!);
        var terrain = new byte[66 * CombatTables.TerrainEntrySize];
        poked.AsSpan(0, Math.Min(poked.Length, terrain.Length - 4)).CopyTo(terrain.AsSpan(4));
        var tables = new CombatTables(terrain, poked.AsSpan(0x70, 64).ToArray(), new byte[16], new byte[16], new byte[4],
            new byte[8], new byte[8], new byte[60]);
        var map = new CombatMap(tables) { Sotsb = true };
        byte b = (byte)k.GetProperty("base").GetInt32();
        for (int y = 0; y < CombatArena.Height; y++)
            for (int x = 0; x < CombatArena.Width; x++)
                map.Arena[x, y] = b;
        if (k.TryGetProperty("cells", out var cells))
            foreach (var cell in cells.EnumerateArray())
                map.Arena[cell[0].GetInt32(), cell[1].GetInt32()] = (byte)cell[2].GetInt32();
        var table = new byte[16 * 128];
        foreach (var e in k.GetProperty("item_table").EnumerateObject())
            Convert.FromHexString(e.Value.GetString()!).CopyTo(table, 16 * int.Parse(e.Name));
        var memory = new EclMemory(profile: EclProfiles.Sotsb13) { Party = new EclParty { CurrentIndex = 0 } };
        var all = new List<EclCharacter>();
        var creatures = k.GetProperty("creatures").EnumerateArray().ToList();
        map.SlotCount = creatures.Count;
        for (int i = 0; i < creatures.Count; i++)
        {
            var cr = creatures[i];
            var c = new EclCharacter(Convert.FromHexString(cr.GetProperty("record").GetString()!), Rec, CreatureLayout.Sotsb);
            foreach (var e in cr.GetProperty("effects").EnumerateArray())
                c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            foreach (var it in cr.GetProperty("items").EnumerateArray())
                c.Items.Add(Convert.FromHexString(it.GetString()!));
            all.Add(c);
            memory.Party.Members.Add(c);
            var at = cr.GetProperty("at");
            map.SetSlotCreature(i + 1, c);
            map.SetSlotPosition(i + 1, at[0].GetInt32(), at[1].GetInt32());
            map.SetSlotSize(i + 1, at[2].GetInt32());
        }
        map.Rebuild();
        memory.Write(FightRules.CotabPartyMoveCell, (ushort)k.GetProperty("party_move").GetInt32());
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        Rig? rig = null;
        var effects = new LazyEffects(() => rig!);
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(table), rng.Next, new EndActionsController(),
            map, effects) { Sotsb = true, Program = FightProgram.Cotab };
        rig = new Rig { Fight = fight, All = all, Log = log };
        foreach (var v in k.GetProperty("block").EnumerateArray())
            rig.Block.Add(v.GetInt32());
        for (int i = 0; i < all.Count; i++)
            Convert.FromHexString(creatures[i].GetProperty("combat").GetString()!).AsSpan(0, CombatRecord.Size)
                .CopyTo(fight.Record(all[i]).Bytes);
        int attacks = 0;
        int kill = k.TryGetProperty("kill", out var kv) && kv.ValueKind == JsonValueKind.Number ? kv.GetInt32() : -1;
        var moves = new FightMoves(map);
        moves.SotsbAttackSeam = (a, d, behind) =>
        {
            if (!behind)
                log.Add($"note {all.IndexOf(d)} {all.IndexOf(a)}");
            log.Add($"attack {all.IndexOf(a)} {all.IndexOf(d)} {(behind ? 1 : 0)} {fight.Record(a)[CombatRecord.AttackPhase]}");
            if (++attacks == kill)
                all[0][FightRules.InPlay] = 0;
        };
        fight.Moves = moves;
        fight.PanelShown = _ => log.Add("panel");
        // the flee's lines: away, tpov_0145:12e5's line (tpov_0151:173f); not away, tpov_0151:16e3
        fight.State.FleeMessage = (c, away) => log.Add(away ? $"line {all.IndexOf(c)}" : "print");
        return (rig, moves, rng);
    }

    private sealed class LazyEffects(Func<Rig> rig) : IFightEffects
    {
        public void Trigger(int trigger, EclCharacter c, FightState fight) => rig().Trigger(trigger, c, fight);
        public void TerrainCotab(EclCharacter c, FightState fight, bool moved) => rig().Terrain?.Invoke(c, moved);
        public void Removed(EclCharacter c, byte[] effect) { }
    }

    private static List<string> ProgramLog(JsonElement k) => k.GetProperty("log").EnumerateArray()
        .Select(e => string.Join(" ", e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetInt32().ToString())))
        .ToList();

    private static void Compare(string fixture, Action<Rig, FightMoves, JsonElement> run, Func<JsonElement, string, bool> counts,
        string what, bool combats = true, bool movement = false)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find(fixture)!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (rig, moves, rng) = Build(k);
            run(rig, moves, k);
            var want = ProgramLog(k);
            if (!want.SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}] != [{string.Join(", ", want)}]");
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            var after = k.GetProperty("records_after").EnumerateArray().ToList();
            var cafter = k.GetProperty("combat_after").EnumerateArray().Select(v => v.GetString()).ToList();
            for (int i = 0; i < rig.All.Count; i++)
            {
                var c = rig.All[i];
                if (combats)
                {
                    // +0x0A..+0x0D: the target pointer (the engine's CombatRecord.Other; the oracle's trapped attack
                    // writes it, the free attacks put it back, the guards do not): not compared
                    string got = Mask(Convert.ToHexString(rig.Fight.Record(c).Bytes).ToLowerInvariant());
                    if (got != Mask(cafter[i]!))
                        fails.Add($"case {n}: creature {i} combat {got} != {cafter[i]}");
                    foreach (var f in new[] { 0x1AD, 0x1AE })
                        if (c.Record[f] != after[i].GetProperty(f.ToString("X")).GetInt32())
                            fails.Add($"case {n}: creature {i} record {f:X}");
                }
                if (movement && c.Record[0x1B6] != after[i].GetProperty("1B6").GetInt32())
                    fails.Add($"case {n}: creature {i} movement {c.Record[0x1B6]} != {after[i].GetProperty("1B6").GetInt32()}");
            }
        }
        int hits = doc.RootElement.GetProperty("cases").EnumerateArray().Count(k => counts(k, what));
        Assert.True(n >= 600 && hits > 100, $"{n} cases, {hits} with {what}");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }

    private static string Mask(string hex) => hex[..20] + "00000000" + hex[28..];

    private static bool Has(JsonElement k, string what) =>
        k.GetProperty("log").EnumerateArray().Any(e => e[0].GetString() == what);

    [MovesFact]
    public void The_free_attacks_match_tpov_00c9_0902() =>
        Compare("round-free.json", (r, m, k) => m.FreeAttacksSotsb(r.Fight, r.All[0], k.GetProperty("dir").GetInt32()),
            Has, "attack");

    [MovesFact]
    public void The_guards_match_tpov_00c9_060e() =>
        Compare("round-guards.json", (r, m, k) => m.GuardsAttack(r.Fight, r.All[0]), Has, "attack");

    [MovesFact]
    public void The_flee_matches_tpov_00c9_0d3b() =>
        Compare("round-flee.json", (r, m, k) =>
        {
            m.FleeSotsb(r.Fight, r.All[0]);
            // tpov_0145:12e5, :2dec and :13e9 ran in the oracle: the mover's status, in play, HP, side, icon size, effects
            var c = r.All[0];
            var want = k.GetProperty("mover").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var got = new[] { 0x1A6, 0x1A7, 0x1B5, 0x1A8 }.Select(o => (int)c.Record[o]).ToList();
            if (!want.SequenceEqual(got))
                r.Log.Add($"mover [{string.Join(",", got)}] != [{string.Join(",", want)}]");
            if (((CombatMap)r.Fight.Geometry).IconSize(c) != k.GetProperty("mover_size").GetInt32())
                r.Log.Add("mover icon size");
            var effects = k.GetProperty("mover_effects").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (!effects.SequenceEqual(c.Effects.Select(e => (int)e[0])))
                r.Log.Add("mover effects");
        }, (k, _) => k.GetProperty("mover")[1].GetInt32() == 0, "the mover away", combats: true, movement: true);
    /// <summary>Effect 0x42's handler <c>tpov_00a4:1c26</c> (the swallow, <see cref="EffectHandlers"/>' SotSB table)
    /// against <c>sotsb_round_oracle.py --swallow</c>: the lines (pause flag, creature, text), the drop list, the
    /// victim's status / in play / HP, the body entry and the square, the victim's slot and combat record, the
    /// generator after.</summary>
    [SwallowFact]
    public void The_swallow_matches_tpov_00a4_1c26()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("round-swallow.json")!));
        var texts = new Dictionary<string, string>
        {
            [EffectTexts.SotsbSwallowed] = "swallowed", [EffectTexts.CotabRayKilled] = "killed",
            [EffectTexts.SotsbBelches] = "belches", [EffectTexts.SotsbDigested] = "digested",
        };
        var fails = new List<string>();
        int n = 0, swallowed = 0, bodies = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (rig, _, rng) = Build(k);
            var fight = rig.Fight;
            var all = rig.All;
            var effects = new EffectHandlers(rng.Next) { Sotsb = true, Cotab = true }; // as FightKit.Create sets them
            effects.Attach(fight);
            var log = new List<string>();
            effects.Event += (c, e) =>
            {
                if (e == EffectEvent.HandlerLine)
                    log.Add($"line {(effects.EffectPause ? 1 : 0)} {all.IndexOf(c)} {texts[effects.EffectText!]}");
            };
            int victim = k.GetProperty("victim").GetInt32();
            fight.Record(all[0]).Other = all[victim];
            fight.State.AttackRoll = (sbyte)(byte)k.GetProperty("roll").GetInt32();
            var map = (CombatMap)fight.Geometry;
            var sound = new GoldBox.Core.Sound.SoundLog();
            fight.State.Sound = sound;
            effects.CallHandler(0x42, all[0], new byte[9], k.GetProperty("removed").GetInt32() != 0);
            var want = k.GetProperty("log").EnumerateArray()
                .Select(e => e[0].GetString() == "drop" ? "drop" : $"line {e[1].GetInt32()} {e[2].GetInt32()} {e[3].GetString()}")
                .ToList();
            // The engine runs the drop list itself (the oracle traps it): its place is right after the first line.
            if (want.Contains("drop"))
                log.Insert(Math.Min(1, log.Count), "drop");
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            // :1d49: the body cue DS:19D0 once, with the death line (before the eight-step picture)
            if (string.Join(",", sound.Calls) != (want.Any(w => w.EndsWith(" killed", StringComparison.Ordinal)) ? "Body" : ""))
                fails.Add($"case {n}: sound [{string.Join(",", sound.Calls)}]");
            var vr = k.GetProperty("victim_record").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var v = all[victim];
            if (v.Record[0x1A6] != vr[0] || v.Record[0x1A7] != vr[1] || v.Record[0x1B5] != vr[2])
                fails.Add($"case {n}: victim record");
            var wantBodies = k.GetProperty("bodies").EnumerateArray().ToList();
            var gotBodies = map.Bodies.Where(b => b is not null).ToList();
            if (wantBodies.Count != gotBodies.Count)
                fails.Add($"case {n}: bodies {gotBodies.Count} != {wantBodies.Count}");
            else
                for (int i = 0; i < gotBodies.Count; i++)
                {
                    var w = wantBodies[i].EnumerateArray().Select(x => x.GetInt32()).ToList();
                    // DS:8692 + 7k: x, y, the terrain under (the creature pointer is the 4 bytes before)
                    if (gotBodies[i]!.X != w[0] || gotBodies[i]!.Y != w[1] || gotBodies[i]!.Terrain != w[2] ||
                        !ReferenceEquals(gotBodies[i]!.Creature, v))
                        fails.Add($"case {n}: body {i}");
                }
            var at = k.GetProperty("creatures")[0].GetProperty("at");
            if (map.Arena[at[0].GetInt32(), at[1].GetInt32()] != k.GetProperty("arena_at_carrier").GetInt32())
                fails.Add($"case {n}: square {map.Arena[at[0].GetInt32(), at[1].GetInt32()]} != {k.GetProperty("arena_at_carrier").GetInt32()}");
            var vs = k.GetProperty("victim_slot").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var (sx, sy) = map.SlotPosition(map.Slot(v));
            if ((byte)sx != vs[0] || (byte)sy != vs[1] || map.IconSize(v) != vs[3])
                fails.Add($"case {n}: victim slot ({sx},{sy},{map.IconSize(v)}) != ({vs[0]},{vs[1]},{vs[3]})");
            string got = Mask(Convert.ToHexString(fight.Record(v).Bytes).ToLowerInvariant());
            if (got != Mask(k.GetProperty("combat_after")[victim].GetString()!))
                fails.Add($"case {n}: victim combat");
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            swallowed += want.Count > 0 ? 1 : 0;
            bodies += wantBodies.Count;
        }
        Assert.True(n >= 600 && swallowed > 200 && bodies > 100, $"{n} cases, {swallowed} swallowed, {bodies} bodies");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
    /// <summary>The attack <c>tpov_00c9:16c7</c> (with the note <c>:1638</c> first in most cases;
    /// <see cref="Fight.MakeAttack"/> and <see cref="Fight.NoteAttackDirection"/> on a SotSB fight) against
    /// <c>sotsb_round_oracle.py --attack</c>: the triggers and recalculations in order, the panel, done, the round
    /// limit, the team counts, every combat record, the creatures' fight fields, the defender's spells, every effect
    /// and item list, the treasure, the bodies, the slots and the generator after.</summary>
    /// <summary>The fight's target pick DS:8A8E = <c>tpov_00c9:1fa1</c> with its aim <c>:1d7c</c>
    /// (<see cref="FightSpells.SotsbPick"/>) against <c>sotsb_round_oracle.py --pick</c>: the AI's searches
    /// <c>:3bf1</c> and the player's Aim <c>:37db</c> scripted the same way; found, the list, DS:87DD, the aimed square,
    /// the caster's +0x0A, the searches and aims made (with Aim's arguments), the player's repeat lines and the
    /// generator.</summary>
    [PickFact]
    public void The_target_pick_matches_tpov_00c9_1fa1()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("round-pick.json")!));
        var fails = new List<string>();
        int n = 0, found = 0, lines = 0, viaHandlers = 0, cures = 0;
        var modes = new HashSet<int>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (rig, _, rng) = Build(k);
            var fight = rig.Fight;
            var all = rig.All;
            int spell = k.GetProperty("spell").GetInt32();
            var row = Convert.FromHexString(k.GetProperty("row").GetString()!);
            int mode = row[6] & 0x0F;
            var table = new SpellTable(new Dictionary<int, SpellInfo> { [spell] = SpellInfo.From(row) }, 0x80);
            var effects = new EffectHandlers(rng.Next) { Sotsb = true, Cotab = true };
            var spells = new FightSpells(table, effects, rng.Next) { Cotab = true };
            bool image = k.TryGetProperty("image", out var im) && im.GetInt32() != 0;
            fight.State.Current = all[0];
            fight.Record(all[0]).Other = k.GetProperty("other").ValueKind == JsonValueKind.Number
                ? all[k.GetProperty("other").GetInt32()] : null;
            var log = new List<string>();
            var acquire = k.GetProperty("acquire").EnumerateArray().ToList();
            var aims = k.GetProperty("aims").EnumerateArray().ToList();
            int calls = 0;
            spells.SotsbAcquireSeam = (c, range) =>
            {
                var who = calls < acquire.Count ? acquire[calls] : default;
                calls++;
                log.Add($"acquire {range}"); // the range tpov_0113:0ee1 (s156: compared)
                if (who.ValueKind != JsonValueKind.Number)
                    return false;
                fight.Record(c).Other = all[who.GetInt32()];
                return true;
            };
            spells.SotsbPlayerAim = (_, area, takes) =>
            {
                var a = calls < aims.Count ? aims[calls] : default;
                calls++;
                log.Add($"aim {(takes ? 1 : 0)} {(area ? 1 : 0)}");
                if (a.ValueKind != JsonValueKind.Array)
                    return null;
                return (all[a[0].GetInt32()], (a[1].GetInt32(), a[2].GetInt32()));
            };
            spells.SotsbPickRepeated = (_, self) => log.Add($"line {(self ? 22 : 21)}");
            bool got;
            if (image)
            {
                // the handlers' way in: ISotsbEffectCalls.Pick on the fight (DS:8A8E(found, 1, spell)), target DS:8C67
                fight.Spells = spells;
                effects.Attach(fight);
                got = effects.SotsbCalls.Pick(all[0], (byte)spell, out var first);
                if (!ReferenceEquals(first, spells.Targets.FirstOrDefault()))
                    fails.Add($"case {n}: the handlers' target");
                viaHandlers++;
            }
            else
                got = spells.SotsbPick(fight, all[0], spell, k.GetProperty("ai").GetInt32() != 0);
            modes.Add(mode is 0 or 5 or 0x0F ? mode : mode >= 8 ? 8 : 1);
            cures += spell == 3 && row[14] == 0 && k.GetProperty("ai").GetInt32() != 0 ? 1 : 0;
            var want = k.GetProperty("log").EnumerateArray()
                .Where(e => e[0].GetString() is "acquire" or "aim" or "line")
                .Select(e => e[0].GetString() switch
                {
                    "aim" => $"aim {e[1].GetInt32()} {e[2].GetInt32()}",
                    "line" => $"line {e[1].GetInt32()}",
                    _ => $"acquire {e[1].GetInt32()}",
                }).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            bool wantFound = k.GetProperty("found").GetInt32() != 0;
            if (got != wantFound)
                fails.Add($"case {n}: found {got}");
            var list = k.GetProperty("list").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var gotList = spells.Targets.Select(t => all.IndexOf(t!)).ToList();
            if (k.GetProperty("count").GetInt32() != gotList.Count || !list.SequenceEqual(gotList))
                fails.Add($"case {n}: list [{string.Join(",", gotList)}] != [{string.Join(",", list)}]");
            if (effects.Cells.MultiTarget != k.GetProperty("multi").GetInt32() % 0x55)
                fails.Add($"case {n}: DS:87DD {effects.Cells.MultiTarget}");
            var sq = k.GetProperty("aim_square");
            // with nothing listed in a pick-count mode the program reads the list's entry 0 (a machine artifact)
            bool artifact = list.Count == 0 && mode is not (0 or 5 or >= 8);
            if (!artifact && (spells.Aim.X != sq[0].GetInt32() || spells.Aim.Y != sq[1].GetInt32()))
                fails.Add($"case {n}: aim ({spells.Aim.X},{spells.Aim.Y}) != ({sq[0].GetInt32()},{sq[1].GetInt32()})");
            var oth = k.GetProperty("other_after");
            int wantOther = oth.ValueKind == JsonValueKind.Number ? oth.GetInt32() : -1;
            int gotOther = fight.Record(all[0]).Other is { } o ? all.IndexOf(o) : -1;
            if (wantOther != gotOther)
                fails.Add($"case {n}: +0x0A {gotOther} != {wantOther}");
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            found += got ? 1 : 0;
            lines += log.Count(s => s.StartsWith("line"));
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
        Assert.True(n >= 1200 && found > 600 && lines > 50 && viaHandlers > 150 && cures > 10 && modes.Count == 5,
            $"{n} cases, {found} found, {lines} repeat lines, {viaHandlers} through the handlers' pick, {cures} cure aims, modes {string.Join(",", modes)}");
    }

    /// <summary>Aim's attack <c>tpov_00c9:2e7c</c> (<see cref="FightMenu.SotsbTargetAttack"/>: the ally check
    /// <c>:2b73</c>, the sweep <c>:0f46</c>, the ammunition) against <c>sotsb_round_oracle.py --target</c>, the note and
    /// the attack <c>:16c7</c> trapped on both sides: the question, the sweep's line, each note and attack with its
    /// ammunition, done, the attacks byte, the sides, the ally cell, the team counts, the combat records (+0x0A..0D and,
    /// for the attacker, the end-of-actions bytes masked: the oracle traps tpov_0151:2dec) and the generator.</summary>
    [TargetFact]
    public void Aims_attack_matches_tpov_00c9_2e7c()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("round-target.json")!));
        var fails = new List<string>();
        int n = 0, asked = 0, sweeps = 0, ammo = 0, far = 0, throwFar = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (rig, _, rng) = Build(k);
            var fight = rig.Fight;
            var all = rig.All;
            var log = new List<string>();
            fight.State.TeamCount[0] = fight.State.TeamCount[1] = 5;
            var c = all[0];
            fight.SotsbNoteAndAttackSeam = (a, d, behind, am) =>
            {
                log.Add($"note {all.IndexOf(d)} {all.IndexOf(a)}");
                log.Add($"ammo {(am is null ? -1 : a.Items.IndexOf(am))}");
                log.Add($"attack {all.IndexOf(a)} {all.IndexOf(d)} {(behind ? 1 : 0)} {fight.Record(a)[CombatRecord.AttackPhase]}");
                fight.Record(a).Other = d;
                return new FightRules.AttackOutcome(false, false, true, 0, 0);
            };
            var menu = new FightMenu(fight, c, new AskChooser(k.GetProperty("answer").GetInt32() != 0, log));
            var target = all[k.GetProperty("target").GetInt32()];
            bool done = menu.SotsbTargetAttack(target);
            var want = ProgramLog(k).Where(e => !e.StartsWith("end")).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            if ((done ? 1 : 0) != k.GetProperty("done").GetInt32())
                fails.Add($"case {n}: done {done}");
            if (fight.Memory.Read(FightMenu.CotabAttackedAlliesCell) != k.GetProperty("allies_cell").GetInt32())
                fails.Add($"case {n}: ally cell");
            var teams = k.GetProperty("teams_after").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (fight.State.TeamCount[0] != teams[0] || fight.State.TeamCount[1] != teams[1])
                fails.Add($"case {n}: teams {fight.State.TeamCount[0]},{fight.State.TeamCount[1]} != {teams[0]},{teams[1]}");
            var hostile = k.GetProperty("hostile").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var cafter = k.GetProperty("combat_after").EnumerateArray().Select(v => v.GetString()!).ToList();
            var full = k.GetProperty("records_after").EnumerateArray().ToList();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Record[0x1A8] != hostile[i])
                    fails.Add($"case {n}: creature {i} side {all[i].Record[0x1A8]} != {hostile[i]}");
                if (all[i].Record[0x1AD] != full[i].GetProperty("1AD").GetInt32())
                    fails.Add($"case {n}: creature {i} attacks {all[i].Record[0x1AD]} != {full[i].GetProperty("1AD").GetInt32()}");
                var bytes = (byte[])fight.Record(all[i]).Bytes.Clone();
                var wantBytes = Convert.FromHexString(cafter[i]);
                if (i == 0)
                    foreach (int off in new[] { 0, 3, 6, 7 })
                        bytes[off] = wantBytes[off];
                string got = Mask(Convert.ToHexString(bytes).ToLowerInvariant());
                if (got != Mask(cafter[i]))
                    fails.Add($"case {n}: creature {i} combat {got} != {Mask(cafter[i])}");
            }
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            asked += log.Contains("ask") ? 1 : 0;
            sweeps += log.Contains("line") ? 1 : 0;
            ammo += log.Any(e => e.StartsWith("ammo ") && e != "ammo -1") ? 1 : 0;
            bool atRange = fight.Geometry.Distance(c, target) >= 2;
            far += atRange ? 1 : 0;
            throwFar += atRange && FightMoves.SotsbRangedWeapon(c, fight.Items, out bool th) && th &&
                        log.Any(e => e.StartsWith("ammo ") && e != "ammo -1") ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
        Assert.True(n >= 1000 && asked > 100 && sweeps > 15 && ammo > 30 && far > 300 && throwFar > 5,
            $"{n} cases, {asked} asked, {sweeps} sweeps, {ammo} with ammunition, {far} at range, {throwFar} thrown at range");
    }

    [AttackFact]
    public void The_attack_matches_tpov_00c9_16c7()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("round-attack.json")!));
        var fails = new List<string>();
        int n = 0, hits = 0, downs = 0, backstabs = 0, far = 0, missiles = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (rig, _, rng) = Build(k);
            var fight = rig.Fight;
            var all = rig.All;
            var log = rig.Log;
            fight.Recalculate = c => log.Add($"recalc {all.IndexOf(c)}");
            fight.AttackPanel = _ => log.Add("panel");
            fight.State.RoundCounter = (byte)k.GetProperty("round").GetInt32();
            fight.State.RoundLimit = 0;
            fight.State.TeamCount[0] = (byte)k.GetProperty("teams")[0].GetInt32();
            fight.State.TeamCount[1] = (byte)k.GetProperty("teams")[1].GetInt32();
            var att = all[0];
            var def = all[k.GetProperty("defender").GetInt32()];
            if (k.GetProperty("note").GetInt32() != 0)
                fight.NoteAttackDirection(att, def);
            byte[]? ammo = k.GetProperty("ammo").ValueKind == JsonValueKind.Number ? att.Items[k.GetProperty("ammo").GetInt32()] : null;
            backstabs += fight.IsBackstabSotsb(att, def) ? 1 : 0;
            var amap = (CombatMap)fight.Geometry;
            var (ax0, ay0) = amap.Position(att);
            var (dx0, dy0) = amap.Position(def);
            far += Math.Max(Math.Abs(ax0 - dx0), Math.Abs(ay0 - dy0)) >= 2 ? 1 : 0;
            int flown = 0;
            fight.State.Flight = _ => flown++;
            bool bothShown = amap.OnMap(att) && amap.OnMap(def); // the flight is drawn only then
            var outcome = fight.MakeAttack(att, def, k.GetProperty("behind").GetInt32() != 0, ammo);
            var want = ProgramLog(k).Where(s => s != "missile").ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            int flights = ProgramLog(k).Count(s => s == "missile");
            missiles += flights;
            if (bothShown && flown != flights)
                fails.Add($"case {n}: missile flights {flown} != {flights}");
            if ((outcome.ActionsDone ? 1 : 0) != k.GetProperty("done").GetInt32())
                fails.Add($"case {n}: done {outcome.ActionsDone}");
            if (fight.State.RoundLimit != k.GetProperty("limit").GetInt32())
                fails.Add($"case {n}: round limit");
            var teams = k.GetProperty("teams_after").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (fight.State.TeamCount[0] != teams[0] || fight.State.TeamCount[1] != teams[1])
                fails.Add($"case {n}: teams {fight.State.TeamCount[0]},{fight.State.TeamCount[1]} != {teams[0]},{teams[1]}");
            var cafter = k.GetProperty("combat_after").EnumerateArray().Select(v => v.GetString()!).ToList();
            var full = k.GetProperty("records_full").EnumerateArray().ToList();
            var effs = k.GetProperty("effects_after").EnumerateArray().ToList();
            var items = k.GetProperty("items_after").EnumerateArray().ToList();
            var slots = k.GetProperty("slots").EnumerateArray().ToList();
            var map = (CombatMap)fight.Geometry;
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i];
                string got = Mask(Convert.ToHexString(fight.Record(c).Bytes).ToLowerInvariant());
                if (got != Mask(cafter[i]))
                    fails.Add($"case {n}: creature {i} combat {got} != {Mask(cafter[i])}");
                foreach (var f in full[i].EnumerateObject())
                    if (c.Record[Convert.ToInt32(f.Name, 16)] != f.Value.GetInt32())
                        fails.Add($"case {n}: creature {i} +0x{f.Name} {c.Record[Convert.ToInt32(f.Name, 16)]} != {f.Value.GetInt32()}");
                if (!effs[i].EnumerateArray().Select(v => v.GetInt32()).SequenceEqual(c.Effects.Select(e => (int)e[0])))
                    fails.Add($"case {n}: creature {i} effects");
                var wi = items[i].EnumerateArray().Select(v => $"{v[0].GetInt32()}/{v[1].GetInt32()}").ToList();
                if (!wi.SequenceEqual(c.Items.Select(it => $"{it[0x2E]}/{it[0x39]}")))
                    fails.Add($"case {n}: creature {i} items [{string.Join(",", c.Items.Select(it => $"{it[0x2E]}/{it[0x39]}"))}] != [{string.Join(",", wi)}]");
                var s = slots[i].EnumerateArray().Select(v => v.GetInt32()).ToList();
                var (sx, sy) = map.SlotPosition(i + 1);
                if ((byte)sx != s[0] || (byte)sy != s[1] || map.IconSize(c) != s[3])
                    fails.Add($"case {n}: creature {i} slot ({sx},{sy},{map.IconSize(c)}) != ({s[0]},{s[1]},{s[3]})");
            }
            var spells = k.GetProperty("def_spells").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
            if (!spells.AsSpan().SequenceEqual(def.Record.AsSpan(0x1E, 75)))
                fails.Add($"case {n}: defender spells");
            var tr = k.GetProperty("treasure").EnumerateArray().Select(v => $"{v[0].GetInt32()}/{v[1].GetInt32()}").ToList();
            if (!tr.SequenceEqual(fight.Encounter.TreasureItems.Select(it => $"{it[0x2E]}/{it[CombatRules.ItemEquipped]}")))
                fails.Add($"case {n}: treasure");
            var bodies = k.GetProperty("bodies").EnumerateArray().ToList();
            var gotBodies = map.Bodies.Where(b => b is not null).ToList();
            if (bodies.Count != gotBodies.Count)
                fails.Add($"case {n}: bodies {gotBodies.Count} != {bodies.Count}");
            else
                for (int i = 0; i < bodies.Count; i++)
                    if (gotBodies[i]!.X != bodies[i][0].GetInt32() || gotBodies[i]!.Y != bodies[i][1].GetInt32() ||
                        gotBodies[i]!.Terrain != bodies[i][2].GetInt32())
                        fails.Add($"case {n}: body {i}");
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            hits += want.Any(s => s.StartsWith("trig 4 ")) ? 1 : 0;
            downs += def.Record[0x1A7] == 0 ? 1 : 0;
        }
        Assert.True(n >= 1000 && hits > 300 && downs > 150 && backstabs > 20 && far > 200 && missiles > 200,
            $"{n} cases, {hits} with a hit, {downs} defenders down, {backstabs} backstabs, {far} at range, {missiles} flights");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
    }
}
