using System.Text;

namespace GoldBox.Core.Game;

/// <summary>
/// The globals PoD's menu unit <c>tpov_0108</c> keeps between calls (docs/re/pod-start-menu.md section 9): the lit
/// entry DS:AAE5, the extended flag DS:AAE6 (the answer is a key, not a word), the click flag DS:AAE7, the list's top
/// index DS:AAE3, the list's column bounds DS:AB06 / AB07, the word table DS:AB0E (20 slots of word index, hotkey), the
/// colours DS:AB36 (words, 10), DS:AB37 (prompt and list labels, 13) and DS:AB38 (hotkeys and the lit word, 15) that
/// the start-up PoD <c>tpov_0079:01d1</c> sets, and the time-out DS:AAE8 / AAEA (hundredths) with its answer DS:AAEC.
/// </summary>
public sealed class PodMenuState
{
    public byte Lit { get; set; }
    public bool Extended { get; set; }
    public bool Clicked { get; set; }
    public int Top { get; set; }
    public byte ColumnFirst { get; set; } = 0x7F;
    public byte ColumnLast { get; set; } = 0x80;
    /// <summary>DS:AB0E: 20 slots of (word index, hotkey); 0xFF an empty slot.</summary>
    public byte[] Table { get; } = Enumerable.Repeat((byte)0xFF, 40).ToArray();
    public byte Words { get; set; } = 10;
    public byte Prompt { get; set; } = 13;
    public byte Bright { get; set; } = 15;
    public int TimeOut { get; set; }
    public byte TimeOutAnswer { get; set; }

    /// <summary>PoD <c>tpov_0108:00cb</c>(n): the table emptied (0xFF) and words 0..n shown (n included).</summary>
    public void ShowFirst(byte n)
    {
        Array.Fill(Table, (byte)0xFF);
        for (int i = 0; ; i++)
        {
            Table[2 * i] = (byte)i;
            if (i == n)
                break;
        }
    }

    /// <summary>PoD <c>tpov_0108:00ab</c>(count, word): word shown in slot count, count + 1.</summary>
    public void Show(ref byte count, byte word)
    {
        Table[2 * count] = word;
        count++;
    }

    /// <summary>The start-up's values (PoD <c>tpov_0079:01d1</c>: DS:AB37 13, DS:AB36 10, DS:AB38 15, DS:AAE3 = DS:AAE5 = 1).</summary>
    public static PodMenuState StartUp() => new() { Prompt = 13, Words = 10, Bright = 15, Lit = 1, Top = 1 };
}

/// <summary>
/// One call of PoD's horizontal menu <c>tpov_0108:1009</c>(prompt, words, keypad, animate) as a screen model
/// (docs/re/pod-start-menu.md section 9). Opening it runs PoD's nested <c>tpov_0108:0e07</c> (the shown words: each
/// word of <c>words</c> whose index is the next slot of the table, its hotkey written into the slot, the trailing
/// space dropped), the two-row test (an '@' in the shown words: the words on rows 0x17 and 0x18, else row 0x18), PoD
/// <c>tpov_0108:0135</c> (the entries: a word starts at each capital or digit and ends two before the next; the
/// entries on the first row = the entry the '@' follows), the lit entry kept in range (0 or past the last: 1), the
/// prompt drawn at column 0 row 0x18 (root:4b44, colour DS:AB37) and the line PoD <c>tpov_0108:025a</c>. Then
/// <see cref="Key"/> for each ReadKey and <see cref="TimeOutAnswer"/> when DS:AAE8 runs out.
/// The answer (PoD <c>tpov_0108:0f5d</c>): with DS:AAE6 set the key itself, else the word index of the first slot
/// whose hotkey is the key (0xFF none). The wait loop's pictures and colour cycling are <see cref="Explore.VgaPictures"/>
/// (PoD <c>tpov_0108:1240</c>, <c>:1309</c>) and the frames of <c>tpov_0111:00a8</c>; the mouse (DS:C5C5) and the
/// joystick are the Client's own. Confirmed whole under emulation (<c>tools/scripts/pod_menu_widgets_oracle.py</c>,
/// <c>PodMenuWidgetTests</c>).
/// Routines (each PoD): PoD <c>tpov_0108:1009</c> the menu; PoD <c>tpov_0108:0e07</c> the shown words; PoD
/// <c>tpov_0108:0135</c> the entries; PoD <c>tpov_0108:025a</c> the line; PoD <c>tpov_0108:043c</c> Return; PoD
/// <c>tpov_0108:0d0f</c> left; PoD <c>tpov_0108:0d42</c> right; PoD <c>tpov_0108:0d75</c> the other row; PoD
/// <c>tpov_0108:0f5d</c> the answer; PoD <c>tpov_0108:00ab</c> / PoD <c>tpov_0108:00cb</c> the word table
/// (<see cref="PodMenuState"/>); PoD <c>tpov_0108:2254</c> yes / no (<see cref="PodYesNo"/>).
/// </summary>
public sealed class PodMenu
{
    /// <summary>DS:5364: the keys the digits '1'..'9' answer as (extended) with the keypad flag.</summary>
    public static readonly byte[] DigitKeys = [0x4F, 0x50, 0x51, 0x4B, 0x20, 0x4D, 0x47, 0x48, 0x49];

