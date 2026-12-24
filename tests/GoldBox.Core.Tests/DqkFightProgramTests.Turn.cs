using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>The player's turn, his aim and the round loop (<c>tools/scripts/dqk_turn_oracle.py</c>, private fixture
/// <c>dqk/program-v1.1/turn.json.gz</c>): here every creature may carry a weapon, arrows and bolts, and the dead lie about. The player's
/// keys are the case's; what the program offered him is compared as well as what it did.</summary>
public sealed partial class DqkFightProgramTests
{
    private static IEnumerable<JsonElement> TurnCases()
    {
        using var f = new GZipStream(File.OpenRead(Path.Combine(Path.GetDirectoryName(Fixture!)!, "turn.json.gz")), CompressionMode.Decompress);
        return JsonDocument.Parse(f).RootElement.GetProperty("cases").EnumerateArray();
    }

    /// <summary>The scene of a turn: <see cref="Dress"/> and the dead where they fell.</summary>
    private static Scene Turn(Scene s)
    {
        Dress(s);
        if (s.Case.TryGetProperty("bodies", out var bodies))
            foreach (var b in bodies.EnumerateArray())
                s.Map.Bodies.Add(new CombatMap.Body(s.All[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), 0));
        s.Map.Rebuild();
        return s;
    }

    /// <summary>What a turn leaves, as the oracle's <c>state</c>.</summary>
    private static string State(Scene s) => J(s.All.Select((c, i) =>
    {
        var r = s.Fight.Record(c);
        var (x, y) = s.Map.SlotPosition(i + 1);
        return $"[{c[FightRules.Status]},{c[FightRules.Hostile]},{c[FightRules.InPlay]},{c[CreatureField.AutoCombat]},{c.Hp}," +
            $"{c[CreatureField.Attacks]},{c[CreatureField.Attacks + 1]},{r[0]},{r[3]},{r[6]},{r[7]},{r[8]},{r[9]},{r[0xF]},{r[0x12]}," +
            $"{x & 255},{y & 255},{s.Map.SlotSize(i + 1)},{Index(s, r.Other)},{J([.. c.Items.SelectMany(t => new int[] { t[0x2E], t[0x39] })])}]";
    }));

    /// <summary>The player: the case's keys and answers in order; the menus he saw go to <see cref="Log"/>.</summary>
    private sealed class Player(Scene s) : IFightMenuChooser
    {
        public readonly List<string> Log = [];
        private readonly Queue<JsonElement> _keys = new(s.Case.TryGetProperty("keys", out var k) ? k.EnumerateArray() : []);
        private readonly Queue<int> _answers = new(s.Case.TryGetProperty("answers", out var a) ? a.EnumerateArray().Select(v => v.GetInt32()) : []);
        private int? _walk;

        public JsonElement Key() => _keys.Count > 0 ? _keys.Dequeue() : throw new InvalidOperationException("no more keys");
        public bool Answer() => _answers.Count > 0 ? _answers.Dequeue() != 0 : throw new InvalidOperationException("no more answers");
        public int Left => _keys.Count + _answers.Count;

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => throw new InvalidOperationException("the turn menu");
        public MoveInput ChooseMove(FightMenu menu, int movementLeft)
        {
            var k = Key();
            return k.ValueKind == JsonValueKind.Number ? new MoveInput(k.GetInt32()) : k.GetString() == "done" ? MoveInput.Return : MoveInput.Escape;
        }


        public AimKey ChooseAim(FightMenu menu, AimView view)
        {
            Log.Add(view.TargetOffered ? "aim+" : "aim");
            var k = Key();
            if (k.ValueKind == JsonValueKind.String)
                return AimKey.Exit;
            if (k.GetInt32() is >= 100 and var d) // a cursor key starts the walk with its first step
            {
                _walk = d - 100;
                return AimKey.Manual;
            }
            return k.GetInt32() switch { 0 => AimKey.Next, 1 => AimKey.Prev, 2 => AimKey.Manual, 3 => AimKey.Target, 4 => AimKey.Center, _ => AimKey.Exit };
        }

