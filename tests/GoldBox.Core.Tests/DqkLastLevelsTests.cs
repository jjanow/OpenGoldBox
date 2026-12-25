using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// The last levels of The Dark Queen of Krynn walked in the running game (the shipped scripts and maps, the area loop's own steps): what two players
/// reported as dead ends, DQK-B10 (no way out of the citadel after the ending) and DQK-B11 (the queen is not in her room). Fights are won by a hook.
/// One test walks the whole way; the others start in the middle of a script with the cells the way there leaves.
/// </summary>
[Collection("PodHostScreens")]
public sealed class DqkLastLevelsTests
{
    /// <summary>A player who answers menus by a rule and remembers what was printed.</summary>
    private sealed class Walker(Func<IReadOnlyList<string>, string, int> answer) : IPodPlayer
    {
        public List<string> Log { get; } = [];
        public int Picked { get; set; }
        public void Print(string text, bool clearFirst) => Log.Add(text);
        public void PrintReturn() { }
        public void ClearText() { }
        public void Pause(int milliseconds) { }
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            int a = answer(items, Log.Count > 0 ? Log[^1] : "");
            Log.Add($"[{string.Join("/", items)} -> {a}]");
            return (ushort)a;
        }
        public int InputNumber() => 0;
        public string InputString() => " ";
        public void WaitKey() { }
        public bool KeyWaiting() => false;
        public void BottomLine(string text, byte ink, int milliseconds) { }
        public int? PickMember(string prompt) => Picked;
        public void Refused(string what) => Log.Add("refused " + what);
        public (int Answer, bool Extended) MemberKeyMenu(string? prompt, IReadOnlyList<string> words) => (Menu(prompt, words, false), false);
        public (byte Key, int? Row) ListKeys(string? prompt, IReadOnlyList<string> rows, PodListWindowSpec spec) => (0x1B, null);
        public void Page(IReadOnlyList<PodPageDraw> draws) { }
    }

    private static PodGame Game(IPodPlayer player, uint seed)
    {
        var content = GameModule.OpenContent(TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (f, o) => DqkImporter.Import(f, o)).Dir);
        PodGame? g = null;
        void Won(PodGame _)
        {
            g!.Vm.PodMonsters.Clear();
            g.Vm.PodTreasureItems.Clear();
            (g.Vm.Flags[0], g.Vm.Flags[1], g.Vm.Flags[2], g.Vm.Flags[3]) = (true, false, false, false); // "=": the party did not flee
        }
        g = new PodGame(content, player, seed, new PodHooks { Fight = Won, Treasure = Won });
        g.LoadOriginal(DqkData.Open().Read("SAVGAMA.QSV")!, _ => null, 'A');
        return g;
    }

    private static int Cell(PodGame g, int cell) => g.Memory.PodGlobals[cell - 1];
    private static void Set(PodGame g, int cell, int value) => g.Memory.PodGlobals[cell - 1] = (byte)value;

    /// <summary>In a script's middle, as a save made there: its cells kept, its start not run again.</summary>
    private static void Stand(PodGame g, int script, int map, int x, int y, int facing, params (int Cell, int Value)[] cells)
    {
        g.JumpTo(script, x, y, facing);
        g.Load3DMap(map);
        Set(g, 0x22, 1);
        g.Memory.GameMode = 4;
        g.Begin();
        Set(g, 0x16, script);
        g.Load3DMap(map);
        Set(g, 0x22, 1);
        g.Memory.GameMode = 4;
        g.Vm.LoadScript(script);
        for (int c = 0x97; c <= 0xC8; c++)
            Set(g, c, 0);
        foreach (var (c, v) in cells)
            Set(g, c, v);
        g.Loop.Land(x, y, facing);
    }

    private static readonly int[] Ways = [0, 2, 4, 6];

    /// <summary>The first command towards the nearest square <paramref name="wanted"/> accepts, over the map's open faces; null: none.</summary>
    private static (int Facing, int Length)? Towards(PodGame g, Func<int, int, bool> wanted)
    {
        var map = g.Map!;
        var p = g.Memory.Position;
        var seen = new Dictionary<(int, int), (int First, int Length)> { [(p.X, p.Y)] = (-1, 0) };
        var queue = new Queue<(int X, int Y)>([(p.X, p.Y)]);
        while (queue.TryDequeue(out var at))
        {
            var (first, length) = seen[at];
            if (length > 0 && wanted(at.X, at.Y))
                return (first, length);
            foreach (int f in Ways)
            {
                if (!Open(g, at.X, at.Y, f))
                    continue;
                var to = ((at.X + PodExplore.Dx[f] + map.Width) % map.Width, (at.Y + PodExplore.Dy[f] + map.Height) % map.Height);
                if (seen.TryAdd(to, (length == 0 ? f : first, length + 1)))
                    queue.Enqueue(to);
            }
        }
        return null;
    }

    /// <summary>An open face, or the illusory wall of the mage's cell, through which script 66 carries the party (0x85CB: event 11, wall 3).</summary>
    private static bool Open(PodGame g, int x, int y, int f) =>
        PodExplore.Passage(g.Map!, g.Vm.CurrentScript, x, y, f) == 1
        || g.Vm.CurrentScript == 66 && (g.Map!.Event(x, y) & 0x7F) == 11 && PodExplore.Wall(g.Map!, 66, x, y, f) == 3;

    private static void Go(PodGame g, int facing)
    {
        int turn = (facing - g.Memory.Position.Facing + 8) % 8;
        if (turn != 0)
            g.Loop.Execute(turn == 2 ? PodCommand.TurnRight : turn == 6 ? PodCommand.TurnLeft : PodCommand.TurnAround);
        g.Loop.Execute(PodCommand.Forward);
    }

    private static void Strong(PodGame g)
    {
        foreach (var c in g.Memory.Party!.Members)
            c.Hp = c.HpMax = 200;
    }

    /// <summary>Walks to the nearest square <paramref name="wanted"/> accepts, looking again after every step; stops when another script takes over.</summary>
    private static bool Walk(PodGame g, Func<int, int, bool> wanted, int limit = 80)
    {
        int script = g.Vm.CurrentScript;
        for (int n = 0; n < limit && g.Vm.CurrentScript == script && !g.Vm.PodPartyGone; n++)
        {
            var p = g.Memory.Position;
            if (wanted(p.X, p.Y))
                return true;
            if (Towards(g, wanted) is not { } to)
                return false;
            Go(g, to.Facing);
        }
        return g.Vm.CurrentScript != script || wanted(g.Memory.Position.X, g.Memory.Position.Y);
    }

    /// <summary>Answers a menu with the first of <paramref name="words"/> it offers, else its last line.</summary>
    private static Func<IReadOnlyList<string>, string, int> Say(params string[] words) => (items, before) =>
    {
        foreach (var word in words)
            for (int i = 0; i < items.Count; i++)
                if (items[i].Equals(word, StringComparison.OrdinalIgnoreCase))
                    return i;
        return items.Count - 1;
    };

    // The Abyss (script 66) as the mage leaves his cell at 15,2: $9F the way is east, $A0 the steps, counted up to 255, $A4 his company, $9D his words said.
    private static void WithTheMage(PodGame g, int steps = 210) => Stand(g, 66, 66, 15, 2, 4, (0x9F, 1), (0xA0, steps), (0xA4, 1), (0x9D, 3));

    [DqkFact]
    public void The_queen_sits_in_the_northern_of_the_two_rooms_in_the_east()
    {
        var w = new Walker(Say("ATTACK"));
        var g = Game(w, 1);
        WithTheMage(g);
        Assert.Equal((14, 15), (g.Map!.Event(27, 4) & 0x7F, g.Map.Event(27, 15) & 0x7F));
        Assert.True(Walk(g, (x, y) => (x, y) == (27, 4)));
        Assert.Equal(67, g.Vm.CurrentScript);
        Assert.Contains(w.Log, l => l.Contains("GOLDEN BELL"));
        Assert.Contains(w.Log, l => l.Contains("MEDITATION"));
    }

    [DqkFact]
    public void The_southern_room_is_empty_and_only_chills()
    {
        var w = new Walker(Say("LEAVE"));
        var g = Game(w, 1);
        WithTheMage(g);
        g.Loop.Land(26, 15, 2);
        Set(g, 0x9A, 4);
        Go(g, 2);
        Assert.Equal((66, 27, 15), (g.Vm.CurrentScript, g.Memory.Position.X, g.Memory.Position.Y));
        Assert.Contains(w.Log, l => l.Contains("CHILL OF EVIL"));
        Assert.DoesNotContain(w.Log, l => l.Contains("GOLDEN BELL"));
    }

    [DqkFact]
    public void Who_comes_too_late_finds_the_queen_gone()
    {
        var w = new Walker(Say("LEAVE"));
        var g = Game(w, 1);
        WithTheMage(g);
        Assert.True(Walk(g, (x, y) => (x, y) == (22, 4))); // past "we must go east", which gives the party 35 steps
        Set(g, 0xA0, 254);
        Walk(g, (x, y) => (x, y) == (27, 4));
        Assert.Contains(w.Log, l => l.Contains("PORTAL DISAPPEAR"));
        Assert.DoesNotContain(w.Log, l => l.Contains("GOLDEN BELL"));
    }

    [DqkFact]
    public void The_right_answers_lead_past_the_queen_into_the_tower()
    {
        var w = new Walker(Say("JUMP THROUGH THE PORTAL", "RUN TO THE PORTAL", "THROW STONE", "CREEP", "WAIT", "NO"));
        var g = Game(w, 1);
        var party = g.Memory.Party!.Members;
        Strong(g);
        w.Picked = Enumerable.Range(0, party.Count).MaxBy(i => party[i][new CreatureRef(CreatureField.Abilities, 3)]); // the stone hits when the thrower's dexterity is not below a member's drawn by lot
        WithTheMage(g);
        Assert.True(Walk(g, (x, y) => (x, y) == (27, 4)));
        Assert.Equal(65, g.Vm.CurrentScript);
        Assert.False(g.Vm.PodPartyGone);
    }

    /// <summary>The bell of script 67: the stone hits when the thrower's dexterity is not below a member's drawn by lot. The first member is the clumsiest here and somebody
    /// else throws, so it hits only when $000D says who was picked (an original bug: it always read 0, docs/re/original-bugs.md).</summary>
    [DqkFact]
    public void The_stone_flies_by_the_throwers_dexterity_not_the_first_members()
    {
        var dexterity = new CreatureRef(CreatureField.Abilities, 3);
        for (uint seed = 1; seed <= 12; seed++)
        {
            var w = new Walker(Say("JUMP THROUGH THE PORTAL", "RUN TO THE PORTAL", "THROW STONE", "CREEP", "WAIT", "NO")) { Picked = 2 };
            var g = Game(w, seed);
            Strong(g);
            var party = g.Memory.Party!.Members;
            for (int i = 0; i < party.Count; i++)
                party[i][dexterity] = (byte)(i == 0 ? 3 : i == 2 ? 18 : 10);
            WithTheMage(g);
            Assert.True(Walk(g, (x, y) => (x, y) == (27, 4)));
            Assert.Equal(65, g.Vm.CurrentScript);
            Assert.Single(w.Log, l => l.StartsWith('[') && l.Contains("THROW STONE", StringComparison.OrdinalIgnoreCase) && Chosen(l) == "THROW STONE"); // the first throw hits
        }
    }

    private static string Chosen(string logged)
    {
        int arrow = logged.LastIndexOf(" -> ", StringComparison.Ordinal);
        return logged[1..arrow].Split('/')[int.Parse(logged[(arrow + 4)..^1])].ToUpperInvariant();
    }

    /// <summary>From the mage's cell to the world map in one go, no cell set on the way: the queen (66, 67), the tower (65), the last stand (64), the citadel (61, 58, 60)
    /// and out (5). On the tower's second level the queen's mirror comes first (event 55, script 0x9530, sets bit 0 of $00A1); without it the draconians' hall (event 13,
    /// 0x9B56) stays empty.</summary>
    [DqkFact]
    public void From_the_abyss_to_the_world_in_one_go()
    {
        PodGame? game = null;
        string lift = "PALACE";
        var queen = Say("JUMP THROUGH THE PORTAL", "RUN TO THE PORTAL", "THROW STONE", "CREEP", "WAIT", "NO");
        var tower = Say("ATTACK", "YES");
        var w = new Walker((items, before) => (game!.Vm.CurrentScript switch { 66 or 67 => queen, 64 or 65 => tower, _ => Say(lift, "YES") })(items, before));
        var g = game = Game(w, 1);
        var party = g.Memory.Party!.Members;
        w.Picked = Enumerable.Range(0, party.Count).MaxBy(i => party[i][new CreatureRef(CreatureField.Abilities, 3)]);
        void To(Func<int, int, bool> wanted)
        {
            Strong(g);
            Assert.True(Walk(g, wanted), $"script {g.Vm.CurrentScript} at {g.Memory.Position.X},{g.Memory.Position.Y} level {Cell(g, 0x19B)}: {string.Join(" | ", w.Log.TakeLast(6))}");
            Assert.False(g.Vm.PodPartyGone);
        }
        Func<int, int, bool> Event(int e) => (x, y) => (g.Map!.Event(x, y) & 0x7F) == e;

        WithTheMage(g);
        To((x, y) => (x, y) == (27, 4));
        Assert.Equal((65, 4), (g.Vm.CurrentScript, Cell(g, 0x19B)));

        To((x, y) => g.Memory.DqkBackdropBits!(x, y) == 2); // the chasm, down to the first level
        Strong(g);
        Go(g, 6);
        Assert.Equal(1, Cell(g, 0x19B));
        To(Event(91)); // the stairs up
        var stairs = g.Memory.Position;
        Go(g, Ways.First(f => PodExplore.Wall(g.Map!, 65, stairs.X, stairs.Y, f) == 8));
        Assert.Equal(2, Cell(g, 0x19B));

        To(Event(13));
        Assert.Equal(65, g.Vm.CurrentScript); // nobody there yet
        To((x, y) => Event(55)(x, y) || (Cell(g, 0xA1) & 1) == 1); // LEAVE steps back from the mirror
        Assert.Contains(w.Log, l => l.Contains("DARK QUEEN!"));
        Assert.Equal(1, Cell(g, 0xA1) & 1);
        To(Event(13));
        Assert.Contains(w.Log, l => l.Contains("IRON FLOWER"));
        Assert.Equal((58, 1), (g.Vm.CurrentScript, Cell(g, 0x104)));

        To(Event(2)); // the shipyard's lift
        To((x, y) => (x, y) == (17, 12));
        Assert.Contains(w.Log, l => l.Contains("T H E   E N D"));
        lift = "SHIPYARD";
        To(Event(5)); // the palace's lift
        To(Event(1)); // the gate
        for (int n = 0; n < 3 && g.Vm.CurrentScript != 5; n++)
            Go(g, 4);
        Assert.Equal(5, g.Vm.CurrentScript);
    }

    [DqkFact]
    public void After_the_ending_the_party_leaves_the_citadel_for_the_world()
    {
        var w = new Walker(Say("SHIPYARD", "YES"));
        var g = Game(w, 1);
        Stand(g, 60, 58, 17, 13, 0, (0x104, 1), (0x113, 1), (0x19B, 3)); // home from the Abyss, the feast not yet seen
        Go(g, 0);
        Assert.Contains(w.Log, l => l.Contains("T H E   E N D"));
        Assert.Equal(1, Cell(g, 0x106));

        Assert.True(Walk(g, (x, y) => g.Map!.Event(x, y) == 0x85)); // the palace's lift, down to the shipyard
        Assert.Equal((58, 7, 17), (g.Vm.CurrentScript, g.Memory.Position.X, g.Memory.Position.Y));
        Assert.True(Walk(g, (x, y) => g.Map!.Event(x, y) == 0x81)); // the gate
        for (int n = 0; n < 3 && g.Vm.CurrentScript != 5; n++)
            Go(g, 4);
        Assert.Equal(5, g.Vm.CurrentScript);
        Assert.Contains(w.Log, l => l.Contains("GUARD ADVISES"));
    }

    [DqkFact]
    public void The_chasm_beside_the_tripod_drops_the_party_to_a_lower_floor()
    {
        var w = new Walker(Say("YES"));
        var g = Game(w, 1);
        Stand(g, 65, 62, 5, 26, 0, (0xBB, 1)); // the five-headed dragon still in its egg
        Strong(g);
        Assert.True(Walk(g, (x, y) => g.Memory.DqkBackdropBits!(x, y) == 2)); // $003D: the edge asks only there
        Assert.Equal(6, g.Memory.Position.Facing);
        Assert.Contains(w.Log, l => l.Contains("FIVE-HEADED DRAGON"));
        int floor = Cell(g, 0x19B);

        Go(g, 6);
        Assert.Contains(w.Log, l => l.Contains("CHASM?"));
        Assert.Contains(w.Log, l => l.Contains("YOU FALL"));
        Assert.True(Cell(g, 0x19B) < floor);
    }

    /// <summary>A scene the scripts hold but never open: the ship asks for $00BE = 255, which no script sets (they set 0, 1, 252 and 254, and script 64 counts a fight's
    /// monsters in it). The cell is set by hand here; the way home does not need the ship (above).</summary>
    [DqkTheory]
    [InlineData(1, 24, 2)]
    [InlineData(16, 8, 4)]
    public void The_windship_takes_the_party_from_the_tower_to_the_citadel(int x, int y, int facing)
    {
        var w = new Walker(Say("LEAP ABOARD"));
        var g = Game(w, 1);
        Stand(g, 65, 62, x, y, facing, (0xBE, 255), (0x9C, 255), (0xA7, 1), (0x19B, 1), (0x104, 1)); // $BE 255: the ship waits
        Go(g, facing);
        Assert.Contains(w.Log, l => l.Contains("RECEPTION"));
        Assert.Equal((58, 1), (g.Vm.CurrentScript, Cell(g, 0x104)));
        Assert.False(g.Vm.PodPartyGone);
    }
}
