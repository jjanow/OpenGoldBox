using System.Diagnostics;
using GoldBox.Client.Input;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>Death Knights of Krynn's title (<see cref="DkkTitle"/>): the four TITLE pictures and the credits page; the caller plays
/// the title song from the start to the end. Then the start menu.</summary>
public sealed class DkkTitleScreen : IScreen
{
    private readonly DkkTitle _title = new();
    private readonly PorArtImage?[] _blocks;
    private readonly int[] _bases;
    private readonly TextFont? _font;
    private readonly Func<int, string?> _text;
    private readonly Action _done;
    private readonly Func<TimeSpan> _clock;
    private bool _clicked, _left;

    /// <param name="blocks">TITLE blocks 1-4 (index 0-3), null where missing.</param>
    /// <param name="bases">Each block's palette run.</param>
    /// <param name="text">The credits' texts by number (<c>PartyMsg.DkkCredit</c>n).</param>
    /// <param name="done">At the end (<c>tpov_002c:007e</c>): the caller stops the song.</param>
    public DkkTitleScreen(IReadOnlyList<PorArtImage?> blocks, IReadOnlyList<int> bases, TextFont? font, Func<int, string?> text,
        Action done, Func<TimeSpan>? clock = null)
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
    }

    public DkkTitleStep Step => _title.Step;

    /// <summary>True when the module lacks the pictures or the credits' texts: the caller opens the menu directly.</summary>
    public bool Empty => _blocks.Length < 4 || _blocks.Take(4).Any(b => b is null) || _font is null
        || Enumerable.Range(0, DkkTitle.CreditTexts).Any(i => _text(i) is null);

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
        if (_title.Step == DkkTitleStep.Done && !_left)
        {
            _left = true;
            _done();
        }
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        if (_title.Step == DkkTitleStep.Logo)
            CokTitleScreen.Blit(f, _blocks[0], _bases[0], (0, 0));
        if (_title.Step is DkkTitleStep.Picture or DkkTitleStep.Name or DkkTitleStep.Party)
            CokTitleScreen.Blit(f, _blocks[1], _bases[1], (0, 0));
        if (_title.Step is DkkTitleStep.Name or DkkTitleStep.Party)
            CokTitleScreen.Blit(f, _blocks[2], _bases[2], (0, DkkTitle.NameRow));
        if (_title.Step == DkkTitleStep.Party)
            CokTitleScreen.Blit(f, _blocks[3], _bases[3], (0, DkkTitle.NameRow));
        if (_title.Step == DkkTitleStep.Credits && _font is not null)
            DrawCredits(f, _font, _text);
    }

    /// <summary>The credits page <c>tpov_002c:026e</c>: the frame, then the lines in their colours.</summary>
    public static void DrawCredits(IndexedFrame f, TextFont font, Func<int, string?> text)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 23);
        foreach (var line in DkkTitle.CreditLines)
            if (text(line.Text) is { } s)
                Chrome.Text(f, font, line.Column, line.Row, s.Length > 39 - line.Column ? s[..(39 - line.Column)] : s, line.Colour);
    }
}
