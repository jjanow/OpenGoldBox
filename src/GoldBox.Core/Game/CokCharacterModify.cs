using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's Modify <c>tpov_00a4:28fa</c> (GAME.OVR 0x22B03; docs/plan/lanes/s221-P4-handoff.md) on
/// the current character, one key at a time, so a front end draws the page between keys. SotSB's routine
/// (<see cref="SotsbModify"/>) in shape, with CoK's record and tables: eight fields, the six abilities (0..5), the
/// <b>name (6)</b> and the <b>hit points (7)</b>; S lowers and A raises the field (on the name they move the cursor),
/// Up / Down (extended) the previous / next field, Enter the next; K keeps, E or Escape puts the old values back.
/// Matched with the program under emulation (<c>CokCharacterModifyProgramTests</c>,
/// <c>tools/scripts/cok_chargen_oracle.py … modify</c>).
/// </summary>
public sealed class CokCharacterModify
{
    /// <summary>The fields in the program's order: Str, Int, Wis, Dex, Con, Cha, name, HP.</summary>
    public const int NameField = 6, HpField = 7;

    /// <summary>Keys as the program reads them: <c>Extended</c> keys are scan codes.</summary>
    public const int KeyEnter = 0x0D, KeyBackspace = 0x08, KeyUp = 0x48, KeyDown = 0x50, KeyHome = 0x47,
        KeyDelete = 0x53, KeyAdd = 'A', KeySubtract = 'S', KeyKeep = 'K', KeyExit = 'E';

    /// <summary>DS:3903: the level at which a class's HP dice stop (by class 0..7).</summary>
    public const int DiceCap = CokTraining.DiceCap;

    private readonly EclCharacter _c;
    private readonly byte[] _ds = new byte[0x10000];
    private readonly CokRecalc _recalc;
    private readonly CokTraining _training;
    private readonly byte[] _stats = new byte[6];
    private readonly byte _exceptional, _hp;
    private readonly byte[] _name;

    /// <summary>The field the cursor is on (0..7); it starts on Strength.</summary>
    public int Field { get; private set; }

    /// <summary>The name's cursor (1..15), a position in the record's string.</summary>
    public int NameCursor { get; private set; } = 1;

    /// <summary>DS:6E35: the field a mouse click picked (0xFF none; Home takes it when the mouse is on).</summary>
    public byte ClickedField { get; set; } = 0xFF;

    /// <summary>True once Keep, Exit or Escape ended the routine.</summary>
    public bool Done { get; private set; }

    /// <summary>True when the routine ended with Keep.</summary>
    public bool Kept { get; private set; }

    /// <summary>The Constitution adjustment's class set as the program has it (<see cref="CokModify.ConAdjust"/>:
    /// the knight in the paladin's place); off, the paladin gets it too (docs/re/original-bugs.md, CoK).</summary>
    public bool FaithfulConClasses { get; init; }

    /// <summary>
    /// The routine's test: the experience dword 0x116 is still one Create gives (1500, 1251, 2000, 2001, 2251, 2500
    /// or 5000) and the level-at-change byte 0xD7 is 0. Otherwise the program says the name and that it can't be
    /// changed (root:5d01, colour 14) and returns.
    /// </summary>
    public static bool Allowed(byte[] r)
    {
        int xp = r[0x116] | r[0x117] << 8 | r[0x118] << 16 | r[0x119] << 24;
        return xp is 1500 or 1251 or 2000 or 2001 or 2251 or 2500 or 5000 && r[0xD7] == 0;
    }

    /// <param name="c">The current character (DS:6096).</param>
    /// <param name="ds">The program's data segment (the race limits DS:39E0, class minimums DS:3BDF, the dice cap
    /// DS:3903, the Constitution table DS:3C53).</param>
    /// <param name="recalc">The stat recalculation <c>tpov_00e6:0d20</c> run after each key, and the cleric slots.</param>
    /// <param name="training">The Constitution HP bonus <c>:4789</c> (on the same data segment).</param>
    public CokCharacterModify(EclCharacter c, ReadOnlySpan<byte> ds, CokRecalc recalc, CokTraining training)
    {
        _c = c;
        ds[..Math.Min(ds.Length, _ds.Length)].CopyTo(_ds);
        _recalc = recalc;
        _training = training;
        var r = c.Record;
        for (int s = 0; s <= 5; s++)
            _stats[s] = r[0x11 + 2 * s];
        _exceptional = r[0x1C];
        _hp = r[0x62];
        _name = r[..(Math.Min(r[0], (byte)15) + 1)];
    }

