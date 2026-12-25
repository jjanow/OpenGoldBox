using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Data.Dax;
using GoldBox.Data.Module.Gtsf;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;
using GoldBox.Data.Games;

namespace GoldBox.Client.Play;

/// <summary>
/// A 24-pixel-wide picture of frame indices, row-major (a ground tile, an icon, a combat sprite): EGA 0–15 for DOS art,
/// a <see cref="ScreenPalette"/> run for art with its own palette (0 stays 0 = see-through on icons).
/// </summary>
/// <summary>
/// A combat picture. <paramref name="Clear"/>, when set, is the program's see-through mask (true = see-through), kept
/// apart from the pixels where a recolour can turn a drawn pixel into index 0 (<see cref="CombatArt.Party"/>);
/// without it index 0 is see-through.
/// </summary>
public sealed record CombatPicture(int Width, int Height, byte[] Pixels, bool[]? Clear = null);

/// <summary>
/// The combat screen's DOS art (docs/re/por-art-formats.md): the 24×24 ground tiles (DUNGCOM.DAX in a 3D area,
/// WILDCOM.DAX outdoors, RANDCOM.DAX for the rare features), the monster icons (CPIC&lt;disk&gt;.DAX: block id = the
/// picture, id + 128 = its attack pose), the party icons composed from CHEAD.DAX and CBODY.DAX, and COMSPR.DAX (block
/// 25: the hit marker). Missing files leave the parts empty and the screen draws without them.
/// <para>
/// Art setting (<see cref="UseArt"/>): the ground tiles, monster icons and COMSPR come from the chosen variant (the Amiga
/// overlay, each with its palette), DOS where it has none. The Amiga DUNGCOM holds DOS's 25 tiles in the same order
/// plus one (only DOS's count is used, so the rare-feature numbering after it stays DOS's); WILDCOM matches tile for
/// tile. RANDCOM (read s19): both programs load it at tile 0x22 (DOS GAME.OVR 0xD867, after DUNGCOM or WILDCOM at 0,
/// whose blocks hold 25 and 34 tiles: the loader 0x31A8E copies a block's own item count; Amiga hunk 13 +0x1706) and
/// share the terrain table, so the Amiga set (8 tiles; its 2 and 3 are DOS's 3 and
/// 2, its 6 and 7 never drawn) is used as it is, as the Amiga shows it. Party icons (<see cref="Party"/>) are built
/// the Amiga way from the Amiga CHEAD/CBODY when the module has the program's colour pairs
/// (<see cref="IGameContent.AmigaIconPairs"/>), each colour nibble moved to a pen (<see cref="PorAmigaArt.IconPen"/>);
/// otherwise DOS.
/// </para>
/// </summary>
public sealed partial class CombatArt
{
    /// <summary>COMSPR block of the marker drawn on a creature that is hit (DOSBox-X: a skull on red over the defender;
    /// block 11: CreatureDowned 0x315FE–0x31682 draws icon cell 24, which start-up fills from COMSPR 11 (COMSPR 0–11 into
    /// cells 13–24, start-menu.md); PoR never draws 139, the alternate picture Curse's removal shows, cotab-fight.md).</summary>
    public const int HitMarker = 11;

    private readonly IGameContent? _dir;
    private readonly Dictionary<int, CombatPicture?> _cpic = [];
    private readonly Dictionary<int, CombatPicture?> _head = [], _body = [], _sprites = [];
    private readonly Dictionary<int, (DaxPicture P, int Base)?> _amigaHead = [], _amigaBody = [];
    private readonly Dictionary<int, (CombatPicture, int)?> _layoutHead = [], _layoutBody = [];
    private PorArtChoice _choice = PorArtChoice.Dos;
    private Func<byte[], int>? _paletteBase;

    public IReadOnlyList<CombatPicture> Dungeon { get; private set; } = [];
    public IReadOnlyList<CombatPicture> Wilderness { get; private set; } = [];
    public IReadOnlyList<CombatPicture> Rare { get; private set; } = [];

