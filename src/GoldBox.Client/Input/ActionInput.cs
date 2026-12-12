using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Input;

/// <summary>A mouse click in screen pixels of the 320×200 frame.</summary>
public readonly record struct ScreenClick(int X, int Y, bool Right);

/// <summary>
/// The one action layer: reads the keyboard, the pad and the mouse each frame and turns them into
/// <see cref="GameAction"/>s through <see cref="InputBindings"/>. Mouse clicks become actions through the screen that
/// was clicked (<see cref="Inject"/>). Remembers the device used last, for the prompts.
/// </summary>
public sealed class ActionInput(InputBindings bindings)
{
    /// <summary>Held movement repeats like the DOS keyboard's typematic: first repeat after this, then every <see cref="RepeatInterval"/>.</summary>
    public static readonly TimeSpan RepeatDelay = TimeSpan.FromMilliseconds(400), RepeatInterval = TimeSpan.FromMilliseconds(180);

    private static readonly GameAction[] Repeating =
        [GameAction.Forward, GameAction.TurnLeft, GameAction.TurnRight, GameAction.TurnAround, GameAction.MenuUp, GameAction.MenuDown, GameAction.MenuLeft, GameAction.MenuRight,
         GameAction.StepUpLeft, GameAction.StepUpRight, GameAction.StepDownLeft, GameAction.StepDownRight];

    private static readonly Buttons[] AllButtons = Enum.GetValues<Buttons>();

    private KeyboardState _prevKeys;
    private GamePadState _prevPad;
    private MouseState _prevMouse;
    private bool _mouseSeen; // a first frame's wheel value is no turn
    private readonly HashSet<GameAction> _pressed = [];
    private readonly Dictionary<GameAction, TimeSpan> _heldSince = [];
    private readonly Dictionary<GameAction, TimeSpan> _nextRepeat = [];
    private readonly List<ScreenClick> _clicks = [];
    private (InputDevice Device, string Name)? _newInput;
    private bool _newShifted;
    private bool _newShiftHeld;

    /// <summary>
    /// The Amiga program's fight keys, which take the place of the bindings' keys for these actions under the Amiga art
    /// (the pad keeps its buttons). The Amiga reads RAWKEY codes through its own table, hunk 20 +0x629 (hunk 19
    /// +0x4DA6: raw code to byte, the qualifiers never looked at): ';' (raw 0x29) and F8 (0x57) give 0x3B, the magic
    /// toggle of the fight menu (hunk 1 +0x1D5A) and of the AI's key check (+0x12A2); F6 (0x55) gives 0xE6, the
    /// all-quick key (+0x1DBA). There is no Alt-M or Alt-Q: Alt is not read, so Alt-M is M (docs/re/combat-menu.md
    /// "The Amiga's keys").
    /// </summary>
    public static readonly IReadOnlyDictionary<GameAction, string[]> AmigaFightKeys = new Dictionary<GameAction, string[]>
    {
        [GameAction.FightQuickMagic] = ["OemSemicolon", "F8"],
        [GameAction.FightAllQuick] = ["F6"],
    };

    /// <summary>Whether <see cref="AmigaFightKeys"/> apply: null (the default) follows <see cref="Play.AmigaView.On"/>.</summary>
    public bool? AmigaKeys { get; set; }

    private bool UseAmigaKeys => AmigaKeys ?? Play.AmigaView.On;

    /// <summary>The Amiga program's keys are in force (<see cref="AmigaKeys"/>, else the Amiga art).</summary>
    public bool UsesAmigaKeys => UseAmigaKeys;

    /// <summary>
    /// QoL (<see cref="ClientSettings.AmigaAltKeys"/>, user s48), off = original: with <see cref="AmigaFightKeys"/> in
    /// force the bindings' keys (DOS's Alt-M / Alt-Q) trigger those actions too.
    /// </summary>
    public bool AmigaAltKeys { get; set; }

