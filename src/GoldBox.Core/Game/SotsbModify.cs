using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.30's Modify <c>tpov_00ef:2653</c> (GAME.OVR 0x1FBEF; docs/re/sotsb-start-menu.md
/// "Modify") on the current character, one key at a time, so a front end draws the page between keys. Curse's routine
/// (<c>tpov_00a7:2830</c>) in shape, with SotSB's keys and fields: eight fields, the six abilities (0..5), the
/// <b>name (6)</b> and the <b>hit points (7)</b>; the menu <c>PartyMsg.ModifyPrompt</c> / <c>SotsbModifyWords</c> (A raises, S lowers the
/// field; on the name they move the cursor), Up / Down (extended) the previous / next field, Enter the next. Matched
/// with the program under emulation (<c>SotsbModifyTests</c>, <c>tools/scripts/sotsb_create_oracle.py … modify</c>).
/// </summary>
public sealed class SotsbModify
{
    /// <summary>The fields in the program's order: Str, Int, Wis, Dex, Con, Cha, name, HP.</summary>
    public const int NameField = 6, HpField = 7;

    /// <summary>Keys as the program reads them: <c>Extended</c> keys are scan codes.</summary>
    public const int KeyEnter = 0x0D, KeyBackspace = 0x08, KeyUp = 0x48, KeyDown = 0x50, KeyHome = 0x47,
        KeyDelete = 0x53, KeyAdd = 'A', KeySubtract = 'S', KeyKeep = 'K', KeyExit = 'E';

    private readonly EclCharacter _c;
    private readonly byte[] _ds;
    private readonly SotsbRecalc _recalc;
    private readonly SotsbTraining _training;
    private readonly ushort _partyMove;
    private readonly byte[] _stats = new byte[6];
    private readonly byte _exceptional, _hp;
    private readonly byte[] _name;

    /// <summary>The field the cursor is on (0..7); it starts on Strength.</summary>
    public int Field { get; private set; }

    /// <summary>The name's cursor (1..15), a position in the record's string.</summary>
    public int NameCursor { get; private set; } = 1;

    /// <summary>DS:8A87: the field a mouse click picked (0xFF none; Home takes it when the mouse is on).</summary>
    public byte ClickedField { get; set; } = 0xFF;

    /// <summary>True once Keep, Exit or Escape ended the routine.</summary>
    public bool Done { get; private set; }

    /// <summary>True when the routine ended with Keep.</summary>
    public bool Kept { get; private set; }

    /// <summary>
    /// The routine's test: the experience 0x12C is still Create's (0, 66667, 100000 or 200000) and the dual-class
    /// byte 0xEF is 0. Otherwise the program says the name and <c>PartyMsg.CantModify</c> (root:5f9d, colour 14) and
    /// returns.
    /// </summary>
    public static bool Allowed(byte[] r)
    {
        int xp = r[0x12C] | r[0x12D] << 8 | r[0x12E] << 16 | r[0x12F] << 24;
        return xp is 0 or 66667 or 100000 or 200000 && r[0xEF] == 0;
    }

    /// <param name="c">The current character (DS:7D38).</param>
    /// <param name="ds">The program's data segment (the race limits DS:4D9D, class minimums DS:4F45, name levels
    /// DS:4CA9, the Constitution table DS:5052).</param>
    /// <param name="recalc">The stat recalculation <c>tpov_0151:2141</c> run after each key, and the cleric slots.</param>
    public SotsbModify(EclCharacter c, ReadOnlySpan<byte> ds, SotsbRecalc recalc, ushort partyMove = 0)
    {
        _c = c;
        _ds = ds.ToArray();
        _recalc = recalc;
        _training = new SotsbTraining(ds);
        _partyMove = partyMove;
        var r = c.Record;
        for (int s = 0; s <= 5; s++)
            _stats[s] = r[0x11 + 2 * s];
        _exceptional = r[0x1C];
        _hp = r[0x70];
        _name = r[..(Math.Min(r[0], (byte)15) + 1)];
    }

    private byte D(int at) => at >= 0 && at < _ds.Length ? _ds[at] : (byte)0;
    private static sbyte S8(byte b) => (sbyte)b;

