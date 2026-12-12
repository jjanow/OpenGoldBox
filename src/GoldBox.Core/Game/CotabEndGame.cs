using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Core.Game;

/// <summary>
/// Text through <c>root:5178</c> in the window (1, 17)–(38, 22), colour 10: the unit constant at
/// <c>tpov_00ac</c>:<paramref name="Offset"/> (a Pascal string; GAME.OVR <see cref="CotabEndGame.TextFileOffset"/>).
/// <paramref name="ClearFirst"/>: the window is cleared and the text starts at its top left; otherwise it goes on where
/// the last one stopped (the pages are one flowed text cut into constants).
/// </summary>
public sealed record CotabEndText(ushort Offset, bool ClearFirst) : EndGameStep;

/// <summary>
/// The row-24 key line <c>root:561a</c> (PoR START 0x7C85: row blanked, constant <c>:0d5b</c> in colour 13, one key
/// waited for). <paramref name="ClearRow"/>: then <c>tpov_0104:07ee</c> (PoR 0x2CFCA) clears row 24; after the first
/// page the program does not, so the line stays up through the second page.
/// </summary>
public sealed record CotabEndKey(bool ClearRow) : EndGameStep;

/// <summary>
/// <c>tpov_00ac:0b79(loops, pic, 3, 3)</c>: <c>PIC&lt;disk&gt;</c> block <paramref name="Pic"/> loaded into a set of
/// its own, its frames drawn at cell (3, 3) in turn on the clock (each held its own delay), <paramref name="Loops"/>
/// passes; the last frame stays. The set is then freed (<c>tpov_0110:0556</c>), which sets DS:72A4 := 0xFF.
/// <paramref name="AreaFlag"/>: area word 0x3FE ($4CFF) is 1 while it plays and 0 after (only for block 0x4D). Its
/// readers (s115): the PIC frame draw <c>tpov_0110:000a</c> (<c>:0019</c>, <c>:002b</c>), which with $4CFF ≠ 0 first
/// recolours the frame through <c>root:3853(frame, 1, 0, DS:0AAA, DS:0A9A)</c>: each colour i of DS:0A9A (0..15) goes to
/// DS:0AAA[i] (<see cref="CotabEndGame.SpiritRecolour"/>), a pixel at a time with chance 1 in 4 (Random(4) = 0, the
/// "1" argument), then draws it through the buffer (<c>root:2c23</c>, <c>:3548</c>) instead of <c>root:3347</c>; and the
/// menu wait <c>tpov_0104:03d8</c>, which animates the loaded PIC while $4CFF ≠ 0 (<c>:0511</c>) and then steps a frame
/// on every pass, not on its delay (<c>:058a</c>), and clears $4CFF when a key is chosen (<c>:07b7</c>). The
/// Client draws the recolour (s173 read: stale line; <c>CotabRecolouredPicture</c> in the Client runs
/// <see cref="CotabRecolour.Spirit"/> once per draw of the loop).
/// </summary>
public sealed record CotabEndAnimation(byte Pic, int Loops, bool AreaFlag) : EndGameStep;

/// <summary>
/// <c>tpov_0110:05d8(0x41, 0x41)</c> and <c>:06dc(1, 3, 3)</c>: HEAD and BODY block <paramref name="Block"/> (DS:7288 /
/// DS:728D, read only when not the loaded ones) drawn together at cell (3, 3), as a close-up.
/// </summary>
public sealed record CotabEndHeadBody(byte Block) : EndGameStep;

/// <summary>The big-picture load <c>tpov_0110:080c</c>(<paramref name="Id"/>) and draw <c>:087a</c> (<see cref="CotabPictures"/>).</summary>
public sealed record CotabEndBigPicture(byte Id) : EndGameStep;

/// <summary>
/// <c>tpov_00ac:09f4</c>: the closing loop until a key (DS:4AFA) over the big picture, read s115. Each pass draws
/// Random(10000); only a 0 fires (<see cref="Launch"/>): the rocket <c>:085e(0, 60, …)</c> from (0x41, 0x41) (60
/// steps, each a <c>root:868c(15)</c> wait), the burst set-up <c>:00b8</c> at its end, the same path again with the
/// sparks <c>:085e(1, 60, …)</c>, then <c>:079b</c> puts the picture back under every spark. The key is polled
/// (<c>root:86eb</c>, read <c>:86fd</c>) <b>only after a burst</b> (<c>:0b45</c>), so a key waits for the next burst
/// to end. The rocket and spark drawing (<c>:0000</c>, <c>:0030</c>, <c>:04f7</c>) and <c>:00b8</c>'s Real (6-byte)
/// trigonometry are ported in <see cref="CotabFireworks"/> (read s116; tests <c>CotabFireworksProgramTests</c>).
/// </summary>
public sealed record CotabEndBursts : EndGameStep
{
    /// <summary>The steps of each rocket path <c>:085e</c> (the second argument).</summary>
    public const int PathSteps = 0x3C;

