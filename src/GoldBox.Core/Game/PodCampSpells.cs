using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The front end of Pools of Darkness v1.10's camp Magic menu (<see cref="PodCampSpells"/>): the windows, messages and
/// questions the program draws or asks. Texts are named by their program offsets (<see cref="PodCampSpells"/> constants).
/// </summary>
public interface IPodMagicUi
{
    /// <summary>PoD <c>tpov_00aa @30f3</c>(mode, action, var index, var more): the spell list window on the current
    /// character (rows <c>tpov_00bb:09de</c>(mode); <see cref="PodSpellLists"/>, <see cref="PodScrollLists"/>). Returns
    /// the spell picked (0: none, the list left) and more (the list had rows); <paramref name="index"/> is the
    /// program's word var (the highlight; −1 = new list).</summary>
    (int Spell, bool More) List(int mode, int action, ref int index);

    /// <summary>PoD root <c>0142:0217</c>(0x16, 0x26, 0x11, 1): the text window cleared.</summary>
    void ClearWindow();

    /// <summary>PoD <c>tpov_00bb @121c</c>(spell, 0, 1, var): the spell cast from the camp.</summary>
    void Cast(int spell);

    /// <summary>PoD <c>tpov_00ec @1b08</c>(member, text, 10, 1): a member message (the name, then the text).</summary>
    void MemberMessage(EclCharacter c, int text);

    /// <summary>PoD <c>tpov_00ec @1aac</c>(text): the row-24 message.</summary>
    void Message(int text);

    /// <summary>PoD <c>tpov_0108 @2254</c>(DS:29A1, DS:5362): the scribe question; true when the answer is the second
    /// word (DS:5363, No).</summary>
    bool AskNo();

    /// <summary>PoD <c>tpov_00ec @2ed1</c>: the screen redrawn.</summary>
    void Redraw();

    /// <summary>PoD <c>tpov_006b:05c9</c>'s drawing: the window cleared, then one line per class with slots (rows
    /// 0x12.., colour 10): the class label at column 1, the nine cells at 0x0E + 3 · (level − 1).</summary>
    void SlotTable(IReadOnlyList<PodSlotRow> rows);

    /// <summary>PoD <c>tpov_006b:0ee9</c>'s window: root <c>0142:00d4</c>(0), <c>tpov_0108 @002f</c>(0), the list
    /// <c>tpov_0108 @1d45</c> (DS:278C, DS:2B12, at 0x16, 0x26, 4, 1) and its release <c>:2363</c>.</summary>
    void DisplayList(IReadOnlyList<PodDisplayEntry> entries);
}

/// <summary>One line of the slot table (<c>tpov_006b:05c9</c>): the class (0 cleric, 1 druid, 2 magic-user) and the
/// nine cells for levels 1..9: the slots left as text, or one space where the character has no slot of that level.</summary>
public sealed record PodSlotRow(int Class, string[] Cells);

/// <summary>One entry of the camp Display list (<c>tpov_006b:0e2c</c>): a heading (flag 1: a blank line or a member's
/// name) or a line (flag 0: an effect, named by DS:4061 + 38 · id after one space, or the none text CS:0ED5).</summary>
public sealed record PodDisplayEntry(PodDisplayKind Kind, bool Heading, int Member = -1, int Effect = 0);

public enum PodDisplayKind { Blank, Name, Effect, None }

/// <summary>
/// Pools of Darkness v1.10's camp Magic menu and its commands (unit <c>tpov_006b</c>, docs/re/pod-camp.md section 9):
/// the menu <c>:10ac</c>, Cast <c>:04f2</c>, the slot table <c>:05c9</c>, Memorize <c>:0920</c>, Scribe <c>:0b69</c>,
/// Display <c>:0ee9</c> (with <c>:0e2c</c>), on the current character (DS:9CEE). SotSB's partners: <see cref="CampCast"/>,
/// <see cref="CampSpells"/>, <see cref="SotsbScrolls"/> (in the Client's camp screens).
/// </summary>
public sealed class PodCampSpells(EclMemory memory, PodCampMagic magic, IPodMagicUi ui)
{
    public EclMemory Memory { get; } = memory;
    public PodCampMagic Magic { get; } = magic;
    public IPodMagicUi Ui { get; } = ui;