        public ManualInput ChooseManual(FightMenu menu, ManualView view)
        {
            if (_walk is { } first)
            {
                _walk = null;
                return new ManualInput(first);
            }
            Log.Add(view.TargetOffered ? "walk+" : "walk");
            var k = Key();
            return k.ValueKind == JsonValueKind.String ? ManualInput.Exit
                : k.GetInt32() switch { >= 100 and var d => new ManualInput(d - 100), 0 => ManualInput.Target, 1 => ManualInput.Center, _ => ManualInput.Exit };
        }

        public bool ConfirmFlee(FightMenu menu) => Answer();
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => Answer();
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
        public readonly List<FightNotice> Notices = [];
        public void Notice(FightNotice notice, EclCharacter? who) => Notices.Add(notice);
    }

    [OracleFact]
    public void Arms_2488F_248CE_24C93() => Each("arms", s => J(s.All.Select(c =>
    {
        bool found = s.Fight.PodFindAmmo(c, out var ammo);
        bool shoots = PodCombatRows.HasRangedWeapon(c, s.Fight.Items), throws = PodCombatRows.HasThrowableWeapon(c, s.Fight.Items);
        Assert.Equal(shoots, FightRules.HasRangedWeapon(c, s.Fight.Items));
        Assert.Equal(throws, FightRules.HasThrowableWeapon(c, s.Fight.Items));
        return J(shoots ? 1 : 0, throws ? 1 : 0, found ? 1 : 0, ammo is null ? -1 : c.Items.IndexOf(ammo));
    })));

    /// <summary>The turn menu's calls as the oracle traps them; its words are the program's, one higher than Pools' from Taunt on.</summary>
    private sealed class Calls(FightMenu menu, Scene s, List<EclCharacter> order) : PodMenuCalls(menu)
    {
        public readonly List<string> Log = [];
        private readonly Queue<JsonElement> _keys = new(s.Case.GetProperty("keys").EnumerateArray());
        private readonly Queue<int> _dones = new(s.Ints("dones"));
        private readonly Queue<int> _gods = new(s.Case.TryGetProperty("gods", out var g) ? g.EnumerateArray().Select(v => v.GetInt32()) : []);
        public int SlotNow = s.Int("slot");
        public int KeysLeft => _keys.Count;

        private bool Did(string what)
        {
            Log.Add(what);
            return _dones.Dequeue() != 0;
        }

        private static int Word(byte code) => code switch
        {
            FightMenu.PodTaunt => 9, FightMenu.PodView => 10, FightMenu.PodSpeedWord => 11, FightMenu.PodEnd => 12, _ => code,
        };

        public override (byte Key, bool Extended) Pick(FightMenu.PodMenu which, IReadOnlyList<byte> offered)
        {
            if (which == FightMenu.PodMenu.Speed)
            {
                Log.Add("speed");
                return (FightMenu.PodSpeedExit, false);
            }
            // Move is no word of the program's line: its cursor keys move at any time, so ours always offers it
            Assert.True(offered.Count == 0 || offered[0] == FightMenu.PodMove);
            Log.Add(offered.Count == 0 ? "again" : "words " + string.Join(",", offered.Skip(1).Select(Word)));
            var k = _keys.Dequeue();
            int key = k[0].GetInt32();
            if (k[1].GetInt32() == 0)
                return (key switch { 9 => FightMenu.PodTaunt, 10 => FightMenu.PodView, 11 => FightMenu.PodSpeedWord, 12 => FightMenu.PodEnd, _ => (byte)key }, false);
            return key switch
            {
                >= 0x81 and <= 0x88 => (FightMenu.PodMove, false), 0xC0 => (0x10, true), 0xD0 => (0x1E, true), 0xCC => (0x32, true),
                0xD7 => (0x2D, true), _ => ((byte)key, true),
            };
        }

