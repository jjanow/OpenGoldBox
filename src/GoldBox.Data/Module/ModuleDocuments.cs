using System.Text.Json.Nodes;

namespace GoldBox.Data.Module;

// The JSON documents of a module (docs/module-format.md sections 6–11). byte[] properties are written as base64.
// Raw bytes are authoritative in format 0.x: the engine builds records from `raw`; `fields` is a decoded, read-only
// view for tools and people (sections 1.2, 11).

/// <summary>
/// <c>art/amiga/icon-colours.json</c> (docs/module-format.md section 10, docs/re/por-art-formats.md section 4 "Party icons"): the six
/// bytes the Amiga program's party-icon recolouring reads (hunk 31 +0x210F..+0x2114; byte k: its low nibble is the art
/// index the low nibble of colour byte k paints, its high nibble the index the high nibble paints), read from the
/// player's <c>program</c> at import. Written only when they pair the same art indices as the DOS colour pairs moved to
/// the Amiga pens (<see cref="Por.PorAmigaArt.IconPairsAgree"/>).
/// </summary>
public sealed record AmigaIconColoursDocument
{
    public const string RelativePath = "art/amiga/icon-colours.json";

    public required int[] Pairs { get; init; }
    public SourceRef? Source { get; init; }
}

/// <summary>
/// <c>art/amiga/cotab-palettes.json</c> (docs/module-format.md section 10 "Curse Amiga art", docs/re/cotab-amiga-art.md section 3;
/// s142): Curse's Amiga palettes in EGA colour order, 16 × (R, G, B). <see cref="Game"/> is <c>ALWAYS.TLB</c> entry 0,
/// which the program sets at start-up and after a fight (<c>h0:1d50c</c>, <c>h0:35498</c>), the palette of every art
/// document; <see cref="Fight"/> is entry 87, which it sets for a fight (<c>h0:35476</c>, from the fight set-up h0:15f02 and two game-mode-5 paths):
/// colours 0 and 8 traded (as DOS's EGA registers) and EGA 6 lighter.
/// </summary>
public sealed record CotabAmigaPalettesDocument
{
    public const string RelativePath = "art/amiga/cotab-palettes.json";

    public required int[] Game { get; init; }
    public required int[] Fight { get; init; }
}

/// <summary>
/// <c>art/amiga/sotsb-font.json</c> (docs/module-format.md section 10, docs/re/sotsb-amiga-art.md section 1; s173): Secret of
/// the Silver Blades Amiga's text font <c>DISK1/SECRET.FON</c>, 96 glyphs for 0x20–0x7F, 8 rows each (bit 7 the left
/// pixel), as the character drawer reads it (glyph = (character − 0x20) × 8, Curse's <c>h0:3ec64</c>). Unlike Curse's
/// <c>CURSE.FON</c>, whose glyphs are all DOS's, it has its own glyphs for 0x24, 0x25, 0x34, 0x3A, 0x3B and 0x40–0x7E;
/// the Client draws SotSB's text with them under the Amiga art.
/// </summary>
public sealed record SotsbAmigaFontDocument
{
    public const string RelativePath = "art/amiga/sotsb-font.json";

    /// <summary>The file's size: 96 glyphs × 8 rows.</summary>
    public const int Size = 768;

    public required int[] Rows { get; init; }
    public SourceRef? Source { get; init; }
}

/// <summary>
/// <c>art/amiga/overland-recovery.json</c> (docs/module-format.md section 10, docs/re/geo-format.md "The land recovers",
/// Amiga; importer 0.7.42): the Amiga program's land's-recovery tables (hunk 13 +0x2872, recolour hunk 27 +0x7160,
/// generator +0x72C8), read from the player's <c>program</c> at import (<see cref="Por.PorAmigaOverlandRecovery"/>):
/// the two tile lists (bit 7: the high sheet), the one colour map (16 Amiga tile pens), the view squares before and
/// after the frames and one per frame (x, y), and the generator's two nibble tables (16 each).
/// </summary>
public sealed record AmigaOverlandRecoveryDocument
{
    public const string RelativePath = "art/amiga/overland-recovery.json";

