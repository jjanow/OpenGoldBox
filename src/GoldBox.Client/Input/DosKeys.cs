namespace GoldBox.Client.Input;

/// <summary>
/// What a key gives the program through the BIOS (INT 16h function 0, read by the Crt unit's ReadKey): a character, or
/// for an extended key 0 then its scan code (docs/re/view3d.md "Keys while the program is busy"). The Client's key
/// names (MonoGame <c>Keys</c> names, with "Alt+" / "Ctrl+" as <see cref="ActionInput"/> writes them) both ways.
/// </summary>
public static class DosKeys
{
    /// <summary>The scan codes of the letter keys, A..Z (US layout).</summary>
    private static readonly byte[] LetterScan =
        [0x1E, 0x30, 0x2E, 0x20, 0x12, 0x21, 0x22, 0x23, 0x17, 0x24, 0x25, 0x26, 0x32, 0x31, 0x18, 0x19, 0x10, 0x13,
         0x1F, 0x14, 0x16, 0x2F, 0x11, 0x2D, 0x15, 0x2C];

    /// <summary>Extended keys (character 0): the arrows, Home, End, PgUp, PgDn, Ins, Del, F1..F10.</summary>
    private static readonly Dictionary<string, byte> Extended = new()
    {
        ["Up"] = 0x48, ["Down"] = 0x50, ["Left"] = 0x4B, ["Right"] = 0x4D, ["Home"] = 0x47, ["End"] = 0x4F,
        ["PageUp"] = 0x49, ["PageDown"] = 0x51, ["Insert"] = 0x52, ["Delete"] = 0x53,
        ["F1"] = 0x3B, ["F2"] = 0x3C, ["F3"] = 0x3D, ["F4"] = 0x3E, ["F5"] = 0x3F, ["F6"] = 0x40, ["F7"] = 0x41,
        ["F8"] = 0x42, ["F9"] = 0x43, ["F10"] = 0x44,
    };

    /// <summary>Keys that give a character (the keypad with NumLock on).</summary>
    private static readonly Dictionary<string, char> Plain = new()
    {
        ["Space"] = ' ', ["Enter"] = '\r', ["Escape"] = '\x1B', ["Back"] = '\b', ["Tab"] = '\t',
        ["OemMinus"] = '-', ["OemPlus"] = '=', ["OemComma"] = ',', ["OemPeriod"] = '.', ["OemQuestion"] = '/',
        ["OemSemicolon"] = ';', ["OemQuotes"] = '\'', ["OemOpenBrackets"] = '[', ["OemCloseBrackets"] = ']',
        ["OemPipe"] = '\\', ["OemTilde"] = '`',
        ["Add"] = '+', ["Subtract"] = '-', ["Multiply"] = '*', ["Divide"] = '/', ["Decimal"] = '.',
    };

    /// <summary>
    /// The bytes ReadKey returns for a key name: (character, scan code); character 0 is an extended key (the scan code
    /// comes next). Null for a name the PC keyboard has no BIOS key for (Ctrl+Alt, F11, F12, …).
    /// </summary>
    public static (byte Ascii, byte Scan)? Of(string name)
    {
        bool alt = false, ctrl = false;
        while (true)
        {
            if (name.StartsWith("Alt+", StringComparison.Ordinal)) { alt = true; name = name[4..]; }
            else if (name.StartsWith("Ctrl+", StringComparison.Ordinal)) { ctrl = true; name = name[5..]; }
            else break;
        }
        if (alt && ctrl)
            return null;
        if (name.Length == 1 && name[0] is >= 'A' and <= 'Z')
        {
            byte scan = LetterScan[name[0] - 'A'];
            return alt ? ((byte)0, scan) : ctrl ? ((byte)(name[0] - 'A' + 1), scan) : ((byte)char.ToLowerInvariant(name[0]), scan);
        }
        if (alt || ctrl)
            return null;
        if (name.Length == 2 && name[0] == 'D' && char.IsAsciiDigit(name[1]))
            return ((byte)name[1], (byte)(name[1] == '0' ? 0x0B : name[1] - '0' + 1));
        if (name.StartsWith("NumPad", StringComparison.Ordinal) && name.Length == 7 && char.IsAsciiDigit(name[6]))
            return ((byte)name[6], 0);
        if (Extended.TryGetValue(name, out byte s))
            return (0, s);
        return Plain.TryGetValue(name, out char c) ? ((byte)c, 0) : null;
    }

