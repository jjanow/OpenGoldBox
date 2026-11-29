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
    private Rectangle _dest;

    public ActionInput Input { get; }

    /// <summary>Shown in the window title when there is nothing to play (no game folder): the reason.</summary>
    public string? Problem { get; init; }

    /// <summary>The colours of the frame's indices (EGA 0–15 plus the art's own palettes); null = EGA only.</summary>
    public ScreenPalette? Palette { get; init; }

    /// <summary>QoL option: show the frame at 4:3 (each pixel 1.2 times taller), off = square pixels.</summary>
    public bool Stretch43 { get; init; }

    /// <summary>
    /// Docked panels (phase 6 QoL: the party HUD, docs/info-panels.md; the automap, docs/automap.md "Docked panel"):
    /// each frame, the panels that give a picture (null: an option off) are drawn side by side to the right of the
    /// 320 × 200 frame, in list order, at the frame's scale and height, as many as the window has room for at the scale
    /// the frame alone would get (<see cref="PanelLayout"/>; a panel never makes the game smaller). With none shown the
    /// frame is laid out as without panels. Draw-only: clicks there reach no screen.
    /// </summary>
    public List<Func<IndexedFrame?>> SidePanels { get; } = [];

    /// <summary>Open the window wide enough for the side panels shown at the start (<see cref="MakeRoomForPanels"/>; the
    /// party HUD's option).</summary>
    public bool RoomForPanelsAtStart { get; init; }

    private readonly List<FrameTexture> _panelTextures = [];

    /// <summary>
    /// Widens the window so every panel giving a picture now fits beside the frame at the start's scale (only ever
    /// wider). The party HUD calls it at the start and when its option is switched on.
    /// </summary>
    public void MakeRoomForPanels()
    {
        if (GraphicsDevice is null)
            return;
        int across = FrameWidth + SidePanels.Select(p => p()?.Width ?? 0).Sum();
        var vp = GraphicsDevice.Viewport;
        int want = across * _scale;
        if (across == FrameWidth || vp.Width >= want)
            return;
        _graphics.PreferredBackBufferWidth = want;
        _graphics.PreferredBackBufferHeight = vp.Height;
        _graphics.ApplyChanges();
    }

    /// <summary>QoL option: how the frame is scaled to the window (<see cref="FrameScaling"/>); Original = as before.
    /// Changed at once from the OPTIONS page.</summary>
    public FrameScaling Scaling { get; set; }

    /// <summary>
    /// Checked each frame before the top screen's update (phase 6 debug tools): given the top screen and the input, true
    /// when the hotkey took this frame (the screen then sees nothing of it). None by default.
    /// </summary>
    public List<Func<IScreen, ActionInput, bool>> Hotkeys { get; } = [];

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
        if (RoomForPanelsAtStart)
            MakeRoomForPanels();

        if (Problem is not null)
            Window.Title = "Gold Box: " + Problem;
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
        var pad = FirstConnectedPad(GamePad.MaximumGamePadCount, i => GamePad.GetState(i));
        Input.Update(Keyboard.GetState(), pad, Mouse.GetState(), gameTime.TotalGameTime, ToFrame);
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

    /// <summary>
    /// The pad to read: the first connected one of the <paramref name="slots"/> slots (SDL hands a pad the first free
    /// slot, so after a reconnect it may sit in slot 2 or later), or slot 0's state when none is connected.
    /// </summary>
    public static GamePadState FirstConnectedPad(int slots, Func<int, GamePadState> state)
    {
        for (int i = 0; i < slots; i++)
            if (state(i) is { IsConnected: true } s)
                return s;
        return slots > 0 ? state(0) : default;
    }

    /// <summary>Window pixel → frame pixel, or null outside the frame.</summary>
    private Point? ToFrame(Point p)
    {
        if (_dest.Width == 0 || !_dest.Contains(p))
            return null;
        return new Point((p.X - _dest.X) * FrameWidth / _dest.Width, (p.Y - _dest.Y) * FrameHeight / _dest.Height);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_screens.Count > 0)
            _screens.Peek().Draw(_frame, Input);
        else
            _frame.Clear(0);
        _texture!.Upload(_frame, Palette, Scaling);

        var vp = GraphicsDevice.Viewport;
        int frameH = Stretch43 ? 240 : FrameHeight;
        var pictures = SidePanels.Select(p => p()).OfType<IndexedFrame>().ToList();
        var (scale, shown) = PanelLayout(vp.Width, vp.Height, frameH, [.. pictures.Select(p => p.Width)]);
        pictures = pictures.Take(shown).ToList();
        // The frame in the room the shown panels leave (at the frame's whole scale, so Original keeps that scale):
        // Original, whole multiples of 320 × 200 (320 × 240 under the 4:3 stretch, rows repeat unevenly as on a CRT);
        // the other scalings fill that room with the aspect kept.
        int panelsWidth = pictures.Sum(p => p.Width) * scale;
        var (left, top, w, h) = FrameScalers.Place(Scaling, vp.Width - panelsWidth, vp.Height, FrameWidth, frameH);
        _dest = new Rectangle(left, top, w, h);

        GraphicsDevice.Clear(Color.Black);
        _batch!.Begin(samplerState: FrameScalers.Filtered(Scaling) ? SamplerState.LinearClamp : SamplerState.PointClamp);
        _batch.Draw(_texture.Texture, _dest, Color.White);
        int x = left + w;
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
            _panelTextures[i].Upload(panel, Palette);
            _batch.Draw(_panelTextures[i].Texture, new Rectangle(x, _dest.Y, panel.Width * scale, panel.Height * h / FrameHeight), Color.White);
            x += panel.Width * scale;
        }
        _batch.End();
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

    protected override void UnloadContent()
    {
        _texture?.Dispose();
        foreach (var t in _panelTextures)
            t.Dispose();
        _batch?.Dispose();
    }
}