    /// <summary>The keyboard names that trigger <paramref name="a"/>: the bindings', or the Amiga program's fixed keys
    /// (with <see cref="AmigaAltKeys"/> both).</summary>
    public IReadOnlyList<string> KeysOf(GameAction a) => KeysOf(Bindings, a, UseAmigaKeys, AmigaAltKeys);

    private static IReadOnlyList<string> KeysOf(InputBindings bindings, GameAction a, bool amiga, bool altToo) =>
        amiga && AmigaFightKeys.TryGetValue(a, out var k) ? altToo ? [.. k, .. bindings.Keys(a)] : k
        : amiga && AmigaMemberKeys.TryGetValue(a, out var m) ? [.. bindings.Keys(a), .. m]
        : amiga && AmigaMenuKeys.TryGetValue(a, out var w) ? [.. bindings.Keys(a), .. w]
        : bindings.Keys(a);

    /// <summary>
    /// The Amiga menu routine's keys that move the lit word (hunk 19 +0x4DD6, read s131): its table (hunk 20 +0x629)
    /// gives right Alt (raw 0x65) 0x06, the next word, and right Amiga (0x67; the host's right Windows or Menu key, as
    /// FS-UAE maps it) 0x04, the previous, both wrapping. FS-UAE on a three-word HMENU: right Amiga lit the last word
    /// from the first (s131; space then answered it); right Alt (s132, the host's Home mapped to it) once the second,
    /// twice the third, three times the first. Added to the bindings' keys under the Amiga art.
    /// </summary>
    public static readonly IReadOnlyDictionary<GameAction, string[]> AmigaMenuKeys = new Dictionary<GameAction, string[]>
    {
        [GameAction.MenuRight] = ["RightAlt"],
        [GameAction.MenuLeft] = ["RightWindows", "Apps"],
    };

    /// <summary>
    /// The Amiga program's keys that its table (hunk 20 +0x629) turns into keypad digits besides the keypad itself:
    /// left Shift (raw 0x60) gives '7' and left Alt (0x64) '1', which the menu routine returns with the digit flag
    /// (hunk 19 +0x57D0), so on every menu with a party selection they are Home / End, the previous / next member
    /// (FS-UAE s60, the 3D command line: left Shift lit the member above, from the first the last). Added to the
    /// bindings' keys under the Amiga art. Left Alt (FS-UAE keeps the host's, so its host Insert is mapped to it) seen
    /// on the overland's command line (s68) and the 3D command line (s69): the next member, from the first twice.
    /// </summary>
    public static readonly IReadOnlyDictionary<GameAction, string[]> AmigaMemberKeys = new Dictionary<GameAction, string[]>
    {
        [GameAction.PreviousMember] = ["LeftShift"],
        [GameAction.NextMember] = ["LeftAlt"],
    };

    public InputBindings Bindings { get; set; } = bindings;

    /// <summary>The device of the last key, button, stick push or click (prompts follow it). Starts on the keyboard.</summary>
    public InputDevice LastDevice { get; private set; } = InputDevice.Keyboard;

    /// <summary>Mouse position in frame pixels (null when outside the frame).</summary>
    public Point? MousePosition { get; private set; }

    /// <summary>A middle click on the frame this frame (read only by the debug tools).</summary>
    public bool MiddleClicked { get; private set; }

    /// <summary>
    /// The mouse wheel's notches this frame while the pointer is on the frame: positive away from the player (up),
    /// negative towards (down); 0 without a turn. Only lists that scroll read it (the folder picker).
    /// </summary>
    public int WheelSteps { get; private set; }

    /// <summary>This frame's clicks, in frame pixels.</summary>
    public IReadOnlyList<ScreenClick> Clicks => _clicks;

    /// <summary>The first new key or pad button this frame, by binding name (for rebinding).</summary>
    public (InputDevice Device, string Name)? NewInput => _newInput;