    /// <summary>The start cell of every rocket (DS:4AFF, DS:4B01), in <c>:085e</c>'s units (× 32 inside).</summary>
    public const int Origin = 0x41;

    /// <summary>
    /// One pass of <c>09f4</c>'s loop on <paramref name="random"/> (Turbo Pascal's Random, in the program's order):
    /// null when Random(10000) ≠ 0 (no burst; 1 draw). Else DS:4AFB..4AFD := 1, the group count DS:4B0B :=
    /// Random(2) + 1, each group's size Random(5) + 2 into DS:4AFB + i, then the speeds DS:4B03 := Random(20) + 35 and
    /// DS:4B05 := −(Random(5) + 50). The rest of the burst draws from the same generator (<c>:00b8</c>, <c>:085e</c>'s
    /// colours): <see cref="CotabFireworks"/>.
    /// </summary>
    public static Burst? Launch(Ecl.TurboPascalRandom random)
    {
        if (random.Next(10000) != 0)
            return null;
        var sizes = new byte[] { 1, 1, 1 }; // root:aa42(1, 3, DS:4AFB)
        int groups = random.Next(2) + 1;
        for (int i = 0; i < groups; i++)
            sizes[i] = (byte)(random.Next(5) + 2);
        int dx = random.Next(20) + 35;
        int dy = -(random.Next(5) + 50);
        return new Burst(groups, sizes, dx, dy);
    }

    /// <summary>
    /// A launch: <paramref name="Groups"/> (DS:4B0B, 1–2), the three group bytes DS:4AFB..4AFD (<paramref name="Sizes"/>:
    /// 2–6 for a group, 1 for none; <c>:00b8</c> sets a group up only when its byte is above 1), the speeds DS:4B03 /
    /// DS:4B05.
    /// </summary>
    public sealed record Burst(int Groups, byte[] Sizes, int SpeedX, int SpeedY);
}

/// <summary>
/// Curse of the Azure Bonds DOS v1.3: the end game, <c>tpov_00ac:111c</c>, run by PROGRAM 8 (<c>tpov_003c:30fe</c>)
/// before the HP / status writes, the hall's <c>tpov_00a7:01cc</c>, the save question and the halt (cotab-ecl.md section 6,
/// section 5b "The end game"). Read s114 from the program; the texts are the unit's constants (never copied here).
/// </summary>
public static class CotabEndGame
{
    /// <summary>The interface state DS:4FD3 while it runs (DS:4FD4 keeps the old one, put back before the redraw).</summary>
    public const byte InterfaceState = 7;

    /// <summary>GAME.OVR offset of <c>tpov_00ac:0000</c> (the unit's constants are read from there).</summary>
    public const int UnitFileOffset = 0x265C6 - 0xC87;

    /// <summary>GAME.OVR file offset of the constant <c>tpov_00ac</c>:<paramref name="offset"/>.</summary>
    public static int TextFileOffset(ushort offset) => UnitFileOffset + offset;

    /// <summary>The Pascal string at <c>tpov_00ac</c>:<paramref name="offset"/> of <paramref name="gameOvr"/>, or null past its end.</summary>
    public static string? Text(ReadOnlySpan<byte> gameOvr, ushort offset)
    {
        int at = TextFileOffset(offset);
        if (at < 0 || at >= gameOvr.Length || at + 1 + gameOvr[at] > gameOvr.Length)
            return null;
        return System.Text.Encoding.Latin1.GetString(gameOvr.Slice(at + 1, gameOvr[at]));
    }

    /// <summary>The PIC block of the third animation's loop count: byte((10 − DS:4FC2) × 2).</summary>
    public static int SpiritLoops(int gameSpeed) => (byte)((10 - gameSpeed) * 2);

    /// <summary>GAME.OVR offset of <c>tpov_003c:0000</c> (PROGRAM's unit; <c>bin/cotabaddr tpov_003c:30db</c> = 0x39E4).</summary>
    public const int ProgramUnitFileOffset = 0x39E4 - 0x30DB;

    /// <summary>
    /// The save question's constant <c>tpov_003c:30db</c>, asked through <c>tpov_0104:11e4(0xF, 10, 0xD, text)</c> after
    /// the hall's <c>tpov_00a7:01cc</c>; on Y the save writer <c>tpov_00a1:3f5e</c> (its slot menu, then the files).
    /// </summary>
    public const ushort SaveQuestionOffset = 0x30DB;

