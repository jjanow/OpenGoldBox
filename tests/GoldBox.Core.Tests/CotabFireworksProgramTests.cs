using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's end-game fireworks (<c>tpov_00ac:0000</c>..<c>:0b75</c>, cotab-ecl.md §5b "The end game") and the Turbo
/// Pascal Real routines under them against the program: the private fixture <c>cotab/endgame-oracle.json</c>
/// (<c>tools/scripts/cotab_endgame_oracle.py</c>) holds the System unit's Real entries on made-up operands, the burst
/// set-up <c>:00b8</c>, the rocket <c>:085e</c>, the spark steps <c>:079b</c> / <c>:04f7</c> and the whole loop
/// <c>:09f4</c>, each with the video byte 0, 1 and 2, every pixel read and write, palette set, Delay and key poll logged.
/// <see cref="TurboPascalReal"/> and <see cref="CotabFireworks"/> must give the same registers, records and logs.
/// </summary>
public class CotabFireworksProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "endgame-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/endgame-oracle.json";
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() => JsonDocument.Parse(File.ReadAllText(File_!)));

    private static ushort[] Words(JsonElement e) => e.EnumerateArray().Select(x => (ushort)x.GetInt32()).ToArray();

    /// <summary>The oracle's test screen (its <c>surface</c>).</summary>
    private static byte Surface(int x, int y, int s)
    {
        int v = (x * 7 + y * 13 + s * 5 + ((x * y + s) >> 3)) & 0xFFFF;
        return (byte)((v ^ (v >> 4)) & 15);
    }

    /// <summary>A screen that logs as the oracle does.</summary>
    private sealed class LogScreen(int surface, Queue<int>? keys = null, int burstsBeforeKey = 0) : IFireworksScreen
    {
        private readonly Dictionary<(int, int), byte> _written = [];
        private int _beforeKey = burstsBeforeKey;
        public readonly List<string> Log = [];

        public byte GetPixel(int x, int y)
        {
            byte c = _written.TryGetValue((x, y), out var w) ? w
                : x is >= 0 and < 320 && y is >= 0 and < 200 ? Surface(x, y, surface) : (byte)0;
            Log.Add($"get {x} {y} {c}");
            return c;
        }

        public void PutPixel(int x, int y, byte colour)
        {
            _written[(x, y)] = colour;
            Log.Add($"put {x} {y} {colour}");
        }

        public void Palette(byte register, byte value) => Log.Add($"pal {register} {value}");
        public void Delay(int milliseconds) => Log.Add($"delay {milliseconds}");

        public bool KeyPressed()
        {
            bool a = _beforeKey <= 0 && keys is { Count: > 0 };
            _beforeKey--;
            Log.Add($"key? {(a ? 1 : 0)}");
            return a;
        }

        public byte ReadKey()
        {
            byte k = (byte)keys!.Dequeue();
            Log.Add($"key {k}");
            return k;
        }

        public void Pass() { }
        public void SparkStep() => Steps++;
        public void SetUp() => SetUps++;
        public int Steps, SetUps;
    }

    private static List<string> OracleLog(JsonElement c) =>
        c.GetProperty("log").EnumerateArray()
            .Where(e => e[0].GetString() is not ("getmem" or "freemem"))
            .Select(e => string.Join(' ', e.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString())))
            .ToList();

    private static string FirstDiff(List<string> want, List<string> got)
    {
        int n = Math.Min(want.Count, got.Count);
        for (int i = 0; i < n; i++)
            if (want[i] != got[i])
                return $"log[{i}] want '{want[i]}' got '{got[i]}'";
        return want.Count != got.Count ? $"log length want {want.Count} got {got.Count}" : "";
    }

    [OracleFact]
    public void Real_routines_match_the_system_unit()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Doc.Value.RootElement.GetProperty("real").EnumerateArray())
        {
            n++;
            string op = c.GetProperty("op").GetString()!;
            if (op == "random")
            {
                var rnd = new TurboPascalRandom((uint)c.GetProperty("seed").GetInt64());
                var r = TurboPascalReal.Random(rnd);
                var w = Words(c.GetProperty("out"));
                if (r != new Real48(w[0], w[1], w[2]) || rnd.Seed != (uint)c.GetProperty("seedAfter").GetInt64())
                    fails.Add($"random {c.GetProperty("seed")}: {r}");
                continue;
            }
            var a = Words(c.GetProperty("a"));
            var b = Words(c.GetProperty("b"));
            var regs = new TurboPascalReal.Regs { Ax = a[0], Bx = a[1], Dx = a[2], Cx = b[0], Si = b[1], Di = b[2] };
            bool error = false;
            switch (op)
            {
                case "add": TurboPascalReal.Add(ref regs); error = regs.Cf; break;
                case "sub": TurboPascalReal.Sub(ref regs); error = regs.Cf; break;
                case "mul": TurboPascalReal.Mul(ref regs); error = regs.Cf; break;
                case "div": TurboPascalReal.Div(ref regs); error = regs.Cf; break;
                case "cmp": TurboPascalReal.Compare(ref regs); break;
                case "long": TurboPascalReal.FromLongint(ref regs); break;
                case "trunc": regs.Ch = 0; TurboPascalReal.ToLongint(ref regs); error = regs.Cf; break;
                case "round": regs.Ch = 1; TurboPascalReal.ToLongint(ref regs); error = regs.Cf; break;
                case "int": TurboPascalReal.Int(ref regs); break;
                case "frac": TurboPascalReal.Frac(ref regs); break;
                case "cos": TurboPascalReal.Cos(ref regs); break;
                case "sin": TurboPascalReal.Sin(ref regs); break;
            }
            var o = c.GetProperty("out");
            string at = $"{op} a={a[0]:X4}{a[1]:X4}{a[2]:X4} b={b[0]:X4}{b[1]:X4}{b[2]:X4}";
            if (o.ValueKind == JsonValueKind.String)
            {
                if (!error)
                    fails.Add($"{at}: the program stops (runtime error), ours gives {regs.A}");
                continue;
            }
            var w2 = Words(o);
            if (error)
            {
                fails.Add($"{at}: ours overflows, the program gives {w2[0]:X4}{w2[1]:X4}{w2[2]:X4}");
                continue;
            }
            if (op == "cmp")
            {
                if (regs.Cf != (w2[6] == 1) || regs.Zf != (w2[7] == 1))
                    fails.Add($"{at}: CF {regs.Cf} ZF {regs.Zf}, want {w2[6]} {w2[7]}");
                continue;
            }
            if (regs.Ax != w2[0] || regs.Bx != w2[1] || regs.Dx != w2[2])
                fails.Add($"{at}: got {regs.Ax:X4}{regs.Bx:X4}{regs.Dx:X4} want {w2[0]:X4}{w2[1]:X4}{w2[2]:X4}");
        }
        Assert.True(n > 1000, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(25)));
    }

    private static CotabFireworks SetupFrom(JsonElement c, LogScreen screen, TurboPascalRandom rnd)
    {
        var f = new CotabFireworks((byte)c.GetProperty("video").GetInt32()) { UnsetKept = 0xEE };
        var sizes = c.GetProperty("sizes").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
        f.Setup((short)c.GetProperty("x").GetInt32(), (short)c.GetProperty("y").GetInt32(),
            (short)c.GetProperty("vx").GetInt32(), (short)c.GetProperty("vy").GetInt32(), sizes, rnd, screen);
        return f;
    }

    /// <summary>The 0xAC8 buffer compared record by record (+16 and, after the set-up alone, +4..+7 never set).</summary>
    private static string? CompareBuffer(CotabFireworks f, byte[] want, bool afterSetupOnly)
    {
        for (int g = 0; g < CotabFireworks.Groups; g++)
            for (int s = 0; s < CotabFireworks.SparksPerGroup; s++)
            {
                var got = f.Sparks[g, s].ToBytes();
                int at = g * 0x398 + s * 0x17;
                for (int i = 0; i < 0x17; i++)
                {
                    if (i == 0x16 || (afterSetupOnly && i is >= 4 and < 8))
                        continue;
                    if (got[i] != want[at + i])
                        return $"spark ({g + 1}, {s + 1}) +{i:X2}: got {got[i]:X2} want {want[at + i]:X2}";
                }
            }
        return null;
    }

    [OracleFact]
    public void Burst_setup_matches_tpov_00ac_00b8()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Doc.Value.RootElement.GetProperty("setup").EnumerateArray())
        {
            n++;
            var rnd = new TurboPascalRandom((uint)c.GetProperty("seed").GetInt64());
            var screen = new LogScreen(c.GetProperty("surface").GetInt32());
            var f = SetupFrom(c, screen, rnd);
            string id = $"setup #{n} video {c.GetProperty("video")}";
            if (CompareBuffer(f, Convert.FromHexString(c.GetProperty("buffer").GetString()!), true) is { } d)
                fails.Add($"{id}: {d}");
            var cells = Convert.FromHexString(c.GetProperty("cells").GetString()!);
            if (cells[0] != f.Life || !cells.AsSpan(1, 15).SequenceEqual(f.Colours))
                fails.Add($"{id}: cells {Convert.ToHexString(cells)} got {f.Life:X2}{Convert.ToHexString(f.Colours)}");
            if (rnd.Seed != (uint)c.GetProperty("seedAfter").GetInt64())
                fails.Add($"{id}: seed");
            if (FirstDiff(OracleLog(c), screen.Log) is { Length: > 0 } ld)
                fails.Add($"{id}: {ld}");
        }
        Assert.True(n >= 60, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void Spark_steps_match_tpov_00ac_079b()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Doc.Value.RootElement.GetProperty("sparks").EnumerateArray())
        {
            n++;
            var rnd = new TurboPascalRandom((uint)c.GetProperty("seed").GetInt64());
            var screen = new LogScreen(c.GetProperty("surface").GetInt32());
            var f = SetupFrom(c, screen, rnd);
            f.Burst(screen);
            string id = $"sparks #{n} video {c.GetProperty("video")}";
            if (CompareBuffer(f, Convert.FromHexString(c.GetProperty("buffer").GetString()!), false) is { } d)
                fails.Add($"{id}: {d}");
            if (FirstDiff(OracleLog(c), screen.Log) is { Length: > 0 } ld)
                fails.Add($"{id}: {ld}");
        }
        Assert.True(n >= 60, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void Rocket_path_matches_tpov_00ac_085e()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Doc.Value.RootElement.GetProperty("path").EnumerateArray())
        {
            n++;
            var rnd = new TurboPascalRandom((uint)c.GetProperty("seed").GetInt64());
            var screen = new LogScreen(c.GetProperty("surface").GetInt32());
            var f = new CotabFireworks((byte)c.GetProperty("video").GetInt32()) { UnsetKept = 0xEE };
            short x = (short)c.GetProperty("x").GetInt32(), y = (short)c.GetProperty("y").GetInt32();
            short vx = (short)c.GetProperty("vx").GetInt32(), vy = (short)c.GetProperty("vy").GetInt32();
            f.Path(c.GetProperty("draw").GetInt32() != 0, c.GetProperty("steps").GetInt32(), ref x, ref y, ref vx, ref vy, rnd, screen);
            string id = $"path #{n} video {c.GetProperty("video")} draw {c.GetProperty("draw")}";
            var o = c.GetProperty("out").EnumerateArray().Select(e => e.GetInt32()).ToArray();
            if (o[0] != x || o[1] != y || o[2] != vx || o[3] != vy)
                fails.Add($"{id}: got ({x}, {y}, {vx}, {vy}) want ({string.Join(", ", o)})");
            if (rnd.Seed != (uint)c.GetProperty("seedAfter").GetInt64())
                fails.Add($"{id}: seed");
            if (FirstDiff(OracleLog(c), screen.Log) is { Length: > 0 } ld)
                fails.Add($"{id}: {ld}");
        }
        Assert.True(n >= 60, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(20)));
    }

    [Fact]
    public void Machine_time_is_the_instruction_count_at_3000_cycles()
    {
        Assert.Equal(3000, CotabFireworks.InstructionsPerMillisecond);
        Assert.Equal(TimeSpan.FromMilliseconds(1), CotabFireworks.MachineTime(3000));
        Assert.Equal(143, CotabFireworks.MachineTime(CotabFireworks.PassInstructions).Ticks); // 14.3 µs a pass
        // A pixel call: 34 of the caller, 68 of Intr (counted, cotab_endgame_oracle.py --intr), 13 of DOSBox-X's BIOS.
        Assert.Equal(68, CotabFireworks.IntrInstructions);
        Assert.Equal(115, CotabFireworks.PixelCallInstructions);
        Assert.Equal(81, CotabFireworks.IntrInstructions + CotabFireworks.BiosCallInstructions);
        // A full spark step (120 put back, 120 read, 120 drawn): 19.4 ms.
        var step = CotabFireworks.MachineTime(CotabFireworks.StepInstructions + 360 * CotabFireworks.PixelCallInstructions);
        Assert.InRange(step.TotalMilliseconds, 19.3, 19.5);
    }

    /// <summary>A screen that only keeps the program's time, charged as the Client's surface charges it.</summary>
    private sealed class TimeScreen(int bursts) : IFireworksScreen
    {
        private long _instructions, _delayMs;
        private int _pathDelays = -1;
        public readonly List<double> Starts = [], Rockets = [], Sparks = [];
        private double _rocketEnd;

        private double Now => _delayMs / 1000.0 + CotabFireworks.MachineTime(_instructions).TotalSeconds;

        public byte GetPixel(int x, int y) { Calls++; _instructions += CotabFireworks.PixelCallInstructions; return 1; }
        public void PutPixel(int x, int y, byte colour) { Calls++; _instructions += CotabFireworks.PixelCallInstructions; }
        public void Palette(byte register, byte value) { Calls++; _instructions += CotabFireworks.PixelCallInstructions; }
        public int Calls, Steps;

        public void Delay(int milliseconds)
        {
            _delayMs += milliseconds;
            if (milliseconds != CotabFireworks.PathDelay || _pathDelays < 0 || ++_pathDelays != CotabFireworks.PathSteps)
                return;
            Rockets.Add(Now - Starts[^1]); // the drawn path's last step
            _rocketEnd = Now;
            _pathDelays = -1;
        }

        public void Pass() => _instructions += CotabFireworks.PassInstructions;

        public void SetUp()
        {
            _instructions += CotabFireworks.SetupInstructions;
            Starts.Add(Now);
            _pathDelays = 0;
        }

        public void SparkStep() { Steps++; _instructions += CotabFireworks.StepInstructions; }

        public bool KeyPressed()
        {
            Sparks.Add(Now - _rocketEnd);
            return Starts.Count >= bursts;
        }

        public byte ReadKey() => 0x0D;
    }

    /// <summary>
    /// The pace the counts give against the DOSBox-X recordings (EGA, 3000 cycles, 60 frames a second; s117: 47 bursts,
    /// one every 3.05 s; s120: 48 bursts, one every 3.08 s, the rocket drawn for 0.91 s, the sparks on the screen for
    /// 0.73 s on average, 0.42 to 0.90 s). Seen from the drawn rocket's first step to the next one's, as the
    /// recordings are read.
    /// </summary>
    [Fact]
    public void The_counted_pace_is_the_recorded_one()
    {
        var screen = new TimeScreen(400);
        new CotabFireworks(1).Run(new TurboPascalRandom(1234), screen);
        var periods = screen.Starts.Zip(screen.Starts.Skip(1), (a, b) => b - a).ToList();
        Assert.InRange(periods.Average(), 3.00, 3.10);
        Assert.InRange(screen.Rockets.Average(), 0.90, 0.92);
        Assert.InRange(screen.Sparks.Average(), 0.73, 0.80); // with the last steps, whose sparks have left the picture
    }

    [OracleFact]
    public void Closing_loop_matches_tpov_00ac_09f4()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Doc.Value.RootElement.GetProperty("loop").EnumerateArray())
        {
            n++;
            var rnd = new TurboPascalRandom((uint)c.GetProperty("seed").GetInt64());
            var keys = new Queue<int>(c.GetProperty("keys").EnumerateArray().Select(e => e.GetInt32()));
            var screen = new LogScreen(c.GetProperty("surface").GetInt32(), keys, c.GetProperty("burstsBeforeKey").GetInt32());
            var f = new CotabFireworks((byte)c.GetProperty("video").GetInt32()) { UnsetKept = 0xEE };
            byte key = f.Run(rnd, screen);
            string id = $"loop #{n} video {c.GetProperty("video")}";
            if (key != c.GetProperty("key").GetInt32())
                fails.Add($"{id}: key {key}");
            if (rnd.Seed != (uint)c.GetProperty("seedAfter").GetInt64())
                fails.Add($"{id}: seed");
            if (FirstDiff(OracleLog(c), screen.Log) is { Length: > 0 } ld)
                fails.Add($"{id}: {ld}");
            // An extended key (a 0, then its scan code) costs one more burst than a plain key: one set-up per burst.
            int bursts = c.GetProperty("burstsBeforeKey").GetInt32() + 1 + (c.GetProperty("keys")[0].GetInt32() == 0 ? 1 : 0);
            if (screen.SetUps != bursts || screen.Steps < 26 * bursts)
                fails.Add($"{id}: {screen.SetUps} set-ups, {screen.Steps} steps for {bursts} bursts");
        }
        Assert.True(n >= 12, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void Recolour_matches_root_3853()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Doc.Value.RootElement.GetProperty("recolour").EnumerateArray())
        {
            n++;
            var rnd = new TurboPascalRandom((uint)c.GetProperty("seed").GetInt64());
            var data = Convert.FromHexString(c.GetProperty("data").GetString()!);
            byte[] B(string k) => c.GetProperty(k).EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            CotabRecolour.Recolour((byte)c.GetProperty("video").GetInt32(), data, c.GetProperty("rows").GetInt32(),
                c.GetProperty("width").GetInt32(), Convert.FromHexString(c.GetProperty("map").GetString()!), B("from"), B("to"),
                c.GetProperty("random").GetInt32() != 0, rnd);
            string id = $"recolour #{n} video {c.GetProperty("video")}";
            if (Convert.ToHexString(data) != c.GetProperty("out").GetString()!.ToUpperInvariant())
                fails.Add($"{id}: data");
            if (rnd.Seed != (uint)c.GetProperty("seedAfter").GetInt64())
                fails.Add($"{id}: seed");
            if (c.GetProperty("ds7761").GetInt32() != 0)
                fails.Add($"{id}: DS:7761 = {c.GetProperty("ds7761")}");
        }
        Assert.True(n >= 36, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(20)));
    }

    [Fact]
    public void Spirit_recolour_turns_about_a_quarter_red_each_draw_and_keeps_4_to_7_10_14()
    {
        var px = new byte[88 * 88];
        for (int i = 0; i < px.Length; i++)
            px[i] = (byte)(i % 16);
        var rnd = new TurboPascalRandom(7);
        CotabRecolour.Spirit(px, 88, 11, rnd);
        int red = px.Select((c, i) => (c, o: i % 16)).Count(p => p.c == 12 && p.o != 12);
        int changeable = px.Select((c, i) => i % 16).Count(o => o is not (4 or 5 or 6 or 7 or 10 or 14 or 12));
        Assert.InRange(red / (double)changeable, 0.2, 0.3);
        Assert.All(px.Select((c, i) => (c, o: i % 16)).Where(p => p.o is 4 or 5 or 6 or 7 or 10 or 14), p => Assert.Equal(p.o, p.c));
        for (int k = 0; k < 30; k++)
            CotabRecolour.Spirit(px, 88, 11, rnd);
        Assert.True(px.Select((c, i) => (c, o: i % 16)).Count(p => p.o is not (4 or 5 or 6 or 7 or 10 or 14) && p.c != 12) < 30);
    }

    [Fact]
    public void Fixed_rocket_puts_back_nothing_it_did_not_keep()
    {
        // The program's second step puts back its never-read local (original-bugs.md); the fix skips it.
        var rnd = new TurboPascalRandom(1);
        var screen = new LogScreen(0);
        var f = new CotabFireworks(1);
        short x = CotabFireworks.Origin, y = CotabFireworks.Origin, vx = 40, vy = -52;
        f.Path(true, CotabFireworks.PathSteps, ref x, ref y, ref vx, ref vy, rnd, screen);
        int puts = screen.Log.Count(l => l.StartsWith("put ")), gets = screen.Log.Count(l => l.StartsWith("get "));
        Assert.Equal(2 * gets, puts); // each drawn point: one read, one draw, one put back
        Assert.DoesNotContain(screen.Log, l => l.StartsWith("put ") && int.Parse(l.Split(' ')[3]) > 15);
        var faithful = new LogScreen(0);
        x = y = CotabFireworks.Origin; vx = 40; vy = -52;
        new CotabFireworks(1) { UnsetKept = 0xEE }.Path(true, CotabFireworks.PathSteps, ref x, ref y, ref vx, ref vy,
            new TurboPascalRandom(1), faithful);
        Assert.Contains("put 66 63 238", faithful.Log);
    }
}