    /// <summary>No art (tests, a folder without the files).</summary>
    public CombatArt()
    {
    }

    /// <param name="dir">The content.</param>
    /// <param name="choice">The art setting (DOS by default).</param>
    /// <param name="paletteBase">Where a 16-colour palette starts in the screen palette (<see cref="ScreenPalette.Base"/>); without it every picture is DOS.</param>
    public CombatArt(IGameContent dir, PorArtChoice choice = PorArtChoice.Dos, Func<byte[], int>? paletteBase = null)
    {
        _dir = dir;
        UseArt(choice, paletteBase);
    }

    /// <summary>The art the pictures come from (see the class summary).</summary>
    public PorArtChoice Choice => _choice;

    /// <summary>Takes the pictures from <paramref name="choice"/>'s art from now on (the caches are emptied).</summary>
    public void UseArt(PorArtChoice choice, Func<byte[], int>? paletteBase)
    {
        // Curse's Amiga art: the program sets ALWAYS.TLB's fight palette (entry 87, h0:35476) for the fight, so the pictures drawn here take it in place of the game palette they carry (docs/re/cotab-amiga-art.md section 3).
        if (paletteBase is { } pb && _dir?.CotabAmigaPalettes() is { } cp)
            paletteBase = rgb => pb(rgb.AsSpan(0, Math.Min(48, rgb.Length)).SequenceEqual(cp.Game) ? cp.Fight : rgb);
        _choice = choice;
        _paletteBase = paletteBase;
        _cpic.Clear();
        _sprites.Clear();
        _amigaHead.Clear();
        _amigaBody.Clear();
        _layoutHead.Clear();
        _layoutBody.Clear();
        if (_dir is null)
            return;
        var dosDungeon = Items(Single(_dir, "DUNGCOM", 1, PorArtChoice.Dos, null), opaque: true);
        var dosWild = Items(Single(_dir, "WILDCOM", 1, PorArtChoice.Dos, null), opaque: true);
        // Ground laid out as DOS's (Curse's Amiga set) keeps colour 0 on screen colour 0, which the combat screen shows
        // as its ground colour as it does DOS's (the DOS tiles' colour 0 is that ground). CoK's Amiga fight loads the
        // tiles' own 32 colours (h44:586) and swaps none: its colour 0 is black beside the grey 8. Death Knights the same.
        bool Opaque(string file) => KeepsEgaPalette || !(choice != PorArtChoice.Dos && _dir.Art(file, 1, choice) is { Variant: not "dos", DosLayout: true });
        Dungeon = SameOrDos(Items(Single(_dir, "DUNGCOM", 1, choice, paletteBase), Opaque("DUNGCOM")), dosDungeon);
        Wilderness = SameOrDos(Items(Single(_dir, "WILDCOM", 1, choice, paletteBase), Opaque("WILDCOM")), dosWild);
        var dosRare = Items(Single(_dir, "RANDCOM", 1, PorArtChoice.Dos, null), opaque: true);
        Rare = SameOrDos(Items(Single(_dir, "RANDCOM", 1, choice, paletteBase), Opaque("RANDCOM")), dosRare);
        if (GtsfColours)
            (Dungeon, Wilderness, Rare) = ([.. Dungeon.Select(GtsfTile)], [.. Wilderness.Select(GtsfTile)], [.. Rare.Select(GtsfTile)]);
        // The Amiga's ground is pen 0 of its fight palette, which the program sets by the place: grey in a dungeon, brown outdoors
        // (h0:28). Ours: one palette with the brown at 13, which RANDCOM's tiles take over a wild ground.
        AmigaPen0 = GtsfColours && choice != PorArtChoice.Dos && Single(_dir, "DUNGCOM", 1, choice, paletteBase) is (_, var pen0 and > 0) ? pen0 : null;
        RareWild = AmigaPen0 is { } p0
            ? [.. Rare.Select(p => p with { Pixels = [.. p.Pixels.Select(v => v == p0 ? (byte)(p0 + GtsfAmigaArtImport.WildGroundColour) : v)] })] : Rare;
        AmigaGround = choice == PorArtChoice.Amiga && _dir.Art("DUNGCOM", 1, choice) is { DosLayout: false }
            && Single(_dir, "DUNGCOM", 1, choice, paletteBase) is (_, var b and > 0)
            ? (byte)b : null;
    }