    /// <summary>
    /// The keyboard's <see cref="NewInput"/> types a capital: Shift held or Caps Lock on, not both (an Amiga keymap's
    /// letters; <see cref="GoldBox.Client.Play.TextRequest.KeepsCase"/>). False for a pad button and with no new input.
    /// </summary>
    public bool NewShifted => _newShifted;

    /// <summary>A Shift key was held with the keyboard's <see cref="NewInput"/> (Caps Lock not counted): the BIOS's
    /// shifted F-keys (<see cref="DosKeys.ExtendedScan"/>).</summary>
    public bool NewShiftHeld => _newShiftHeld;

    public bool Pressed(GameAction a) => _pressed.Contains(a);

    /// <summary>
    /// The pad buttons of <see cref="GameAction.Controls"/> (Back by default) tell a tap from a hold (user s77 decision
    /// 4, <see cref="TapHold"/>): nothing on the press; let go, <see cref="GameAction.Controls"/> is pressed (and the
    /// button is <see cref="NewInput"/>) on that frame; held <see cref="TapHold.Delay"/>, <see cref="ControlsHeld"/>
    /// until a screen takes it (<see cref="TakeControlsHold"/>: the explore screen's quick menu), and a hold no screen
    /// takes is a tap when let go. The keyboard's F1 still acts on the press.
    /// </summary>
    private readonly TapHold _controlsPad = new();
    private string? _controlsButton;

    /// <summary>A pad button of <see cref="GameAction.Controls"/> has been held <see cref="TapHold.Delay"/> and no screen took it.</summary>
    public bool ControlsHeld => _controlsPad.LongPress;

    /// <summary>Takes the held Controls button (true once); its release then does nothing.</summary>
    public bool TakeControlsHold() => _controlsPad.Take();

    /// <summary>The action's key or button is down this frame (pressed now or earlier and still held).</summary>
    public bool Held(GameAction a) => _heldSince.ContainsKey(a);

    /// <summary>An action caused by the mouse (a click a screen turned into an action).</summary>
    public void Inject(GameAction a)
    {
        _pressed.Add(a);
        _injected = true;
        LastDevice = InputDevice.Mouse;
    }

    /// <summary>
    /// The pad being read (the PAD option, <see cref="PadSelection"/>): "2 XBOX 360 CONTROLLER", or null with none
    /// connected. Shown on the controls screen; set by the game each frame.
    /// </summary>
    public string? PadName { get; set; }

    private int? _padSlot;

    /// <summary>
    /// <see cref="Update(KeyboardState, GamePadState, MouseState, TimeSpan, Func{Point, Point?})"/> with the slot the
    /// pad state comes from: when it is another slot than the last frame's (a pick on the PAD row, the chosen pad
    /// unplugged or back), the new pad's buttons already down count as held, not pressed, so the switch gives no
    /// press of its own (and a held Controls button starts no tap).
    /// </summary>
    public void Update(KeyboardState keys, GamePadState pad, int? padSlot, MouseState mouse, TimeSpan now, Func<Point, Point?> toFrame)
    {
        if (padSlot != _padSlot)
        {
            _prevPad = pad;
            _padSlot = padSlot;
            _padSwitched = true;
        }
        Update(keys, pad, mouse, now, toFrame);
        _padSwitched = false;
    }

    private bool _padSwitched, _controlsIgnored;

