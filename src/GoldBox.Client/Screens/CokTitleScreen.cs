using System.Diagnostics;
using GoldBox.Client.Input;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>
/// Champions of Krynn's title <c>tpov_003b:063c</c> (<see cref="CokTitle"/>): the TITLE pictures and the credits page with
/// their waits, the title song (<see cref="Play.CokClientSound.StartTitle"/>, the caller's) from the start to the end; a
/// key ends it. Then the start menu.
/// </summary>
public sealed class CokTitleScreen : IScreen
{
    private readonly CokTitle _title = new();
    private readonly PorArtImage?[] _blocks;
    private readonly int[] _bases;
    private readonly TextFont? _font;
    private readonly Func<int, string?> _text;
    private readonly Action _done;
    private readonly Func<TimeSpan> _clock;
    private bool _clicked, _left;

    /// <param name="blocks">TITLE blocks 1–4 (index 0–3), null where missing.</param>
    /// <param name="bases">Each block's palette run.</param>
    /// <param name="text">The credits' texts by number (<c>PartyMsg.CokCredit</c>n).</param>
    /// <param name="done">At the end (<c>tpov_003b:006d</c>): the caller stops the song.</param>
    public CokTitleScreen(IReadOnlyList<PorArtImage?> blocks, IReadOnlyList<int> bases, TextFont? font, Func<int, string?> text,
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

    public CokTitleStep Step => _title.Step;

    /// <summary>True when the module lacks the pictures or the credits' texts: the caller opens the menu directly.</summary>
    public bool Empty => _blocks.Length < 4 || _blocks.Take(4).Any(b => b is null) || _font is null
        || Enumerable.Range(0, CokTitle.CreditTexts).Any(i => _text(i) is null);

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
        if (_title.Step == CokTitleStep.Done && !_left)
        {
            _left = true;
            _done();
        }
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        switch (_title.Step)
        {
            case CokTitleStep.Logo:
                Blit(f, _blocks[0], _bases[0], (0, 0));
                break;
            case CokTitleStep.Name:
                Blit(f, _blocks[1], _bases[1], (0, 0));
                Blit(f, _blocks[2], _bases[2], CokTitle.NameCell);
                break;
            case CokTitleStep.Party:
                Blit(f, _blocks[1], _bases[1], (0, 0));
                Blit(f, _blocks[2], _bases[2], CokTitle.NameCell);
                Blit(f, _blocks[3], _bases[3], CokTitle.PartyCell);
                break;
            case CokTitleStep.Credits when _font is not null:
                DrawCredits(f, _font, _text);
                break;
        }
    }

    internal static void Blit(IndexedFrame f, PorArtImage? picture, int paletteBase, (int Column, int Row) cell)
    {
        if (picture is not { } a)
            return;
        var p = a.Frames[0];
        var px = p.Items[0];
        for (int y = 0; y < p.Height && cell.Row * 8 + y < f.Height; y++)
            for (int x = 0; x < p.Width && cell.Column * 8 + x < f.Width; x++)
                f[cell.Column * 8 + x, cell.Row * 8 + y] = (byte)(paletteBase + px[y * p.Width + x]);
    }

    /// <summary>The credits page <c>tpov_003b:0267</c>: the frame root:13b0 (bars on rows 0, 4, 20 and 23, columns 0 and 39
    /// between), then the lines in their colours.</summary>
    public static void DrawCredits(IndexedFrame f, TextFont font, Func<int, string?> text)
    {
        f.Clear(0);
        Chrome.Box(f, 0, 0, 39, 23);
        foreach (int row in (int[])[4, 20])
        {
            Chrome.HLine(f, row, 1, 38);
            Chrome.Joint(f, 0, row);
            Chrome.Joint(f, 39, row);
        }
        foreach (var line in CokTitle.CreditLines)
            if (text(line.Text) is { } s)
                Chrome.Text(f, font, line.Column, line.Row, s.Length > 40 - line.Column ? s[..(40 - line.Column)] : s, line.Colour);
    }
}