    /// <summary>The key name of a character the program reads (a letter upper case), or null when no key gives it.</summary>
    public static string? OfCharacter(byte c)
    {
        char ch = (char)c;
        if (ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z')
            return char.ToUpperInvariant(ch).ToString();
        if (ch is >= '0' and <= '9')
            return "D" + ch;
        foreach (var (name, p) in Plain)
            if (p == ch)
                return name;
        return null;
    }

    /// <summary>A digit key 1-9 of either row (<c>D1</c>..<c>D9</c>, <c>NumPad1</c>..<c>NumPad9</c>).</summary>
    public static bool IsDigitKey(string name) =>
        name.Length == 2 && name[0] == 'D' && name[1] is >= '1' and <= '9'
        || name.Length == 7 && name.StartsWith("NumPad", StringComparison.Ordinal) && name[6] is >= '1' and <= '9';

    /// <summary>
    /// What a key gives the party selection 0x23819 in a menu run with the keypad flag (the camp's menus, Order's
    /// Select, the menu helper 0x8B57) or on the 3D / overland command line, under the s50 rule (user; shop-format.md
    /// "Party selection"): Home's 0x47 (keypad 7), End's 0x4F (keypad 1), or another code, which makes the first member
    /// current. The keypad flag turns the digits 1–9 and backslash (either row) into cursor codes (DS:288C); every other
    /// extended key (PgUp, PgDn, Ins, Del, F1–F10, Alt-letters) passes its scan code. Null for keys the Client keeps for
    /// itself: the four arrows (menu moves, or the command line's steps), Home / End (bound as the member actions), and
    /// keys that give a plain character (letters, Enter, Escape, …).
    /// </summary>
    public static byte? MemberPick(string name)
    {
        string bare = name;
        if (bare.StartsWith("NumPad", StringComparison.Ordinal) && bare.Length == 7 && char.IsAsciiDigit(bare[6]))
            bare = "D" + bare[6];
        if (bare.Length == 2 && bare[0] == 'D' && bare[1] is >= '1' and <= '9')
            return bare[1] switch { '7' => 0x47, '1' => 0x4F, _ => 0 };
        if (bare == "OemPipe")
            return 0x37;
        if (Of(name) is not (0, var scan))
            return null;
        if (scan is 0x48 or 0x50 or 0x4B or 0x4D or 0x47 or 0x4F)
            return null;
        return scan;
    }

    /// <summary>
    /// The scan code an extended key gives the program (character 0), with Shift held or not: the BIOS gives Shift-F1 ..
    /// Shift-F10 their own codes 0x54..0x5D; Shift changes no other extended key's code here. Alt-letters give theirs
    /// (<see cref="Of"/>). Null for a key that gives a character, or no BIOS key.
    /// </summary>
    public static byte? ExtendedScan(string name, bool shift)
    {
        if (Of(name) is not (0, var scan))
            return null;
        if (shift && scan is >= 0x3B and <= 0x44 && !name.StartsWith("Alt+", StringComparison.Ordinal))
            return (byte)(scan - 0x3B + 0x54);
        return scan;
    }

    /// <summary>
    /// The byte a menu run with the keypad flag (the menu routine 0x2CC8C, [bp+0x0C] = 1) returns for an extended key:
    /// the digits 1–9 (either row) and backslash give their cursor-pad codes (DS:288C: 1 End, 2 Down, 3 PgDn, 4 Left,
    /// 5 ' ', 6 Right, 7 Home, 8 Up, 9 PgUp, backslash 0x37), any other key as <see cref="ExtendedScan"/>. Null for a
    /// key that gives a character.
    /// </summary>
    public static byte? KeypadMenuScan(string name, bool shift)
    {
        string bare = name;
        if (bare.StartsWith("NumPad", StringComparison.Ordinal) && bare.Length == 7 && char.IsAsciiDigit(bare[6]))
            bare = "D" + bare[6];
        if (bare.Length == 2 && bare[0] == 'D' && bare[1] is >= '1' and <= '9')
            return CursorPad[bare[1] - '1'];
        return bare == "OemPipe" ? (byte)0x37 : ExtendedScan(name, shift);
    }

    private static readonly byte[] CursorPad = [0x4F, 0x50, 0x51, 0x4B, 0x20, 0x4D, 0x47, 0x48, 0x49];

    /// <summary>
    /// The code this frame's digit key (either row, without Shift) gives a menu run with the keypad flag (the menu
    /// routine 0x2CC8C, [bp+0x0C] = 1: DS:288C, 2 Down, 4 Left, 6 Right, 8 Up, 7 Home, 1 End, 9 PgUp, 3 PgDn, 5 a space),
    /// or null. DOS reads the keypad's digits (NumLock on) and the digits' row alike.
    /// </summary>
    public static byte? KeypadFlagCode(ActionInput input)
    {
        if (input.NewInput is not (InputDevice.Keyboard, var name) || input.NewShiftHeld)
            return null;
        if (name.StartsWith("NumPad", StringComparison.Ordinal) && name.Length == 7)
            name = "D" + name[6];
        return name.Length == 2 && name[0] == 'D' && name[1] is >= '1' and <= '9' ? CursorPad[name[1] - '1'] : null;
    }

    /// <summary>Shift with a key that gives a character (US layout): the digits' row and the punctuation keys.</summary>
    private static readonly Dictionary<string, char> ShiftedPlain = new()
    {
        ["D1"] = '!', ["D2"] = '@', ["D3"] = '#', ["D4"] = '$', ["D5"] = '%', ["D6"] = '^', ["D7"] = '&', ["D8"] = '*',
        ["D9"] = '(', ["D0"] = ')', ["OemMinus"] = '_', ["OemPlus"] = '+', ["OemComma"] = '<', ["OemPeriod"] = '>',
        ["OemQuestion"] = '?', ["OemSemicolon"] = ':', ["OemQuotes"] = '"', ["OemOpenBrackets"] = '{',
        ["OemCloseBrackets"] = '}', ["OemPipe"] = '|', ["OemTilde"] = '~',
    };

    /// <summary>
    /// The printable character a key types (0x20–0x7E, US layout), with Shift held or not: a letter as a capital (the
    /// caller picks the case), a digit or punctuation key as the BIOS gives it (Shift-1 '!', Shift-'-' '_', …), the keypad's
    /// digits and operators (NumLock on). Null for a key that types no printable character (Alt / Ctrl combinations,
    /// extended keys, Enter, Escape, Backspace, Tab).
    /// </summary>
    public static char? Printable(string name, bool shift)
    {
        if (name.Length == 1 && name[0] is >= 'A' and <= 'Z')
            return name[0];
        if (shift && ShiftedPlain.TryGetValue(name, out char sc))
            return sc;
        if (name.Length == 2 && name[0] == 'D' && char.IsAsciiDigit(name[1]))
            return name[1];
        if (name.StartsWith("NumPad", StringComparison.Ordinal) && name.Length == 7 && char.IsAsciiDigit(name[6]))
            return name[6];
        return Plain.TryGetValue(name, out char c) && c >= ' ' ? c : null;
    }

    /// <summary>The key name of an extended key's scan code (Alt+letter included), or null.</summary>
    public static string? OfScan(byte scan)
    {
        foreach (var (name, s) in Extended)
            if (s == scan)
                return name;
        int i = Array.IndexOf(LetterScan, scan);
        return i >= 0 ? "Alt+" + (char)('A' + i) : null;
    }
}