    /// <summary>Gateway's Amiga ground tiles: the screen index of their pen 0, the dungeon's ground (the wild one's is
    /// <see cref="GtsfAmigaArtImport.WildGroundColour"/> after it); null under DOS art.</summary>
    public int? AmigaPen0 { get; private set; }

    /// <summary><see cref="Rare"/> as a wild arena shows it.</summary>
    private IReadOnlyList<CombatPicture> RareWild { get; set; } = [];

    /// <summary>
    /// Under the Amiga art: the screen-palette index of pen 0 of the palette the combat screen loads (table 0, hunk 13
    /// +0x5F0E; the Amiga combat art's own run), which the combat screen's blank cells show; null otherwise.
    /// </summary>
    public byte? AmigaGround { get; private set; }

    /// <summary>The variant's ground set cut to DOS's tile count (the tile bytes number DOS's set), or DOS's when it has fewer.</summary>
    public static List<CombatPicture> SameOrDos(List<CombatPicture> chosen, List<CombatPicture> dos) =>
        chosen.Count >= dos.Count ? chosen.GetRange(0, dos.Count) : dos;

    /// <summary>
    /// A one-picture block (not an animation) in <paramref name="choice"/>'s art, with the screen-palette index its
    /// colour 0 lands on (0 for DOS art), or null.
    /// </summary>
    private static (DaxPicture P, int Base)? Single(IGameContent? dir, string file, int id, PorArtChoice choice,
        Func<byte[], int>? paletteBase)
    {
        if (dir is null)
            return null;
        // Gateway's five-plane pictures: only their colours 16–31 move, so every recolour and see-through rule holds for the rest.
        if (dir.Game == GameProfiles.Gtsf && paletteBase is not null
            && dir.Art(file, id, choice) is { OwnRgb: { } own, Frames: [{ Delay: null } five] })
        {
            int run = paletteBase(own);
            return (DaxPicture.Create(five.Width, five.Height, five.X, five.Y, five.Items.Select(px => PorArtImage.OnScreen(px, run))), 0);
        }
        if (choice != PorArtChoice.Dos && paletteBase is not null
            && dir.Art(file, id, choice) is { Variant: not "dos", Frames: [{ Delay: null } v] } img)
            return (v, paletteBase(img.PaletteRgb));
        return dir.Picture(file, id) is [var p] && p.Delay is null ? (p, 0) : null;
    }

    /// <summary>
    /// Indices moved into the palette run starting at <paramref name="b"/>: every pixel of an opaque ground tile; on an
    /// icon 0 stays 0 (see-through on both platforms: the Amiga icons keep the DOS icons' background index 0).
    /// </summary>
    public static byte[] Rebase(byte[] px, int b, bool opaque)
    {
        if (b == 0)
            return px;
        var o = new byte[px.Length];
        for (int i = 0; i < px.Length; i++)
            o[i] = px[i] == 0 && !opaque ? (byte)0 : (byte)(b + px[i]);
        return o;
    }

    private static List<CombatPicture> Items((DaxPicture P, int Base)? s, bool opaque) =>
        s is var (p, b) ? [.. p.Items.Select(px => new CombatPicture(p.Width, p.Height, Rebase(px, b, opaque)))] : [];

    private static CombatPicture? One((DaxPicture P, int Base)? s) =>
        s is ({ Items.Count: > 0 } p, var b) ? new CombatPicture(p.Width, p.Height, Rebase(p.Items[0], b, opaque: false)) : null;