    /// <summary>The menu words (CS:32CE) and texts (code-segment offsets of <c>tpov_006b</c>, data offsets where so
    /// named).</summary>
    public const int Cast = 0, Memorize = 1, Scribe = 2, Display = 3, Rest = 4, Exit = 5,
        CastNoneText = 0x04DA, MemorizeNoneText = 0x0905, ScribeNoneText = 0x0AF2, ScribeKnownText = 0x0B0A,
        ScribeMarkedText = 0x0B26, ScribeLevelText = 0x0B4A, DisplayNoneText = 0x0ED5;

    /// <summary>PoD <c>tpov_006b:03be</c>(activity): 1 cast, 2 memorise, 3 scribe; the refusal shown by the caller's
    /// seam (<see cref="PodCampCheck"/>).</summary>
    public Func<int, bool> Check { get; init; } = _ => true;

    /// <summary>The Magic menu's Rest (<c>:07c0</c>, var interrupted); true ends the menu and the camp.</summary>
    public Func<bool>? OnRest { get; init; }

    /// <summary>Stand-ins for the menu's commands (null: this class's own <see cref="RunCast"/>, <see cref="RunMemorize"/>,
    /// <see cref="RunScribe"/>, <see cref="RunDisplay"/>).</summary>
    public Action? OnCast { get; init; }
    public Action? OnMemorize { get; init; }
    public Action? OnScribe { get; init; }
    public Action? OnDisplay { get; init; }

    /// <summary>The hot-key handler <c>tpov_00aa @2f7b</c> (with the portrait <c>tpov_00ec @0987</c> off and on).</summary>
    public Action<int>? OnHotKey { get; init; }

    /// <summary>PoD <c>tpov_00ec @27c1</c>(member, 0x10): the scroll lists' identifying effect.</summary>
    public Func<EclCharacter, byte, bool> HasEffect { get; init; } = (c, id) => c.HasEffect(id);

    EclCharacter Current => Memory.Party?.Current ?? throw new InvalidOperationException("no current character");

    /// <summary>The words the Magic menu offers: Rest (4) is left out when global 0x2B (the interruption percent) is
    /// 100 or more and global 0x2A (safe ticks) is 1, as on the camp menu.</summary>
    public IReadOnlyList<int> Offered()
    {
        var g = Memory.PodGlobals;
        bool certain = g[PodClock.InterruptPercentGlobal] >= 100 && g[PodClock.SafeTicksGlobal] == 1;
        var l = new List<int>(6);
        for (int i = Cast; i <= Exit; i++)
            if (!(certain && i == Rest))
                l.Add(i);
        return l;
    }

    /// <summary>
    /// PoD <c>tpov_006b:10ac</c>(var ended): until ended is set, Exit (5) is picked or an extended Escape: the menu
    /// (CS:32CE; the highlight DS:AAE5 kept between rounds, starting at 1); an extended key goes to the hot-key
    /// handler; Cast <c>:04f2</c>, Memorize <c>:0920</c>, Scribe <c>:0b69</c>, Display <c>:0ee9</c>, Rest <c>:07c0</c>
    /// (which sets ended). Returns ended.
    /// </summary>
    public bool Run(Func<IReadOnlyList<int>, (int Code, bool Extended)> pick)
    {
        bool ended = false;
        int code = 0xFF;
        bool ext = false;
        while (!ended && code != Exit && !(ext && code == 0x1B))
        {
            (code, ext) = pick(Offered());
            if (ext)
            {
                OnHotKey?.Invoke(code);
                continue;
            }
            switch (code)
            {
                case Cast: (OnCast ?? RunCast)(); break;
                case Memorize: (OnMemorize ?? RunMemorize)(); break;
                case Scribe: (OnScribe ?? RunScribe)(); break;
                case Display: (OnDisplay ?? RunDisplay)(); break;
                case Rest: ended = OnRest?.Invoke() ?? false; break;
            }
        }
        return ended;
    }

    /// <summary>
    /// PoD <c>tpov_006b:04f2</c>: with the check (1) passed, the cast list (mode 0, action 1) until nothing is picked:
    /// a pick clears the window and casts (<see cref="IPodMagicUi.Cast"/>); none picked from a list with rows ends it;
    /// an empty list gives the member message CS:04DA. The screen is redrawn when a list had rows.
    /// </summary>
    public void RunCast()
    {
        bool did = false;
        int index = -1;
        if (Check(1))
        {
            int spell;
            do
            {
                (spell, bool more) = Ui.List(0, 1, ref index);
                if (spell != 0)
                {
                    did = true;
                    Ui.ClearWindow();
                    Ui.Cast(spell);
                }
                else if (more)
                    did = true;
                else
                    Ui.MemberMessage(Current, CastNoneText);
            }
            while (spell != 0);
        }
        if (did)
            Ui.Redraw();
    }

