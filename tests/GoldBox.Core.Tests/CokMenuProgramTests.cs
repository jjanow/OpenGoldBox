using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's fight loop, turn, turn menu, Move, attack by moving, Done menu and end of round against the program itself:
/// the private fixture <c>cok/program-v1.2/menu.json</c> (<c>tools/scripts/cok_menu_oracle.py</c>, s227 lane F) holds
/// made-up creatures run under emulation through <c>tpov_0058:0172</c>, <c>:040b</c>, <c>:0573</c> with <c>:08d5</c>,
/// <c>:0d9c</c> with <c>:0cad</c>, <c>:1117</c>, <c>:121c</c> with <c>:14cf</c> and <c>:1604</c>, and <c>:0b6d</c>. The
/// engine, answering from the same script, must make the same calls in the same order and leave the same records.
/// </summary>
public class CokMenuProgramTests
{
    private const int RecordSize = 0x199;

    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "menu.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || CokData.Dir is null)
                Skip = "needs the private fixture cok/program-v1.2/menu.json and GOLDBOX_COK_DIR";
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    /// <summary>Pointer bytes the emulator's records hold and Core's do not: effects 0xE3, items and readied items
    /// 0x143–0x17E, the list link 0x17F and the combat record 0x183.</summary>
    private static bool PointerByte(int b) => b is >= 0xE3 and < 0xE7 or >= 0x143 and < 0x187;

    private static List<EclCharacter> Creatures(JsonElement k)
    {
        var all = k.GetProperty("creatures").EnumerateArray()
            .Select(c => new EclCharacter(Convert.FromHexString(c.GetString()!), RecordSize, CreatureLayout.Cok)).ToList();
        if (k.TryGetProperty("weapons", out var weapons))
            for (int i = 0; i < all.Count; i++)
                if (weapons[i].ValueKind != JsonValueKind.Null)
                {
                    var item = new byte[0x3F];
                    item[0x2E] = (byte)weapons[i].GetInt32();
                    item[0x34] = 1;
                    all[i].Items.Add(item);
                }
        return all;
    }

