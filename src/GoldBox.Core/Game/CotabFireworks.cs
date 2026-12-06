using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The screen the end game's fireworks draw on: the BIOS pixel calls <c>tpov_00ac:0000</c> / <c>:0030</c> (INT 10h
/// AH = 0Ch write, 0Dh read, through <c>Intr</c> at <c>root:813b</c> with the registers at DS:4FE4: AL colour, CX x,
/// DX y, page 0; the program's screen is EGA mode 0Dh, 320 × 200), the palette call of the flash <c>:0068</c> (INT 10h
/// AX = 1000h, BL register, BH value), the CRT unit's Delay (<c>root:868c</c>), KeyPressed (<c>root:86eb</c>) and
/// ReadKey (<c>root:86fd</c>).
/// </summary>
public interface IFireworksScreen
{
    byte GetPixel(int x, int y);
    void PutPixel(int x, int y, byte colour);
    void Palette(byte register, byte value);
    void Delay(int milliseconds);
    bool KeyPressed();
    byte ReadKey();

    /// <summary>
    /// One pass of <c>:09f4</c>'s loop that fired no burst (a Random(10000) draw only; no Delay: its time is the
    /// machine's, <see cref="CotabFireworks.PassInstructions"/>).
    /// </summary>
    void Pass();

    /// <summary><c>:00b8</c> done (the Real maths of 3 groups and 120 sparks; <see cref="CotabFireworks.SetupInstructions"/>).</summary>
    void SetUp();

    /// <summary>
    /// One spark step <c>:04f7</c> drawn (no Delay in it: its time is the machine's,
    /// <see cref="CotabFireworks.StepInstructions"/> and <see cref="CotabFireworks.PixelCallInstructions"/> per pixel call).
    /// </summary>
    void SparkStep();
}

/// <summary>
/// Curse's closing fireworks over BIGPIC 122, <c>tpov_00ac:09f4</c> and its routines (read s116), ported whole:
/// <list type="bullet">
/// <item><c>:09f4</c> <see cref="Run"/>: GetMem 0xAC8 (3 groups × 40 sparks × 0x17 bytes) at DS:4AE6; until a key
/// (DS:4AFA): Random(10000), and only a 0 fires a burst (<see cref="CotabEndBursts.Launch"/>); after the burst
/// KeyPressed and, when a key waits, ReadKey into DS:4AFA (<c>:0b45</c>–<c>:0b5d</c>). The CRT unit's ReadKey
/// (<c>root:86fd</c>) answers 0 for an extended key and keeps its scan code in DS:8CBF, which makes KeyPressed
/// (<c>root:86eb</c>) true: the 0 keeps the loop going and the KeyPressed after the next burst reads the scan code
/// and ends it, so an arrow or function key ends the fireworks one burst later than any other key (an original bug;
/// the Client's screen never answers 0: docs/re/original-bugs.md, "An arrow key ends the fireworks a burst late");
/// then FreeMem.</item>
/// <item>A burst: x = y = 0x41, the speeds; the path <c>:085e(0, 60, …)</c> worked out without drawing (its 60
/// Delay(15) still run); <c>:00b8</c> sets the sparks up at its end; the speeds put back, x = y = 0x41, the path again
/// drawn <c>:085e(1, 60, …)</c>; then <c>:079b</c>: DS:4AEA + 1 spark steps <c>:04f7</c> and the picture put back under
/// every spark.</item>
/// </list>
/// Pixel coordinates are the screen's (BIGPIC 122 lies at (8, 8)); a spark is drawn only while 8 &lt; y &lt; 0x41.
/// Matched with the program under unicorn (<c>tools/scripts/cotab_endgame_oracle.py</c>; CotabFireworksProgramTests).
/// </summary>
public sealed class CotabFireworks
{
    /// <summary>A spark record (0x17 bytes; record (g, s) at DS:4AE6 + g·0x398 + s·0x17 − 0x3AF).</summary>
    public sealed class Spark
    {
        /// <summary>+0 / +2: the pixel drawn; +4 / +6: the next one (<c>:04f7</c>'s first loop).</summary>
        public short X, Y, NextX, NextY;

        /// <summary>+8 / +0A: the position × 32; +0C / +0E: the speed (× 32 per step).</summary>
        public short FixX, FixY, SpeedX, SpeedY;

        /// <summary>+10: the stage 1..5 (the colour DS:4AEB + 5(g − 1) + stage − 1).</summary>
        public byte Stage;

        /// <summary>+11: the picture's pixel under the spark.</summary>
        public byte Saved;

