namespace GoldBox.Core.Game;

/// <summary>
/// The money amount input 0x24F1D(max, prompt, colour) (Take, Trade, Drop; run under emulation s64,
/// tools/scripts/por_money_oracle.py, MoneyProgramTests): row 24 blanked, the prompt at column 0 in the colour, then per
/// key (START 0x89E9): a digit is appended to the line (a string[6]: a 7th character is dropped); when the line's Val is
/// above <c>max</c> the line becomes Str(max) and the cursor goes to just past it, else the cursor moves one right
/// (even when the character was dropped); the line is drawn in white after the prompt. Backspace with a non-empty line
/// takes off the last character and blanks the cell at the cursor, then moves the cursor one left. Other keys do
/// nothing; Return answers the line's Val (0 when empty), Escape 0, and row 24 is blanked. <b>Original bug, fixed
/// (user, s65; docs/re/original-bugs.md):</b> the program draws the line over what is there without blanking, and its
/// cursor stands one past the line's last character, so a Backspace or a shorter line after a clamp leaves old digits
/// on the screen while the value is the line's. The engine shows the line itself (<see cref="Shown"/> =
/// <see cref="Typed"/>); the program's cells are still modelled (<see cref="ProgramCells"/>) for the emulation test.
/// </summary>
public sealed class MoneyInput(ushort max, int length = MoneyInput.DosLength)
{
    /// <summary>The DOS line: a string[6].</summary>
    public const int DosLength = 6;

    private readonly char[] _cells = Enumerable.Repeat(' ', 40).ToArray();
    private int _cursor;

    /// <summary>The line the value is read from.</summary>
    public string Typed { get; private set; } = "";

    /// <summary>What the engine draws after the prompt: the line (the stale-digit fix, s65).</summary>
    public string Shown => Typed;

    /// <summary>The cells after the prompt as the program leaves them on row 24 (trailing blanks trimmed; stale digits
    /// included). For the emulation test only.</summary>
    public string ProgramCells => new string(_cells).TrimEnd();

    /// <summary>The answer: Val of the line (0 when empty).</summary>
    public ushort Value => Typed.Length == 0 ? (ushort)0 : (ushort)ulong.Parse(Typed, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A typed character: digits only (others are ignored).</summary>
    public void Key(char ch)
    {
        if (ch is < '0' or > '9')
            return;
        string next = Typed + ch;
        if (next.Length > length)
            next = next[..length];
        if (ulong.Parse(next, System.Globalization.CultureInfo.InvariantCulture) > max)
        {
            Typed = max.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _cursor = Typed.Length;
        }
        else
        {
            Typed = next;
            _cursor++;
        }
        Draw();
    }

    /// <summary>Backspace: the last character off, the cell at the cursor blanked, the cursor one left.</summary>
    public void Backspace()
    {
        if (Typed.Length == 0)
            return;
        Typed = Typed[..^1];
        if (_cursor is >= 0 and < 40)
            _cells[_cursor] = ' ';
        _cursor--;
    }

    /// <summary>A value set by the Client's pad / mouse steps (no program counterpart): the line drawn clean.</summary>
    public void Set(string typed)
    {
        Typed = typed;
        Array.Fill(_cells, ' ');
        _cursor = typed.Length;
        Draw();
    }

    private void Draw()
    {
        for (int i = 0; i < Typed.Length && i < 40; i++)
            _cells[i] = Typed[i];
    }
}
