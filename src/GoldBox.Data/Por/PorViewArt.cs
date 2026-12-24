using GoldBox.Core.Explore;
using GoldBox.Data.Dax;
using GoldBox.Data.Games;

namespace GoldBox.Data.Por;

/// <summary>
/// The 3D view's art (docs/re/view3d.md) from the player's PoR DOS folder or a module: the program's view tables, the
/// 8×8 symbol blocks from the 8X8D files, the wall slots from WALLDEF, and the text font. Art source: DOS EGA, unless
/// <see cref="UseArt"/> picks another variant (the Amiga 8x8d tiles are the same drawings recoloured, in the same
/// order: docs/re/por-art-formats.md §3). Wall layouts (WALLDEF) and the font are always DOS.
/// </summary>
public sealed partial class PorViewArt
{
    /// <summary>Blocks of 8X8D1.DAX that hold the font, the area-map tiles and the common tiles (only in 8X8D1).</summary>
    public const int FontBlock = 201, AreaMapBlock = 202, CommonBlock = 203;

    private readonly IGameContent _dir;
    private readonly object _sync = new();

    /// <summary>The 8X8D blocks each symbol block holds (file, id), so a change of art can load them again.</summary>
    private readonly (string File, int Id)?[] _blockSource = new (string, int)?[SymbolSet.Blocks];

    /// <summary>The art the tiles come from (<see cref="UseArt"/>); DOS unless changed.</summary>
    public PorArtChoice Choice { get; private set; } = PorArtChoice.Dos;

    private Func<byte[], int>? _paletteBase;

    /// <summary>
    /// Where the palette of the variant's wall tiles starts in the screen palette while a variant draws them (the
    /// backdrop is then drawn with that variant's pens, <see cref="Module.Por.PorAmigaArt.BackdropPen"/>); null for DOS.
    /// </summary>
    public int? BackdropBase { get; private set; }

    public PorViewTables Program { get; }
    public SymbolSet Symbols { get; }
    public WallBuffer Walls { get; } = new();

    /// <summary>The program's wall-set cache DS:6AAE–6ABD the game save copies into $4AFA–$4AFF; as the start-up leaves it.</summary>
    public WallSetCache WallCache { get; } = new();
    public TextFont Font { get; }
    public ViewLayout Layout => Program.Layout;

    /// <summary>Requests the loader could not follow (see <see cref="LoadWallSet"/>).</summary>
    public List<string> Diagnostics { get; } = [];

    private PorViewArt(IGameContent dir, PorViewTables program, SymbolSet symbols, TextFont font)
    {
        _dir = dir;
        Program = program;
        Symbols = symbols;
        Font = font;
    }

    /// <summary>
    /// The view art at game start-up. The program's start-up (0xE600, 0xEA7B) loads the area-map tiles (8X8D block 202)
    /// into symbol block 4 and the common tiles (203) into block 0 through the tile-block loader 0x32270 (see
    /// <see cref="LoadWallSet"/>), from <c>8X8D&lt;DS:5376&gt;</c>, disk 1 at that point (only 8X8D1 holds 201–203).
    /// </summary>
    public static PorViewArt Load(IGameContent dir)
    {
        var exe = dir.ViewTables()
            ?? (dir.Game != Games.GameProfiles.Por
                ? throw new FileNotFoundException($"no 3D view tables in {dir.Origin} (a module imported before rules/view.json: import the game again)")
                : dir.Program() is null ? throw new FileNotFoundException($"START.EXE not in {dir.Origin}")
                : throw new FormatException("START.EXE: wall-piece table not found (not Pool of Radiance DOS?)"));
        if (dir.Game == Games.GameProfiles.Dkk)
            return LoadDkk(dir, exe);
        var common = Tiles(dir, "8X8D1", CommonBlock);
        var map = Tiles(dir, "8X8D1", AreaMapBlock);
        // A wall set's tile count fixes the size of each wall slot's symbol block (70 in PoR, Curse and SotSB); the
        // lowest wall-tile block id is a one-block wall set's: 8X8D block 1, on disk 1 in PoR, on disk 2 in Curse (its
        // 8X8D1 holds only 201–203; every Curse wall block is 70 tiles too, survey-cotab.md §2). SotSB has no block 1
        // (its set 1 is a two-block record, tiles 11 and 12): its lowest is block 6 on disk 2; every SotSB wall block is
        // 70 tiles, and the program's symbol bases DS:1A7C are PoR's 1, 46, 116, 186, 256 (sotsb-view3d.md §3).
        var firstWall = FirstWallTiles(dir) ?? Tiles(dir, "8X8D1", 1);
        var symbols = SymbolSet.FromCounts(common.Length / SymbolSet.TilePixels, firstWall.Length / SymbolSet.TilePixels);
        symbols.SetBlock(0, common);
        symbols.SetBlock(4, map);
        var fontFile = FontFile(dir.Game);
        var font = new TextFont(dir.ArtData(fontFile, FontBlock) ?? throw new FormatException($"{fontFile}.DAX has no font block 201 in {dir.Origin}"));
        var art = new PorViewArt(dir, exe, symbols, font);
        art._blockSource[0] = ("8X8D1", CommonBlock);
        art._blockSource[4] = ("8X8D1", AreaMapBlock);
        return art;
    }

