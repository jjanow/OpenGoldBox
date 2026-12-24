using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>The Dark Queen of Krynn's fight routines against the program run under emulation
/// (<c>tools/scripts/dqk_fight_oracle.py</c>, private fixture <c>dqk/program-v1.1/fight.json</c>; the routine ledger's Combat
/// area), on the ordinary kit's fight. Both sides draw from one generator, and its last state is compared too.</summary>
public sealed partial class DqkFightProgramTests
{
    private static readonly string? Fixture = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dqk", "program-v1.1", "fight.json");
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
                Skip = "needs the private fixture dqk/program-v1.1/fight.json";
            else if (DqkData.Dir is null)
                Skip = DqkData.SkipReason;
        }
    }

    private static readonly Lazy<Dictionary<string, List<JsonElement>>> Cases = new(() =>
        JsonDocument.Parse(File.ReadAllText(Fixture!)).RootElement.GetProperty("cases").EnumerateArray().Concat(TurnCases())
            .GroupBy(k => k.GetProperty("kind").GetString()!).ToDictionary(g => g.Key, g => g.ToList()));

    private static readonly Lazy<FightKit> Kit = new(() => DqkFight.Kit(new DqkGameDirectory(DqkData.Dir!))!);

    /// <summary>Every case of a kind; <paramref name="one"/> answers the port's result as the oracle writes its own.</summary>
    private static void Each(string kind, Func<Scene, string> one, Func<JsonElement, string>? want = null, bool draws = true,
        Lazy<Dictionary<string, List<JsonElement>>>? from = null)
    {
        var bad = new List<string>();
        var all = (from ?? Cases).Value[kind];
        for (int i = 0; i < all.Count; i++)
        {
            var s = new Scene(all[i]);
            string w = (want ?? (k => k.GetProperty("out").GetRawText()))(all[i]), g;
            try
            {
                g = one(s);
            }
            catch (Exception e)
            {
                g = e.GetType().Name + " " + e.Message + e.StackTrace?.Split('\n')[0];
            }
            if (g != w)
                bad.Add($"case {i}: program {w}, ours {g}");
            else if (draws && s.Seed != all[i].GetProperty("end").GetUInt32())
                bad.Add($"case {i}: {w}, but other draws");
        }
        Assert.True(all.Count >= 100, $"{all.Count} {kind} cases");
        Assert.True(bad.Count == 0, $"{bad.Count} of {all.Count} differ:\n" + string.Join("\n", bad.Take(40)));
    }

    private static string J(params int[] v) => "[" + string.Join(",", v) + "]";
    private static string J(IEnumerable<string> v) => "[" + string.Join(",", v) + "]";

    /// <summary>What the program's side traps: the triggers 0x07202 do nothing.</summary>
    private sealed class QuietEffects : IFightEffects
    {
        public void Trigger(int trigger, EclCharacter c, FightState fight) { }
        public void Removed(EclCharacter c, byte[] effect) { }
    }

    private sealed class Scene
    {
        public readonly JsonElement Case;
        public readonly Fight Fight;
        public readonly CombatMap Map;
        public readonly List<EclCharacter> All = [];
        public uint Seed;

        public Scene(JsonElement k)
        {
            Case = k;
            var memory = new EclMemory(profile: EclProfiles.Dqk11) { Party = new EclParty { CurrentIndex = 0 } };
            var g = Sparse(k.GetProperty("g").GetString()!, 0x400);
            Fight = Kit.Value.Create(memory, new EncounterState(), Next, new FightStartArea());
            Map = (CombatMap)Fight.Geometry!;
            g.AsSpan(1).CopyTo(memory.PodGlobals);
            var recs = k.GetProperty("recs").EnumerateArray().Select(r => Sparse(r.GetString()!, DqkRecord.Size)).ToList();
            var combs = k.GetProperty("combs").EnumerateArray().Select(r => Sparse(r.GetString()!, 0x18)).ToList();
            var effects = k.GetProperty("effects").EnumerateArray().ToList();
            var items = k.GetProperty("items").EnumerateArray().ToList();
            for (int i = 0; i < recs.Count; i++)
            {
                var c = new EclCharacter(recs[i], DqkRecord.Size, CreatureLayout.Dqk);
                foreach (var e in effects[i].EnumerateArray())
                    c.Effects.Add([e.GetByte(), 0, 0, 0xFF, 0, 0, 0, 0, 0]);
                foreach (var b in items[i].EnumerateArray())
                    c.Items.Add(Item(Convert.FromHexString(b.GetString()!)));
                All.Add(c);
                Load(Fight.Record(c), combs[i]);
            }
            memory.Party.Members.AddRange(All);
            Fight.State.Current = All[0];
            Fight.State.RoundCounter = 1;
            Fight.State.TeamCount[0] = Fight.State.TeamCount[1] = 0;
            Fight.Recalculate = _ => { };
            if (Fight.Effects is EffectHandlers h)
                h.Recalculate = _ => { };
            Array.Fill(Map.Arena.Bytes, (byte)0x17, CombatArena.HeaderSize, CombatArena.Width * CombatArena.Height);
            var places = k.GetProperty("places").EnumerateArray().ToList();
            for (int i = 0; i < All.Count; i++)
            {
                Map.SetSlotCreature(i + 1, All[i]);
                Map.SetSlotPosition(i + 1, places[i][0].GetInt32(), places[i][1].GetInt32());
                Map.SetSlotSize(i + 1, recs[i][0x18B] != 0 ? recs[i][0x8A] & 7 : 0);
            }
            Map.SlotCount = All.Count + 1;
            Map.Rebuild();
            Seed = k.GetProperty("seed").GetUInt32();
        }

        public EclCharacter Me => All[0];
        public EclCharacter Last => All[^1];
        public int Int(string name) => Case.GetProperty(name).GetInt32();
        public int[] Ints(string name) => Case.GetProperty(name).EnumerateArray().Select(v => v.GetInt32()).ToArray();

        public ushort Next(ushort n)
        {
            Seed = unchecked(Seed * 1103515245 + 12345);
            return n == 0 ? (ushort)0 : (ushort)((Seed >> 16) % n);
        }

        /// <summary>The fight's effects without triggers, as the oracle runs it.</summary>
        public void Quiet()
        {
            if (Fight.Effects is EffectHandlers h)
                h.TriggersOff = true;
        }

        public static byte[] Sparse(string text, int size)
        {
            var b = new byte[size];
            for (int i = 0; i < text.Length; i += 5)
                b[Convert.ToInt32(text.Substring(i, 3), 16)] = Convert.ToByte(text.Substring(i + 3, 2), 16);
            return b;
        }

        /// <summary>Her 0x18-byte combat record: a word for the initiative, then ours one byte on.</summary>
        private static void Load(CombatRecord rec, byte[] raw)
        {
            for (int k = 0; k < 0x18; k++)
                if (k != 4 && (k < 4 ? k : k - 1) is var to && to < CombatRecord.Size)
                    rec[to] = raw[k];
        }

        /// <summary>Her 61-byte item in Pools' 63.</summary>
        public static byte[] Item(byte[] b)
        {
            var i = new byte[63];
            (i[0x2E], i[0x2F], i[0x30], i[0x31]) = (b[0x28], b[0x29], b[0x2A], b[0x2B]);
            (i[0x37], i[0x38]) = (b[0x2C], b[0x2D]);
            (i[0x32], i[0x33], i[0x34], i[0x36]) = (b[0x30], b[0x31], b[0x32], b[0x34]);
            (i[0x39], i[0x3C], i[0x3D], i[0x3E]) = (b[0x35], b[0x36], b[0x37], b[0x38]);
            return i;
        }
    }

    // ---- the kinds ----

    [OracleFact]
    public void Saving_throws_08576() => Each("save", s =>
        ((EffectHandlers)s.Fight.Effects).SavingThrow(s.Me, s.Int("type"), s.Int("bonus")) ? "1" : "0");

    [OracleFact]
    public void Movement_0A63F() => Each("speed", s => $"{s.Fight.PodMovement(s.Me)}");

    [OracleFact]
    public void Taunt_06CF5() => Each("taunt", s =>
    {
        s.Quiet();
        s.Fight.DqkTaunt(s.Me);
        return J(s.All.Select(c => J([.. c.Effects.Select(e => (int)e[0])])));
    });

    [OracleFact]
    public void Round_start_24D64() => Each("begin", s =>
    {
        s.Fight.State.RoundCounter = (byte)s.Int("round");
        var g = s.Fight.Memory.PodGlobals;
        var r = s.Fight.Record(s.Me);
        PodRoundStart.BeginRound(s.Me, r, s.Fight.State, s.Fight.Items, s.Next, new QuietEffects(),
            s.Map.ProbePod(s.Me, CombatTables.Center).Special, g[PodRoundStart.SurpriseByte], g[PodRoundStart.PartyMoveByte]);
        r[CombatRecord.Movement] = s.Fight.PodMovement(s.Me);
        return J(r[0], r[1], r[2], r.InitiativeValue, r[CombatRecord.AttackPhase], r[CombatRecord.Movement], r[CombatRecord.MadeAttack],
            s.Me[CreatureField.Attacks], s.Me[CreatureField.Attacks + 1]);
    });

    [OracleFact]
    public void Leadership_29B32() => Each("lead", s =>
    {
        DqkLeadership.Apply(s.All, c => PodRecalc.Level(c.Record, DqkLeadership.KnightClass), s.Next);
        return J([.. s.All.Select(c => (int)c[CreatureField.AutoCombat])]);
    });

    [OracleFact]
    public void Worth_of_a_target_2902C() => Each("worth", s =>
        $"{(byte)s.Fight.PodAim!.Worth(s.Last, s.Int("spell"), (byte)s.Int("side"))}");

    [OracleFact]
    public void Worth_of_a_weapon_2F081() => Each("weapon", s =>
    {
        var g = s.Ints("guard");
        var guard = new PodAi.PodTargetGuard((byte)g[1], (byte)g[3], g[0] != 0, g[2] != 0);
        return J([.. s.Me.Items.Select(i => (int)Ai(s).WeaponWorth(s.Me, i, guard))]);
    });

    [OracleFact]
    public void Morale_2EF27() => Each("morale", s =>
    {
        s.Quiet();
        var ai = Ai(s);
        ai.HostileHp = (byte)s.Int("hp");
        ai.CheckMorale(s.Last);
        return J(s.Fight.Record(s.Last)[0x14], ai.Morale);
    });

    [OracleFact]
    public void Placement_2D554() => Each("place", s =>
    {
        FightPlacement.PlaceAllPod(s.Fight, s.Map, new FightStartArea { PodSides = s.Int("sides"), PartyFacing = s.Int("facing") });
        var slots = new List<string>();
        for (int k = 1; k <= s.All.Count; k++)
            if (s.Map.SlotCreature(k) is { } c)
                slots.Add(J(s.All.IndexOf(c), s.Map.SlotPosition(k).X, s.Map.SlotPosition(k).Y, s.Map.SlotSize(k)));
        return $"{J(slots)} {Cells(s, 0x17)} {J([.. s.All.Select(c => (int)s.Fight.Record(c)[CombatRecord.Facing])])}";
    }, k => $"{k.GetProperty("out").GetRawText()} {k.GetProperty("cells").GetRawText()} {k.GetProperty("faces").GetRawText()}");

    private static string Cells(Scene s, byte ground) =>
        J(Enumerable.Range(0, 1250).Where(i => s.Map.Arena[i % 50, i / 50] != ground).Select(i => J(i, s.Map.Arena[i % 50, i / 50])));

    /// <summary>The features outdoors; the program asks for the ground's bits with 0x2C473, which the oracle scripts.</summary>
    [OracleFact]
    public void Wilderness_features_2C869() => Each("ground", s =>
    {
        Array.Fill(s.Map.Arena.Bytes, (byte)0x45, CombatArena.HeaderSize, CombatArena.Width * CombatArena.Height);
        ArenaBuilder.PodFeatures(s.Map.Arena, s.Map.Tables, (byte)s.Int("bits"), s.Next, dqk: true);
        return Cells(s, 0x45);
    });

    [OracleFact]
    public void Stab_from_behind_274EF() => Each("back", s => s.Fight.IsBackstabPod(s.Me, s.Last) ? "1" : "0");

    [OracleFact]
    public void Attacks_26177() => Each("attacks", s =>
    {
        s.Quiet();
        s.Last[FightRules.Status] = 0;
        s.Last[FightRules.InPlay] = 1;
        s.Last.Hp = s.Int("targetHp");
        var o = s.Fight.RollAttacksPod(s.Me, s.Last, s.Int("behind") != 0, null);
        var st = s.Fight.State;
        return J(s.Last.Hp, s.Last[FightRules.Status], s.Last[FightRules.InPlay], s.Me[CreatureField.Attacks], s.Me[CreatureField.Attacks + 1],
            st.HitsMade[1], st.HitsMade[2], st.AttacksMade[1], st.AttacksMade[2], o.ActionsDone ? 1 : 0);
    });

    [OracleFact]
    public void Turning_the_undead_25E77() => Each("turn", s =>
    {
        s.Quiet();
        PodTurnUndead.Run(s.Fight, s.Me, s.Fight.PodTurn);
        return J(s.All.Select(c => J(c[FightRules.Status], c[FightRules.InPlay], s.Fight.Record(c)[CombatRecord.Turned])));
    });

    /// <summary>The program's side traps the recalculation, the names, the effects and the level check.</summary>
    private sealed class AfterCalls(List<EclCharacter> all) : IPodAfterCombatCalls
    {
        public readonly List<int> Left = [];
        public void RemoveEffect(EclCharacter c, byte id) { }
        public void NameItem(byte[] item, EclCharacter? owner) { }
        public byte LevelCheck(EclCharacter c) => 0;
        public void Recalculate(EclCharacter c) { }
        public void CreatureLeft(EclCharacter c, bool freeIcon, bool keepCount) => Left.Add(all.IndexOf(c));
        public void FreeCombatRecord(EclCharacter c) { }
        public void ClearScreen() { }
        public void PartyGoneScreen() { }
        public void SummaryScreen(PodSummaryLine line, int share, bool experienceLines, PodSummaryLootLine loot) { }
        public void Treasure(TreasureRules rules) { }
        public void View() { }
        public void PoolMoney() { }
        public void ShareMoney() { }
        public void DetectMagic(byte spell) { }
        public void TakeMoney() { }
        public void Redraw() { }
        public void RefreshCurrent() { }
        public bool GiveItem(byte[] item) => false;
        public void End() { }
    }

    [OracleFact]
    public void Like_items_join_4A32B() => Each("bundle", s =>
    {
        var st = new PodAfterCombatState { Dqk = true };
        var pile = s.Case.GetProperty("before").EnumerateArray().Select(b => Scene.Item(Convert.FromHexString(b.GetString()!))).ToList();
        st.Items.AddRange(pile);
        new PodAfterCombat(s.Fight.Memory.Party!, s.Fight.Record, () => s.Fight.Memory.PodGlobals, st, new AfterCalls(s.All)).Bundle(pile[0]);
        return J(st.Items.Select(i => J(pile.IndexOf(i), i[0x39])));
    });

    /// <summary>What a player gets where the program keeps two bundles of 20 apart (the last after case, once 122): one of 40, names
    /// hidden or not (original-bugs.md).</summary>
    [OracleFact]
    public void In_play_like_items_join_by_the_count()
    {
        foreach (byte hidden in new byte[] { 0, 7 })
        {
            var s = new Scene(Cases.Value["after"][^1]);
            foreach (var i in s.All.SelectMany(c => c.Items))
                i[0x35] = hidden;
            var st = new PodAfterCombatState { Dqk = true };
            var m = s.Fight.Memory;
            new PodAfterCombat(m.Party!, s.Fight.Record, () => m.PodGlobals, st, new AfterCalls(s.All)).Results();
            Assert.Equal("[[5,40],[105,1]]", J(st.Items.Select(i => J(i[0x2E], i[0x39]))));
        }
    }

    [OracleFact]
    public void After_the_fight_4A8B3_4B4D0() => Each("after", s =>
    {
        var calls = new AfterCalls(s.All);
        var st = new PodAfterCombatState { Dqk = true, KeepPileSlip = true, Share = s.Int("share") };
        var m = s.Fight.Memory;
        var step = new PodAfterCombat(m.Party!, s.Fight.Record, () => m.PodGlobals, st, calls);
        step.Results();
        step.RemoveMonsters();
        return $"left {J([.. calls.Left])} pile {J(st.Items.Select(i => J(i[0x2E], i[0x2F], i[0x32], i[0x39], i[0x36])))} " +
               $"money [{string.Join(",", st.Money)}] share {st.Share} " +
               $"flags {J(st.PartyGone, st.Fled, st.Won, st.MonstersFound, st.OutOfPlay, m.PodGlobals[0x14])} " +
               J(s.All.Select(c => $"[{c[FightRules.Status]},{c[FightRules.InPlay]},{c.Hp},{c.PoolsRecord.DWord(0x172)}]"));
    }, k =>
    {
        string R(string n) => k.GetProperty(n).GetRawText();
        return $"left {R("left")} pile {R("pile")} money {R("money")} share {R("shareAfter")} flags {R("flags")} {R("out")}";
    });

    private static PodAi Ai(Scene s) => (PodAi)((FightKit.AllQuickController)s.Fight.Controller).Ai.PodTurn!;
}
