namespace GoldBox.Core.Explore;

/// <summary>
/// PoD's text input on the bottom row, root segment 047F (docs/re/pod-start-menu.md section 12), the program's routines
/// whole, fed one ReadKey byte at a time so a host can drive them from its own loop:
/// <list type="bullet">
/// <item>the line input PoD <c>root:4f01</c> (<see cref="PodLineInput"/>; INPUTSTR, the name in Create);</item>
/// <item>the number input PoD <c>root:51fa</c> (<see cref="PodNumberInput"/>; INPUTNUM, the money screens);</item>
/// <item>the row-24 key prompt PoD <c>root:531e</c> (<see cref="PodKeyPrompt"/>);</item>
/// <item>the key read with the mouse or joystick of PoD <c>root:6887</c>, its readers PoD <c>root:67e8</c> / PoD
/// <c>root:6735</c> (<see cref="PodInput.KeyWhileBusy"/>);</item>
/// <item>the row blank PoD <c>root:4afb</c> (<see cref="Blank"/>) and the box blank PoD <c>root:5524</c> in VGA
/// (<see cref="BoxBlank"/>).</item>
/// </list>
/// Checked against the program (<c>tools/scripts/pod_input_oracle.py</c>, PodInputTests). Not ported (N): PoD
/// <c>root:5887</c>, the glyph routine's Tandy pixel write (DS:8834 = 1; Curse's <c>root:5ac1</c>): the engine draws
/// EGA / VGA.
/// </summary>
public static class PodInput
{
    /// <summary>The bottom row the inputs use.</summary>
    public const int Row = 24;

    /// <summary>
    /// PoD <c>root:4afb(column, row, colour, count)</c>: nothing when column &gt; 39 or row &gt; 24; else <paramref name="count"/>
    /// spaces from the column in the colour on the same colour (the glyph routine, upper-case flag set), between the
    /// mouse hide / show.
    /// </summary>
    public static void Blank(IPodTextOut o, int col, int row, byte colour, int count)
    {
        if ((byte)col > 0x27 || (byte)row > 0x18)
            return;
        o.Glyph((byte)col, (byte)row, (byte)' ', count & 0xFF, colour, colour, true);
    }

    /// <summary>PoD <c>root:57a2(b)</c>: Str of a byte (decimal, no padding; Curse's <c>tpov_00ed:10cc</c>).</summary>
    public static string Str(byte b) => b.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The joystick's eight directions as keys (DS:7D72, PoD <c>root:6735</c>): up, up-right, right, … up-left = the keypad's 8 9 6 3 2 1 4 7.</summary>
    public static ReadOnlySpan<byte> JoystickKeys => "89632147"u8;

    /// <summary>
    /// The key read of PoD <c>root:6887</c> up to its control keys (<c>:688d</c>–<c>:68eb</c>; Ctrl-S / Ctrl-U / Ctrl-C after it
    /// are <c>PodSoundUnit</c>'s): DS:C5C5 (the key came from the mouse) = 0; a key waiting is read. Else, with the mouse
    /// (DS:C5C4) or the joystick (DS:C60C) present, the nested reader runs until a key is waiting or the device gives one:
    /// the mouse's PoD <c>root:67e8</c> (the state PoD <c>root:6e42</c>: buttons 1 = Return, 2 = Escape, DS:C5C5 = 1; other
    /// buttons end the wait with no key) when the mouse is present, else the joystick's PoD <c>root:6735</c> (PoD
    /// <c>root:72ed</c>: a direction below 8 = <see cref="JoystickKeys"/>, else button 1 = Return, 2 = Escape; others
    /// end the wait with no key); then a key waiting is read over it. With neither: 0 in the demo (DS:880E), else a key
    /// read (ReadKey). "No key" leaves the routine's key byte as it was: the stack's leftover, <paramref name="leftover"/>
    /// here `[?]` (the program's own byte is whatever the stack held).
    /// </summary>
    public static byte KeyWhileBusy(Func<bool> keyPressed, Func<byte> readKey, bool mouse, bool joystick, bool demo,
        Func<int> mouseButtons, Func<(byte Direction, int Buttons)> stick, out bool fromMouse, byte leftover = 0)
    {
        fromMouse = false;
        if (keyPressed())
            return readKey();
        if (!mouse && !joystick)
            return demo ? (byte)0 : readKey();
        byte key = leftover;
        bool done = false;
        while (!keyPressed() && !done)
        {
            if (mouse)
            {
                int b = mouseButtons();
                if (b != 0)
                {
                    if (b == 1)
                        key = 13;
                    else if (b == 2)
                        key = 27;
                    fromMouse = true;
                    done = true;
                }
            }
            else
            {
                var (dir, b) = stick();
                if (dir < 8 || b != 0)
                {
                    if (dir < 8)
                        key = JoystickKeys[dir];
                    else if (b == 1)
                        key = 13;
                    else if (b == 2)
                        key = 27;
                    done = true;
                }
            }
        }
        return keyPressed() ? readKey() : key;
    }