    /// <summary>
    /// PoD <c>tpov_006b:05c9</c> on the current character: DS:AE8A := 0; for class 0..2 and level 1..9 the cell is the
    /// slots left (<see cref="PodCampMagic.SlotsLeft"/>, as text cut to two characters), or one space (CS:05A0) when
    /// the slot byte 0x17C + 9 · class + level is 0; a class with any slot gets a line. With a line, the window is
    /// cleared and the lines drawn. Returns whether any class has slots.
    /// </summary>
    public bool SlotTable(EclCharacter c, bool draw = true)
    {
        var rows = new List<PodSlotRow>(3);
        for (int cls = 0; cls <= 2; cls++)
        {
            var cells = new string[9];
            bool any = false;
            for (int level = 1; level <= 9; level++)
            {
                int left = Magic.SlotsLeft(c, cls, level, out _);
                string s = left.ToString();
                cells[level - 1] = s.Length > 2 ? s[..2] : s;
                if (c.Record[PodCampMagic.SlotBase + cls * 9 + level] == 0)
                    cells[level - 1] = " ";
                else
                    any = true;
            }
            if (any)
                rows.Add(new PodSlotRow(cls, cells));
        }
        if (rows.Count > 0 && draw)
        {
            Ui.ClearWindow();
            Ui.SlotTable(rows);
        }
        return rows.Count > 0;
    }

    /// <summary>
    /// PoD <c>tpov_006b:0920</c>: refused by the check (2), the member message CS:0905 follows when record 0x1EE (in
    /// play) is set. Else the pending list (mode 5, action 5) asks first: a list with rows and nothing picked (No)
    /// clears the pending spells (<see cref="PodCampMagic.ClearPending"/>) and goes on, a pick (Yes) ends. Then until
    /// done: the slot table (none: the message CS:0905, done); the book list (mode 1, action 2): none picked ends; a
    /// spell with a slot left (<see cref="PodCampMagic.SlotsLeft"/> above 0) goes into the first memorised byte that
    /// is 0 (the scan has no end test; a byte index) as id + 0x80 (pending), then the sort <c>:086a</c>. When the book
    /// list was shown, the pending list once more (No clears). The screen is redrawn when a list was shown.
    /// The program's second test, class 2 with DS:AE8A above 0, never holds: AE8A is only zeroed (here, by the slot
    /// table just before) and lowered while above 0 (<c>tpov_007c @22cd</c>); DS:AE88 := 0 is never read.
    /// </summary>
    public void RunMemorize()
    {
        var c = Current;
        if (!Check(2))
        {
            if (c.Record[PodCampMagic.InPlay] != 0)
                Ui.MemberMessage(c, MemorizeNoneText);
            return;
        }
        bool done = false;
        int index = -1;
        var (spell, more) = Ui.List(5, 5, ref index);
        bool shown = true;
        if (more)
        {
            if (spell == 0)
                PodCampMagic.ClearPending(c);
            else
                done = true;
        }
        else
            shown = false;
        index = -1;
        while (!done)
        {
            done = !SlotTable(c);
            if (done)
            {
                Ui.MemberMessage(c, MemorizeNoneText);
                continue;
            }
            (spell, _) = Ui.List(1, 2, ref index);
            shown = true;
            if (spell == 0)
            {
                done = true;
                continue;
            }
            if (Magic.SlotsLeft(c, Magic.SpellClass(spell), Magic.SpellLevel(spell), out _) > 0)
            {
                byte i = 0;
                while (c.Record[PodCampMagic.MemorisedBase + i] != 0)
                    i++;
                c.Record[PodCampMagic.MemorisedBase + i] = (byte)(spell + 0x80);
                PodCampMagic.SortMemorised(c);
            }
        }
        if (index != -1)
        {
            index = -1;
            (spell, more) = Ui.List(5, 5, ref index);
            if (more && spell == 0)
                PodCampMagic.ClearPending(c);
        }
        if (shown)
            Ui.Redraw();
    }

