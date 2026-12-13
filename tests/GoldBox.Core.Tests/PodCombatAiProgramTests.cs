using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's fight aiming for the AI (<see cref="PodAim"/>, docs/re/pod-combat-ai.md) against the program run under
/// emulation: <c>tools/scripts/pod_combat_ai_oracle.py</c>, private fixtures <c>pod/program-v1.10/combat-ai-*.json</c>
/// (made-up records and spell rows; the program's answers).
/// </summary>
public class PodCombatAiProgramTests
{
    internal static string? Find(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute(string name)
        {
            if (Find(name) is null)
                Skip = $"needs the private fixture pod/program-v1.10/{name}";
        }
    }

    /// <summary>A PoD fight from an oracle case: the creatures (510-byte records from their fields, effects, slots in
    /// list order), the current creature, the combat targets, the spell rows and the generator.</summary>
    internal sealed class Rig
    {
        public required Fight Fight { get; init; }
        public required CombatMap Map { get; init; }
        public required List<EclCharacter> All { get; init; }
        public required TurboPascalRandom Rng { get; init; }
        public required SpellTable Spells { get; init; }
        public List<string> Log { get; } = [];
        public int Index(EclCharacter? c) => c is null ? -1 : All.IndexOf(c);
    }

    /// <summary>The effect triggers of a case: logged (id, creature, current creature, its target) and blocked
    /// (DS:A7DA = 1) on the case's 'blocks' calls.</summary>
    internal sealed class Triggers : IFightEffects
    {
        public Rig? Rig { get; set; }
        public HashSet<int> Blocks { get; } = [];
        private int _calls;

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            var r = Rig!;
            r.Log.Add($"trig {trigger} {r.Index(c)} {r.Index(fight.Current)} {r.Index(r.Fight.Record(c).Other)}");
            if (Blocks.Contains(_calls++))
                fight.TargetBlocked = 1;
        }

