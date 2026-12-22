using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// Death Knights of Krynn v1.10's picture rules (docs/re/dkk-view3d.md): which file holds a block, the view's backdrop
/// pictures, the area map's symbols and the overland marker. <c>tpov_NNNN:off</c> are the dkok110 project's.
/// </summary>
public static class DkkPictures
{
    /// <summary>The program's wall slots (DS:C078, 0..3; Champions' and the others' are 1..3).</summary>
    public const int WallSlots = 4;

    /// <summary>DS:43FA and DS:4404: the first and last symbol of the five tile blocks (<c>tpov_0184:01f5</c>).</summary>
    public static IReadOnlyList<int> SymbolBases { get; } = [0, 46, 116, 186, 256];
    public static IReadOnlyList<int> SymbolLimits { get; } = [255, 115, 185, 255, 300];

    /// <summary>The area map's squares (0x119 + wall bits) and arrows (0x129 + facing / 2), <c>tpov_00f7:0000</c>.</summary>
    public const int AreaMapSquares = 0x119, AreaMapArrows = 0x129;

    /// <summary>The overland: BIGPIC 0x70, drawn by the redraw <c>tpov_00ef:00a6</c>; its marker is 8X8D1 block 204.</summary>
    public const byte OverlandPicture = 0x70;
    public const int MarkerBlock = 204;

    /// <summary>The SKYGRND blocks: the ground and sky, and the night sky over its top half after hour 13.</summary>
    public const int SkyGround = 2, NightSky = 1, NightAfterHour = 13;

    /// <summary>True for Death Knights' memory.</summary>
    public static bool Applies(EclMemory m) => m.Profile.Name == Ecl.Profiles.EclProfiles.Dkk110Name;

    /// <summary>
    /// The digit of WALLDEF, BACK and (slot 0) 8X8D for wall set <paramref name="set"/>: by the set, not the disk byte
    /// (<c>tpov_00f7:0ec5</c>, <c>:0e4e</c>, <c>tpov_0184:002f</c>). Null for a set no file holds.
    /// </summary>
    public static int? WallFile(int set) => set switch
    {
        1 => 1,
        2 => 4,
        3 or 4 => 2,
        5 or 6 => 3,
        7 => 5,
        _ => null,
    };

    /// <summary>The PIC file for block <paramref name="id"/> (<c>tpov_00f2:00a4</c>): fixed for eleven blocks, else the disk byte.</summary>
    public static int PicDisk(int id, int disk) => id switch
    {
        0x3B or 0x3C or 0x4E => 4,
        0x05 or 0x18 or 0x4D or 0x60 => 5,
        0x10 or 0x11 or 0x13 or 0x4A or 0x50 => 6,
        0x53 => 7,
        _ => disk,
    };

    /// <summary>The SPRIT file for block <paramref name="id"/> (<c>tpov_00f2:00a4</c>): SPRIT4 for four blocks, else the disk byte.</summary>
    public static int SpriteDisk(int id, int disk) => id is 2 or 64 or 66 or 70 ? 4 : disk;

    /// <summary>The digit where the program takes the disk byte: 5 reads file 1 (BIGPIC <c>tpov_00f2:0712</c>, GEO, 8X8D in slots 1-4).</summary>
    public static int FileOfDisk(int disk) => disk == 5 ? 1 : disk;

    /// <summary>One backdrop picture, drawn unmasked at the view's top-left corner.</summary>
    public readonly record struct BackdropPicture(string File, int Block);

    /// <summary>
    /// The pictures the backdrop <c>tpov_00f7:0177</c> draws over its three fills: indoors (event bit 7) BACK of the last wall set
    /// loaded (<paramref name="backSet"/>, null before the first), else SKYGRND 2 and after hour 13 SKYGRND 1 over it.
    /// </summary>
    public static IReadOnlyList<BackdropPicture> Backdrop(int eventByte, int hour, int? backSet)
    {
        if ((eventByte & 0x80) != 0)
            return backSet is { } s && WallFile(s) is { } d ? [new($"BACK{d}", s)] : [];
        return hour > NightAfterHour ? [new("SKYGRND", SkyGround), new("SKYGRND", NightSky)] : [new("SKYGRND", SkyGround)];
    }

    /// <summary>The cell of the sky colour index (<c>tpov_00ef:00a6</c>): $4BFE outdoors, $4BFD on an event byte from 0x80.</summary>
    public static ushort SkyIndexCell(EclMemory m, int eventByte) => (ushort)(m.SkyCell + (eventByte < 0x80 ? 1 : 0));

    /// <summary>The area map <c>tpov_00f7:0000</c>: Pools of Darkness' window and symbols, both 0x19 higher.</summary>
    public static List<ViewSymbol> ComposeAreaMap(AreaMap map, int x, int y, int facing) =>
        [.. PodView3D.ComposeAreaMap(map, x, y, facing).Select(s => s with { Symbol = s.Symbol + AreaMapSquares - PodView3D.AreaMapSquares })];
}