    /// <summary>A DOS picture (the party icons, see the class summary).</summary>
    private CombatPicture? Cached(Dictionary<int, CombatPicture?> cache, string file, int id)
    {
        if (!cache.TryGetValue(id, out var p))
            cache[id] = p = One(Single(_dir, file, id, PorArtChoice.Dos, null));
        return p;
    }

    /// <summary>The tile the rare-feature set starts at (the loader 0x31A8E called with 0x22 for RANDCOM, GAME.OVR 0xD867).</summary>
    public const int RareFirstTile = 0x22;

    /// <summary>
    /// A ground tile by the terrain table's tile byte (DS:2744 + 4·t + 3; 22 = open ground): an index into the area's
    /// set (DUNGCOM 0–0x18 when DS:49FA = 1, else WILDCOM 0–0x21; 0xD815), the rare-feature set from
    /// <see cref="RareFirstTile"/> (terrains 0x1A–0x1F carry tiles 0x22–0x27). The program's draws (0x30938 and three
    /// more → 0x31B5D) index the tile sheet by that byte with no case of their own (docs/re/combat-menu.md "Ground,
    /// program read"). A dungeon's tiles 0x19–0x21 (the sheet's leftovers in the program) are reached by no terrain.
    /// </summary>
    public CombatPicture? Ground(int tile, bool dungeon)
    {
        var set = dungeon ? Dungeon : Wilderness;
        // Death Knights has no RANDCOM: its sheet is one set from tile 0 on, WILDCOM's 38 whole (tpov_0051:10d7)
        if (tile >= 0 && tile < set.Count && (tile < RareFirstTile || Rare.Count == 0))
            return set[tile];
        int r = tile - RareFirstTile;
        return r >= 0 && r < Rare.Count ? (dungeon ? Rare : RareWild)[r] : null;
    }

    /// <summary>
    /// A monster icon: CPIC block <paramref name="picture"/> (+ 128 for the attack pose) from the first CPIC file that
    /// has it (the disks hold byte-identical copies, por-art-formats.md). The icon loader (GAME.OVR 0x31C34, read s19)
    /// recolours a CPIC picture on load through the tables DS:0CD2 → DS:0CE2: colour 13 (light magenta) becomes 8 (dark
    /// grey, black on the combat palette); the DOS art only: the Amiga loads CPIC (hunk 4 +0x1E54, hunk 16 +0x20BA) through
/// its icon loader hunk 22 +0x193A, which reads the block (hunk 25 +0) and maps no colour (read s173).
    /// </summary>
    /// <param name="disk">The disk byte DS:5376 when the picture was loaded (LOADMON): 0x31C34 reads CPIC&lt;disk&gt;, and
    /// the files are not all alike (CPIC3 and CPIC4 block 24 differ; ecl-format.md "LOADMON", IconLoadProgramTests). That disk's file
    /// is tried first, then the others (0: the first file that has the block).</param>
    public CombatPicture? Monster(int picture, bool attack, int disk = 0)
    {
        int id = (picture & 0x7F) + (attack ? 128 : 0);
        int key = disk << 8 | id;
        if (!_cpic.TryGetValue(key, out var p))
        {
            p = null;
            foreach (int d in (disk is >= 1 and <= 8 ? [disk] : Array.Empty<int>()).Concat(Enumerable.Range(1, 8)))
            {
                if (p is not null)
                    break;
                var s = Single(_dir, $"CPIC{d}", id, _choice, _paletteBase);
                p = One(s);
                // SotSB: DOS's load recolour, also on its Amiga art (laid out as DOS's, drawn the DOS way as the party
                // icons' build is; s160, sotsb-amiga-art.md section 6), in the picture's palette run.
                if (p is not null && s is (_, var sb) && (SotsbColours || GtsfColours || CokColours && sb == 0))
                    p = SotsbIcon(p, sb);
                else if (p is not null && s is (_, 0) && !CotabColours && !CokColours)
                    p = p with { Pixels = MonsterColours(p.Pixels) };
            }
            _cpic[key] = p;
        }
        return p;
    }

