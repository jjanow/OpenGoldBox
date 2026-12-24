namespace GoldBox.Characters;

/// <summary>
/// Curse of the Azure Bonds v1.3's Modify <c>tpov_00a7:2830</c> (GAME.OVR 0x22817; docs/re/cotab-start-menu.md
/// "Modify") on the current character, one key at a time, so a front end draws the page between keys. Eight fields: the
/// six abilities (0..5), the hit points (6) and the name (7). The abilities, HP and the name stay within the race's
/// limits, the class minimums and the HP the levels allow (<see cref="MaxHp"/> / <see cref="MinHp"/>); Keep makes the
/// changes permanent, Exit or Escape puts the old values back. Matched with the program under emulation
/// (<c>CotabModifyProgramTests</c>, <c>tools/scripts/cotab_chargen_oracle.py … modify</c>).
/// </summary>
public sealed class CotabModify
{
    /// <summary>The fields in the program's order: Str, Int, Wis, Dex, Con, Cha, HP, name.</summary>
    public const int HpField = 6, NameField = 7;

    /// <summary>Keys as the program reads them: <c>Extended</c> keys are their scan codes.</summary>
    public const int KeyEnter = 0x0D, KeyBackspace = 0x08, KeyLeft = 0x4B, KeyRight = 0x4D, KeyHome = 0x47,
        KeyEnd = 0x4F, KeyDelete = 0x53;

    private readonly byte[] _r;
    private readonly CotabProgram _ds;
    private readonly byte[] _stats = new byte[6];
    private readonly byte _exceptional, _hp;
    private readonly byte[] _name;

    /// <summary>The field the cursor is on (0..7); it starts on Strength.</summary>
    public int Field { get; private set; }

    /// <summary>The name's cursor (1..15), a position in the record's string.</summary>
    public int NameCursor { get; private set; } = 1;

    /// <summary>True once Keep, Exit or Escape ended the routine.</summary>
    public bool Done { get; private set; }

    /// <summary>True when the routine ended with Keep.</summary>
    public bool Kept { get; private set; }

    /// <summary>
    /// The routine's test: the XP is still Create's (0, 8333, 12500 or 25000) and the character never changed class
    /// (0xE6 = 0). Gateway's <c>tpov_00b6:2b9a</c> has its own Create's (0, 1000, 1500 or 3000). Otherwise the program shows the name with <c>PartyMsg.CantModify</c> and returns.
    /// </summary>
    public static bool Allowed(byte[] r, CotabProgram ds)
    {
        bool hi0 = r[0x129] == 0 && r[0x12A] == 0;
        int lo = r[0x127] | r[0x128] << 8;
        return hi0 && r[0xE6] == 0
            && (ds.IsGateway ? lo is 0 or 1000 or 1500 or 3000 : lo is 0 or 0x208D or 0x30D4 or 25000);
    }

    public CotabModify(byte[] record, CotabProgram ds)
    {
        _r = record;
        _ds = ds;
        for (int s = 0; s <= 5; s++)
            _stats[s] = record[0x11 + 2 * s];
        _exceptional = record[0x1C];
        _hp = record[0x78];
        _name = record[..(Math.Min(record[0], (byte)15) + 1)];
    }

    private static sbyte S8(byte b) => (sbyte)b;

    /// <summary>
    /// One key: <paramref name="extended"/> keys are scan codes (Left / Right step a value or move the name's cursor,
    /// Home / End the field, Delete a name character); others: Enter the next field, Backspace a name character,
    /// E (not on the name) or Escape (0) leave putting the old values back, a printable key (0x20..0x7A) on the name
    /// types over the cursor. After each key the stats are recalculated (tpov_00ed:0c20). The routine ends on K (not
    /// extended): Keep, also when typed into the name (the letter is typed first).
    /// </summary>
    public void Key(int key, bool extended)
    {
        var r = _r;
        int len = r[0];
        if (!extended)
        {
            if (key == KeyEnter)
                Field = Field >= 7 ? 0 : Field + 1;
            else if (key == KeyBackspace)
            {
                if (NameCursor > 1 && Field > 6)
                {
                    if (NameCursor <= len)
                        for (int i = NameCursor; ; i++)
                        {
                            r[i - 1] = r[i];
                            if (i == len)
                                break;
                        }
                    r[0]--;
                    if (r[0] < NameCursor)
                        NameCursor = r[0];
                }
            }
            else if (key < 0x20 || key > 0x7A)
            {
                if (key == 0)
                {
                    Restore();
                    return;
                }
            }
            else if (Field < 7)
            {
                if (key == 'E')
                {
                    Restore();
                    return;
                }
            }
            else if (NameCursor < 16)
            {
                r[NameCursor] = (byte)key;
                NameCursor++;
                if (NameCursor > 15)
                    NameCursor = 15;
                if (r[0] < NameCursor)
                {
                    r[0]++;
                    r[NameCursor] = 0x20;
                }
            }
        }
        else if (key == KeyDelete)
        {
            if (Field == 7 && r[0] > 1)
            {
                if (NameCursor == r[0])
                {
                    r[0]--;
                    NameCursor = r[0];
                }
                else
                {
                    int last = r[0] - 1;
                    if (NameCursor <= last)
                        for (int i = NameCursor; ; i++)
                        {
                            r[i] = r[i + 1];
                            if (i == last)
                                break;
                        }
                    r[0]--;
                }
            }
        }
        else if (key == KeyEnd)
            Field = Field >= 7 ? 0 : Field + 1;
        else if (key == KeyHome)
            Field = Field == 0 ? 7 : Field - 1;
        else if (key == KeyLeft)
            Step(-1);
        else if (key == KeyRight)
            Step(+1);
        CotabPorImport.RecalcStatsNoItems(r);
        if (!extended && key == 'K')
            Keep();
    }

