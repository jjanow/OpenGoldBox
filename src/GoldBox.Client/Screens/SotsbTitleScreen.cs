using System.Diagnostics;
using GoldBox.Client.Input;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>
/// Secret of the Silver Blades' title <c>tpov_0047:0571</c> (<see cref="SotsbTitle"/>): the TITLE pictures and the
/// credits page with their waits, the music (song 0, <see cref="Audio.ClientAudio.StartTitleMusic"/>) from the start
/// to the end; a key ends it. Then the start menu's flow takes over (its first request is the title menu).
/// </summary>
public sealed class SotsbTitleScreen : IScreen
{
    private readonly SotsbTitle _title;
    private readonly PorArtImage?[] _blocks;
    private readonly int[] _bases;
    private readonly TextFont? _font;
    private readonly Func<int, string?> _text;
    private readonly Action _done;
    private readonly Func<TimeSpan> _clock;
    private bool _clicked, _left;

    /// <param name="blocks">TITLE blocks 1–4 (index 0–3), null where missing; a fifth, the Amiga's own page, when given
    /// and not null, is shown after the credits (<see cref="SotsbTitleStep.AmigaCredits"/>).</param>
    /// <param name="bases">Each block's palette run.</param>
    /// <param name="text">The credits' texts by number (<c>PartyMsg.SotsbCredit</c>n).</param>
    /// <param name="music">The music plays: the waits run on the fast DOS clock (<see cref="SotsbTitle"/>).</param>
    /// <param name="done">At the end (<c>tpov_0047:006f</c>): the caller stops the music.</param>
    public SotsbTitleScreen(IReadOnlyList<PorArtImage?> blocks, IReadOnlyList<int> bases, TextFont? font, Func<int, string?> text,
        bool music, Action done, Func<TimeSpan>? clock = null)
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
        _title = new SotsbTitle(music, _blocks.Length > 4 && _blocks[4] is not null);
        _title.Advance(_clock());
    }

    public SotsbTitleStep Step => _title.Step;

    /// <summary>True when the module lacks the pictures or the credits' texts: the caller opens the menu directly.</summary>
    public bool Empty => _blocks.Take(4).Any(b => b is null) || _blocks.Length < 4 || _font is null
        || Enumerable.Range(0, SotsbTitle.CreditTexts).Any(i => _text(i) is null);

    public GameAction? MapClick(ScreenClick click)
    {
        _clicked = true;
        return null;
    }

    public void Update(ActionInput input)
    {
        var now = _clock();
        if (input.NewInput is not null || input.Clicks.Count > 0 || _clicked)
            _title.Key(now);
        _clicked = false;
        _title.Advance(now);
        if (_title.Step == SotsbTitleStep.Done && !_left)
        {
            _left = true;
            _done();
        }
    }

    public void Draw(IndexedFrame f, ActionInput input) => Draw(f, _title.Step, _blocks, _bases, _font, _text);

    /// <summary>The page of <paramref name="step"/> as the routine leaves it on the screen.</summary>
    public static void Draw(IndexedFrame f, SotsbTitleStep step, IReadOnlyList<PorArtImage?> blocks, IReadOnlyList<int> bases,
        TextFont? font, Func<int, string?> text)
    {
        f.Clear(0);
        switch (step)
        {
            case SotsbTitleStep.Logo:
                Blit(f, blocks[0], bases[0], 0, 0);
                break;
            case SotsbTitleStep.Castle:
                Blit(f, blocks[1], bases[1], 0, 0);
                break;
            case SotsbTitleStep.Name:
                Blit(f, blocks[1], bases[1], 0, 0);
                Blit(f, blocks[2], bases[2], SotsbTitle.NameCell.Column, SotsbTitle.NameCell.Row);
                break;
            case SotsbTitleStep.Names:
                // block 2 drawn again over block 3's page, then block 4
                Blit(f, blocks[1], bases[1], 0, 0);
                Blit(f, blocks[3], bases[3], SotsbTitle.NamesCell.Column, SotsbTitle.NamesCell.Row);
                break;
            case SotsbTitleStep.Credits when font is not null:
                DrawCredits(f, font, text);
                break;
            case SotsbTitleStep.AmigaCredits when blocks.Count > 4:
                // h0:21daa: the page over the Amiga's credits screen (its stone frame, not imported: cleared here)
                Blit(f, blocks[4], bases[4], 0, 0);
                break;
        }
    }

    // root:3abe(picture, column, row): a copy at a text cell.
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

    /// <summary>The credits page <c>tpov_0047:029c</c>: the frame root:1bba (rows 1 and 23 across, columns 0 and 39
    /// between), then the lines in their colours.</summary>
    public static void DrawCredits(IndexedFrame f, TextFont font, Func<int, string?> text)
    {
        f.Clear(0);
        SotsbFrame.NoCaps = true; // root:1bba's columns have no caps
        try
        {
            Chrome.HLine(f, 1, 0, 39);
            Chrome.HLine(f, 23, 0, 39);
            Chrome.VLine(f, 0, 2, 22);
            Chrome.VLine(f, 39, 2, 22);
        }
        finally
        {
            SotsbFrame.NoCaps = false;
        }
        foreach (var line in SotsbTitle.CreditLines)
            if (text(line.Text) is { } s)
                Chrome.Text(f, font, line.Column, line.Row, s.Length > 40 - line.Column ? s[..(40 - line.Column)] : s, line.Colour);
    }
}
