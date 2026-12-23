using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The area loop 0x403E against the program itself: the private fixture <c>program-v1.3/area_loop.json.gz</c>
/// (<c>tools/scripts/por_arealoop_oracle.py</c>) runs the loop after a Load (DS:49F8 = 1) with made-up area scripts
/// (vectors that cancel the step, clear $49E6, NEWECL, end the party (CALL, taken as DS:49FF) and EXIT), maps, parties,
/// squares, clocks and keys, with the command routine 0x17054, the step 0x17438 (door menu, Bash / Pick / Knock, seal),
/// the move, the overland step, the script switch 0x3EFA and the camp entry 0x3B19 run as they are. Here
/// <see cref="EclVm.RunLoadedGame"/> and <see cref="AreaLoop.Execute"/> per key must run the same vectors of the same
/// scripts in the same order, with the same camp, View, Cast, door lines and answers, bumps, step sounds and messages,
/// and end in the same state (position, facing, wall and event bytes, area map, cells, view modes, script, door flags,
/// clock, barrier plane, records and RandSeed). Knock: the program sets no face, Core sets both (s53 fix), so cases
/// with a Knock answer skip the barrier plane.
/// </summary>
public class AreaLoopProgramTests
{
    /// <summary>PoR with the program's locked-door table (none above Strength 18; docs/re/original-bugs.md).</summary>
    private static readonly GoldBox.Core.Ecl.Profiles.EclProfile AsProgram = GoldBox.Core.Ecl.Profiles.EclProfiles.Por13 with
    {
        AreaLoop = GoldBox.Core.Ecl.Profiles.EclProfiles.Por13.AreaLoop with { Doors = DoorRuleSet.PorAsProgram },
    };

    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "area_loop.json.gz") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/area_loop.json.gz";
        }
    }

    private static int I(JsonElement k, string name) => k.GetProperty(name).GetInt32();
    private static int[] Ints(JsonElement k, string name) => k.GetProperty(name).EnumerateArray().Select(v => v.GetInt32()).ToArray();
    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);

    private sealed class Blocks(Dictionary<int, byte[]> blocks) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => blocks.GetValueOrDefault(script);
    }

    private sealed class Ui(List<string> log, Queue<char> doors) : IAreaUi
    {
        public bool Interrupted { get; set; }
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices)
        {
            string line = string.Concat(choices.Select(c => c switch { DoorAction.Bash => 'B', DoorAction.Pick => 'P', _ => 'K' })) + "E";
            char pick = doors.TryDequeue(out var p) ? p : 'E';
            log.Add($"door {line} {pick}");
            return pick switch { 'B' => DoorAction.Bash, 'P' => DoorAction.Pick, 'K' => DoorAction.Knock, _ => null };
        }
        public void Bump() => log.Add("sound bump");
        public void Message(AreaMessage message) => log.Add("message 14");
        public bool Camp()
        {
            log.Add($"camp {(Interrupted ? 1 : 0)}");
            return Interrupted;
        }
        public void View() => log.Add("view");
        public void Cast() => log.Add("cast");
    }

    private sealed class Sink(List<string> log) : GoldBox.Core.Sound.ISoundSink
    {
        public void Cue(GoldBox.Core.Sound.SoundCue cue) => log.Add(cue == GoldBox.Core.Sound.SoundCue.Step ? "sound step" : "sound " + cue);
        public void BeginResident() { }
        public void EndResident() { }
    }

    private sealed class Trace(List<string> log) : IEclTraceSink
    {
        public EclVm? Vm { get; set; }
        public void Step(EclTraceStep step)
        {
            if (step.Op == EclOpcodes.Call)
            {
                Vm!.ExternalStop = true; // the oracle's CALL handler sets DS:49FF
                log.Add("kill");
            }
        }
        public void Event(string kind, IReadOnlyDictionary<string, string> fields)
        {
            if (kind == "run")
                log.Add($"run {fields["script"]} {fields["vec"]}");
            else if (kind == "load")
                log.Add($"load {fields["script"]}");
        }
    }

    [OracleFact]
    public void Area_loop_matches_the_program()
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        var wild = new OverlandMap(44, 36, Hex(doc.RootElement.GetProperty("wild")), []);
        var columns = Ints(doc.RootElement, "columns");
        var fails = new List<string>();
        int n = 0, knocks = 0, ended = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var log = new List<string>();
            var blocks = new Dictionary<int, byte[]>();
            foreach (var b in k.GetProperty("blocks").EnumerateObject())
                blocks[int.Parse(b.Name)] = Hex(b.Value);
            var m = new EclMemory(profile: AsProgram);
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var host = new ScriptedEclHost { Rng = rng };
            var trace = new Trace(log);
            var vm = new EclVm(m, host) { Scripts = new Blocks(blocks), Trace = trace };
            trace.Vm = vm;
            var records = k.GetProperty("records").EnumerateArray().Select(r => new EclCharacter(Hex(r))).ToList();
            m.Party = new EclParty();
            m.Party.Members.AddRange(records);
            m.Party.SetCurrent(records[I(k, "current")]);
            var clock = Ints(k, "clock");
            for (int i = 0; i < GameClock.Cells; i++)
                m.Write((ushort)(GameClock.FirstCell + i), (ushort)clock[i]);
            foreach (var c in k.GetProperty("cells").EnumerateObject())
                m.Write(Convert.ToUInt16(c.Name, 16), (ushort)c.Value.GetInt32());
            int start = I(k, "start");
            m.Write(AreaLoop.PreviousScript, (ushort)start);
            var p = m.Position;
            (p.X, p.Y, p.Facing, p.WallAhead, p.EventByte) = ((byte)I(k, "x"), (byte)I(k, "y"), (byte)I(k, "facing"), (byte)I(k, "wall"), (byte)I(k, "event"));
            m.AreaMapShown = I(k, "areaMap") != 0;
            m.ViewMode = m.PreviousViewMode = (byte)I(k, "mode");
            var doors = new Queue<char>(k.GetProperty("log").EnumerateArray()
                .Where(e => e[0].GetString() == "door").Select(e => e[2].GetString()![0]));
            var ui = new Ui(log, doors) { Interrupted = I(k, "camp") != 0 };
            var loop = new AreaLoop(vm, rng, ui) { OverlandMap = wild, OverlandColumn = md => columns[md], Sound = new Sink(log) };
            var map = new AreaMap(Hex(k.GetProperty("planes")));
            m.LoadScriptBlock(blocks[start]);
            vm.SetCurrentScript(start, 0);
            loop.SetMap(map);
            vm.RunLoadedGame();
            foreach (var key in k.GetProperty("keys").EnumerateArray())
            {
                if (loop.Ended)
                    break;
                bool ext = key[0].GetInt32() != 0;
                int c = key[1].GetInt32();
                bool overland = Overland.Commands(m);
                AreaCommand? cmd = ext
                    ? c switch
                    {
                        0x48 => overland ? AreaCommand.TravelNorth : AreaCommand.Forward,
                        0x50 => overland ? AreaCommand.TravelSouth : AreaCommand.TurnAround,
                        0x4B => overland ? AreaCommand.TravelWest : AreaCommand.TurnLeft,
                        0x4D => overland ? AreaCommand.TravelEast : AreaCommand.TurnRight,
                        _ => null, // a member key (0x23819): no Core command here
                    }
                    : (char)c switch
                    {
                        'A' => AreaCommand.AreaMap,
                        'S' => AreaCommand.Search,
                        'L' => AreaCommand.Look,
                        'E' => AreaCommand.Encamp,
                        'C' => AreaCommand.Cast,
                        'V' => AreaCommand.View,
                        _ => null,
                    };
                if (cmd is { } command)
                    loop.Execute(command);
            }
            // The program stopped at the next command routine's key read, after its entry wrote $6DC9 := 0 (0x17060).
            if (!loop.Ended)
                m.Write(AreaLoop.CancelStep, 0);
            // The program's log without the key reads, member keys, the end marker and the recovery call (counted apart).
            var want = new List<string>();
            int wantRecovery = 0;
            bool knock = false;
            foreach (var e in k.GetProperty("log").EnumerateArray())
            {
                string tag = e[0].GetString()!;
                switch (tag)
                {
                    case "run": want.Add($"run {e[1].GetInt32()} {e[2].GetInt32()}"); break;
                    case "load": want.Add($"load {e[1].GetInt32()}"); break;
                    case "camp": want.Add($"camp {e[1].GetInt32()}"); break;
                    case "door":
                        want.Add($"door {e[1].GetString()} {e[2].GetString()}");
                        knock |= e[2].GetString() == "K";
                        break;
                    case "sound": want.Add($"sound {e[1]}"); break;
                    case "message": want.Add($"message {e[1].GetInt32()}"); break;
                    case "view" or "cast" or "kill": want.Add(tag); break;
                    case "recovery": wantRecovery++; break;
                }
            }
            string where = $"case {n}";
            int gotRecovery = vm.Diagnostics.Count(d => d.Contains("0x20D50"));
            if (gotRecovery != wantRecovery)
                fails.Add($"{where}: recovery calls {gotRecovery} vs {wantRecovery}");
            if (!log.SequenceEqual(want))
            {
                int i = 0;
                while (i < log.Count && i < want.Count && log[i] == want[i])
                    i++;
                fails.Add($"{where}: log differs at {i}: [{string.Join("; ", log.Skip(Math.Max(0, i - 2)).Take(5))}] vs [{string.Join("; ", want.Skip(Math.Max(0, i - 2)).Take(5))}]");
                n++;
                continue;
            }
            if (loop.Ended != k.GetProperty("ended").GetBoolean())
                fails.Add($"{where}: ended {loop.Ended}");
            ended += loop.Ended ? 1 : 0;
            void Eq(string what, int got, int wantv)
            {
                if (got != wantv)
                    fails.Add($"{where}: {what} {got} vs {wantv}");
            }
            foreach (var c in k.GetProperty("after").EnumerateObject())
                Eq("$" + c.Name, m.Read(Convert.ToUInt16(c.Name, 16)), c.Value.GetInt32());
            Eq("script", vm.CurrentScript, I(k, "script"));
            Eq("DS:49FA", m.ViewMode, I(k, "modeAfter"));
            Eq("DS:49F9", m.PreviousViewMode, I(k, "prevModeAfter"));
            Eq("x", p.X, I(k, "xAfter"));
            Eq("y", p.Y, I(k, "yAfter"));
            Eq("facing", p.Facing, I(k, "facingAfter"));
            Eq("wall", p.WallAhead, I(k, "wallAfter"));
            Eq("event", p.EventByte, I(k, "eventAfter"));
            Eq("area map", m.AreaMapShown ? 1 : 0, I(k, "areaMapAfter"));
            var fa = Ints(k, "flagsAfter");
            Eq("door flags", (loop.DoorFlags.Bash ? 4 : 0) | (loop.DoorFlags.Pick ? 2 : 0) | (loop.DoorFlags.Knock ? 1 : 0),
                (fa[0] != 0 ? 4 : 0) | (fa[1] != 0 ? 2 : 0) | (fa[2] != 0 ? 1 : 0));
            var ca = Ints(k, "clockAfter");
            for (int i = 0; i < GameClock.Cells; i++)
                Eq($"clock {i}", m.Read((ushort)(GameClock.FirstCell + i)), ca[i]);
            if (knock)
                knocks++;
            else if (!map.Planes[DoorMap.BarrierPlane..].SequenceEqual(Hex(k.GetProperty("barrierAfter"))))
                fails.Add($"{where}: barrier plane");
            var ra = k.GetProperty("recordsAfter").EnumerateArray().Select(Hex).ToList();
            for (int i = 0; i < records.Count; i++)
                if (!records[i].Record.AsSpan(0, 0x11D).SequenceEqual(ra[i]))
                    fails.Add($"{where}: record {i}");
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{where}: RandSeed");
            n++;
        }
        Assert.True(n >= 500 && ended > 30, $"{n} cases, {ended} ended, {knocks} with Knock");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(40)));
    }
}
