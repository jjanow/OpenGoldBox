namespace GoldBox.Core.Game;

/// <summary>
/// PoD's game start-up <c>tpov_0079:01d1</c> (docs/re/pod-start-menu.md section 10) as the DS writes it makes, in its
/// order, on a 64 KB data segment and the 1,024-byte global area; its far calls (pictures, palettes, the keyboard,
/// the mouse, the record lists, the font, the symbol blocks, the ITEMS read, the loaders) go to <c>call</c> with the
/// routine's name (its AX back), so the host does them (and may change DS, as the mouse driver's set-up does). GetMem's far pointers
/// come from <c>getMem</c>. Confirmed under emulation (<c>tools/scripts/pod_startup_routine_oracle.py</c>, <c>PodStartUpTests</c>).
/// Start values worth knowing for the Client: the global area zeroed with difficulty 0x26 = 3, 0x21 = 1, 0x38 = 10,
/// game speed 0x11 = 4, party size 0x1F = 0; the menu colours 10 / 13 / 15 (DS:AB36..38), DS:AAE3 = DS:AAE5 = 1, the
/// mode DS:880C = 4, the position DS:A9F3..A9F5 = 7, 13, 0; and NumLock set in the BIOS flags (0040:0017 | 0x20), so
/// the keypad sends digits, which the menus turn into directions (<see cref="PodMenu"/>).
/// </summary>
public static class PodStartUp
{
    /// <summary>The BIOS keyboard flags bit the start-up sets (0040:0017, NumLock).</summary>
    public const byte NumLock = 0x20;

