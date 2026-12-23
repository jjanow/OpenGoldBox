using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The calls out of PoD's Modify <c>tpov_0075:2668</c> to other units and to the screen; the oracle test logs
/// them as <c>pod_modify_oracle.py</c> traps them.</summary>
public interface IPodModifyCalls
{
    /// <summary>PoD <c>tpov_00aa @0041</c>: the character page (at the start).</summary>
    void Page();

    /// <summary>PoD <c>tpov_0075 @2526(lit)</c>: field <paramref name="field"/> redrawn, lit or not.</summary>
    void Draw(int field, bool lit);

    /// <summary>PoD <c>tpov_00ec @0ebf(record)</c>: after each change and at the end (the stat recalculation, PodRecalc.Stat).</summary>
    void Recalc(EclCharacter c);

    /// <summary>PoD <c>tpov_00aa @0791</c>: the page's lower part redrawn.</summary>
    void PagePart();

    /// <summary>PoD <c>tpov_0102 @0000(record)</c>: on Keep, before the spells and hit points (PodLevelStats.Recalc).</summary>
    void Kept(EclCharacter c);
}

/// <summary>
/// Pools of Darkness v1.10's Modify <c>tpov_0075:2668</c> (GAME.OVR 0x16748; docs/re/pod-start-menu.md section 4) on
/// the current character, one input at a time, with its helpers: the fewest hit points <c>tpov_0075:441e</c> (and its
/// Constitution bonus <c>:439f</c>, <see cref="PodTraining.ConBonus"/>), the most <c>tpov_00aa:3975</c> (and the
/// Constitution adjustment <c>tpov_00ec:3d89</c>), the magic-user's spells forgotten <c>tpov_0075:24e6</c> and learnt
/// again <c>:21ee</c> on Keep. SotSB's routine (<see cref="SotsbModify"/>) on PoD's record: eight fields (the six
/// abilities, the name 6, the hit points 7); outside the name the menu <c>tpov_0108 @1009</c> (word 0 raises, 1 lowers,
/// 2 Keep, 3 Exit) or an extended key it hands back (DS:AAE6: Up / Down / Home / Escape); on the name raw keys.
/// Confirmed under emulation: <c>tools/scripts/pod_modify_oracle.py</c>, <c>PodModifyTests</c>.
/// </summary>
public sealed partial class PodModify
{
    public const int NameField = 6, HpField = 7;

    /// <summary>The menu's words: raise, lower, Keep, Exit.</summary>
    public const int Raise = 0, Lower = 1, Keep = 2, Exit = 3;

    public const int KeyBackspace = 0x08, KeyEscape = 0x1B, KeyUp = 0x48, KeyDown = 0x50, KeyHome = 0x47, KeyDelete = 0x53;

    /// <summary>PoD DS:5364: the keypad digits' keys (1..9).</summary>
    public const int KeypadKeys = 0x5364;

    private readonly EclCharacter _c;
    private readonly byte[] _ds;
    private readonly IPodModifyCalls _calls;
    private readonly byte[] _abilities = new byte[6];
    private readonly byte _exceptional, _hp;
    private readonly byte[] _name = new byte[16];

    /// <summary>The field the cursor is on (0..7); it starts on Strength.</summary>
    public int Field { get; private set; }

    /// <summary>The name's cursor (1..15).</summary>
    public int NameCursor { get; private set; } = 1;

    /// <summary>DS:AB0C: the field a mouse click picked (0xFF none).</summary>
    public byte ClickedField { get; set; } = 0xFF;

    /// <summary>DS:C5C5: the mouse is on (Home takes the clicked field).</summary>
    public bool Mouse { get; set; }

    /// <summary>True once Keep, Exit or Escape ended the routine; <see cref="WasKept"/> for Keep.</summary>
    public bool Done { get; private set; }

    public bool WasKept { get; private set; }

    /// <summary>The last menu answer (bp-0x35): a raw name key runs the menu step with it, as the program (harmless:
    /// the name is reached by an extended key, which is what it holds then).</summary>
    private int _lastChoice = -1;

    /// <summary>True: Keep's rolled hit points divide a negative Constitution sum unsigned, as the program (the
    /// oracle); false: signed (original-bugs.md).</summary>
    public bool FaithfulConDivision { get; init; }

