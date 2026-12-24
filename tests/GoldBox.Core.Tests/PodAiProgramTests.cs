using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's AI unit <c>tpov_0062</c> (<see cref="PodAi"/>, docs/re/pod-combat-ai.md sections 12-20) against the program run
/// under emulation: <c>tools/scripts/pod_ai_oracle.py</c>, private fixtures <c>pod/program-v1.10/ai-*.json</c> (made-up
/// creatures, items, spell and item rows; every call out of the unit scripted and logged). Each case compares the call
/// log, the answer, the records and combat records after, the DS cells and RandSeed.
/// </summary>
public class PodAiProgramTests
{
    private const int Rec = 0x1FE;

    /// <summary>A case's world and the scripted calls (logged as the oracle logs them).</summary>
    private sealed class Script : PodAiCalls
    {
        private readonly JsonElement _case, _defaults;
        private readonly Dictionary<string, int> _at = [];
        private readonly byte[] _global;
        public List<EclCharacter> All { get; }
        public List<string> Log { get; } = [];
        public Dictionary<byte[], int> ItemIds { get; } = new(ReferenceEqualityComparer.Instance);
        public PodAi? Ai { get; set; }

        public Script(Fight f, JsonElement k, JsonElement defaults, List<EclCharacter> all) : base(f)
        {
            _case = k;
            _defaults = defaults;
            All = all;
            _global = new byte[0x400];
            foreach (var g in k.GetProperty("global").EnumerateObject())
                _global[Convert.ToInt32(g.Name, 16)] = (byte)g.Value.GetInt32();
        }

        private int W(EclCharacter? c) => c is null ? -1 : All.IndexOf(c);
        private int I(byte[]? it) => it is null ? -1 : ItemIds.TryGetValue(it, out int v) ? v : -2;
        private void L(params object[] parts) => Log.Add(string.Join(' ', parts));

        private JsonElement Next(string name)
        {
            int i = _at.GetValueOrDefault(name);
            _at[name] = i + 1;
            if (_case.GetProperty("ans").TryGetProperty(name, out var q) && i < q.GetArrayLength())
                return q[i];
            return _defaults.GetProperty(name);
        }

        private int N(string name) => Next(name).GetInt32();

        private static string T(PodAiText t) => t switch
        {
            PodAiText.Panic => "panic", PodAiText.MagicOn => "magic_on", PodAiText.MagicOff => "magic_off",
            PodAiText.Forced => "forced", PodAiText.Surrender => "surrender", _ => "guard",
        };

        public override bool Search(EclCharacter c, byte range, bool relaxed, bool forceNew, bool own)
        {
            L("search", W(c), range, relaxed ? 1 : 0, forceNew ? 1 : 0, own ? 1 : 0);
            int t = N("search");
            if (t >= 0)
                Fight.Record(c).Other = All[t];
            return t >= 0;
        }

        public override byte ReadKey()
        {
            int i = _at.GetValueOrDefault("key");
            return _case.GetProperty("ans").TryGetProperty("key", out var q) && i < q.GetArrayLength() ? (byte)q[i].GetInt32() : (byte)0;
        }

        public override void FlushKeys()
        {
            L("flush");
            _at["key"] = _at.GetValueOrDefault("key") + 1;
        }

        public override void Line(PodAiText text) => L("line", T(text));
        public override bool Gods() { L("gods"); return N("gods") != 0; }
        public override void View() => L("view");
        public override void Clear() => L("clear");
        public override void Say(EclCharacter c, PodAiText text) => L("say", W(c), T(text), 10, 1);
        public override void CastBegun(EclCharacter c, byte spell) => L("castnow", spell, 1, 1);

        public override byte ClassLevel(EclCharacter c, byte cls)
        {
            L("level", W(c), cls);
            var lv = _case.GetProperty("levels")[W(c)];
            return cls < lv.GetArrayLength() ? (byte)lv[cls].GetInt32() : (byte)0;
        }