        public override byte TurnLimit => (byte)s.Int("undead");
        public override IList<EclCharacter> Order => order;
        public override int Slot { get => SlotNow; set => SlotNow = value; }
        public override void CastNow(byte spell) => Log.Add($"now {spell}");
        public override bool Move(EclCharacter c) => Did("move");
        public override bool Aim(EclCharacter c) => Did("aim");
        public override bool Use(EclCharacter c) => Did("use");
        public override bool View(EclCharacter c) => Did("view");
        public override bool Cast(EclCharacter c) => Did("cast");
        public override void TurnUndead(EclCharacter c) => Log.Add("turn");
        public override void Ai(EclCharacter c) => Log.Add("ai");
        public override void Line(FightNotice text) { }
        public override bool Gods()
        {
            Log.Add("gods");
            return _gods.Dequeue() != 0;
        }
    }

    [OracleFact]
    public void The_turn_menu_22CCF_230D7() => Each("menu", s =>
    {
        Turn(s);
        var m = s.Case.GetProperty("me");
        int M(string n) => m.GetProperty(n).GetInt32();
        var r = s.Fight.Record(s.Me);
        (r[0], r[CombatRecord.TriedTurning]) = ((byte)M("spell"), (byte)M("turned"));
        s.Me[FightRules.InPlay] = (byte)M("play");
        s.Me[CreatureField.Race] = (byte)M("race");
        (s.Me.Record[0xC9], s.Me.Record[0xA5], s.Me.Record[0xA8]) = ((byte)M("items"), (byte)M("cleric"), (byte)M("paladin"));
        s.Fight.Memory.PodGlobals[1] = (byte)M("noCast");
        s.Fight.State.QuickMagic = s.Int("quickMagic") != 0;
        var order = s.Ints("order").Select(i => s.All[i]).ToList();
        var calls = new Calls(new FightMenu(s.Fight, s.Me, new Player(s)), s, order);
        new FightMenu(s.Fight, s.Me, new Player(s)) { PodCalls = calls }.Run();
        Assert.Equal(0, calls.KeysLeft);
        var after = $"[{J([.. order.Select(c => Index(s, c)), .. Enumerable.Repeat(-1, s.All.Count + 1 - order.Count)])},{calls.SlotNow}," +
            $"{(s.Fight.State.QuickMagic ? 1 : 0)},{Index(s, s.Fight.State.SotsbLure)},{J(s.All.Select(c => J([.. c.Effects.Select(e => (int)e[0])])))}]";
        return $"{string.Join("; ", calls.Log)} {State(s)} {after}";
    }, k => string.Join("; ", k.GetProperty("log").EnumerateArray().Select(Said)) + $" {k.GetProperty("out").GetRawText()} {k.GetProperty("after").GetRawText()}");

    private static string Said(JsonElement e) => e.ValueKind != JsonValueKind.Array ? e.ToString()
        : e[0] + (e.GetArrayLength() > 1 ? " " + string.Join(",", e.EnumerateArray().Skip(1)) : "");

    /// <summary>The fight with every trigger, turn and round step logged instead of done.</summary>
    private sealed class Logged : IFightEffects, IFightController
    {
        public readonly Scene S;
        public readonly Fight Fight;
        public readonly List<string> Log = [];
        public Action<int>? OnClass;

