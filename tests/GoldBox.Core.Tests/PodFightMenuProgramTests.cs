using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's turn menu <c>tpov_005f:09c4</c> with its menu line <c>:0de4</c>, speed menu <c>:15d0</c> and "make quick"
/// <c>:16bd</c> (<see cref="FightMenu.PodRun"/>, FightMenu.Pod.cs), and the Move's undo <c>:111a</c>
/// (<see cref="FightMenu.UndoMove"/>), against the program run under emulation
/// (<c>tools/scripts/pod_fight_menu_oracle.py</c>, private fixture <c>pod/program-v1.10/fight-menu.json</c>): every
/// routine out of the unit is trapped on both sides and logged with its arguments; then the creatures' quick byte,
/// combat records and targets, the turn order and DS:B011, quick magic, DS:AEEF / AAE5 and the global bytes 1 and 0x11.
/// </summary>
public class PodFightMenuProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "fight-menu.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class MenuFactAttribute : FactAttribute
    {
        public MenuFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/fight-menu.json";
        }
    }

    private sealed class Stop : Exception;

    private static string Show(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.Array => "[" + string.Join(",", v.EnumerateArray().Select(Show)) + "]",
        JsonValueKind.String => v.GetString()!,
        _ => $"{v.GetInt32()}",
    };

    private sealed class Calls(FightMenu menu, JsonElement k, List<string> log, List<EclCharacter> all, byte[] g,
        List<EclCharacter> order) : PodMenuCalls(menu)
    {
        private readonly List<(byte, bool)> _keys = k.GetProperty("keys").EnumerateArray()
            .Select(x => ((byte)x[0].GetInt32(), x[1].GetInt32() != 0)).ToList();
        private readonly int[] _dones = k.GetProperty("dones").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        private int _key, _done;
        public int SlotValue = k.GetProperty("slot").GetInt32();

        private string W(EclCharacter c) => $"{all.IndexOf(c)}";
        private bool D() => _dones[_done++ % _dones.Length] != 0;
        private int I(string n) => k.GetProperty(n).GetInt32();

        public override (byte Key, bool Extended) Pick(FightMenu.PodMenu which, IReadOnlyList<byte> offered)
        {
            log.Add(which == FightMenu.PodMenu.Main ? $"menu main 1 0 [{string.Join(",", offered)}]"
                : $"menu speed 0 0 [{string.Join(",", offered)}]");
            if (_key >= _keys.Count)
                throw new Stop();
            return _keys[_key++];
        }

        public override byte Lit { get; set; }
        public override byte PanelShown { get; set; }
        public override byte Global(int n) => g[n];
        public override void SetGlobal(int n, byte v) => g[n] = v;
        public override byte TurnLimit => (byte)I("c592");
        public override IList<EclCharacter> Order => order;
        public override int Slot { get => SlotValue; set => SlotValue = value; }
        public override byte Level(EclCharacter c, byte cls)
        {
            log.Add($"level {W(c)} {cls}");
            return (byte)k.GetProperty("levels")[cls == 3 ? 1 : 0].GetInt32();
        }
        public override bool Ranged(EclCharacter c) { log.Add($"ranged {W(c)}"); return I("ranged") != 0; }
        public override bool Thrown(EclCharacter c) { log.Add($"thrown {W(c)}"); return I("thrown") != 0; }
        public override bool Bandage(bool b) { log.Add($"bandage {(b ? 1 : 0)}"); return I("bandage") != 0; }
        public override bool EndActions(EclCharacter c) { log.Add($"end {W(c)}"); return true; }
        public override void CastNow(byte spell) { log.Add($"spellnow 1 0 {spell}"); D(); }
        public override bool Move(EclCharacter c) { log.Add($"move {W(c)}"); return D(); }
        public override bool Aim(EclCharacter c) { log.Add($"aim 1 0 1 255 {W(c)}"); return D(); }
        public override bool Use(EclCharacter c) { log.Add("use"); return D(); }
        public override bool View(EclCharacter c) { log.Add("view"); return D(); }
        public override void AttacksLeft(EclCharacter c) => log.Add($"recount {W(c)}");
        public override void Redraw() => log.Add("redraw");
        public override bool Cast(EclCharacter c) { log.Add("cast 0 0"); return D(); }
        public override void TurnUndead(EclCharacter c) => log.Add($"turn {W(c)}");
        public override bool Guard(EclCharacter c) { log.Add($"guard {W(c)}"); return true; }
        public override void ViewNow() => log.Add("viewnow");
        public override void FlushKeys() => log.Add("flush");
        public override void Pause(int ms) => log.Add($"pause {ms}");
        public override void Ai(EclCharacter c) => log.Add($"ai {W(c)}");
        public override void Line(FightNotice text) => log.Add("line " + text switch
        {
            FightNotice.MagicOn => "ds:21F3", FightNotice.MagicOff => "ds:221C", FightNotice.DoesNotWork => "tpov_005f:09b2",
            _ => text.ToString(),
        });
        public override bool Gods() { log.Add("gods"); return I("gods") != 0; }
        public override void Panel(EclCharacter c, byte a, byte b) => log.Add($"panel {W(c)} {a} {b}");
        public override void Show(EclCharacter c) => log.Add($"show {W(c)}");
        public override void ClearRow() => log.Add("row 0 23 39 24");
    }

    private static (Fight Fight, List<EclCharacter> All) Build(JsonElement k, IFightGeometry? geometry = null)
    {
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var all = new List<EclCharacter>();
        foreach (var cr in k.GetProperty("creatures").EnumerateArray())
        {
            var b = new byte[Rec];
            foreach (var p in cr.GetProperty("bytes").EnumerateArray())
                b[p[0].GetInt32()] = (byte)p[1].GetInt32();
            var c = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = $"C{all.Count}" };
            all.Add(c);
            memory.Party.Members.Add(c);
        }
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), _ => 0,
            new EndActionsController(), geometry ?? new GridGeometry()) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
        int i = 0;
        foreach (var cr in k.GetProperty("creatures").EnumerateArray())
        {
            var rec = fight.Record(all[i++]);
            PodCombatRecord.Load(rec, cr.GetProperty("combat").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray());
            int t = cr.GetProperty("target").GetInt32();
            rec.Other = t >= 0 ? all[t] : null;
        }
        return (fight, all);
    }

    [MenuFact]
    public void The_turn_menu_matches_PoD_tpov_005f_09c4()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, speed = 0, delays = 0, quick = 0;
        foreach (var k in doc.RootElement.GetProperty("menu").EnumerateArray())
        {
            n++;
            var (fight, all) = Build(k);
            var g = new byte[0x40];
            g[1] = (byte)k.GetProperty("g01").GetInt32();
            g[0x11] = (byte)k.GetProperty("g11").GetInt32();
            fight.State.QuickMagic = k.GetProperty("magic").GetInt32() != 0;
            var order = k.GetProperty("order").EnumerateArray().Select(v => all[v.GetInt32()]).ToList();
            var log = new List<string>();
            var me = all[k.GetProperty("me").GetInt32()];
            // The calls' own menu is only their base's; the menu run is the one holding them.
            var calls = new Calls(new FightMenu(fight, me, new ScriptedChooser()), k, log, all, g, order);
            var run = new FightMenu(fight, me, new ScriptedChooser()) { PodCalls = calls };
            string ended = "returned";
            try
            {
                run.Run();
            }
            catch (Stop)
            {
                ended = "stopped";
            }
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray()
                .Select(e => string.Join(" ", e.EnumerateArray().Select(Show))).ToList();
            var diffs = new List<string>();
            if (!want.SequenceEqual(log))
                diffs.Add($"log\n    engine  [{string.Join(", ", log)}]\n    program [{string.Join(", ", want)}]");
            if (o.GetProperty("ended").GetString() != ended)
                diffs.Add($"ended {ended}");
            int i = 0;
            foreach (var w in o.GetProperty("creatures").EnumerateArray())
            {
                var c = all[i];
                var rec = fight.Record(c);
                var raw = PodCombatRecord.Raw(rec);
                var wr = w.GetProperty("combat").EnumerateArray().Select(v => (byte)v.GetInt32()).ToArray();
                for (int r = 0; r < raw.Length; r++)
                    if (r is < 9 or > 0x0C && raw[r] != wr[r])
                        diffs.Add($"creature {i} combat +{r:X} {raw[r]} != {wr[r]}");
                int t = rec.Other is { } x ? all.IndexOf(x) : -1;
                if (t != w.GetProperty("target").GetInt32())
                    diffs.Add($"creature {i} target {t} != {w.GetProperty("target").GetInt32()}");
                if (c.Record[0x1F0] != w.GetProperty("quick").GetInt32())
                    diffs.Add($"creature {i} quick {c.Record[0x1F0]} != {w.GetProperty("quick").GetInt32()}");
                i++;
            }
            var wo = o.GetProperty("order").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var eo = order.Select(c => all.IndexOf(c)).ToList();
            if (!wo.SequenceEqual(eo))
                diffs.Add($"order [{string.Join(",", eo)}] != [{string.Join(",", wo)}]");
            void Eq(string what, int a, int b)
            {
                if (a != b)
                    diffs.Add($"{what} {a} != {b}");
            }
            Eq("slot", calls.SlotValue, o.GetProperty("slot").GetInt32());
            Eq("magic", fight.State.QuickMagic ? 1 : 0, o.GetProperty("magic").GetInt32());
            Eq("aeef", calls.PanelShown, o.GetProperty("aeef").GetInt32());
            Eq("aae5", calls.Lit, o.GetProperty("aae5").GetInt32());
            Eq("g01", g[1], o.GetProperty("g01").GetInt32());
            Eq("g11", g[0x11], o.GetProperty("g11").GetInt32());
            if (diffs.Count > 0)
                fails.Add($"case {n}: " + string.Join("\n  ", diffs));
            speed += want.Any(s => s.StartsWith("menu speed")) ? 1 : 0;
            delays += wo.Count > 0 && k.GetProperty("slot").GetInt32() != o.GetProperty("slot").GetInt32() ? 1 : 0;
            quick += want.Contains("ai " + k.GetProperty("me").GetInt32()) ? 1 : 0;
            if (fails.Count > 8)
                break;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails));
        Assert.True(n >= 900 && speed > 30 && delays > 30 && quick > 20, $"{n} cases, {speed} speed, {delays} slot, {quick} quick");
    }

    /// <summary>A map whose Place answers the case's value (PoD tpov_0135:122b) and logs the square.</summary>
    private sealed class UndoMap(bool place) : IFightMap
    {
        public List<string> Log { get; } = [];
        public (int X, int Y) Position(EclCharacter c) => (0, 0);
        public EclCharacter? At(int x, int y) => null;
        public bool OnMap(EclCharacter c) => true;
        public bool Place(EclCharacter c, int x, int y)
        {
            Log.Add($"place {x} {y}");
            return place;
        }
        public int DirectionToward(int fx, int fy, int tx, int ty) => 0;
        public int Distance(int ax, int ay, int bx, int by) => 0;
        public int DirectionToward(EclCharacter from, EclCharacter to) => 0;
        public int Distance(EclCharacter a, EclCharacter b) => 0;
    }

    [MenuFact]
    public void The_moves_undo_matches_PoD_tpov_005f_111a()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, refused = 0;
        foreach (var k in doc.RootElement.GetProperty("undo").EnumerateArray())
        {
            n++;
            var map = new UndoMap(k.GetProperty("place").GetInt32() != 0);
            var (fight, all) = Build(k, map);
            var start = k.GetProperty("start");
            var (x, y) = (start[0].GetInt32(), start[1].GetInt32());
            var menu = new FightMenu(fight, all[0], new ScriptedChooser());
            bool done = menu.UndoMove((byte)k.GetProperty("saved_move").GetInt32(), (byte)k.GetProperty("saved_facing").GetInt32(), (x, y));
            var o = k.GetProperty("out");
            var raw = PodCombatRecord.Raw(fight.Record(all[0]));
            if (raw[5] != o.GetProperty("move").GetInt32() || raw[8] != o.GetProperty("facing").GetInt32() ||
                (done ? 1 : 0) != o.GetProperty("done").GetInt32() || !map.Log.SequenceEqual([$"place {x} {y}"]))
                fails.Add($"case {n}: move {raw[5]} facing {raw[8]} done {done} [{string.Join(", ", map.Log)}] != {o}");
            var placed = o.GetProperty("log").EnumerateArray().Single(e => e[0].GetString() == "place");
            if (placed[2].GetInt32() != x || placed[3].GetInt32() != y)
                fails.Add($"case {n}: the program put it back on {placed[2]},{placed[3]}");
            refused += done ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(10)));
        Assert.True(n >= 200 && refused > 20, $"{n} cases, {refused} refused");
    }

    /// <summary>The default calls (a live PoD fight): a chooser answer that is no offered PoD word (SotSB's Done, a hidden
    /// Cast) is asked again, and a chooser that never gives one ends the actions at the rejection cap.</summary>
    [Fact]
    public void The_default_pick_asks_again_for_words_not_offered()
    {
        static (Fight, EclCharacter) One()
        {
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            var b = new byte[Rec];
            b[0x1EE] = 1;
            var c = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = "C" };
            memory.Party.Members.Add(c);
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), _ => 0,
                new EndActionsController(), new GridGeometry()) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
            PodCombatRecord.Load(fight.Record(c), [0, 1, 0, 9, 0, 6, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
            return (fight, c);
        }
        var (fight, c) = One();
        var menu = new FightMenu(fight, c, new ScriptedChooser(FightCommand.Fire, FightCommand.Cast, FightCommand.End));
        menu.Run();
        Assert.Equal(2, menu.Rejected);
        Assert.Equal(0, fight.Record(c).InitiativeValue); // End: tpov_00ec:2cf6

        (fight, c) = One();
        menu = new FightMenu(fight, c, new ScriptedChooser([.. Enumerable.Repeat(FightCommand.Fire, 2000)]));
        menu.Run();
        Assert.Equal(0, fight.Record(c).InitiativeValue);
    }
    private sealed class ClericCalls(FightMenu menu) : PodMenuCalls(menu)
    {
        public override byte Level(EclCharacter c, byte cls) => cls == 0 ? (byte)1 : (byte)0;
    }

    /// <summary>Turn's limit in a live fight is DS:C592, LOADMON's count of records with byte 0x13A (the host sets
    /// <see cref="Fight.PodC592"/> from <c>EclVm.PodC592</c>): a cleric is offered Turn while the combat byte +0x10 is
    /// below it, and the AI's heal step reads the same cell.</summary>
    [Fact]
    public void Turn_is_offered_below_loadmons_count()
    {
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var b = new byte[Rec];
        b[0x1EE] = 1;
        var c = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = "C" };
        memory.Party.Members.Add(c);
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), _ => 0,
            new EndActionsController(), new GridGeometry()) { Sotsb = true, Pod = true, Program = FightProgram.Cotab };
        var menu = new FightMenu(fight, c, new ScriptedChooser());
        menu = new FightMenu(fight, c, new ScriptedChooser()) { PodCalls = new ClericCalls(menu) };
        Assert.DoesNotContain(FightMenu.PodTurn, menu.PodEntries()); // no undead loaded: DS:C592 = 0
        fight.PodC592 = 2;
        Assert.Contains(FightMenu.PodTurn, menu.PodEntries());
        fight.Record(c)[CombatRecord.TriedTurning] = 2;
        Assert.DoesNotContain(FightMenu.PodTurn, menu.PodEntries());
    }

    /// <summary>The turn menu's keys (<c>tpov_0108:1009</c> with the keypad flag): Alt-D and the digit 5 (DS:5364) are the
    /// extended 0x20, "party back to manual"; plain space is 0x20 not extended (read again); Escape 0x1B extended.</summary>
    [Fact]
    public void The_menu_reads_alt_d_and_5_as_the_extended_space()
    {
        Assert.Equal(((byte)0x20, true), FightMenu.PodMenuRead(0, 0x20)); // Alt-D
        Assert.Equal(((byte)0x20, true), FightMenu.PodMenuRead((byte)'5', 0x06));
        Assert.Equal(((byte)0x20, false), FightMenu.PodMenuRead((byte)' ', 0x39));
        Assert.Equal(((byte)0x1B, true), FightMenu.PodMenuRead(0x1B, 0x01));
        Assert.Equal(((byte)0x4B, true), FightMenu.PodMenuRead((byte)'4', 0x05));
        Assert.Equal(((byte)0x37, true), FightMenu.PodMenuRead((byte)'\\', 0x2B));
        Assert.Equal(((byte)'M', false), FightMenu.PodMenuRead((byte)'m', 0x32));
    }
}