        public override bool HealTarget(EclCharacter c, ref byte b) { L("healt", W(c), b); return N("healt") != 0; }
        public override void Heal(EclCharacter c) => L("heal", W(c));
        public override sbyte AreaWorth(EclCharacter c, byte spell) { L("areaw", W(c), spell); return (sbyte)N("areaw"); }
        public override byte CastAi(EclCharacter c, byte spell) { L("castai", spell, 1); return (byte)N("castai"); }

        public override void Trigger(EclCharacter c, int trigger)
        {
            L("trig", W(c), trigger, Ai!.Morale);
            int i = _at.GetValueOrDefault("trig");
            _at["trig"] = i + 1;
            if (_case.GetProperty("ans").TryGetProperty("trig", out var q) && i < q.GetArrayLength() && q[i].GetInt32() >= 0)
                Ai.Morale = (byte)q[i].GetInt32();
        }

        public override byte FastestEnemy(EclCharacter c) { L("fast", W(c)); return (byte)N("fast"); }
        public override byte Movement(EclCharacter c) { L("move", W(c)); return (byte)N("move"); }
        public override void Surrender(EclCharacter c) => L("surr", W(c), 4, "surrender");
        public override void Toggle(EclCharacter c, byte[]? item) => L("toggle", I(item));
        public override void Recalc(EclCharacter c) => L("recalc", W(c));
        public override void AttacksLeft(EclCharacter c) => L("attleft", W(c));
        public override void Panel(EclCharacter c) => L("panel", W(c));

        public override IReadOnlyList<EclCharacter> Near(EclCharacter c, byte range, bool own)
        {
            L("near", W(c), range, own ? 1 : 0);
            return Next("near").EnumerateArray().Select(v => All[v.GetInt32()]).ToList();
        }

        public override byte[]? Readied(EclCharacter c, PodReadied slot)
        {
            var cr = _case.GetProperty("creatures")[W(c)];
            if (!cr.TryGetProperty("readied", out var rd))
                return null;
            string name = slot switch { PodReadied.Weapon => "weapon", PodReadied.OffHand => "off", PodReadied.Arrows => "arrows", _ => "bolts" };
            return rd.TryGetProperty(name, out var k) ? c.Items[k.GetInt32()] : null;
        }

        public override void Prompt(EclCharacter c, byte moves) => L("prompt", moves);
        public override byte DirectionToward(EclCharacter c, EclCharacter? target) { L("dirto", W(c), W(target)); return (byte)N("dirto"); }

        public override bool StepTest(EclCharacter c, int attempt, int baseDir, IReadOnlyList<byte> steps, out bool edge)
        {
            L("stept", W(c), attempt, baseDir);
            var a = Next("stept");
            edge = a[1].GetInt32() != 0;
            return a[0].GetInt32() != 0;
        }

        public override bool Flee(EclCharacter c) { L("flee", W(c)); return N("flee") != 0; }
        public override bool Seen(EclCharacter c) { L("seen", W(c), 0); return N("seen") != 0; }
        public override void Face(EclCharacter c, byte dir) => L("face", W(c), dir, 0, 0);

        public override void Move(EclCharacter c, byte facing)
        {
            L("moved", W(c), facing);
            int i = _at.GetValueOrDefault("moved");
            _at["moved"] = i + 1;
            var rec = Fight.Record(c);
            int mv = PodCombatRecord.ToModel(PodAi.RawMovement);
            if (_case.GetProperty("ans").TryGetProperty("moved", out var q) && i < q.GetArrayLength())
            {
                rec[mv] = (byte)q[i][0].GetInt32();
                c[PodAi.InPlay] = (byte)q[i][1].GetInt32();
            }
            else
                rec[mv] = (byte)Math.Max(0, rec[mv] - 2);
        }

        public override void AfterMove(EclCharacter c, byte facing) => L("after", W(c), facing);
        public override bool Helpless(EclCharacter c) { L("helpless", W(c)); return N("helpless") != 0; }
        public override void Terrain(EclCharacter c) => L("terrain", W(c), 0, 0);
        public override bool Ranged(EclCharacter c) { L("ranged", W(c)); return N("ranged") != 0; }
        public override bool Thrown(EclCharacter c) { L("thrown", W(c)); return N("thrown") != 0; }
        public override bool PartyHolds() { L("any_enemy", 1); return N("any_enemy") != 0; }
        public override bool CanTarget(EclCharacter c, EclCharacter target, bool own) { L("cantarget", W(c), W(target), own ? 1 : 0); return N("cantarget") != 0; }
        public bool ObstaclesCleared { get; private set; }
        public override void ObstaclesOn() => ObstaclesCleared = true;