    /// <summary>
    /// The DAX file of the 1-bit font block 201: <c>8X8D1</c> in PoR and Curse; SotSB's start-up opens <c>8X8D5</c> by
    /// name (START.EXE image 0x557A, survey-sotsb.md §1), the only block that file holds.
    /// </summary>
    public static string FontFile(Games.GameProfile game) => game == Games.GameProfiles.Sotsb ? "8X8D5" : "8X8D1";

    /// <summary>The tiles of the lowest-numbered one-picture 8X8D block below the start-up blocks 201–203 (any disk), or null.</summary>
    private static byte[]? FirstWallTiles(IGameContent dir)
    {
        for (int id = 1; id < FontBlock; id++)
            for (int d = 1; d <= 8; d++)
                if (dir.Picture($"8X8D{d}", id) is [var w])
                    return w.AsTiles();
        return null;
    }

    private static byte[] Tiles(IGameContent dir, string file, int id) =>
        (dir.Picture(file, id) is [var p] ? p : throw new FormatException($"{file}.DAX has no picture block {id} in {dir.Origin}")).AsTiles();

    /// <summary>
    /// The tiles of an 8X8D block in the chosen art: DOS as stored; another variant's tiles (Amiga) with index 0, the
    /// Amiga's see-through colour (it stands where DOS has <see cref="IndexedFrame.MaskColour"/> 13 on every tile of
    /// the 23 wall sets and the common block), turned into 13, and every other index i into
    /// <paramref name="paletteBase"/>(palette) + i, so the frame keeps one byte per pixel. The Amiga holds one more
    /// (blank) tile in blocks 202 and 203 than DOS; only DOS's count is taken (the others match tile for tile).
    /// A variant tile set smaller than DOS's falls back to DOS.
    /// </summary>
    public static byte[] Tiles(IGameContent dir, string file, int id, PorArtChoice choice, Func<byte[], int>? paletteBase)
    {
        var dos = Tiles(dir, file, id);
        if (paletteBase is not null && dir.Art(file, id, choice) is { OwnRgb: { } own })
            return PorArtImage.OnScreen(dos, paletteBase(own));
        if (choice == PorArtChoice.Dos || paletteBase is null
            || dir.Art(file, id, choice) is not { Variant: not "dos", Frames: [var p] } img
            || p.Width != 8 || p.Height != 8 || p.Items.Count * SymbolSet.TilePixels < dos.Length)
            return dos;
        int b = paletteBase(img.PaletteRgb);
        // Laid out as DOS's (Curse's Amiga walls): 13 is the see-through colour there too.
        byte clear = img.DosLayout ? IndexedFrame.MaskColour : (byte)0;
        var o = new byte[dos.Length];
        for (int i = 0; i < o.Length; i++)
        {
            byte v = p.Items[i / SymbolSet.TilePixels][i % SymbolSet.TilePixels];
            o[i] = v == clear ? IndexedFrame.MaskColour : (byte)(b + v);
        }
        return o;
    }

    /// <summary>
    /// A one-frame picture of the view (Curse's SKY) in the chosen art: a variant's laid out as DOS's (Curse's Amiga
    /// art) with the screen-palette index its colour 0 lands on, else DOS's with 0; null when the content lacks it.
    /// </summary>
    public (DaxPicture P, int Base)? ViewPicture(string file, int id)
    {
        lock (_sync)
        {
            if (Choice != PorArtChoice.Dos && _paletteBase is { } pb
                && _dir.Art(file, id, Choice) is { Variant: not "dos", DosLayout: true, Frames: [var p] } img)
                return (p, pb(img.PaletteRgb));
        }
        return _dir.Picture(file, id) is [var d, ..] ? (d, 0) : null;
    }

    /// <summary>
    /// Draws the symbols from <paramref name="choice"/>'s art from now on (and loads the blocks held now again).
    /// <paramref name="paletteBase"/> gives the screen-palette index where a 16-colour palette (RGB triplets) starts.
    /// </summary>
    public void UseArt(PorArtChoice choice, Func<byte[], int>? paletteBase)
    {
        lock (_sync)
        {
            Choice = choice;
            _paletteBase = paletteBase;
            BackdropBase = choice != PorArtChoice.Dos && paletteBase is not null
                && _dir.Art("8X8D1", CommonBlock, choice) is { Variant: Module.Por.PorAmigaArt.Variant, DosLayout: false } img
                ? paletteBase(img.PaletteRgb)
                : null;
            for (int b = 0; b < SymbolSet.Blocks; b++)
                if (_blockSource[b] is var (file, id))
                    Symbols.SetBlock(b, Tiles(_dir, file, id, Choice, _paletteBase));
            // The layout goes with the tiles (CoK's Amiga set 17).
            for (int s = 1; s <= WallBuffer.Slots; s++)
                if (_wallSource[s] is var (disk, set, first, block) && _dir.WallLayout(disk, set, LayoutChoice) is { } record)
                    Walls.Replace(s, first, block, record, Symbols);
        }
    }