    public static void Run(byte[] ds, byte[] global, Func<string, int> call, Func<int, uint> getMem)
    {
        void B(int at, byte v) => ds[at] = v;
        void W(int at, int v)
        {
            ds[at] = (byte)v;
            ds[at + 1] = (byte)(v >> 8);
        }
        void Zero(int at, int n) => Array.Clear(ds, at, n);
        void Ptr(int at, uint p)
        {
            W(at, (int)(p & 0xFFFF));
            W(at + 2, (int)(p >> 16));
        }

        // the palette tables: DS:09D6 (16 × 3) into DS:D51E, DS:D81E + i = i
        for (int i = 0; ; i++)
        {
            B(0x8226, (byte)i);
            for (int j = 0; ; j++)
            {
                B(0x8227, (byte)j);
                ds[0xD51E + 3 * i + j] = ds[0x09D6 + 3 * i + j];
                if (j == 2)
                    break;
            }
            ds[0xD81E + i] = (byte)i;
            if (i == 15)
                break;
        }
        call("root:3acd"); // (DS:CF1E, 16, 0)
        call("root:3acd"); // (DS:D21E, 16, 0)
        call("root:3b54"); // (DS:D51E, 16, 0)
        call("bios:0417|20"); // NumLock on
        call("root:986e");
        if (ds[0xC5C4] != 0)
        {
            B(0xC5C3, 1);
            B(0xC5C6, 0);
            call("root:6dd0"); // the mouse's set-up (may clear DS:C5C4)
            if (ds[0xC5C4] != 0)
            {
                B(0xC5C2, 1);
                W(0xC5CF, 0x7D0E);
                W(0xC5D1, 0x09E7); // DS
                call("root:6ed7");
                call("root:6e99");
                call("root:6e42"); // the range into DS:8254 / 8256 / 8258
                B(0xC5C2, (short)(ds[0x8256] | ds[0x8257] << 8) < 0x141 ? (byte)1 : (byte)0);
                call("root:6e00");
            }
            W(0xC5C7, 0xA0);
            W(0xC5C9, 100);
            call("root:6e99");
            W(0xC5CB, 0);
            W(0xC5CD, 0);
        }
        if (ds[0xC60C] != 0)
        {
            W(0xC60D, 0xA0);
            W(0xC60F, 100);
        }
        Ptr(0x87F8, getMem(0x400));
        Ptr(0x87FC, getMem(0x1E00));
        Ptr(0x9D86, getMem(0x588));
        Ptr(0xA9E6, getMem(0x924));
        Ptr(0xA9EA, getMem(0x400));
        call("root:35d4"); // (8, 1, 1, 0, DS:9DB4)
        call("root:35d4"); // DS:9DB8
        call("root:35d4"); // DS:9DBC
        W(0xC5A1, 0);
        W(0xC5A3, 0);
        call("root:35d4"); // (0xA8, 0x15, 1, 0, DS:8836)
        call("root:35d4"); // (0x18, 3, 1, 0, DS:883A)
        Zero(0x884E, 0xA8);
        Zero(0x884E, 0xA8);
        Zero(0x88F6, 0x150);
        Array.Fill(ds, (byte)0xFF, 0x8A46, 0x150);
        Zero(0x8B96, 0x150);
        if (ds[0x8834] == 0)
        {
            // EGA: the row starts DS:8F86 + 2·y = 40·y
            W(0x82DB, 0);
            for (int y = 0; ; y++)
            {
                B(0x8226, (byte)y);
                W(0x8F86 + 2 * y, ds[0x82DB] | ds[0x82DC] << 8);
                W(0x82DB, (ds[0x82DB] | ds[0x82DC] << 8) + 0x28);
                if (y == 199)
                    break;
            }
        }
        else if (ds[0x8834] == 1)
        {
            // the interleaved rows DS:9116 + 2·y: four banks 0xB800 / BA00 / BC00 / BE00, 10 bytes a group
            B(0x8226, 0);
            W(0x82DB, 0);
            while (ds[0x8226] <= 199)
            {
                int x = ds[0x82DB] | ds[0x82DC] << 8;
                foreach (int bank in new[] { 0xB800, 0xBA00, 0xBC00, 0xBE00 })
                {
                    W(0x9116 + 2 * ds[0x8226], x + bank);
                    B(0x8226, (byte)(ds[0x8226] + 1));
                }
                W(0x82DB, x + 10);
            }
        }
        Zero(0x9DA8, 0xC);
        Zero(0x9DC0, 4);
        W(0x92C2, 0);
        W(0x92C4, 0);
        W(0x92C6, 0);
        W(0x92C8, 0);
        Ptr(0x92C2, getMem(13000));
        Ptr(0x92C6, getMem(0x1800));
        Zero(0xC616, 8);
        B(0xC614, 0);
        B(0xC615, 0);
        Array.Clear(global, 0, 0x400);
        global[0x26] = 3;
        global[0x21] = 1;
        global[0x15] = 0;
        global[0x38] = 10;
        call("zero:87fc"); // the 0x1E00-byte block DS:87FC points to, zeroed
        Zero(0x9DC4, 0x130);
        Zero(0xAA81, 0x42);
        Zero(0xAA35, 0x28);
        Zero(0xAA5D, 0x24);
        Zero(0xAA16, 0x1F);
        W(0xAAD7, 0);
        W(0xAAD9, 0);
        W(0xA7CA, 0);
        W(0xA7CC, 0);
        Zero(0xA9F3, 5);
        B(0xA9F3, 7);
        B(0xA9F4, 0xD);
        B(0xA9F5, 0);
        Zero(0xA9F8, 4);
        B(0xAB37, 0xD);
        B(0xAB36, 0xA);
        B(0xAB38, 0xF);
        B(0x8810, 1);
        B(0x8815, 1);
        B(0x8811, 0);
        W(0x8812, 0);
        foreach (int at in new[] { 0x9CF2, 0x9CF4, 0x9CEE, 0x9CF0, 0x9CEA, 0x9CEC, 0x9CE6, 0x9CE8 })
            W(at, 0);
        W(0x880A, 0x8000);
        global[0x11] = 4;
        B(0x880E, 0);
        B(0xA9F2, 0);
        W(0xFB7A, 1);
        global[0x1F] = 0;
        W(0xAAE3, 1);
        foreach (var (at, v) in Bytes)
            B(at, v);
        foreach (int at in new[] { 0xA9FC, 0xA9FE, 0xAA00, 0xAA02, 0xAA04, 0xAA06 })
            W(at, 0);
        foreach (var (at, v) in Bytes2)
            B(at, v);
        call("root:496c"); // the font
        call("root:5754");
        call("tpov_017e:004b"); // (0xCA, 1): the area map's symbols
        call("tpov_017e:004b"); // (0, 2)
        call("root:3acd"); // (DS:D21E, 16, 16)
        call("root:3b54"); // (DS:D51E, 16, 16)
        call("root:1f82"); // (CS:01C4, 13, 1, 1, DS:C5A1)
        B(0x8228, (byte)call("root:5f66")); // CS:01CB, DS:3E0A → DS:825A; its answer (AL) into DS:8228
        call("root:9a37");
        call("root:9b22"); // ITEMS: 0x810 bytes into DS:94D6 (count DS:9D83)
        call("root:9ab8");
        Zero(0xD92A, 0x21F6);
        B(0xC613, 0);
        B(0xC612, 0);
        call("tpov_00bb:6dfb");
        call("tpov_007c:32f6");
        Ptr(0x9CFF, getMem(0x10DE));
        call("tpov_0079:0024");
        Ptr(0xFB62, getMem(0x2328));
        call("tpov_0079:0121");
    }

    private static readonly (int, byte)[] Bytes =
    [
        (0xAE7D, 0), (0xC581, 0), (0xC582, 0), (0xC583, 0), (0xC584, 0), (0x8814, 0), (0x92A6, 1), (0xC586, 0),
        (0x94D4, 0), (0xAAC3, 0), (0xAACC, 0), (0xAAD5, 0xFF), (0xAAD6, 0xFF), (0x94D5, 0), (0xB013, 0xE8),
        (0xB012, 0xDB), (0xC58C, 0), (0xAADE, 0), (0xAEF0, 1), (0xAADB, 0xFF), (0xAE87, 0), (0xAAE5, 1),
        (0x880C, 4), (0x880D, 0), (0xAE80, 0), (0x880F, 0),
    ];

    private static readonly (int, byte)[] Bytes2 =
    [
        (0xC590, 0), (0xAEE9, 0), (0xAEE7, 0), (0xC591, 0), (0xC5C5, 0), (0xAE86, 0), (0x9CFE, 0), (0x92AA, 1),
        (0x92BF, 0), (0x92C0, 0), (0x92C1, 0), (0x92CA, 0xFF), (0xAE64, 0), (0xAA08, 0), (0xD924, 0), (0xC58A, 0),
    ];
}
