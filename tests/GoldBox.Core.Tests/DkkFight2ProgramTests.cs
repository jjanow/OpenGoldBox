using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;
using GoldBox.Data.Module.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>Death Knights v1.10's moves, aim, computer turn and placement (units <c>tpov_0089</c>, <c>tpov_004e</c>,
/// <c>tpov_0051</c>, <c>tpov_004b</c>) against the program run under emulation (<c>tools/scripts/dkk_fight2_oracle.py</c>,
/// private fixture <c>dkk/program-v1.10/fight2.json</c>; docs/re/dkk-combat.md). The attack <c>tpov_0089:1954</c>, the cast
/// <c>:258e</c>, the triggers, the menu's keys and the ally question are answered by the case on both sides.</summary>
[Collection("PodHostScreens")] // FightPlacement.PodKeepPlacementTeamBug is static
public sealed partial class DkkFight2ProgramTests
{
    private static readonly string? Fixture = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", "fight2.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleTheoryAttribute : TheoryAttribute
    {
        public OracleTheoryAttribute()
        {
            if (Fixture is null)
                Skip = "needs the private fixture dkk/program-v1.10/fight2.json";
            else if (!DkkData.Present)
                Skip = DkkData.SkipReason;
        }
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute() => Skip = new OracleTheoryAttribute().Skip;
    }

