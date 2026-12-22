namespace GoldBox.Core.Game;

/// <summary>The pages of CoK's title <c>tpov_003b:063c</c> in order.</summary>
public enum CokTitleStep
{
    /// <summary>TITLE block 1 at (0, 0), wait 5 s.</summary>
    Logo,
    /// <summary>Block 2 at (0, 0), block 3 at column 5, row 1 over it, wait 10 s.</summary>
    Name,
    /// <summary>Block 4 at column 0, row 1 over what is there, wait 10 s.</summary>
    Party,
    /// <summary>The screen cleared, the credits page <c>tpov_003b:0267</c>, wait 10 s.</summary>
    Credits,
    Done,
}

/// <summary>
/// Champions of Krynn's title <c>tpov_003b:063c</c> (docs/re/sound.md section 13.6): DS:5780 = 1 (every effect held), the
/// title song unless sound is off, then the pages with their waits; a key during any wait ends the title
/// (<c>tpov_003b:006d</c>: the song stopped, DS:5780 = 0), as in SotSB. The waits are real seconds: the music's timer
/// handler calls the BIOS clock on every third of its 54.6 Hz ticks, so the DOS clock keeps its rate (SotSB's runs fast).
/// </summary>
public sealed class CokTitle
{
    public static readonly IReadOnlyList<int> Waits = [5, 10, 10, 10];

    /// <summary>Where blocks 3 and 4 are drawn (text cells).</summary>
    public static readonly (int Column, int Row) NameCell = (5, 1), PartyCell = (0, 1);

    /// <summary>The credits page's lines in the routine's order; text n = catalogue key <c>PartyMsg.CokCredit</c>n, on
    /// background 0.</summary>
    public static readonly IReadOnlyList<IntroLine> CreditLines =
    [
        new(5, 1, 5, 0), new(15, 2, 14, 1), new(4, 3, 14, 2), new(19, 3, 5, 3), new(24, 3, 14, 4), new(2, 5, 5, 5),
        new(18, 5, 12, 6), new(2, 7, 12, 7), new(20, 7, 12, 8), new(2, 8, 14, 9), new(20, 8, 14, 10), new(20, 9, 14, 11),
        new(2, 10, 12, 12), new(2, 11, 14, 13), new(20, 11, 12, 14), new(2, 12, 14, 15), new(20, 12, 14, 4), new(2, 13, 14, 16),
        new(20, 13, 14, 17), new(2, 14, 14, 18), new(20, 14, 14, 19), new(2, 15, 14, 20), new(2, 17, 12, 21), new(12, 17, 14, 22),
        new(2, 18, 14, 23), new(2, 19, 14, 24), new(2, 21, 5, 25), new(20, 21, 5, 26), new(2, 22, 14, 27), new(20, 22, 14, 28),
    ];

    public const int CreditTexts = 29;

    private TimeSpan? _stepStart;

    public CokTitleStep Step { get; private set; } = CokTitleStep.Logo;

    /// <summary>A key: the title ends.</summary>
    public void Key(TimeSpan now)
    {
        Advance(now);
        Step = CokTitleStep.Done;
    }

    public void Advance(TimeSpan now)
    {
        while (Step != CokTitleStep.Done)
        {
            _stepStart ??= now;
            var end = _stepStart.Value + TimeSpan.FromSeconds(Waits[(int)Step]);
            if (now < end)
                return;
            Step++;
            _stepStart = end;
        }
    }
}