    /// <summary>
    /// LoadWallSet for <c>WALLDEF&lt;disk&gt;.DAX</c> record <paramref name="set"/> into <paramref name="slot"/>, with its
    /// tiles: a one-block record id i uses 8X8D block i; a k-block record uses 8X8D blocks i·10+1 … i·10+k, id 0
    /// counted as 10 (geo-format.md "WALLDEF / 8X8D"). Null (LOADPIECES 255) only marks the slot empty in
    /// <see cref="WallCache"/>: its walls and tiles stay, as the program's. Each tile block goes in through
    /// 0x32270 (block, symbol block; view3d.md "The tile-block loader 0x32270"): symbol blocks 0–4 only (the WALLDEF
    /// size check keeps a wall set within slots 1–3, so the guard never refuses one), the block read from
    /// <c>8X8D&lt;disk&gt;</c>, and a missing block a fatal error (here <see cref="FormatException"/>).
    /// </summary>
    public void LoadWallSet(int disk, int slot, int? set)
    {
        lock (_sync)
            LoadWallSetLocked(disk, slot, set);
    }

    /// <summary>The choice the wall layouts follow: the tiles', which stay DOS's without a palette (<see cref="Tiles(IGameContent, string, int, PorArtChoice, Func{byte[], int}?)"/>).</summary>
    private PorArtChoice LayoutChoice => _paletteBase is null ? PorArtChoice.Dos : Choice;

    /// <summary>The WALLDEF record each wall slot (1..3) holds a block of: its disk, id, first slot and block.</summary>
    private readonly (int Disk, int Id, int First, int Block)?[] _wallSource = new (int, int, int, int)?[WallBuffer.Slots + 1];

    private void LoadWallSetLocked(int disk, int slot, int? set)
    {
        if (_dir.Game == Games.GameProfiles.Dkk)
        {
            LoadWallSetDkk(disk, slot, set);
            return;
        }
        if (set is not { } id)
        {
            // LOADPIECES 255 (handler 0x19BA): only the cache words become 0xFFFF; the slot's wall bytes and tiles stay
            // as they are (s68: the engine had zeroed them; no shipped map draws a wall type of an emptied slot).
            WallCache.Emptied(slot);
            return;
        }
        if (_dir.WallLayout(disk, id, LayoutChoice) is not { } record)
        {
            // Gateway's overland (tpov_0123:133f with $4BE6 = 0): the tile block alone; no WALLDEF names it.
            if (_dir.Game == Games.GameProfiles.Gtsf && _dir.Picture($"8X8D{disk}", id) is not null)
            {
                WallCache.Loaded(slot, id, 1);
                _blockSource[slot] = ($"8X8D{disk}", id);
                _wallSource[slot] = null;
                Symbols.SetBlock(slot, Tiles(_dir, $"8X8D{disk}", id, Choice, _paletteBase));
                return;
            }
            // The program stops with a fatal error here, so in play the request never names a missing block: the
            // area expects the two-flag rule that skips slot 2 after a two-block set (Valjevo's LOADPIECES 24, 25, 1:
            // $49E7/$49E8 set by the castle entry's vector 4, ECL5 6 $9C5A/$9C60; view3d.md). Entered with fresh memory
            // at another castle script the flags are clear; the slot keeps what it holds.
            Diagnostics.Add($"WALLDEF{disk}.DAX has no block {id} for slot {slot}: slot left as it was");
            return;
        }
        // Gateway's 32-colour wall blocks hold 210 tiles (tpov_0123:133f tests the count, 0xD2).
        bool wide = _dir.Picture($"8X8D{disk}", record.Length == WallBuffer.SlotSize ? id : (id == 0 ? 10 : id) * 10 + 1) is [{ Items.Count: >= SymbolSet.WideTiles }];
        int blocks = Walls.Load(slot, id, record, Symbols, wide);
        WallCache.Loaded(slot, id, blocks);
        for (int f = 1; f <= blocks; f++)
        {
            int tileId = blocks == 1 ? id : (id == 0 ? 10 : id) * 10 + f;
            _blockSource[slot + f - 1] = ($"8X8D{disk}", tileId);
            _wallSource[slot + f - 1] = (disk, id, slot, f - 1);
            Symbols.SetBlock(slot + f - 1, Tiles(_dir, $"8X8D{disk}", tileId, Choice, _paletteBase));
        }
    }
}
