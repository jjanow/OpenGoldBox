using System.Text.Json;
using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The explore routines against the program itself: the private fixture <c>program-v1.3/explore.json</c>
/// (<c>tools/scripts/por_explore_oracle.py</c>) holds made-up maps, squares, facings, blocks, clocks and flags run under
/// emulation through the forward key 0x16D58, the move 0x16E06 (map accessors, FillChar and the clock 0x241A1 run as
/// they are), the barrier seal 0x166CB and the overland step 0x16EE3 (on the program's DS:3648 table).
/// <see cref="AreaLoop.ForwardKey"/>, <see cref="AreaLoop.Move"/>, <see cref="DoorMap.Seal"/> and
/// <see cref="Overland.Step"/> must leave the same position, bytes, cells, flags, clock and barrier plane.
/// </summary>
public class ExploreProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "explore.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/explore.json";
        }
    }

    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);
    private static int I(JsonElement k, string name) => k.GetProperty(name).GetInt32();
    private static int[] Ints(JsonElement k, string name) => k.GetProperty(name).EnumerateArray().Select(v => v.GetInt32()).ToArray();

    private sealed class NoUi : IAreaUi
    {
        public List<string> Log { get; } = [];
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() => Log.Add("bump");
        public void Message(AreaMessage message) => Log.Add("message " + message);
        public bool Camp() => false;
    }

    [OracleFact]
    public void Explore_routines_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var wild = new OverlandMap(44, 36, Hex(doc.RootElement.GetProperty("wild")), []);
        var fails = new List<string>();
        var kinds = new Dictionary<string, int>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string kind = k.GetProperty("kind").GetString()!;
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
            var planes = Hex(k.GetProperty("planes"));
            int script = I(k, "script");
            var m = new EclMemory();
            var vm = new EclVm(m, new ScriptedEclHost());
            vm.SetCurrentScript(script, 0);
            var ui = new NoUi();
            var loop = new AreaLoop(vm, new TurboPascalRandom(k.GetProperty("seed").GetUInt32()), ui);
            var map = new AreaMap(planes);
            loop.SetMap(map);
            var p = m.Position;
            p.X = (byte)I(k, "x");
            p.Y = (byte)I(k, "y");
            p.Facing = (byte)I(k, "facing");
            p.WallAhead = (byte)I(k, "wall");
            p.EventByte = (byte)I(k, "event");
            var f = Ints(k, "flags");
            (loop.DoorFlags.Bash, loop.DoorFlags.Pick, loop.DoorFlags.Knock) = (f[0] != 0, f[1] != 0, f[2] != 0);
            var clock = Ints(k, "clock");
            for (int i = 0; i < GameClock.Cells; i++)
                m.Write((ushort)(GameClock.FirstCell + i), (ushort)clock[i]);
            m.Write(AreaLoop.SearchMode, (ushort)I(k, "search"));
            m.Write(EclVm.EdgeStepCell, (ushort)I(k, "edge"));
            var sounds = new List<string>();
            switch (kind)
            {
                case "forward":
                    loop.ForwardKey();
                    if (DoorMap.LeavesMap(planes, I(k, "x"), I(k, "y"), I(k, "facing")) != (I(k, "edgeAfter") == 1)
                        && script is not (0 or 10))
                        fails.Add($"case {n} forward: DoorMap.LeavesMap");
                    break;
                case "move":
                    loop.Sound = new SoundLog(sounds);
                    loop.Move();
                    break;
                case "seal":
                {
                    int sf = I(k, "sf");
                    if (sf % 2 == 0) // the program has cases for 0, 2, 4, 6 only; the party's facing is always one
                        DoorMap.Seal(map.Planes, I(k, "sx"), I(k, "sy"), sf);
                    break;
                }
                default:
                {
                    m.ViewMode = (byte)I(k, "mode");
                    m.Write(Overland.CellX, (ushort)I(k, "ox"));
                    m.Write(Overland.CellY, (ushort)I(k, "oy"));
                    m.Write(Overland.RiverCell, (ushort)I(k, "river"));
                    if (Overland.Step(m, wild, I(k, "column"), loop.AdvanceClock) == OverlandStep.River)
                        ui.Log.Add("message 14"); // 0x16FEB: the river message in colour 14
                    if (m.Read(Overland.CellX) != I(k, "oxAfter") || m.Read(Overland.CellY) != I(k, "oyAfter"))
                        fails.Add($"case {n} overland: cells {m.Read(Overland.CellX)},{m.Read(Overland.CellY)} vs {I(k, "oxAfter")},{I(k, "oyAfter")}");
                    break;
                }
            }
            string W(string what, object got, object want) => $"case {n} {kind}: {what} {got} vs {want}";
            if (p.X != I(k, "xAfter") || p.Y != I(k, "yAfter") || p.Facing != I(k, "facingAfter"))
                fails.Add(W("position", (p.X, p.Y, p.Facing), (I(k, "xAfter"), I(k, "yAfter"), I(k, "facingAfter"))));
            if (p.WallAhead != I(k, "wallAfter") || p.EventByte != I(k, "eventAfter"))
                fails.Add(W("wall / event", (p.WallAhead, p.EventByte), (I(k, "wallAfter"), I(k, "eventAfter"))));
            if (m.Read(EclVm.EdgeStepCell) != I(k, "edgeAfter"))
                fails.Add(W("$6DD5", m.Read(EclVm.EdgeStepCell), I(k, "edgeAfter")));
            var fa = Ints(k, "flagsAfter");
            if ((loop.DoorFlags.Bash ? 1 : 0, loop.DoorFlags.Pick ? 1 : 0, loop.DoorFlags.Knock ? 1 : 0) != (fa[0], fa[1], fa[2]))
                fails.Add(W("door flags", (loop.DoorFlags.Bash, loop.DoorFlags.Pick, loop.DoorFlags.Knock), string.Join(",", fa)));
            var ca = Ints(k, "clockAfter");
            for (int i = 0; i < GameClock.Cells; i++)
                if (m.Read((ushort)(GameClock.FirstCell + i)) != ca[i])
                    fails.Add(W($"clock cell {i}", m.Read((ushort)(GameClock.FirstCell + i)), ca[i]));
            if (!map.Planes[DoorMap.BarrierPlane..].SequenceEqual(Hex(k.GetProperty("barrierAfter"))))
                fails.Add($"case {n} {kind}: barrier plane");
            var want = k.GetProperty("log").EnumerateArray().Select(v => v.GetString()!).ToList();
            var got = kind == "move" ? sounds : ui.Log;
            if (!got.SequenceEqual(want))
                fails.Add(W("log", string.Join(";", got), string.Join(";", want)));
            n++;
        }
        Assert.True(kinds.GetValueOrDefault("forward") >= 400 && kinds.GetValueOrDefault("move") >= 400
            && kinds.GetValueOrDefault("seal") >= 250 && kinds.GetValueOrDefault("overland") >= 500, string.Join(",", kinds));
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(30)));
    }

    /// <summary>The move's step cue as the program logs it (START 08AE:00DC with DS:2628, the step sound 10).</summary>
    private sealed class SoundLog(List<string> log) : GoldBox.Core.Sound.ISoundSink
    {
        public void Cue(GoldBox.Core.Sound.SoundCue cue) => log.Add(cue == GoldBox.Core.Sound.SoundCue.Step ? "sound 10" : "sound " + cue);
        public void BeginResident() { }
        public void EndResident() { }
    }
}
