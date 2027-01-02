using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client;

/// <summary>
/// The MonoGame game: one 320×200 indexed frame drawn by the current screen, shown scaled with sharp pixels and
/// letterboxed to the window. Input goes through <see cref="ActionInput"/> only.
/// </summary>
public sealed class GoldBoxGame : Game, IScreenHost
{
    public const int FrameWidth = 320, FrameHeight = 200;

    private readonly GraphicsDeviceManager _graphics;
    private readonly Func<IScreenHost, IScreen?> _firstScreen;
    private readonly int _scale;
    private readonly Stack<IScreen> _screens = new();
    private readonly IndexedFrame _frame = new(FrameWidth, FrameHeight);
    private SpriteBatch? _batch;
    private FrameTexture? _texture;
    private Text.ClearTextPainter? _letters;
    private Rectangle _dest;

    public ActionInput Input { get; }

    /// <summary>Shown in the window title when there is nothing to play (no game folder): the reason.</summary>
    public string? Problem { get; init; }

    /// <summary>The game's name in the window title (the module's game: Pool of Radiance, Curse of the Azure Bonds).</summary>
    public string GameTitle { get; init; } = "Pool of Radiance";

    /// <summary>The colours of the frame's indices (EGA 0–15 plus the art's own palettes); null = EGA only.</summary>
    public ScreenPalette? Palette { get; init; }

    /// <summary>Display option: show the frame at 4:3 (each pixel 1.2 times taller), off = square pixels. Set while
    /// running by the OPTIONS page's STRETCH 4:3 row (the window keeps its size; the frame is laid out again).</summary>
    public bool Stretch43 { get; set; }

    /// <summary>The clear letters (FONT: CLEAR, docs/clear-letters.md): the text of the frame and the side panels is drawn in real type at
    /// the window's resolution. Changed at once from the OPTIONS page.</summary>
    public bool ClearLetters { get; set; }

    /// <summary>The party's names, for the clear letters' capitals.</summary>
    public Func<IReadOnlyCollection<string>>? People { get; set; }

    /// <summary>A picture's pixels without the text drawn on it, and that text, while the clear letters are on.</summary>
    private (byte[]? Pixels, IReadOnlyList<TextCell> Text) Lettered(IndexedFrame f)
    {
        if (ClearLetters && f.Text is { } layer)
            return (layer.Resolve(f, out var px) is var cells ? px : null, cells);
        f.Text = ClearLetters ? new TextLayer() : null; // noted from the next draw on
        return (null, []);
    }

    private void DrawLetters(IndexedFrame f, IReadOnlyList<TextCell> text, Rectangle dest)
    {
        if (text.Count == 0 || dest.Width <= 0 || dest.Height <= 0)
            return;
        var layout = new Text.ClearLayout(Text.ClearFont.Instance, dest.Height * (float)f.Width / (f.Height * (float)dest.Width), People?.Invoke(), f.Width);
        (_letters ??= new Text.ClearTextPainter(GraphicsDevice)).Draw(_batch!, layout.Place(text), layout, dest, f.Width, f.Height, Palette);
    }

    /// <summary>
    /// Docked panels (phase 6 QoL: the party HUD, docs/info-panels.md; the automap, docs/automap.md "Docked panel"):
    /// each frame, the panels that give a picture (null: an option off) are drawn side by side to the right of the
    /// 320 × 200 frame, in list order, at the frame's scale and height, as many as the window has room for at the scale
    /// the frame alone would get (<see cref="PanelLayout"/>; a panel never makes the game smaller), unless
    /// <see cref="ShrinkToFit"/> is on (<see cref="Layout"/>). With none shown the frame is laid out as without panels.
    /// Draw-only: clicks there reach no screen.
    /// </summary>
    public List<Func<IndexedFrame?>> SidePanels { get; } = [];

    private readonly List<FrameTexture> _panelTextures = [];