    /// <summary>
    /// Curse's icon load <c>tpov_012a:01d0</c> recolours a CPIC picture (LOADMON's and ADDNPC's, name "CPIC" + the
    /// disk byte) through <c>root:3853</c> from DS:0B20 to DS:0B30, and both tables are the identity (DS:0B40, the one
    /// COMSPR and ICON may take, has 13 → 0): every colour is kept. DOSBox-X s130: the demo's Grendel (CPIC1 block 90)
    /// shows his 42 pixels of colour 13 as light magenta, where PoR's 13 → 8 drew them black.
    /// </summary>
    private bool CotabColours => _dir?.Game.CurseProgram == true;

    /// <summary>
    /// SotSB's icon load <c>tpov_0195:01cf</c> (read s156, lane Z): a CPIC picture's two poses are recoloured after the
    /// load (the see-through mask is the load's: colour 0) through <c>root:3fd8</c> from DS:19A4 (identity) to DS:19B4
    /// (identity but 8 → 0) while DS:6816 is set (the display type, root:23e5 from the start-up letter DS:64E0: 'E' EGA 1, 'T' Tandy 2,
    /// else 0 CGA; read s157: set on EGA, as here); 13 is kept (no PoR 13 → 8).
    /// The party build <c>tpov_00f8:09ca</c> does the same to the merged head and body before the colour bytes. With no
    /// 0 / 8 swap in SotSB's fight (<see cref="Screens.CombatScreen"/>), the art's colour 8 outlines show black (DOSBox-X
    /// s156, the assassins of script 16).
    /// </summary>
    private bool SotsbColours => _dir?.Game == GoldBox.Data.Games.GameProfiles.Sotsb || _dir?.Game == GoldBox.Data.Games.GameProfiles.Dkk; // Dkk DS:42DE -> DS:42EE

    /// <summary>Champions' DOS icons take SotSB's rule (<c>tpov_011f:01d0</c> and the party build <c>tpov_009e:0817</c>: DS:1E26, the
    /// identity, to DS:1E36, 8 -> 0, on EGA); its Amiga program's tables are the identity (docs/re/cok-amiga-art.md).</summary>
    private bool CokColours => _dir?.Game == GoldBox.Data.Games.GameProfiles.Cok;

    /// <summary>
    /// Gateway swaps colours 0 and 8 in the pictures, not on the screen: its loader of every combat picture <c>tpov_0138:0000</c>
    /// recolours them from DS:1546 to DS:1556 (0 → 8, 8 → 0) and marks 8 as the see-through colour. So the ground is grey 8 beside
    /// a black panel, the icons' outlines are black, and under water the palette's entry 8 alone turns blue (<c>tpov_012f:0180</c>).
    /// </summary>
    private bool GtsfColours => _dir?.Game == GoldBox.Data.Games.GameProfiles.Gtsf;

    /// <summary>A ground tile as Gateway's loader leaves it: 0 and 8 trade places.</summary>
    private static CombatPicture GtsfTile(CombatPicture p) =>
        p with { Pixels = [.. p.Pixels.Select(v => v switch { 0 => (byte)8, 8 => (byte)0, _ => v })] };

    /// <summary>The fight swaps no EGA colours: Champions (its two palette routines <c>tpov_0116:00f2</c> and <c>:00f7</c> are bare
    /// returns, where Curse's <c>tpov_0121:00f2</c> swaps 0 and 8) and Death Knights (docs/re/dkk-view3d.md section 5).</summary>
    public bool KeepsEgaPalette => CokColours || GtsfColours || _dir?.Game == GoldBox.Data.Games.GameProfiles.Dkk;