    /// <summary>The save question's text from <paramref name="gameOvr"/>, or null past its end.</summary>
    public static string? SaveQuestion(ReadOnlySpan<byte> gameOvr)
    {
        int at = ProgramUnitFileOffset + SaveQuestionOffset;
        if (at >= gameOvr.Length || at + 1 + gameOvr[at] > gameOvr.Length)
            return null;
        return System.Text.Encoding.Latin1.GetString(gameOvr.Slice(at + 1, gameOvr[at]));
    }

    /// <summary>
    /// How long <c>tpov_00ac:0b79</c> keeps the program in its loop: <paramref name="loops"/> passes over the frames, each
    /// frame redrawn until the DOS clock has moved <b>more than</b> (DS:4FC2 + 3) × its delay hundredths since the last
    /// change (<c>:0c11</c>–<c>:0c4c</c>: (speed + 3) × the frame's dword delay through <c>root:9982</c>, then jg / ja), the
    /// rule of PoR's end game (<see cref="EndGame.FrameTime"/>). No key is read meanwhile (keys wait in the BIOS buffer).
    /// The loop stops as the pass count reaches <paramref name="loops"/> (the last frame stays up). It is a do-while
    /// tested after each redraw: a loop count of 0 (byte((10 − speed) × 2) at speed 10) stops after the first frame's
    /// first draw, with no wait. The clock is first read before the picture set is loaded (<c>:0b8c</c>, then the load
    /// <c>tpov_0110:0103</c>), so the first frame's hold runs from before the load: a load longer than the hold (1.6 s
    /// for block 0x4A and 1.1 s for 0x4B in DOSBox-X at 3000 cycles, against holds of 0.35 s and less) leaves the frame
    /// up for two draws only (0.05–0.06 s, s125), a shorter one for the rest of the hold. The load's time is the
    /// machine's (disk and unpacking) and is not copied (decisions.md s126, rule b): here the load takes no time and
    /// the first frame keeps its whole hold, as every other frame.
    /// </summary>
    public static TimeSpan AnimationTime(int gameSpeed, IReadOnlyList<uint> delays, int loops)
    {
        if (delays.Count == 0 || loops == 0)
            return TimeSpan.Zero;
        int passes = loops;
        var one = TimeSpan.Zero;
        foreach (var d in delays)
            one += EndGame.FrameTime(gameSpeed, d);
        return one * passes;
    }

    /// <summary>
    /// One pass of <c>0b79</c> over the spirit (block 0x4D: one frame, delay 0, $4CFF set): the frame recoloured
    /// (<c>root:3853</c>) and drawn through the buffer, about 2.4 million instructions, 0.82 s at DOSBox-X's 3000 cycles
    /// (measured s122: 12 passes at speed 4, a change every 0.82 s, 10.2 s in all). Machine time, kept at the
    /// 3000-cycle pace as the fireworks' (user, s123).
    /// </summary>
    public static readonly TimeSpan SpiritPassTime = TimeSpan.FromMilliseconds(820);

    /// <summary>
    /// DS:0AAA, the target colours of the $4CFF recolour (<c>root:3853</c> from DS:0A9A = 0..15): colours 0–3, 8, 9, 11–13
    /// and 15 become 12 (light red); 4–7, 10 and 14 stay.
    /// </summary>
    public static ReadOnlySpan<byte> SpiritRecolour => [0x0C, 0x0C, 0x0C, 0x0C, 0x04, 0x05, 0x06, 0x07, 0x0C, 0x0C, 0x0A, 0x0C, 0x0C, 0x0C, 0x0E, 0x0C];

    /// <summary>The big picture of the closing scene, BIGPIC 122.</summary>
    public const byte FinalBigPicture = 0x7A;

    /// <summary>The QoL key wait after page 4 (<see cref="Steps"/>): the program's key line, row 24 cleared after.</summary>
    public static readonly CotabEndKey PageWait = new(true);

    private static IEnumerable<EndGameStep> Page(bool waitAfter, params ushort[] texts)
    {
        for (int i = 0; i < texts.Length; i++)
            yield return new CotabEndText(texts[i], i == 0);
        if (waitAfter)
            yield return new CotabEndKey(true);
    }