    private readonly PodMenuState s;
    private readonly bool keypad;
    private readonly byte[] start = new byte[64];
    private readonly byte[] end = new byte[64];
    private byte key;
    private bool timedOut;

    /// <summary>The shown words (a Pascal string: [0] the length).</summary>
    public byte[] Shown { get; }
    public byte[] PromptText { get; }
    public int Count { get; private set; }
    public bool TwoRows { get; }
    public byte Row { get; }
    /// <summary>The entries on the first row of a two-row menu (PoD <c>tpov_0108:0135</c>'s count at the '@').</summary>
    public int PerRow { get; private set; }
    public List<PodDraw> Draws { get; }
    public bool Done { get; private set; }
    public byte? Answer { get; private set; }

    public PodMenu(PodMenuState state, string prompt, string words, bool keypad, List<PodDraw>? sink = null)
        : this(state, Encoding.Latin1.GetBytes(prompt), Encoding.Latin1.GetBytes(words), keypad, sink)
    {
    }

    public PodMenu(PodMenuState state, byte[] prompt, byte[] words, bool keypad, List<PodDraw>? sink = null)
    {
        s = state;
        this.keypad = keypad;
        Draws = sink ?? [];
        PromptText = prompt.Length > 40 ? prompt[..40] : prompt;
        Shown = ShownWords(state, words.Length > 255 ? words[..255] : words);
        TwoRows = Array.IndexOf(Shown, (byte)'@', 1) > 0;
        Row = (byte)(TwoRows ? 0x17 : 0x18);
        s.Extended = false;
        Parse();
        if (s.Lit > Count || s.Lit == 0)
            s.Lit = 1;
        if (PromptText.Length > 0)
            Draws.Add(new PodDraw("text", [0, 0x18, s.Prompt, 0], Encoding.Latin1.GetString(PromptText)));
        Line(s.Lit);
    }

    private static bool Hot(byte c) => c is >= (byte)'0' and <= (byte)'9' or >= (byte)'A' and <= (byte)'Z';

    /// <summary>PoD <c>tpov_0108:0e07</c>: the shown words, the slots' hotkeys written (DS:AB0F + 2·slot).</summary>
    private static byte[] ShownWords(PodMenuState s, byte[] full)
    {
        var w = new List<byte> { 0 };
        int slot = 0, word = 0, k = 1, n = full.Length;
        while (k <= n)
        {
            if (!Hot(full[k - 1]))
            {
                k++;
                continue;
            }
            if (slot < 20 && s.Table[2 * slot] == word) // (slot 20 would read DS:AB36; menus have fewer words)
            {
                s.Table[2 * slot + 1] = full[k - 1];
                int from = k;
                k++;
                while (k <= n && !Hot(full[k - 1]))
                    k++;
                for (int i = from; i < k && w.Count < 256; i++)
                    w.Add(full[i - 1]);
                slot++;
            }
            else
                k++;
            word++;
        }
        if (w.Count > 1 && w[^1] == ' ')
            w.RemoveAt(w.Count - 1);
        w[0] = (byte)(w.Count - 1);
        return [.. w];
    }

