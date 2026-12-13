using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness's icon editor, PoD <c>tpov_0075:3d36</c> (Create's step after the name; docs/re/pod-start-menu.md
/// section 3), with its menu switch PoD <c>tpov_0075:39a6</c> and the recolour PoD <c>tpov_0075:3b04</c>. Curse's
/// <see cref="IconEditor"/> on PoD's record (head 0x19A, weapon 0x19B, size 0x19D, colours 0x19E..0x1A3) with PoD's
/// menus (the lines DS:3191 + 0x2E·state, read by the horizontal menu PoD <c>tpov_0108 @1009</c>, which answers the
/// word's position):
/// <list type="bullet">
/// <item>Main (1): Parts → 2, 1st-color → 3 on the low nibbles, 2nd-color → 3 on the high nibbles, Size → 4, Exit ends.</item>
/// <item>Parts (2): Head, Weapon → Step on that part; Exit → Main.</item>
/// <item>Colours (3): eight words, Weapon 0x1A3, Body 0x19E, Hair and Face both 0x1A1, Shield 0x1A2, Arm 0x19F, Leg
/// 0x1A0 → Step; Exit → Main.</item>
/// <item>Size (4): Small 1, Large 2 (and stay), Keep keeps the size, Exit puts the kept one back; both → Main.</item>
/// <item>Step (5): Next, Prev (head 0..13, weapon 0..31 wrapping; a colour nibble mod 16), Keep keeps (the head or
/// weapon read back from DS:9CEE, the record edited; all six colour bytes), Exit puts the kept value(s) back; both →
/// the menu before.</item>
/// </list>
/// A key the menu marks extended (DS:AAE6) is ignored, Escape included (PoD <c>tpov_0075:3ea0</c>). Exit from the
/// main menu writes the kept head, weapon, size and colours into the record (what was not kept is dropped), then the
/// question DS:1D4E (default Yes); any other answer starts again from the record (<see cref="Restart"/>).
/// Confirmed by <c>tools/scripts/pod_icon_oracle.py</c> (<c>PodIconEditorTests</c>).
/// </summary>
public sealed class PodIconEditor
{
    public enum Menu { Main = 1, Parts = 2, Colours = 3, Size = 4, Step = 5 }

    public const int Head = 0x19A, Weapon = 0x19B, Slot = 0x19C, Size = 0x19D, Colours = 0x19E;
    public const int HeadCount = 14, WeaponCount = 32;

    /// <summary>DS:3191 + 0x2E·state: the menu lines.</summary>
    public const int MenuLines = 0x3191, MenuLineSize = 0x2E;

    /// <summary>DS:09B7 + state: the window kind PoD <c>tpov_0108 @00cb</c> gets on each menu switch.</summary>
    public const int WindowKinds = 0x09B7;

    /// <summary>DS:1D4E: the closing question.</summary>
    public const int OkQuestion = 0x1D4E;

    /// <summary>The colour word's record byte (0x19D + this): Weapon, Body, Hair, Face, Shield, Arm, Leg.</summary>
    private static readonly byte[] ColourByte = [6, 1, 4, 4, 5, 2, 3];

    private readonly EclCharacter _c;
    private byte _head, _weapon, _size;
    private readonly byte[] _colours = new byte[6];

    /// <summary>The menu shown ([bp-7]).</summary>
    public Menu State { get; private set; }

    /// <summary>The menu Step returns to ([bp-0x13]).</summary>
    public Menu Before { get; private set; }

    /// <summary>The part stepped ([bp-0x14]: 0 head, 1 weapon; the Parts answer as given).</summary>
    public int Part { get; private set; }

    /// <summary>The colour byte stepped, 1..6 ([bp-0xF]).</summary>
    public int ColourIndex { get; private set; }

    /// <summary>The high nibbles (2nd-color, [bp-0x10] = 1).</summary>
    public bool HighNibble { get; private set; }

    /// <summary>Main's Exit was taken ([bp-0x15]).</summary>
    public bool Done { get; private set; }

    /// <summary>The icon rebuilt (PoD <c>tpov_006e @07ff</c>(0)), in the program's order with <see cref="Switched"/>.</summary>
    public event Action? Built;

    /// <summary>Each menu switch (PoD <c>tpov_0075:39a6</c>): the new state, for the host's window.</summary>
    public event Action<Menu>? Switched;

    public PodIconEditor(EclCharacter c)
    {
        _c = c;
        Restart();
    }

    /// <summary>The kept values read from the record (PoD <c>tpov_0075:3d72</c>–<c>:3df1</c>), the main menu.</summary>
    public void Restart()
    {
        _c.Record.AsSpan(Colours, 6).CopyTo(_colours);
        _head = _c[Head];
        _weapon = _c[Weapon];
        _size = _c[Size];
        Done = false;
        HighNibble = false;
        Built?.Invoke();
        Switch(Menu.Main);
        Built?.Invoke(); // the copy into slot 12 (PoD tpov_0075:3db6)
    }

    private void Switch(Menu m)
    {
        State = m;
        Switched?.Invoke(m);
    }

