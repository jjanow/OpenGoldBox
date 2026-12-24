using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;
using GoldBox.Data.Module.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>Death Knights v1.10's own fight rules against the program run under emulation
/// (<c>tools/scripts/dkk_fight_oracle.py</c>, private fixture <c>dkk/program-v1.10/fight.json</c>; docs/re/dkk-combat.md).</summary>
public sealed class DkkFightProgramTests
{
    private static readonly string? Fixture = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", "fight.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (Fixture is null)
                Skip = "needs the private fixture dkk/program-v1.10/fight.json";
        }
    }

    public sealed class OracleDataFactAttribute : FactAttribute
    {
        public OracleDataFactAttribute()
        {
            if (Fixture is null)
                Skip = "needs the private fixture dkk/program-v1.10/fight.json";
            else if (!DkkData.Present)
                Skip = DkkData.SkipReason;
        }
    }

    /// <summary>Every case of a kind; <paramref name="one"/> answers what differs, or null.</summary>
    private static void Each(string kind, int atLeast, Func<JsonElement, string?> one)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Fixture!));
        var bad = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray().Where(k => k.GetProperty("kind").GetString() == kind))
        {
            n++;
            if (one(k) is { } text)
                bad.Add($"case {n}: {text}");
        }
        Assert.True(n >= atLeast, $"{n} {kind} cases");
        Assert.True(bad.Count == 0, $"{bad.Count} of {n} differ:\n" + string.Join("\n", bad.Take(12)));
    }

    private static int Int(JsonElement k, string name) => k.GetProperty(name).GetInt32();
    private static uint Seed(JsonElement k, string name = "seed") => k.GetProperty(name).GetUInt32();
    private static int[] Ints(JsonElement k, string name) => k.GetProperty(name).EnumerateArray().Select(v => v.GetInt32()).ToArray();

    private static EclCharacter Creature(JsonElement sparse)
    {
        var bytes = new byte[DkkRecord.Size];
        foreach (var p in sparse.EnumerateObject())
            bytes[Convert.ToInt32(p.Name, 16)] = (byte)p.Value.GetInt32();
        return new EclCharacter(bytes, DkkRecord.Size, CreatureLayout.Dkk);
    }

    private static List<EclCharacter> Creatures(JsonElement k) => k.GetProperty("records").EnumerateArray().Select(Creature).ToList();

    private static Fight Fight_(IEnumerable<EclCharacter> list, Func<ushort, ushort> random, IFightGeometry? geometry = null, IFightEffects? effects = null)
    {
        var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty { CurrentIndex = 0 } };
        foreach (var c in list)
            memory.Party.Members.Add(c);
        return new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 256]), random, new EndActionsController(),
            geometry ?? new GridGeometry(), effects) { Cok = true, Dkk = true, Program = FightProgram.Cotab };
    }

    private sealed class TurnLog(Fight fight, int[] order, List<string> log, List<EclCharacter> all, byte[] table)
        : CokTurnCalls(fight, i => (sbyte)table[i])
    {
        private int I(EclCharacter? c) => c is null ? -1 : all.IndexOf(c);
        public override IReadOnlyList<EclCharacter> Enemies(EclCharacter c)
        {
            log.Add("count");
            return order.Select(i => all[i]).Where(e => e[FightRules.InPlay] != 0).ToList();
        }
        public override void Shown(EclCharacter t)
        {
            log.Add($"show {I(t)}");
            log.Add($"panel {I(t)}");
        }
        public override void Flees(EclCharacter t)
        {
            log.Add($"fled {I(t)} 3");
            if (t[FightRules.InPlay] == 0)
                return;
            t[FightRules.Status] = (byte)CreatureStatus.Fled;
            t[FightRules.InPlay] = 0;
        }
        public override void RemoveFromMap(EclCharacter t) => log.Add($"remove {I(t)}");
        public override void Line(EclCharacter? c, FightNotice notice) =>
            log.Add(notice == FightNotice.NothingHappens ? "nothing" : $"line {I(c)}");
        public override void CountTeams() => log.Add("teams");
        public override bool EndActions(EclCharacter c)
        {
            log.Add($"end {I(c)}");
            return true;
        }
    }

    /// <summary>Turn undead <c>tpov_0089:119b</c> with its search <c>:13bc</c>.</summary>
    [OracleFact]
    public void Turn_undead_matches_the_program() => Each("turn", 500, k =>
    {
        var all = Creatures(k);
        var rng = new TurboPascalRandom(Seed(k));
        var fight = Fight_(all, rng.Next);
        fight.Memory.Write(DkkTurnUndead.HarderCell, (ushort)Int(k, "harder"));
        var combats = k.GetProperty("combats").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
        {
            fight.Record(all[i])[CombatRecord.Turned] = (byte)combats[i][0].GetInt32();
            fight.Record(all[i])[CombatRecord.TriedTurning] = (byte)combats[i][1].GetInt32();
        }
        var log = new List<string>();
        CokTurnUndead.Run(fight, all[0], new TurnLog(fight, Ints(k, "order"), log, all, Convert.FromHexString(k.GetProperty("table").GetString()!)));
        var want = k.GetProperty("log").EnumerateArray().Select(v => v.GetString()!).ToList();
        var wantC = k.GetProperty("creatures").EnumerateArray().Select(c => string.Join(",", c.EnumerateArray())).ToList();
        var got = all.Select(c => $"{c[FightRules.Status]},{c[FightRules.InPlay]},{fight.Record(c)[CombatRecord.Turned]},{fight.Record(c)[CombatRecord.TriedTurning]}").ToList();
        return want.SequenceEqual(log) && wantC.SequenceEqual(got) && rng.Seed == Seed(k, "after") ? null
            : $"[{string.Join(", ", log)}] want [{string.Join(", ", want)}], {string.Join(" ", got)} want {string.Join(" ", wantC)}";
    });

    /// <summary>The worth of a spell on one creature, <c>tpov_0089:3fd5</c>.</summary>
    [OracleFact]
    public void Spell_worth_matches_the_program() => Each("worth", 1300, k =>
    {
        var t = Creature(k.GetProperty("target"));
        var c = new EclCharacter(new byte[DkkRecord.Size], DkkRecord.Size, CreatureLayout.Dkk);
        t.Effects.AddRange(Ints(k, "effects").Select(e => new byte[] { (byte)e, 0, 0, 0, 0, 0, 0, 0, 0 }));
        c.Effects.AddRange(Ints(k, "current").Select(e => new byte[] { (byte)e, 0, 0, 0, 0, 0, 0, 0, 0 }));
        int spell = Int(k, "spell");
        var entry = new byte[16];
        entry[1] = (byte)Int(k, "level");
        entry[10] = (byte)Int(k, "effect");
        var fight = Fight_([c, t], _ => 0);
        fight.State.Current = c;
        var aim = new PodAim(fight, new SpellTable(new Dictionary<int, SpellInfo> { [spell] = SpellInfo.From(entry) }, 0x80))
        {
            EnemiesNearSeam = (_, _, _) => Int(k, "near"),
        };
        int got = (byte)aim.Worth(t, spell, 0);
        return got == Int(k, "worth") ? null : $"spell {spell:X2}: {got} want {Int(k, "worth")}";
    });

    /// <summary>The computer's spell list <c>tpov_004e:03ee</c>, as <c>:056c</c> asks through it.</summary>
    [OracleFact]
    public void Spell_order_matches_the_program() => Each("order", 200, k =>
    {
        var c = new EclCharacter(new byte[DkkRecord.Size], DkkRecord.Size, CreatureLayout.Dkk);
        Convert.FromHexString(k.GetProperty("caster").GetString()!).CopyTo(c.Record, DkkRecord.Size - 0xDC);
        var table = new SpellTable(k.GetProperty("spells").EnumerateArray().Select((s, i) => (s, i)).ToDictionary(p => p.i, p =>
        {
            var e = new byte[16];
            e[11] = (byte)p.s[0].GetInt32();
            e[13] = (byte)p.s[1].GetInt32();
            return SpellInfo.From(e);
        }), 0x80);
        var asked = new List<int>();
        foreach (byte s in MonsterAi.SpellOrderDkk(c, table, asProgram: true))
            if (asked.Count == 0 || asked[^1] != s)
                asked.Add(s);
        var want = Ints(k, "asked");
        int yes = Int(k, "yes");
        bool stopped = yes > 0 && asked.Count >= yes;
        var got = stopped ? asked.Take(yes) : asked;
        return want.SequenceEqual(got) && Int(k, "spell") == (stopped ? asked[yes - 1] : 0) ? null
            : $"[{string.Join(",", got)}] want [{string.Join(",", want)}]";
    });

    /// <summary>The round start <c>tpov_0089:0000</c>: the initiative, the flags and the second attack's count.</summary>
    [OracleFact]
    public void Round_start_matches_the_program() => Each("round", 300, k =>
    {
        var c = Creature(k.GetProperty("record"));
        var rng = new TurboPascalRandom(Seed(k));
        var fight = Fight_([c], rng.Next);
        EncounterHost.WriteCell(fight.Memory, FightRules.SurpriseCell, (ushort)Int(k, "surprise"));
        fight.State.RoundCounter = (byte)Int(k, "round");
        var rec = fight.Record(c);
        var before = Convert.FromHexString(k.GetProperty("combat").GetString()!);
        for (int i = 0; i < 0x16; i++)
            rec[i] = before[i];
        fight.BeginRoundDkk(c);
        var want = Convert.FromHexString(k.GetProperty("out").GetString()!);
        // +1 (casting) needs the map's probe: checked without a cloud; +5..+7 belong to the trapped routines
        var bytes = new[] { 0, 2, 3, 4, 8 }.Concat(Int(k, "cloud") == 0 ? [1] : Array.Empty<int>());
        var bad = bytes.Where(i => rec[i] != want[i]).Select(i => $"+{i:X} {rec[i]} want {want[i]}").ToList();
        if (c[CreatureField.Attacks + 1] != Int(k, "second"))
            bad.Add($"second {c[CreatureField.Attacks + 1]} want {Int(k, "second")}");
        if (rng.Seed != Seed(k, "after"))
            bad.Add("RandSeed");
        return bad.Count == 0 ? null : string.Join(", ", bad);
    });

    /// <summary>The knights' leadership <c>tpov_0089:4acf</c> with its chance <c>:4a25</c>.</summary>
    [OracleFact]
    public void Leadership_matches_the_program() => Each("lead", 300, k =>
    {
        var all = Creatures(k);
        var rng = new TurboPascalRandom(Seed(k));
        DkkLeadership.Apply(all, rng.Next);
        var got = all.Select(c => (int)c[CreatureField.AutoCombat]).ToArray();
        return got.SequenceEqual(Ints(k, "auto")) && rng.Seed == Seed(k, "after") ? null
            : $"[{string.Join(",", got)}] want [{string.Join(",", Ints(k, "auto"))}]";
    });

    private sealed class Answers(int distance, int direction) : IFightGeometry
    {
        public int DirectionToward(EclCharacter from, EclCharacter to) => direction;
        public int Distance(EclCharacter a, EclCharacter b) => distance;
    }

    private sealed class Triggers(List<EclCharacter> all, int bump) : IFightEffects
    {
        public readonly List<string> Lines = [];
        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            Lines.Add($"{all.IndexOf(c)} {trigger}");
            if (trigger != 4)
                return;
            fight.PendingDamage = (byte)(fight.PendingDamage + bump);
            fight.DamageFlags = 7;
        }
        public void Removed(EclCharacter c, byte[] effect) { }
    }

    /// <summary>The weapon damage <c>tpov_0089:014f</c> with the backstab <c>:27c1</c>.</summary>
    [OracleFact]
    public void Weapon_damage_and_backstab_match_the_program() => Each("stab", 500, k =>
    {
        var all = Creatures(k);
        if (k.GetProperty("weapon").ValueKind == JsonValueKind.Number)
        {
            var item = new byte[0x3F];
            item[0x2E] = (byte)Int(k, "weapon");
            item[CombatRules.ItemEquipped] = 1;
            all[0].Items.Add(item);
        }
        var rng = new TurboPascalRandom(Seed(k));
        var log = new Triggers(all, Int(k, "bump"));
        var fight = Fight_(all, rng.Next, new Answers(Int(k, "dist"), Int(k, "dir")), log);
        for (int i = 0; i < 2; i++)
        {
            var b = Convert.FromHexString(k.GetProperty("combats")[i].GetString()!);
            fight.Record(all[i])[CombatRecord.FlankCount] = b[0xF];
            fight.Record(all[i])[CombatRecord.Facing] = b[9];
        }
        int got = fight.WeaponDamageCok(all[0], all[1], Int(k, "phase"));
        var want = k.GetProperty("log").EnumerateArray().Select(l => $"{l[0].GetInt32()} {l[1].GetInt32()}");
        return got == Int(k, "damage") && fight.State.DamageFlags == Int(k, "flags") && rng.Seed == Seed(k, "after") && want.SequenceEqual(log.Lines)
            ? null : $"{got} want {Int(k, "damage")}";
    });

    /// <summary>The ageing after a fight, <c>tpov_004b:0264</c>: who is warned and who dies.</summary>
    [OracleFact]
    public void Ageing_matches_the_program() => Each("age", 300, k =>
    {
        var all = Creatures(k);
        var fight = Fight_(all, _ => 0);
        var single = Ints(k, "single");
        var got = new List<string>();
        for (int i = 0; i < all.Count; i++)
        {
            fight.Record(all[i])[CombatRecord.NotParty] = (byte)single[i];
            var v = DkkAging.Test(all[i], fight.Record(all[i]));
            if (v == SotsbAging.Verdict.Warning)
                got.Add($"warn {i}");
            if (v == SotsbAging.Verdict.Dies)
                got.Add($"dies {i} 8");
        }
        var want = k.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray())).ToList();
        return want.SequenceEqual(got) ? null : $"[{string.Join(", ", got)}] want [{string.Join(", ", want)}]";
    });

    private static string? Arena(JsonElement k, Action<CombatArena, CombatTables, Func<ushort, ushort>> build, CombatTables tables)
    {
        var arena = new CombatArena();
        var rng = new TurboPascalRandom(Seed(k));
        build(arena, tables, rng.Next);
        var want = Convert.FromHexString(k.GetProperty("arena").GetString()!);
        for (int i = 0; i < want.Length; i++)
            if (arena.Bytes[CombatArena.HeaderSize + i] != want[i])
                return $"cell ({i % 50}, {i / 50}) = {arena.Bytes[CombatArena.HeaderSize + i]}, program {want[i]}";
        return rng.Seed == Seed(k, "after") ? null : "RandSeed";
    }

    /// <summary>The 3D arena <c>tpov_0051:0892</c>.</summary>
    [OracleDataFact]
    public void Dungeon_arena_matches_the_program()
    {
        var tables = DkkFight.Kit(DkkData.Open())!.Tables;
        Each("dungeon", 80, k => Arena(k, (arena, t, random) => ArenaBuilder.BuildDungeonDkk(arena, t,
            new AreaMap(Convert.FromHexString(k.GetProperty("planes").GetString()!)) { Bounded = DkkImporter.NoWrapScripts.Contains(Int(k, "script")) },
            Int(k, "x"), Int(k, "y"), random), tables));
    }

    /// <summary>The outdoor arena <c>tpov_0051:107e</c>, with and without the river.</summary>
    [OracleDataFact]
    public void Outdoor_arena_matches_the_program()
    {
        var tables = DkkFight.Kit(DkkData.Open())!.Tables;
        Each("wild", 40, k => Arena(k, (arena, t, random) => ArenaBuilder.BuildOutdoorPod(arena, t, Int(k, "river") != 0, random), tables));
    }
}