    public required int[] ListA { get; init; }
    public required int[] ListB { get; init; }
    public required int[] Map { get; init; }
    public required int[] First { get; init; }
    public required int[] Last { get; init; }
    public required int[][] Pan { get; init; }
    public required int[] GeneratorHigh { get; init; }
    public required int[] GeneratorLow { get; init; }
    public SourceRef? Source { get; init; }

    public static AmigaOverlandRecoveryDocument From(GoldBox.Core.Explore.AmigaOverlandRecoveryTables t) => new()
    {
        ListA = [.. t.ListA.Select(b => (int)b)],
        ListB = [.. t.ListB.Select(b => (int)b)],
        Map = [.. t.Map.Select(b => (int)b)],
        First = [t.First.X, t.First.Y],
        Last = [t.Last.X, t.Last.Y],
        Pan = [.. t.Pan.Select(p => new[] { p.X, p.Y })],
        GeneratorHigh = [.. t.High.Select(b => (int)b)],
        GeneratorLow = [.. t.Low.Select(b => (int)b)],
        Source = new SourceRef { Container = "program" },
    };

    /// <summary>The tables, or null when a value is out of range or the shape is not the routine's.</summary>
    public GoldBox.Core.Explore.AmigaOverlandRecoveryTables? ToTables()
    {
        static bool Bytes(int[] a) => a.All(v => v is >= 0 and <= 255);
        if (!Bytes(ListA) || !Bytes(ListB) || !Bytes(Map) || !Bytes(GeneratorHigh) || !Bytes(GeneratorLow)
            || First is not [var fx, var fy] || Last is not [var lx, var ly] || Pan.Any(p => p.Length != 2))
            return null;
        var t = new GoldBox.Core.Explore.AmigaOverlandRecoveryTables([.. ListA.Select(v => (byte)v)],
            [.. ListB.Select(v => (byte)v)], [.. Map.Select(v => (byte)v)], (fx, fy), (lx, ly),
            [.. Pan.Select(p => (p[0], p[1]))], [.. GeneratorHigh.Select(v => (byte)v)], [.. GeneratorLow.Select(v => (byte)v)]);
        return t.Problem() is null ? t : null;
    }
}

/// <summary>Where an imported resource came from (container file and block id).</summary>
public sealed record SourceRef
{
    public required string Container { get; init; }
    public int? Block { get; init; }
}

/// <summary>Game-specific facts about a resource that are VM state, not part of its key (PoR: the disk, section 2).</summary>
public sealed record ResourceMeta
{
    public int? Disk { get; init; }
}

/// <summary>A resource key written inside a document (<c>{"kind": "itemList", "bank": 2, "id": 41}</c>).</summary>
public sealed record KeyRef
{
    public required string Kind { get; init; }
    public int Bank { get; init; }
    public int Id { get; init; }

    public static KeyRef Of(ResourceKey k) => new() { Kind = ResourceKey.KindName(k.Kind), Bank = k.Bank, Id = k.Id };
    public ResourceKey ToKey() => new(ResourceKey.ParseKind(Kind), Bank, Id);
}

/// <summary><c>scripts/&lt;bank&gt;/&lt;id&gt;.json</c>, the sidecar of the bytecode file (section 8).</summary>
public sealed record ScriptSidecar
{
    /// <summary>The container prefix the loader drops (PoR: 88 13 = 0x1388).</summary>
    public byte[] Prefix { get; init; } = [];
    public ResourceMeta? Meta { get; init; }
    public SourceRef? Source { get; init; }
}

public sealed record MapRaw
{
    /// <summary>Bytes before the planes (PoR: the size word 00 04).</summary>
    public byte[]? Header { get; init; }
}