    /// <summary>
    /// PoD's test before Modify (after the gate <c>tpov_00aa @3594</c>): the experience 0x172 is still Create's
    /// (1,500,001, 750,000 or 500,000). Otherwise the name and a refusal on the bottom line. The program also lets
    /// any character through when the third command-line parameter is a developer word (a developer switch, not
    /// ported).
    /// </summary>
    public static bool Allowed(PodRecordView r)
    {
        int xp = r[0x172] | r[0x173] << 8 | r[0x174] << 16 | r[0x175] << 24;
        if (r.IsDqk)
            return xp is DqkCharacterCreation.Experience1 or DqkCharacterCreation.Experience2 or DqkCharacterCreation.Experience3;
        return xp is PodCharacterCreation.Experience1 or PodCharacterCreation.Experience2 or PodCharacterCreation.Experience3;
    }

    /// <summary>The start (tpov_0075:26fe–277c): DS:AB0C := 0xFF; the page; the abilities, exceptional Strength,
    /// maximum HP and name kept for Exit; the HP field drawn unlit, then Strength lit.</summary>
    public PodModify(EclCharacter c, byte[] ds, IPodModifyCalls calls)
    {
        _c = c;
        _ds = ds;
        _calls = calls;
        PodRecordView r = c.Record;
        calls.Page();
        for (int k = 0; k < 6; k++)
            _abilities[k] = r[0x11 + 2 * k];
        _exceptional = r[0x1C];
        _hp = r[0xB2];
        for (int k = 0; k < 16; k++)
            _name[k] = r[k];
        Field = HpField;
        calls.Draw(Field, false);
        Field = 0;
        calls.Draw(Field, true);
    }

    private byte D(int at) => at >= 0 && at < _ds.Length ? _ds[at] : (byte)0;
    private PodRecordView R => _c.PoolsRecord;
    private PodTables T => R.IsDqk ? PodTables.Dqk : PodTables.Pod;

    /// <summary>The name field's raw keys (root @6887): '1'..'9' and '\' are the keypad's (DS:5364, '\' 0x37), taken
    /// as extended; a 0 is followed by the extended key; Escape becomes 0.</summary>
    public (int Key, bool Extended) NameKey(int raw, Func<int> next)
    {
        int key = raw;
        bool ext = false;
        if (key is >= '1' and <= '9' or '\\')
        {
            key = key == '\\' ? 0x37 : D(KeypadKeys + key - 0x31);
            ext = true;
        }
        if (key == 0)
        {
            key = next();
            ext = true;
        }
        if (key == KeyEscape)
            key = 0;
        return (key, ext);
    }

    /// <summary>One key on the name field (after <see cref="NameKey"/>): not extended, Backspace deletes before the
    /// cursor and 0x20..0x7A types over it; extended keys as <see cref="MenuKey"/>.</summary>
    public void TypeKey(int key, bool extended)
    {
        var r = R;
        if (!extended)
        {
            if (key == KeyBackspace)
            {
                if (NameCursor > 1)
                {
                    byte len = r[0];
                    for (int i = NameCursor; i <= len; i++)
                        r[i - 1] = r[i];
                    r[0]--;
                    if (NameCursor > r[0])
                        NameCursor = r[0];
                }
            }
            else if (key is >= 0x20 and <= 0x7A && NameCursor <= 15)
            {
                r[NameCursor] = (byte)key;
                NameCursor++;
                if (NameCursor > 15)
                    NameCursor = 15;
                if (NameCursor > r[0])
                {
                    r[0]++;
                    r[NameCursor] = 0x20;
                }
            }
            _calls.Draw(Field, false);
            Step(_lastChoice, false);
            return;
        }
        _calls.Draw(Field, false);
        Step(key, true);
    }

    /// <summary>A menu answer outside the name field: a word (<see cref="Raise"/> … <see cref="Exit"/>), or with
    /// <paramref name="extended"/> (DS:AAE6) a key: Down / Up the next / previous field, Home the clicked field,
    /// Escape leaves as Exit.</summary>
    public void Menu(int answer, bool extended)
    {
        _lastChoice = answer;
        _calls.Draw(Field, false);
        Step(answer, extended);
    }

    /// <summary>An extended key: <see cref="Menu"/> with the key.</summary>
    public void MenuKey(int key) => Menu(key, true);

