namespace GoldBox.Core.Game;

/// <summary>The pages of Curse's introduction, in order.</summary>
public enum CotabIntroStep
{
    /// <summary>TITLE block 1 (the publisher's page).</summary>
    Logo,
    /// <summary>TITLE block 2 with block 3 drawn over its lower part.</summary>
    Title,
    /// <summary>The same page with TITLE block 4 over its lower part; tune 12 starts with it.</summary>
    TitleNames,
    /// <summary>The credits page (<c>tpov_0039:01dd</c>).</summary>
    Credits,
    /// <summary>The Amiga's own page ("Amiga version by", TITLE.TLB tile 5, module title block 5), only under the Amiga
    /// art when the module has it: the Amiga introduction <c>h0:21242</c> shows it after the credits, wait 10 s.</summary>
    AmigaCredits,
    Done,
}

/// <summary>
/// Curse of the Azure Bonds DOS v1.3: the introduction <c>tpov_0039:0632</c> (GAME.OVR 0x70C; program read s117,
/// docs/re/cotab-start-menu.md section 1a), called by START's main program before the title menu unless ParamStr(1) is the
/// program's start word, and again after every demo run. TITLE block 1 at (0, 0), wait 5 s; then, only with
/// CURSE.CFG's intro letter F (DS:4FB1): block 2 at (0, 0) and block 3 at cell (6, 11) over it, wait 10 s; tune 12
/// (the cue word DS:25C8) and block 4 at cell (0, 11), wait 10 s; the screen cleared (<c>root:56e2</c>), the credits
/// page, wait 10 s, the screen cleared again. Each wait (<c>tpov_0039:0000</c>) ends at its time or at a key and
/// empties the key buffer before and after (<c>root:6952</c>, which reads keys until none is left; PoR's does nothing):
/// a key ends one page, not the whole introduction. No lightning (PoR's palette flashes are gone). The clock is the
/// caller's.
/// </summary>
public sealed class CotabIntro
{
    public static readonly TimeSpan LogoTime = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan TitleTime = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan NamesTime = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan CreditsTime = TimeSpan.FromSeconds(10);
    /// <summary>The Amiga page's wait (<c>h0:213c0</c>: <c>h0:20e88(10)</c>, ten seconds or a key).</summary>
    public static readonly TimeSpan AmigaPageTime = TimeSpan.FromSeconds(10);

    /// <summary>The module's block of the Amiga's own page (TITLE.TLB tile 5; DOS has no such block).</summary>
    public const int AmigaPageBlock = 5;

    /// <summary>TITLE's blocks: the logo, the title, and the two pictures drawn over the title's lower part.</summary>
    public const int LogoBlock = 1, TitleBlock = 2, OverlayBlock = 3, NamesBlock = 4;

    /// <summary>Where blocks 3 and 4 go (<c>root:3347</c>'s text cell: column, row).</summary>
    public static readonly (int Column, int Row) OverlayCell = (6, 11), NamesCell = (0, 11);

    /// <summary>The cue the routine plays before it draws block 4: index 14 of the cue table (DS:25C8, tune 12).</summary>
    public const int TuneCue = 14;

    /// <summary>The credits page's divider rows (<c>root:1403</c>: the frame <c>root:1330</c>, then rows 3 and 8).</summary>
    public static readonly IReadOnlyList<int> CreditDividers = [3, 8];

    /// <summary>The credits page's lines (<c>root:5029</c>: column, row, colour, text <c>Intro.n</c>), in the order the
    /// routine draws them.</summary>
    public static readonly IReadOnlyList<IntroLine> CreditLines =
    [
        new(2, 1, 10, 0), new(6, 2, 10, 1), new(9, 2, 11, 2), new(20, 2, 10, 3), new(24, 2, 11, 4),
        new(10, 4, 10, 5), new(11, 5, 14, 6), new(21, 5, 10, 3), new(25, 5, 14, 7), new(14, 6, 11, 4), new(11, 7, 11, 8),
        new(1, 9, 10, 9), new(18, 9, 14, 10),
        new(2, 11, 14, 11), new(2, 12, 11, 8),
        new(2, 14, 14, 12), new(2, 15, 11, 13), new(2, 16, 11, 14), new(2, 17, 11, 15),
        new(2, 19, 14, 16), new(2, 20, 11, 17), new(2, 21, 11, 15), new(2, 22, 11, 18),
        new(22, 11, 14, 19), new(22, 12, 11, 20), new(22, 13, 11, 21), new(22, 14, 11, 22), new(22, 15, 11, 23),
        new(22, 16, 11, 24),
        new(22, 18, 14, 25), new(22, 19, 11, 26), new(22, 20, 11, 27), new(22, 21, 11, 28), new(22, 22, 11, 29),
    ];

    /// <summary>The number of distinct credit texts (<c>Intro.0</c> … <c>Intro.29</c>).</summary>
    public const int CreditTexts = 30;

    private readonly bool _full, _amigaPage;
    private TimeSpan? _stepStart;

    /// <param name="full">CURSE.CFG's intro letter is F (DS:4FB1 = 1): every page; else the logo only.</param>
    /// <param name="amigaPage">The Amiga's own page follows the credits (<see cref="CotabIntroStep.AmigaCredits"/>).</param>
    public CotabIntro(bool full = true, bool amigaPage = false)
    {
        _full = full;
        _amigaPage = amigaPage;
        Step = CotabIntroStep.Logo;
    }