        public override (byte X, byte Y) Square(EclCharacter c)
        {
            L("x", W(c));
            L("y", W(c));
            var xy = _case.GetProperty("xy")[W(c)];
            return ((byte)xy[0].GetInt32(), (byte)xy[1].GetInt32());
        }

        public override bool Sight(byte x, byte y, ref byte tx, ref byte ty, ref ushort length)
        {
            L("sight", x, y, tx, ty, length);
            var a = Next("sight");
            length = (ushort)a[1].GetInt32();
            return a[0].GetInt32() != 0;
        }

        public override byte Distance(EclCharacter c, EclCharacter target) { L("dist", W(c), W(target)); return (byte)N("dist"); }
        public override void ScrollView(byte x, byte y, byte dir) => L("scroll", x, y, 2, dir);
        public override void BeforeAttack(EclCharacter c, EclCharacter target) => L("sweep", W(c), W(target));

        public override bool FindAmmo(EclCharacter c, out byte[]? ammo)
        {
            L("ammo", W(c));
            int t = N("ammo");
            ammo = t >= 0 ? c.Items[t] : null;
            return t >= 0;
        }

        public override bool Attack(EclCharacter c, EclCharacter target, byte[]? ammo)
        {
            L("hit", W(c), W(target), 0, I(ammo));
            return N("hit") != 0;
        }

        public override byte Global(int n) => _global[n];
    }

    private static string? Find(string name) => PodCombatAiProgramTests.Find(name);

    /// <summary>PoD <c>tpov_0062:14e5</c>, readying, with the weapon worth <c>tpov_0062:135f</c> (each worth compared).</summary>
    [PodCombatAiProgramTests.FixtureFact("ai-ready.json")]
    public void Readying_matches_PoD_tpov_0062_14e5() => Check("ready");

    /// <summary>PoD <c>tpov_0062:04e4</c>, the AI's cast, with PoD <c>tpov_0062:0471</c>, PoD <c>tpov_0062:02e8</c> and
    /// PoD <c>tpov_0062:03ed</c> (the turn kind also runs PoD <c>tpov_0062:02d5</c>, a constant 0).</summary>
    [PodCombatAiProgramTests.FixtureFact("ai-cast.json")]
    public void The_cast_choice_matches_PoD_tpov_0062_04e4() => Check("cast");

    /// <summary>PoD <c>tpov_0062:11e7</c>, morale.</summary>
    [PodCombatAiProgramTests.FixtureFact("ai-morale.json")]
    public void Morale_matches_PoD_tpov_0062_11e7() => Check("morale");

    /// <summary>PoD <c>tpov_0062:10d1</c>, the key check.</summary>
    [PodCombatAiProgramTests.FixtureFact("ai-keys.json")]
    public void The_keys_match_PoD_tpov_0062_10d1() => Check("keys");

    /// <summary>PoD <c>tpov_0062:105f</c>, finish (with <c>tpov_00ec:2cf6</c> and the guard <c>tpov_00ec:2d45</c>).</summary>
    [PodCombatAiProgramTests.FixtureFact("ai-finish.json")]
    public void Finish_matches_PoD_tpov_0062_105f() => Check("finish");

    /// <summary>PoD <c>tpov_0062:024f</c>, the heal.</summary>
    [PodCombatAiProgramTests.FixtureFact("ai-heal.json")]
    public void The_heal_matches_PoD_tpov_0062_024f() => Check("heal");

    /// <summary>PoD <c>tpov_0062:07e7</c>, the step.</summary>
    [PodCombatAiProgramTests.FixtureFact("ai-step.json")]
    public void The_step_matches_PoD_tpov_0062_07e7() => Check("step");