    private void Step(int a, bool extended)
    {
        var r = R;
        if (extended)
        {
            switch (a)
            {
                case KeyDelete:
                    if (Field == NameField && r[0] > 1)
                    {
                        if (NameCursor == r[0])
                        {
                            r[0]--;
                            NameCursor = r[0];
                        }
                        else
                        {
                            for (int i = NameCursor; i <= r[0] - 1; i++)
                                r[i] = r[i + 1];
                            r[0]--;
                        }
                    }
                    break;
                case KeyDown:
                    ClickedField = 0xFF;
                    Field = Field >= 7 ? 0 : Field + 1;
                    break;
                case KeyUp:
                    ClickedField = 0xFF;
                    Field = Field == 0 ? 7 : Field - 1;
                    break;
                case KeyHome:
                    if (Mouse && ClickedField != 0xFF)
                        Field = ClickedField;
                    break;
                case KeyEscape:
                    Restore();
                    return;
            }
        }
        else
        {
            switch (a)
            {
                case Lower:
                    if (Field < 6)
                        LowerAbility(Field);
                    else if (Field == HpField)
                    {
                        r[0xB2]--;
                        byte min = MinHp(r);
                        if (min > r[0xB2])
                            r[0xB2] = min;
                        r[0x1FC] = r[0xB2];
                    }
                    else
                        NameCursor = NameCursor == 1 ? r[0] : NameCursor - 1;
                    break;
                case Raise:
                    if (Field < 6)
                        RaiseAbility(Field);
                    else if (Field == HpField)
                    {
                        r[0xB2]++;
                        byte max = MaxHp(r);
                        if (max < r[0xB2])
                            r[0xB2] = max;
                        r[0x1FC] = r[0xB2];
                    }
                    else
                        NameCursor = NameCursor == r[0] ? 1 : NameCursor + 1;
                    break;
                case Exit:
                    Restore();
                    return;
            }
        }
        _calls.Recalc(_c);
        _calls.PagePart();
        _calls.Draw(Field, true);
        if (!extended && a == Keep)
            Finish();
    }

    /// <summary>The shell's whole-name entry (<see cref="Shell.ShellModify"/>): the record's string := <paramref name="name"/>
    /// (at most 15 characters), the cursor on its last character. Exit puts the old name back.</summary>
    public void SetName(string name)
    {
        var n = name.Length > 15 ? name[..15] : name;
        R[0] = (byte)n.Length;
        for (int k = 0; k < n.Length; k++)
            R[1 + k] = (byte)n[k];
        NameCursor = Math.Max(1, n.Length);
    }

    private int Lim(int k) => (ushort)((((sbyte)R[0xAD]) << 4) + (R.IsDqk ? DqkCharacterCreation.AbilityLimits : PodCharacterCreation.AbilityLimits) + k);
    private int Min(int s) => (ushort)(((sbyte)R[0xAE]) * 6 + (R.IsDqk ? DqkCharacterCreation.ClassMinimums : PodCharacterCreation.ClassMinimums) + s);

    private void AtLeast(int at, int table)
    {
        if (R[at] < D(table))
            R[at] = D(table);
    }

    private void AtMost(int at, int table)
    {
        if (R[at] > D(table))
            R[at] = D(table);
    }

    private void LowerAbility(int s)
    {
        var r = R;
        int at = 0x11 + 2 * s;
        r[at]--;
        switch (s)
        {
            case 0:
                if (r[0x1C] > 0)
                {
                    r[0x1C]--;
                    r[at]++;
                }
                else
                    AtLeast(at, Lim(r[0x166]));
                break;
            case 1:
                AtLeast(at, Lim(6));
                break;
            case 2:
                AtLeast(at, Lim(8));
                break;
            case 3:
                AtLeast(at, Lim(10));
                break;
            case 4:
                AtLeast(at, Lim(12));
                break;
            case 5:
                AtLeast(at, Lim(14));
                break;
        }
        AtLeast(at, Min(s));
        if (s == 2 && r[0x17D] > 0)
            r[0x17D] = 1;
        if (s == 4)
        {
            byte max = MaxHp(r);
            if (max < r[0xB2])
                r[0xB2] = max;
            r[0x1FC] = r[0xB2];
            ConRedraw();
        }
    }

    private void ConRedraw()
    {
        Field = NameField; // the program redraws field 6 (the name) after a Constitution change, as it does
        _calls.Draw(Field, false);
        Field = 4;
    }