    private byte D(int at) => _ds[at & 0xFFFF];
    private static sbyte S8(byte b) => (sbyte)b;

    /// <summary>
    /// The name field reads raw keys (root:6502 / 639b): the digits 1..9 and '\' (the set CS:28BA) are the keypad's
    /// keys, translated by DS:2010 (1 End, 2 Down, 3 PgDn, 4 Left, 5 0x20, 6 Right, 7 Home, 8 Up, 9 PgUp; '\' 0x37) and
    /// taken as extended; a 0 is followed by the extended key; Escape is 0. Returns the key and its flag as
    /// <see cref="Key"/> takes them.
    /// </summary>
    public (int Key, bool Extended) NameKey(int raw, int? next = null)
    {
        int key = raw;
        bool ext = false;
        if (raw is >= '1' and <= '9' or '\\')
        {
            key = raw == '\\' ? 0x37 : D(0x2010 + raw - '1');
            ext = true;
        }
        if (key == 0)
        {
            key = next ?? 0;
            ext = true;
        }
        return (key == 0x1B ? 0 : key, ext);
    }

    /// <summary>
    /// One key (<paramref name="extended"/> keys are scan codes). Not extended: S lowers and A raises the field (on the
    /// name they move the cursor left / right, wrapping); Enter the next field; Backspace a name character; Escape (0)
    /// leaves putting the old values back; a printable key (0x20..0x7A) on the name types over the cursor, elsewhere E
    /// leaves putting the old values back. Extended: Delete a name character, Down / Up the next / previous field, Home
    /// the clicked field (mouse). After each key the stats are recalculated (<c>tpov_00e6:0d20</c>, twice: again by the
    /// page <c>tpov_00a8:07bb</c>). The routine ends on K (not extended): Keep, also when typed into the name.
    /// </summary>
    public void Key(int key, bool extended, bool mouse = false)
    {
        var r = _c.Record;
        if (!extended)
        {
            if (key == KeySubtract)
            {
                if (Field < 6)
                    Lower(Field);
                else if (Field == HpField)
                {
                    r[0x62]--;
                    byte mn = MinHp(r);
                    if (r[0x62] < mn)
                        r[0x62] = mn;
                    r[0x197] = r[0x62];
                }
                else
                    NameCursor = NameCursor == 1 ? r[0] : NameCursor - 1;
            }
            else if (key == KeyAdd)
            {
                if (Field < 6)
                    Raise(Field);
                else if (Field == HpField)
                {
                    r[0x62]++;
                    byte mx = MaxHp(r);
                    if (mx < r[0x62])
                        r[0x62] = mx;
                    r[0x197] = r[0x62];
                }
                else
                    NameCursor = NameCursor == r[0] ? 1 : NameCursor + 1;
            }
            else if (key == KeyEnter)
                Field = Field + 1 > 7 ? 0 : Field + 1;
            else if (key == KeyBackspace)
            {
                if (NameCursor > 1 && Field == NameField)
                {
                    int len = r[0];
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
            else if (Field == NameField)
            {
                if (NameCursor < 16)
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
            else if (key == KeyExit)
            {
                Restore();
                return;
            }
        }
        else if (key == KeyDelete)
        {
            if (Field == NameField && r[0] > 1)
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
        else if (key == KeyDown)
        {
            ClickedField = 0xFF;
            Field = Field + 1 > 7 ? 0 : Field + 1;
        }
        else if (key == KeyUp)
        {
            ClickedField = 0xFF;
            Field = Field == 0 ? 7 : Field - 1;
        }
        else if (key == KeyHome && mouse && ClickedField != 0xFF)
            Field = ClickedField;
        _recalc.Stat(_c);
        _recalc.Stat(_c);
        if (!extended && key == KeyKeep)
            Keep();
    }

    /// <summary>
    /// The Client's whole-name entry on the name field for the pad and the mouse (the keyboard edits the name key by
    /// key through <see cref="Key"/> as the program does): the record's string := <paramref name="name"/> (at most 15
    /// characters), the cursor after it.
    /// </summary>
    public void SetName(string name)
    {
        var r = _c.Record;
        var n = name.Length > 15 ? name[..15] : name;
        r[0] = (byte)n.Length;
        for (int k = 0; k < n.Length; k++)
            r[1 + k] = (byte)n[k];
        NameCursor = Math.Max(1, n.Length);
    }

    private int Lim(int k) => CokCharacterCreation.AbilityLimits + S8(_c.Record[0x5A]) * 16 + k;
    private int Min(int s) => CokCharacterCreation.ClassMinimums + S8(_c.Record[0x5B]) * 6 + s;

    private void Lower(int f)
    {
        var r = _c.Record;
        int at = 0x11 + 2 * f, g = S8(r[0x109]);
        r[at]--;
        if (f == 0)
        {
            if (r[0x1C] == 0)
            {
                if (r[0x11] < D(Lim(g)))
                    r[0x11] = D(Lim(g));
            }
            else
            {
                r[0x1C]--;
                r[0x11]++;
            }
        }
        else if (r[at] < D(Lim(4 + 2 * f)))
            r[at] = D(Lim(4 + 2 * f));
        if (r[at] < D(Min(f)))
            r[at] = D(Min(f));
        if (f == 2 && r[0x11C] != 0)
            r[0x11C] = 1;
        if (f == 4)
        {
            byte mx = MaxHp(r);
            if (mx < r[0x62])
                r[0x62] = mx;
            r[0x197] = r[0x62];
        }
    }

    private void Raise(int f)
    {
        var r = _c.Record;
        int at = 0x11 + 2 * f, g = S8(r[0x109]);
        r[at]++;
        if (f == 0)
        {
            if (D(Lim(2 + g)) < r[0x11])
            {
                if (r[0x11] > 18 && (S8(r[0xFB]) > 0 || S8(r[0x100]) > 0 || S8(r[0xFD]) > 0)
                    && r[0x1C] < D(Lim(4 + g)))
                    r[0x1C]++;
                r[0x11] = D(Lim(2 + g));
            }
        }
        else if (D(Lim(5 + 2 * f)) < r[at])
            r[at] = D(Lim(5 + 2 * f));
        if (f == 2 && r[0x11C] != 0)
            r[0x11C] = 1;
        if (f == 4)
        {
            byte mn = MinHp(r);
            if (r[0x62] < mn)
                r[0x62] = mn;
            r[0x197] = r[0x62];
        }
    }

    /// <summary>Exit / Escape: the abilities, exceptional Strength, HP 0x62 and the name back; current HP 0x197 :=
    /// 0x62; the stats recalculated.</summary>
    private void Restore()
    {
        var r = _c.Record;
        for (int s = 0; s <= 5; s++)
            r[0x11 + 2 * s] = _stats[s];
        r[0x1C] = _exceptional;
        r[0x62] = _hp;
        _name.CopyTo(r, 0);
        r[0x197] = r[0x62];
        _recalc.Stat(_c);
        Done = true;
    }

    /// <summary>
    /// Keep: the cleric slots rebuilt (<c>tpov_00f7:0722</c>); 0xE8 := 1; the rolled HP 0x11B := HP 0x62 − (Σ over the
    /// classes held of the Constitution adjustment <see cref="CokModify.ConAdjust"/> × the level, the ranger's level + 1,
    /// a class at or above its dice cap DS:3903 counted at the cap − 1; a byte) div the classes; each permanent
    /// ability := the current one, exceptional Strength 0x1D := 0x1C.
    /// </summary>
    private void Keep()
    {
        var r = _c.Record;
        _recalc.ClericWisdom(r);
        r[0xE8] = 1;
        byte sum = 0;
        int n = 0;
        for (int k = 0; k <= 7; k++)
        {
            if (S8(r[0xF9 + k]) <= 0)
                continue;
            byte cap = D(DiceCap + k);
            int b = CokModify.ConAdjust(r, k, FaithfulConClasses);
            if (r[0xF9 + k] < cap)
                sum = (byte)(sum + (k == 4 ? r[0xF9 + k] + 1 : r[0xF9 + k]) * b);
            else
                sum = (byte)(sum + ((sbyte)cap - 1) * b);
            n++;
        }
        // no class held: the program's division by zero (Modify's records come from Create, which always gives one)
        if (n > 0)
            r[0x11B] = (byte)(r[0x62] - sum / n);
        for (int s = 0; s <= 5; s++)
            r[0x10 + 2 * s] = r[0x11 + 2 * s];
        r[0x1D] = r[0x1C];
        Done = Kept = true;
    }

    /// <summary>
    /// <c>:48e9</c>, the most HP the levels allow: per class held below its dice cap DS:3903 (die sides + the
    /// Constitution adjustment) × level (cleric 8, its level + 1 under deities 1..4; the second class 1 8; fighter and
    /// paladin 10; knight 10 × (level + 1); ranger 8 × (level + 1); mage 4; thief 6), added as a byte; at or above it the
    /// running total is replaced by the class's fixed value (cleric (over + 1)·2 + 0x48, class 1 0x70, fighter, paladin,
    /// knight (over + 1)·3 + 0x5A, ranger (over + 1)·2 + 0x58, mage over + 0x2D, thief (over + 1)·2 + 0x3C); the total div
    /// the classes.
    /// </summary>
    public byte MaxHp(byte[] r)
    {
        byte sum = 0;
        int n = 0;
        for (int k = 0; k <= 7; k++)
        {
            int lvl = S8(r[0xF9 + k]);
            if (lvl <= 0)
                continue;
            int b = CokModify.ConAdjust(r, k, FaithfulConClasses);
            n++;
            byte cap = D(DiceCap + k);
            if (r[0xF9 + k] < cap)
            {
                var (sides, l) = k switch
                {
                    0 => (8, S8(r[0x5D]) < 5 ? lvl + 1 : lvl),
                    1 => (8, lvl),
                    2 or 3 => (10, lvl),
                    7 => (10, lvl + 1),
                    4 => (8, lvl + 1),
                    5 => (4, lvl),
                    _ => (6, lvl),
                };
                sum = (byte)(sum + (sbyte)(b + sides) * l);
            }
            else
            {
                int over = (sbyte)(r[0xF9 + k] - cap);
                int c = over + 1;
                sum = (byte)(k switch
                {
                    0 => c * 2 + 0x48,
                    1 => 0x70,
                    2 or 3 or 7 => c * 3 + 0x5A,
                    4 => c * 2 + 0x58,
                    5 => over + 0x2D,
                    _ => c * 2 + 0x3C,
                });
            }
        }
        return n == 0 ? (byte)0 : (byte)(sum / n);
    }

    /// <summary>
    /// <c>:4808</c>, the fewest HP: the levels held summed (the ranger and the knight + 1, a byte) and the Constitution
    /// bonus <see cref="CokTraining.ConBonus"/> summed over them (a signed byte); a negative bonus as large as the
    /// levels less the classes gives 1, else (levels + bonus) div the classes.
    /// </summary>
    public byte MinHp(byte[] r)
    {
        byte sum = 0, n = 0;
        sbyte con = 0;
        for (int k = 0; k <= 7; k++)
        {
            if (S8(r[0xF9 + k]) <= 0)
                continue;
            sum = (byte)(sum + r[0xF9 + k]);
            n++;
            if (k is 4 or 7)
                sum++;
            con = (sbyte)(con + _training.ConBonus(r, k));
        }
        if (n == 0)
            return 0;
        if (con < 0 && Math.Abs((int)con) + n >= sum)
            return 1;
        return (byte)((sum + con) / n);
    }
}
