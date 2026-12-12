namespace GoldBox.Core.Game;

/// <summary>The pages of SotSB's title <c>tpov_0047:0571</c> in order.</summary>
public enum SotsbTitleStep
{
    /// <summary>TITLE block 1 at (0, 0), wait 15.</summary>
    Logo,
    /// <summary>Block 2 at (0, 0), wait 50.</summary>
    Castle,
    /// <summary>Block 3 at column 2, row 5 over block 2, wait 50.</summary>
    Name,
    /// <summary>Block 2 again, block 4 at (5, 5), wait 60.</summary>
    Names,
    /// <summary>The screen cleared (root:5ee4), the credits page <c>tpov_0047:029c</c>, wait 80.</summary>
    Credits,
    /// <summary>The Amiga's own page ("Amiga version by", TITLE.TLB tile 5, module title block 5, drawn at (32, 14)),
    /// only under the Amiga art when the module has it: the Amiga title <c>h0:21be4</c> shows it after the credits,
    /// wait 10 s.</summary>
    AmigaCredits,
    Done,
}

/// <summary>
/// Secret of the Silver Blades' title <c>tpov_0047:0571</c> (docs/re/sotsb-start-menu.md section 1): unless the sound mode
/// is 5, the music (song 0) starts; the pages follow with the waits <c>tpov_0047:0000(n)</c> (n × 100 hundredths of
/// DOS time); a key during any wait ends the title at once (<c>tpov_0047:006f</c>: the screen cleared, the music
/// stopped, DS:67C5 = 1). The DOS clock runs four times fast while the music's timer rate is set (PIT divisor 4000h:
/// 72.8 Hz against 18.2), so with the music on the waits last n / 4 seconds (sound.md section 9.5): read, not measured (machine timing, rule (b) s126)
/// (the DOSBox-X run of s156 was silent: there the waits are n seconds).
/// </summary>
public sealed class SotsbTitle
{
    /// <summary>The waits' arguments: 15, 50, 50, 60, 80.</summary>
    public static readonly IReadOnlyList<int> Waits = [15, 50, 50, 60, 80];

    public const int LogoBlock = 1, CastleBlock = 2, NameBlock = 3, NamesBlock = 4;

    /// <summary>Where blocks 3 and 4 are drawn (root:3abe; the decompiler lists the far-Pascal arguments last pushed
    /// first, so its "(5, 2)" is row 5, column 2: DOSBox-X s156 has block 3's pixels from (16, 40)).</summary>
    public static readonly (int Column, int Row) NameCell = (2, 5), NamesCell = (5, 5);

    /// <summary>
    /// The credits page's lines (<c>tpov_0047:029c</c>: root:575d(text, background, foreground, row, column)), text n =
    /// catalogue key <c>PartyMsg.SotsbCredit</c>n, all on background 0; the window frame root:1bba first (rows 1 and
    /// 23 of symbol 0x137 across, symbol 0x135 at columns 0 and 39 between).
    /// </summary>
    public static readonly IReadOnlyList<IntroLine> CreditLines =
    [
        new(7, 0, 5, 0), new(2, 3, 5, 1), new(2, 4, 14, 2), new(22, 4, 5, 3), new(2, 5, 14, 4), new(2, 7, 5, 5),
        new(2, 8, 14, 6), new(2, 9, 14, 7), new(22, 10, 14, 8), new(2, 11, 5, 9), new(22, 11, 14, 10), new(2, 12, 14, 11),
        new(2, 13, 14, 12), new(2, 14, 14, 13), new(2, 15, 14, 14), new(2, 16, 14, 15), new(22, 16, 5, 16),
        new(22, 17, 14, 17), new(2, 19, 5, 18), new(12, 19, 14, 19), new(2, 20, 14, 20), new(2, 21, 14, 21),
    ];

    public const int CreditTexts = 22;

    /// <summary>The Amiga page's wait: <c>h0:21de0</c>, <c>h0:218fa(10)</c> on the Amiga's clock (hundredths of a
    /// second, <c>h0:1d52a</c>), ten seconds.</summary>
    public static readonly TimeSpan AmigaPageTime = TimeSpan.FromSeconds(10);

    /// <summary>The module's block of the Amiga's own page (TITLE.TLB tile 5; DOS has no such block).</summary>
    public const int AmigaPageBlock = 5;

    private readonly bool _music, _amigaPage;
    private TimeSpan? _stepStart;

    /// <param name="music">The music plays (a sound mode other than 5): the waits run on the fast DOS clock.</param>
    /// <param name="amigaPage">The Amiga's own page follows the credits (<see cref="SotsbTitleStep.AmigaCredits"/>).</param>
    public SotsbTitle(bool music, bool amigaPage = false)
    {
        _music = music;
        _amigaPage = amigaPage;
    }

    public SotsbTitleStep Step { get; private set; } = SotsbTitleStep.Logo;

    /// <summary>Whether the title ended on a key (the music stops early) rather than after the credits' wait.</summary>
    public bool EndedByKey { get; private set; }

    /// <summary>A step's wait in real time.</summary>
    public TimeSpan Length(SotsbTitleStep step) => step >= SotsbTitleStep.Done ? TimeSpan.Zero
        : step == SotsbTitleStep.AmigaCredits ? AmigaPageTime
        : TimeSpan.FromSeconds(Waits[(int)step] / (_music ? 4.0 : 1.0));

    /// <summary>A key: the wait returns early and the title ends (the credits' wait too: its result is not tested).</summary>
    public void Key(TimeSpan now)
    {
        Advance(now);
        if (Step == SotsbTitleStep.Done)
            return;
        EndedByKey = true;
        Step = SotsbTitleStep.Done;
    }

    public void Advance(TimeSpan now)
    {
        while (Step != SotsbTitleStep.Done)
        {
            _stepStart ??= now;
            var end = _stepStart.Value + Length(Step);
            if (now < end)
                return;
            Step = Step == SotsbTitleStep.Credits && !_amigaPage ? SotsbTitleStep.Done : Step + 1;
            _stepStart = end;
        }
    }
}