    /// <summary>Each side panel's picture width at the last draw (0: none), read by the next update (<see cref="PanelRoom"/>).</summary>
    private int[] _panelWidths = [];
    /// <summary>Which side panels had a picture when the window last looked (<see cref="PanelRoom.Widen"/>).</summary>
    private bool[] _panelsShown = [];

    /// <summary>
    /// Makes room for side panels: when a panel that had nothing to show gets a picture (at the start, an option switched
    /// on, the party HUD's first member, the automap after Begin), the window is widened so every panel giving a picture
    /// fits beside the frame at the start's scale (only ever wider; <see cref="PanelRoom.Widen"/>). Nothing else widens
    /// it, so a window the player made narrower stays so until a panel appears again.
    /// </summary>
    private void MakeRoomForPanels()
    {
        if (GraphicsDevice is null || _panelWidths.Length == 0)
            return;
        var vp = GraphicsDevice.Viewport;
        if (PanelRoom.Widen(ref _panelsShown, _panelWidths, FrameWidth, _scale, vp.Width) is not { } want)
            return;
        _graphics.PreferredBackBufferWidth = want;
        _graphics.PreferredBackBufferHeight = vp.Height;
        _graphics.ApplyChanges();
    }

    /// <summary>QoL option: how the frame is scaled to the window (<see cref="FrameScaling"/>); Original = as before.
    /// Changed at once from the OPTIONS page.</summary>
    public FrameScaling Scaling { get; set; }

    /// <summary>QoL option SHRINK TO FIT (<see cref="Layout"/>, docs/info-panels.md "Placement"): frame and side panels
    /// scale down together until every panel shown fits; off = a panel that does not fit is left out, as before.
    /// Changed at once from the OPTIONS page.</summary>
    public bool ShrinkToFit { get; set; }

    /// <summary>
    /// Checked each frame before the top screen's update (phase 6 debug tools): given the top screen and the input, true
    /// when the hotkey took this frame (the screen then sees nothing of it). None by default.
    /// </summary>
    public List<Func<IScreen, ActionInput, bool>> Hotkeys { get; } = [];

    /// <summary>Draws over the top screen's frame before it is shown (the journal entry's offer). None by default.</summary>
    public List<Action<IScreen, IndexedFrame, ActionInput>> FrameNotes { get; } = [];

    /// <summary>The textures of the pictures an <see cref="IPageView"/> shows, kept while it shows them.</summary>
    private readonly Dictionary<Paper.PagePicture, Texture2D> _pages = new(ReferenceEqualityComparer.Instance);

    private static readonly RasterizerState Clipped = new() { ScissorTestEnable = true, CullMode = CullMode.None };

    /// <summary>The top screen's page pictures over its view in the frame (<see cref="_dest"/>), at the window's resolution.</summary>
    private void DrawPages()
    {
        IReadOnlyList<PagePlacement> placed = [];
        Rectangle view = default;
        if (_screens.Count > 0 && _screens.Peek() is IPageView v)
        {
            int top = _dest.Y + v.FirstRow * _dest.Height / Chrome.Rows, bottom = _dest.Y + (v.LastRow + 1) * _dest.Height / Chrome.Rows;
            // A window smaller than the frame at scale 1 shows part of it: the view is what is in the window.
            view = Rectangle.Intersect(new Rectangle(_dest.X, top, _dest.Width, bottom - top), GraphicsDevice.Viewport.Bounds);
            placed = v.Place(view.Width, view.Height);
        }
        foreach (var gone in _pages.Keys.Where(k => !placed.Any(p => ReferenceEquals(p.Picture, k))).ToList())
        {
            _pages[gone].Dispose();
            _pages.Remove(gone);
        }
        if (placed.Count == 0)
            return;
        var before = GraphicsDevice.ScissorRectangle;
        GraphicsDevice.ScissorRectangle = view;
        _batch!.Begin(samplerState: SamplerState.LinearClamp, rasterizerState: Clipped);
        foreach (var p in placed)
        {
            if (!_pages.TryGetValue(p.Picture, out var t))
            {
                _pages[p.Picture] = t = new Texture2D(GraphicsDevice, p.Picture.Width, p.Picture.Height);
                t.SetData(p.Picture.Rgba);
            }
            _batch.Draw(t, new Rectangle(view.X + p.X, view.Y + p.Y, p.W, p.H), Color.White);
        }
        _batch.End();
        GraphicsDevice.ScissorRectangle = before;
    }