    public CotabIntroStep Step { get; private set; }

    /// <summary>Called when the routine plays tune 12 (on entering <see cref="CotabIntroStep.TitleNames"/>).</summary>
    public Action? Tune { get; init; }

    /// <summary>How long <paramref name="step"/>'s wait lasts (<c>tpov_0039:0000(n)</c>: n seconds).</summary>
    public static TimeSpan Length(CotabIntroStep step) => step switch
    {
        CotabIntroStep.Logo => LogoTime,
        CotabIntroStep.Title => TitleTime,
        CotabIntroStep.TitleNames => NamesTime,
        CotabIntroStep.Credits => CreditsTime,
        CotabIntroStep.AmigaCredits => AmigaPageTime,
        _ => TimeSpan.Zero,
    };

    /// <summary>A key, button or click at <paramref name="now"/>: ends the page's wait (the buffer is emptied after it,
    /// so the next page waits again).</summary>
    public void Key(TimeSpan now)
    {
        Advance(now);
        if (Step != CotabIntroStep.Done)
            Next(now);
    }

    /// <summary>Runs the clock to <paramref name="now"/>.</summary>
    public void Advance(TimeSpan now)
    {
        while (Step != CotabIntroStep.Done)
        {
            _stepStart ??= now;
            var end = _stepStart.Value + Length(Step);
            if (now < end)
                return;
            Next(end);
        }
    }

    private void Next(TimeSpan at)
    {
        // DS:4FB1 = 0: the routine returns after the logo's wait, the logo left on the screen.
        Step = Step == CotabIntroStep.Logo && !_full ? CotabIntroStep.Done
            : Step == CotabIntroStep.Credits && !_amigaPage ? CotabIntroStep.Done
            : Step + 1;
        _stepStart = at;
        if (Step == CotabIntroStep.TitleNames)
            Tune?.Invoke();
    }
}

/// <summary>
/// Curse of the Azure Bonds DOS v1.3: START's main program around the start menu (<c>root:0130</c>–<c>0352</c>;
/// docs/re/cotab-start-menu.md section 1). The introduction unless ParamStr(1) is the start word (root:0000); the title menu
/// (<c>tpov_0104:03d8</c> with the prompt root:0006 and the words root:0025, Play / Demo) under a time-out that answers
/// D; D sets the demo flag DS:4FD5. Then the loop: the start menu (not in the demo), the area loop, the reset; after a
/// demo run the introduction again, the key buffer emptied, and the title menu with the shorter time-out, whose answer
/// sets or clears the flag.
/// </summary>
public static class CotabTitle
{
    /// <summary>The title menu's time-out at start-up (DS:72B0 = 3000 hundredths of a second).</summary>
    public static readonly TimeSpan StartTimeOut = TimeSpan.FromSeconds(30);

    /// <summary>The title menu's time-out after a demo run (DS:72B0 = 1000).</summary>
    public static readonly TimeSpan AfterDemoTimeOut = TimeSpan.FromSeconds(10);

    /// <summary>The key the menu answers when its time runs out (DS:72B4), and the one that starts the demo.</summary>
    public const char DemoKey = 'D';

    /// <summary>The menu's two words in the program's order, and the answer of each: the word's first letter.</summary>
    public const int Play = 0, Demo = 1;

    /// <summary>The introduction runs before the title menu: ParamStr(1) is not the start word (root:0169–0178, a
    /// Pascal string compare: case counts).</summary>
    public static bool PlaysIntro(string? paramStr1, string? startWord) =>
        startWord is not { Length: > 0 } || !string.Equals(paramStr1 ?? "", startWord, StringComparison.Ordinal);

    /// <summary>ParamStr(2) is the program's second word (DS:8C94, a copy of DS:24EE made by the unit initialiser
    /// root:8110): the code wheel is skipped (root:01cf–01e8) and the start menu's J toggles DS:75A1
    /// (<c>tpov_00a7:01cc</c> at OVR 0x2064D).</summary>
    public static bool IsDebugWord(string? paramStr2, string? debugWord) =>
        debugWord is { Length: > 0 } && string.Equals(paramStr2 ?? "", debugWord, StringComparison.Ordinal);

    /// <summary>Whether the menu's answer starts the demo (DS:4FD5 := answer = 'D'; Escape answers 0).</summary>
    public static bool StartsDemo(int answer) => answer == Demo;

    /// <summary>The time-out of the title menu shown before the start menu, or null when the main loop shows none: at
    /// start-up <see cref="StartTimeOut"/>, after a demo run <see cref="AfterDemoTimeOut"/>, after a played game's area
    /// loop none (the loop goes straight to the start menu).</summary>
    public static TimeSpan? TimeOut(bool startUp, bool afterDemo) =>
        startUp ? StartTimeOut : afterDemo ? AfterDemoTimeOut : null;

    /// <summary>Word <paramref name="n"/> (1-based, as ParamStr) of a DOS command tail: words end at a space or a
    /// control character.</summary>
    public static string ParamStr(string? tail, int n)
    {
        if (tail is null)
            return "";
        int i = 0;
        for (int k = 1; ; k++)
        {
            while (i < tail.Length && tail[i] <= ' ')
                i++;
            int start = i;
            while (i < tail.Length && tail[i] > ' ')
                i++;
            if (k == n)
                return tail[start..i];
            if (i >= tail.Length)
                return "";
        }
    }
}