        public void Removed(EclCharacter c, byte[] effect) { }
    }

    internal static Rig Build(JsonElement k, Triggers? triggers = null)
    {
        var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16], new byte[16],
            new byte[4], new byte[8], new byte[8], new byte[60]);
        var map = new CombatMap(tables);
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var all = new List<EclCharacter>();
        var creatures = k.GetProperty("creatures").EnumerateArray().ToList();
        map.SlotCount = creatures.Count;
        for (int i = 0; i < creatures.Count; i++)
        {
            var cr = creatures[i];
            var rec = new byte[0x1FE];
            foreach (var f in cr.GetProperty("fields").EnumerateObject())
                rec[Convert.ToInt32(f.Name, 16)] = (byte)f.Value.GetInt32();
            var c = new EclCharacter(rec, 0x1FE, CreatureLayout.Pod);
            foreach (var e in cr.GetProperty("effects").EnumerateArray())
                c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            all.Add(c);
            memory.Party.Members.Add(c);
            map.SetSlotCreature(i + 1, c);
            map.SetSlotPosition(i + 1, cr.GetProperty("x").GetInt32(), cr.GetProperty("y").GetInt32());
            map.SetSlotSize(i + 1, cr.GetProperty("size").GetInt32());
        }
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next,
            new EndActionsController(), map, triggers) { Program = FightProgram.Cotab };
        for (int i = 0; i < all.Count; i++)
        {
            int t = creatures[i].TryGetProperty("target", out var tv) ? tv.GetInt32() : -1;
            fight.Record(all[i]).Other = t >= 0 ? all[t] : null;
        }
        fight.State.Current = all[k.GetProperty("current").GetInt32()];
        var rows = new Dictionary<int, SpellInfo>();
        foreach (var s in k.GetProperty("spells").EnumerateObject())
            rows[int.Parse(s.Name)] = SpellInfo.From(Convert.FromHexString(s.Value.GetString()!));
        var rig = new Rig { Fight = fight, Map = map, All = all, Rng = rng, Spells = new SpellTable(rows, 0x7F) };
        if (triggers is not null)
            triggers.Rig = rig;
        return rig;
    }

    /// <summary>Wires the aim's seams to the case's scripted answers, logging each call as the oracle does.</summary>
    internal static PodAim Aim(Rig rig, JsonElement k)
    {
        var aim = new PodAim(rig.Fight, rig.Spells);
        var enemies = k.GetProperty("enemies").EnumerateArray().Select(v => v.GetInt32()).ToList();
        aim.EnemiesNearSeam = (c, range, own) =>
        {
            rig.Log.Add($"enemies {rig.Index(c)} {range} {(own ? 1 : 0)}");
            return enemies[rig.Index(c)];
        };
        if (k.TryGetProperty("range", out var rv))
            aim.RangeSeam = s =>
            {
                rig.Log.Add($"range {s}");
                return (byte)rv.GetInt32();
            };
        if (k.TryGetProperty("area_list", out var al))
            aim.AreaSeam = (x, y, radius, size) =>
            {
                rig.Log.Add($"area {size} 255 {radius} {y} {x}");
                return al.EnumerateArray().Select(v => rig.All[v.GetInt32()]).ToList();
            };
        return aim;
    }

    internal static List<string> WantLog(JsonElement k) =>
        k.GetProperty("log").EnumerateArray()
            .Select(e => string.Join(' ', e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String
                ? v.GetString() : v.GetInt32().ToString())))
            .ToList();

    /// <summary>PoD <c>tpov_00a1:3e58</c>, the AI's worth of a creature as a spell's target (<see cref="PodAim.Worth"/>):
    /// the answer (signed) and the enemies-within-range calls. The effect search PoD <c>tpov_00ec:27c1</c> and the other
    /// side PoD <c>tpov_00ec:29f3</c> ran as they are (<see cref="EclCharacter.HasEffect"/>, <see cref="PodAim.OtherSide"/>).</summary>
    [FixtureFact("combat-ai-worth.json")]
    public void The_target_worth_matches_pod_tpov_00a1_3e58()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("combat-ai-worth.json")!));
        var fails = new List<string>();
        int n = 0;
        var seen = new HashSet<int>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rig = Build(k);
            var aim = Aim(rig, k);
            var t = rig.All[k.GetProperty("who").GetInt32()];
            sbyte got = aim.Worth(t, k.GetProperty("spell").GetInt32(), (byte)k.GetProperty("side").GetInt32());
            int want = (sbyte)(byte)k.GetProperty("result").GetInt32();
            seen.Add(want);
            if (got != want)
                fails.Add($"case {n}: spell {k.GetProperty("spell").GetInt32():X2} worth {got} != {want}");
            if (!WantLog(k).SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}]");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 800 && seen.Count == 3, $"{n} cases, answers {string.Join(",", seen)}");
    }

    /// <summary>PoD <c>tpov_00a1:4334</c>, PoD's new AI aim of an area spell at the best square
    /// (<see cref="PodAim.AimArea"/>), the 25 % chance PoD <c>tpov_00ec:0000</c> and the slot readers PoD
    /// <c>tpov_0135:0ca2</c> / PoD <c>tpov_0135:0cca</c> / PoD <c>tpov_0135:0cf2</c> / PoD <c>tpov_0135:0d1a</c> as they
    /// are (<see cref="PodAim.Square"/>, <see cref="PodAim.Size"/>): found, the square, the range, sight and enemies calls in order and the generator
    /// (the 25 % tie chance).</summary>
    [FixtureFact("combat-ai-grid.json")]
    public void The_area_aim_matches_pod_tpov_00a1_4334()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("combat-ai-grid.json")!));
        var shape = Convert.FromHexString(doc.RootElement.GetProperty("shape").GetString()!);
        var fails = new List<string>();
        int n = 0, found = 0, ties = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rig = Build(k);
            var aim = Aim(rig, k);
            aim.AreaShape = shape;
            int salt = k.GetProperty("salt").GetInt32();
            aim.SightSeam = (x, y, fx, fy, range) =>
            {
                rig.Log.Add($"sight {x} {y} {fx} {fy} {range}");
                return (x * 31 + y * 17 + salt) % 5 != 0;
            };
            byte g21 = (byte)k.GetProperty("g21").GetInt32();
            aim.GlobalByte21 = () => g21;
            long draws = rig.Rng.Draws;
            bool got = aim.AimArea(k.GetProperty("spell").GetInt32(), out var sq);
            bool want = k.GetProperty("result").GetInt32() != 0;
            var o = Convert.FromHexString(k.GetProperty("out").GetString()!);
            if (got != want)
                fails.Add($"case {n}: found {got}");
            else if (got && (o[4] != (byte)sq.X || o[5] != (byte)sq.Y))
                fails.Add($"case {n}: square ({sq.X},{sq.Y}) != ({o[4]},{o[5]})");
            if (o[0] != 0 || o[1] != 0 || o[2] != 0 || o[3] != 0)
                fails.Add($"case {n}: the result's creature is not nil");
            if (!WantLog(k).SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}] != [{string.Join(", ", WantLog(k))}]");
            if (rig.Rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            found += got ? 1 : 0;
            ties += rig.Rng.Draws > draws ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 600 && found > 150 && ties > 30, $"{n} cases, {found} found, {ties} with a tie chance");
    }

    /// <summary>PoD <c>tpov_00a1:1f46</c>, the fight's target pick, with its aim PoD <c>tpov_00a1:1e3e</c>, the AI's
    /// creature aim PoD <c>tpov_00a1:1cf8</c> and PoD <c>tpov_00a1:4334</c>, the dice PoD <c>tpov_00e2:1374</c> as they
    /// are (<see cref="PodAim.Pick"/>): the player's Aim and the AI's search answered from the case's script in
    /// call order; found, the list, DS:A7DC, the aimed square, the caster's target, every call in order and the
    /// generator.</summary>
    [FixtureFact("combat-ai-pick.json")]
    public void The_target_pick_matches_pod_tpov_00a1_1f46()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("combat-ai-pick.json")!));
        var shape = Find("combat-ai-grid.json") is { } g
            ? Convert.FromHexString(JsonDocument.Parse(File.ReadAllText(g)).RootElement.GetProperty("shape").GetString()!)
            : null;
        var fails = new List<string>();
        int n = 0, found = 0, lines = 0, areas = 0;
        var modes = new HashSet<int>();
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rig = Build(k);
            var aim = Aim(rig, k);
            aim.AreaShape = shape;
            int salt = k.GetProperty("salt").GetInt32();
            aim.SightSeam = (x, y, fx, fy, range) =>
            {
                rig.Log.Add($"sight {x} {y} {fx} {fy} {range}");
                return (x * 31 + y * 17 + salt) % 5 != 0;
            };
            var script = k.GetProperty("script").EnumerateArray().ToList();
            int at = 0;
            JsonElement Next() => at < script.Count ? script[at++] : default;
            aim.PlayerAim = (_, area, takes, range) =>
            {
                rig.Log.Add($"aim {(takes ? 1 : 0)} {(area ? 1 : 0)} {range}");
                var a = Next();
                if (a.ValueKind != JsonValueKind.Array)
                    return null;
                return (rig.All[a[0].GetInt32()], (a[1].GetInt32(), a[2].GetInt32()));
            };
            aim.SearchSeam = (c, range, own) =>
            {
                rig.Log.Add($"search {rig.Index(c)} {range} {(own ? 1 : 0)}");
                var a = Next();
                if (a.ValueKind != JsonValueKind.Number)
                    return false;
                rig.Fight.Record(c).Other = rig.All[a.GetInt32()];
                return true;
            };
            aim.CentreView = (x, y) => rig.Log.Add($"view {x} {y}");
            aim.PickRepeated = self => rig.Log.Add($"line {(self ? 0x1F2F : 0x1F19)}");
            byte level = (byte)k.GetProperty("level").GetInt32();
            aim.CastLevelSeam = s =>
            {
                rig.Log.Add($"level {s}");
                return level;
            };
            int spell = k.GetProperty("spell").GetInt32();
            int mode = rig.Spells[spell].Area & 0x0F;
            bool got = aim.Pick(spell, k.GetProperty("ai").GetInt32() != 0);
            if (got != (k.GetProperty("found").GetInt32() != 0))
                fails.Add($"case {n}: found {got}");
            var list = k.GetProperty("list").EnumerateArray().Select(v => v.ValueKind == JsonValueKind.Number ? v.GetInt32() : -1).ToList();
            var gotList = aim.Targets.Select(rig.Index).ToList();
            if (k.GetProperty("count").GetInt32() != gotList.Count || !list.SequenceEqual(gotList))
                fails.Add($"case {n}: mode {mode:X} list [{string.Join(",", gotList)}] != [{string.Join(",", list)}]");
            if (aim.MultiTarget != k.GetProperty("multi").GetInt32())
                fails.Add($"case {n}: DS:A7DC {aim.MultiTarget}");
            var sq = k.GetProperty("aim");
            if ((byte)aim.AimSquare.X != sq[0].GetInt32() || (byte)aim.AimSquare.Y != sq[1].GetInt32())
                fails.Add($"case {n}: mode {mode:X} aim ({aim.AimSquare.X},{aim.AimSquare.Y}) != ({sq[0].GetInt32()},{sq[1].GetInt32()})");
            var ta = k.GetProperty("target_after");
            int wantT = ta.ValueKind == JsonValueKind.Number ? ta.GetInt32() : -1;
            if (rig.Index(rig.Fight.Record(rig.Fight.State.Current!).Other) != wantT)
                fails.Add($"case {n}: target after {rig.Index(rig.Fight.Record(rig.Fight.State.Current!).Other)} != {wantT}");
            if (!WantLog(k).SequenceEqual(rig.Log))
                fails.Add($"case {n}: mode {mode:X} log [{string.Join(", ", rig.Log)}] != [{string.Join(", ", WantLog(k))}]");
            if (rig.Rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            found += got ? 1 : 0;
            lines += rig.Log.Count(s => s.StartsWith("line"));
            areas += aim.MultiTarget;
            modes.Add(mode is 0 or 5 or 0x0F ? mode : mode >= 8 ? 8 : 1);
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 800 && found > 300 && lines > 50 && areas > 50 && modes.Count == 5,
            $"{n} cases, {found} found, {lines} repeat lines, {areas} area lists, modes {string.Join(",", modes)}");
    }

    /// <summary>PoD <c>tpov_00a1:3b4f</c>, the target search, with its target test PoD <c>tpov_00a1:0fae</c>
    /// (<see cref="PodAim.Search"/>, <see cref="PodAim.CanTarget"/>): found, the target after, the list calls with the
    /// obstacle byte, the triggers with their current creature and target, DS:A7DA, the obstacle byte after and the
    /// generator.</summary>
    [FixtureFact("combat-ai-search.json")]
    public void The_target_search_matches_pod_tpov_00a1_3b4f()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("combat-ai-search.json")!));
        var fails = new List<string>();
        int n = 0, found = 0, blocked = 0, second = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var trig = new Triggers();
            foreach (var b in k.GetProperty("blocks").EnumerateArray())
                trig.Blocks.Add(b.GetInt32());
            var rig = Build(k, trig);
            var aim = Aim(rig, k);
            rig.Fight.State.TargetBlocked = 0x55;
            var near = k.GetProperty("near").EnumerateArray().ToList();
            int calls = 0;
            aim.NearListSeam = (c, range, own) =>
            {
                rig.Log.Add($"near {rig.Index(c)} {range} {(own ? 1 : 0)} {(rig.Fight.State.IgnoreObstacles ? 1 : 0)}");
                var l = calls < near.Count ? near[calls] : default;
                calls++;
                return l.ValueKind == JsonValueKind.Array
                    ? l.EnumerateArray().Select(v => (EclCharacter?)rig.All[v.GetInt32()]).ToList() : [];
            };
            var who = rig.All[k.GetProperty("who").GetInt32()];
            bool got = aim.Search(who, k.GetProperty("range").GetInt32(), k.GetProperty("own").GetInt32() != 0,
                k.GetProperty("force").GetInt32() != 0, k.GetProperty("relaxed").GetInt32() != 0);
            if (got != (k.GetProperty("result").GetInt32() != 0))
                fails.Add($"case {n}: found {got}");
            var ta = k.GetProperty("target_after");
            int wantT = ta.ValueKind == JsonValueKind.Number ? ta.GetInt32() : -1;
            if (rig.Index(rig.Fight.Record(who).Other) != wantT)
                fails.Add($"case {n}: target {rig.Index(rig.Fight.Record(who).Other)} != {wantT}");
            if (rig.Fight.State.TargetBlocked != k.GetProperty("blocked_after").GetInt32())
                fails.Add($"case {n}: DS:A7DA {rig.Fight.State.TargetBlocked}");
            if (rig.Fight.State.IgnoreObstacles != (k.GetProperty("ignore_after").GetInt32() != 0))
                fails.Add($"case {n}: obstacles");
            if (!WantLog(k).SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}] != [{string.Join(", ", WantLog(k))}]");
            if (rig.Rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            found += got ? 1 : 0;
            blocked += rig.Log.Count(l => l.StartsWith("trig")) > 0 ? 1 : 0;
            second += rig.Log.Count(l => l.StartsWith("near")) > 1 ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 800 && found > 300 && blocked > 300 && second > 100,
            $"{n} cases, {found} found, {blocked} with triggers, {second} with a second pass");
    }

    /// <summary>PoD <c>tpov_00a1:4943</c> at the fight start with its nested chance PoD <c>tpov_00a1:48b2</c>
    /// (<see cref="PodLeadership.Apply"/>): every creature's +0x1F0 after, the class-level calls in order and the
    /// generator.</summary>
    [FixtureFact("combat-ai-lead.json")]
    public void The_paladin_command_matches_pod_tpov_00a1_4943()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("combat-ai-lead.json")!));
        var fails = new List<string>();
        int n = 0, commanded = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rig = Build(k);
            var levels = k.GetProperty("paladin").EnumerateArray().Select(v => (byte)v.GetInt32()).ToList();
            PodLeadership.Apply(rig.All, c =>
            {
                rig.Log.Add($"level {rig.Index(c)} {PodLeadership.PaladinClass}");
                return levels[rig.Index(c)];
            }, rig.Rng.Next);
            var want = k.GetProperty("autocombat").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var got = rig.All.Select(c => (int)c.Record[PodLeadership.Autocombat]).ToList();
            if (!want.SequenceEqual(got))
                fails.Add($"case {n}: +0x1F0 [{string.Join(",", got)}] != [{string.Join(",", want)}]");
            if (!WantLog(k).SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}] != [{string.Join(", ", WantLog(k))}]");
            if (rig.Rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            commanded += rig.All.Count(c => c.Record[PodLeadership.Side] == 0 && c.Record[PodLeadership.Npc] > 0x7F
                                            && c.Record[PodLeadership.Autocombat] == 0) > 0 ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 600 && commanded > 40, $"{n} cases, {commanded} with an NPC commanded");
    }

    /// <summary>PoD <c>tpov_00ec:2a6f</c>, the creatures of one side within range (<see cref="PodAim.NearList"/>): the
    /// count, the list's order (the lure first for a carrier of 0x5B) and the area search's arguments.</summary>
    [FixtureFact("combat-ai-near.json")]
    public void The_side_list_matches_pod_tpov_00ec_2a6f()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("combat-ai-near.json")!));
        var fails = new List<string>();
        int n = 0, swapped = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rig = Build(k);
            var aim = Aim(rig, k);
            int lure = k.GetProperty("lure").GetInt32();
            rig.Fight.State.SotsbLure = lure >= 0 ? rig.All[lure] : null;
            var who = rig.All[k.GetProperty("who").GetInt32()];
            var got = aim.NearList(who, k.GetProperty("range").GetInt32(), k.GetProperty("own").GetInt32() != 0)
                .Select(rig.Index).ToList();
            var want = k.GetProperty("near").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (got.Count != k.GetProperty("result").GetInt32() || !want.SequenceEqual(got))
                fails.Add($"case {n}: [{string.Join(",", got)}] != [{string.Join(",", want)}]");
            if (!WantLog(k).SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}]");
            var side = k.GetProperty("list").EnumerateArray().Select(v => v.GetInt32()).ToList();
            swapped += got.Count > 0 && !side.SequenceEqual(got) ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 600 && swapped > 5, $"{n} cases, {swapped} with the lure moved first");
    }

    /// <summary>PoD <c>tpov_00a1:2939</c> (the enemy HP percentage), PoD <c>tpov_00a1:29d4</c> (the fastest enemy) and
    /// PoD <c>tpov_00a1:2a57</c> (the ally-attack check) (<see cref="PodFightRules"/>): the answers, DS:AED9, DS:AE8C,
    /// the global byte 0x35 and the calls.</summary>
    [FixtureFact("combat-ai-small.json")]
    public void The_small_rules_match_pod_tpov_00a1_2939_29d4_2a57()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("combat-ai-small.json")!));
        var fails = new List<string>();
        int n = 0, asked = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rig = Build(k);
            var a = rig.All[k.GetProperty("who").GetInt32()];
            var b = rig.All[k.GetProperty("other").GetInt32()];
            int result = k.GetProperty("result").GetInt32(), hpCell = 0xCC, allyCell = 0xCC, g35 = 0;
            int got;
            switch (k.GetProperty("kind").GetString())
            {
                case "hp":
                    var p = PodFightRules.EnemyHpPercent(rig.All);
                    hpCell = p ?? 0xCC;
                    got = result; // the routine leaves AL as it is; DS:AED9 is the answer
                    break;
                case "fast":
                    var moves = k.GetProperty("moves").EnumerateArray().Select(v => (byte)v.GetInt32()).ToList();
                    got = PodFightRules.FastestEnemyMove(rig.All, a, c =>
                    {
                        rig.Log.Add($"move {rig.Index(c)}");
                        return moves[rig.Index(c)];
                    });
                    break;
                default:
                    bool yes = k.GetProperty("yes").GetInt32() != 0;
                    got = PodFightRules.AllyAttackOk(a, b, () =>
                    {
                        rig.Log.Add("ask");
                        return yes;
                    }, () =>
                    {
                        allyCell = 1;
                        g35 = 1;
                    }) ? 1 : 0;
                    asked += rig.Log.Count > 0 ? 1 : 0;
                    break;
            }
            if (got != result)
                fails.Add($"case {n}: {k.GetProperty("kind").GetString()} {got} != {result}");
            if (hpCell != k.GetProperty("hp_cell").GetInt32() || allyCell != k.GetProperty("ally_cell").GetInt32()
                || g35 != k.GetProperty("global35").GetInt32())
                fails.Add($"case {n}: cells {hpCell} {allyCell} {g35}");
            if (!WantLog(k).SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}]");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 900 && asked > 100, $"{n} cases, {asked} questions");
    }

    /// <summary>PoD <c>tpov_0135:04f4</c> with the icon cells PoD <c>tpov_0135:0000</c>
    /// (<see cref="PodCombatGeometry.RebuildSlotMap"/>): the cell → slot map and the screen offsets; and PoD
    /// <c>tpov_0135:006a</c> (<see cref="PodCombatGeometry.ScreenOffsets"/>) on its own.</summary>
    [FixtureFact("combat-ai-slots.json")]
    public void The_slot_map_matches_pod_tpov_0135_04f4()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("combat-ai-slots.json")!));
        var table = Convert.FromHexString(doc.RootElement.GetProperty("icon_cells").GetString()!);
        var fails = new List<string>();
        int n = 0, six = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var slots = k.GetProperty("slots").EnumerateArray()
                .Select(v => (v[0].GetInt32(), v[1].GetInt32(), v[2].GetInt32())).ToList();
            var map = Enumerable.Repeat((byte)0x77, PodCombatGeometry.MapSize).ToArray();
            var sx = Enumerable.Repeat((byte)0x66, 0x48).ToArray();
            var sy = Enumerable.Repeat((byte)0x66, 0x48).ToArray();
            var view = k.GetProperty("view");
            PodCombatGeometry.RebuildSlotMap(map, table, slots, view[0].GetInt32(), view[1].GetInt32(), sx, sy);
            var want = new byte[PodCombatGeometry.MapSize];
            foreach (var c in k.GetProperty("cells").EnumerateObject())
                want[int.Parse(c.Name)] = (byte)c.Value.GetInt32();
            if (!want.SequenceEqual(map))
                fails.Add($"case {n}: map");
            var scr = k.GetProperty("screen").EnumerateArray().ToList();
            for (int s = 1; s <= slots.Count; s++)
                if (sx[s] != scr[s - 1][0].GetInt32() || sy[s] != scr[s - 1][1].GetInt32())
                    fails.Add($"case {n}: slot {s} screen ({sx[s]},{sy[s]})");
            // PoD tpov_0135:006a: the offsets alone, every slot
            var ax = Enumerable.Repeat((byte)0x66, 0x48).ToArray();
            var ay = Enumerable.Repeat((byte)0x66, 0x48).ToArray();
            PodCombatGeometry.ScreenOffsets(slots, view[0].GetInt32(), view[1].GetInt32(), ax, ay);
            var all = k.GetProperty("screen_all").EnumerateArray().ToList();
            for (int s = 1; s <= slots.Count; s++)
                if (ax[s] != all[s - 1][0].GetInt32() || ay[s] != all[s - 1][1].GetInt32())
                    fails.Add($"case {n}: tpov_0135:006a slot {s} ({ax[s]},{ay[s]})");
            six += slots.Any(t => t.Item3 == 5) ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 400 && six > 100, $"{n} cases, {six} with a six-square icon");
    }

    /// <summary>PoD <c>tpov_00a1:41ef</c>, the worth around a target for a spell with an area
    /// (<see cref="PodAim.AreaWorth"/>): the answer, the range and area-search calls and the worth's own calls.</summary>
    [FixtureFact("combat-ai-area.json")]
    public void The_area_worth_matches_pod_tpov_00a1_41ef()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Find("combat-ai-area.json")!));
        var fails = new List<string>();
        int n = 0, areas = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rig = Build(k);
            var aim = Aim(rig, k);
            var t = rig.All[k.GetProperty("who").GetInt32()];
            sbyte got = aim.AreaWorth(t, k.GetProperty("spell").GetInt32());
            int want = (sbyte)(byte)k.GetProperty("result").GetInt32();
            if (got != want)
                fails.Add($"case {n}: spell {k.GetProperty("spell").GetInt32():X2} worth {got} != {want}");
            if (!WantLog(k).SequenceEqual(rig.Log))
                fails.Add($"case {n}: log [{string.Join(", ", rig.Log)}] != [{string.Join(", ", WantLog(k))}]");
            areas += rig.Log.Any(s => s.StartsWith("area")) ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
        Assert.True(n >= 600 && areas > 200, $"{n} cases, {areas} with an area search");
    }
}