/// <summary><c>maps/&lt;bank&gt;/&lt;id&gt;.json</c> (section 7).</summary>
public sealed record MapDocument
{
    public int Width { get; init; }
    public int Height { get; init; }
    /// <summary><c>wrap</c>, <c>solid</c> or <c>none</c>.</summary>
    public string Edges { get; init; } = "wrap";
    /// <summary>Named layers, each row-major width × height values.</summary>
    public Dictionary<string, int[]> Layers { get; init; } = [];
    public MapRaw? Raw { get; init; }
    public ResourceMeta? Meta { get; init; }
    public SourceRef? Source { get; init; }
}

/// <summary>One fixed-size record: its decoded view and its bytes.</summary>
public sealed record RecordDocument
{
    public JsonObject? Fields { get; init; }
    public required byte[] Raw { get; init; }
}

/// <summary><c>records/itemLists|treasureLists|effectLists/&lt;bank&gt;/&lt;id&gt;.json</c> (section 11).</summary>
public sealed record RecordListDocument
{
    public int RecordSize { get; init; }
    public List<RecordDocument> Records { get; init; } = [];
    /// <summary>Bytes after the last whole record (none in PoR; kept so any block round-trips).</summary>
    public byte[]? Trailing { get; init; }
    public SourceRef? Source { get; init; }
}

/// <summary><c>records/monsters/&lt;bank&gt;/&lt;id&gt;.json</c> (section 11).</summary>
public sealed record MonsterDocument
{
    public JsonObject? Fields { get; init; }
    public required byte[] Raw { get; init; }
    /// <summary>The monster's inventory (an <c>itemList</c> key), or null.</summary>
    public KeyRef? Items { get; init; }
    /// <summary>The monster's built-in effects (an <c>effectList</c> key), or null.</summary>
    public KeyRef? Effects { get; init; }
    public SourceRef? Source { get; init; }
}

public sealed record ItemTypeDocument
{
    public int Type { get; init; }
    public JsonObject? Fields { get; init; }
    public required byte[] Raw { get; init; }
}

/// <summary><c>records/itemTypes.json</c> (section 11): PoR's <c>ITEMS</c>.</summary>
public sealed record ItemTypesDocument
{
    public const string RelativePath = "records/itemTypes.json";
    public int EntrySize { get; init; }
    /// <summary>File bytes before the table (PoR: 2 bytes the program skips).</summary>
    public byte[]? Header { get; init; }
    public List<ItemTypeDocument> Types { get; init; } = [];
    /// <summary>Bytes after the last whole entry.</summary>
    public byte[]? Trailing { get; init; }
    public SourceRef? Source { get; init; }
    /// <summary>
    /// The labels of byte 13 (the usability mask), read from the program: which class owns which bit, or null when not
    /// read (PoR's import does not write it yet).
    /// </summary>
    public ItemClassBitsDocument? ClassBits { get; init; }
}

/// <summary>
/// Labels for the item types' usability mask (byte 13, section 11): a class may use a type when the mask ANDed with the sum of
/// its classes' bits is not 0.
/// </summary>
public sealed record ItemClassBitsDocument
{
    /// <summary>Per class index (0..7, as stored in the character record), its bit and the program's class name.</summary>
    public List<ItemClassBitDocument> Classes { get; init; } = [];
    /// <summary>Mask bits (1, 2, … 128) that no class owns: a type's mask bit there matches no character.</summary>
    public List<int> Unowned { get; init; } = [];
    /// <summary>Where the bits and names were read (program file and data-segment offsets).</summary>
    public ItemClassBitsSource? Source { get; init; }
}

public sealed record ItemClassBitDocument
{
    public int Class { get; init; }
    public int Bit { get; init; }
    public string? Name { get; init; }
}