    /// <summary>
    /// The words the menu shows and answers, as indexes into the state's line (DS:AB0E as PoD <c>tpov_0108 @00cb</c>
    /// and <c>tpov_0075:39a6</c> leave it): 0..DS:09B7[state] (main 0..4, Parts 0..2, Step 0..3); the colours drop
    /// Face (word 3) for the 1st colour and Hair (word 2) for the 2nd; the size drops the size it has (Large at size
    /// 2, Small otherwise). The menu answers the word's index (DOSBox-X s176: "WEAPON BODY HAIR SHIELD ARM LEG EXIT",
    /// "SMALL KEEP EXIT" at size 2).
    /// </summary>
    public IReadOnlyList<int> Words => State switch
    {
        Menu.Colours => HighNibble ? [0, 1, 3, 4, 5, 6, 7] : [0, 1, 2, 4, 5, 6, 7],
        Menu.Size => _c[Size] == 2 ? [0, 2, 3] : [1, 2, 3],
        Menu.Main => [0, 1, 2, 3, 4],
        Menu.Parts => [0, 1, 2],
        _ => [0, 1, 2, 3],
    };

    /// <summary>One answer of the menu (the word's position); returns <see cref="Done"/>.</summary>
    public bool Key(int answer, bool extended)
    {
        if (extended)
            return Done;
        var r = _c.Record;
        switch (State)
        {
            case Menu.Main:
                Before = Menu.Main;
                switch (answer)
                {
                    case 0: Switch(Menu.Parts); break;
                    case 1: HighNibble = false; Switch(Menu.Colours); break;
                    case 2: HighNibble = true; Switch(Menu.Colours); break;
                    case 3: Switch(Menu.Size); break;
                    case 4: Done = true; break;
                }
                break;
            case Menu.Parts:
                Before = Menu.Parts;
                if (answer == 2)
                    Switch(Menu.Main);
                else
                {
                    Part = answer;
                    Switch(Menu.Step);
                }
                break;
            case Menu.Colours:
                Before = Menu.Colours;
                State = Menu.Step;
                if (answer is >= 0 and <= 6)
                    ColourIndex = ColourByte[answer];
                else if (answer == 7)
                {
                    ColourIndex = 1;
                    State = Menu.Main;
                }
                Switch(State);
                break;
            case Menu.Size:
                switch (answer)
                {
                    case 0: r[Size] = 1; Built?.Invoke(); Switch(Menu.Size); break;
                    case 1: r[Size] = 2; Built?.Invoke(); Switch(Menu.Size); break;
                    case 2: _size = r[Size]; Switch(Menu.Main); break;
                    case 3: r[Size] = _size; Switch(Menu.Main); break;
                }
                Built?.Invoke();
                break;
            case Menu.Step when Before == Menu.Parts:
                if (Part is 0 or 1)
                {
                    int at = Part == 0 ? Head : Weapon, top = Part == 0 ? HeadCount - 1 : WeaponCount - 1;
                    switch (answer)
                    {
                        case 0: r[at] = (byte)(r[at] < top ? r[at] + 1 : 0); break;
                        case 1: r[at] = (byte)(r[at] > 0 ? r[at] - 1 : top); break;
                        case 2:
                            if (Part == 0) _head = r[at]; else _weapon = r[at];
                            Switch(Before);
                            break;
                        case 3:
                            r[at] = Part == 0 ? _head : _weapon;
                            Switch(Before);
                            break;
                    }
                    Built?.Invoke();
                }
                break;
            case Menu.Step when Before == Menu.Colours:
                {
                    int at = Size + ColourIndex;
                    int lo = r[at] & 0xF, hi = r[at] >> 4;
                    switch (answer)
                    {
                        case 0:
                            if (HighNibble) hi = (hi + 1) % 16; else lo = (lo + 1) % 16;
                            r[at] = (byte)(lo + (hi << 4));
                            break;
                        case 1:
                            if (HighNibble) hi = (hi - 1) & 0xF; else lo = (lo - 1) & 0xF;
                            r[at] = (byte)(lo + (hi << 4));
                            break;
                        case 2:
                            r.AsSpan(Colours, 6).CopyTo(_colours);
                            Switch(Before);
                            break;
                        case 3:
                            _colours.CopyTo(r, Colours);
                            Switch(Before);
                            break;
                    }
                }
                break;
        }
        if (Done)
        {
            r[Head] = _head;
            r[Weapon] = _weapon;
            r[Size] = _size;
            _colours.CopyTo(r, Colours);
        }
        return Done;
    }

    /// <summary>
    /// The recolour of PoD <c>tpov_0075:3b04</c> (flag set): a 16-entry map, identity but for each of the six colour
    /// bytes i (1..6): map[DS:6DDD[i]] := the low nibble, map[DS:6DDD[i] + 8] := the high nibble.
    /// </summary>
    public static byte[] ColourMap(byte[] record, ReadOnlySpan<byte> ds)
    {
        var map = new byte[16];
        for (int k = 0; k < 16; k++)
            map[k] = (byte)k;
        for (int i = 1; i <= 6; i++)
        {
            int c = ds[0x6DDD + i];
            byte v = record[Size + i];
            map[c] = (byte)(v & 0xF);
            map[c + 8] = (byte)(v >> 4);
        }
        return map;
    }
}