    private void RaiseAbility(int s)
    {
        var r = R;
        int at = 0x11 + 2 * s;
        r[at]++;
        switch (s)
        {
            case 0:
                if (r[at] > D(Lim(2 + r[0x166])))
                {
                    if (r[at] > 18 && (r[0x153] != 0 || r[0x154] != 0 || r[0x155] != 0 || (r.IsDqk && r[0x152] != 0)) && D(Lim(4 + r[0x166])) > r[0x1C])
                        r[0x1C]++;
                    r[at] = D(Lim(2 + r[0x166]));
                }
                break;
            case 1:
                AtMost(at, Lim(7));
                break;
            case 2:
                AtMost(at, Lim(9));
                if (r[0x17D] > 0)
                    r[0x17D] = 1;
                break;
            case 3:
                AtMost(at, Lim(11));
                break;
            case 4:
                AtMost(at, Lim(13));
                byte min = MinHp(r);
                if (min > r[0xB2])
                    r[0xB2] = min;
                r[0x1FC] = r[0xB2];
                ConRedraw();
                break;
            case 5:
                AtMost(at, Lim(15));
                if (r.IsDqk)
                    AtLeast(at, Min(s)); // the mountain dwarf's paladin: his race ends at 16, his class begins at 17
                break;
        }
    }

    /// <summary>Exit / Escape: the abilities, exceptional Strength, maximum HP and name back; current HP 0x1FC := 0xB2;
    /// <c>tpov_00ec @0ebf</c>.</summary>
    private void Restore()
    {
        var r = R;
        for (int k = 0; k < 6; k++)
            r[0x11 + 2 * k] = _abilities[k];
        r[0x1C] = _exceptional;
        r[0xB2] = _hp;
        int n = Math.Min((int)_name[0], 15);
        r[0] = (byte)n;
        for (int k = 1; k <= n; k++)
            r[k] = _name[k];
        r[0x1FC] = r[0xB2];
        _calls.Recalc(_c);
        Done = true;
    }

    /// <summary>
    /// Keep (tpov_0075:332a–349a): <c>tpov_0102 @0000</c>; a magic-user forgets every magic-user spell
    /// (<c>tpov_0075:24e6</c>) and learns Create's again (<see cref="PodCharacterCreation.MageSpells"/>); the rolled
    /// HP 0x17C := 0xB2 − (Σ over the classes held of <see cref="ConAdjust"/> × the level, the ranger's + 1, a class at
    /// or above its name level counted at name level − 1; a byte) div the classes; each permanent ability := the
    /// current one, 0x1D := 0x1C.
    /// </summary>
    private void Finish()
    {
        var r = R;
        _calls.Kept(_c);
        if (r[0x156] != 0)
        {
            for (int id = 1; id <= 0x7E; id++)
                if (D(PodCharacterCreation.Spells + 16 * id) == 2)
                    r[0xB2 + id] = 0;
            if (r.IsDqk)
                DqkCharacterCreation.MageSpells(r.Bytes, _ds); // her routine forgets spell n + 1 for n (0x3F479, original-bugs.md)
            else
                PodCharacterCreation.MageSpells(r, _ds);
        }
        byte sum = 0, count = 0;
        for (int k = 0; k <= 6; k++)
        {
            byte lvl = r[0x151 + k];
            if (lvl == 0)
                continue;
            byte con = (byte)ConAdjust(r, k);
            byte nameLevel = D(T.NameLevels + k);
            if (lvl < nameLevel)
                sum += (byte)(con * (k == 4 ? lvl + 1 : lvl));
            else
                sum += (byte)(con * (nameLevel - 1));
            count++;
        }
        if (count > 0)
        {
            byte share = FaithfulConDivision ? (byte)(sum / count) : (byte)((sbyte)sum / count);
            r[0x17C] = (byte)(r[0xB2] - share);
        }
        for (int s = 0; s <= 5; s++)
            r[0x10 + 2 * s] = r[0x11 + 2 * s];
        r[0x1D] = r[0x1C];
        Done = true;
        WasKept = true;
    }

    /// <summary>PoD <c>tpov_00ec:3d89(class, record)</c>: the Constitution HP adjustment by Con 0x19: 3 → −2; 4–6 → −1;
    /// 7–14 → 0; 15 → 1; 16 → 2; 17–19 → Con − 14 for a fighter, paladin or ranger, else 2. Other values leave the
    /// result unset (stack residue, rule (b)): 0 here.</summary>
    public static int ConAdjust(PodRecordView r, int cls) => r[0x19] switch
    {
        3 => -2,
        >= 4 and <= 6 => -1,
        >= 7 and <= 14 => 0,
        15 => 1,
        16 => 2,
        >= 17 and <= 19 => cls is 2 or 3 or 4 || (cls == 1 && r.IsDqk) ? r[0x19] - 14 : 2,
        _ => 0,
    };