    /// <summary>
    /// SotSB's 8 → 0 recolour of a loaded icon, the mask kept from the load; <paramref name="b"/> is the picture's palette
    /// run (0 for DOS art: colour 8 is b + 8 and becomes b + 0, drawn).
    /// </summary>
    public static CombatPicture SotsbIcon(CombatPicture p, int b = 0) => p with
    {
        Clear = p.Clear ?? [.. p.Pixels.Select(v => v == 0)],
        Pixels = [.. p.Pixels.Select(v => v == b + 8 ? (byte)b : v)],
    };

    /// <summary>The CPIC load remap (DS:0CE2 against the identity DS:0CD2): 13 → 8, every other colour kept.</summary>
    public static byte[] MonsterColours(byte[] px) => [.. px.Select(v => v == 13 ? (byte)8 : v)];

    /// <summary>A COMSPR picture (missiles, the hit marker).</summary>
    public CombatPicture? Sprite(int id)
    {
        if (!_sprites.TryGetValue(id, out var p))
        {
            p = One(Single(_dir, "COMSPR", id, _choice, _paletteBase));
            _sprites[id] = p = p is not null && GtsfColours ? SotsbIcon(p) : p;
        }
        return p;
    }

    /// <summary>Record fields of the party icon (character-format.md; PoR head 0xBD, body 0xBE, size 0xC0, colours 0xC1–0xC6).</summary>
    public static readonly CreatureRef IconHead = CreatureField.IconHead, IconBody = CreatureField.IconBody,
        IconSize = CreatureField.IconSize, IconColours = CreatureField.IconColours;

    /// <summary>
    /// A party member's icon: the body (CBODY) with the head (CHEAD, 24 wide, 10 rows tall or 8 short) ORed into its
    /// top rows, then recoloured. The builder GAME.OVR 0x1E468 (read whole s60) loads CHEAD block 0xBD into the scratch
    /// icon slot 11 and CBODY block 0xBE into the record's slot 0xBF through 0x31C34 (name + the size letter S / T, T
    /// adding 0x40; both poses, block and block + 0x80, colour 0 see-through), then 0x1E315 merges each head picture
    /// into the body picture of the same pose: in EGA mode the packed pixel bytes are ORed and the see-through masks
    /// ANDed, so a pixel where both are drawn becomes head | body (32 head / body pairs differ from a head drawn over the
    /// body, by one or two pixels), and slot 11 is freed (0x31BBA). With its argument set the slot's two pictures are
    /// then recoloured (0x1E585–0x1E63D). **D** (DOSBox-X, the six members of save A at the start of a fight, every icon
    /// pixel equal): CHEAD/CBODY id + 64 for icon size 2 (heads 8 rows, shoulders 2 rows higher), the plain id for size
    /// 1, the head at the top, and the recolouring: the art uses the colour pairs (1, 9), (2, 10), (3, 11), (4, 12),
    /// (6, 14), (7, 15); colour byte k of 0xC1–0xC6 replaces the pair's first colour with its low nibble and the second
    /// with its high nibble. The attack pose is CBODY and CHEAD block + 0x80 (0x31D44 for both names).
    /// </summary>
    public CombatPicture? Party(EclCharacter c, bool attack)
    {
        if (AmigaParty(c, attack) is { } amiga)
            return amiga;
        int extra = (c[IconSize] == 2 ? 64 : 0) + (attack ? 128 : 0);
        // Art laid out as DOS's (Curse's Amiga CHEAD / CBODY): the DOS build and recolour on its pixels, drawn with its
        // palette; DOS when either part is not there.
        if ((Layout(_layoutBody, "CBODY", (c[IconBody] & 0x3F) + extra) ?? Layout(_layoutBody, "CBODY", c[IconBody] & 0x3F)) is var (lb, bb)
            && (Layout(_layoutHead, "CHEAD", (c[IconHead] & 0x3F) + extra) ?? Layout(_layoutHead, "CHEAD", c[IconHead] & 0x3F)) is var (lh, _))
            return Build(c, lb, lh, bb);
        var body = Cached(_body, "CBODY", (c[IconBody] & 0x3F) + extra) ?? Cached(_body, "CBODY", c[IconBody] & 0x3F);
        var head = Cached(_head, "CHEAD", (c[IconHead] & 0x3F) + extra) ?? Cached(_head, "CHEAD", c[IconHead] & 0x3F);
        return Build(c, body, head, 0);
    }