        /// <summary>
        /// +12..+16: the step after which stage k + 1 goes to k + 2 (+12 = 1; +13 = Random(7) + c − 4; +14 =
        /// Random(11) + c + 15 − 6; +15 = life − Random(7); +16 never set: <c>:00b8</c> copies it to itself, and it is
        /// read only with the stage at 5, where the test fails anyway).
        /// </summary>
        public readonly byte[] Thresholds = new byte[5];

        /// <summary>The 23 bytes of the record (+16 as <see cref="Thresholds"/>[4]).</summary>
        public byte[] ToBytes()
        {
            var b = new byte[0x17];
            void W(int at, short v) { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); }
            W(0, X); W(2, Y); W(4, NextX); W(6, NextY); W(8, FixX); W(0xA, FixY); W(0xC, SpeedX); W(0xE, SpeedY);
            b[0x10] = Stage;
            b[0x11] = Saved;
            Thresholds.CopyTo(b, 0x12);
            return b;
        }
    }

    public const int Groups = 3;
    public const int SparksPerGroup = 40;

    /// <summary>The rocket's path steps (<c>:085e</c>'s second argument) and start (DS:4AFF / 4B01).</summary>
    public const int PathSteps = 0x3C;
    public const short Origin = 0x41;

    /// <summary>The Delay of each path step (<c>root:868c(15)</c>).</summary>
    public const int PathDelay = 15;

    /// <summary><c>:00b8</c>'s angle factor: the Real at <c>:023e</c> (CX 0xDC83, SI 0xCF80, DI 0x490F), about 6.28318.</summary>
    public static readonly Real48 AngleFactor = new(0xDC83, 0xCF80, 0x490F);

    /// <summary>The Real 16 of the spark speeds (CX 0x0085).</summary>
    public static readonly Real48 Sixteen = new(0x0085, 0, 0);

    /// <summary>
    /// The fireworks' pace. The unit calls Delay (<c>root:868c</c>) only in the rocket's path (15 ms a step, <c>:0957</c>)
    /// and the flash (1 ms, <c>:0081</c> / <c>:00a6</c>): the empty passes, <c>:00b8</c> and the spark steps run as fast
    /// as the machine does. The counts below are the instructions the program executes (counted under unicorn, s117:
    /// 12 bursts, 483 spark steps, the step fit's rms 131 instructions), and the Client plays them at
    /// <see cref="InstructionsPerMillisecond"/>, DOSBox-X's 3000 cycles (the project's test setting). Checked against
    /// DOSBox-X (EGA, 3000 cycles, 47 and 48 bursts recorded at 60 frames a second, s117 and s120): a burst every 3.05
    /// and 3.08 s on average, the drawn rocket 0.90 s (60 × 15 ms), the sparks 0.73 s (docs/re/cotab-ecl.md §5b).
    /// </summary>
    public static int InstructionsPerMillisecond { get; set; } = 3000;

    /// <summary>One empty pass of <c>:09f4</c> (Random(10000) and the compare): about 10,000 come between bursts.</summary>
    public const int PassInstructions = 43;

    /// <summary><c>:00b8</c> (mean; a pause of about a third of a second before the rocket is drawn).</summary>
    public const int SetupInstructions = 986_860;

    /// <summary>One spark step <c>:04f7</c> without its pixel calls (four loops over 120 records).</summary>
    public const int StepInstructions = 16_738;

    /// <summary>The caller's loop round one BIOS pixel or palette call (the step fit's slope, counted under unicorn).</summary>
    public const int PixelCallerInstructions = 34;

    /// <summary>
    /// Turbo Pascal's <c>Intr</c> (<c>root:813b</c>, the Dos unit at paragraph 0x813) for one call, counted under
    /// unicorn with an IRET as the handler (s125, <c>cotab_endgame_oracle.py --intr</c>): 39 instructions up to the
    /// far return into the interrupt's vector and 29 from the return frame it pushed (its own segment : 0x45).
    /// </summary>
    public const int IntrInstructions = 68;

    /// <summary>
    /// What DOSBox-X charges for its own INT 10h per call at 3000 cycles: the emulator's BIOS and the time it takes
    /// for the video ports are not in the program, so this part is measured (decided s119: the fireworks keep
    /// DOSBox-X's pace). 81 − <see cref="IntrInstructions"/>: 81 for <c>Intr</c> and the BIOS together gives the
    /// recorded pace, a burst every 3.05 s (s117) and 3.08 s (s120) and the sparks on the screen for 0.73 s (s120);
    /// a burst makes about 14,300 calls. s117's 71 gave a burst every 3.00 s and sparks 6% short of the recording.
    /// </summary>
    public const int BiosCallInstructions = 13;

    /// <summary>One BIOS pixel or palette call: the caller's loop, <c>Intr</c> and DOSBox-X's INT 10h (115).</summary>
    public const int PixelCallInstructions = PixelCallerInstructions + IntrInstructions + BiosCallInstructions;

    /// <summary>The time the reference machine takes for <paramref name="instructions"/>.</summary>
    public static TimeSpan MachineTime(long instructions) =>
        TimeSpan.FromTicks(instructions * TimeSpan.TicksPerMillisecond / InstructionsPerMillisecond);

    /// <summary>The video byte DS:5000 (0 CGA, 1 EGA, 2 Tandy): the spark colours and the flash.</summary>
    public byte Video { get; }

    /// <summary>The records, [group, spark] from 0.</summary>
    public Spark[,] Sparks { get; } = new Spark[Groups, SparksPerGroup];

    /// <summary>DS:4AEA: the longest life of the three groups (the step count of <c>:079b</c> is this + 1).</summary>
    public byte Life { get; private set; }

    /// <summary>DS:4AEB..4AF9: five colours per group, by stage.</summary>
    public byte[] Colours { get; } = new byte[15];

    /// <summary>
    /// What <c>:085e</c>'s kept pixel (its local [bp−0xB]) holds before its first read. The program sets it only once the
    /// rocket's previous point is in range, but the first point (0x41, 0x41) is not, so its second step puts back a
    /// value it never read: whatever the stack held there, which in <c>:09f4</c>'s loop is the pixel the last burst's
    /// rocket kept last (the same stack slot; nothing else writes it between) and before the first burst whatever the
    /// end game's earlier calls left (an original bug: a stray pixel at the rocket's first point, (66..67, 63), each
    /// burst). Null (the default): fixed, nothing put back until a pixel was kept (original-bugs.md). A value: the
    /// program's behaviour, this value before the first burst (the oracle's stack holds 0xEE).
    /// </summary>
    public byte? UnsetKept { get; init; }

    public CotabFireworks(byte video)
    {
        Video = video;
        for (int g = 0; g < Groups; g++)
            for (int s = 0; s < SparksPerGroup; s++)
                Sparks[g, s] = new Spark();
    }

    /// <summary>
    /// <c>:0068</c>: the flash. EGA: palette register 9 := colour 15's value (<c>root:43a2(9, 15)</c>: a value of 8 or
    /// more gets 8 added, the mode's intensity bit), Delay(1), register 9 back to 9's; Tandy (<c>root:43df</c>) the same
    /// without the + 8; CGA nothing.
    /// </summary>
    public static void Flash(IFireworksScreen screen, byte video)
    {
        if (video == 1)
        {
            screen.Palette(9, 15 + 8);
            screen.Delay(1);
            screen.Palette(9, 9 + 8);
        }
        else if (video == 2)
        {
            screen.Palette(9, 15);
            screen.Delay(1);
            screen.Palette(9, 9);
        }
    }

    private static bool InRange(short y) => y > 8 && y < 0x41;

    /// <summary>
    /// <c>:085e(draw, steps, var x, var y, var vx, var vy)</c>: the rocket. Positions × 32; each step x += vx,
    /// y += vy + 1, then vy += 1; drawing (<paramref name="draw"/>), the old point is put back and the new one kept and
    /// drawn in Random(7) + 8, only when the <b>old</b> y is in range; Delay(15) each step in both modes. After the
    /// steps the last point is put back (drawing) and one more step is taken without drawing or delay.
    /// </summary>
    public void Path(bool draw, int steps, ref short x, ref short y, ref short vx, ref short vy, TurboPascalRandom random,
        IFireworksScreen screen)
    {
        if (draw)
            Flash(screen, Video);
        short fx = (short)(x << 5), fy = (short)(y << 5);
        byte kept = _staleKept ?? UnsetKept ?? 0;
        bool hasKept = UnsetKept is not null;
        if (draw && InRange(y))
        {
            kept = screen.GetPixel(x, y);
            hasKept = true;
        }
        short nx, ny;
        for (int i = 1; i <= (ushort)steps; i++)
        {
            fx += vx;
            fy = (short)(fy + vy + 1);
            nx = (short)(fx / 32);
            ny = (short)(fy / 32);
            vy++;
            if (draw && InRange(y))
            {
                if (hasKept)
                    screen.PutPixel(x, y, kept);
                kept = screen.GetPixel(nx, ny);
                hasKept = true;
                screen.PutPixel(nx, ny, (byte)(random.Next(7) + 8));
            }
            screen.Delay(PathDelay);
            x = nx;
            y = ny;
        }
        if (draw && InRange(y) && hasKept)
            screen.PutPixel(x, y, kept);
        fx += vx;
        fy = (short)(fy + vy + 1);
        nx = (short)(fx / 32);
        ny = (short)(fy / 32);
        vy++;
        x = nx;
        y = ny;
        if (UnsetKept is not null)
            _staleKept = kept;
    }

    /// <summary>The program's kept pixel left from the last <see cref="Path"/> (the same stack slot in <c>:09f4</c>'s loop).</summary>
    private byte? _staleKept;

    private static Real48 Angle(TurboPascalRandom random) =>
        TurboPascalReal.Mul(TurboPascalReal.Random(random), AngleFactor);

    /// <summary>
    /// <c>:00b8(x, y, vx, vy, var sizes)</c>: DS:4AEA := 0, the colours DS:4AEB..4AF9 := 1, then per group g (1..3) its
    /// colours (CGA: 2 3 3 3 2 when its size byte is above 1; else 15 when above 1, 15, size + 8 when above 1, size, 1),
    /// life := Random(20) + 25 (DS:4AEA := the largest), c := Random(5) + 5, two angles a1, a2 = Random × the factor,
    /// the group speed (vx + Trunc(r·cos a1·cos a2), vy + Trunc(r'·sin a1·cos a2)) with r, r' = Random(10) + 24 drawn
    /// after the angles, and 40 sparks, each with its own a1, a2 and speed (group speed + Trunc(cos a1 · 16 · cos a2),
    /// … sin a1 …), stage 1, its thresholds and the pixel under (x, y).
    /// </summary>
    public void Setup(short x, short y, short vx, short vy, ReadOnlySpan<byte> sizes, TurboPascalRandom random,
        IFireworksScreen screen)
    {
        Life = 0;
        Colours.AsSpan().Fill(1);
        for (int g = 0; g < Groups; g++)
        {
            int c0 = g * 5;
            byte size = sizes[g];
            if (Video == 0)
            {
                if (size > 1)
                {
                    Colours[c0] = 2;
                    Colours[c0 + 1] = 3;
                    Colours[c0 + 2] = 3;
                    Colours[c0 + 3] = 3;
                    Colours[c0 + 4] = 2;
                }
            }
            else
            {
                if (size > 1)
                    Colours[c0] = 0x0F;
                Colours[c0 + 1] = 0x0F;
                if (size > 1)
                    Colours[c0 + 2] = (byte)(size + 8);
                Colours[c0 + 3] = size;
                Colours[c0 + 4] = 1;
            }
            byte life = (byte)(random.Next(20) + 25);
            if (Life < life)
                Life = life;
            byte c = (byte)(random.Next(5) + 5);
            byte c15 = (byte)(c + 15);
            var a1 = Angle(random);
            var a2 = Angle(random);
            short gx = GroupSpeed(vx, TurboPascalReal.Cos(a1), TurboPascalReal.Cos(a2), random);
            short gy = GroupSpeed(vy, TurboPascalReal.Sin(a1), TurboPascalReal.Cos(a2), random);
            for (int s = 0; s < SparksPerGroup; s++)
            {
                var k = Sparks[g, s];
                a1 = Angle(random);
                a2 = Angle(random);
                k.X = x;
                k.Y = y;
                k.FixX = (short)(x << 5);
                k.FixY = (short)(y << 5);
                k.SpeedX = (short)(gx + TurboPascalReal.Trunc(TurboPascalReal.Mul(
                    TurboPascalReal.Mul(TurboPascalReal.Cos(a1), Sixteen), TurboPascalReal.Cos(a2))));
                k.SpeedY = (short)(gy + TurboPascalReal.Trunc(TurboPascalReal.Mul(
                    TurboPascalReal.Mul(TurboPascalReal.Sin(a1), Sixteen), TurboPascalReal.Cos(a2))));
                k.Stage = 1;
                k.Thresholds[0] = 1;
                k.Thresholds[1] = (byte)(random.Next(7) + c - 4);
                k.Thresholds[2] = (byte)(random.Next(11) + c15 - 6);
                k.Thresholds[3] = (byte)(life - random.Next(7));
                k.Saved = screen.GetPixel(k.X, k.Y);
            }
        }
    }

    /// <summary>The group speed: <paramref name="v"/> + Trunc((Random(10) + 24) · <paramref name="f1"/> · <paramref name="f2"/>).</summary>
    private static short GroupSpeed(short v, Real48 f1, Real48 f2, TurboPascalRandom random)
    {
        var r = TurboPascalReal.FromLongint(random.Next(10) + 0x18);
        return (short)(v + TurboPascalReal.Trunc(TurboPascalReal.Mul(TurboPascalReal.Mul(r, f1), f2)));
    }

    /// <summary>
    /// <c>:04f7</c>, step <paramref name="t"/> (1 .. DS:4AEA + 1, <c>:079b</c>'s loop byte): by group then spark, the
    /// position += speed, the next pixel = position / 32 (truncated), vy += 1 when t mod 6 = 0, vx one nearer 0, the stage
    /// up by one when its threshold is below t (to 5 at most); then, by spark then group, the old pixels put back
    /// (8 &lt; y &lt; 0x41), the new ones taken and kept, and drawn in the group's stage colour; the flash when the first
    /// spark is at stage 2.
    /// </summary>
    public void Step(byte t, IFireworksScreen screen)
    {
        int m = t % 6;
        for (int g = 0; g < Groups; g++)
            for (int s = 0; s < SparksPerGroup; s++)
            {
                var k = Sparks[g, s];
                k.FixX += k.SpeedX;
                k.FixY += k.SpeedY;
                k.NextX = (short)(k.FixX / 32);
                k.NextY = (short)(k.FixY / 32);
                if (m == 0)
                    k.SpeedY++;
                if (k.SpeedX > 0)
                    k.SpeedX--;
                else if (k.SpeedX < 0)
                    k.SpeedX++;
                if (k.Thresholds[k.Stage - 1] < t && k.Stage < 5)
                    k.Stage++;
            }
        for (int s = 0; s < SparksPerGroup; s++)
            for (int g = 0; g < Groups; g++)
            {
                var k = Sparks[g, s];
                if (InRange(k.Y))
                    screen.PutPixel(k.X, k.Y, k.Saved);
            }
        for (int s = 0; s < SparksPerGroup; s++)
            for (int g = 0; g < Groups; g++)
            {
                var k = Sparks[g, s];
                k.X = k.NextX;
                k.Y = k.NextY;
                if (InRange(k.Y))
                    k.Saved = screen.GetPixel(k.X, k.Y);
            }
        for (int s = 0; s < SparksPerGroup; s++)
            for (int g = 0; g < Groups; g++)
            {
                var k = Sparks[g, s];
                if (InRange(k.Y))
                    screen.PutPixel(k.X, k.Y, Colours[g * 5 + k.Stage - 1]);
            }
        if (Sparks[0, 0].Stage == 2)
            Flash(screen, Video);
        screen.SparkStep();
    }

    /// <summary><c>:079b</c>: steps 1 .. DS:4AEA + 1 (<see cref="Step"/>), then every spark in range put back.</summary>
    public void Burst(IFireworksScreen screen)
    {
        byte last = (byte)(Life + 1);
        for (int t = 1; t <= last; t++)
            Step((byte)t, screen);
        for (int s = 0; s < SparksPerGroup; s++)
            for (int g = 0; g < Groups; g++)
            {
                var k = Sparks[g, s];
                if (InRange(k.Y))
                    screen.PutPixel(k.X, k.Y, k.Saved);
            }
    }

    /// <summary>
    /// <c>:09f4</c>: passes until a key; returns the key byte left in DS:4AFA. <paramref name="burst"/> is told when
    /// each burst begins (with the launch). <paramref name="maxPasses"/> stops a headless run (null: none).
    /// </summary>
    public byte Run(TurboPascalRandom random, IFireworksScreen screen, Action<CotabEndBursts.Burst>? burst = null,
        long? maxPasses = null)
    {
        byte key = 0;
        long passes = 0;
        while (key == 0)
        {
            if (maxPasses is { } max && passes++ >= max)
                break;
            var b = CotabEndBursts.Launch(random);
            if (b is null)
            {
                screen.Pass();
                continue;
            }
            burst?.Invoke(b);
            short x = Origin, y = Origin, vx = (short)b.SpeedX, vy = (short)b.SpeedY;
            Path(false, PathSteps, ref x, ref y, ref vx, ref vy, random, screen);
            Setup(x, y, (short)b.SpeedX, vy, b.Sizes, random, screen);
            screen.SetUp();
            short x2 = Origin, y2 = Origin, vx2 = (short)b.SpeedX, vy2 = (short)b.SpeedY;
            Path(true, PathSteps, ref x2, ref y2, ref vx2, ref vy2, random, screen);
            Burst(screen);
            if (screen.KeyPressed())
                key = screen.ReadKey();
        }
        return key;
    }
}