    /// <param name="toFrame">Window pixel → frame pixel (null outside the frame).</param>
    public void Update(KeyboardState keys, GamePadState pad, MouseState mouse, TimeSpan now, Func<Point, Point?> toFrame)
    {
        _pressed.Clear();
        _clicks.Clear();
        _newInput = null;
        _injected = false;
        WheelSteps = 0;

        // The physical keys, for the remap page: the first key new this frame, modifiers included, by its own name.
        NewPhysicalKey = null;
        foreach (var k in keys.GetPressedKeys())
            if (_prevRawKeys.IsKeyUp(k))
            {
                NewPhysicalKey = k.ToString();
                if (!IsModifier(k) && !IsShift(k))
                    break;
            }
        _prevRawKeys = keys;
        // The key remap (s105) comes before every other read: from here on the keys are the ones they give.
        keys = Remapped(keys, Bindings.Remap);

        foreach (var k in keys.GetPressedKeys())
            if (_prevKeys.IsKeyUp(k) && !IsModifier(k))
            {
                LastDevice = InputDevice.Keyboard;
                // A Shift pressed in the same frame as a letter gives way to the letter (it only changes its case).
                if (_newInput is null || (_newInput is (InputDevice.Keyboard, "LeftShift" or "RightShift") && !IsShift(k)))
                    _newInput = (InputDevice.Keyboard, Modified(keys, k.ToString()));
            }
        _newShifted = _newInput is (InputDevice.Keyboard, _) && ShiftDown(keys) != keys.CapsLock;
        _newShiftHeld = _newInput is (InputDevice.Keyboard, _) && ShiftDown(keys);
        var controlsButtons = Bindings.Buttons(GameAction.Controls);
        string? controlsDown = null;
        if (pad.IsConnected)
            foreach (var b in AllButtons)
            {
                bool isControls = controlsButtons.Contains(b.ToString());
                if (isControls && pad.IsButtonDown(b))
                    controlsDown ??= b.ToString();
                if (pad.IsButtonDown(b) && !_prevPad.IsButtonDown(b))
                {
                    LastDevice = InputDevice.Gamepad;
                    // A Controls button is new input only when let go as a tap (below).
                    if (!isControls)
                        _newInput ??= (InputDevice.Gamepad, b.ToString());
                }
            }
        // A Controls button already down on a pad switched to is ignored until let go.
        if (_padSwitched && controlsDown is not null)
            _controlsIgnored = true;
        if (controlsDown is null)
            _controlsIgnored = false;
        else if (_controlsIgnored)
            controlsDown = null;
        if (controlsDown is not null && !_controlsPad.Down)
            _controlsButton = controlsDown;
        bool controlsTap = _controlsPad.Update(controlsDown is not null, now);

        MousePosition = toFrame(mouse.Position);
        if (mouse.Position != _prevMouse.Position && MousePosition is not null)
            LastDevice = InputDevice.Mouse;
        if (MousePosition is { } mp)
        {
            if (mouse.LeftButton == ButtonState.Pressed && _prevMouse.LeftButton == ButtonState.Released)
                _clicks.Add(new ScreenClick(mp.X, mp.Y, false));
            if (mouse.RightButton == ButtonState.Pressed && _prevMouse.RightButton == ButtonState.Released)
                _clicks.Add(new ScreenClick(mp.X, mp.Y, true));
        }
        // One notch is 120 (a smaller turn of a smooth wheel still counts as one step).
        int wheel = mouse.ScrollWheelValue - _prevMouse.ScrollWheelValue;
        if (wheel != 0 && MousePosition is not null && _mouseSeen)
        {
            WheelSteps = wheel / 120 is var n and not 0 ? n : Math.Sign(wheel);
            LastDevice = InputDevice.Mouse;
        }
        _mouseSeen = true;
        // The middle button is no game gesture: only the debug tools read it (docs/debug-tools.md, the ECL monitor).
        MiddleClicked = MousePosition is not null && mouse.MiddleButton == ButtonState.Pressed
            && _prevMouse.MiddleButton == ButtonState.Released;

        foreach (var a in Enum.GetValues<GameAction>())
        {
            // Controls' pad buttons go through the tap / hold rule (above), not the press edge.
            bool padToo = a != GameAction.Controls;
            bool down = IsDown(a, keys, pad, padToo), was = IsDown(a, _prevKeys, _prevPad, padToo);
            if (down && !was && !HeldThrough(a, keys, pad, padToo))
            {
                _pressed.Add(a);
                _heldSince[a] = now;
                _nextRepeat[a] = now + RepeatDelay;
            }
            else if (down && Repeating.Contains(a) && _nextRepeat.TryGetValue(a, out var next) && now >= next)
            {
                _pressed.Add(a);
                _nextRepeat[a] = now + RepeatInterval;
            }
            else if (!down)
            {
                _heldSince.Remove(a);
                _nextRepeat.Remove(a);
            }
        }
        if (controlsTap)
        {
            _pressed.Add(GameAction.Controls);
            if (_controlsButton is { } name)
                _newInput ??= (InputDevice.Gamepad, name);
        }

        _prevKeys = keys;
        _prevPad = pad;
        _prevMouse = mouse;
    }

