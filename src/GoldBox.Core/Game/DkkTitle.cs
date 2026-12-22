namespace GoldBox.Core.Game;

/// <summary>The pages of Death Knights of Krynn's title <c>tpov_002c:051c</c> in order.</summary>
public enum DkkTitleStep
{
    /// <summary>TITLE block 1 at (0, 0), wait 5 s.</summary>
    Logo,
    /// <summary>The screen cleared, block 2 at (0, 0), wait 5 s.</summary>
    Picture,
    /// <summary>Block 3 at row 11 over it, wait 5 s.</summary>
    Name,
    /// <summary>Block 4 at row 11 over it, wait 20 s.</summary>
    Party,
    /// <summary>The credits page <c>tpov_002c:026e</c>, until a key (its wait is 10,000 s).</summary>
    Credits,
    Done,
}

/// <summary>
/// Death Knights of Krynn's title <c>tpov_002c:051c</c>: the pictures with their waits (<c>:0000</c>, seconds), then the credits page.
/// A key during a picture goes to the credits (unlike Champions', which it ends); a key there ends the title
/// (<c>:007e</c>). Read from the program's bytes, the page <c>:026e</c> is not in the decompiled text.
/// </summary>
public sealed class DkkTitle
{
    public static readonly IReadOnlyList<int> Waits = [5, 5, 5, 20, 10_000];

    /// <summary>The text row of blocks 3 and 4.</summary>
    public const int NameRow = 11;

    public const int CreditTexts = 20;

    /// <summary>The credits page's lines in the routine's order; text n = catalogue key <c>PartyMsg.DkkCredit</c>n.</summary>
    public static readonly IReadOnlyList<IntroLine> CreditLines =
    [
        new(2, 1, 14, 0), new(11, 3, 15, 1), new(4, 4, 10, 2), new(13, 5, 15, 3), new(14, 6, 10, 4), new(1, 8, 15, 5),
        new(4, 9, 10, 6), new(4, 10, 10, 7), new(4, 11, 10, 8), new(4, 12, 10, 9), new(1, 13, 15, 10), new(4, 14, 10, 11),
        new(4, 15, 10, 12), new(4, 16, 10, 13), new(1, 17, 15, 14), new(4, 18, 10, 15), new(4, 19, 10, 16), new(4, 20, 10, 17),
        new(1, 21, 15, 18), new(4, 22, 10, 19),
    ];

    private TimeSpan? _stepStart;

    public DkkTitleStep Step { get; private set; } = DkkTitleStep.Logo;

    /// <summary>A key: from a picture to the credits, from the credits to the end.</summary>
    public void Key(TimeSpan now)
    {
        Advance(now);
        if (Step == DkkTitleStep.Done)
            return;
        Step = Step == DkkTitleStep.Credits ? DkkTitleStep.Done : DkkTitleStep.Credits;
        _stepStart = now;
    }

    public void Advance(TimeSpan now)
    {
        while (Step != DkkTitleStep.Done)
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