    private static Fight CokFightOf(List<EclCharacter> list, JsonElement k, IFightController ai, IFightGeometry geometry,
        IFightEffects? effects = null)
    {
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange(list);
        var fight = new Fight(memory, new EncounterState(), Kit.Value.Items, new TurboPascalRandom(1).Next, ai, geometry, effects)
        {
            Program = Kit.Value.Program,
            Cok = true,
        };
        int ci = 0;
        foreach (var cb in k.GetProperty("combat").EnumerateArray())
            Convert.FromHexString(cb.GetString()!).AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(list[ci++]).Bytes);
        if (k.TryGetProperty("targets", out var targets))
        {
            ci = 0;
            foreach (var t in targets.EnumerateArray())
                fight.Record(list[ci++]).Other = t.ValueKind == JsonValueKind.Null ? null : list[t.GetInt32()];
        }
        return fight;
    }

    /// <summary>Creature <paramref name="i"/>'s record after the program ran (the fixture holds the changed bytes).</summary>
    private static byte[] After(JsonElement k, int i)
    {
        var w = Convert.FromHexString(k.GetProperty("creatures")[i].GetString()!);
        foreach (var b in k.GetProperty("after")[i].EnumerateArray())
            w[b[0].GetInt32()] = (byte)b[1].GetInt32();
        return w;
    }

    private static void CompareAfter(string what, JsonElement k, Fight fight, List<EclCharacter> list, List<string> fails,
        bool combat = true)
    {
        for (int ci = 0; ci < list.Count; ci++)
        {
            var w = After(k, ci);
            for (int b = 0; b < RecordSize; b++)
                if (!PointerByte(b) && w[b] != list[ci].Record[b])
                    fails.Add($"{what} creature {ci} +{b:X3}: {list[ci].Record[b]:X2} vs {w[b]:X2}");
            if (!combat)
                continue;
            w = Convert.FromHexString(k.GetProperty("afterCombat")[ci].GetString()!);
            var rec = fight.Record(list[ci]);
            for (int b = 0; b < CombatRecord.Size; b++)
                if (b is < 0x0A or > 0x0D && w[b] != rec.Bytes[b])
                    fails.Add($"{what} creature {ci} combat +{b:X2}: {rec.Bytes[b]:X2} vs {w[b]:X2}");
            bool none = w[0x0A] == 0 && w[0x0B] == 0 && w[0x0C] == 0 && w[0x0D] == 0;
            if (none != rec.Other is null)
                fails.Add($"{what} creature {ci}: remembered target {(rec.Other is null ? "none" : "kept")} vs {(none ? "none" : "kept")}");
        }
    }

    private static void Same<T>(List<string> fails, string what, T got, T want)
    {
        if (!Equals(got, want))
            fails.Add($"{what}: {got} vs {want}");
    }

    private static void Finish(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
    }

    // ---- the program's two menu lines on the shell's one line ----

    private static readonly FightCommand[] MainOrder =
    [
        FightCommand.Move, FightCommand.View, FightCommand.Aim, FightCommand.Use, FightCommand.Cast, FightCommand.Turn,
        FightCommand.Yell,
    ];

    /// <summary>:08d5's line (Move View Aim Use Cast Turn Yell Done) as letters.</summary>
    private static string MainLetters(IReadOnlyList<FightCommand> entries) =>
        string.Concat(MainOrder.Where(entries.Contains).Select(e => e.ToString()[0])) + "D";

    /// <summary>:121c's line: Guard, Delay, Quit, Bandage, Auto, Speed, Exit.</summary>
    private static List<string> DoneWords(IReadOnlyList<FightCommand> entries)
    {
        List<string> w = entries.Contains(FightCommand.Guard) ? ["G", "D", "Q"] : ["D", "Q"];
        if (entries.Contains(FightCommand.Bandage))
            w.Add("B");
        w.AddRange(["A", "S", "E"]);
        return w;
    }

    private static FightCommand? DoneKey(int key) => key switch
    {
        'G' => FightCommand.Guard,
        'D' => FightCommand.Delay,
        'Q' => FightCommand.End,
        'B' => FightCommand.Bandage,
        'S' => FightCommand.Speed,
        'A' => FightCommand.Quick,
        _ => null,
    };

    /// <summary>The oracle's log as a queue the script checks off in order.</summary>
    private class Script(Queue<JsonElement> log, string what, List<string> fails)
    {
        protected readonly Queue<JsonElement> Log = log;
        protected readonly string What = what;
        protected readonly List<string> Fails = fails;

        protected JsonElement? Take(string tag)
        {
            if (Log.Count == 0)
            {
                Fails.Add($"{What}: {tag} here, nothing more in the program");
                return null;
            }
            var e = Log.Dequeue();
            if (e[0].GetString() != tag)
            {
                Fails.Add($"{What}: {tag} here vs {e.GetRawText()} in the program");
                return null;
            }
            return e;
        }

        protected string Next => Log.Count > 0 ? Log.Peek()[0].GetString()! : "";
    }

    /// <summary>:0573's menu routine and its traps.</summary>
    private sealed class MenuScript(Queue<JsonElement> log, string what, List<string> fails)
        : Script(log, what, fails), IFightMenuChooser, IFightController, IFightSpells
    {
        /// <summary>The turn of a creature that began a spell: <c>tpov_00ba:1415</c>(the spell, 0, 1, …) with +0 already 0.</summary>
        public bool ContinueCasting(Fight fight, EclCharacter caster, int spell, IReadOnlyList<EclCharacter> targets, (int X, int Y)? square)
        {
            if (Take("call") is { } x && (x[1].GetString() != "castBegun" || x[2].GetInt32() != spell
                    || x[3].GetInt32() != fight.Record(caster)[CombatRecord.SpellCast]))
                Fails.Add($"{What}: begun spell {spell} vs {x.GetRawText()}");
            return true;
        }

        public IReadOnlyList<int> Castable(Fight fight, EclCharacter caster) => [];
        public bool Cast(Fight fight, EclCharacter caster, int spell, EclCharacter? target, (int X, int Y)? square) => false;

        /// <summary>The last command the menu got.</summary>
        public FightCommand? Last;

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries)
        {
            Last = null;
            string mine = MainLetters(entries); // the program's line read off the shell's
            while (true)
            {
                if (Take("menu") is not { } m)
                    return (Last = FightCommand.Quick).Value;
                string letters = string.Concat(m[1].GetString()!.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(w => char.IsLetter(w[0])).Select(w => char.ToUpperInvariant(w[0])));
                if (letters != mine)
                    Fails.Add($"{What}: menu line {letters} vs entries {mine}");
                byte key = (byte)m[2].GetInt32();
                bool ext = m[3].GetInt32() != 0;
                var cmd = FightMenu.CokMenuKey(key, ext, entries);
                if (cmd is null)
                {
                    // :08d5 also leaves its read loop on Alt-R (0x13) and on Q, for which :0573 has no branch
                    if (Next == "key" && (ext ? key == 0x13 : key == 'Q'))
                        Take("key");
                    if (Next != "menu")
                        Fails.Add($"{What}: key {key:X2}/{ext} read again here, taken by the program");
                    continue;
                }
                if (Take("key") is { } k && (k[1].GetInt32() != key || k[2].GetInt32() != (ext ? 1 : 0)))
                    Fails.Add($"{What}: key {k.GetRawText()} vs {key:X2}");
                Last = cmd;
                if (cmd == FightCommand.Yell)
                    Call("yell");
                return cmd.Value;
            }
        }

        public bool Sub(FightCommand cmd)
        {
            if (cmd == FightCommand.Turn)
            {
                Call("turn");
                return true;
            }
            if (cmd == FightCommand.GodsIntervene)
                return Take("call") is { } x && x[1].GetString() == "altX" && x[2].GetInt32() == 1;
            string name = cmd == FightCommand.End ? "done"
                : cmd.ToString().ToLowerInvariant();
            if (Take("sub") is not { } s)
                return true;
            if (s[1].GetString() != name)
                Fails.Add($"{What}: sub {name} vs {s.GetRawText()}");
            if (name == "move")
            {
                if (s[3].GetInt32() != 0x20)
                    Fails.Add($"{What}: Move's key 20 vs {s.GetRawText()}");
            }
            return s[2].GetInt32() != 0;
        }

        private void Call(string name)
        {
            if (Take("call") is { } x && x[1].GetString() != name)
                Fails.Add($"{What}: call {name} vs {x.GetRawText()}");
        }

        public void Notice(FightNotice notice, EclCharacter? who)
        {
            string want = notice switch
            {
                FightNotice.MagicOn => "magicOn",
                FightNotice.MagicOff => "magicOff",
                FightNotice.DoesNotWork => "doesNotWork",
                _ => notice.ToString(),
            };
            if (Take("msg") is { } m && m[1].GetString() != want)
                Fails.Add($"{What}: message {want} vs {m.GetRawText()}");
        }

        public void Act(Fight fight, EclCharacter creature, bool auto) => Call("ai");
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => MoveInput.Escape;
        public AimKey ChooseAim(FightMenu menu, AimView view) => AimKey.Exit;
        public bool ConfirmFlee(FightMenu menu) => false;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => false;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
    }

    [OracleFact]
    public void The_turn_menu_matches_0573_and_08d5()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("menu").EnumerateArray())
        {
            string what = $"menu {n++}";
            var list = Creatures(k);
            var log = new Queue<JsonElement>(k.GetProperty("log").EnumerateArray());
            var script = new MenuScript(log, what, fails);
            var fight = CokFightOf(list, k, script, new GridGeometry());
            fight.Memory.Write(FightMenu.CotabNoMagicCell, (ushort)k.GetProperty("noMagic").GetInt32());
            fight.State.QuickMagic = k.GetProperty("quickMagic").GetInt32() != 0;
            fight.CokUndeadLoaded = (byte)k.GetProperty("undead").GetInt32();
            var y = k.GetProperty("yeller");
            fight.CokYeller = y.ValueKind == JsonValueKind.Null ? null : list[y.GetInt32()];
            fight.Spells = script;
            var menu = new FightMenu(fight, list[0], script, script) { SubRoutine = script.Sub };
            menu.Run();
            if (log.Count > 0)
                fails.Add($"{what}: {log.Count} program steps left ({log.Peek().GetRawText()})");
            Same(fails, $"{what} DS:7198", fight.State.QuickMagic ? 1 : 0, k.GetProperty("quickMagicAfter").GetInt32());
            y = k.GetProperty("yellerAfter");
            Same(fails, $"{what} yeller", fight.CokYeller is { } who ? list.IndexOf(who) : -1, y.ValueKind == JsonValueKind.Null ? -1 : y.GetInt32());
            // the slot runs again (DS:72CE - 1) after the quick keys only; TurnsSotsb reads that off the initiative
            bool again = k.GetProperty("again").GetInt32() == 1;
            Same(fails, $"{what} slot again", script.Last == FightCommand.AllQuick, again);
            if (again)
                Same(fails, $"{what} initiative", fight.Record(list[0]).InitiativeValue, Fight.SotsbQuickInitiative);
            CompareAfter(what, k, fight, list, fails);
        }
        Finish(fails, n, 100);
    }

    /// <summary>:0d9c's traps: the keys, the probe, the flee, the put-back, the attack by moving, the step.</summary>
    private sealed class MoveScript(Queue<JsonElement> log, string what, List<string> fails, List<EclCharacter> list, byte[] costs)
        : Script(log, what, fails), IFightMenuChooser, IFightController, IFightMap, IFightMoves
    {
        public MoveInput ChooseMove(FightMenu menu, int movementLeft)
        {
            if (Take("key") is not { } k)
                return MoveInput.Return;
            byte key = (byte)k[1].GetInt32();
            return FightMenu.CotabStepKey(key) is int d ? new MoveInput(d)
                : key is 0x0D or (byte)'D' ? MoveInput.Return
                : key == 0 ? MoveInput.Escape
                : new MoveInput(8);
        }

        public (byte Ground, EclCharacter? Occupant) Look(EclCharacter c, int direction)
        {
            if (Take("look") is not { } l)
                return (1, null);
            if (l[1].GetInt32() != direction)
                Fails.Add($"{What}: look {direction} vs {l.GetRawText()}");
            int slot = l[3].GetInt32();
            return ((byte)l[2].GetInt32(), slot == 0 ? null : list[slot - 2]);
        }

        public byte MoveCost(byte ground) => ground < costs.Length ? costs[ground] : (byte)0;

        public bool? Attack(EclCharacter defender)
        {
            if (Take("attack") is not { } a)
                return null;
            if (a[1].GetInt32() != list.IndexOf(defender))
                Fails.Add($"{What}: attack {list.IndexOf(defender)} vs {a.GetRawText()}");
            return a[2].ValueKind == JsonValueKind.Null ? null : a[2].GetInt32() != 0;
        }

        public bool ConfirmFlee(FightMenu menu) => Take("flee?") is { } q && q[1].GetInt32() == 'Y';

        public bool Flee(Fight fight, EclCharacter c) => Take("flee") is not null;

        public bool Place(EclCharacter c, int x, int y) => Take("place") is { } p && p[1].GetInt32() != 0;

        public void Notice(FightNotice notice, EclCharacter? who)
        {
            if (Take("msg") is { } && notice != FightNotice.Blocked)
                Fails.Add($"{What}: message {notice} where the program refuses the square");
        }

        public StepResult Step(Fight fight, EclCharacter c, int direction)
        {
            // tpov_0088:0986, then while in play :077a when +6 ≠ 0 and tpov_00db:0dc3 (the oracle's scripted traps)
            var rec = fight.Record(c);
            if (Take("free") is { } f)
            {
                if (f[1].GetInt32() != direction)
                    Fails.Add($"{What}: step {direction} vs {f.GetRawText()}");
                c[FightRules.InPlay] = (byte)f[2].GetInt32();
            }
            if (c[FightRules.InPlay] == 0)
                return StepResult.Dropped;
            if (rec[CombatRecord.Movement] != 0 && Take("moveOne") is { } m)
            {
                rec[CombatRecord.Movement] = (byte)m[2].GetInt32();
                c[FightRules.InPlay] = (byte)m[3].GetInt32();
            }
            Take("terrain");
            return StepResult.Moved;
        }

        public (int X, int Y) Position(EclCharacter c) => (10, 7);
        public EclCharacter? At(int x, int y) => null;
        public bool OnMap(EclCharacter c) => true;
        public int DirectionToward(int fromX, int fromY, int toX, int toY) => 0;
        public int Distance(int ax, int ay, int bx, int by) => 0;
        public int DirectionToward(EclCharacter from, EclCharacter to) => 0;
        public int Distance(EclCharacter a, EclCharacter b) => 0;

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => FightCommand.Quick;
        public AimKey ChooseAim(FightMenu menu, AimView view) => AimKey.Exit;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => false;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    [OracleFact]
    public void Move_matches_0d9c_and_0cad()
    {
        var costs = Root.Value.GetProperty("costs").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("move").EnumerateArray())
        {
            string what = $"move {n++}";
            var list = Creatures(k);
            var log = new Queue<JsonElement>(k.GetProperty("log").EnumerateArray());
            var script = new MoveScript(log, what, fails, list, costs);
            var fight = CokFightOf(list, k, script, script);
            fight.Moves = script;
            var menu = new FightMenu(fight, list[0], script, script) { AttackByMoveSeam = script.Attack };
            bool done = menu.Perform(FightCommand.Move);
            if (log.Count > 0)
                fails.Add($"{what}: {log.Count} program steps left ({log.Peek().GetRawText()})");
            Same(fails, $"{what} done", done ? 1 : 0, k.GetProperty("done").GetInt32());
            CompareAfter(what, k, fight, list, fails);
        }
        Finish(fails, n, 100);
    }

    /// <summary>:121c's and :14cf's menu reads, and the bandage message.</summary>
    private sealed class DoneScript(Queue<JsonElement> log, string what, List<string> fails, List<EclCharacter> list)
        : Script(log, what, fails), IFightMenuChooser, IFightController
    {
        private byte Read(IEnumerable<string> words)
        {
            if (Take("menu") is not { } m)
                return (byte)'E';
            string letters = string.Concat(m[1].GetString()!.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => char.IsLetter(w[0])).Select(w => char.ToUpperInvariant(w[0])));
            string mine = string.Concat(words.Select(w => w[0]));
            if (letters != mine)
                Fails.Add($"{What}: menu line {letters} vs entries {mine}");
            return (byte)m[2].GetInt32();
        }

        /// <summary>The program's Done menu read (its words off the shell's line); the key as the shell's command, null
        /// for Exit.</summary>
        public FightCommand? NextDone(IReadOnlyList<FightCommand> entries) => DoneKey(Read(DoneWords(entries)));

        public SpeedCommand ChooseSpeed(FightMenu menu, byte speed, IReadOnlyList<SpeedCommand> entries)
        {
            // the program's words: S(lower), F(aster), E(xit)
            byte key = Read(entries.Select(e => e switch { SpeedCommand.Slower => "S", SpeedCommand.Faster => "F", _ => "E" }));
            return key == 'S' ? SpeedCommand.Slower : key == 'F' ? SpeedCommand.Faster : SpeedCommand.Exit;
        }

        public void Notice(FightNotice notice, EclCharacter? who)
        {
            if (notice != FightNotice.Bandaged)
                Fails.Add($"{What}: message {notice}");
            else if (Take("bandaged") is { } b && b[1].GetInt32() != list.IndexOf(who!))
                Fails.Add($"{What}: bandaged {list.IndexOf(who!)} vs {b.GetRawText()}");
        }

        public void Guarded() => Take("msg");

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => FightCommand.Quick;
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => MoveInput.Escape;
        public AimKey ChooseAim(FightMenu menu, AimView view) => AimKey.Exit;
        public bool ConfirmFlee(FightMenu menu) => false;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => false;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
        public void Act(Fight fight, EclCharacter creature, bool auto)
        {
            if (Take("ai") is { } a && a[1].GetInt32() != list.IndexOf(creature))
                Fails.Add($"{What}: ai {list.IndexOf(creature)} vs {a.GetRawText()}");
        }
    }

    [OracleFact]
    public void The_done_and_speed_menus_match_121c_14cf_and_1604()
    {
        var fails = new List<string>();
        int n = 0, delayed = 0, fled = 0, autos = 0;
        foreach (var k in Root.Value.GetProperty("done").EnumerateArray())
        {
            string what = $"done {n++}";
            var list = Creatures(k);
            var log = new Queue<JsonElement>(k.GetProperty("log").EnumerateArray());
            var script = new DoneScript(log, what, fails, list);
            var fight = CokFightOf(list, k, script, new GridGeometry());
            fight.Guarded = _ => script.Guarded(); // tpov_00e6:29b3's message
            fight.SetSotsbTurn(k.GetProperty("order").EnumerateArray().Select(i => list[i.GetInt32()]).ToList(),
                k.GetProperty("slot").GetInt32() - 1);
            var menu = new FightMenu(fight, list[0], script, script) { GameSpeed = (byte)k.GetProperty("speed").GetInt32() };
            bool forced = fight.Record(list[0])[MonsterAi.ForcedFlee] != 0, done = false;
            while (!done && script.NextDone(menu.Entries()) is { } cmd)
            {
                done = menu.Perform(cmd);
                fled += cmd == FightCommand.Guard && forced ? 1 : 0;
                autos += cmd == FightCommand.Quick ? 1 : 0;
            }
            if (log.Count > 0)
                fails.Add($"{what}: {log.Count} program steps left ({log.Peek().GetRawText()})");
            Same(fails, $"{what} done", done ? 1 : 0, k.GetProperty("done").GetInt32());
            Same(fails, $"{what} speed", menu.GameSpeed, k.GetProperty("speedAfter").GetInt32());
            Same(fails, $"{what} order", string.Join(",", fight.SotsbOrder.Select(x => list.IndexOf(x))),
                string.Join(",", k.GetProperty("orderAfter").EnumerateArray().Select(i => i.GetInt32())));
            bool again = k.GetProperty("slotAfter").GetInt32() == k.GetProperty("slot").GetInt32() - 1;
            Same(fails, $"{what} slot again", fight.SotsbSlotAgain, again);
            delayed += again ? 1 : 0;
            CompareAfter(what, k, fight, list, fails);
        }
        Finish(fails, n, 100);
        Assert.True(delayed > 30 && fled > 5 && autos > 20, $"{delayed} delayed, {fled} forced-flee guards, {autos} autos");
    }

    /// <summary>The ally question of <c>tpov_0088:2f12</c> inside the attack by moving.</summary>
    private sealed class AttackScript(Queue<JsonElement> log, string what, List<string> fails, List<EclCharacter> list)
        : Script(log, what, fails), IFightMenuChooser, IFightController
    {
        public void Pair(string tag, EclCharacter a, EclCharacter d, out JsonElement? entry)
        {
            entry = Take(tag);
            if (entry is { } e && (e[1].GetInt32() != list.IndexOf(a) || e[2].GetInt32() != list.IndexOf(d)))
                Fails.Add($"{What}: {tag} {list.IndexOf(a)},{list.IndexOf(d)} vs {e.GetRawText()}");
        }

        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => Take("ally?") is { } q && q[1].GetInt32() == 'Y';

        public void Notice(FightNotice notice, EclCharacter? who)
        {
            if (Take("msg") is { } m && (notice != FightNotice.NotWithThatWeapon || m[1].GetString() != "notWithThatWeapon"))
                Fails.Add($"{What}: message {notice} vs {m.GetRawText()}");
        }

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => FightCommand.Quick;
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => MoveInput.Escape;
        public AimKey ChooseAim(FightMenu menu, AimView view) => AimKey.Exit;
        public bool ConfirmFlee(FightMenu menu) => false;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    [OracleFact]
    public void The_attack_by_moving_matches_1117()
    {
        var fails = new List<string>();
        int n = 0, refused = 0, kept = 0, swept = 0, attacked = 0;
        foreach (var k in Root.Value.GetProperty("attack").EnumerateArray())
        {
            string what = $"attack {n++}";
            var list = Creatures(k);
            var log = new Queue<JsonElement>(k.GetProperty("log").EnumerateArray());
            var script = new AttackScript(log, what, fails, list);
            var fight = CokFightOf(list, k, script, new GridGeometry());
            fight.NoteSeam = (a, d) => script.Pair("note", a, d, out _);
            fight.MakeAttackSeam = (a, d, behind) =>
            {
                script.Pair("attack", a, d, out var e);
                attacked++;
                // the program's "from behind" byte and its nil ammunition pointer
                if (e is { } x && (x[3].GetInt32() != (behind ? 1 : 0) || x[4].GetInt32() != 0))
                    fails.Add($"{what}: behind {behind} vs {x.GetRawText()}");
                return new FightRules.AttackOutcome(false, false, e is { } y && y[5].GetInt32() != 0, 0, 0);
            };
            var menu = new FightMenu(fight, list[0], script, script)
            {
                SweepSeam = d =>
                {
                    script.Pair("sweep", list[0], d, out var e);
                    bool yes = e is { } x && x[3].GetInt32() != 0;
                    swept += yes ? 1 : 0;
                    return yes;
                },
            };
            bool before = k.GetProperty("doneBefore").GetInt32() != 0, done = before;
            var first = k.GetProperty("log")[0];
            refused += first[0].GetString() == "msg" ? 1 : 0;
            kept += first[0].GetString() == "ally?" && k.GetProperty("log").GetArrayLength() == 1 ? 1 : 0;
            menu.AttackByMove(list[1], ref done);
            if (log.Count > 0)
                fails.Add($"{what}: {log.Count} program steps left ({log.Peek().GetRawText()})");
            Same(fails, $"{what} done", done ? 1 : 0, k.GetProperty("done").GetInt32());
            for (int i = 0; i < list.Count; i++)
            {
                var t = k.GetProperty("targetsAfter")[i];
                Same(fails, $"{what} creature {i} target", fight.Record(list[i]).Other is { } o ? list.IndexOf(o) : -1,
                    t.ValueKind == JsonValueKind.Null ? -1 : t.GetInt32());
            }
            CompareAfter(what, k, fight, list, fails);
        }
        Finish(fails, n, 100);
        Assert.True(refused > 20 && kept > 20 && swept > 20 && attacked > 50, $"{refused} refused, {kept} kept, {swept} swept, {attacked} attacked");
    }

    /// <summary>The turn's and the end of round's traps on the engine's side: triggers and the terrain check log and
    /// apply the case's writes (<c>c</c> the combat record, <c>r</c> the creature record).</summary>
    private sealed class Steps(JsonElement k, List<EclCharacter> all) : IFightEffects, IFightController
    {
        public Fight Fight = null!;
        public readonly List<string> Log = [];

        public void Apply(JsonElement writes, EclCharacter c)
        {
            foreach (var w in writes.EnumerateArray())
                if (w[0].GetString() == "c")
                    Fight.Record(c)[w[1].GetInt32()] = (byte)w[2].GetInt32();
                else
                    c.Record[w[1].GetInt32()] = (byte)w[2].GetInt32();
        }

        private void Step(string line, string table, string key, EclCharacter c)
        {
            Log.Add(line);
            if (k.TryGetProperty(table, out var t) && t.TryGetProperty(key, out var w))
                Apply(w, c);
        }

        public void Trigger(int trigger, EclCharacter c, FightState fight) =>
            Step($"trig {trigger} {all.IndexOf(c)}", "trig", $"{trigger}:{all.IndexOf(c)}", c);

        public void Terrain(EclCharacter c, FightState fight) =>
            Step($"terrain 0 {all.IndexOf(c)}", "terr", $"{all.IndexOf(c)}", c);

        public void Removed(EclCharacter c, byte[] effect) { }

        public void Act(Fight fight, EclCharacter creature, bool auto)
        {
            Log.Add($"{(auto ? "ai" : "menu")} {Convert.ToHexString(fight.Record(creature).Bytes).ToLowerInvariant()}");
            fight.EndActions(creature); // the trapped menu and AI change nothing; the engine's guard would end them
        }

        public bool ContinueBattle()
        {
            Log.Add("ask");
            return k.GetProperty("answer").GetInt32() == 'Y';
        }
    }

    private static List<string> ProgramSteps(JsonElement k) => k.GetProperty("log").EnumerateArray()
        .Where(e => e[0].GetString() != "visible") // DS:71AD, display only
        .Select(e => string.Join(" ", e.EnumerateArray().Select(x => x.ToString()))).ToList();

    [OracleFact]
    public void The_turn_matches_040b()
    {
        var fails = new List<string>();
        int n = 0, acted = 0, skipped = 0;
        foreach (var k in Root.Value.GetProperty("turn").EnumerateArray())
        {
            string what = $"turn {n++}";
            var list = Creatures(k);
            var steps = new Steps(k, list);
            var fight = steps.Fight = CokFightOf(list, k, steps, new GridGeometry(), steps);
            fight.State.CotabPanelPending = true;
            fight.Recalculate = c =>
            {
                steps.Log.Add("recalc");
                steps.Apply(k.GetProperty("recalc"), c);
            };
            fight.TurnTrace = _ => steps.Log.Add("view");
            fight.TurnStarted = _ => steps.Log.Add($"panel {(fight.State.CotabPanelPending ? 0 : 1)}"); // DS:71AC = 1, drawn and cleared here
            fight.TurnEnded = _ => steps.Log.Add("cell");
            fight.TurnSotsb(list[0]);
            var want = ProgramSteps(k);
            Same(fails, what, string.Join(", ", steps.Log), string.Join(", ", want));
            bool act = want.Any(s => s.StartsWith("menu") || s.StartsWith("ai"));
            acted += act ? 1 : 0;
            skipped += want.Count == 1 ? 1 : 0;
            Same(fails, $"{what} current", ReferenceEquals(fight.State.Current, list[0]), k.GetProperty("current").GetInt32() == 0);
            CompareAfter(what, k, fight, list, fails, combat: !act); // with a menu or AI call, its log line has the combat record
        }
        Finish(fails, n, 100);
        Assert.True(acted > 100 && skipped > 50, $"{acted} acted, {skipped} skipped");
    }

    [OracleFact]
    public void The_end_of_round_matches_0b6d()
    {
        var fails = new List<string>();
        int n = 0, ended = 0, asked = 0, dying = 0;
        foreach (var k in Root.Value.GetProperty("end").EnumerateArray())
        {
            string what = $"end {n++}";
            var list = Creatures(k);
            var steps = new Steps(k, list);
            var fight = steps.Fight = CokFightOf(list, k, steps, new GridGeometry(), steps);
            fight.State.RoundCounter = (byte)k.GetProperty("round").GetInt32();
            fight.State.RoundLimit = (byte)k.GetProperty("limit").GetInt32();
            fight.State.RoundLimitWraps = true; // the program's byte; ours: DkkFightHpTests.The_idle_limit_does_not_wrap
            fight.State.HostileHpPercent = 0xEE;
            fight.NoContinueQuestion = k.GetProperty("demo").GetInt32() != 0;
            fight.MinutePassed = () => steps.Log.Add("clock");
            fight.PartyMemberDying = () => steps.Log.Add("print");
            fight.RoundViewRedrawn = () => steps.Log.Add("redraw");
            fight.EndOfRound(out bool done);
            var want = ProgramSteps(k);
            Same(fails, what, string.Join(", ", steps.Log), string.Join(", ", want));
            Same(fails, $"{what} done", done ? 1 : 0, k.GetProperty("done").GetInt32());
            Same(fails, $"{what} round", fight.State.RoundCounter, k.GetProperty("roundAfter").GetInt32());
            Same(fails, $"{what} HP %", fight.State.HostileHpPercent, k.GetProperty("hpPercent").GetInt32());
            for (int t = 0; t < 2; t++)
                Same(fails, $"{what} team {t}", fight.State.TeamCount[t], k.GetProperty("teams")[t].GetInt32());
            CompareAfter(what, k, fight, list, fails);
            ended += done ? 1 : 0;
            asked += want.Contains("ask") ? 1 : 0;
            dying += want.Contains("print") ? 1 : 0;
        }
        Finish(fails, n, 100);
        Assert.True(ended > 50 && n - ended > 50 && asked > 20 && dying > 50, $"{ended} ended, {asked} asked, {dying} dying");
    }

    /// <summary>The whole loop's script: the round start's initiatives, the menu keys, the AI, who drops at the end of the
    /// last round, the continue question.</summary>
    private sealed class LoopScript(Queue<JsonElement> log, string what, List<string> fails, List<EclCharacter> list, JsonElement k)
        : Script(log, what, fails), IFightMenuChooser, IFightController, IFightEffects
    {
        public Fight Fight = null!;
        public int Round, Turns;
        public readonly List<int> Surprise = [];

        private void Creature(string tag, int at, EclCharacter c, int? id = null)
        {
            if (Take(tag) is { } e && (e[at].GetInt32() != list.IndexOf(c) || id is { } want && e[1].GetInt32() != want))
                Fails.Add($"{What}: {tag} {id} {list.IndexOf(c)} vs {e.GetRawText()}");
        }

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            int i = list.IndexOf(c);
            if (trigger == FightRules.TriggerRate)
            {
                if (!fight.CalculatingMovement)
                    return; // the attack rate
                if (i == 0)
                {
                    Round++;
                    Surprise.Add(EncounterHost.ReadCell(Fight.Memory, FightRules.SurpriseCell));
                }
                Creature("begin", 1, c);
                // the movement, after the initiative is rolled: the case's (the oracle's round start stores it)
                var inis = k.GetProperty("inis");
                Fight.Record(c).InitiativeValue = (sbyte)inis[Math.Min(Round, inis.GetArrayLength()) - 1][i].GetInt32();
                return;
            }
            if (trigger is not (0x18 or FightRules.TriggerTurnStart or FightRules.TriggerRoundEnd))
                return;
            Turns += trigger == FightRules.TriggerTurnStart ? 1 : 0;
            Creature("trig", 2, c, trigger);
            if (trigger == FightRules.TriggerRoundEnd && k.GetProperty("drops").TryGetProperty($"{Round}", out var d)
                && d.EnumerateArray().Any(x => x.GetInt32() == i))
                c[FightRules.InPlay] = 0;
        }

        public void Removed(EclCharacter c, byte[] effect) { }

        private byte Key(out bool ext)
        {
            ext = false;
            if (Take("key") is not { } e)
                return (byte)'Q';
            ext = e[2].GetInt32() != 0;
            return (byte)e[1].GetInt32();
        }

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries)
        {
            byte key = Key(out bool ext);
            var cmd = FightMenu.CokMenuKey(key, ext, entries);
            if (cmd == FightCommand.End) // Done: the program's second menu
                cmd = DoneKey(Key(out _));
            if (cmd == FightCommand.Guard)
                Take("msg");
            if (cmd is null)
                Fails.Add($"{What}: key {key:X2}/{ext} does nothing");
            return cmd ?? FightCommand.End;
        }

        public void Act(Fight fight, EclCharacter creature, bool auto)
        {
            Creature("ai", 1, creature);
            fight.EndActions(creature);
            if (Next == "space") // the player's space bar during the AI's turn
            {
                Take("space");
                foreach (var c in list)
                    if (c[CombatRules.Npc] < 0x80)
                        c[CombatRules.AutoCombat] = 0;
            }
        }

        public bool ContinueBattle() => Take("ask") is { } a && a[1].GetInt32() == 'Y';
        public void Notice(FightNotice notice, EclCharacter? who) => Fails.Add($"{What}: message {notice}");
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => MoveInput.Escape;
        public AimKey ChooseAim(FightMenu menu, AimView view) => AimKey.Exit;
        public bool ConfirmFlee(FightMenu menu) => false;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => false;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
    }

    /// <summary>:0172 whole, on the live classes: <see cref="Fight.Run"/> with <see cref="MenuController"/>.</summary>
    [OracleFact]
    public void The_fight_loop_matches_0172()
    {
        var fails = new List<string>();
        int n = 0, turns = 0, rounds = 0;
        foreach (var k in Root.Value.GetProperty("loop").EnumerateArray())
        {
            string what = $"loop {n++}";
            var list = Creatures(k);
            // tpov_00db:2375 runs after every turn; the engine's returns at once with an empty list, so it leaves no step here
            var log = new Queue<JsonElement>(k.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() != "throes"));
            var script = new LoopScript(log, what, fails, list, k);
            var fight = script.Fight = CokFightOf(list, k, new MenuController(script, script), new GridGeometry(), script);
            fight.State.RoundCounter = 0;
            fight.State.RoundLimit = (byte)k.GetProperty("limit").GetInt32();
            fight.State.RoundLimitWraps = true; // the program's byte; ours: DkkFightHpTests.The_idle_limit_does_not_wrap
            EncounterHost.WriteCell(fight.Memory, FightRules.SurpriseCell, 5);
            fight.Run();
            if (log.Count > 0)
                fails.Add($"{what}: {log.Count} program steps left ({log.Peek().GetRawText()})");
            Same(fails, $"{what} rounds", fight.Rounds, k.GetProperty("rounds").GetInt32());
            Same(fails, $"{what} surprise", string.Join(",", script.Surprise),
                string.Join(",", k.GetProperty("surprise").EnumerateArray().Select(x => x.GetInt32())));
            Same(fails, $"{what} diagnostics", string.Join("; ", fight.Diagnostics), "");
            turns += script.Turns;
            rounds += fight.Rounds;
            for (int i = 0; i < list.Count; i++)
            {
                var w = After(k, i);
                foreach (int b in new[] { 0x188, 0x189, 0x18A, 0x18B }) // status, in play, side, auto
                    Same(fails, $"{what} creature {i} +{b:X3}", list[i].Record[b], w[b]);
                w = Convert.FromHexString(k.GetProperty("afterCombat")[i].GetString()!);
                foreach (int b in new[] { CombatRecord.SpellCast, 3, CombatRecord.Guarding })
                    if (k.GetProperty("rounds").GetInt32() > 0)
                        Same(fails, $"{what} creature {i} combat +{b:X2}", fight.Record(list[i])[b], w[b]);
            }
        }
        Finish(fails, n, 100);
        Assert.True(turns > 1000 && rounds > 200, $"{turns} turns, {rounds} rounds");
    }
}