    public GoldBoxGame(Func<IScreenHost, IScreen?> firstScreen, InputBindings bindings, int scale)
    {
        _firstScreen = firstScreen;
        _scale = Math.Clamp(scale, 1, 8);
        Input = new ActionInput(bindings);
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = FrameWidth * _scale,
            PreferredBackBufferHeight = FrameHeight * _scale,
            SynchronizeWithVerticalRetrace = true,
        };
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "Gold Box: Pool of Radiance";
    }

    protected override void Initialize()
    {
        if (Stretch43)
        {
            _graphics.PreferredBackBufferHeight = 240 * _scale;
            _graphics.ApplyChanges();
        }
        base.Initialize();
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _texture = new FrameTexture(GraphicsDevice, FrameWidth, FrameHeight);
        if (_firstScreen(this) is { } s)
            _screens.Push(s);

        Window.Title = "Gold Box: " + (Problem ?? GameTitle);
    }

    public void Push(IScreen screen)
    {
        _screens.Push(screen);
        Input.Swallow();
    }

    public void Pop()
    {
        if (_screens.Count > 1)
            _screens.Pop();
        Input.Swallow();
    }

    public void Replace(IScreen screen)
    {
        _screens.Clear();
        _screens.Push(screen);
        Input.Swallow();
    }

    public void Quit() => Exit();

    public void SaveBindings() => ClientSettings.SaveBindings(Input.Bindings);

    protected override void Update(GameTime gameTime)
    {
        MakeRoomForPanels();
        ReadPads();
        var slot = PadSelection.Select(_pads, PadChoice);
        var pad = slot is { } s ? _padStates[s] : _padStates.Length > 0 ? _padStates[0] : default;
        Input.PadName = slot is { } cur && PadSelection.Numbered(_pads).FirstOrDefault(n => n.Pad.Slot == cur) is { Number: > 0 } n
            ? PadSelection.Label(n.Number, n.Pad) : null;
        ActivePad = slot;
        Input.Update(Keyboard.GetState(), pad, slot, Mouse.GetState(), gameTime.TotalGameTime, ToFrame);
        if (_screens.Count == 0)
        {
            // Nothing to play: any Cancel or click closes the window.
            if (Input.Pressed(GameAction.Cancel) || Input.Clicks.Count > 0)
                Exit();
            base.Update(gameTime);
            return;
        }
        // Hotkeys over every screen (the debug tools, docs/debug-tools.md): one that takes this frame's input (it may open
        // a screen) keeps it from the screen below, so the game never reads the key.
        foreach (var hotkey in Hotkeys)
            if (hotkey(_screens.Peek(), Input))
            {
                base.Update(gameTime);
                return;
            }
        var screen = _screens.Peek();
        if (Input.MousePosition is { } mp && Input.LastDevice == InputDevice.Mouse)
            screen.Hover(mp.X, mp.Y);
        foreach (var click in Input.Clicks)
            if (screen.MapClick(click) is { } a)
                Input.Inject(a);
        screen.Update(Input);
        base.Update(gameTime);
    }

    private PadInfo[] _pads = [];
    private GamePadState[] _padStates = [];

    /// <summary>
    /// The pad the player picked (the PAD option, <see cref="ClientSettings.Pad"/>), or null for AUTO (the first
    /// connected, as before). Read every frame through <see cref="PadSelection.Select"/>.
    /// </summary>
    public PadChoice? PadChoice { get; set; }

    /// <summary>This frame's pad slots (connected or not), for the PAD row's picker.</summary>
    public IReadOnlyList<PadInfo> Pads => _pads;

    /// <summary>This frame's state of a slot's pad (every pad, not only the one driving the game: the picker's
    /// "press a button on the pad you want").</summary>
    public GamePadState PadState(int slot) => slot >= 0 && slot < _padStates.Length ? _padStates[slot] : default;

    /// <summary>The slot driving the game this frame, or null with no pad connected.</summary>
    public int? ActivePad { get; private set; }

    private void ReadPads()
    {
        int slots = GamePad.MaximumGamePadCount;
        if (_pads.Length != slots)
        {
            _pads = new PadInfo[slots];
            _padStates = new GamePadState[slots];
        }
        for (int i = 0; i < slots; i++)
        {
            var state = GamePad.GetState(i);
            _padStates[i] = state;
            if (!state.IsConnected)
            {
                if (_pads[i].Connected)
                    Console.Error.WriteLine($"pad slot {i}: gone");
                _pads[i] = new PadInfo(i, false, "", "");
                continue;
            }
            // Asked only on a change: the name and identifier stay while the pad stays.
            if (!_pads[i].Connected)
            {
                var caps = GamePad.GetCapabilities(i);
                _pads[i] = new PadInfo(i, true, caps.DisplayName ?? "", caps.Identifier ?? "");
                Console.Error.WriteLine($"pad slot {i}: {_pads[i].Name} ({_pads[i].Identifier})");
            }
        }
    }

    /// <summary>
    /// The PAD option's AUTO rule (<see cref="PadSelection.Select"/> with no choice): the first connected one of the
    /// <paramref name="slots"/> slots (SDL hands a pad the first free slot, so after a reconnect it may sit in slot 2
    /// or later), or slot 0's state when none is connected.
    /// </summary>
    public static GamePadState FirstConnectedPad(int slots, Func<int, GamePadState> state)
    {
        for (int i = 0; i < slots; i++)
            if (state(i) is { IsConnected: true } s)
                return s;
        return slots > 0 ? state(0) : default;
    }

    /// <summary>Window pixel → frame pixel, or null outside the frame.</summary>
    private Point? ToFrame(Point p) => FramePoint((_dest.X, _dest.Y, _dest.Width, _dest.Height), p.X, p.Y) is { } f
        ? new Point(f.X, f.Y) : null;

    /// <summary>
    /// Window pixel → frame pixel through the drawn frame rectangle <paramref name="dest"/> (whatever its scale), or null
    /// outside it: the side panels' rectangles give null (they are draw-only).
    /// </summary>
    public static (int X, int Y)? FramePoint((int X, int Y, int W, int H) dest, int x, int y)
    {
        if (dest.W <= 0 || dest.H <= 0 || x < dest.X || y < dest.Y || x >= dest.X + dest.W || y >= dest.Y + dest.H)
            return null;
        return ((x - dest.X) * FrameWidth / dest.W, (y - dest.Y) * FrameHeight / dest.H);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_screens.Count > 0)
        {
            _screens.Peek().Draw(_frame, Input);
            foreach (var note in FrameNotes)
                note(_screens.Peek(), _frame, Input);
        }
        else
            _frame.Clear(0);
        var (pixels, text) = Lettered(_frame);
        _texture!.Upload(_frame, Palette, Scaling, pixels);
        var texts = new List<(IndexedFrame Frame, IReadOnlyList<TextCell> Text, Rectangle Dest)>();

        var vp = GraphicsDevice.Viewport;
        int frameH = Stretch43 ? 240 : FrameHeight;
        var all = SidePanels.Select(p => p()).ToList();
        _panelWidths = [.. all.Select(p => p?.Width ?? 0)];
        var pictures = all.OfType<IndexedFrame>().ToList();
        var layout = Layout(Scaling, ShrinkToFit, vp.Width, vp.Height, frameH, [.. pictures.Select(p => (p.Width, p.Height))]);
        pictures = pictures.Take(layout.Panels.Count).ToList();
        var (left, top, w, h) = layout.Frame;
        _dest = new Rectangle(left, top, w, h);
        texts.Add((_frame, text, _dest));

        GraphicsDevice.Clear(Color.Black);
        _batch!.Begin(samplerState: FrameScalers.Filtered(Scaling) ? SamplerState.LinearClamp : SamplerState.PointClamp);
        _batch.Draw(_texture.Texture, _dest, Color.White);
        for (int i = 0; i < pictures.Count; i++)
        {
            var panel = pictures[i];
            if (_panelTextures.Count <= i)
                _panelTextures.Add(new FrameTexture(GraphicsDevice, panel.Width, panel.Height));
            else if (_panelTextures[i].Texture.Width != panel.Width || _panelTextures[i].Texture.Height != panel.Height)
            {
                _panelTextures[i].Dispose();
                _panelTextures[i] = new FrameTexture(GraphicsDevice, panel.Width, panel.Height);
            }
            var (panelPixels, panelText) = Lettered(panel);
            _panelTextures[i].Upload(panel, Palette, pixels: panelPixels);
            var (px, py, pw, ph) = layout.Panels[i];
            texts.Add((panel, panelText, new Rectangle(px, py, pw, ph)));
            _batch.Draw(_panelTextures[i].Texture, new Rectangle(px, py, pw, ph), Color.White);
        }
        _batch.End();
        foreach (var (on, cells, dest) in texts)
            DrawLetters(on, cells, dest);
        DrawPages();
        base.Draw(gameTime);
    }

    /// <summary>
    /// The scale of the frame and how many of the side panels (their widths in list order) are drawn: the frame keeps
    /// the scale it would get alone (whole multiples, at least 1; <paramref name="frameHeight"/> 240 with the 4:3
    /// stretch), and panels are taken in order while the frame and all taken fit across the viewport at that scale.
    /// One panel alone: as lane B's rule (drawn when frame and panel fit at the frame's own scale).
    /// </summary>
    public static (int Scale, int Shown) PanelLayout(int viewportWidth, int viewportHeight, int frameHeight, IReadOnlyList<int> widths)
    {
        int scale = Math.Max(1, Math.Min(viewportWidth / FrameWidth, viewportHeight / frameHeight));
        int across = FrameWidth, shown = 0;
        foreach (int pw in widths)
        {
            if ((across + pw) * scale > viewportWidth)
                break;
            across += pw;
            shown++;
        }
        return (scale, shown);
    }

    /// <summary>Where the frame and the side panels shown are drawn (window pixels), the panels in list order.</summary>
    public sealed record ScreenLayout((int X, int Y, int W, int H) Frame, IReadOnlyList<(int X, int Y, int W, int H)> Panels);

    /// <summary>
    /// The frame's and the side panels' places in a <paramref name="viewportWidth"/> × <paramref name="viewportHeight"/>
    /// window, for the panels that give a picture (<paramref name="panels"/>: their sizes in list order).
    /// <para>
    /// Off (<paramref name="shrink"/> false), as built in s76: the frame keeps the scale it would get alone
    /// (<see cref="PanelLayout"/>), the panels that fit at that scale are taken in order, the frame is placed by
    /// <paramref name="scaling"/> in the room they leave, and each panel is drawn at that whole scale across and at the
    /// frame's drawn height (its rows × frame height ÷ 200), to the right of the frame, side by side.
    /// </para>
    /// <para>
    /// SHRINK TO FIT (docs/info-panels.md "Placement"): when the off rule already shows every panel, the same layout.
    /// Otherwise frame and panels are scaled down together as one picture (320 + the panels' widths) × frame height:
    /// Original at the largest whole multiple s ≥ 1 that fits (sharp pixels, frame and panels at s; when even s = 1 does
    /// not fit, the off rule), the other scalings at the largest fractional size that fits (aspect kept, each part's
    /// width rounded down). The group is centred.
    /// </para>
    /// </summary>
    public static ScreenLayout Layout(FrameScaling scaling, bool shrink, int viewportWidth, int viewportHeight, int frameHeight,
        IReadOnlyList<(int W, int H)> panels)
    {
        int[] widths = [.. panels.Select(p => p.W)];
        var (scale, shown) = PanelLayout(viewportWidth, viewportHeight, frameHeight, widths);
        int across = FrameWidth + widths.Sum();
        if (shrink && shown < panels.Count)
        {
            if (scaling == FrameScaling.Sharp)
            {
                int s = Math.Min(viewportWidth / across, viewportHeight / frameHeight);
                if (s >= 1)
                {
                    int h = frameHeight * s;
                    int x = (viewportWidth - across * s) / 2, y = (viewportHeight - h) / 2;
                    return Row((x, y, FrameWidth * s, h), panels, p => p.W * s);
                }
            }
            else
            {
                // The group's largest size with its aspect kept (as FrameScalers.Place does for the frame alone).
                long gw, gh;
                if ((long)viewportWidth * frameHeight <= (long)viewportHeight * across)
                    (gw, gh) = (viewportWidth, (long)viewportWidth * frameHeight / across);
                else
                    (gw, gh) = ((long)viewportHeight * across / frameHeight, viewportHeight);
                int h = (int)Math.Max(1, gh);
                int fw = (int)Math.Max(1, FrameWidth * gw / across);
                int total = fw + panels.Sum(p => (int)(p.W * gw / across));
                int x = (viewportWidth - total) / 2, y = (viewportHeight - h) / 2;
                return Row((x, y, fw, h), panels, p => (int)(p.W * gw / across));
            }
        }
        int panelsWidth = widths.Take(shown).Sum() * scale;
        var frame = FrameScalers.Place(scaling, viewportWidth - panelsWidth, viewportHeight, FrameWidth, frameHeight);
        return Row(frame, panels.Take(shown).ToList(), p => p.W * scale);
    }

    /// <summary>The panels to the right of <paramref name="frame"/>, side by side, at the frame's drawn height.</summary>
    private static ScreenLayout Row((int X, int Y, int W, int H) frame, IReadOnlyList<(int W, int H)> panels, Func<(int W, int H), int> width)
    {
        var rects = new List<(int X, int Y, int W, int H)>();
        int x = frame.X + frame.W;
        foreach (var p in panels)
        {
            int w = width(p);
            rects.Add((x, frame.Y, w, p.H * frame.H / FrameHeight));
            x += w;
        }
        return new ScreenLayout(frame, rects);
    }

    protected override void UnloadContent()
    {
        _texture?.Dispose();
        _letters?.Dispose();
        foreach (var t in _panelTextures)
            t.Dispose();
        foreach (var t in _pages.Values)
            t.Dispose();
        _batch?.Dispose();
    }
}

/// <summary>
/// When the window makes room for side panels (<see cref="GoldBoxGame.SidePanels"/>, docs/info-panels.md "Placement"):
/// only when a panel that had no picture gets one. Pure, for tests.
/// </summary>
public static class PanelRoom
{
    /// <summary>
    /// <paramref name="widths"/>: each panel's picture width now (0: none); <paramref name="shown"/>: which had a picture
    /// at the last call (updated to now). The window width to widen to (the frame and every panel with a picture, at
    /// <paramref name="scale"/>) when some panel newly has a picture and the window is narrower than that; else null.
    /// </summary>
    public static int? Widen(ref bool[] shown, IReadOnlyList<int> widths, int frameWidth, int scale, int windowWidth)
    {
        bool appeared = false;
        var now = new bool[widths.Count];
        for (int i = 0; i < widths.Count; i++)
        {
            now[i] = widths[i] > 0;
            appeared |= now[i] && !(i < shown.Length && shown[i]);
        }
        shown = now;
        if (!appeared)
            return null;
        int want = (frameWidth + widths.Sum()) * scale;
        return windowWidth < want ? want : null;
    }
}