    /// <summary>
    /// PoD <c>root:5524(x0, y0, x1, y1, colour)</c> in VGA (DS:8834 = 2), between the mouse hide / show: for each pixel
    /// row y0·8 .. (y1 + 1)·8 − 1 (16-bit, inclusive; none when the first is past the last) the bytes from offset
    /// y0·0xA00 + x0·8 (+ 320 a row, 16-bit) set to the colour, (x1 − x0 + 1)·8 of them (FillChar, a word count).
    /// <paramref name="screen"/> is the A000 segment (65,536 bytes, or the 64,000 shown: writes past it are dropped).
    /// The EGA (DS:8834 = 0, root:48a7 on both planes pages) and Tandy (1) paths are the engine's N.
    /// </summary>
    public static void BoxBlank(byte[] screen, int x0, int y0, int x1, int y1, byte colour)
    {
        ushort di = (ushort)((byte)y0 * 0xA00 + (byte)x0 * 8);
        int last = (((byte)y1 + 1) * 8 - 1) & 0xFFFF;
        int width = (((byte)x1 - (byte)x0 + 1) * 8) & 0xFFFF;
        for (int r = (byte)y0 * 8; r <= last; r++)
        {
            for (int k = 0; k < width; k++)
            {
                int a = (ushort)(di + k);
                if (a < screen.Length)
                    screen[a] = colour;
            }
            di = (ushort)(di + 0x140);
        }
    }
}

/// <summary>
/// PoD <c>root:4f01(prompt, fg, bg, maxLen)</c>, the line input (a string[40] function). Row 24 blanked (0 on 0), the
/// prompt (cut to 40) at column 0 in fg on bg; the column c = the prompt's length. Each round: the cursor, a space in 15
/// on 15 at c + 1; a key (CRT ReadKey). A 0 reads a second key and maps keypad scan codes to digits: 0x47 '7', 0x48
/// '8', 0x49 '9', 0x4B '4', <b>0x20 '5'</b> (the program's: Alt+D, not the keypad's 0x4C), 0x4D '6', 0x4F '1', 0x50
/// '2', 0x51 '3', 0x52 '0', any other 0. Then, n the text's length: a space is added when 0 &lt; n &lt; maxLen (never
/// first); '!'..'z' when n &lt; maxLen; each drawn at c + 1 in 15 on 0 and c + 1; Backspace (8) when n &gt; 0 drops the
/// last character, blanks two cells from c in 0 and c − 1; anything else nothing. The rounds end after Return (13),
/// Escape (27) or any key while the demo flag DS:880E is set. Then row 24 blanked, trailing spaces cut, the text
/// upper-cased (Turbo Pascal's UpCase: a–z) and returned (cut to 40). Escape returns the text too.
/// </summary>
public sealed class PodLineInput
{
    private readonly IPodTextOut _o;
    private readonly byte[] _prompt;
    private readonly List<byte> _text = [];
    private bool _extended;