    /// <summary>A party icon part in art laid out as DOS's (not DOS itself) under the setting, with its palette start, or null.</summary>
    private (CombatPicture P, int Base)? Layout(Dictionary<int, (CombatPicture, int)?> cache, string file, int id)
    {
        if (!cache.TryGetValue(id, out var v))
        {
            v = null;
            if (_choice != PorArtChoice.Dos && _paletteBase is not null
                && _dir?.Art(file, id, _choice) is { Variant: not "dos", DosLayout: true, Frames: [{ Delay: null } p] } img
                && One((p, 0)) is { } pic)
                v = (pic, _paletteBase(img.PaletteRgb));
            cache[id] = v;
        }
        return v;
    }

    /// <summary>
    /// The DOS icon build (below) from <paramref name="body"/> and <paramref name="head"/> (DOS colour order), its
    /// colours moved to the palette run at <paramref name="b"/> (0 for DOS art).
    /// </summary>
    private CombatPicture? Build(EclCharacter c, CombatPicture? body, CombatPicture? head, int b)
    {
        if (body is null && head is null)
            return null;
        int w = 24, h = 24;
        var px = new byte[w * h];
        if (body is not null)
            Or(body, px, w, h);
        if (head is not null)
            Or(head, px, w, h);
        // The mask is the merged one (0x1E315 ANDs the masks): see-through where head and body are both colour 0.
        // The recolour (START 0x649C) changes the pixels only, so a colour byte with a zero nibble turns drawn pixels
        // into colour 0 that stay opaque: the program draws them black (run under emulation s64, IconBuildProgramTests).
        var clear = px.Select(v => v == 0).ToArray();
        if (SotsbColours || GtsfColours || CokColours && b == 0) // tpov_00f8:09ca: 8 → 0 (DS:19A4 → DS:19B4) before the colour bytes
            for (int i = 0; i < px.Length; i++)
                if (px[i] == 8)
                    px[i] = 0;
        // CoK's Amiga parts say "drawn" with bit 4 (CokAmigaArtImport.DrawnPen): black is a pen there, not see-through.
        // Their run stays off 0 although its colours are EGA's: the fight's 0 / 8 swap would turn that black grey.
        var map = ColourMap(c);
        for (int i = 0; i < px.Length; i++)
            px[i] = (byte)(b + map[px[i] & 15]);
        return new CombatPicture(w, h, px, clear);
    }

    /// <summary>
    /// A party icon from the Amiga art (docs/re/por-art-formats.md section 4 "Party icons", read in the Amiga program): the
    /// loader (hunk 22 +0x193A) takes CHEAD / CBODY block id + 0x40 for icon size 2 (the size letter T); the action
    /// picture is CBODY id + 0x80 but the same CHEAD id. The builder (hunk 16 +0x2D0) ORs the head's planes into the
    /// body's top rows (hunk 16 +0x210: indices ORed, not replaced as on DOS), then recolours both pictures through
    /// <see cref="PorAmigaArt.IconColourMap"/> with the character's colour bytes moved to pens
    /// (<see cref="PorAmigaArt.AmigaIconColours"/>). Null (the DOS icon) under Original DOS, without the pairs or the
    /// Amiga blocks.
    /// </summary>
    private CombatPicture? AmigaParty(EclCharacter c, bool attack)
    {
        if (_choice == PorArtChoice.Dos || _paletteBase is null || _dir?.AmigaIconPairs() is not { } pairs
            || PorAmigaArt.AmigaIconColours(c.Record.AsSpan(c.OffsetOf(IconColours), 6), pairs) is not { } colours)
            return null;
        int size = c[IconSize] == 2 ? 0x40 : 0;
        var body = Amiga(_amigaBody, "CBODY", (c[IconBody] & 0x3F) + size + (attack ? 0x80 : 0));
        var head = Amiga(_amigaHead, "CHEAD", (c[IconHead] & 0x3F) + size);
        if (body is not ({ Items.Count: > 0 } bp, var bb) || head is not ({ Items.Count: > 0 } hp, var hb) || bb != hb
            || bp.Width != hp.Width)
            return null;
        var px = (byte[])bp.Items[0].Clone();
        var hpx = hp.Items[0];
        for (int i = 0; i < hpx.Length && i < px.Length; i++)
            px[i] |= hpx[i];
        var map = PorAmigaArt.IconColourMap(colours, pairs);
        for (int i = 0; i < px.Length; i++)
            px[i] = map[px[i] & 15];
        return new CombatPicture(bp.Width, bp.Height, Rebase(px, bb, opaque: false));
    }