    /// <summary>PoD <c>tpov_0108:0135</c>: the entries' first and last positions in the shown words.</summary>
    private void Parse()
    {
        Array.Clear(start);
        Array.Clear(end);
        int c = 1, n = Shown[0];
        for (int k = 1; k <= n; k++)
        {
            byte ch = Shown[k];
            if (Hot(ch))
            {
                if (start[c] == 0)
                    start[c] = (byte)k;
                else
                {
                    end[c] = (byte)(k - 2);
                    c++;
                    start[c] = (byte)k;
                }
            }
            else if (ch == '@')
                PerRow = c;
        }
        end[c] = (byte)n;
        Count = c;
    }

    /// <summary>Entry <paramref name="i"/>'s first and last positions in <see cref="Shown"/> (1-based).</summary>
    public (int First, int Last) Entry(int i) => (start[i], end[i]);

    /// <summary>PoD <c>tpov_0108:025a</c>(lit): the menu line, one glyph a character (root:49cf): the lit entry ink 0 on
    /// DS:AB38, a capital or digit ink DS:AB38, the rest ink DS:AB36; an '@' clears the rest of its row (root:1637) and
    /// goes on at the next row; the rest of the last row cleared when it ends left of column 0x28.</summary>
    private void Line(byte lit)
    {
        int col = 1, row = Row, pl = PromptText.Length;
        for (int k = 1; k <= Shown[0]; k++)
        {
            byte ch = Shown[k];
            int x = pl + col - 1;
            if (ch == '@')
            {
                Draws.Add(new PodDraw("clear", [(byte)x, (byte)row, 0x27, (byte)row]));
                row++;
                col = 1;
                continue;
            }
            if (start[lit] <= k && end[lit] >= k && s.Bright != 0)
                Draws.Add(new PodDraw("glyph", [(byte)x, (byte)row, 0, s.Bright, 1, ch, 1]));
            else if (Hot(ch))
                Draws.Add(new PodDraw("glyph", [(byte)x, (byte)row, s.Bright, 0, 1, ch, 1]));
            else
                Draws.Add(new PodDraw("glyph", [(byte)x, (byte)row, s.Words, 0, 1, ch, 1]));
            col++;
        }
        int last = pl + col - 1;
        if (last <= 0x27)
            Draws.Add(new PodDraw("clear", [(byte)last, (byte)row, 0x27, (byte)row]));
    }

    /// <summary>PoD <c>tpov_0108:0d0f</c>: the lit entry one left (from the first to the last).</summary>
    private void Left()
    {
        s.Lit = s.Lit == 1 ? (byte)Count : (byte)(s.Lit - 1);
        Line(s.Lit);
        Done = false;
    }

    /// <summary>PoD <c>tpov_0108:0d42</c>: the lit entry one right (from the last to the first).</summary>
    private void Right()
    {
        s.Lit = s.Lit == Count ? (byte)1 : (byte)(s.Lit + 1);
        Line(s.Lit);
        Done = false;
    }

    /// <summary>PoD <c>tpov_0108:0d75</c> (Up or Down alike): the lit entry to the other row, kept within the last
    /// entry (to row 2) or the first row's last entry (to row 1).</summary>
    private void OtherRow()
    {
        if (s.Lit <= PerRow)
        {
            s.Lit = (byte)(s.Lit + PerRow);
            if (s.Lit > Count)
                s.Lit = (byte)Count;
        }
        else
        {
            s.Lit = (byte)(s.Lit - PerRow);
            if (s.Lit > PerRow)
                s.Lit = (byte)PerRow;
        }
        Line(s.Lit);
        Done = false;
    }