    private KeyboardState _prevRawKeys;

    /// <summary>
    /// The first physical key pressed this frame (a modifier only when nothing else was), by its MonoGame name, before
    /// the key remap (<see cref="InputBindings.Remap"/>). Read only by the remap page (<see cref="Screens.KeyRemapScreen"/>),
    /// so a key remapped away can still be chosen there.
    /// </summary>
    public string? NewPhysicalKey { get; private set; }

    /// <summary>
    /// The keyboard state as the remap gives it: each key held gives the key it is remapped to (or itself); two keys
    /// may swap. Caps Lock and Num Lock stay as they are. An empty remap returns the state unchanged.
    /// </summary>
    public static KeyboardState Remapped(KeyboardState keys, IReadOnlyDictionary<string, string> remap)
    {
        if (remap.Count == 0)
            return keys;
        var held = keys.GetPressedKeys();
        var given = new List<Keys>(held.Length);
        foreach (var k in held)
        {
            var to = remap.TryGetValue(k.ToString(), out var name) && Enum.TryParse<Keys>(name, out var t) ? t : k;
            if (to != Keys.None && !given.Contains(to))
                given.Add(to);
        }
        return new KeyboardState([.. given], keys.CapsLock, keys.NumLock);
    }

    private static bool IsModifier(Keys k) =>
        k is Keys.LeftAlt or Keys.RightAlt or Keys.LeftControl or Keys.RightControl;

    private static bool IsShift(Keys k) => k is Keys.LeftShift or Keys.RightShift;

    private static bool ShiftDown(KeyboardState keys) => keys.IsKeyDown(Keys.LeftShift) || keys.IsKeyDown(Keys.RightShift);