    /// <summary>
    /// PoD <c>tpov_006b:0b69</c>: with the check (3) passed, the marked list (mode 6, action 0): with rows, the
    /// question; No clears the marks (<see cref="PodCampMagic.ClearScrollMarks"/>) and goes on, Yes ends. Then until
    /// done: the scroll list (mode 3, action 3); none picked ends (an empty list: the member message CS:0AF2). A spell
    /// in the book (0xB2 + id): the message CS:0B0A. Else the readable items' scroll bytes above 0x7F holding the
    /// spell: the message CS:0B26 (once per such byte), marked already. Else with a slot of the spell's class and level
    /// (0x17C + 9 · class + level above 0) the first byte equal to the spell on any item (readable or not), item by
    /// item, gets bit 7; without a slot the message CS:0B4A. When the scroll list was shown, the marked list and
    /// question once more (No clears). The screen is redrawn when a list was shown.
    /// </summary>
    public void RunScribe()
    {
        if (!Check(3))
            return;
        var c = Current;
        bool done = false;
        int index = -1;
        var (spell, more) = Ui.List(6, 0, ref index);
        bool shown = true;
        if (more)
        {
            if (Ui.AskNo())
                Magic.ClearScrollMarks(c);
            else
                done = true;
        }
        else
            shown = false;
        index = -1;
        while (!done)
        {
            (spell, more) = Ui.List(3, 3, ref index);
            if (spell == 0)
            {
                done = true;
                if (!more)
                    Ui.MemberMessage(c, ScribeNoneText);
                else
                    shown = true;
                continue;
            }
            shown = true;
            if (c.Record[PodSpellLists.Book + spell] != 0)
            {
                Ui.Message(ScribeKnownText);
                continue;
            }
            bool found = false;
            foreach (var it in c.Items.ToList())
            {
                if (found)
                    break;
                if (!Magic.Readable(it))
                    continue;
                for (int k = 0; k < 3; k++)
                {
                    byte b = it[PodCampMagic.ScrollBytes + k];
                    if (b > 0x7F && (b & 0x7F) == spell)
                    {
                        Ui.Message(ScribeMarkedText);
                        found = true;
                    }
                }
            }
            if (found)
                continue;
            int slot = PodCampMagic.SlotBase + (sbyte)Magic.SpellClass(spell) * 9 + Magic.SpellLevel(spell);
            if (c.Record[slot] == 0)
            {
                Ui.Message(ScribeLevelText);
                continue;
            }
            foreach (var it in c.Items)
            {
                if (found)
                    break;
                for (int k = 0; k < 3 && !found; k++)
                    if (it[PodCampMagic.ScrollBytes + k] == spell)
                    {
                        it[PodCampMagic.ScrollBytes + k] |= 0x80;
                        found = true;
                    }
            }
        }
        if (index != -1)
        {
            index = -1;
            (_, more) = Ui.List(6, 0, ref index);
            if (more && Ui.AskNo())
                Magic.ClearScrollMarks(c);
        }
        if (shown)
            Ui.Redraw();
    }

    /// <summary>PoD <c>tpov_006b:0ee9</c>: the effects Display names (the Pascal set at CS:0EB5).</summary>
    public static readonly byte[] NamedEffects =
        [1, 2, 4, 5, 6, 8, 9, 10, 12, 13, 14, 15, 16, 17, 19, 20, 21, 23, 24, 25, 28, 29, 32, 33, 34, 35, 36, 37, 38, 39,
         41, 42, 45, 46, 49, 50, 54, 55, 56, 57, 61, 62, 63, 68, 69, 71, 74, 75, 78, 89, 92, 93, 98, 115, 119, 121, 122,
         123, 126];

    /// <summary>
    /// PoD <c>tpov_006b:0ee9</c>'s list (entries appended by <c>:0e2c</c>, 46-byte nodes: text[40], flag +0x29, link
    /// +0x2A): a blank heading (CS:0EB3, one space), then per party member: the name (record +0, flag 1); each effect
    /// of its list whose id is in <see cref="NamedEffects"/> as a line; none: the line CS:0ED5; a blank heading.
    /// </summary>
    public static List<PodDisplayEntry> DisplayEntries(IReadOnlyList<EclCharacter> party)
    {
        var l = new List<PodDisplayEntry> { new(PodDisplayKind.Blank, true) };
        for (int m = 0; m < party.Count; m++)
        {
            l.Add(new(PodDisplayKind.Name, true, m));
            int n = 0;
            foreach (var e in party[m].Effects)
                if (NamedEffects.Contains(e[0]))
                {
                    n++;
                    l.Add(new(PodDisplayKind.Effect, false, m, e[0]));
                }
            if (n == 0)
                l.Add(new(PodDisplayKind.None, false, m));
            l.Add(new(PodDisplayKind.Blank, true));
        }
        return l;
    }