    /// <summary>PoD <c>tpov_0108:0f5d</c>: the key with DS:AAE6 set, else the word of the first slot with the key as
    /// its hotkey, else 0xFF.</summary>
    private byte Lookup()
    {
        if (s.Extended)
            return key;
        for (int j = 0; j < 20; j++)
            if (s.Table[2 * j + 1] == key)
                return s.Table[2 * j];
        return 0xFF;
    }

    /// <summary>
    /// One key from ReadKey (root:6887): <paramref name="ascii"/>, and for 0 the extended key's <paramref name="scan"/>.
    /// Extended: the answer is the scan code (DS:AAE6 set), except that with two or more entries Left / Right move the
    /// lit entry and Up / Down (two rows) change row, and the menu reads on. Escape: 0x1B as an extended key. Return
    /// (mouse off, PoD <c>tpov_0108:043c</c>): the lit entry's hotkey (0x0D when it has none). Any other key,
    /// upper-cased (root:9e51): a hotkey of the table answers when a shown word starts with it (the lit entry follows
    /// to the last such word); with two or more entries '4' / '6' move the lit entry and '2' '8' 'H' 'P' (two rows)
    /// change row; with the keypad flag the digits 1–9 and '\' answer as extended keys (DS:5364: 1 End, 2 Down, 3 PgDn,
    /// 4 Left, 5 0x20, 6 Right, 7 Home, 8 Up, 9 PgUp; '\' 0x37), after the move above.
    /// </summary>
    public void Key(byte ascii, byte scan = 0)
    {
        if (Done)
            return;
        key = ascii;
        if (ascii == 0)
        {
            key = scan;
            s.Extended = true;
            Done = true;
            if (Count > 1)
            {
                if (key == 0x4B)
                    Left();
                else if (key == 0x4D)
                    Right();
                else if (key is 0x48 or 0x50 && TwoRows)
                    OtherRow();
            }
        }
        else
        {
            s.Extended = false;
            if (key == 0x1B)
            {
                s.Extended = true;
                Done = true;
            }
            else if (key == 0x0D)
            {
                // tpov_0108:043c (the mouse off): the lit entry's first character
                s.Extended = false;
                key = Shown[start[s.Lit]];
                if (key == 0)
                    key = 0x0D;
                Done = true;
            }
            else
                Other();
        }
        if (Done)
            Finish();
    }

    private void Other()
    {
        if (key is >= (byte)'a' and <= (byte)'z')
            key -= 0x20;
        if (Lookup() != 0xFF)
        {
            for (int k = 1; k <= Shown[0]; k++)
            {
                if (Shown[k] != key)
                    continue;
                Done = true;
                // the entry starting at k (the program searches without a bound; a hotkey always starts an entry)
                int i = 1;
                while (i < start.Length - 1 && start[i] != k)
                    i++;
                s.Lit = (byte)i;
                Line(s.Lit);
            }
        }
        if (!Done && Count > 1)
        {
            if (key == '4')
                Left();
            else if (key == '6')
                Right();
            else if (key is (byte)'2' or (byte)'8' or (byte)'H' or (byte)'P' && TwoRows)
                OtherRow();
        }
        if (keypad && key is >= (byte)'1' and <= (byte)'9' or (byte)'\\')
        {
            key = key == '\\' ? (byte)0x37 : DigitKeys[key - '1'];
            s.Extended = true;
            Done = true;
        }
    }

    /// <summary>DS:AAE8 / AAEA ran out: the answer DS:AAEC (DS:AAE6 as the keys left it).</summary>
    public void TimeOutAnswer()
    {
        if (Done)
            return;
        timedOut = true;
        Done = true;
        Finish();
    }

    private void Finish() => Answer = timedOut ? s.TimeOutAnswer : Lookup();
}