public sealed record ItemClassBitsSource
{
    public required string Container { get; init; }
    /// <summary>DS offset of the 8-byte bit table (one byte per class).</summary>
    public int Bits { get; init; }
    /// <summary>DS offset of the class names (string[26] per class, 27 bytes each).</summary>
    public int Names { get; init; }
}

/// <summary><c>areas/&lt;id&gt;.json</c> (section 6).</summary>
public sealed record AreaDocument
{
    /// <summary>The area name as a place to show the player: null for none, and for the importer's placeholder "Script n"
    /// (a script whose place has no name yet).</summary>
    public static string? PlaceName(string? name) =>
        name is { Length: > 0 } && !name.StartsWith("Script ", StringComparison.OrdinalIgnoreCase) ? name : null;

    public int Id { get; init; }
    /// <summary>The area's name (the save list's area column), or null.</summary>
    public string? Name { get; init; }
    /// <summary>Names of maps the area shows under another name than <see cref="Name"/>, by map id, or null.</summary>
    public Dictionary<int, string>? MapNames { get; init; }
    /// <summary>Views the area's script switches between: <c>3d</c>, <c>overland-tiles</c>, <c>overland-picture</c>; empty = none.</summary>
    public List<string> Views { get; init; } = [];
    public KeyRef? Script { get; init; }
    /// <summary>Maps the script is known to load (for tools and checks; the script decides at run time).</summary>
    public List<int> Maps { get; init; } = [];
    public bool NoWrapOffMap { get; init; }
    /// <summary>The overland this area shows in its <c>overland-tiles</c> view, or null.</summary>
    public AreaOverland? Overland { get; init; }
    /// <summary>Notes on how the fields were derived, saying where a field may be incomplete.</summary>
    public string? Notes { get; init; }
}

/// <summary>
/// An area's place on the module's overland (section 6; the table is <see cref="OverlandDocument.RelativePath"/>): the column
/// where the area's x = 0 sits.
/// </summary>
public sealed record AreaOverland
{
    /// <summary>The table column of the area's x = 0 (PoR: DS:3C76[view mode], 0 / 13 / 26 for scripts 25 / 26 / 27).</summary>
    public int Column { get; init; }
    /// <summary>The name of the place while the area shows the overland (PoR: the wilderness of view mode 2–4), or null.</summary>
    public string? Name { get; init; }
}

