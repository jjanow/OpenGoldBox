using System.Diagnostics;
using GoldBox.Client.Input;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>
/// Curse's introduction (<c>tpov_0039:0632</c>, docs/re/cotab-start-menu.md section 1a; Core <see cref="CotabIntro"/>) before
/// the title menu: TITLE block 1; block 2 with block 3 over its lower part; block 4 there, with tune 12; the credits
/// page from the program's texts; under the Amiga art the Amiga's own page after it (<c>h0:21242</c>,
/// <see cref="CotabIntroStep.AmigaCredits"/>). A key, pad button or click ends the page shown. When the last page ends
/// the screen runs <c>done</c> (the screen the title menu is on).
/// </summary>
public sealed class CotabIntroScreen : IScreen
{
    private readonly CotabIntro _intro;
    private readonly PorArtImage?[] _blocks;
    private readonly int[] _bases;
    private readonly TextFont? _font;
    private readonly Func<int, string?> _text;
    private readonly Action _done;
    private readonly Func<TimeSpan> _clock;
    private bool _clicked, _left;

    /// <param name="blocks">TITLE blocks 1–4 (index 0–3), null where missing; a fifth, the Amiga's own page, when given
    /// and not null, is shown after the credits.</param>
    /// <param name="bases">Each block's palette run.</param>
    /// <param name="text">The credits' texts by number (<c>CotabIntro.n</c>).</param>
    /// <param name="tune">Plays the introduction's tune (cue <see cref="CotabIntro.TuneCue"/>).</param>
    public CotabIntroScreen(IReadOnlyList<PorArtImage?> blocks, IReadOnlyList<int> bases, TextFont? font, Func<int, string?> text,
        Action? tune, Action done, Func<TimeSpan>? clock = null)
    {
        _blocks = [.. blocks.Select(b => b is { Frames: [{ Items.Count: > 0 }, ..] } ? b : null)];
        _bases = [.. bases];
        _font = font;
        _text = text;
        _done = done;
        if (clock is null)
        {
            var sw = Stopwatch.StartNew();
            clock = () => sw.Elapsed;
        }
        _clock = clock;
        _intro = new CotabIntro(amigaPage: _blocks.Length > 4 && _blocks[4] is not null) { Tune = tune };
        _intro.Advance(_clock());
    }

    public CotabIntroStep Step => _intro.Step;

    /// <summary>True when the module lacks the pictures or the credits' texts (an older import): the caller opens the
    /// menu directly.</summary>
    public bool Empty => _blocks.Take(4).Any(b => b is null) || _blocks.Length < 4 || _font is null
        || Enumerable.Range(0, CotabIntro.CreditTexts).Any(i => _text(i) is null);

    public GameAction? MapClick(ScreenClick click)
    {
        _clicked = true;
        return null;
    }

    public void Update(ActionInput input)
    {
        var now = _clock();
        if (input.NewInput is not null || input.Clicks.Count > 0 || _clicked)
            _intro.Key(now);
        _clicked = false;
        _intro.Advance(now);
        if (_intro.Step == CotabIntroStep.Done && !_left)
        {
            _left = true;
            _done();
        }
    }

    public void Draw(IndexedFrame f, ActionInput input) => Draw(f, _intro.Step, _blocks, _bases, _font, _text);

    /// <summary>The page of <paramref name="step"/> as the routine leaves it on the screen.</summary>
    public static void Draw(IndexedFrame f, CotabIntroStep step, IReadOnlyList<PorArtImage?> blocks, IReadOnlyList<int> bases,
        TextFont? font, Func<int, string?> text)
    {
        f.Clear(0);
        switch (step)
        {
            case CotabIntroStep.Logo:
                Blit(f, blocks[0], bases[0], 0, 0);
                break;
            case CotabIntroStep.Title:
                Blit(f, blocks[1], bases[1], 0, 0);
                Blit(f, blocks[2], bases[2], CotabIntro.OverlayCell.Column, CotabIntro.OverlayCell.Row);
                break;
            case CotabIntroStep.TitleNames:
                Blit(f, blocks[1], bases[1], 0, 0);
                Blit(f, blocks[2], bases[2], CotabIntro.OverlayCell.Column, CotabIntro.OverlayCell.Row);
                Blit(f, blocks[3], bases[3], CotabIntro.NamesCell.Column, CotabIntro.NamesCell.Row);
                break;
            case CotabIntroStep.Credits when font is not null:
                DrawCredits(f, font, text);
                break;
            case CotabIntroStep.AmigaCredits when blocks.Count > 4:
                Blit(f, blocks[4], bases[4], 0, 0);
                break;
        }
    }

    // root:3347: a straight copy at a text cell (no see-through colour).
    private static void Blit(IndexedFrame f, PorArtImage? a, int b, int col, int row)
    {
        if (a is null)
            return;
        var p = a.Frames[0];
        var px = p.Items[0];
        for (int y = 0; y < p.Height && row * 8 + y < f.Height; y++)
            for (int x = 0; x < p.Width && col * 8 + x < f.Width; x++)
                f[col * 8 + x, row * 8 + y] = (byte)(b + px[y * p.Width + x]);
    }

    /// <summary>The credits page (<c>tpov_0039:01dd</c>): the frame with its two divider rows (<c>root:1403</c>), then
    /// the lines (<c>root:5029</c>) in their colours.</summary>
    public static void DrawCredits(IndexedFrame f, TextFont font, Func<int, string?> text)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 23);
        foreach (int row in CotabIntro.CreditDividers)
            Chrome.HLine(f, row, 0, 39);
        foreach (var line in CotabIntro.CreditLines)
            if (text(line.Text) is { } s)
                Chrome.Text(f, font, line.Column, line.Row, s.Length > 40 - line.Column ? s[..(40 - line.Column)] : s, line.Colour);
    }
}