    /// <summary>PoD <c>tpov_006b:0ee9</c>: the list shown (<see cref="IPodMagicUi.DisplayList"/>), the screen redrawn.</summary>
    public void RunDisplay()
    {
        Ui.DisplayList(DisplayEntries(Memory.Party?.Members ?? []));
        Ui.Redraw();
    }
}

/// <summary>
/// Pools of Darkness v1.10's scroll lists, modes 3 and 6 of <c>tpov_00bb:09de</c>(mode) (modes 0, 1, 4, 5:
/// <see cref="PodSpellLists"/>): the walk <c>tpov_00bb:095a</c>(pending, typed) over the current character's items
/// (DS:AB3A) with <c>:0858</c> per readable one (<c>tpov_00bb:6c36</c>, item type 0x27 or 0x28) and the row adder
/// <c>:0335</c>. Mode 3 = (0, 1), mode 6 = (1, 1). No sort and no counts: rows in item order, a level heading
/// (DS:0AAC + 41 · level) before a row whose level differs from the previous row's (the first row's from 0). The item
/// of each row goes in DS:844C + 4 · row.
/// </summary>
public static class PodScrollLists
{
    /// <summary>The item type byte (+0x2E) and the identified bits (+0x35, low 3).</summary>
    public const int Type = 0x2E, Hidden = 0x35;

    /// <summary>
    /// <c>:0858</c>(pending, typed) for one item: typed and the item type's class (DS:94D6 + 16 · type,
    /// <paramref name="typeClass"/>) is 0x0C: skipped. With the effect 0x10 (<paramref name="hasEffect"/>), or
    /// <c>tpov_0102 @1276</c>(member, 0) above 0 (<paramref name="f1276"/>) and class 0x0C, the low 3 bits of +0x35 are
    /// cleared (identified). With any of them set the item is skipped; else each scroll byte (0x3C..0x3E) above 0x80
    /// (pending) or above 0 (not) is a row.
    /// </summary>
    public static List<CampSpellRow> Build(int mode, EclCharacter c, Func<int, int> level, Func<byte[], bool> readable,
        Func<int, int> typeClass, Func<EclCharacter, byte, bool> hasEffect, Func<EclCharacter, int> f1276)
    {
        var rows = new List<CampSpellRow>();
        if (mode is not (3 or 6))
            return rows;
        int last = 0;
        foreach (var it in c.Items)
            if (readable(it))
                Add(rows, it, c, mode == 6, typed: true, level, typeClass, hasEffect, f1276, ref last);
        return rows;
    }

    /// <summary>
    /// Mode 2 of <c>tpov_00bb:09de</c> (the Items page's Use on a scroll, <c>tpov_00aa:30f3</c>(2, 1) from
    /// <c>tpov_00aa:1e0a</c>; read s186): DS:8510 := 0, then <c>:0858</c>(0, 0) on the one scroll DS:AB3A (no readable
    /// test, not typed): each non-zero scroll byte a row, pending ones too, unless the scroll is unidentified.
    /// </summary>
    public static List<CampSpellRow> One(byte[] scroll, EclCharacter c, Func<int, int> level, Func<int, int> typeClass,
        Func<EclCharacter, byte, bool> hasEffect, Func<EclCharacter, int> f1276)
    {
        var rows = new List<CampSpellRow>();
        int last = 0;
        Add(rows, scroll, c, pending: false, typed: false, level, typeClass, hasEffect, f1276, ref last);
        return rows;
    }

    /// <summary><c>:0858</c>(pending, typed) on one item (DS:AB3A).</summary>
    private static void Add(List<CampSpellRow> rows, byte[] it, EclCharacter c, bool pending, bool typed,
        Func<int, int> level, Func<int, int> typeClass, Func<EclCharacter, byte, bool> hasEffect,
        Func<EclCharacter, int> f1276, ref int last)
    {
        int cls = typeClass(it[Type]);
        if (typed && cls == 0x0C)
            return;
        if (hasEffect(c, 0x10) || (byte)f1276(c) > 0 && cls == 0x0C)
            it[Hidden] &= 0xF8;
        if ((it[Hidden] & 7) != 0)
            return;
        for (int k = 0; k < 3; k++)
        {
            byte b = it[PodCampMagic.ScrollBytes + k];
            if (pending ? b <= 0x80 : b == 0)
                continue;
            int l = level(b & 0x7F);
            rows.Add(new CampSpellRow(b & 0x7F, b > 0x7F, it, l != last ? l : null));
            last = l;
        }
    }
}
