using GoldBox.Core.Ecl;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's Modify <c>tpov_00a4:28fa</c> (GAME.OVR 0x22B03; docs/plan/lanes/s221-P4-handoff.md) on
/// the current character, one key at a time, so a front end draws the page between keys. SotSB's routine
/// (<see cref="SotsbModify"/>) in shape, with CoK's record and tables: eight fields, the six abilities (0..5), the
/// <b>name (6)</b> and the <b>hit points (7)</b>; S lowers and A raises the field (on the name they move the cursor),
/// Up / Down (extended) the previous / next field, Enter the next; K keeps, E or Escape puts the old values back.
/// Matched with the program under emulation (<c>CokCharacterModifyProgramTests</c>,
/// <c>tools/scripts/cok_chargen_oracle.py … modify</c>).
/// The record is addressed by field (<see cref="KrynnRecord"/>) and the tables by the recalculation's
/// <see cref="CokRecalc.Tables"/>, for Death Knights' <c>tpov_0061:25d4</c> too; the offsets in the comments are CoK's.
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
    public static bool Allowed(KrynnRecord r)
    {
        int xp = r.Xp;
        if (r.Layout == CreatureLayout.Dkk) // tpov_0061:25d4: the three starting sums, no level-at-change byte
            return xp is CokCharacterCreation.DkkXpOne or CokCharacterCreation.DkkXpTwo or CokCharacterCreation.DkkXpThree;
        return xp is 1500 or 1251 or 2000 or 2001 or 2251 or 2500 or 5000 && r.OrZero(F.LevelAtChange) == 0;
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
        KrynnRecord r = c.Record;
        for (int s = 0; s <= 5; s++)
            _stats[s] = r[F.Abilities + s];
        _exceptional = r[F.StrengthExceptional];
        _hp = r[F.HpMax];
        _name = c.Record[..(Math.Min(c.Record[0], (byte)15) + 1)];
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
            key = raw == '\\' ? 0x37 : D(_recalc.Tables.KeypadKeys + raw - '1');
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
        KrynnRecord r = _c.Record;
        byte[] name = _c.Record; // the name string is at 0 in every record
        // Death Knights has a menu (Add, Subtract, Keep, Exit) off the name, where A, S, K and E stand for its entries; on the
        // name every letter is one, and Enter and Escape do nothing
        bool typing = IsDkk && Field == NameField;
        if (!extended)
        {
            if (typing && key is (KeyEnter or 0))
            {
            }
            else if (key == KeySubtract && !typing)
            {
                if (Field < 6)
                    Lower(Field);
                else if (Field == HpField)
                {
                    r[F.HpMax]--;
                    byte mn = MinHp(r);
                    if (r[F.HpMax] < mn)
                        r[F.HpMax] = mn;
                    r[F.Hp] = r[F.HpMax];
                }
                else
                    NameCursor = NameCursor == 1 ? name[0] : NameCursor - 1;
            }
            else if (key == KeyAdd && !typing)
            {
                if (Field < 6)
                    Raise(Field);
                else if (Field == HpField)
                {
                    r[F.HpMax]++;
                    byte mx = MaxHp(r);
                    if (mx < r[F.HpMax])
                        r[F.HpMax] = mx;
                    r[F.Hp] = r[F.HpMax];
                }
                else
                    NameCursor = NameCursor == name[0] ? 1 : NameCursor + 1;
            }
            else if (key == KeyEnter)
                Field = Field + 1 > 7 ? 0 : Field + 1;
            else if (key == KeyBackspace)
            {
                if (NameCursor > 1 && Field == NameField)
                {
                    int len = name[0];
                    if (NameCursor <= len)
                        for (int i = NameCursor; ; i++)
                        {
                            name[i - 1] = name[i];
                            if (i == len)
                                break;
                        }
                    name[0]--;
                    if (name[0] < NameCursor)
                        NameCursor = name[0];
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
                    name[NameCursor] = (byte)key;
                    NameCursor++;
                    if (NameCursor > 15)
                        NameCursor = 15;
                    if (name[0] < NameCursor)
                    {
                        name[0]++;
                        name[NameCursor] = 0x20;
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
            if (Field == NameField && name[0] > 1)
            {
                if (NameCursor == name[0])
                {
                    name[0]--;
                    NameCursor = name[0];
                }
                else
                {
                    int last = name[0] - 1;
                    if (NameCursor <= last)
                        for (int i = NameCursor; ; i++)
                        {
                            name[i] = name[i + 1];
                            if (i == last)
                                break;
                        }
                    name[0]--;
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
        if (!extended && key == KeyKeep && !typing)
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

    /// <summary>The record has spell slots (Death Knights: a caster part).</summary>
    private bool HasSlots(KrynnRecord r) => !IsDkk || DkkRecord.HasCaster(r.Bytes);

    private bool IsDkk => _c.Layout == CreatureLayout.Dkk;

    /// <summary>A Death Knights paladin of race 3 has Charisma 17, no more and no less (<c>tpov_0061:25d4</c>).</summary>
    private bool FixedCharisma(int f) => IsDkk && f == 5 && _c[F.Race] == 3 && _c[F.Class] == 3;

    private int Lim(int k) => _recalc.Tables.AbilityLimits + S8(_c[F.Race]) * 16 + k;
    private int Min(int s) => _recalc.Tables.ClassMinimums + S8(_c[F.Class]) * 6 + s;

    private void Lower(int f)
    {
        KrynnRecord r = _c.Record;
        var at = F.Abilities + f;
        int g = S8(r[F.Gender]);
        r[at]--;
        if (f == 0)
        {
            if (r[F.StrengthExceptional] == 0)
            {
                if (r[F.Abilities] < D(Lim(g)))
                    r[F.Abilities] = D(Lim(g));
            }
            else
            {
                r[F.StrengthExceptional]--;
                r[F.Abilities]++;
            }
        }
        else if (FixedCharisma(f))
            r[at] = Math.Max(r[at], (byte)17);
        else if (r[at] < D(Lim(4 + 2 * f)))
            r[at] = D(Lim(4 + 2 * f));
        if (r[at] < D(Min(f)))
            r[at] = D(Min(f));
        if (f == 2 && HasSlots(r) && r[F.ClericSlots] != 0)
            r[F.ClericSlots] = 1;
        if (f == 4)
        {
            byte mx = MaxHp(r);
            if (mx < r[F.HpMax])
                r[F.HpMax] = mx;
            r[F.Hp] = r[F.HpMax];
        }
    }

    private void Raise(int f)
    {
        KrynnRecord r = _c.Record;
        var at = F.Abilities + f;
        int g = S8(r[F.Gender]);
        r[at]++;
        if (f == 0)
        {
            if (D(Lim(2 + g)) < r[F.Abilities])
            {
                if (r[F.Abilities] > 18 && (S8(r[F.Levels + 2]) > 0 || S8(r[F.Levels + 7]) > 0 || S8(r[F.Levels + 4]) > 0
                        || (IsDkk && S8(r[F.Levels + 3]) > 0))
                    && r[F.StrengthExceptional] < D(Lim(4 + g)))
                    r[F.StrengthExceptional]++;
                r[F.Abilities] = D(Lim(2 + g));
            }
        }
        else if (FixedCharisma(f))
            r[at] = Math.Min(r[at], (byte)17);
        else if (D(Lim(5 + 2 * f)) < r[at])
            r[at] = D(Lim(5 + 2 * f));
        if (f == 2 && HasSlots(r) && r[F.ClericSlots] != 0)
            r[F.ClericSlots] = 1;
        if (f == 4)
        {
            byte mn = MinHp(r);
            if (r[F.HpMax] < mn)
                r[F.HpMax] = mn;
            r[F.Hp] = r[F.HpMax];
        }
    }

    /// <summary>Exit / Escape: the abilities, exceptional Strength, HP 0x62 and the name back; current HP 0x197 :=
    /// 0x62; the stats recalculated.</summary>
    private void Restore()
    {
        KrynnRecord r = _c.Record;
        for (int s = 0; s <= 5; s++)
            r[F.Abilities + s] = _stats[s];
        r[F.StrengthExceptional] = _exceptional;
        r[F.HpMax] = _hp;
        _name.CopyTo(_c.Record, 0);
        r[F.Hp] = r[F.HpMax];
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
        KrynnRecord r = _c.Record;
        _recalc.ClericWisdom(r);
        if (r.Has(F.TreasureShare))
            r[F.TreasureShare] = 1;
        byte sum = 0;
        int n = 0;
        for (int k = 0; k <= 7; k++)
        {
            if (S8(r[F.Levels + k]) <= 0)
                continue;
            byte cap = D(_recalc.Tables.DiceCap + k);
            int b = CokModify.ConAdjust(r, k, FaithfulConClasses);
            if (r[F.Levels + k] < cap)
                sum = (byte)(sum + (k == 4 ? r[F.Levels + k] + 1 : r[F.Levels + k]) * b);
            else
                sum = (byte)(sum + ((sbyte)cap - 1) * b);
            n++;
        }
        // no class held: the program's division by zero (Modify's records come from Create, which always gives one)
        if (n > 0)
            r[F.HpRolled] = (byte)(r[F.HpMax] - sum / n);
        for (int s = 0; s <= 5; s++)
            r[F.AbilitiesPermanent + s] = r[F.Abilities + s];
        r[F.StrengthExceptionalPermanent] = r[F.StrengthExceptional];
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
    public byte MaxHp(KrynnRecord r)
    {
        if (IsDkk)
            return (byte)_training.DkkMostHp(r);
        byte sum = 0;
        int n = 0;
        for (int k = 0; k <= 7; k++)
        {
            int lvl = S8(r[F.Levels + k]);
            if (lvl <= 0)
                continue;
            int b = CokModify.ConAdjust(r, k, FaithfulConClasses);
            n++;
            byte cap = D(_recalc.Tables.DiceCap + k);
            if (r[F.Levels + k] < cap)
            {
                var (sides, l) = k switch
                {
                    0 => (8, S8(r[F.Deity]) < 5 ? lvl + 1 : lvl),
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
                int over = (sbyte)(r[F.Levels + k] - cap);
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
    public byte MinHp(KrynnRecord r)
    {
        byte sum = 0, n = 0;
        sbyte con = 0;
        for (int k = 0; k <= 7; k++)
        {
            if (S8(r[F.Levels + k]) <= 0)
                continue;
            sum = (byte)(sum + r[F.Levels + k]);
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