    /// <summary>
    /// PoD <c>tpov_0075:441e(record)</c>, the fewest hit points: per class held below its name level its level (the
    /// ranger's + 1) and level × <see cref="PodTraining.ConBonus"/> (<c>:439f</c>); at or above it a fixed amount by
    /// the levels over (cleric 2·o + 9, fighter / paladin 3·o + 9, ranger 2·o + 11, magic-user o + 11, thief 2·o + 10,
    /// o = level − name level + 1; the druid none) and (name level − 1) × the bonus. A Constitution sum below 1 is left
    /// out; the total div the classes.
    /// </summary>
    public byte MinHp(PodRecordView r)
    {
        var t = new PodTraining(_ds, T);
        int sum = 0, con = 0, count = 0;
        for (int k = 0; k <= 6; k++)
        {
            byte lvl = r[0x151 + k];
            if (lvl == 0)
                continue;
            byte nameLevel = D(T.NameLevels + k);
            count++;
            if (lvl < nameLevel)
            {
                sum += lvl + (k == 4 || (k == 1 && r.IsDqk) ? 1 : 0); // Dark Queen 0x3DF5E: the knight as the ranger; past the cap see KnightLeast
                con += lvl * t.ConBonus(k, r);
            }
            else
            {
                int o = (byte)(lvl - nameLevel + 1);
                sum += k switch { 0 => o * 2 + 9, 2 or 3 => o * 3 + 9, 1 when r.IsDqk && !FaithfulKnightHp => KnightLeast(o), 4 => o * 2 + 11, 5 => o + 11, 6 => o * 2 + 10, _ => 0 };
                con += (nameLevel - 1) * t.ConBonus(k, r);
            }
            sum = (short)sum;
            con = (short)con;
        }
        if (count == 0)
            return 0; // the program divides by zero (Modify always has a class)
        return (byte)((con < 1 ? sum : (short)(sum + con)) / count);
    }

    /// <summary>
    /// PoD <c>tpov_00aa:3975(record)</c>, the most hit points: per class held above the level at the class change
    /// 0x139, or with an old level 0x158 + k, (die sides DS:6DD7 + <see cref="ConAdjust"/>) × the levels below the name
    /// level (the ranger one more), and past it 2 (cleric, ranger, thief), 3 (fighter, paladin) or 1 (magic-user) a
    /// level (the ranger also one more die); a dual class's new levels count from 0x139. The total div the classes of
    /// the current class line (a byte; 0 with none and no class change).
    /// </summary>
    public byte MaxHp(PodRecordView r)
    {
        if (r.IsDqk)
            return DqkMaxHp(r); // PodModify.Dqk.cs
        int count = 0;
        ushort sum = 0;
        byte change = r[0x139];
        for (int k = 0; k <= 6; k++)
        {
            byte lvl = r[0x151 + k], old = r[0x158 + k];
            if (!((lvl != 0 && change < lvl) || old != 0))
                continue;
            byte con = (byte)ConAdjust(r, k);
            byte sides = D(T.HpDiceSides + k), nameLevel = D(T.NameLevels + k);
            byte l;
            bool counted;
            if (old == 0)
            {
                count++;
                l = lvl;
                counted = change == 0;
            }
            else
            {
                l = old;
                counted = true;
            }
            if (l < nameLevel)
            {
                if (counted || l <= change)
                {
                    if (k == 4)
                        l++;
                }
                else
                {
                    l = (byte)(l - change);
                    counted = true;
                }
                if (counted)
                    sum += (ushort)((sides + (sbyte)con) * l);
            }
            else
            {
                byte a, b;
                if (counted || l <= change)
                {
                    b = (byte)(l - nameLevel + 1);
                    a = (byte)((nameLevel - 1) * (sides + (sbyte)con));
                }
                else
                {
                    counted = true;
                    if (change < nameLevel - 1)
                    {
                        a = (byte)((nameLevel - change - 1) * (sides + (sbyte)con));
                        b = (byte)(l - nameLevel + 1);
                    }
                    else
                    {
                        b = (byte)(l - change);
                        a = 0;
                    }
                }
                if (k == 4)
                    a = (byte)(a + D(T.HpDiceSides + 4) + (sbyte)con);
                if (counted)
                    sum += k switch
                    {
                        0 or 4 or 6 => (ushort)(a + b * 2),
                        2 or 3 => (ushort)(a + b * 3),
                        5 => (ushort)(a + b),
                        _ => 0,
                    };
            }
        }
        if (count == 0)
            return change == 0 ? (byte)0 : (byte)sum;
        return (byte)(sum / count);
    }
}