    public PodLineInput(IPodTextOut output, byte[] prompt, byte fg, byte bg, byte maxLen, bool demo = false)
    {
        _o = output;
        _prompt = prompt.Length > 40 ? prompt[..40] : prompt;
        Fg = fg;
        Bg = bg;
        MaxLength = maxLen;
        Demo = demo;
    }

    public byte Fg { get; }
    public byte Bg { get; }
    public byte MaxLength { get; }

    /// <summary>DS:880E, the demo flag: any key ends the input.</summary>
    public bool Demo { get; set; }

    /// <summary>The column of the last character drawn ([bp-0x2a], a byte).</summary>
    public byte Column { get; private set; }

    /// <summary>The text typed so far.</summary>
    public IReadOnlyList<byte> Text => _text;

    public bool Done { get; private set; }

    /// <summary>The routine's answer once <see cref="Done"/> (at most 40 bytes).</summary>
    public byte[] Result { get; private set; } = [];

    /// <summary>The routine's first draws: row 24 blanked, the prompt, the first cursor.</summary>
    public PodLineInput Start()
    {
        PodInput.Blank(_o, 0, PodInput.Row, 0, 0x28);
        new PodText(_o).String(0, PodInput.Row, Fg, Bg, _prompt);
        Column = (byte)_prompt.Length;
        Cursor();
        return this;
    }

    private void Cursor() => PodInput.Blank(_o, Column + 1, PodInput.Row, 15, 1);

    /// <summary>One byte of CRT ReadKey (0 then a scan code for an extended key). True when the input has ended.</summary>
    public bool Key(byte k)
    {
        if (Done)
            return true;
        if (!_extended && k == 0)
        {
            _extended = true;
            return false;
        }
        if (_extended)
        {
            _extended = false;
            k = k switch
            {
                0x47 => (byte)'7', 0x48 => (byte)'8', 0x49 => (byte)'9', 0x4B => (byte)'4', 0x20 => (byte)'5',
                0x4D => (byte)'6', 0x4F => (byte)'1', 0x50 => (byte)'2', 0x51 => (byte)'3', 0x52 => (byte)'0', _ => 0,
            };
        }
        int n = _text.Count;
        var text = new PodText(_o);
        if (k == (byte)' ')
        {
            if (n != 0 && n < MaxLength)
            {
                _text.Add((byte)' ');
                Column++;
                text.String(Column, PodInput.Row, 15, 0, [(byte)' ']);
            }
        }
        else if (k is >= 0x21 and <= 0x7A)
        {
            if (n < MaxLength)
            {
                _text.Add(k);
                Column++;
                text.String(Column, PodInput.Row, 15, 0, [k]);
            }
        }
        else if (k == 8 && n > 0)
        {
            _text.RemoveAt(n - 1);
            PodInput.Blank(_o, Column, PodInput.Row, 0, 2);
            Column--;
        }
        if (k is 13 or 27 || Demo)
        {
            Finish();
            return true;
        }
        Cursor();
        return false;
    }

    private void Finish()
    {
        PodInput.Blank(_o, 0, PodInput.Row, 0, 0x28);
        int n = _text.Count;
        while (n > 0 && _text[n - 1] == (byte)' ')
            n--;
        var r = new byte[Math.Min(n, 40)];
        for (int i = 0; i < r.Length; i++)
            r[i] = _text[i] is >= (byte)'a' and <= (byte)'z' ? (byte)(_text[i] - 0x20) : _text[i];
        Result = r;
        Done = true;
    }
}

/// <summary>
/// PoD <c>root:51fa(prompt, fg, bg, maxLen)</c>, the number input (a longint function): the line input
/// (<see cref="PodLineInput"/>) with the same arguments, its answer cut to 10 characters. Empty: 0. Else each character
/// must be a digit (the set CS:09EA, '0'..'9'; the index is the global byte DS:B16D, left one past the last checked)
/// and Turbo Pascal's Val must read it with no error (a value past 2,147,483,647 is an error) and not below 0; any
/// failure asks again (the prompt redrawn). Escape is read as Return.
/// </summary>
public sealed class PodNumberInput
{
    private readonly IPodTextOut _o;
    private readonly byte[] _prompt;
    private readonly byte _fg, _bg, _max;
    private PodLineInput _line;

