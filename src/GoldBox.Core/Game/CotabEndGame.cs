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
/// <paramref name="AreaFlag"/>: area word 0x3FE ($4CFF) is 1 while it plays and 0 after (only for block 0x4D) [?] (its reader not found).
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
/// <c>tpov_00ac:09f4</c>: the closing loop until a key (DS:4AFA): random bursts (1–3 per pass, 2–6 each, origin
/// (0x41, 0x41), speeds 35–54 and −(50–54)) drawn and erased over the big picture. [?] Not ported: the Client waits
/// for a key over the picture.
/// </summary>
public sealed record CotabEndBursts : EndGameStep;

/// <summary>
/// Curse of the Azure Bonds DOS v1.3: the end game, <c>tpov_00ac:111c</c>, run by PROGRAM 8 (<c>tpov_003c:30fe</c>)
/// before the HP / status writes, the hall's <c>tpov_00a7:01cc</c>, the save question and the halt (cotab-ecl.md §6,
/// §5b "The end game"). Read s114 from the program; the texts are the unit's constants (never copied here).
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

    /// <summary>The big picture of the closing scene, BIGPIC 122.</summary>
    public const byte FinalBigPicture = 0x7A;

    private static IEnumerable<EndGameStep> Page(bool waitAfter, params ushort[] texts)
    {
        for (int i = 0; i < texts.Length; i++)
            yield return new CotabEndText(texts[i], i == 0);
        if (waitAfter)
            yield return new CotabEndKey(true);
    }

    /// <summary>
    /// The steps of <c>tpov_00ac:111c</c> at game speed DS:4FC2 = <paramref name="gameSpeed"/>, in the program's order.
    /// </summary>
    public static IReadOnlyList<EndGameStep> Steps(int gameSpeed)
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
    /// PROGRAM 8's writes after <c>111c</c> (<c>tpov_003c:30fe</c>): DS:8B89 := 1 (not modelled: the start menu's
    /// Train flag [?]), $4CFD := 255 (area 0x3FA), $7EA8 := 255 (0x550 of $7C00), and every record in the party list
    /// DS:6524: HP +0x1A4 := max HP +0x78, status +0x195 := 0, in play +0x196 := 1. Then (the host's) the start menu's
    /// <c>tpov_00a7:01cc</c>, the save question <c>tpov_0104:11e4</c> and on Y the save <c>tpov_00a1:3f5e</c>, and the halt.
    /// </summary>
    public static void Finish(EclMemory m)
    {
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