    private static readonly Lazy<FightKit> Kit = new(() => DkkFight.Kit(DkkData.Open())!);
    private static readonly Lazy<ILookup<string, JsonElement>> Cases = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Fixture!));
        return doc.RootElement.GetProperty("cases").EnumerateArray().Select(e => e.Clone()).ToLookup(e => e.GetProperty("kind").GetString()!);
    });

    private static int Int(JsonElement c, string name) => c.GetProperty(name).GetInt32();
    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();
    private static int[] Ints(JsonElement c, string name) => Ints(c.GetProperty(name));
    private static string Entry(JsonElement e) => e.ValueKind == JsonValueKind.Array
        ? string.Join(' ', e.EnumerateArray().Select(x => x.ToString())) : e.ToString();

    /// <summary>Bytes stored as offset (3 hex digits) and value (2), the others <paramref name="fill"/>.</summary>
    private static byte[] Sparse(JsonElement e, int size, byte fill = 0)
    {
        var b = new byte[size];
        Array.Fill(b, fill);
        var v = e.GetString()!;
        for (int i = 0; i < v.Length; i += 5)
            b[Convert.ToInt32(v.Substring(i, 3), 16)] = Convert.ToByte(v.Substring(i + 3, 2), 16);
        return b;
    }

    /// <summary>The entries of <c>tpov_004b:0ccc</c> by the program's number.</summary>
    private static readonly FightCommand[] MenuOrder = [FightCommand.Move, FightCommand.Aim, FightCommand.Use, FightCommand.Cast, FightCommand.Turn,
        FightCommand.Guard, FightCommand.Quick, FightCommand.Delay, FightCommand.Bandage, FightCommand.Yell, FightCommand.View,
        FightCommand.Speed, FightCommand.End];

    /// <summary>The case's side of the fight: the scripted triggers, spells, keys and questions, and the calls in order.</summary>
    private sealed class Script(JsonElement c) : IFightSpells, IFightEffects, IFightMenuChooser, IFightController
    {
        public readonly List<EclCharacter> All = [];
        public readonly List<string> Log = [];
        public Queue<string> Keys = new(), Answers = new();
        private readonly HashSet<(int, int)> _refused = [.. c.GetProperty("refused").EnumerateArray().Select(b => (b[0].GetInt32(), b[1].GetInt32()))];
        private readonly Queue<int> _morale = new(Ints(c, "script"));

        public void Trigger(int trigger, EclCharacter who, FightState fight)
        {
            Log.Add($"trig {trigger} {All.IndexOf(who)}");
            if (_refused.Contains((trigger, All.IndexOf(who))))
                fight.TargetBlocked = 1;
            if (trigger == 0x11 && _morale.TryDequeue(out int m) && m >= 0)
                fight.Morale = (byte)m;
        }
        public void Removed(EclCharacter who, byte[] effect) { }
        public void TerrainCotab(EclCharacter who, FightState fight, bool moved) => Log.Add($"terrain {(moved ? 1 : 0)}");

        public IReadOnlyList<int> Castable(Fight fight, EclCharacter caster) => [];
        bool IFightSpells.Cast(Fight fight, EclCharacter caster, int spell, EclCharacter? target, (int X, int Y)? square) => throw new InvalidOperationException();
        public bool CastAuto(Fight fight, EclCharacter caster, int spell)
        {
            Log.Add($"cast 1 {spell}");
            return Int(c, "took") != 0;
        }
        public bool ContinueCastingAuto(Fight fight, EclCharacter caster)
        {
            Log.Add($"cast {fight.Record(caster)[CombatRecord.SpellCast]}");
            return true;
        }

        private string Key()
        {
            string k = Keys.Count > 0 ? Keys.Dequeue() : "Esc";
            Log.Add($"key {k}");
            return k;
        }

        public AimKey ChooseAim(FightMenu menu, AimView view)
        {
            if (view.Candidate is { } cand)
                Log.Add($"panel {All.IndexOf(cand)}");
            Log.Add($"aim {(view.TargetOffered ? 1 : 0)}");
            return Key() switch
            {
                "N" => AimKey.Next, "P" => AimKey.Prev, "M" => AimKey.Manual, "T" => AimKey.Target, "C" => AimKey.Center,
                "E" or "Esc" => AimKey.Exit,
                _ => AimKey.Other,
            };
        }

        private static readonly string[] Dirs = ["Up", "PgUp", "Right", "PgDn", "Down", "End", "Left", "Home"];

        public ManualInput ChooseManual(FightMenu menu, ManualView view)
        {
            if (view.Creature is { } who)
                Log.Add($"panel {All.IndexOf(who)}");
            Log.Add($"walk {(view.TargetOffered ? 1 : 0)} {view.X} {view.Y}");
            string k = Key();
            return k switch
            {
                "T" => ManualInput.Target,
                "E" or "Esc" => ManualInput.Exit,
                "Space" => ManualInput.Center,
                _ => new ManualInput(Array.IndexOf(Dirs, k)),
            };
        }

        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally)
        {
            string a = Answers.Count > 0 ? Answers.Dequeue() : "N";
            Log.Add($"ask {a}");
            return a == "Y";
        }
        public void Notice(FightNotice notice, EclCharacter? who) { }
        // the frame of a turn, unit 004b
        public void Terrain(EclCharacter who, FightState fight) => Log.Add("terrain 0");
        bool IFightSpells.ContinueCasting(Fight fight, EclCharacter caster, int spell, IReadOnlyList<EclCharacter> targets, (int X, int Y)? square) => true;

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries)
        {
            Log.Add("entries " + string.Join(' ', entries.Select(e => Array.IndexOf(MenuOrder, e)).Order()));
            string k = Key();
            return k switch
            {
                "Esc" => FightCommand.End, // the case's keys are used up: a difference
                "x20" => FightCommand.PartyToManual, "x32" => FightCommand.ToggleQuickMagic, "x2D" => FightCommand.GodsIntervene,
                "x10" or "x1E" => FightCommand.AllQuick,
                _ => MenuOrder[int.Parse(k)],
            };
        }

        public SpeedCommand ChooseSpeed(FightMenu menu, byte speed, IReadOnlyList<SpeedCommand> entries)
        {
            SpeedCommand[] order = [SpeedCommand.Faster, SpeedCommand.Slower, SpeedCommand.Exit];
            Log.Add($"speed {speed} " + string.Join(' ', entries.Select(e => Array.IndexOf(order, e)).Order()));
            string k = Key();
            return k == "Esc" ? SpeedCommand.Exit : order[int.Parse(k)];
        }

        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => Key() switch
        {
            "Return" => MoveInput.Return, "Esc" => MoveInput.Escape, "Other" => new MoveInput(8), var k => new MoveInput(Array.IndexOf(Dirs, k)),
        };

        private bool Ask()
        {
            string a = Answers.Count > 0 ? Answers.Dequeue() : "N";
            Log.Add($"ask {a}");
            return a == "Y";
        }
        public bool ConfirmFlee(FightMenu menu) => Ask();
        bool IFightController.ContinueBattle() => Ask();
        void IFightController.Act(Fight fight, EclCharacter who, bool auto)
        {
            Log.Add(auto ? "ai" : "menu");
            fight.Record(who).InitiativeValue = 0;
        }
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => throw new InvalidOperationException();
    }

    /// <summary>The gate's turning, not run: its row (<c>:119b</c>) is DkkFightProgramTests'. The search before it is ours.</summary>
    private sealed class Gate(Fight fight, List<string> log) : CokTurnCalls(fight, _ => 0)
    {
        private int _searches;
        public override IReadOnlyList<EclCharacter> Enemies(EclCharacter c)
        {
            if (++_searches == 1)
                return base.Enemies(c);
            log.Add("undead");
            return [];
        }
        public override bool EndActions(EclCharacter c) => true;
    }

    /// <summary>The gate's turning draws and counts its try, which the case's stand-in does not.</summary>
    private static void UndoTurning(Scene s, uint seed, byte tries)
    {
        if (!s.Script.Log.Contains("undead"))
            return;
        s.Rng.Seed = seed;
        s.Fight.Record(s.Me)[CombatRecord.TriedTurning] = tries;
    }

    private sealed class Scene
    {
        public required JsonElement Case;
        public required Fight Fight;
        public required CombatMap Map;
        public required Script Script;
        public required TurboPascalRandom Rng;
        public required MonsterAi Ai;
        public List<EclCharacter> All => Script.All;
        public EclCharacter Me => Script.All[0];
        public List<string> Want = [];
    }

    private static Scene Build(JsonElement c)
    {
        var kit = Kit.Value;
        var map = new CombatMap(kit.Tables) { Cok = true, Dkk = true };
        Sparse(c.GetProperty("cells"), 1250, 23).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var s = new Script(c);
        var records = c.GetProperty("records").EnumerateArray().ToList();
        var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty { CurrentIndex = 0 } };
        for (int i = 0; i < records.Count; i++)
        {
            var bytes = new byte[DkkRecord.Size];
            Sparse(records[i], DkkRecord.CharacterSize).CopyTo(bytes, 0);
            if (c.GetProperty("casters")[i] is { ValueKind: JsonValueKind.String } caster)
            {
                Sparse(caster, DkkRecord.Size - DkkRecord.CharacterSize).CopyTo(bytes, DkkRecord.CharacterSize);
                bytes[DkkRecord.CasterPointer] = 1;
            }
            var who = new EclCharacter(bytes, DkkRecord.Size, CreatureLayout.Dkk);
            s.All.Add(who);
            memory.Party.Members.Add(who);
            who.Items.AddRange(c.GetProperty("items")[i].EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)));
            who.Effects.AddRange(Ints(c.GetProperty("effects")[i]).Select(id => new byte[] { (byte)id, 0, 0, 0xFF, 0, 0, 0, 0, 0 }));
            var p = Ints(c.GetProperty("places")[i]);
            map.SetSlotCreature(i + 1, who);
            map.SetSlotPosition(i + 1, p[0], p[1]);
            map.SetSlotSize(i + 1, p[2]);
        }
        var all = s.All;
        map.SlotCount = all.Count + 1;
        foreach (var b in c.GetProperty("bodies").EnumerateArray())
            map.Bodies.Add(new CombatMap.Body(all[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), 23));
        map.Rebuild();
        memory.Write(MonsterAi.DkkNoMagicCell, (ushort)Int(c, "noMagic"));
        memory.Write(0x4BE6, (ushort)Int(c, "view"));
        EncounterHost.WriteCell(memory, EncounterHost.MoraleThreshold, (ushort)Int(c, "limit"));
        EncounterHost.WriteCell(memory, EncounterHost.AttackedAllies, 0);
        memory.Position.Facing = (byte)Int(c, "facing");
        var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
        var f = new Fight(memory, new EncounterState(), kit.Items, rng.Next, s, map, s)
        {
            Cok = true, Dkk = true, Program = FightProgram.Cotab, Moves = new FightMoves(map), Spells = s,
        };
        memory.Write(f.PartyMoveCell, (ushort)Int(c, "modifier"));
        kit.CokRecalc!.PartyMovement = () => (byte)Int(c, "modifier"); // CokRecalc.Attach in the game
        f.Recalculate = kit.Recalculate!;
        f.CokYeller = Int(c, "yeller") is >= 0 and var y ? all[y] : null;
        for (int i = 0; i < all.Count; i++)
            Sparse(c.GetProperty("combats")[i], CombatRecord.Size).CopyTo(f.Record(all[i]).Bytes.AsSpan());
        f.Record(all[0]).Other = Int(c, "target") is >= 0 and var t ? all[t] : null;
        var st = f.State;
        st.Current = all[0];
        st.RoundCounter = 1;
        var teams = Ints(c, "teams");
        (st.TeamCount[0], st.TeamCount[1]) = ((byte)teams[0], (byte)teams[1]);
        st.QuickMagic = Int(c, "quick") != 0;
        st.HostileHpPercent = (byte)Int(c, "hp");
        st.Morale = (byte)Int(c, "morale");
        st.Flight = x => s.Log.Add($"fly {x.FromX} {x.FromY} {x.ToX} {x.ToY}");
        f.CokUndeadLoaded = Int(c, "undeadLoaded");
        f.PanelShown = m => s.Log.Add($"panel {all.IndexOf(m)}");
        kit.WireDkkAim(f, map, new FightSpells(kit.Spells, new EffectHandlers(rng.Next) { Cotab = true, Cok = true, Dkk = true }, rng.Next)
        {
            Cotab = true, Cok = true, Dkk = true,
        });
        var keys = new Queue<int>(Ints(c, "keys"));
        var ai = new MonsterAi(kit.AiSteps)
        {
            SpellListAsProgram = true,
            ReadKey = () => keys.TryDequeue(out int k) ? (byte)k : (byte)0,
            AltX = () => { s.Log.Add("gods"); return false; },
            ItemHandler = (_, _, _) => { },
            StepCounters = ((byte)Int(c, "last"), (byte)Int(c, "blocks")),
        };
        var outcomes = new Queue<int[]>(c.GetProperty("outcomes").EnumerateArray().Select(Ints));
        byte[]? ammo = null;
        f.AttackAmmoSeam = x => ammo = x;
        f.MakeAttackSeam = (a, d, behind) =>
        {
            s.Log.Add($"attack {all.IndexOf(a)} {all.IndexOf(d)} {(behind ? 1 : 0)} {(ammo is null ? -1 : a.Items.IndexOf(ammo))}");
            ammo = null;
            var o = outcomes.TryDequeue(out var q) ? q : [1, 0];
            if (o[1] != 0)
                (d[FightRules.Status], d[FightRules.InPlay]) = (6, 0);
            return new FightRules.AttackOutcome(true, o[1] != 0, o[0] != 0, 0, 0);
        };
        var scene = new Scene { Case = c, Fight = f, Map = map, Script = s, Rng = rng, Ai = ai };
        if (c.TryGetProperty("log", out var log))
            scene.Want = log.EnumerateArray().Select(Entry).ToList();
        s.Keys = new(scene.Want.Where(l => l.StartsWith("key ")).Select(l => l[4..]));
        s.Answers = new(scene.Want.Where(l => l.StartsWith("ask ")).Select(l => l[4..]));
        return scene;
    }

    /// <summary>The program's heap pointers in a record.</summary>
    private static bool Pointer(int o) => o is >= 0x3A and < 0x3E or >= 0x7D and < 0xB5 or >= 0xB9 and < 0xC1 or >= 0xC2 and < 0xC6;

    private static void Compare(Scene s, Action<string, object, object> check, Func<string, bool> logged, bool fled = false)
    {
        var c = s.Case;
        // the triggers and the display calls each in their own order: the panel is drawn before the target test there
        foreach (bool trig in new[] { false, true })
        {
            string Join(IEnumerable<string> l) => string.Join("; ", l.Where(e => logged(e) && e.StartsWith("trig") == trig));
            check(trig ? "triggers" : "calls", Join(s.Script.Log), Join(s.Want));
        }
        check("seed", s.Rng.Seed, c.GetProperty("after").GetUInt32());
        check("quick magic", s.Fight.State.QuickMagic ? 1 : 0, Int(c, "quickAfter"));
        check("morale", (int)s.Fight.State.Morale, Int(c, "moraleAfter"));
        check("percent", (int)s.Fight.State.HostileHpPercent, Int(c, "percentAfter"));
        check("attacked allies", (int)EncounterHost.ReadCell(s.Fight.Memory, EncounterHost.AttackedAllies), Int(c, "allies"));
        check("target", s.Fight.Record(s.Me).Other is { } o ? s.All.IndexOf(o) : -1, Int(c, "targetAfter"));
        for (int i = 0; i < s.All.Count; i++)
        {
            JsonElement After(string before, string after) => c.GetProperty(after)[i] is { ValueKind: JsonValueKind.String } a ? a : c.GetProperty(before)[i];
            var record = Sparse(After("records", "recordsAfter"), DkkRecord.CharacterSize);
            for (int b = 0; b < record.Length; b++)
                if (!Pointer(b) && s.All[i][b] != record[b])
                    check($"record {i} +{b:X}", s.All[i][b], record[b]);
            var combat = Sparse(After("combats", "combatsAfter"), CombatRecord.Size);
            for (int b = 0; b < CombatRecord.Size; b++)
                if (b is < 0xA or > 0xD && s.Fight.Record(s.All[i])[b] != combat[b])
                    check($"combat {i} +{b:X}", s.Fight.Record(s.All[i])[b], combat[b]);
            if (c.GetProperty("readied")[i].ValueKind == JsonValueKind.Array)
                check($"readied {i}", string.Join(",", s.All[i].Items.Select(x => (int)x[0x34])), string.Join(",", Ints(c.GetProperty("readied")[i])));
            var place = Ints(c.GetProperty("placesAfter")[i]);
            var (x, y) = s.Map.SlotPosition(i + 1);
            check($"place {i}", ((int)(byte)x, (int)(byte)y), (place[0], place[1]));
        }
    }

    /// <summary>Runs every case of a kind; fails with the first differences.</summary>
    private static void Each(string kind, int atLeast, Action<JsonElement, Action<string, object, object>> one)
    {
        var fails = new List<(int Case, string Text)>();
        int n = 0;
        foreach (var c in Cases.Value[kind])
        {
            n++;
            int id = n;
            one(c, (what, got, want) =>
            {
                if (!Equals(got, want))
                    fails.Add((id, $"case {id} {what}:\n     {got}\n  vs {want}"));
            });
        }
        Assert.True(fails.Count == 0, $"{fails.Select(x => x.Case).Distinct().Count()} of {n} {kind} cases differ:\n" + string.Join("\n", fails.Take(int.TryParse(Environment.GetEnvironmentVariable("FAILS"), out int most) ? most : 14).Select(x => x.Text)));
        Assert.True(n >= Math.Max(atLeast, 150), $"{n} {kind} cases");
    }

    private static bool Is(string entry, params string[] kinds) => kinds.Any(k => entry == k || entry.StartsWith(k + " "));

    /// <summary>Aim <c>:3888</c> whole: the list <c>:36f2</c>, the step <c>:34b3</c>, the menu <c>:2bee</c>, the walk
    /// <c>:2f3d</c>, the attack <c>:2dca</c> with the ally question <c>:2b81</c>.</summary>
    [OracleFact]
    public void Aim_matches_tpov_0089_3888()
    {
        int walks = 0, attacks = 0, asked = 0, done = 0, bugs = 0;
        Each("aim", 100, (c, check) =>
        {
            var s = Build(c);
            bool squares = Int(c, "squares") != 0;
            bool got = new FightMenu(s.Fight, s.Me, s.Script).CotabAim(Int(c, "range"), Int(c, "attack") != 0, squares,
                Int(c, "takes") != 0, out var who, out var square);
            // Target offered with no creature while squares are not allowed: the original bug fixed (original-bugs.md)
            int bug = squares ? -1 : Enumerable.Range(0, s.Want.Count).Where(i => s.Want[i] == "aim 1"
                && !s.Want.Take(i).Reverse().TakeWhile(l => !l.StartsWith("key")).Any(l => l.StartsWith("panel"))).FirstOrDefault(-1);
            if (bug >= 0)
            {
                bugs++;
                int shown = s.Script.Log.FindIndex(l => l == "aim 0");
                check("fixed Target", shown >= 0, true);
                return;
            }
            check("done", got ? 1 : 0, Int(c, "done"));
            if (got)
                check("result", $"{(who is null ? -1 : s.All.IndexOf(who))} {square?.X} {square?.Y}", Entry(c.GetProperty("result")));
            Compare(s, check, e => !Is(e, "text"));
            walks += s.Want.Any(l => l.StartsWith("walk")) ? 1 : 0;
            attacks += s.Want.Any(l => l.StartsWith("attack")) ? 1 : 0;
            asked += s.Want.Any(l => l.StartsWith("ask")) ? 1 : 0;
            done += got ? 1 : 0;
        });
        Assert.True(walks > 50 && attacks > 15 && done > 40, $"{walks} walks, {attacks} attacks, {asked} asked, {done} done, {bugs} fixed Target");
    }

    [OracleFact]
    public void Target_matches_tpov_0089_2dca()
    {
        int attacks = 0, asked = 0;
        Each("target", 100, (c, check) =>
        {
            var s = Build(c);
            bool got = new FightMenu(s.Fight, s.Me, s.Script).TargetAttack(s.All[Int(c, "other")]);
            check("done", got ? 1 : 0, Int(c, "done"));
            Compare(s, check, e => !Is(e, "text"));
            attacks += s.Want.Any(l => l.StartsWith("attack")) ? 1 : 0;
            asked += s.Want.Any(l => l.StartsWith("ask")) ? 1 : 0;
        });
        Assert.True(attacks > 60 && asked > 20, $"{attacks} attacks, {asked} asked");
    }

    /// <summary>The routines with one answer, and what they leave in the records, the map and the fight's cells.</summary>
    [OracleTheory]
    [InlineData("can", 20)]      // 0089:10ab
    [InlineData("search", 30)]   // 0089:3cac
    [InlineData("free", 0)]      // 0089:0860
    [InlineData("step", 0)]      // 0089:0654 with the guards :0566
    [InlineData("flee", 0)]      // 0089:0cc0
    [InlineData("count", 0)]     // 0089:0d69
    [InlineData("percent", 0)]   // 0089:2a6f
    [InlineData("worthy", 5)]    // 0089:43ea
    [InlineData("area", 5)]      // 0089:44f8
    [InlineData("pick", 0)]      // 0089:1ff7
    [InlineData("finish", 100)]  // 004e:111d
    [InlineData("key", 3)]       // 004e:117c
    [InlineData("gate", 5)]      // 004e:0251
    [InlineData("item", 0)]      // 004e:02b8
    [InlineData("cast", 1)]      // 004e:05d7 with :03ee, :056c
    [InlineData("morale", 10)]   // 004e:1260
    [InlineData("equip", 0)]     // 004e:151d with :13e1
    [InlineData("tread", 20)]    // 004e:06ca
    [InlineData("move", 0)]      // 004e:08c6
    [InlineData("attack", 20)]   // 004e:0ccc
    [InlineData("turn", 0)]      // 004e:0000
    public void The_routine_matches_the_program(string kind, int yes)
    {
        int answered = 0, hangs = 0;
        Each(kind, 100, (c, check) =>
        {
            var s = Build(c);
            var (f, me, ai) = (s.Fight, s.Me, s.Ai);
            if (kind == "gate")
                f.CokTurn = new Gate(f, s.Script.Log);
            int? got = null;
            bool edge = false;
            switch (kind)
            {
                case "can": got = MonsterAi.CanTargetDkk(f, me, s.All[Int(c, "other")], Int(c, "own") != 0) ? 1 : 0; break;
                case "search": got = MonsterAi.AcquireTarget(f, me, Int(c, "range"), Int(c, "relaxed") != 0, Int(c, "force") != 0, Int(c, "own") != 0) ? 1 : 0; break;
                case "free": ((FightMoves)f.Moves).FreeAttacksCotab(f, me, Int(c, "dir")); break;
                case "step": ((FightMoves)f.Moves).MoveOneCotab(f, me, Int(c, "dir")); break;
                case "flee": f.Moves.Flee(f, me); break;
                case "count": FightRules.RecalcAttacksLeft(me, f.Record(me), f.Items, f.State, f.Effects, cotab: true); break;
                case "percent": FightRules.UpdateHostileHpPercent(f.List, f.State); break;
                case "worthy": got = (byte)f.DkkAim!.AreaWorth(me, Int(c, "spell")); break;
                case "area":
                    got = f.DkkAim!.AimArea(Int(c, "spell"), out var at) ? 1 : 0;
                    if (Int(c, "ax") != 0)
                        check("square", $"{at.X} {at.Y}", Entry(c.GetProperty("square")));
                    break;
                case "pick":
                    bool found = f.DkkAim!.Pick(Int(c, "spell"), true);
                    check("found", found ? 1 : 0, Int(c, "found"));
                    check("picked", string.Join(' ', f.DkkAim.Targets.Select(t => t is null ? -1 : s.All.IndexOf(t))), Entry(c.GetProperty("picked")));
                    check("square", $"{f.DkkAim.AimSquare.X} {f.DkkAim.AimSquare.Y}", Entry(c.GetProperty("square")));
                    check("several", (int)f.DkkAim.MultiTarget, Int(c, "several"));
                    break;
                case "finish": got = MonsterAi.FinishRound(f, me) ? 1 : 0; break;
                case "key": got = ai.CheckKeystroke(f, me) ? 1 : 0; break;
                case "gate":
                    var (seed, tries) = (s.Rng.Seed, f.Record(me)[CombatRecord.TriedTurning]);
                    got = ai.TryTurnUndead(f, me) ? 1 : 0;
                    UndoTurning(s, seed, tries);
                    break;
                case "item": got = ai.UseItem(f, me) ? 1 : 0; break;
                case "cast": got = ai.CastSpell(f, me) ? 1 : 0; break;
                case "morale": got = ai.CheckMorale(f, me) ? 1 : 0; break;
                case "equip": ai.EquipWeapon(f, me); break;
                case "tread": got = ai.CanStep(f, me, Int(c, "attempt"), Int(c, "base"), out edge) ? 1 : 0; break;
                case "move": ai.MoveStep(f, me); break;
                case "attack": got = ai.MoveAttack(f, me) ? 1 : 0; break;
                case "turn": ai.Turn(f, me); break;
            }
            bool hang = c.TryGetProperty("hang", out _);
            check("endless turn", f.Diagnostics.Any(d => d.Contains("did not end")), hang);
            if (hang)
            {
                hangs++; // the program never leaves this turn; ours ends it (original-bugs.md)
                return;
            }
            if (got is { } g)
            {
                check("answer", g, Int(c, "ax"));
                answered += g != 0 ? 1 : 0;
            }
            if (kind == "tread")
                check("edge", edge ? 1 : 0, Int(c, "edge"));
            if (kind is "move" or "attack" or "turn")
                check("step counters", ai.StepCounters, ((byte)Int(c, "lastAfter"), (byte)Int(c, "blocksAfter")));
            // the panel is the computer's display here; the texts and the effects dropped on leaving have their own rows
            Compare(s, check, e => !Is(e, "text", "drop") && (kind == "free" || !Is(e, "panel")));
        });
        Assert.True(answered >= yes, $"{answered} answered");
    }

    /// <summary>The entries <c>tpov_004b:0ccc</c> offers.</summary>
    [OracleFact]
    public void Menu_matches_tpov_004b_0ccc()
    {
        var order = MenuOrder;
        var offered = new int[order.Length];
        Each("menu", 100, (c, check) =>
        {
            var s = Build(c);
            var got = new FightMenu(s.Fight, s.Me, s.Script).Entries().Select(e => Array.IndexOf(order, e)).Order().ToList();
            check("entries", string.Join(' ', got), s.Want[0]);
            foreach (int i in got)
                offered[i]++;
        });
        Assert.True(offered.All(n => n > 0), string.Join(' ', offered));
    }

    [OracleFact]
    public void Turn_order_matches_tpov_004b_0601() => Each("order", 100, (c, check) =>
    {
        var init = Ints(c, "init");
        var all = init.Select(_ => new EclCharacter(new byte[DkkRecord.Size], DkkRecord.Size, CreatureLayout.Dkk)).ToList();
        var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
        var got = FightRules.TurnOrderSotsb(all, x => (sbyte)init[all.IndexOf(x)], rng.Next);
        check("order", string.Join(' ', got.Select(x => all.IndexOf(x))), string.Join(' ', Ints(c, "order").Where(i => i >= 0)));
        check("seed", rng.Seed, c.GetProperty("after").GetUInt32());
    });

    /// <summary>The records <c>tpov_0051:119e</c> and the placement <c>:1aa4</c> (<c>:1444</c>, <c>:12f7</c>, <c>:18c2</c>).
    /// The team left wrong after a turned grid is the program's bug, fixed in play (original-bugs.md): on here.</summary>
    [OracleFact]
    public void Placement_matches_tpov_0051_1aa4()
    {
        int gone = 0, bodies = 0;
        FightPlacement.PodKeepPlacementTeamBug = true;
        try
        {
            Each("place", 100, (c, check) =>
            {
                var kit = Kit.Value;
                var map = new CombatMap(kit.Tables) { Cok = true, Dkk = true };
                Sparse(c.GetProperty("cells"), 1250, 23).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
                var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty { CurrentIndex = 0 } };
                var all = new List<EclCharacter>();
                foreach (var v in c.GetProperty("creatures").EnumerateArray().Select(Ints))
                {
                    var b = new byte[DkkRecord.Size];
                    (b[0xC9], b[0x29], b[0xC8], b[0xC7], b[0x3E]) = ((byte)v[0], (byte)v[1], (byte)v[2], (byte)v[3], (byte)v[4]);
                    (b[0x28], b[0xD6]) = (10, 10);
                    all.Add(new EclCharacter(b, DkkRecord.Size, CreatureLayout.Dkk));
                }
                memory.Party.Members.AddRange(all);
                EncounterHost.WriteCell(memory, FightPlacement.PartySizeCell, (ushort)Int(c, "partySize"));
                EncounterHost.WriteCell(memory, FightPlacement.DistanceCell, (ushort)Int(c, "distance"));
                EncounterHost.WriteCell(memory, EncounterHost.MoraleThreshold, (ushort)Int(c, "morale"));
                var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
                var f = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(), map)
                {
                    Cok = true, Dkk = true, Program = FightProgram.Cotab, Recalculate = _ => { },
                };
                var area = new FightStartArea { PartyFacing = Int(c, "facing"), Duel = Int(c, "duel") != 0, PodSides = Int(c, "extra"),
                    PartyX = Int(c, "x"), PartyY = Int(c, "y"),
                    Map = new AreaMap(Convert.FromHexString(c.GetProperty("planes").GetString()!)) { Bounded = DkkImporter.NoWrapScripts.Contains(Int(c, "script")) },
                };
                EncounterHost.StartFight(memory, f.Encounter); // :119e's morale of a friend past the party
                FightPlacement.InitRecords(f, map.Tables, area.PartyFacing);
                FightPlacement.PlaceAllPod(f, map, area);
                check("seed", rng.Seed, c.GetProperty("after").GetUInt32());
                check("slots", string.Join("; ", Enumerable.Range(1, map.SlotCount - 1).Select(i =>
                    $"{(byte)map.SlotPosition(i).X} {(byte)map.SlotPosition(i).Y} {map.SlotSize(i)} {(map.SlotCreature(i) is { } w ? all.IndexOf(w) : -1)}")),
                    string.Join("; ", c.GetProperty("slots").EnumerateArray().Select(Entry)));
                check("bodies", string.Join("; ", map.Bodies.Select(b => $"{b.X} {b.Y} {b.Terrain} {all.IndexOf(b.Creature)}")),
                    string.Join("; ", c.GetProperty("bodies").EnumerateArray().Select(Entry)));
                check("gone", string.Join(' ', all.Where(x => !f.List.Contains(x)).Select(x => all.IndexOf(x))), Entry(c.GetProperty("gone")));
                check("faces", string.Join(' ', all.Select(x => f.Record(x)[CombatRecord.Facing])), Entry(c.GetProperty("faces")));
                check("not party", string.Join(' ', all.Select(x => f.Record(x)[CombatRecord.NotParty])), Entry(c.GetProperty("single")));
                check("npc", string.Join(' ', all.Select(x => x[0x3E])), Entry(c.GetProperty("npc")));
                gone += Ints(c, "gone").Length > 0 ? 1 : 0;
                bodies += c.GetProperty("bodies").GetArrayLength() > 0 ? 1 : 0;
            });
        }
        finally
        {
            FightPlacement.PodKeepPlacementTeamBug = false;
        }
        Assert.True(gone > 5 && bodies > 20, $"{gone} with creatures not placed, {bodies} with bodies");
    }

    /// <summary>One creature's turn: the three combat bytes cleared, triggers 7, 0x0F and 0x15, initiative 0x14 to 0x13, then
    /// the menu or the computer.</summary>
    [OracleFact]
    public void Turn_frame_matches_tpov_004b_076c()
    {
        int menu = 0, ai = 0;
        Each("begin", 100, (c, check) =>
        {
            var s = Build(c);
            s.Fight.Record(s.Me)[CombatRecord.SpellCast] = (byte)Int(c, "begun");
            s.Fight.Record(s.Me)[CombatRecord.Initiative] = (byte)Int(c, "init");
            s.Fight.TurnSotsb(s.Me);
            Compare(s, check, e => !Is(e, "text", "panel"));
            menu += s.Want.Contains("menu") ? 1 : 0;
            ai += s.Want.Contains("ai") ? 1 : 0;
        });
        Assert.True(menu > 20 && ai > 20, $"{menu} menus, {ai} by the computer");
    }

    /// <summary>The menu's dispatch, with <c>:1582</c> (quick), the delay's new turn order, guard, bandage and the extended keys. The
    /// routines behind Move, Aim, Use, Cast, Turn, View and Speed are answered by the case.</summary>
    [OracleFact]
    public void Menu_dispatch_matches_tpov_004b_08af()
    {
        var used = new HashSet<string>();
        Each("dispatch", 100, (c, check) =>
        {
            var s = Build(c);
            var log = s.Script.Log;
            var rec = s.Fight.Record(s.Me);
            rec[CombatRecord.SpellCast] = (byte)Int(c, "begun");
            rec[CombatRecord.Initiative] = (byte)Int(c, "init");
            s.Fight.CokUndeadLoaded = Int(c, "undeadLoaded");
            var order = Ints(c, "order").Select(i => s.All[i]).ToList();
            s.Fight.SetSotsbTurn(order, 0);
            var answers = new Queue<string>(s.Want.Where(l => Is(l, "move", "aim", "use", "view", "gods")).Select(l => l.Split(' ')[1]));
            var menu = new FightMenu(s.Fight, s.Me, s.Script, new QuickAi(log));
            bool Sub(FightCommand cmd)
            {
                switch (cmd)
                {
                    case FightCommand.Move or FightCommand.Aim or FightCommand.Use or FightCommand.View or FightCommand.GodsIntervene:
                        string a = answers.TryDequeue(out var q) ? q : "1";
                        log.Add($"{(cmd == FightCommand.GodsIntervene ? "gods" : cmd.ToString().ToLowerInvariant())} {a}");
                        return a == "1";
                    case FightCommand.Speed:
                        log.Add("speed");
                        return false;
                    case FightCommand.Cast:
                        log.Add("cast 0 0");
                        return Int(c, "took") != 0;
                    case FightCommand.Turn:
                        log.Add("undead");
                        return true;
                }
                menu.SubRoutine = null; // guard, delay, bandage and end are the routine's own
                try
                {
                    return menu.Perform(cmd);
                }
                finally
                {
                    menu.SubRoutine = Sub;
                }
            }
            menu.SubRoutine = Sub;
            menu.Run();
            Compare(s, check, e => !Is(e, "text", "panel", "yell") && !(Int(c, "begun") != 0 && Is(e, "cast")));
            check("order", string.Join(' ', order.Select(x => s.All.IndexOf(x))), Entry(c.GetProperty("orderAfter")));
            check("slot again", s.Fight.SotsbSlotAgain || s.Fight.Record(s.Me).InitiativeValue == 0x14, Int(c, "slotAfter") == 0);
            used.UnionWith(s.Want.Where(l => l.StartsWith("key ")));
        });
        Assert.True(used.Count == 18, string.Join(' ', used.Order()));
    }

    private sealed class QuickAi(List<string> log) : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) => log.Add("ai");
    }

    /// <summary>The Move with the attack by moving <c>:13fb</c>, the undo <c>:1001</c> and the flee question.</summary>
    [OracleFact]
    public void Move_matches_tpov_004b_10bb()
    {
        int attacks = 0, asked = 0, undone = 0, steps = 0;
        Each("walk", 100, (c, check) =>
        {
            var s = Build(c);
            bool done = new FightMenu(s.Fight, s.Me, s.Script).Move();
            check("done", done ? 1 : 0, Int(c, "doneAfter"));
            Compare(s, check, e => !Is(e, "text", "panel", "drop"));
            attacks += s.Want.Any(l => l.StartsWith("attack")) ? 1 : 0;
            asked += s.Want.Any(l => l.StartsWith("ask")) ? 1 : 0;
            undone += s.Want.Contains("key Esc") ? 1 : 0;
            steps += s.Want.Any(l => l == "terrain 1") ? 1 : 0;
        });
        Assert.True(attacks > 10 && asked > 5 && undone > 20 && steps > 30, $"{attacks} attacks, {asked} asked, {undone} undone, {steps} steps");
    }

    [OracleFact]
    public void End_of_round_matches_tpov_004b_0ed0()
    {
        int dead = 0, asked = 0, on = 0;
        Each("round", 100, (c, check) =>
        {
            var s = Build(c);
            var dying = Ints(c, "dying");
            for (int i = 0; i < dying.Length; i++)
                s.Fight.Record(s.All[i])[CombatRecord.Dying] = (byte)dying[i];
            s.Fight.State.RoundLimit = (byte)Int(c, "limit15");
            s.Fight.NoContinueQuestion = Int(c, "duel") != 0;
            s.Fight.MinutePassed = () => s.Script.Log.Add("minute 1 1");
            s.Fight.PodRoundCloudTick = () => s.Script.Log.Add("clouds 0");
            s.Fight.EndOfRoundPod(out bool done, Int(c, "done") != 0);
            check("done", done ? 1 : 0, Int(c, "doneAfter"));
            check("round", (int)s.Fight.State.RoundCounter, Int(c, "roundAfter"));
            check("teams", $"{s.Fight.State.TeamCount[0]} {s.Fight.State.TeamCount[1]}", Entry(c.GetProperty("teamsAfter")));
            Compare(s, check, e => !Is(e, "text"));
            dead += s.All.Any(x => x[FightRules.Status] == 6) ? 1 : 0;
            asked += s.Want.Any(l => l.StartsWith("ask")) ? 1 : 0;
            on += Int(c, "doneAfter") == 0 ? 1 : 0;
        });
        Assert.True(dead > 10 && asked > 5 && on > 10, $"{dead} with a death, {asked} asked, {on} going on");
    }

    [OracleFact]
    public void Speed_menu_matches_tpov_004b_14aa() => Each("speed", 100, (c, check) =>
    {
        var s = Build(c);
        var menu = new FightMenu(s.Fight, s.Me, s.Script) { GameSpeed = (byte)Int(c, "speed") };
        check("turn goes on", menu.Perform(FightCommand.Speed), false);
        check("speed", (int)menu.GameSpeed, Int(c, "speedAfter"));
        Compare(s, check, _ => true);
    });

    [OracleFact]
    public void Clean_up_matches_tpov_004b_0000()
    {
        int fled = 0;
        Each("clean", 100, (c, check) =>
        {
            var s = Build(c);
            s.Fight.PodDropSeam = x => s.Script.Log.Add($"drop {s.All.IndexOf(x)}");
            s.Fight.EndDkk();
            Compare(s, check, _ => true);
            fled += s.All.Any(x => x[FightRules.Status] == 3) ? 1 : 0;
        });
        Assert.True(fled > 3, $"{fled} with a creature that fled");
    }
}