    /// <summary>A block of the chosen variant when it is not DOS (its pixels unmoved, with its palette run), else null.</summary>
    private (DaxPicture P, int Base)? Amiga(Dictionary<int, (DaxPicture P, int Base)?> cache, string file, int id)
    {
        if (!cache.TryGetValue(id, out var p))
            cache[id] = p = Single(_dir, file, id, _choice, _paletteBase) is (var pic, var b and > 0) ? (pic, b) : null;
        return p;
    }

    /// <summary>0x1E315 in EGA mode: the picture's pixel indices ORed into the top rows of <paramref name="dst"/>.</summary>
    private static void Or(CombatPicture src, byte[] dst, int w, int h)
    {
        for (int y = 0; y < src.Height && y < h; y++)
            for (int x = 0; x < src.Width && x < w; x++)
                dst[y * w + x] |= src.Pixels[y * src.Width + x];
    }

    /// <summary>The colour pairs of the party icons, in the order of the colour bytes 0xC1–0xC6 (DS:3CF5[1..6] in v1.3).</summary>
    private static readonly int[] PairLow = [1, 2, 3, 4, 6, 7];

    /// <summary>
    /// The recolouring of <see cref="Party"/>: index → index. P (the icon builder 0x1E585 and the icon editor 0x1D08E,
    /// s20): identity, then for k = 1..6 colour DS:3CF5[k] := the low nibble of byte 0xC0 + k and DS:3CF5[k] + 8 := its
    /// high nibble, a zero byte included.
    /// </summary>
    public static byte[] ColourMap(EclCharacter c)
    {
        var map = new byte[16];
        for (int i = 0; i < 16; i++)
            map[i] = (byte)i;
        for (int k = 0; k < PairLow.Length; k++)
        {
            byte b = c[IconColours + k];
            map[PairLow[k]] = (byte)(b & 15);
            map[PairLow[k] + 8] = (byte)(b >> 4);
        }
        return map;
    }

    /// <summary>
    /// Draws <paramref name="p"/> at (x, y), index 0 see-through, or the picture's own mask when it has one (the icon loader 0x31C34 reads every block with
    /// colour 0 as the see-through colour: START 0x4751's mask, set by 0x4640 where a pixel is 0; read s60), mirrored when <paramref name="mirror"/>, clipped to <paramref name="clip"/>.
    /// </summary>
    public static void Draw(IndexedFrame f, CombatPicture p, int x, int y, bool mirror, (int X0, int Y0, int X1, int Y1) clip,
        bool opaque = false)
    {
        for (int r = 0; r < p.Height; r++)
        {
            int yy = y + r;
            if (yy < clip.Y0 || yy >= clip.Y1)
                continue;
            for (int c = 0; c < p.Width; c++)
            {
                int xx = x + c;
                if (xx < clip.X0 || xx >= clip.X1)
                    continue;
                int i = r * p.Width + (mirror ? p.Width - 1 - c : c);
                byte v = p.Pixels[i];
                if (opaque || (p.Clear is { } m ? !m[i] : v != 0))
                    f[xx, yy] = v;
            }
        }
    }
}