/// <summary>One frame of a picture (section 10): the PNG holds its items stacked top to bottom.</summary>
public sealed record ArtFrame
{
    public int Width { get; init; }
    public int Height { get; init; }
    public int Items { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
    /// <summary>The animation wrapper's delay, in units of 100 ms (PoR's menu routine 0x2CC8C, por-art-formats.md
    /// section 3), when the block is an animation. PoD: the frame's delay byte (unit not traced, docs/re/pod-art.md).</summary>
    public uint? Delay { get; init; }
    /// <summary>The DOS header's CGA colour map (8 bytes), kept for the round trip.</summary>
    public byte[]? Cga { get; init; }
    /// <summary>Gateway's five-plane pictures: the header's flag byte (docs/re/gtsf-art.md); null in a 16-colour block.</summary>
    public int? PlaneFlag { get; init; }
    /// <summary>Gateway: the CGA map, EGA map and colours 16–31 the flag names, as stored.</summary>
    public byte[]? PlaneMaps { get; init; }
    /// <summary><c>vga-parts</c>: the part's number, which is also its PNG's name.</summary>
    public int? Part { get; init; }
}

/// <summary>A colour-cycle range: the screen colours <see cref="From"/> to <see cref="To"/> turn by one every
/// <see cref="Rate"/> ticks of 1/72 s, up (the last colour comes first) or <see cref="Down"/>.</summary>
public sealed record ArtCycle
{
    public required int From { get; init; }
    public required int To { get; init; }
    public required int Rate { get; init; }
    public bool Down { get; init; }
}

/// <summary>
/// <c>art/&lt;variant&gt;/&lt;container&gt;/&lt;bank&gt;/&lt;id&gt;.json</c> (section 10): a picture (<see cref="Frames"/>, pixels in
/// <c>&lt;id&gt;.png</c>, or <c>&lt;id&gt;/&lt;frame&gt;.png</c> for an animation) or a data block that is not a picture
/// (<see cref="Raw"/>: the font, WALLDEF wall-set records).
/// </summary>
public sealed record ArtDocument
{
    public bool Animation { get; init; }
    public List<ArtFrame>? Frames { get; init; }
    public byte[]? Raw { get; init; }
    /// <summary>
    /// Amiga art: the source stored this many tiles side by side in one item; the module holds them split into DOS's
    /// item shape (8X8D: two 8×8 wall tiles per 16×8 item; the 24×24 combat tiles two per 48×24 item).
    /// </summary>
    public int? PackedTiles { get; init; }
    /// <summary>Amiga art: which of the program's five 16-colour tables the PNG palette was taken from (section 10).</summary>
    public int? PaletteTable { get; init; }
    /// <summary>
    /// <c>dos</c>: a variant's picture laid out as the DOS block of the same id (frames, sizes, items, positions, XOR
    /// deltas, the EGA colour order and DOS's see-through index), only its palette and pixels its own (Curse's Amiga
    /// art, section 10). Null: the variant's own layout (PoR's Amiga art).
    /// </summary>
    public string? Layout { get; init; }
    /// <summary>
    /// A 256-colour block's layout on disk, for the round trip (PoD, docs/re/pod-art.md): <c>vga-still</c>,
    /// <c>vga-animation</c>, <c>vga-parts</c> (the Dark Queen: numbered parts of their own size and place) or <c>font</c>.
    /// Null: the EGA layout of PoR, Curse and SotSB.
    /// </summary>
    public string? Format { get; init; }
    /// <summary>256-colour art: the first and last entry of the 256-entry screen palette the asset owns (its PNG holds
    /// them there; the pixels are screen indices and may use colours outside the range).</summary>
    public int[]? PaletteRange { get; init; }
    /// <summary>256-colour art: the EGA colour the EGA / Tandy modes draw colour <c>paletteRange[0]</c> + i with.</summary>
    public int[]? EgaFallback { get; init; }
    /// <summary>PoD: the bytes after the EGA remap that the loaders skip (4, or 32 in the 8X8D1 wall tiles; machine bytes, s193).</summary>
    public byte[]? PaletteTail { get; init; }
    /// <summary><c>xor</c>: every frame but <see cref="BaseFrame"/> is stored as its XOR against the base frame.</summary>
    public string? Delta { get; init; }
    /// <summary>PoD animations: the frame stored whole, which the others are XOR deltas against.</summary>
    public int? BaseFrame { get; init; }
    /// <summary>PoD animations: the frame the animation goes on from after its last.</summary>
    public int? LoopFrame { get; init; }
    /// <summary>The colour that stands for see-through pixels; null: none is (or the reader knows it: PoR to PoD).</summary>
    public int? Transparent { get; init; }
    /// <summary>8: the PNG's owned colours have eight bits a gun (the Dark Queen); null: six, widened.</summary>
    public int? PaletteBits { get; init; }
    /// <summary>The picture's own colour cycles (the Dark Queen; PoD's are in <c>rules/view.json</c>).</summary>
    public List<ArtCycle>? Cycles { get; init; }
    /// <summary><c>vga-parts</c>: other colours for <see cref="PaletteRange"/> (the Dark Queen's frame), R, G, B each.</summary>
    public List<byte[]>? PaletteSets { get; init; }
    public SourceRef? Source { get; init; }