    public PodNumberInput(IPodTextOut output, byte[] prompt, byte fg, byte bg, byte maxLen)
    {
        _o = output;
        _prompt = prompt.Length > 40 ? prompt[..40] : prompt;
        (_fg, _bg, _max) = (fg, bg, maxLen);
        _line = new PodLineInput(output, _prompt, fg, bg, maxLen);
    }

    public bool Done { get; private set; }

    public int Value { get; private set; }

    /// <summary>DS:B16D after the check (<c>null</c>: not written, the text was empty).</summary>
    public byte? Index { get; private set; }

    public PodLineInput Line => _line;

    public PodNumberInput Start()
    {
        _line.Start();
        return this;
    }

    public bool Key(byte k)
    {
        if (Done)
            return true;
        if (!_line.Key(k))
            return false;
        var t = _line.Result.Length > 10 ? _line.Result[..10] : _line.Result;
        if (t.Length == 0)
        {
            Value = 0;
            Done = true;
            return true;
        }
        bool ok = true;
        int i = 1;
        while (i <= t.Length && ok)
        {
            ok = t[i - 1] is >= (byte)'0' and <= (byte)'9';
            i++;
        }
        Index = (byte)i;
        if (ok && Val(t, out int v) && v >= 0)
        {
            Value = v;
            Done = true;
            return true;
        }
        _line = new PodLineInput(_o, _prompt, _fg, _bg, _max).Start();
        return false;
    }

    /// <summary>Turbo Pascal's Val of a longint on a string of digits: false past 2,147,483,647.</summary>
    public static bool Val(ReadOnlySpan<byte> digits, out int value)
    {
        long v = 0;
        foreach (var d in digits)
        {
            v = v * 10 + (d - '0');
            if (v > int.MaxValue)
            {
                value = 0;
                return false;
            }
        }
        value = (int)v;
        return true;
    }
}

/// <summary>
/// PoD <c>root:531e(fg, bg, prompt)</c>, the row-24 key prompt: row 24 blanked (0 on 0), the prompt (cut to 40) at column
/// 0 in fg on bg, keys read (root:6887) until Return or Escape (the set CS:0B0E); then, when that key came from a mouse
/// button (DS:C5C5: cleared by every root:6887, set by its mouse reader root:67e8; <see cref="PodInput.KeyWhileBusy"/>'s
/// fromMouse), the mouse state polled (root:6e42) until no button is down. The row is left as it is; nothing is returned.
/// </summary>
public sealed class PodKeyPrompt(IPodTextOut output, byte[] prompt, byte fg, byte bg)
{
    public bool Done { get; private set; }

    /// <summary>Waiting for the buttons to be let go (after the key).</summary>
    public bool WaitingForButtons { get; private set; }

    public PodKeyPrompt Start()
    {
        PodInput.Blank(output, 0, PodInput.Row, 0, 0x28);
        new PodText(output).String(0, PodInput.Row, fg, bg, prompt.Length > 40 ? prompt[..40] : prompt);
        return this;
    }

    /// <summary>One key read; true when the prompt is answered (and, with the mouse, its first poll is due: <see cref="Buttons"/>).</summary>
    public bool Key(byte k, bool fromMouse = false)
    {
        if (Done || WaitingForButtons || k is not (13 or 27))
            return Done;
        if (fromMouse)
            WaitingForButtons = true;
        else
            Done = true;
        return true;
    }

    /// <summary>One poll of the mouse buttons after the key; done when none is down.</summary>
    public bool Buttons(int down)
    {
        if (WaitingForButtons && down == 0)
        {
            WaitingForButtons = false;
            Done = true;
        }
        return Done;
    }
}