    private static bool AltDown(KeyboardState keys) => keys.IsKeyDown(Keys.LeftAlt) || keys.IsKeyDown(Keys.RightAlt);
    private static bool CtrlDown(KeyboardState keys) => keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl);

    /// <summary>A key's binding name with the modifiers held: "Alt+M", "Ctrl+S", "Ctrl+Alt+X", or the bare name.</summary>
    private static string Modified(KeyboardState keys, string name) =>
        (CtrlDown(keys) ? "Ctrl+" : "") + (AltDown(keys) ? "Alt+" : "") + name;

    /// <summary>
    /// A key binding is down: "Alt+M" / "Ctrl+S" need exactly those modifiers held (the original's Alt-M, Ctrl-S), and a
    /// bare key does not count while Alt or Ctrl is held, so Alt-M is not also M.
    /// </summary>
    internal static bool KeyDown(KeyboardState keys, string binding)
    {
        bool alt = false, ctrl = false;
        var name = binding;
        while (true)
        {
            if (name.StartsWith("Alt+", StringComparison.Ordinal)) { alt = true; name = name[4..]; }
            else if (name.StartsWith("Ctrl+", StringComparison.Ordinal)) { ctrl = true; name = name[5..]; }
            else break;
        }
        // A modifier bound alone ("LeftAlt") is down with itself held.
        return Enum.TryParse<Keys>(name, out var k) && keys.IsKeyDown(k)
            && (AltDown(keys) == alt || k is Keys.LeftAlt or Keys.RightAlt)
            && (CtrlDown(keys) == ctrl || k is Keys.LeftControl or Keys.RightControl);
    }

    private bool IsDown(GameAction a, KeyboardState keys, GamePadState pad, bool padToo = true)
    {
        foreach (var name in KeysOf(a))
            if (KeyDown(keys, name))
                return true;
        if (padToo && pad.IsConnected)
            foreach (var name in Bindings.Buttons(a))
                if (Enum.TryParse<Buttons>(name, out var b) && pad.IsButtonDown(b))
                    return true;
        return false;
    }

    /// <summary>
    /// The action is down only because a modifier changed while its key stayed held: Ctrl let go a frame before S
    /// (xdotool and many hands release Ctrl first) makes the bare "S" binding true, which is no key press. The BIOS
    /// types a key only when it goes down (Ctrl-S, then nothing on the release), so neither does the Client: every key
    /// binding down now had its key already down last frame, and no pad button is new.
    /// </summary>
    private bool HeldThrough(GameAction a, KeyboardState keys, GamePadState pad, bool padToo)
    {
        bool any = false;
        foreach (var name in KeysOf(a))
        {
            if (!KeyDown(keys, name))
                continue;
            var bare = name[(name.LastIndexOf('+') + 1)..];
            if (!Enum.TryParse<Keys>(bare, out var k) || IsModifier(k) || _prevKeys.IsKeyUp(k))
                return false;
            any = true;
        }
        if (padToo && pad.IsConnected)
            foreach (var name in Bindings.Buttons(a))
                if (Enum.TryParse<Buttons>(name, out var b) && pad.IsButtonDown(b))
                    return false;
        return any;
    }

    /// <summary>Forget held keys (after a screen change, so a held key does not act on the new screen at once).</summary>
    public void Swallow()
    {
        _pressed.Clear();
        _clicks.Clear();
        MiddleClicked = false;
        WheelSteps = 0;
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The key buffer (docs/re/view3d.md "Keys while the program is busy")
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// QoL (<see cref="ClientSettings.SkipPauses"/>), off = original: Confirm or a click ends a pause early and keys
    /// pressed during a pause are dropped. Off, a pause cannot be cut short and its keys wait for the next key read.
    /// </summary>
    public bool SkipPauses { get; set; }

    /// <summary>Ctrl-S changes the sound when the first key of a game read is taken.</summary>
    public Action? ToggleSound { get; set; }

    /// <summary>Ctrl-T changes the music the same way (SotSB's Amiga program, <c>h0:31e56</c>); null elsewhere.</summary>
    public Action? ToggleMusic { get; set; }

    /// <summary>A key or button press waiting in the buffer: its actions, its name, and the bytes the BIOS holds for it
    /// (<see cref="DosKeys.Of"/>; null for a pad button, a held key's repeat or a key the PC has no BIOS key for).</summary>
    private sealed record Waiting(HashSet<GameAction> Pressed, (InputDevice Device, string Name)? New, (byte Ascii, byte Scan)? Dos,
        bool Shifted = false, bool ShiftHeld = false);

    /// <summary>The BIOS type-ahead buffer holds 15 keys; a key pressed when it is full is lost (DOSBox-X s24).</summary>
    public const int BufferSize = 15;

    private readonly List<Waiting> _waiting = [];
    private bool _injected;

    /// <summary>A key or pad button pressed while the program was not reading keys, waiting for the next read.</summary>
    public bool HasBuffered => _waiting.Count > 0;

    /// <summary>The number of presses waiting (at most <see cref="BufferSize"/>).</summary>
    public int Buffered => _waiting.Count;

    /// <summary>
    /// Called once a frame by a screen, after its own Controls check: whether the game logic reads keys now. While it
    /// does not read (a pause, the text typing out), this frame's key or pad press waits in the buffer (up to
    /// <see cref="BufferSize"/>, later ones lost) and the frame acts on nothing; mouse clicks are not keys and are
    /// dropped. A frame that reads with presses waiting (its own new press, if any, joins them last) gets what the
    /// program's GetKey (START 0x89E9) makes of them (<see cref="Resolve"/>), and the buffer is empty after it. With
    /// <see cref="SkipPauses"/> nothing is kept and the frame's input stays (the screen ends the pause on Confirm).
    /// <paramref name="scanRead"/> false: the reader calls GetKey once and does not read an extended key's scan code
    /// (a key wait 0x7C85, line input 0x7ABB: <see cref="ResolveSingle"/>).
    /// </summary>
    public void ReadingKeys(bool reading, bool scanRead = true)
    {
        if (reading)
        {
            if (_waiting.Count == 0)
            {
                if (_newInput is (InputDevice.Keyboard, "Ctrl+S"))
                    ToggleSound?.Invoke();
                else if (_newInput is (InputDevice.Keyboard, "Ctrl+T"))
                    ToggleMusic?.Invoke();
                return;
            }
            if (_injected)
            {
                Discard();
                return;
            }
            if (_pressed.Count > 0 || _newInput is not null)
                Keep();
            ToggleSoundIfRead(_waiting[0]);
            Waiting? read;
            if (!scanRead && _waiting.Count > 0 && _waiting[0].Dos is { Ascii: 0 } first)
                read = ResolveSingle(first.Scan);
            else
            {
                read = Resolve(_waiting, Bindings, UseAmigaKeys, AmigaAltKeys);
                Discard();
            }
            _pressed.Clear();
            _newInput = null;
            _newShifted = false;
            _newShiftHeld = false;
            if (read is null)
                return;
            _pressed.UnionWith(read.Pressed);
            _newInput = read.New;
            _newShifted = read.Shifted;
            _newShiftHeld = read.ShiftHeld;
            if (read.New is { } n)
                LastDevice = n.Device;
            return;
        }
        if (SkipPauses)
            return;
        if (!_injected && (_pressed.Count > 0 || _newInput is not null))
            Keep();
        _pressed.Clear();
        _clicks.Clear();
        _newInput = null;
        _newShifted = false;
        _newShiftHeld = false;
    }

    private void ToggleSoundIfRead(Waiting key)
    {
        if (key.Dos is { Ascii: 0x13 })
            ToggleSound?.Invoke();
        else if (key.Dos is { Ascii: 0x14 })
            ToggleMusic?.Invoke();
    }

    private void Keep()
    {
        if (_waiting.Count >= BufferSize)
            return;
        var dos = _newInput is (InputDevice.Keyboard, var name) ? DosKeys.Of(name) : null;
        _waiting.Add(new Waiting([.. _pressed], _newInput, dos, _newShifted, _newShiftHeld));
    }

    /// <summary>
    /// What one read takes from the waiting presses (all of them go). GetKey reads a key; unless it is 0 (an extended
    /// key) it reads every key waiting and keeps the last byte, and a reader that got 0 calls GetKey again for the scan
    /// code, which drains the rest the same way (menu 0x2CE4F, the AI's check 0xBB97/0xBBA5). So the program gets the
    /// last byte of the buffer, as a character when the first key was not extended and as an extended code when it
    /// was (DOSBox-X s24, party menu: X then Right reads 'M', Modify; Right then C reads an extended 'c', nothing).
    /// A single press, or a last one with no BIOS bytes (a pad button), is read as itself; a byte no key gives reads
    /// as nothing.
    /// </summary>
    private static Waiting? Resolve(List<Waiting> waiting, InputBindings bindings, bool amiga, bool altToo)
    {
        var last = waiting[^1];
        if (waiting.Count == 1 || last.Dos is not { } l)
            return last;
        byte code = l.Ascii != 0 ? l.Ascii : l.Scan;
        bool extended = waiting[0].Dos is { Ascii: 0 };
        if (extended == (l.Ascii == 0))
            return last;
        string? name = extended ? DosKeys.OfScan(code) : DosKeys.OfCharacter(code);
        if (name is null)
            return null;
        var pressed = new HashSet<GameAction>();
        foreach (var a in Enum.GetValues<GameAction>())
            if (KeysOf(bindings, a, amiga, altToo).Contains(name))
                pressed.Add(a);
        return new Waiting(pressed, (InputDevice.Keyboard, name), DosKeys.Of(name));
    }

    /// <summary>
    /// A reader that calls GetKey once (the key wait 0x7C85 at 0x7CC1, line input at START 0x7ABB, the number input
    /// 0x24F84, …) with an extended key first: it gets that key's 0 and nothing more is read, so the first press is
    /// read as itself and its scan code stays waiting (Crt's ReadKey keeps it) ahead of the rest, where the next read
    /// takes it as a character (DOSBox-X s24: Right at the character-name prompt typed M).
    /// </summary>
    private Waiting ResolveSingle(byte scan)
    {
        var first = _waiting[0];
        _waiting.RemoveAt(0);
        string? name = DosKeys.OfCharacter(scan);
        var pressed = new HashSet<GameAction>();
        if (name is not null)
            foreach (var a in Enum.GetValues<GameAction>())
                if (KeysOf(a).Contains(name))
                    pressed.Add(a);
        _waiting.Insert(0, new Waiting(pressed, name is null ? null : (InputDevice.Keyboard, name), (scan, 0)));
        return first;
    }

    /// <summary>
    /// Empties the key buffer: the program's reads that take a waiting key and act on none (START 0x8AB2, called by
    /// the fight start 0xE402 and the setup loop 0xDFC6).
    /// </summary>
    public void Discard() => _waiting.Clear();

    /// <summary>
    /// The AI's key check (GAME.OVR 0xBB81) on the logic thread while the screen waits: the waiting presses are read
    /// (the buffer empties; <see cref="Resolve"/>) and the code compared, extended or not: 0x20 (space,
    /// <see cref="GameAction.FightManual"/>, the pad's right-stick press), 0x32 (Alt-M, <see cref="GameAction.FightQuickMagic"/>;
    /// the '2' key gives it too) and 0x2D (Alt-X, <see cref="GameAction.FightAltX"/>; also '-'); 0 for any other key
    /// (taken, no effect) or none. A click during a pause is dropped, so the mouse has no way to it.
    /// </summary>
    public byte TakeAiKey()
    {
        if (_waiting.Count == 0)
            return 0;
        ToggleSoundIfRead(_waiting[0]);
        bool amiga = UseAmigaKeys;
        var read = Resolve(_waiting, Bindings, amiga, AmigaAltKeys);
        Discard();
        if (read is null)
            return 0;
        if (read.Pressed.Contains(GameAction.FightManual)) return 0x20;
        if (read.Pressed.Contains(GameAction.FightQuickMagic)) return 0x32;
        // The Amiga's check (hunk 1 +0x127E) compares its own key byte with 0x3B (the magic toggle, AmigaFightKeys) and
        // space only: no Alt-X, and '2' is not the toggle there.
        if (amiga)
            return read.Dos is { Ascii: 0x20 } ? (byte)0x20 : (byte)0;
        if (read.Pressed.Contains(GameAction.FightAltX)) return 0x2D;
        byte code = read.Dos is { } d ? d.Ascii != 0 ? d.Ascii : d.Scan : (byte)0;
        return code is 0x20 or 0x32 or 0x2D ? code : (byte)0;
    }

    /// <summary>A pause may end early this frame (QoL <see cref="SkipPauses"/> on and Confirm pressed or a click made).</summary>
    public bool SkipsPause => SkipPauses && (Pressed(GameAction.Confirm) || _clicks.Count > 0);
}