    /// <summary>
    /// The Client's whole-name entry on the name field (its text prompt in place of the program's key-by-key editing at
    /// row 1): the record's string := <paramref name="name"/> (at most 15 characters), the cursor after it. Then
    /// <see cref="Key"/> goes on as the program does.
    /// </summary>
    public void SetName(string name)
    {
        var n = name.Length > 15 ? name[..15] : name;
        _r[0] = (byte)n.Length;
        for (int k = 0; k < n.Length; k++)
            _r[1 + k] = (byte)n[k];
        NameCursor = Math.Max(1, n.Length);
    }

    private int Lim(int k) => CotabProgram.RaceLimits + S8(_r[0x74]) * 16 + k;

    private int Min(int s) => CotabProgram.ClassMinimums + S8(_r[0x75]) * 6 + s;

    private void Step(int d)
    {
        var r = _r;
        int f = Field, g = S8(r[0x119]);
        if (f < 6)
        {
            int at = 0x11 + 2 * f;
            r[at] = (byte)(r[at] + d);
            if (d < 0)
            {
                switch (f)
                {
                    case 0:
                        if (r[0x1C] == 0)
                        {
                            if (r[0x11] < _ds.At(Lim(g)))
                                r[0x11] = _ds.At(Lim(g));
                        }
                        else
                        {
                            r[0x1C]--;
                            r[0x11]++;
                        }
                        break;
                    default:
                        if (r[at] < _ds.At(Lim(4 + 2 * f)))
                            r[at] = _ds.At(Lim(4 + 2 * f));
                        break;
                }
                if (r[at] < _ds.At(Min(f)))
                    r[at] = _ds.At(Min(f));
                if (f == 2 && r[0x12D] != 0)
                    r[0x12D] = 1;
                if (f == 4)
                {
                    byte mx = MaxHp(r, _ds);
                    if (mx < r[0x78])
                        r[0x78] = mx;
                    r[0x1A4] = r[0x78];
                }
            }
            else
            {
                switch (f)
                {
                    case 0:
                        if (_ds.At(Lim(2 + g)) < r[0x11])
                        {
                            if (r[0x11] > 18 && (S8(r[0x10B]) > 0 || S8(r[0x10C]) > 0 || S8(r[0x10D]) > 0)
                                && r[0x1C] < _ds.At(Lim(4 + g)))
                                r[0x1C]++;
                            r[0x11] = _ds.At(Lim(2 + g));
                        }
                        break;
                    default:
                        if (_ds.At(Lim(5 + 2 * f)) < r[at])
                            r[at] = _ds.At(Lim(5 + 2 * f));
                        break;
                }
                if (f == 2 && r[0x12D] != 0)
                    r[0x12D] = 1;
                if (f == 4)
                {
                    byte mn = MinHp(r, _ds);
                    if (r[0x78] < mn)
                        r[0x78] = mn;
                    r[0x1A4] = r[0x78];
                }
            }
        }
        else if (f == HpField)
        {
            r[0x78] = (byte)(r[0x78] + d);
            if (d < 0)
            {
                byte mn = MinHp(r, _ds);
                if (r[0x78] < mn)
                    r[0x78] = mn;
            }
            else
            {
                byte mx = MaxHp(r, _ds);
                if (mx < r[0x78])
                    r[0x78] = mx;
            }
            r[0x1A4] = r[0x78];
        }
        else if (d < 0)
            NameCursor = NameCursor == 1 ? r[0] : NameCursor - 1;
        else
            NameCursor = NameCursor == r[0] ? 1 : NameCursor + 1;
    }

    /// <summary>Exit / Escape: the abilities, exceptional Strength, max HP and the name (its string bytes) back; current
    /// HP := max; the stats recalculated.</summary>
    private void Restore()
    {
        var r = _r;
        for (int s = 0; s <= 5; s++)
            r[0x11 + 2 * s] = _stats[s];
        r[0x1C] = _exceptional;
        r[0x78] = _hp;
        _name.CopyTo(r, 0);
        r[0x1A4] = r[0x78];
        CotabPorImport.RecalcStatsNoItems(r);
        Done = true;
    }

