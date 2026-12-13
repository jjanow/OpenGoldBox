using GoldBox.Core.Explore;
using GoldBox.Data.Por;

namespace GoldBox.Data.Pod;

/// <summary>
/// PoD's 3D view tables (docs/re/pod-view3d.md section 2), read from the player's program: the piece table (PoR's
/// structure, found once in the expanded GAME.EXE image at DS:0D64), the piece drawer's symbol blocks (DS:3EA0 bases,
/// DS:3EA6 limits, PoD <c>tpov_017e:0157</c>) and the Pascal set the backdrop <c>tpov_012a:019d</c> tests global byte 0x39
/// against (32 bytes in <c>tpov_012a</c>'s code segment at <c>:0175</c>).
/// </summary>
public sealed record PodViewTables(ViewLayout Layout, PodSymbolBlocks Symbols, byte[] SkySet, IReadOnlyList<string>? ExploreCommands = null)
{
    /// <summary>Whether <paramref name="value"/> is in the backdrop's set (bit value % 8 of byte value / 8).</summary>
    public bool InSkySet(int value) => value is >= 0 and < 256 && (SkySet[value >> 3] >> (value & 7) & 1) != 0;

    /// <summary>The tables as <see cref="PorViewTables"/> (no sky colour list in PoD: its fills DS:A9EE–A9F1 stay 0).</summary>
    public PorViewTables ToPorTables() => new(Layout, [], ExploreCommands);
}

public static class PodView
{
    /// <summary>DS offset of the piece table (start, width, height bytes; column, row words), PoR's values.</summary>
    public const int PieceTable = 0x0D64;

    /// <summary>DS offsets of the symbol blocks' bases and limits (three words each).</summary>
    public const int SymbolBases = 0x3EA0, SymbolLimits = 0x3EA6;

    /// <summary>GAME.OVR offset of the backdrop's set: unit <c>tpov_012a</c> (file offset 0x3C671) + 0x175. v1.10's overlay only.</summary>
    public const int SkySetOverlay = 0x3C671 + 0x175;

    /// <summary>v1.10's GAME.OVR size (264,086 bytes): the set is read only from this overlay.</summary>
    public const int V110OverlaySize = 264_086;

    /// <summary>
    /// DS offset of the 3D area's command line, a Pascal string of seven words that the explore loop PoD
    /// PoD <c>tpov_0068:0214</c> pushes (<c>mov di,2F3A</c> at <c>tpov_0068:0259</c> and <c>:0544</c>; the walking mode's
    /// line is DS:2F63, pushed at <c>:03c0</c> / <c>:059d</c>).
    /// </summary>
    public const int ExploreCommandLine = 0x2F3A;