    /// <summary>PoD <c>tpov_0062:0c1a</c>, move / attack (the step and readying as they are).</summary>
    [PodCombatAiProgramTests.FixtureFact("ai-attack.json")]
    public void Move_attack_matches_PoD_tpov_0062_0c1a() => Check("attack");

    /// <summary>PoD <c>tpov_0062:000f</c>, the turn (every routine of the unit below it as it is).</summary>
    [PodCombatAiProgramTests.FixtureFact("ai-turn.json")]
    public void The_turn_matches_PoD_tpov_0062_000f() => Check("turn");

    private static void Check(string kind)
    {
        var path = Find($"ai-{kind}.json")!;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        var steps = Convert.FromHexString(root.GetProperty("steps").GetString()!);
        var fails = new List<string>();
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var diff = Run(kind, k, root.GetProperty("defaults"), steps);
            if (diff is not null)
                fails.Add($"case {n}: {diff}");
        }
        Assert.True(fails.Count == 0, $"{kind}: {fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(12)));
        Assert.True(n >= 300, $"{kind}: only {n} cases");
    }

    private static string? Run(string kind, JsonElement k, JsonElement defaults, byte[] steps)
    {
        var table = new byte[16 * BaseItemTable.Count];
        if (k.TryGetProperty("item_rows", out var ir))
            foreach (var r in ir.EnumerateObject())
                Convert.FromHexString(r.Value.GetString()!).CopyTo(table, int.Parse(r.Name) * 16);
        var items = new BaseItemTable(table);
        var rows = new Dictionary<int, SpellInfo>();
        if (k.TryGetProperty("spell_rows", out var sr))
            foreach (var s in sr.EnumerateObject())
                rows[int.Parse(s.Name)] = SpellInfo.From(Convert.FromHexString(s.Value.GetString()!));
        var spells = new SpellTable(rows, 0x7F);
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var all = new List<EclCharacter>();
        var creatures = k.GetProperty("creatures").EnumerateArray().ToList();
        foreach (var cr in creatures)
        {
            var b = new byte[Rec];
            foreach (var f in cr.GetProperty("fields").EnumerateObject())
                b[Convert.ToInt32(f.Name, 16)] = (byte)f.Value.GetInt32();
            var c = new EclCharacter(b, Rec, CreatureLayout.Pod);
            foreach (var e in cr.GetProperty("effects").EnumerateArray())
                c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            if (cr.TryGetProperty("items", out var its))
                foreach (var it in its.EnumerateArray())
                    c.Items.Add(Convert.FromHexString(it.GetString()!));
            all.Add(c);
            memory.Party.Members.Add(c);
        }
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16], new byte[16],
            new byte[4], new byte[8], new byte[8], new byte[60]);
        var fight = new Fight(memory, new EncounterState(), items, rng.Next, new EndActionsController(), new CombatMap(tables))
        { Program = FightProgram.Cotab, Sotsb = true, Pod = true };
        for (int i = 0; i < all.Count; i++)
        {
            PodCombatRecord.Load(fight.Record(all[i]), Convert.FromHexString(creatures[i].GetProperty("combat").GetString()!));
            int t = creatures[i].GetProperty("target").GetInt32();
            fight.Record(all[i]).Other = t >= 0 ? all[t] : null;
        }
        var calls = new Script(fight, k, defaults, all);
        for (int i = 0; i < all.Count; i++)
            for (int j = 0; j < all[i].Items.Count; j++)
                calls.ItemIds[all[i].Items[j]] = i * 100 + j;
        var ai = new PodAi(fight, calls, steps, spells) { SpellOrderAsProgram = true };
        calls.Ai = ai;
        var cells = k.GetProperty("cells");
        int Cell(JsonElement e, string name) => e.GetProperty(name).GetInt32();
        ai.QuickMagic = Cell(cells, "quick") != 0;
        ai.Morale = (byte)Cell(cells, "morale");
        ai.HostileHp = (byte)Cell(cells, "hp");
        ai.HealLimit = (byte)Cell(cells, "c592");
        ai.PartyFacing = (byte)Cell(cells, "facing");
        ai.LastDir = (byte)Cell(cells, "last_dir");
        ai.Blocked = (byte)Cell(cells, "blocked");
        ai.Cell7FFC = (byte)Cell(cells, "c7ffc");
        ai.Attacking = (byte)Cell(cells, "attacking");
        ai.StepSeen = (byte)Cell(cells, "aef0");
        ai.WorthLogged = (it, p) => calls.Log.Add($"worth {calls.ItemIds[it]} {p}");
        var me = all[k.GetProperty("me").GetInt32()];
        int? result = null;
        switch (kind)
        {
            case "ready": ai.Ready(me, fight.Record(me).Other); break;
            case "cast": result = ai.CastChoice(me) ? 1 : 0; break;
            case "morale": result = ai.CheckMorale(me) ? 1 : 0; break;
            case "keys": result = ai.Keys(me) ? 1 : 0; break;
            case "finish": result = ai.Finish(me) ? 1 : 0; break;
            case "heal": result = ai.Heal(me) ? 1 : 0; break;
            case "step": ai.Step(me); break;
            case "attack": result = ai.MoveAttack(me) ? 1 : 0; break;
            default: ai.Turn(me); break;
        }
        var want = k.GetProperty("log").EnumerateArray()
            .Select(e => string.Join(' ', e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetInt32().ToString())))
            .ToList();
        for (int i = 0; i < Math.Max(want.Count, calls.Log.Count); i++)
        {
            string w = i < want.Count ? want[i] : "(end)", g = i < calls.Log.Count ? calls.Log[i] : "(end)";
            if (w != g)
                return $"call {i}: {g}, program {w}";
        }
        if (result is { } res && res != (k.GetProperty("result").GetInt32() != 0 ? 1 : 0))
            return $"answer {res}, program {k.GetProperty("result").GetInt32()}";
        var after = k.GetProperty("after");
        for (int i = 0; i < all.Count; i++)
        {
            var a = after[i];
            var raw = PodCombatRecord.Raw(fight.Record(all[i]));
            var wantRaw = Convert.FromHexString(a.GetProperty("combat").GetString()!);
            for (int b = 0; b < PodCombatRecord.Size; b++)
                if (b is < 9 or > 0x0C && raw[b] != wantRaw[b])
                    return $"creature {i} combat +{b:X2} {raw[b]:X2}, program {wantRaw[b]:X2}";
            int t = a.GetProperty("target").GetInt32();
            int gt = fight.Record(all[i]).Other is { } o ? all.IndexOf(o) : -1;
            if (gt != t)
                return $"creature {i} target {gt}, program {t}";
            var cr = creatures[i].GetProperty("fields");
            var changed = a.GetProperty("fields");
            for (int off = 0; off < Rec; off++)
            {
                string key = off.ToString("X");
                int wv = changed.TryGetProperty(key, out var cv) ? cv.GetInt32() : cr.TryGetProperty(key, out var fv) ? fv.GetInt32() : 0;
                bool pointer = off is >= 0x143 and < 0x147 || off is >= 0x1A7 and < 0x1B3 || off is >= 0x1D7 and < 0x1DF || off is >= 0x1E3 and < 0x1EB;
                if (!pointer && all[i][off] != wv)
                    return $"creature {i} +{off:X} {all[i][off]:X2}, program {wv:X2}";
            }
        }
        var ca = k.GetProperty("cells_after");
        var got = new (string Name, int Value)[]
        {
            ("quick", ai.QuickMagic ? 1 : 0), ("morale", ai.Morale), ("last_dir", ai.LastDir), ("blocked", ai.Blocked),
            ("c7ffc", ai.Cell7FFC), ("attacking", ai.Attacking), ("aef0", ai.StepSeen),
        };
        foreach (var (name, v) in got)
            if (Cell(ca, name) != v)
                return $"cell {name} {v}, program {Cell(ca, name)}";
        if ((k.GetProperty("arena6").GetInt32() == 0) != calls.ObstaclesCleared)
            return $"obstacle byte cleared {calls.ObstaclesCleared}, program {k.GetProperty("arena6").GetInt32()}";
        if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
            return $"RandSeed {rng.Seed:X8}, program {k.GetProperty("seed_after").GetUInt32():X8}";
        return null;
    }
}