    /// <summary>The module-relative path of an art resource without extension (<c>art/dos/cpic/3/12</c>).</summary>
    public static string PathOf(string variant, string container, int bank, int id) =>
        $"art/{variant}/{container.ToLowerInvariant()}/{bank.ToString(System.Globalization.CultureInfo.InvariantCulture)}/{id.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>A DAX name without extension split into container and bank: a trailing digit is the bank (<c>CPIC3</c> → CPIC, 3).</summary>
    public static (string Container, int Bank) SplitName(string name) =>
        name.Length > 1 && char.IsAsciiDigit(name[^1]) ? (name[..^1], name[^1] - '0') : (name, 0);
}

/// <summary><c>rules/program.json</c> (section 12): the program's data segment and the DS offsets of its tables.</summary>
public sealed record ProgramRulesDocument
{
    public const string RelativePath = "rules/program.json";
    public string Profile { get; init; } = "por-1.3";
    /// <summary>The data segment, DS:0000 to the end of START.EXE's load image (raw: the tables are indexed in it).</summary>
    public required byte[] DataSegment { get; init; }
    public required GoldBox.Data.Por.PorProgramOffsets Offsets { get; init; }
    /// <summary>Handler 48's two 16-byte name slots (from GAME.OVR's code segment).</summary>
    public List<byte[]>? GnomeDefenseNames { get; init; }
    public ViewTablesDocument? View { get; init; }
    public SourceRef? Source { get; init; }
}

/// <summary>
/// The 3D view's program tables: inside <c>rules/program.json</c> (PoR), or alone as <c>rules/view.json</c> for a game
/// whose other program tables are not located (Curse, section 16.1).
/// </summary>
public sealed record ViewTablesDocument
{
    public const string RelativePath = "rules/view.json";

    public static ViewTablesDocument From(GoldBox.Data.Por.PorViewTables v) => new()
    {
        Start = [.. v.Layout.Start], Width = [.. v.Layout.Width], Height = [.. v.Layout.Height],
        Column = [.. v.Layout.Column], Row = [.. v.Layout.Row], SkyColours = [.. v.SkyColours],
        ExploreCommands = v.ExploreCommands?.ToList(),
    };

    public GoldBox.Data.Por.PorViewTables ToTables() =>
        new(new GoldBox.Core.Explore.ViewLayout(Start, Width, Height, Column, Row), SkyColours, ExploreCommands);