    /// <summary>The tables, or null when the piece table is missing or not at DS:0D64, or the overlay is another.</summary>
    public static PodViewTables? Tables(PodProgram program)
    {
        var p = program.Program;
        try
        {
            var (layout, at) = PorStartExe.FindLayout(p.Image);
            if (at - p.DataSegment != PieceTable)
                return null;
            var ds = p.Ds;
            int[] bases = [.. Enumerable.Range(0, 3).Select(i => (int)p.Word(SymbolBases + 2 * i))];
            int[] limits = [.. Enumerable.Range(0, 3).Select(i => (int)p.Word(SymbolLimits + 2 * i))];
            // block 0 starts at symbol 0 and the limits rise, each block's base above the previous limit
            if (bases[0] != 0 || limits[0] != 255 || !(limits[0] < bases[1] && bases[1] <= limits[1] && limits[1] < bases[2] && bases[2] <= limits[2]))
                return null;
            if (p.Overlay is not { Length: V110OverlaySize } ovr)
                return null;
            // the command line, when the overlay pushes it (mov di,2F3A) and it reads as capitalised words
            string? line = ovr.AsSpan().IndexOf(new byte[] { 0xBF, ExploreCommandLine & 0xFF, ExploreCommandLine >> 8 }) >= 0 ? p.PascalString(ExploreCommandLine, 60) : null;
            var words = line?.Split(' ');
            if (words is not null && (words.Length < 3 || words.Any(w => w.Length == 0 || !char.IsUpper(w[0]))))
                words = null;
            return new PodViewTables(layout, new PodSymbolBlocks(bases, limits), ovr.AsSpan(SkySetOverlay, 32).ToArray(), words);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

/// <summary>
/// PoD's view art (docs/re/pod-view3d.md section 3): the wall buffer and the three symbol blocks of the piece drawer,
/// and the backdrop pictures. <paramref name="block"/> gives a DAX block's unpacked bytes by file name and id (the
/// module's <c>GameModule.ArtData</c>, or the game folder through <see cref="FromGameDirectory"/>).
/// </summary>
public sealed class PodViewArt(Func<string, int, byte[]?> block)
{
    /// <summary>The three symbol blocks' pictures (DS:9DA8 + 4k): 0 = 8X8D1, 1 = 8X8D0, 2 = BORDERS.</summary>
    public PodStill?[] Blocks { get; } = new PodStill?[PodSymbolBlocks.Count];

    /// <summary>The wall records (DS:A9E6): 15 wall types of 156 symbols.</summary>
    public WallBuffer Walls { get; } = new();

    /// <summary>The wall set loaded (DS:A9F8), or null.</summary>
    public int? WallSet { get; private set; }

    /// <summary>The BACK1 picture (DS:C616), the SKYGRND picture (DS:C61A) and its block.</summary>
    public PodStill? Back { get; private set; }

    public PodStill? Sky { get; private set; }

    public int SkyBlock { get; private set; }

    public List<string> Diagnostics { get; } = [];

    /// <summary>The block files of a game folder (the unpacked v1.10 files).</summary>
    public static PodViewArt FromGameDirectory(string gameDir) => new((name, id) => PodArtFiles.Open(gameDir, name)?.Block(id));

    private static readonly SymbolSet NoRebase = new([1, 46, 116, 186, 256], 255);

    /// <summary>
    /// The wall-set loader PoD <c>tpov_012a:0fdc(set, slot)</c> with slot 0 (LOADFILES and the reload after a save pass 0):
    /// WALLDEF1 record <paramref name="set"/> (k = size / 780 blocks, k + slot ≤ 4, else the program stops) copied
    /// unchanged to the buffer at slot·780 (no rebasing: PoD's symbols are bytes of one 256-tile block); 8X8D1 block
    /// <paramref name="set"/> into symbol block 0 (PoD <c>tpov_017e:004b</c>, see-through 13, masked); BACK1 block
    /// <paramref name="set"/> (<c>:0f5f</c>, flags 0) as the indoor backdrop.
    /// </summary>
    public bool LoadWallSet(int set)
    {
        var record = block("WALLDEF1", set);
        if (record is null || record.Length == 0 || record.Length % WallBuffer.SlotSize != 0 || record.Length / WallBuffer.SlotSize > WallBuffer.Slots)
        {
            Diagnostics.Add($"WALLDEF1 {set}: missing or not 1..3 blocks of 780 bytes");
            return false;
        }
        Walls.Load(1, set, record, NoRebase);
        Blocks[0] = Still("8X8D1", set);
        Back = Still("BACK1", set);
        WallSet = set;
        return true;
    }

    /// <summary>The area map's symbols: 8X8D0 block 202 into symbol block 1 (PoD <c>tpov_0079:07ae</c>, at start-up).</summary>
    public void LoadAreaMapTiles() => Blocks[1] = Still("8X8D0", 202);

    /// <summary>
    /// BORDERS into symbol block 2: block = global byte 0x39, or 0 when it is 4 (PoD <c>tpov_0079:07b9</c>, <c>tpov_006e:27c0</c>,
    /// and the VM writer PoD <c>tpov_0055:0766</c> when $003A is written with a value below 5).
    /// </summary>
    public void LoadBorders(int globalByte39) => Blocks[2] = Still("BORDERS", globalByte39 == 4 ? 0 : globalByte39);

    /// <summary>SKYGRND block <paramref name="kind"/> (the backdrop's outdoor picture, DS:C61A).</summary>
    public void LoadSky(int kind)
    {
        Sky = Still("SKYGRND", kind);
        SkyBlock = kind;
    }

    /// <summary>The 8×8 tile of <paramref name="symbol"/> (64 bytes), or empty.</summary>
    public ReadOnlySpan<byte> Tile(PodSymbolBlocks symbols, int symbol)
    {
        if (symbols.Resolve(symbol) is not var (k, item) || Blocks[k] is not { } s || item < 0 || item >= s.Items.Count
            || s.Width != 8 || s.Height != 8)
            return [];
        return s.Items[item];
    }

    private PodStill? Still(string file, int id)
    {
        var b = block(file, id);
        var s = b is null ? null : PodStill.TryDecode(b);
        if (s is null)
            Diagnostics.Add($"{file} {id}: missing or not a VGA still");
        return s;
    }
}

/// <summary>
/// The 3D view drawn in VGA (docs/re/pod-view3d.md sections 3–5): Draw3DView PoD <c>tpov_012a:0737</c> with its backdrop
/// PoD <c>tpov_012a:019d</c>, or the area map <c>tpov_012a:0000</c>, into an <see cref="IndexedFrame"/> of screen indices,
/// and the DAC (<see cref="VgaPalette"/>) as the program leaves it: the wall tiles' colours (32..146 at the wall-set
/// load, PoD <c>root:3acd(D21E, first 0x20, count 0x73)</c>) and the backdrop's 144..175 at the end of the view.
/// </summary>
public sealed class PodViewScreen(PodViewArt art, PodViewTables tables)
{
    public PodViewArt Art { get; } = art;
    public PodViewTables Tables { get; } = tables;
    public PodBackdrop Backdrop { get; } = new();

    /// <summary>The colours on screen (the DAC).</summary>
    public VgaPalette Palette { get; } = VgaPalette.WithEga();

    /// <summary>The 3D screen's colours (DS:D21E): what the redraw puts back into the DAC after a picture.</summary>
    public VgaPalette ViewColours { get; } = VgaPalette.WithEga();

    /// <summary>
    /// DS:D91E: the 3D screen's colours are to go back into the DAC at the next redraw. Set by the wall-set loader
    /// (PoD <c>tpov_012a:10f1</c>) and after a picture (PoD <c>tpov_0040:0897</c> and the other PICTURE paths); read and cleared by
    /// the redraw PoD <c>tpov_010e:0069</c>.
    /// </summary>
    public bool ViewColoursDue { get; set; }

    /// <summary>The backdrop colours kept by the loads (DS:C61E SKYGRND's, DS:C91E BACK1's).</summary>
    private readonly VgaPalette _skyColours = new(), _backColours = new();

    /// <summary>The fill colours DS:A9EE, A9F0, A9F1 (0 in v1.10: only PoD <c>tpov_012a:0156</c> writes them, from the start-up's copy of themselves).</summary>
    public byte[] FillColours { get; } = new byte[3];

    /// <summary>
    /// A wall set loaded (<see cref="PodViewArt.LoadWallSet"/>, PoD <c>tpov_012a:0fdc</c>): BACK1's colours are kept (C91E),
    /// colours 32..146 as the loads left them (the tiles' 32..143, BACK1's 144..146) go to DS:D21E
    /// (PoD <c>root:3acd(D21E, 0x20, 0x73)</c>), DS:D91E := 1 and the backdrop's palette step is due (PoD <c>tpov_012a:0fa3</c>).
    /// </summary>
    public bool LoadWallSet(int set)
    {
        if (!Art.LoadWallSet(set))
            return false;
        var shadow = new VgaPalette();
        if (Art.Back is { } b)
        {
            _backColours.Load(b.Colours.First, b.Colours.Rgb6);
            shadow.Load(b.Colours.First, b.Colours.Rgb6);
        }
        if (Art.Blocks[0] is { } t)
            shadow.Load(t.Colours.First, t.Colours.Rgb6);
        ViewColours.CopyFrom(shadow, 0x20, 0x73);
        ViewColoursDue = true;
        Backdrop.BackBlock = set;
        Backdrop.PaletteDue = true;
        return true;
    }

    /// <summary>
    /// BORDERS loaded (<see cref="PodViewArt.LoadBorders"/>): its colours 16..31 go to DS:D21E and the DAC
    /// (PoD <c>tpov_0055:08a8</c> / <c>:08ba</c>, PoD <c>tpov_0079:07ca</c> / <c>:07dc</c>).
    /// </summary>
    public void LoadBorders(int globalByte39)
    {
        Art.LoadBorders(globalByte39);
        if (Art.Blocks[2] is { } b)
        {
            ViewColours.Load(b.Colours.First, b.Colours.Rgb6);
            Palette.Load(b.Colours.First, b.Colours.Rgb6);
        }
    }

    /// <summary>
    /// A picture shown over the 3D screen: its colours go to the DAC (DS:CC1E, PoD <c>tpov_0111:0276</c>: PIC 32..255, SPRIT
    /// 176..255 at PoD <c>tpov_0111:0262</c>) and DS:D91E := 1, so the next redraw puts the view's colours back.
    /// </summary>
    public void ShowPictureColours(int first, ReadOnlySpan<byte> rgb6)
    {
        Palette.Load(first, rgb6);
        ViewColoursDue = true;
    }

    /// <summary>
    /// The redraw PoD <c>tpov_010e:0000</c> in 3D (game mode DS:880C = 4): Draw3DView, then, when DS:D91E is set, colours
    /// 32..179 from DS:D21E into the DAC (PoD <c>tpov_010e:007d</c>, <c>root:3b54(D21E, 0x20, 0x94)</c>) and DS:D91E := 0.
    /// </summary>
    public void Redraw(IndexedFrame f, int x, int y, AreaMap map, int px, int py, int facing, bool areaMap,
        int eventByte, int globalByte7, int globalByte39, int globalByte3A)
    {
        Draw(f, x, y, map, px, py, facing, areaMap, eventByte, globalByte7, globalByte39, globalByte3A);
        if (ViewColoursDue)
        {
            Palette.CopyFrom(ViewColours, 0x20, 0x94);
            ViewColoursDue = false;
        }
    }

    /// <summary>
    /// Draw3DView (PoD <c>tpov_012a:0737</c>): the 88×88 view with its top-left pixel at (x, y), the 3D view
    /// (<paramref name="areaMap"/> false) or the area map. <paramref name="eventByte"/> is the party square's event byte
    /// (DS:A9F7); the global bytes are 7, 0x39 and 0x3A of the 1,024-byte global area (the backdrop's choice, meanings
    /// <c>[?]</c>). At its end the backdrop's colours 144..175 go to the DAC and DS:D21E when they changed.
    /// </summary>
    public void Draw(IndexedFrame f, int x, int y, AreaMap map, int px, int py, int facing, bool areaMap,
        int eventByte, int globalByte7, int globalByte39, int globalByte3A)
    {
        if (areaMap)
        {
            foreach (var s in PodView3D.ComposeAreaMap(map, px, py, facing))
                VgaDraw.Picture(f, x + 8 * s.Column, y + 8 * s.Row, 8, 8, Tile(s.Symbol));
            return;
        }
        DrawBackdrop(f, x, y, eventByte, globalByte7, globalByte39, globalByte3A);
        foreach (var s in PodView3D.Compose(map, px, py, facing, Tables.Layout, Art.Walls))
        {
            var t = Tile(s.Symbol);
            if (t.Length == 64)
                VgaDraw.Picture(f, x + 8 * s.Column, y + 8 * s.Row, 8, 8, t, IndexedFrame.MaskColour);
        }
        if (Backdrop.EndOfView() is { } back)
        {
            var kept = back ? _backColours : _skyColours;
            Palette.CopyFrom(kept, PodBackdrop.FirstColour, PodBackdrop.ColourCount);
            ViewColours.CopyFrom(kept, PodBackdrop.FirstColour, PodBackdrop.ColourCount);
        }
    }

    private ReadOnlySpan<byte> Tile(int symbol) => Art.Tile(Tables.Symbols, symbol) is { Length: 64 } t ? t : new byte[64];

    private void DrawBackdrop(IndexedFrame f, int x, int y, int eventByte, int g7, int g39, int g3A)
    {
        // the three fills, screen rows 16.. = view rows 0..
        foreach (var (cell, rows, top) in PodBackdrop.Fills)
            f.FillRect(x, y + top - 16, ViewRaster.ViewPixels, rows, FillColours[cell]);
        var d = Backdrop.Redraw(eventByte, Tables.InSkySet(g39), g7, g3A, Art.WallSet ?? 0);
        PodStill? pic;
        if (d.Sky)
        {
            if (d.Loaded || Art.Sky is null || Art.SkyBlock != d.Block)
            {
                Art.LoadSky(d.Block);
                if (Art.Sky is { } s)
                    _skyColours.Load(s.Colours.First, s.Colours.Rgb6);
            }
            pic = Art.Sky;
        }
        else
            pic = Art.Back;
        if (pic is { Items.Count: > 0 } p)
            VgaDraw.Picture(f, x, y, p.Width, p.Height, p.Items[0]);
    }
}

/// <summary>
/// PoD's view tables in the module: <c>rules/view.json</c> (<see cref="Module.ViewTablesDocument"/> with the PoD fields
/// <c>symbolBases</c>, <c>symbolLimits</c>, <c>skySet</c>; no sky colour list). Written by the program import, read back
/// by <see cref="Read"/>.
/// </summary>
public static class PodViewImport
{
    /// <summary>Writes <c>rules/view.json</c> through <paramref name="output"/> (relative path → full path); a note when the tables are not found.</summary>
    public static void Write(PodProgram program, Func<string, string> output, List<string> notes)
    {
        if (PodView.Tables(program) is not { } t)
        {
            notes.Add("GAME.EXE / GAME.OVR: the 3D view tables (DS:0D64, DS:3EA0, PoD tpov_012a:0175) not found: no rules/view.json");
            return;
        }
        var ds = program.Program.Ds;
        var d = Module.ViewTablesDocument.From(t.ToPorTables()) with
        {
            SymbolBases = [.. t.Symbols.Bases], SymbolLimits = [.. t.Symbols.Limits], SkySet = t.SkySet,
            FrameOuter = PodFrames.List(program, PodFrames.Outer), FrameViewBox = PodFrames.List(program, PodFrames.ViewBox),
            FrameWide = PodFrames.List(program, PodFrames.Wide),
            ColourCycles = ds.Slice(PodPictures.ColourCycleTable, 12 * PodPictures.ColourCycleEntries).ToArray(),
        };
        Module.ModuleJson.Write(output(Module.ViewTablesDocument.RelativePath), d);
    }

    /// <summary>The tables of a module's <c>rules/view.json</c>, or null when it is missing or has no PoD fields.</summary>
    public static PodViewTables? Read(Module.GameModule module)
    {
        if (module.Modules.File(Module.ViewTablesDocument.RelativePath) is not { } p
            || Module.ModuleJson.Read<Module.ViewTablesDocument>(p) is not { SymbolBases: { Length: 3 } b, SymbolLimits: { Length: 3 } l, SkySet: { Length: 32 } set } d)
            return null;
        return new PodViewTables(d.ToTables().Layout, new PodSymbolBlocks(b, l), set, d.ExploreCommands);
    }

    /// <summary>The frame layouts from a module's <c>rules/view.json</c>, or null without its PoD frame lists.</summary>
    public static IReadOnlyDictionary<string, PodFrame.Layout>? FrameLayouts(Module.GameModule module) =>
        Doc(module) is { FrameOuter: { } o, FrameViewBox: { } v, FrameWide: { } w } ? PodFrame.Layouts(o, v, w) : null;

    /// <summary>The colour-cycling ranges of picture <paramref name="pictureId"/> from a module (empty when it does not cycle).</summary>
    public static IReadOnlyList<VgaColourCycle> ColourCycles(Module.GameModule module, int pictureId) =>
        Doc(module) is { ColourCycles: { } c } && PodColourCycling.TableIndex(pictureId) is { } k && 12 * k + 12 <= c.Length
            ? PodColourCycling.Ranges(c.AsSpan(12 * k, 12))
            : [];

    private static Module.ViewTablesDocument? Doc(Module.GameModule module) =>
        module.Modules.File(Module.ViewTablesDocument.RelativePath) is { } p ? Module.ModuleJson.Read<Module.ViewTablesDocument>(p) : null;

    /// <summary>The view art read from a module's blocks (<see cref="Module.GameModule.ArtData"/>).</summary>
    public static PodViewArt Art(Module.GameModule module) => new(module.ArtData);
}

/// <summary>PoD's encounter-picture tables in the program (docs/re/pod-view3d.md section 7).</summary>
public static class PodPictures
{
    /// <summary>
    /// DS offset of the colour-cycling table: 15 entries of 12 bytes (four ranges of first, count, rate), copied to DS:AA09
    /// by PoD <c>tpov_0111:0000</c> (<c>add di,0CB0</c> at <c>tpov_0111:008e</c>).
    /// </summary>
    public const int ColourCycleTable = 0x0CB0;

    /// <summary>Entries in the table (picture ids 7, 0x80, 0x85, 0x88, 0x89, 0x8B, 0x8E, 0x95, 0xF0..0xF6).</summary>
    public const int ColourCycleEntries = 15;

    /// <summary>The ranges of picture <paramref name="pictureId"/>, empty when it does not cycle.</summary>
    public static IReadOnlyList<VgaColourCycle> ColourCycles(PodProgram program, int pictureId) =>
        PodColourCycling.TableIndex(pictureId) is { } k
            ? PodColourCycling.Ranges(program.Program.Ds.Slice(ColourCycleTable + 12 * k, 12))
            : [];
}

/// <summary>PoD's frame run lists in the program (docs/re/pod-view3d.md section 5).</summary>
public static class PodFrames
{
    /// <summary>DS offsets of the three run lists pushed by PoD <c>root:14e6</c> (0x0DAA), <c>root:153b</c> (0x0DC4), <c>root:159b</c> (0x0DE4).</summary>
    public const int Outer = 0x0DAA, ViewBox = 0x0DC4, Wide = 0x0DE4;

    /// <summary>The run list at DS <paramref name="at"/> up to and with its 0xFE, or null when none ends within 64 bytes.</summary>
    public static byte[]? List(PodProgram program, int at)
    {
        var ds = program.Program.Ds;
        int e = ds.Slice(at, 64).IndexOf((byte)0xFE);
        return e >= 0 && e % 6 == 0 ? ds.Slice(at, e + 1).ToArray() : null;
    }

    /// <summary>The layouts from the program's lists (<see cref="PodFrame.Layouts"/>), or null when a list has no 0xFE end within 64 bytes.</summary>
    public static IReadOnlyDictionary<string, PodFrame.Layout>? Layouts(PodProgram program)
    {
        var ds = program.Program.Ds.ToArray();
        byte[]? L(int at)
        {
            int e = Array.IndexOf(ds, (byte)0xFE, at, 64);
            return e >= 0 && (e - at) % 6 == 0 ? ds.AsSpan(at, e - at + 1).ToArray() : null;
        }
        byte[]? o = L(Outer), v = L(ViewBox), w = L(Wide);
        return o is null || v is null || w is null ? null : PodFrame.Layouts(o, v, w);
    }
}