    /// <summary>
    /// The name field reads raw keys (root:7299 / root:7133): the digits 1..9 and '\' (the set CS:2613) are the
    /// keypad's keys, translated by DS:33ED (1 End, 2 Down, 3 PgDn, 4 Left, 5 0x20, 6 Right, 7 Home, 8 Up, 9 PgUp; '\'
    /// 0x37) and taken as extended; a 0 is followed by the extended key; Escape is 0. Returns the key and its flag as
    /// <see cref="Key"/> takes them.
    /// </summary>
    public (int Key, bool Extended) NameKey(int raw, int? next = null)
    {
        int key = raw;
        bool ext = false;
        if (raw is >= '1' and <= '9' or '\\')
        {
            key = raw == '\\' ? 0x37 : D(0x33ED + raw);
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
    /// the clicked field (mouse). After each key the stats are recalculated (<c>tpov_0151:2141</c>, twice: again by the
    /// page <c>tpov_0100:078e</c>). The routine ends on K (not extended): Keep, also when typed into the name.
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
                    r[0x70]--;
                    byte mn = MinHp(r);
                    if (r[0x70] < mn)
                        r[0x70] = mn;
                    r[0x1B5] = r[0x70];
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
                    r[0x70]++;
                    byte mx = MaxHp(r);
                    if (mx < r[0x70])
                        r[0x70] = mx;
                    r[0x1B5] = r[0x70];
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
        _recalc.Stat(_c, _partyMove);
        _recalc.Stat(_c, _partyMove);
        if (!extended && key == KeyKeep)
            Keep();
    }

    /// <summary>
    /// The Client's whole-name entry on the name field for the pad and the mouse (its text box; the keyboard edits the
    /// name key by key through <see cref="Key"/> as the program does):
    /// the record's string := <paramref name="name"/> (at most 15 characters), the cursor after it.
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

    private int Lim(int k) => SotsbCharacterCreation.AbilityLimits + S8(_c.Record[0x6B]) * 16 + k;
    private int Min(int s) => SotsbCharacterCreation.ClassMinimums + S8(_c.Record[0x6C]) * 6 + s;

    private void Lower(int f)
    {
        var r = _c.Record;
        int at = 0x11 + 2 * f, g = S8(r[0x11F]);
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
        if (f == 2 && r[0x132] != 0)
            r[0x132] = 1;
        if (f == 4)
        {
            byte mx = MaxHp(r);
            if (mx < r[0x70])
                r[0x70] = mx;
            r[0x1B5] = r[0x70];
        }
    }

    private void Raise(int f)
    {
        var r = _c.Record;
        int at = 0x11 + 2 * f, g = S8(r[0x11F]);
        r[at]++;
        if (f == 0)
        {
            if (D(Lim(2 + g)) < r[0x11])
            {
                if (r[0x11] > 18 && (S8(r[0x113]) > 0 || S8(r[0x114]) > 0 || S8(r[0x115]) > 0)
                    && r[0x1C] < D(Lim(4 + g)))
                    r[0x1C]++;
                r[0x11] = D(Lim(2 + g));
            }
        }
        else if (D(Lim(5 + 2 * f)) < r[at])
            r[at] = D(Lim(5 + 2 * f));
        if (f == 2 && r[0x132] != 0)
            r[0x132] = 1;
        if (f == 4)
        {
            byte mn = MinHp(r);
            if (r[0x70] < mn)
                r[0x70] = mn;
            r[0x1B5] = r[0x70];
        }
    }

    /// <summary>Exit / Escape: the abilities, exceptional Strength, max HP 0x70 and the name back; current HP 0x1B5 :=
    /// 0x70; the stats recalculated.</summary>
    private void Restore()
    {
        var r = _c.Record;
        for (int s = 0; s <= 5; s++)
            r[0x11 + 2 * s] = _stats[s];
        r[0x1C] = _exceptional;
        r[0x70] = _hp;
        r[0x1B5] = r[0x70];
        _name.CopyTo(r, 0);
        _recalc.Stat(_c, _partyMove);
        Done = true;
    }

    /// <summary>
    /// Keep: the cleric slots rebuilt (<c>tpov_0164:062c</c>); 0x100 := 1; the rolled HP 0x131 := max HP 0x70 − (Σ over
    /// the classes held of the Constitution adjustment <see cref="ConAdjust"/> × the level, the ranger's level + 1, a
    /// class at or above its name level DS:4CA9 counted at name level − 1; a byte) div the classes; each permanent
    /// ability := the current one, exceptional Strength 0x1D := 0x1C.
    /// </summary>
    private void Keep()
    {
        var r = _c.Record;
        _recalc.ClericSlots(r);
        r[0x100] = 1;
        byte sum = 0;
        int n = 0;
        for (int k = 0; k <= 6; k++)
        {
            if (S8(r[0x111 + k]) <= 0)
                continue;
            byte name = D(SotsbTraining.NameLevels + k);
            int b = ConAdjust(r, k);
            if (r[0x111 + k] < name)
                sum = (byte)(sum + (k == 4 ? r[0x111 + k] + 1 : r[0x111 + k]) * b);
            else
                sum = (byte)(sum + ((sbyte)name - 1) * b);
            n++;
        }
        // no class held: the program's division by zero (Modify's records come from Create, which always gives one)
        if (n > 0)
            r[0x131] = (byte)(r[0x70] - sum / n);
        for (int s = 0; s <= 5; s++)
            r[0x10 + 2 * s] = r[0x11 + 2 * s];
        r[0x1D] = r[0x1C];
        Done = Kept = true;
    }

    /// <summary>
    /// <c>tpov_00ef:22cf(class)</c>: the Constitution HP adjustment by the current Con 0x19: 3 → −2; 4–6 → −1; 7–14 → 0;
    /// 15 → 1; 16 → 2; 17–19 → Con − 14 for a fighter, paladin or ranger (2, 3, 4), else 2. Other values leave the
    /// routine's result unset (rule (b) stack residue; 0 here; Modify's limits keep Con at 3..19 for the races Create offers).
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
    /// <c>tpov_00ef:4655</c>, the most HP the levels allow: per class held below its name level (die sides + Con
    /// adjustment) × level (cleric, druid, ranger 8; fighter, paladin 10; magic-user 4; thief 6; the ranger's level + 1),
    /// added as a byte; at or above it the running total is replaced by the class's fixed value (cleric (over + 1)·2 +
    /// 0x48, druid 0x70, fighter, paladin, ranger (over + 1)·2 + 0x58, magic-user over + 0x2D, thief (over + 1)·2 + 0x3C);
    /// the total div the classes.
    /// </summary>
    public byte MaxHp(byte[] r)
    {
        byte sum = 0;
        int n = 0;
        for (int k = 0; k <= 6; k++)
        {
            int lvl = S8(r[0x111 + k]);
            if (lvl <= 0)
                continue;
            int b = ConAdjust(r, k);
            n++;
            byte name = D(SotsbTraining.NameLevels + k);
            if (r[0x111 + k] < name)
            {
                var (sides, l) = k switch
                {
                    0 or 1 => (8, lvl),
                    2 or 3 => (10, lvl),
                    4 => (8, lvl + 1),
                    5 => (4, lvl),
                    _ => (6, lvl),
                };
                sum = (byte)(sum + (sbyte)(b + sides) * l);
            }
            else
            {
                int over = (sbyte)(r[0x111 + k] - name);
                int c = over + 1;
                sum = (byte)(k switch
                {
                    0 => c * 2 + 0x48,
                    1 => 0x70,
                    2 or 3 or 4 => c * 2 + 0x58,
                    5 => over + 0x2D,
                    _ => c * 2 + 0x3C,
                });
            }
        }
        return n == 0 ? (byte)0 : (byte)(sum / n);
    }

    /// <summary>
    /// <c>tpov_00ef:457c</c>, the fewest HP: the levels held summed (the ranger + 1, a byte) and the Constitution bonus
    /// <see cref="SotsbTraining.ConBonus"/> summed over them (a signed byte); a negative bonus as large as the levels
    /// less the classes gives 1, else (levels + bonus) div the classes.
    /// </summary>
    public byte MinHp(byte[] r)
    {
        byte sum = 0, n = 0;
        sbyte con = 0;
        for (int k = 0; k <= 6; k++)
        {
            if (S8(r[0x111 + k]) <= 0)
                continue;
            sum = (byte)(sum + r[0x111 + k]);
            n++;
            if (k == 4)
                sum++;
            con = (sbyte)(con + _training.ConBonus(k, r));
        }
        if (n == 0)
            return 0;
        if (con < 0 && Math.Abs((int)con) + n >= sum)
            return 1;
        return (byte)((sum + con) / n);
    }
}