    /// <summary>
    /// Keep: the Wisdom bonus slots rebuilt (tpov_00fe:0686 with its flag 1); 0xF8 := 1; the rolled HP 0x12C := max HP −
    /// (Σ over the classes held of the Constitution adjustment × the level, the ranger's level + 1, a class at or above its
    /// name level counted at name level − 1; a byte) div the classes; each permanent ability := the current one,
    /// exceptional Strength 0x1D := 0x1C.
    /// </summary>
    private void Keep()
    {
        var r = _r;
        CotabPorImport.RecalcClericBonus(r, _ds, true);
        r[0xF8] = 1;
        byte sum = 0;
        int n = 0;
        for (int i = 0; i <= 7; i++)
        {
            if (S8(r[0x109 + i]) <= 0)
                continue;
            int b = ConAdjust(r, i);
            int name = _ds.At(CotabTraining.NameLevel + i);
            if (r[0x109 + i] < name)
                sum = (byte)(sum + (i == 4 ? r[0x109 + i] + 1 : r[0x109 + i]) * b);
            else
                sum = (byte)(sum + ((sbyte)name - 1) * b);
            n++;
        }
        r[0x12C] = (byte)(r[0x78] - sum / n);
        for (int s = 0; s <= 5; s++)
            r[0x10 + 2 * s] = r[0x11 + 2 * s];
        r[0x1D] = r[0x1C];
        Done = Kept = true;
    }

    /// <summary>
    /// tpov_00a7:24ee: the Constitution HP adjustment by the current Con 0x19: 3 → −2; 4–6 → −1; 7–14 → 0; 15 → 1;
    /// 16 → 2; 17–19 → Con − 14 for a fighter, paladin or ranger (<paramref name="cls"/> 2, 3, 4), else 2. Other values
    /// leave the routine's result unset: (b) an uninitialised local, 0 here (Modify's limits keep Con at 3..19).
    /// </summary>
    public static int ConAdjust(byte[] r, int cls) => r[0x19] switch
    {
        3 => -2,
        >= 4 and <= 6 => -1,
        >= 7 and <= 14 => 0,
        15 => 1,
        16 => 2,
        >= 17 and <= 19 => cls is 2 or 3 or 4 ? r[0x19] - 14 : 2,
        _ => 0,
    };

    /// <summary>
    /// tpov_00a7:4793, the most HP the levels allow: per class held below its name level (die sides + Con adjustment)
    /// × level (cleric, druid, ranger 8; fighter, paladin 10; magic-user, monk 4; thief 6; the ranger's and monk's level
    /// + 1), added as a byte; at or above it the running total is replaced by the class's fixed value; the total div the
    /// classes.
    /// </summary>
    public static byte MaxHp(byte[] r, CotabProgram ds)
    {
        byte sum = 0;
        int n = 0;
        for (int i = 0; i <= 7; i++)
        {
            int lvl = S8(r[0x109 + i]);
            if (lvl <= 0)
                continue;
            int b = ConAdjust(r, i);
            n++;
            if (r[0x109 + i] < ds.At(CotabTraining.NameLevel + i))
            {
                var (sides, l) = i switch
                {
                    0 or 1 => (8, lvl),
                    2 or 3 => (10, lvl),
                    4 => (8, lvl + 1),
                    5 => (4, lvl),
                    6 => (6, lvl),
                    _ => (4, lvl + 1),
                };
                sum = (byte)(sum + (sbyte)(b + sides) * l);
            }
            else
            {
                int over = (sbyte)(r[0x109 + i] - ds.At(CotabTraining.NameLevel + i));
                int c = over + 1;
                sum = (byte)(i switch
                {
                    0 => c * 2 + 0x48,
                    1 => 0x70,
                    2 or 3 => c * 3 + 0x5A,
                    4 => c * 2 + 0x58,
                    5 => over + 0x2D,
                    6 => c * 2 + 0x3C,
                    _ => 0x48,
                });
            }
        }
        return (byte)(sum / n);
    }

    /// <summary>
    /// tpov_00a7:46ba, the fewest HP: the levels held summed (ranger and monk + 1, a byte), with the Constitution bonus
    /// tpov_00a7:45c1 over the classes (1 when a negative bonus leaves too little).
    /// </summary>
    public static byte MinHp(byte[] r, CotabProgram ds)
    {
        byte sum = 0;
        int n = 0;
        for (int i = 0; i <= 7; i++)
        {
            if (S8(r[0x109 + i]) <= 0)
                continue;
            sum = (byte)(sum + r[0x109 + i]);
            n++;
            if (i is 4 or 7)
                sum++;
        }
        int con = CotabTraining.ConBonus(r, ds);
        if (con < 0 && Math.Abs(con) + n >= sum)
            return 1;
        return (byte)((sum + con) / n);
    }
}