    /// <summary>
    /// The steps of <c>tpov_00ac:111c</c> at game speed DS:4FC2 = <paramref name="gameSpeed"/>, in the program's order.
    /// The program waits for a key after pages 1, 2, 3 and 5 and ends the fireworks of page 6 on a key; only page 4
    /// (the spirit's) is timed: it stands for the spirit's passes (about 10 s at speed 4) and page 5 then replaces it.
    /// <paramref name="pagesWait"/> (QoL, not the program's; user s126, docs/qol-plan.md "The ending's pages"): page 4
    /// waits for a key as well, after the spirit's last pass (<see cref="PageWait"/>).
    /// </summary>
    public static IReadOnlyList<EndGameStep> Steps(int gameSpeed, bool pagesWait = false)
    {
        var s = new List<EndGameStep>();
        s.AddRange(Page(false, 0x0C87, 0x0CB6, 0x0CEB, 0x0D21));
        s.Add(new CotabEndKey(false));
        s.AddRange(Page(false, 0x0D76, 0x0DA7, 0x0DE0, 0x0E15));
        s.Add(new CotabEndAnimation(0x4A, 1, false));
        s.Add(new CotabEndKey(true));
        s.AddRange(Page(false, 0x0E4F, 0x0E81, 0x0EBB, 0x0EF2));
        s.Add(new CotabEndAnimation(0x4B, 1, false));
        s.Add(new CotabEndKey(true));
        s.AddRange(Page(false, 0x0EFF, 0x0F2D, 0x0F62, 0x0F95));
        s.Add(new CotabEndAnimation(0x4D, SpiritLoops(gameSpeed), true));
        if (pagesWait)
            s.Add(PageWait);
        s.Add(new CotabEndHeadBody(0x41));
        s.AddRange(Page(true, 0x0F9B, 0x0FC2, 0x0FF7, 0x102A));
        s.Add(new CotabEndBigPicture(FinalBigPicture));
        s.AddRange(Page(false, 0x104E, 0x1083, 0x10BE, 0x10F4));
        s.Add(new CotabEndBursts());
        return s;
    }

    /// <summary>
    /// The state the steps leave on <paramref name="m"/> (what Core models): DS:4FD3 := 7 at the start (DS:4FD4 := the
    /// old mode); each animation frees its set (DS:72A4 := 0xFF); the head + body load leaves DS:72A4 alone (other
    /// ids, DS:7288 / 728D); BIGPIC 122 loaded and drawn; DS:4FD3 := DS:4FD4 at the end (the caller then runs the
    /// redraw <c>tpov_00ed:2a29</c>).
    /// </summary>
    public static void Begin(EclMemory m)
    {
        m.PreviousGameMode = m.GameMode; // DS:4FD4 := DS:4FD3
        m.GameMode = InterfaceState;
    }

    /// <summary>One step's effect on Curse's picture state (<see cref="Begin"/>).</summary>
    public static void Apply(EclMemory m, EndGameStep step)
    {
        switch (step)
        {
            case CotabEndAnimation:
                CotabPictures.Freed(m); // tpov_0110:0103 into the local set (DS:72A4 := pic), then :0556 (DS:7292 := "", DS:72A4 := 0xFF)
                break;
            case CotabEndBigPicture b:
                CotabPictures.Load(m, b.Id);
                CotabPictures.Draw(m);
                break;
        }
    }

    /// <summary>The end of <c>111c</c>: DS:4FD3 := DS:4FD4.</summary>
    public static void End(EclMemory m) => m.GameMode = m.PreviousGameMode;

    /// <summary>
    /// PROGRAM 8's writes after <c>111c</c> (<c>tpov_003c:30fe</c>): DS:8B89 := 1 (<see cref="EclMemory.EndGameTrainFree"/>:
    /// the hall's training is free from then on), $4CFD := 255 (area 0x3FA), $7EA8 := 255 (0x550 of $7C00), and every record in the party list
    /// DS:6524: HP +0x1A4 := max HP +0x78, status +0x195 := 0, in play +0x196 := 1. Then (the host's) the start menu's
    /// <c>tpov_00a7:01cc</c>, the save question <c>tpov_0104:11e4</c> and on Y the save <c>tpov_00a1:3f5e</c>, and the halt.
    /// </summary>
    public static void Finish(EclMemory m)
    {
        m.EndGameTrainFree = true; // DS:8B89 := 1 (tpov_003c:3169)
        m.Write(CotabStartMenu.EndGameCell, 255);
        m.Write(CotabStartMenu.HallCell, 255);
        foreach (var c in m.Party?.Members ?? [])
        {
            c.Record[0x1A4] = c.Record[0x78];
            c.Record[0x195] = 0;
            c.Record[0x196] = 1;
        }
    }

    /// <summary>All of <see cref="Steps"/> on <paramref name="m"/>'s state, without the screen (tests and headless runs).</summary>
    public static void Run(EclMemory m)
    {
        Begin(m);
        foreach (var step in Steps(m.GameSpeed))
            Apply(m, step);
        End(m);
    }
}