    public required int[] Start { get; init; }
    public required int[] Width { get; init; }
    public required int[] Height { get; init; }
    public required int[] Column { get; init; }
    public required int[] Row { get; init; }
    public required byte[] SkyColours { get; init; }
    public List<string>? ExploreCommands { get; init; }
    /// <summary>VGA games (PoD): the piece drawer's symbol blocks, first symbol and last symbol of each (docs/re/pod-view3d.md section 2).</summary>
    public int[]? SymbolBases { get; init; }
    public int[]? SymbolLimits { get; init; }
    /// <summary>VGA games (PoD): the backdrop's 32-byte Pascal set of global byte 0x39 values (docs/re/pod-view3d.md section 4).</summary>
    public byte[]? SkySet { get; init; }
    /// <summary>VGA games (PoD): the encounter pictures' colour-cycling table, 15 × 12 bytes (docs/re/pod-view3d.md section 7).</summary>
    public byte[]? ColourCycles { get; init; }
}

/// <summary>
/// <c>rules/overlandPicture.json</c> (Curse, section 16.1): the overland marker's places on the big picture BIGPIC 121
/// (docs/re/cotab-ecl.md section 5b): an 8 × 8 cell of colour 15 at column <see cref="Columns"/>[i], row <see cref="Rows"/>[i]
/// (screen cells) for the location index i in the VM cell <see cref="IndexCell"/>; read from START.EXE's data segment.
/// </summary>
public sealed record OverlandPictureDocument
{
    public const string RelativePath = "rules/overlandPicture.json";
    /// <summary>The big picture the marker blinks on (BIGPIC block).</summary>
    public int Picture { get; init; } = 121;
    /// <summary>The VM cell holding the location index (Curse $4CA1, area word 0x342).</summary>
    public int IndexCell { get; init; } = 0x4CA1;
    public required int[] Columns { get; init; }
    public required int[] Rows { get; init; }
    public OverlandPictureSource? Source { get; init; }
}

/// <summary>
/// <c>rules/specialItems.json</c> (Dark Queen's INV, docs/module-format.md section 12): the party's special items are game
/// cells, not item records: item k is held while the VM cell <see cref="FirstCell"/> + k is not 0.
/// </summary>
public sealed record SpecialItemsDocument
{
    public const string RelativePath = "rules/specialItems.json";
    public required int FirstCell { get; init; }
    /// <summary>The names in cell order.</summary>
    public required string[] Names { get; init; }
}

public sealed record OverlandPictureSource
{
    public required string Container { get; init; }
    public int Columns { get; init; }
    public int Rows { get; init; }
}

/// <summary><c>text/&lt;lang&gt;.json</c> (section 13): program strings by key, the spell names and the page prompt.</summary>
public sealed record TextDocument
{
    public const string RelativePath = "text/en.json";
    public Dictionary<string, string> Strings { get; init; } = [];
    public List<string>? SpellNames { get; init; }
    public string? PagePrompt { get; init; }
}

/// <summary>
/// <c>rules/overland.json</c> (sections 6, 12): an overland tile map, row-major, values as stored (PoR: 1-based tile numbers,
/// the program draws value − 1), and its special locations in stored order (the rules key them by 1-based index).
/// </summary>
public sealed record OverlandDocument
{
    public const string RelativePath = "rules/overland.json";
    public int Width { get; init; }
    public int Height { get; init; }
    public required int[] Tiles { get; init; }
    public List<OverlandSiteDocument> SpecialLocations { get; init; } = [];
    /// <summary>The land's recovery after Yarash (PoR GAME.OVR 0x20D50; s60), or null when the module has none.</summary>
    public OverlandRecoveryDocument? Recovery { get; init; }
    public OverlandSource? Source { get; init; }
}

/// <summary>
/// <c>rules/overland.json</c> "recovery" (section 6): two tile lists (sheet item numbers, bit 7 the high sheet) recoloured by
/// <see cref="From"/> → <see cref="ToA"/> / <see cref="ToB"/> (16 EGA colours each), the view's top-left overland square
/// before the frames and after them, and one top-left square per animated frame (their count is the frame count).
/// </summary>
public sealed record OverlandRecoveryDocument
{
    public required int[] ListA { get; init; }
    public required int[] ListB { get; init; }
    public required int[] From { get; init; }
    public required int[] ToA { get; init; }
    public required int[] ToB { get; init; }
    public required OverlandSquareDocument First { get; init; }
    public required OverlandSquareDocument Last { get; init; }
    public required List<OverlandSquareDocument> Pan { get; init; }
    /// <summary>Where the importer read the tables: START.EXE data-segment offsets (the squares are GAME.OVR code immediates).</summary>
    public OverlandRecoverySource? Source { get; init; }
}

public sealed record OverlandSquareDocument
{
    public int X { get; init; }
    public int Y { get; init; }
}

public sealed record OverlandRecoverySource
{
    public required string Container { get; init; }
    public int ListA { get; init; }
    public int ListB { get; init; }
    public int From { get; init; }
    public int ToA { get; init; }
    public int ToB { get; init; }
    public int PanX { get; init; }
    public int PanY { get; init; }
}

public sealed record OverlandSiteDocument
{
    public int X { get; init; }
    public int Y { get; init; }
    /// <summary>The tile drawn while the location's rule holds (1-based, as the table's).</summary>
    public int Tile { get; init; }
}

/// <summary>Where the importer read the overland: the container and the tables' data-segment offsets.</summary>
public sealed record OverlandSource
{
    public required string Container { get; init; }
    public int? Tiles { get; init; }
    public int? SpecialLocations { get; init; }
}
