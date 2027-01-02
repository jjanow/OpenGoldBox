using GoldBox.Client.Input;
using GoldBox.Client.Paper;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>A picture the window draws over the frame at its own resolution: a place in the view, in window pixels from its top left.</summary>
public readonly record struct PagePlacement(PagePicture Picture, int X, int Y, int W, int H);

/// <summary>
/// A screen with pictures finer than the 320 × 200 frame: <see cref="GoldBoxGame"/> asks each frame for what lies in the
/// view (the frame's rows <see cref="FirstRow"/> to <see cref="LastRow"/>) at the view's size in window pixels, and clips to it.
/// </summary>
public interface IPageView
{
    /// <summary>The view's first and last text row in the frame.</summary>
    int FirstRow { get; }
    int LastRow { get; }

    IReadOnlyList<PagePlacement> Place(int viewWidth, int viewHeight);
}

/// <summary>
/// A journal entry from the player's own PDF (option JOURNAL PAGES, docs/journal.md "The entry from the PDF"): its
/// pieces one under the other in the view, rendered at the window's own resolution. Up / down or the wheel scroll,
/// PgUp / PgDn (the right stick) or a click in the view's upper or lower half page, Confirm steps the size (WIDTH: the
/// entry as wide as the view; LARGE: twice that; WHOLE: all of it in the view), left / right move over a large page
/// and else go to the entry seen before or after, as Home / End (LB / RB) always do; only entries the game has named are
/// reached. Cancel, Journal, Controls or a right click go back. What cannot be shown says why.
/// </summary>
public sealed class JournalPageScreen(TextFont font, IScreenHost host, JournalReader reader, IReadOnlyList<JournalEntry> entries, int index)
    : IScreen, IPageView
{
    private enum Size { Width, Large, Whole }

    /// <summary>Pixels to the point at most when the entry is fitted to the view's width (a scan has 4.2), and at LARGE.</summary>
    private const float FitMost = 3f, Most = 4.5f;

    /// <summary>Points between two pieces, a held key's scroll in one update, and the least a press moves.</summary>
    private const int Gap = 6, HeldStep = 5, PressStep = 22;

    private int _index = Math.Clamp(index, 0, Math.Max(0, entries.Count - 1));
    private Size _size;

    /// <summary>The view's top left on the entry, in points.</summary>
    private float _x, _y;

    /// <summary>The view and the entry at the last draw, in points (nothing drawn yet: 0).</summary>
    private (float W, float H) _view, _whole;

    private readonly Dictionary<PagePiece, PagePicture> _last = [];
    private bool _failed, _waiting;

    public int FirstRow => 1;
    public int LastRow => 23;

    private const int HelpRow = 24;

    /// <summary>The entry shown.</summary>
    public JournalEntry Entry => entries[_index];

    /// <summary>The scroll place in points (tests).</summary>
    internal (float X, float Y) Scrolled => (_x, _y);

    private IReadOnlyList<PagePiece>? Pieces => reader.Opening ? null : reader.Find(Entry.Kind, Entry.Number);

    /// <summary>Why nothing is shown, or null.</summary>
    internal string? Message => reader.Opening ? "OPENING THE PDF..."
        : reader.Problem is { } p ? p + " READ IT IN YOUR JOURNAL BY ITS NUMBER."
        : Pieces is null ? "THIS ENTRY WAS NOT FOUND IN THE PDF. READ IT IN YOUR JOURNAL BY ITS NUMBER."
        : _failed ? "THIS PAGE CANNOT BE DRAWN. READ IT IN YOUR JOURNAL BY ITS NUMBER."
        : _waiting ? "READING THE PAGE..." : null;

    // ---- Input ---------------------------------------------------------------------------------------------------

    private static readonly (int Column, string Text, GameAction Action)[] Words =
        [(1, "< PREV", GameAction.PreviousMember), (9, "NEXT >", GameAction.NextMember), (17, "SIZE", GameAction.Confirm), (23, "BACK", GameAction.Cancel)];

    public GameAction? MapClick(ScreenClick click)
    {
        if (click.Right)
            return GameAction.Cancel;
        if (click.Y / 8 == HelpRow)
        {
            foreach (var w in Words)
                if (click.X / 8 >= w.Column && click.X / 8 < w.Column + w.Text.Length)
                    return w.Action;
            return null;
        }
        Scroll(0, click.Y < (FirstRow + LastRow + 1) * 4 ? -PageStep : PageStep);
        return null;
    }

    private float PageStep => Math.Max(PressStep, _view.H * 0.85f);

    private void Scroll(float dx, float dy)
    {
        _x = Math.Clamp(_x + dx, 0, Math.Max(0, _whole.W - _view.W));
        _y = Math.Clamp(_y + dy, 0, Math.Max(0, _whole.H - _view.H));
    }

    private void Go(int by)
    {
        int to = Math.Clamp(_index + by, 0, entries.Count - 1);
        if (to == _index)
            return;
        _index = to;
        (_x, _y) = (0, 0);
        (_failed, _waiting) = (false, false);
        _last.Clear();
    }

    public void Update(ActionInput input)
    {
        bool pad = input.LastDevice == InputDevice.Gamepad;
        // The right stick's down is the pad's Journal button; here it pages, as its up does.
        if (input.Pressed(GameAction.Cancel) || input.Pressed(GameAction.Controls) || (!pad && input.Pressed(GameAction.Journal)))
        {
            host.Pop();
            return;
        }
        if (input.Pressed(GameAction.PreviousMember))
            Go(-1);
        else if (input.Pressed(GameAction.NextMember))
            Go(1);
        if (input.Pressed(GameAction.Confirm))
            _size = (Size)(((int)_size + 1) % 3);
        if (input.Pressed(GameAction.StepUpRight))
            Scroll(0, -PageStep);
        if (input.Pressed(GameAction.StepDownRight) || (pad && input.Pressed(GameAction.Journal)))
            Scroll(0, PageStep);
        if (input.WheelSteps != 0)
            Scroll(0, -input.WheelSteps * PressStep * 1.5f);
        float Step(GameAction a) => input.Pressed(a) ? PressStep : input.Held(a) ? HeldStep : 0;
        float dy = Step(GameAction.MenuDown) - Step(GameAction.MenuUp), dx = Step(GameAction.MenuRight) - Step(GameAction.MenuLeft);
        if (dy != 0)
            Scroll(0, dy);
        if (_whole.W > _view.W + 1)
            Scroll(dx, 0);
        else if (input.Pressed(GameAction.MenuLeft))
            Go(-1);
        else if (input.Pressed(GameAction.MenuRight))
            Go(1);
    }

    // ---- Drawing -------------------------------------------------------------------------------------------------

    /// <summary>The scale (pixels to the point) of an entry <paramref name="w"/> × <paramref name="h"/> points in the view.</summary>
    private static float Scale(Size size, float w, float h, int viewW, int viewH)
    {
        float fit = Math.Min(viewW / w, FitMost);
        return size switch
        {
            Size.Large => Math.Min(fit * 2, Math.Max(Most, fit)),
            Size.Whole => Math.Min(fit, viewH / h),
            _ => fit,
        };
    }

    public IReadOnlyList<PagePlacement> Place(int viewWidth, int viewHeight)
    {
        if (viewWidth <= 0 || viewHeight <= 0 || reader.Problem is not null || Pieces is not { } pieces)
            return [];
        // Pieces that meet on the page (a map beside another entry is cut in steps) stay together, as they are printed.
        bool Meets(int i) => i > 0 && pieces[i].Page == pieces[i - 1].Page && pieces[i].Y0 == pieces[i - 1].Y1;
        var over = new float[pieces.Count];
        for (int i = 1; i < pieces.Count; i++)
            over[i] = Meets(i) ? over[i - 1] + pieces[i].X0 - pieces[i - 1].X0 : 0;
        float shift = -Math.Min(0, over.Min());
        float w = pieces.Select((p, i) => p.Width + over[i]).Max() + shift;
        float h = pieces.Select((p, i) => p.Height + (i > 0 && !Meets(i) ? Gap : 0)).Sum();
        float scale = Scale(_size, w, h, viewWidth, viewHeight);
        (_view, _whole) = ((viewWidth / scale, viewHeight / scale), (w, h));
        Scroll(0, 0); // the size changed: back within the entry
        // Centred when narrower or shorter than the view.
        float left = Math.Max(0, (viewWidth - w * scale) / 2) - _x * scale, top = Math.Max(0, (viewHeight - h * scale) / 2) - _y * scale;
        var placed = new List<PagePlacement>();
        (_failed, _waiting) = (false, false);
        float y = top;
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i];
            if (i > 0 && !Meets(i))
                y += Gap * scale;
            int ph = (int)(y + p.Height * scale) - (int)y;
            // A piece more than a view away is not asked for yet.
            if (y + ph >= -viewHeight && y <= 2 * viewHeight)
            {
                bool inView = y + ph > 0 && y < viewHeight;
                if (reader.Picture(p, scale, out bool failed) is { } sharp)
                    _last[p] = sharp;
                _failed |= failed && inView;
                // Until this size is ready, the last one, stretched.
                if (_last.TryGetValue(p, out var picture))
                    placed.Add(new PagePlacement(picture, (int)(left + (shift + over[i]) * scale), (int)y, (int)(p.Width * scale), ph));
                else
                    _waiting |= inView;
            }
            y += p.Height * scale;
        }
        return _failed ? [] : placed;
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        string what = Entry.Kind switch
        {
            JournalKind.TavernTale => "TAVERN TALE " + Entry.Number,
            JournalKind.Proclamation => "PROCLAMATION " + JournalLog.Roman(Entry.Number),
            _ => "JOURNAL ENTRY " + Entry.Number,
        };
        Chrome.Text(f, font, 1, 0, what, Chrome.White);
        if (entries.Count > 1)
        {
            string at = $"{_index + 1} OF {entries.Count}";
            Chrome.Text(f, font, 39 - at.Length, 0, at, Chrome.Grey);
        }
        if (Message is { } m)
        {
            int row = 9;
            foreach (var line in TextWrap.Lines(TextCase.Apply(m), 34))
                Chrome.Text(f, font, 3, row++, line, _waiting || reader.Opening ? Chrome.Grey : Chrome.Yellow);
        }
        if (input.LastDevice == InputDevice.Mouse)
        {
            foreach (var w in Words)
                Chrome.Text(f, font, w.Column, HelpRow, w.Text, w.Action is GameAction.PreviousMember && _index == 0
                    || w.Action is GameAction.NextMember && _index == entries.Count - 1 ? Chrome.Grey : Chrome.Green);
            Chrome.Text(f, font, 29, HelpRow, "WHEEL:MOVE", Chrome.Grey);
            return;
        }
        string L(GameAction a) => PromptLabels.For(input.Bindings, a, input.LastDevice);
        string help = $"{L(GameAction.Confirm)} SIZE  {L(GameAction.PreviousMember)}/{L(GameAction.NextMember)} ENTRY  {L(GameAction.Cancel)} BACK";
        Chrome.Text(f, font, 1, HelpRow, help.Length > 38 ? help[..38] : help, Chrome.Grey);
    }
}