        public Logged(Scene s)
        {
            S = s;
            Fight = new Fight(s.Fight.Memory, new EncounterState(), s.Fight.Items, s.Next, this, s.Map, this)
            {
                Sotsb = true, Dqk = true, Program = FightProgram.Cotab, Recalculate = _ => Log.Add("recalculated"),
            };
            foreach (var c in s.All)
                for (int k = 0; k < CombatRecord.Size; k++)
                    Fight.Record(c)[k] = s.Fight.Record(c)[k];
        }

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            Log.Add($"class {trigger},{Index(S, c)}");
            OnClass?.Invoke(trigger);
        }
        public void Removed(EclCharacter c, byte[] effect) { }
        public void Terrain(EclCharacter c, FightState fight) => Log.Add($"terrain {Index(S, c)},0,1");
        public void Act(Fight fight, EclCharacter c, bool auto)
        {
            Log.Add($"{(auto ? "computer" : "player")} {Index(S, c)},{Index(S, fight.State.Current)},{fight.Record(c)[3]}");
            fight.Record(c).InitiativeValue = 0;
        }
        public bool ContinueBattle() => S.Case.GetProperty("answers")[_asked++].GetInt32() != 0;
        private int _asked;
    }

    [OracleFact]
    public void One_turn_22B8B() => Each("one", s =>
    {
        var l = new Logged(s);
        var me = s.Ints("me");
        var r = l.Fight.Record(s.Me);
        (r.InitiativeValue, r[0], s.Me[CreatureField.AutoCombat]) = ((sbyte)me[0], (byte)me[1], (byte)me[2]);
        l.OnClass = t =>
        {
            var d = s.Case.GetProperty("does").GetProperty($"{t}");
            if (d[0].GetInt32() is >= 0 and var init)
                r.InitiativeValue = (sbyte)init;
            if (d[1].GetInt32() is >= 0 and var spell)
                r[0] = (byte)spell;
        };
        l.Fight.TurnSotsb(s.Me);
        return $"{string.Join("; ", l.Log)} {J(Raw(k => r[k < 4 ? k : k - 1]))}";
    }, k =>
    {
        var o = k.GetProperty("out").EnumerateArray().Select(v => v.GetInt32()).ToArray();
        return string.Join("; ", k.GetProperty("log").EnumerateArray().Select(Said)) + " " + J(Raw(i => o[i]));
    });

    /// <summary>Her combat record's bytes without the initiative's high byte and the target.</summary>
    private static int[] Raw(Func<int, int> at) => [.. new[] { 0, 1, 2, 3, 5, 6, 7, 8, 9, 0xA, 0xF, 0x10, 0x11, 0x12, 0x13 }.Select(at)];

    /// <summary>The order of everything in it, with the bursts after each turn and the clean-up at the end; what those do, and the leaders
    /// before it, are other tests' (0x097A8, 0x22401, 0x29B32).</summary>
    [OracleFact]
    public void The_round_loop_2299D_2336C() => Each("loop", s =>
    {
        var l = new Logged(s);
        var f = l.Fight;
        var inits = s.Case.GetProperty("inits").EnumerateArray().ToList();
        for (int i = 0; i < s.All.Count; i++)
            (f.Record(s.All[i]).InitiativeValue, f.Record(s.All[i])[0xE]) = (inits[i][0].GetSByte(), inits[i][1].GetByte());
        foreach (var i in s.Case.GetProperty("gone").EnumerateArray())
            (s.All[i.GetInt32()][FightRules.Status], s.All[i.GetInt32()][FightRules.InPlay]) = (9, 0);
        if (s.Case.TryGetProperty("alone", out _))
            foreach (var c in s.All.Skip(1))
                c[FightRules.InPlay] = 0;
        (f.State.RoundCounter, f.State.RoundLimit, f.State.RoundLimitWraps) = ((byte)s.Int("round"), (byte)s.Int("limit"), true);
        f.State.HostileHpPercent = (byte)s.Int("hp");
        f.MinutePassed = () => l.Log.Add("clock 1,1");
        f.PodRoundCloudTick = () => l.Log.Add("clouds 0");
        f.PartyMemberDying = () => l.Log.Add("line");
        f.PodRoundStartSeam = c => l.Log.Add($"start {Index(s, c)}");
        f.DqkBurstsSeam = () => l.Log.Add("blasts");
        f.PodDropSeam = c =>
        {
            if (c == f.List[0])
                l.Log.Add("clean");
        };
        int turns = 0;
        f.PodTurnSeam = c =>
        {
            l.Log.Add($"turn {Index(s, c)}");
            if (!s.Case.GetProperty("does").TryGetProperty($"{turns++}", out var d))
                return;
            switch (d[0].GetString())
            {
                case "down":
                    s.All[d[1].GetInt32()][FightRules.InPlay] = 0;
                    break;
                case "again":
                    f.PodSlot--;
                    break;
                default:
                    foreach (var x in s.All.Skip(1))
                        x[FightRules.InPlay] = 0;
                    break;
            }
        };
        f.Run(50);
        return $"{string.Join("; ", l.Log)} [{f.State.RoundCounter},{f.State.TeamCount[0]},{f.State.TeamCount[1]},{f.State.HostileHpPercent}," +
            $"{f.Memory.PodGlobals[0x2D]},{J(s.All.Select(c => J(c[FightRules.Status], f.Record(c)[0xE])))}]";
    }, k =>
    {
        var log = k.GetProperty("log").EnumerateArray().Select(Said).ToList();
        for (int i = 0; i < log.Count; i++)
            Assert.True(!log[i].StartsWith("turn") || log[i + 1] == "blasts");
        // The program sets the leaders once, before all else (ours: FightKit.Create, before the fight), and cleans up once, last.
        Assert.Equal((0, 0, log.Count - 1), (log.IndexOf("leads"), log.LastIndexOf("leads"), log.IndexOf("clean")));
        return string.Join("; ", log.Skip(1)) + " " + k.GetProperty("out").GetRawText();
    });

    [OracleFact]
    public void Attacking_an_ally_2784F() => Each("ally", s =>
    {
        Turn(s);
        s.Me[CreatureField.AutoCombat] = (byte)s.Int("auto");
        bool ok = new FightMenu(s.Fight, s.Me, new Player(s)).CanAttack(s.All[s.Int("on")]);
        return J(ok ? 1 : 0, s.Fight.Memory.PodGlobals[0x35]);
    });

    /// <summary>The place the oracle moved a neighbour to is in the case; the player is no longer the computer's.</summary>
    private static FightMenu Menu(Scene s, Player p, int auto = 0)
    {
        Turn(s);
        s.Me[CreatureField.AutoCombat] = (byte)auto;
        return new FightMenu(s.Fight, s.Me, p);
    }

    [OracleFact]
    public void Attack_by_moving_239A3() => Each("bump", s =>
    {
        bool done = false;
        Menu(s, new Player(s)).AttackByMove(s.All[s.Int("on")], ref done);
        return $"[{(done ? 1 : 0)},{State(s)}]";
    });

    [OracleFact]
    public void The_walk_23499() => Each("move", s =>
    {
        var p = new Player(s);
        var m = Menu(s, p);
        s.Fight.Record(s.Me)[CombatRecord.Movement] = (byte)s.Int("moves");
        bool done = m.Move();
        Assert.Equal(0, p.Left);
        return $"[{(done ? 1 : 0)},{State(s)}]";
    });

    private sealed class CastHost(Scene s) : IPodCastHost
    {
        public readonly List<string> Log = [];
        public byte ChooseSpell()
        {
            Log.Add("menu");
            return (byte)s.Int("menu");
        }
        public void CannotCastHere() => Log.Add("line");
        public void PlayerCastScreen(EclCharacter caster) { }
        public void CastNow(int spell, byte flag) => Log.Add($"now {spell},{flag},1");
        public bool AfterCast(EclCharacter caster)
        {
            s.Fight.EndActions(caster);
            return true;
        }
        public void Begins(EclCharacter caster) => Log.Add("begins");
        public int RollD2() => FightRules.Dice(s.Next, 1, 2);
    }

    [OracleFact]
    public void Cast_272A3() => Each("cast", s =>
    {
        Turn(s);
        var inits = s.Ints("inits");
        for (int i = 0; i < s.All.Count; i++)
            s.Fight.Record(s.All[i]).InitiativeValue = (sbyte)inits[i];
        IList<EclCharacter?> order = [.. s.Ints("order").Select(i => s.All[i])];
        int at = s.Int("slot");
        var h = new CastHost(s);
        bool done = PodCast.Cast(h, s.Fight, ((FightSpells)s.Fight.Spells!).Table, s.Int("spell"), (byte)s.Int("flag"), order, ref at);
        return $"{string.Join("; ", h.Log)} [{(done ? 1 : 0)},{J([.. order.Select(c => Index(s, c)), -1])},{at}," +
            $"{J(s.All.Select(c => J(s.Fight.Record(c)[0], s.Fight.Record(c)[3])))}]";
    }, k => string.Join("; ", k.GetProperty("log").EnumerateArray().Select(Said)) + " " + k.GetProperty("out").GetRawText());

    [OracleFact]
    public void The_aim_2853D() => Each("aim", s =>
    {
        var p = new Player(s);
        var m = Menu(s, p, s.Int("auto"));
        var a = s.Ints("args");
        var aim = s.Fight.PodAim!;
        bool done = aim.PlayerAimRun(new FightMenu.PodMenuAimHost(m, aim), s.Me, (byte)a[0], (byte)a[1], a[2] != 0, a[3] != 0, out var r);
        Assert.Equal(0, p.Left);
        return $"{string.Join(" ", p.Log)} [{(done ? 1 : 0)},{(done && a[1] == 0 ? J(Index(s, r.Creature), r.X, r.Y) : "[]")},{State(s)}]";
    }, k => string.Join(" ", k.GetProperty("log").EnumerateArray().Select(l =>
        l[0].GetString() + (l.EnumerateArray().Skip(1).Any(w => w.GetInt32() == (l[0].GetString() == "aim" ? 3 : 0)) ? "+" : ""))) + " " + k.GetProperty("out").GetRawText());

    /// <summary>The sweep, its budget (combat byte 6) set by the oracle: the program reads that byte in three places and writes it nowhere,
    /// so in play neither its sweep nor ours is ever made.</summary>
    [OracleFact]
    public void The_sweep_2A044() => Each("sweep", s =>
    {
        Turn(s);
        var weak = s.Case.GetProperty("weak").EnumerateArray().ToList();
        for (int i = 0; i < s.All.Count; i++)
            (s.All[i][SweepAttack.HitDice], s.All[i][FightRules.Hostile]) = (weak[i][0].GetByte(), weak[i][1].GetByte());
        s.Fight.Record(s.Me)[CombatRecord.SweepBudget] = (byte)s.Int("budget");
        s.Me[CreatureField.Attacks] = (byte)s.Int("attacks");
        bool swept = SweepAttack.Try(s.Fight, s.Me, s.All[s.Int("on")]);
        return $"[{(swept ? 1 : 0)},{State(s)}]";
    });

    [OracleFact]
    public void Enemies_near_2A215() => Each("near", s =>
    {
        Turn(s);
        return J([.. FightSearch.EnemiesNear(s.Fight, s.Me, s.Int("reach")).Select(c => Index(s, c))]);
    });

    [OracleFact]
    public void A_spell_worth_casting_294E9() => Each("worthy", s =>
    {
        Turn(s);
        return $"{(byte)s.Fight.PodAim!.AreaWorth(s.Me, s.Int("spell"))}";
    });

    /// <summary>The player is told why: fire fizzles under water, and a bow does not shoot there (0x272A3, 0x239A3).</summary>
    [OracleFact]
    public void Under_water_the_player_is_told_why()
    {
        int bows = 0;
        foreach (var k in Cases.Value["bump"])
        {
            var s = new Scene(k);
            var p = new Player(s);
            var m = Menu(s, p);
            if (!s.Fight.DqkUnderWater || !FightRules.HasRangedWeapon(s.Me, s.Fight.Items) || FightRules.HasThrowableWeapon(s.Me, s.Fight.Items))
                continue;
            bool done = false;
            m.AttackByMove(s.All[s.Int("on")], ref done);
            Assert.False(done);
            Assert.Equal([FightNotice.DqkCannotUseUnderwater, FightNotice.NotWithThatWeapon], p.Notices);
            p.Notices.Clear();
            IList<EclCharacter?> order = [s.Me];
            int at = 1;
            foreach (byte spell in Fight.DqkNotUnderWater)
                Assert.False(PodCast.Cast(new FightMenu.PodMenuCastHost(m), s.Fight, ((FightSpells)s.Fight.Spells!).Table, spell, 0, order, ref at));
            Assert.Equal(Enumerable.Repeat(FightNotice.DqkNoEffectUnderwater, Fight.DqkNotUnderWater.Length), p.Notices);
            bows++;
        }
        Assert.True(bows > 5, $"{bows} cases");
    }

    private sealed class RayHost(PodAim aim) : IPodRayHost
    {
        public bool Search(EclCharacter c, bool newTarget) => aim.Search(c, 0xFF, own: false, forceNew: newTarget, relaxed: false);
        public int Distance(EclCharacter c, EclCharacter? target) => throw new NotSupportedException();
        public void Message(EclCharacter c, int ray) { }
        public void Picture(byte n) { }
        public void Fly(int fromX, int fromY, int toX, int toY, byte frames, byte delay) { }
        public bool Save(EclCharacter target, byte type, byte modifier) => throw new NotSupportedException();
        public void Afflict(EclCharacter target, byte status, int ray) { }
        public int Dice(byte n, byte sides) => throw new NotSupportedException();
        public void Damage(EclCharacter target, int damage) { }
        public void Cast(int spell, ref byte done) { }
        public void Element(byte mask) { }
        public void Spell(byte spell) { }
    }

    /// <summary>The search between two eye rays (effect 117), the search itself as the live host asks for it.</summary>
    [OracleFact]
    public void The_next_ray_29C92() => Each("ray", s =>
    {
        Turn(s);
        int d = 0xFFFF;
        byte blocked = 0;
        PodRays.Search(new RayHost(s.Fight.PodAim!), s.Map, s.Me, s.Fight.Record(s.Me), s.Int("fresh") != 0, ref d, ref blocked);
        return J(blocked, Index(s, s.Fight.Record(s.Me).Other));
    });

    /// <summary>The debugging switch: it works with the program's word as the third start word, in any case of letters, from the turn's
    /// menu and in the computer's turn (0x2EE60), and does nothing otherwise.</summary>
    [OracleFact]
    public void The_gods_28D4B() => Each("gods", first =>
    {
        const string Word = "Debug";
        string tail = "a b " + first.Case.GetProperty("word").GetString() switch
        {
            "lower" => "debug", "upper" => "DEBUG", "longer" => "Debugx", "shorter" => "Debu", "none" => "", _ => Word,
        };
        bool works = FightMenu.DqkGodsAllowed(tail, Word), done;
        (Kit.Value.AiKey, Kit.Value.AltXEnabled) = (() => 0x2D, () => works);
        try
        {
            var s = Turn(new Scene(first.Case)); // the kit hands both to the fight it makes
            var inits = s.Ints("inits");
            for (int i = 0; i < s.All.Count; i++)
                s.Fight.Record(s.All[i]).InitiativeValue = (sbyte)inits[i];
            s.Fight.State.Current = s.Me;
            int lines = 0;
            var ai = ((FightKit.AllQuickController)s.Fight.Controller).Ai;
            ai.Message = (_, m) => lines += m == AiMessage.GodsIntervene ? 1 : 0;
            if (s.Int("computer") != 0)
                done = Ai(s).Keys(s.Me);
            else
            {
                var p = new Player(s);
                done = new PodMenuCalls(new FightMenu(s.Fight, s.Me, p) { CheatEnabled = works }).Gods();
                lines = p.Notices.Count(n => n == FightNotice.GodsIntervene);
            }
            return $"{J(done ? 1 : 0, lines)} {State(s)}";
        }
        finally
        {
            (Kit.Value.AiKey, Kit.Value.AltXEnabled) = (null, null);
        }
    }, k => $"{J(k.GetProperty("answer").GetInt32(), k.GetProperty("log").GetArrayLength())} {k.GetProperty("out").GetRawText()}");
}
