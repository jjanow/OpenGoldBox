using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's turn menu against the program itself: the private fixture <c>cotab/menu-oracle.json</c>
/// (<c>tools/scripts/cotab_menu_oracle.py</c>, docs/re/cotab-fight.md "The turn menu") holds made-up creatures run
/// under emulation through <c>tpov_0057:03ec</c> with <c>:0788</c> (the menu routine scripted, the routines behind the
/// entries trapped) and through Move <c>:0b26</c> on its own (keys, the probe, the flee, the put-back, the attack by
/// moving and the step's routines scripted). <see cref="FightMenu"/> on <see cref="FightProgram.Cotab"/>, answering
/// from the same script, must make the same calls in the same order and leave the same records.
/// </summary>
public class CotabMenuProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "menu-oracle.json") : null;

    private static readonly Lazy<JsonElement> Root = new(() =>
        JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/menu-oracle.json";
        }
    }

    private const int RecordSize = 0x1A6;

    /// <summary>Pointer bytes the emulator's records hold and Core's do not: effects 0xF2, items 0x14D, readied items
    /// 0x151–0x184, the list link 0x189 and the combat record 0x18D.</summary>
    private static bool PointerByte(int b) => b is >= 0xF2 and < 0xF6 or >= 0x14D and < 0x185 or >= 0x189 and < 0x191;

    private static List<EclCharacter> Creatures(JsonElement k) =>
        k.GetProperty("creatures").EnumerateArray()
            .Select(c => new EclCharacter(Convert.FromHexString(c.GetString()!), RecordSize)).ToList();

    private static Fight CurseFight(List<EclCharacter> list, JsonElement k, IFightController ai, IFightGeometry geometry)
    {
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange(list);
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 256]),
            new TurboPascalRandom(1).Next, ai, geometry) { Program = FightProgram.Cotab };
        int ci = 0;
        foreach (var cb in k.GetProperty("combat").EnumerateArray())
            Convert.FromHexString(cb.GetString()!).CopyTo(fight.Record(list[ci++]).Bytes, 0);
        return fight;
    }

    private static void CompareAfter(string what, JsonElement k, Fight fight, List<EclCharacter> list, List<string> fails)
    {
        int ci = 0;
        foreach (var a in k.GetProperty("after").EnumerateArray())
        {
            var w = Convert.FromHexString(a.GetString()!);
            for (int b = 0; b < RecordSize; b++)
                if (!PointerByte(b) && w[b] != list[ci].Record[b])
                    fails.Add($"{what} creature {ci} +{b:X3}: {list[ci].Record[b]:X2} vs {w[b]:X2}");
            ci++;
        }
        ci = 0;
        foreach (var cb in k.GetProperty("afterCombat").EnumerateArray())
        {
            var w = Convert.FromHexString(cb.GetString()!);
            var rec = fight.Record(list[ci]);
            for (int b = 0; b < CombatRecord.Size; b++)
                if (b is < 0x0A or > 0x0D && w[b] != rec.Bytes[b])
                    fails.Add($"{what} creature {ci} combat +{b:X2}: {rec.Bytes[b]:X2} vs {w[b]:X2}");
            bool none = w[0x0A] == 0 && w[0x0B] == 0 && w[0x0C] == 0 && w[0x0D] == 0;
            if (none != rec.Other is null)
                fails.Add($"{what} creature {ci}: remembered target {(rec.Other is null ? "none" : "kept")} vs {(none ? "none" : "kept")}");
            ci++;
        }
    }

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

    /// <summary>:03ec's menu routine and its traps.</summary>
    private sealed class MenuScript(Queue<JsonElement> log, string what, List<string> fails)
        : Script(log, what, fails), IFightMenuChooser, IFightController
    {
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries)
        {
            // the program's line (Move View Aim Use Cast Turn Quick Done) read off the shell's
            string mine = string.Concat(ProgramFightLine.Main(entries).Select(w => w[0]));
            while (true)
            {
                if (Take("menu") is not { } m)
                    return FightCommand.Quick;
                string letters = string.Concat(m[1].GetString()!.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(w => char.IsLetter(w[0])).Select(w => char.ToUpperInvariant(w[0])));
                if (letters != mine)
                    Fails.Add($"{What}: menu line {letters} vs entries {mine}");
                byte key = (byte)m[2].GetInt32();
                bool ext = m[3].GetInt32() != 0;
                // the program's Done (its sub-routine :1003, trapped) stands for the Done words on the shell's line: End
                var cmd = !ext && key == 'D' ? FightCommand.End : FightMenu.CotabMenuKey(key, ext, entries);
                if (cmd is null)
                {
                    if (Next != "menu")
                        Fails.Add($"{What}: key {key:X2}/{ext} read again here, taken by the program");
                    continue;
                }
                if (Take("key") is { } k && (k[1].GetInt32() != key || k[2].GetInt32() != (ext ? 1 : 0)))
                    Fails.Add($"{What}: key {k.GetRawText()} vs {key:X2}");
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
                : FightMenu.StepDirection(cmd) is null ? cmd.ToString().ToLowerInvariant() : "move";
            if (Take("sub") is not { } s)
                return true;
            if (s[1].GetString() != name)
                Fails.Add($"{What}: sub {name} vs {s.GetRawText()}");
            if (name == "move")
            {
                int key = FightMenu.StepDirection(cmd) is int d ? new[] { 0x48, 0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47 }[d] : 0x20;
                if (s[3].GetInt32() != key)
                    Fails.Add($"{What}: Move's key {key:X2} vs {s.GetRawText()}");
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
    public void The_turn_menu_matches_03ec_and_0788()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("menu").EnumerateArray())
        {
            string what = $"menu {n++}";
            var list = Creatures(k);
            var log = new Queue<JsonElement>(k.GetProperty("log").EnumerateArray());
            var script = new MenuScript(log, what, fails);
            var fight = CurseFight(list, k, script, new GridGeometry());
            int ci = 0;
            foreach (var t in k.GetProperty("targets").EnumerateArray())
                fight.Record(list[ci++]).Other = t.ValueKind == JsonValueKind.Null ? null : list[t.GetInt32()];
            fight.Memory.Write(FightMenu.CotabNoMagicCell, (ushort)k.GetProperty("noMagic").GetInt32());
            fight.State.QuickMagic = k.GetProperty("quickMagic").GetInt32() != 0;
            var menu = new FightMenu(fight, list[0], script, script) { SubRoutine = script.Sub };
            menu.Run();
            if (log.Count > 0)
                fails.Add($"{what}: {log.Count} program steps left ({log.Peek().GetRawText()})");
            if ((fight.State.QuickMagic ? 1 : 0) != k.GetProperty("quickMagicAfter").GetInt32())
                fails.Add($"{what}: DS:75F4 {fight.State.QuickMagic}");
            CompareAfter(what, k, fight, list, fails);
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(30)));
    }

    /// <summary>:0b26's traps: the keys, the probe, the flee, the put-back, the attack by moving, the step.</summary>
    private sealed class MoveScript(Queue<JsonElement> log, string what, List<string> fails, List<EclCharacter> list, byte[] costs)
        : Script(log, what, fails), IFightMenuChooser, IFightController, IFightMap, IFightMoves
    {
        public MoveInput ChooseMove(FightMenu menu, int movementLeft)
        {
            if (Take("key") is not { } k)
                return MoveInput.Return;
            byte key = (byte)k[1].GetInt32();
            return FightMenu.CotabStepKey(key) is int d ? new MoveInput(d)
                : key == 0x0D ? MoveInput.Return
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
            // tpov_008d:0954, then while in play :0748 when +6 ≠ 0 and tpov_00e3:0e47 (the oracle's scripted traps)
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
    public void Move_matches_0b26()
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
            var fight = CurseFight(list, k, script, script);
            fight.Moves = script;
            var menu = new FightMenu(fight, list[0], script, script) { AttackByMoveSeam = script.Attack };
            int first = k.GetProperty("first").GetInt32();
            var cmd = FightMenu.CotabStepKey((byte)first) is int d ? FightMenu.Step(d) : FightCommand.Move;
            bool done = menu.Perform(cmd);
            if (log.Count > 0)
                fails.Add($"{what}: {log.Count} program steps left ({log.Peek().GetRawText()})");
            if ((done ? 1 : 0) != k.GetProperty("done").GetInt32())
                fails.Add($"{what}: done {done} vs {k.GetProperty("done").GetInt32()}");
            CompareAfter(what, k, fight, list, fails);
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(30)));
    }

    /// <summary>:1003's and :11fa's menu reads, and the bandage message.</summary>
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

        /// <summary>The program's Done menu read (its words off the shell's line, ProgramFightLine.Done); the key as the
        /// shell's command, null for Exit.</summary>
        public FightCommand? NextDone(IReadOnlyList<FightCommand> entries) =>
            ProgramFightLine.DoneKey(Read(ProgramFightLine.Done(entries).Select(w => w.ToUpperInvariant())));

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
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    [OracleFact]
    public void The_done_and_speed_menus_match_1003_and_11fa()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("done").EnumerateArray())
        {
            string what = $"done {n++}";
            var list = Creatures(k);
            var log = new Queue<JsonElement>(k.GetProperty("log").EnumerateArray());
            var script = new DoneScript(log, what, fails, list);
            var fight = CurseFight(list, k, script, new GridGeometry());
            fight.Guarded = _ => script.Guarded(); // tpov_00ed:2833's message
            var menu = new FightMenu(fight, list[0], script, script) { GameSpeed = (byte)k.GetProperty("speed").GetInt32() };
            // the program's Done menu :1003 on the shell's line: each word it chose is that word on the line, until a
            // word ends the turn or Exit (nothing on the line)
            bool done = false;
            while (!done && script.NextDone(menu.Entries()) is { } cmd)
                done = menu.Perform(cmd);
            if (log.Count > 0)
                fails.Add($"{what}: {log.Count} program steps left ({log.Peek().GetRawText()})");
            if ((done ? 1 : 0) != k.GetProperty("done").GetInt32())
                fails.Add($"{what}: done {done} vs {k.GetProperty("done").GetInt32()}");
            if (menu.GameSpeed != k.GetProperty("speedAfter").GetInt32())
                fails.Add($"{what}: speed {menu.GameSpeed} vs {k.GetProperty("speedAfter").GetInt32()}");
            CompareAfter(what, k, fight, list, fails);
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(30)));
    }

    /// <summary>The menu routine run for real on single BIOS keys: <see cref="FightMenu.CotabMenuRead"/> gives what it
    /// returned, and a key it dropped (read on to the Return after it) is one <see cref="FightMenu.CotabMenuKey"/>
    /// reads again.</summary>
    [OracleFact]
    public void Curses_menu_routine_reads_the_keys_as_modelled()
    {
        // the program's line Move View Aim Quick Done: its hotkeys (Done's D as Delay's letter)
        IReadOnlyList<FightCommand> entries = [FightCommand.Move, FightCommand.View, FightCommand.Aim, FightCommand.Quick, FightCommand.Delay];
        int n = 0;
        foreach (var k in Root.Value.GetProperty("keys").EnumerateArray())
        {
            n++;
            byte ascii = (byte)k.GetProperty("ascii").GetInt32(), scan = (byte)k.GetProperty("scan").GetInt32();
            var (key, ext) = FightMenu.CotabMenuRead(ascii, scan);
            bool returned = k.GetProperty("left").GetInt32() == 1;
            Assert.Equal(k.GetProperty("flag").GetInt32(), k.GetProperty("extended").GetInt32()); // DS:72AF follows it
            if (returned)
            {
                Assert.Equal(k.GetProperty("key").GetInt32(), key);
                Assert.Equal(k.GetProperty("extended").GetInt32() != 0, ext);
            }
            else
                Assert.Null(FightMenu.CotabMenuKey(key, ext, entries));
        }
        Assert.True(n >= 30);
    }

    [Fact]
    public void Curses_menu_keys_follow_its_sets()
    {
        IReadOnlyList<FightCommand> entries = [FightCommand.Move, FightCommand.Aim, FightCommand.Guard, FightCommand.Quick, FightCommand.Delay, FightCommand.View, FightCommand.Speed, FightCommand.End];
        Assert.Equal(FightCommand.StepSouth, FightMenu.CotabMenuKey(0x50, true, entries)); // '2' through DS:279F
        Assert.Equal(FightCommand.ToggleQuickMagic, FightMenu.CotabMenuKey(0x32, true, entries));
        Assert.Null(FightMenu.CotabMenuKey(0x32, false, entries));
        Assert.Null(FightMenu.CotabMenuKey(0x20, true, entries)); // '5'
        Assert.Equal(FightCommand.PartyToManual, FightMenu.CotabMenuKey(0x20, false, entries));
        Assert.Null(FightMenu.CotabMenuKey((byte)'U', false, entries)); // not shown
        Assert.Equal(FightCommand.Move, FightMenu.CotabMenuKey((byte)'M', false, entries));
    }
}