/// <summary>
/// The offer of the entry the game has just named (option JOURNAL PAGES): a line over the frame's top border while the
/// party stands where it was named, taken with the Journal key or button or a click on it. Works while the game waits
/// for a key too; the game stands still meanwhile, as under any screen.
/// </summary>
public sealed class JournalOffer(Func<JournalLog?> journal, JournalReader reader)
{
    private (int From, int To) _columns;

    /// <summary>The entries offered on <paramref name="top"/> now (none: no offer).</summary>
    private IReadOnlyList<JournalEntry> On(IScreen top) =>
        Over(top) ? Offered() : [];

    /// <summary>The screens it is made over: exploring (the tests take others).</summary>
    internal Func<IScreen, bool> Over { get; init; } = top => top is ExploreScreen { ShowsJournalOffer: true };

    /// <summary>The items named here that the open PDF has (tests).</summary>
    internal IReadOnlyList<JournalEntry> Offered() => journal()?.Offered is { Count: > 0 } o && reader.Ready
        ? [.. o.Where(e => reader.Find(e.Kind, e.Number) is not null)] : [];

    private static string Line(IReadOnlyList<JournalEntry> o, ActionInput input)
    {
        string what = o[0].Kind switch
        {
            JournalKind.TavernTale => "TALE",
            JournalKind.Proclamation => "PROCLAMATION",
            _ => o.Count > 1 ? "ENTRIES" : "ENTRY",
        };
        string how = input.LastDevice == InputDevice.Mouse ? "CLICK HERE" : PromptLabels.For(input.Bindings, GameAction.Journal, input.LastDevice);
        return $" {how}: READ {what} {(o[0].Kind == JournalKind.Proclamation ? JournalLog.Roman(o[0].Number) : o[0].Number)}{(o.Count > 1 ? "..." : "")} ";
    }

    /// <summary>Draws the offer over the top row.</summary>
    public void Draw(IScreen top, IndexedFrame f, ActionInput input, TextFont font)
    {
        if (On(top) is not { Count: > 0 } o)
        {
            _columns = default;
            return;
        }
        string line = Line(o, input);
        int from = Math.Max(0, (Chrome.Columns - line.Length) / 2);
        _columns = (from, from + line.Length);
        f.FillRect(from * 8, 0, line.Length * 8, 8, 0);
        Chrome.Text(f, font, from, 0, line, Chrome.Yellow);
    }

    /// <summary>A frame's input: true when it took the offer (the page is opened, the screen below sees nothing of it).</summary>
    public bool Take(IScreen top, ActionInput input, IScreenHost host, TextFont font)
    {
        if (On(top) is not { Count: > 0 } o)
            return false;
        bool clicked = input.Clicks.Any(c => !c.Right && c.Y < 8 && c.X / 8 >= _columns.From && c.X / 8 < _columns.To);
        if (!clicked && !input.Pressed(GameAction.Journal))
            return false;
        journal()?.TakeOffer();
        host.Push(new JournalPageScreen(font, host, reader, o, 0));
        return true;
    }
}