/// <summary>
/// PoD's yes / no question <c>tpov_0108:2254</c>(text, lit): DS:AAE5 = lit + 1, the table's words 0 and 1
/// (<c>tpov_0108:00cb</c>(1)), then the menu <c>tpov_0108:1009</c>(text, DS:2B64 "Yes No", no keypad) until it answers
/// 0 (Yes) or 1 (No); Escape and any other answer ask again. Confirmed under emulation (<c>PodMenuWidgetTests</c>).
/// </summary>
public sealed class PodYesNo
{
    private readonly PodMenuState s;
    private readonly byte[] text;
    private readonly byte[] words;

    public PodMenu Menu { get; private set; }
    public List<PodDraw> Draws { get; } = [];
    public byte? Answer { get; private set; }

    public PodYesNo(PodMenuState state, string text, byte lit, string words = "Yes No")
    {
        s = state;
        var t = Encoding.Latin1.GetBytes(text);
        this.text = t.Length > 40 ? t[..40] : t;
        this.words = Encoding.Latin1.GetBytes(words);
        s.Lit = (byte)(lit + 1);
        s.ShowFirst(1);
        Menu = new PodMenu(s, this.text, this.words, false, Draws);
    }

    public void Key(byte ascii, byte scan = 0)
    {
        if (Answer is not null)
            return;
        Menu.Key(ascii, scan);
        Next();
    }

    public void TimeOutAnswer()
    {
        if (Answer is not null)
            return;
        Menu.TimeOutAnswer();
        Next();
    }

    private void Next()
    {
        if (Menu.Answer is not byte a)
            return;
        if (a < 2)
            Answer = a;
        else
            Menu = new PodMenu(s, text, words, false, Draws);
    }
}

/// <summary>
/// The loaded picture's frames while PoD's menu <c>tpov_0108:1009</c> waits (its animate argument; PoD
/// <c>tpov_0108:1009</c> at :114b–:1211, docs/re/pod-start-menu.md 9.2): DS:AA15 set turns the flag off; with the flag
/// and a frame DS:AA34 above 0 that frame is drawn first (<c>tpov_0111:00a8</c>(3, 3, flag, frame), a "frame" draw)
/// and the flag drops when the last frame DS:AA33 is below 2. Each pass of the wait loop with the flag and DS:AA33 above
/// 0: once DS:AA16 + frame (tenths of a second: × 10 hundredths of GetTime) has passed since the last turn, the next
/// frame (past DS:AA33 back to the loop frame DS:AA32) is drawn, the turn time restarts, and a frame whose delay byte
/// is 99 stops the animation. Confirmed under emulation (<c>pod_menu_widgets_oracle.py</c> "frames", 100 cases).
/// </summary>
public sealed class PodMenuFrames
{
    private readonly byte[] delays;
    private readonly byte loop, last;
    private readonly List<PodDraw> sink;

    public byte Frame { get; private set; }
    public bool Active { get; private set; }

    public PodMenuFrames(byte[] delays, byte loop, byte last, byte frame, bool animate, bool aa15, List<PodDraw> sink)
    {
        this.delays = delays;
        this.loop = loop;
        this.last = last;
        this.sink = sink;
        Frame = frame;
        Active = animate && !aa15;
        if (Active && Frame > 0)
        {
            Draw();
            if (last < 2)
                Active = false;
        }
    }

    /// <summary>Whether this pass looks at the clock (the flag set and frames past 0).</summary>
    public bool Ticking => Active && last > 0;

    /// <summary>The current frame's time in GetTime hundredths.</summary>
    public int Delay => delays[Frame] * 10;

    /// <summary>The next frame drawn (the caller restarts its turn time).</summary>
    public void Step()
    {
        Frame++;
        if (Frame > last)
            Frame = loop;
        Draw();
        Active = delays[Frame] != 99;
    }

    private void Draw() => sink.Add(new PodDraw("frame", [3, 3, (byte)(Active ? 1 : 0), Frame]));
}
