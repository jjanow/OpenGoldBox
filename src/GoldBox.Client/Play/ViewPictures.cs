using GoldBox.Core.Explore;
using GoldBox.Data.Dax;
using GoldBox.Data.Por;
using GoldBox.Data.Games;

namespace GoldBox.Client.Play;

/// <summary>What the 88×88 picture window shows during an encounter or a PICTURE command.</summary>
public enum ViewPictureKind
{
    /// <summary>A <c>PIC&lt;disk&gt;</c> block (the close-up), drawn over the whole window.</summary>
    Picture,
    /// <summary>A <c>HEAD&lt;disk&gt;</c> block over rows 0–39 and a <c>BODY&lt;disk&gt;</c> block over rows 40–87: the
    /// program's head + body draw 0x2E765 (head 0x2E11E, body 0x2E13E at y + 5 rows; por-art-formats.md "The program's
    /// picture routines").</summary>
    Portrait,
    /// <summary>A <c>SPRIT&lt;disk&gt;</c> frame over the 3D view (the monster at distance 1–2).</summary>
    Sprite,
    /// <summary>A <c>SPRIT&lt;disk&gt;</c> set's first frame as Curse's frame draw <c>tpov_0110:000a</c> puts it after
    /// CLEARBOX: unmasked, at its own size, its top-left at the view box's corner (cotab-ecl.md section 5).</summary>
    SpriteSetFrame,
}

/// <summary>
/// An encounter picture request: <paramref name="Id"/> is the PIC, BODY or SPRIT block, <paramref name="Head"/> the
/// HEAD block of a portrait, <paramref name="Distance"/> the encounter distance ($6DC1), <paramref name="Disk"/> the
/// disk digit of the file names (DS:5376).
/// </summary>
public sealed record ViewPicture(ViewPictureKind Kind, int Id, int? Head, int Distance, int Disk)
{
    /// <summary>Use the fixed encounter sprite frame for the overland view.</summary>
    public bool OnOverland { get; init; }
}

/// <summary>
/// Draws <see cref="ViewPicture"/>s into the picture window from the content, in the chosen art (DOS, or a variant
/// with its own palette moved into a <see cref="ScreenPalette"/> run, DOS where the variant has no such block).
/// docs/re/ecl-format.md (SETUPMON): at distance 0 the close-up, from PIC or head + body; at distance 1–2 the sprite.
/// An animated PIC is drawn at the frame <see cref="PictureAnimation"/> picks: the later frames are XOR deltas against
/// the first (the loader 0x2E170 XORs them in, read s19; the Amiga loader does the same, hunk 19 +0x13D6). Amiga
/// timing: its program changes frames every 3000 polls of the menu wait, a speed set by the CPU (a machine artifact,
/// rule (b)), not by the stored delay; the Client uses the delay with the DOS rule. The sprite frame follows the view mode and encounter distance. Its place
/// comes from the frame's block x, y in 8-pixel units inside the window. A
/// portrait draws both parts from one variant (one palette): when the variant lacks either part, both are DOS. The
/// Amiga HEAD is 56 px wide with no position; the program blits it two cells into the window (x = 16; hunk 19 +0x113C,
/// por-art-formats.md section 3).
/// </summary>
public sealed class ViewPictures
{
    public const int Window = 88, HeadRows = 40;

    /// <summary>Where the Amiga HEAD goes in the window: column + 2 (hunk 19 +0x1158, read s41; outline matching gave 16 too).</summary>
    public const int AmigaHeadX = 16;

    private readonly IGameContent? _content;
    private readonly Dictionary<(string, int, int, int), PorArtImage?> _cache = [];
    private PorArtChoice _choice;
    private Func<byte[], int>? _paletteBase, _ownRun;

    public ViewPictures(IGameContent? content, PorArtChoice choice = PorArtChoice.Dos, Func<byte[], int>? paletteBase = null)
    {
        _content = content;
        UseArt(choice, paletteBase);
    }

    public PorArtChoice Choice => _choice;

    /// <summary>Takes the pictures from <paramref name="choice"/>'s art from now on.</summary>
    /// <param name="choice">The art setting.</param>
    /// <param name="paletteBase">Where a palette starts on the screen; null draws DOS art.</param>
    /// <param name="ownRun">Where a five-plane picture's own colours go (<see cref="ScreenPalette.PictureRun"/>); null: <paramref name="paletteBase"/>.</param>
    public void UseArt(PorArtChoice choice, Func<byte[], int>? paletteBase, Func<byte[], int>? ownRun = null)
    {
        lock (_cache)
        {
            _choice = paletteBase is null ? PorArtChoice.Dos : choice;
            _paletteBase = paletteBase;
            _ownRun = ownRun ?? paletteBase;
            _cache.Clear();
        }
    }

    /// <summary>
    /// The block in the chosen art from the file of <paramref name="disk"/> (disks 1–8: the program opens only the
    /// current disk's <c>PIC&lt;disk&gt;</c> / <c>HEAD</c> / <c>BODY</c> / <c>SPRIT</c>; a block that is not there draws
    /// nothing, PICTURE 0x159C → 0x3D0:2A, DOSBox-X s22), or null. The DOS block on that disk decides; the variant's
    /// art (the Amiga files serve every disk) is drawn in its place. With <paramref name="anyDisk"/> (the end game's
    /// FINAL, whose disk is the scene's), or a disk outside 1–8 (a hand-made module's), the first disk that has it serves.
    /// </summary>
    public PorArtImage? Find(string kind, int id, int disk, PorArtChoice? choice = null, bool anyDisk = false)
    {
        var c = choice ?? _choice;
        lock (_cache)
        {
            var key = (kind, id, (int)c, anyDisk ? -1 : disk);
            if (_cache.TryGetValue(key, out var hit))
                return hit;
            PorArtImage? img = null;
            // Gateway's loader tpov_0168:0ae6 tries the file without a disk number first (PIC.DAX holds the camp's and the loot's)
            if (_content?.Game == GameProfiles.Gtsf && _content.Picture(kind, id) is not null)
                img = _content.Art(kind, id, c);
            if (_content is not null && img is null)
                foreach (int d in anyDisk || disk is < 1 or > 8 ? new[] { disk }.Concat(Enumerable.Range(1, 8)) : [disk])
                    if (d is >= 1 and <= 8 && _content.Picture($"{kind}{d}", id) is not null
                        && (img = _content.Art($"{kind}{d}", id, c)) is not null)
                        break;
            _cache[key] = img;
            return img;
        }
    }

    /// <summary>
    /// True when the art of <paramref name="v"/> is on some disk, though perhaps not on <see cref="ViewPicture.Disk"/>
    /// (the window then shows nothing new, as the program does); false when the content lacks it altogether (the Client's
    /// stand-in text shows instead).
    /// </summary>
    public bool Exists(ViewPicture v)
    {
        bool Any(string kind, int id) => Find(kind, id, v.Disk, PorArtChoice.Dos, anyDisk: true) is not null;
        return v.Kind switch
        {
            ViewPictureKind.Picture => Any("PIC", v.Id),
            ViewPictureKind.Portrait => Any("HEAD", v.Head ?? 0) && Any("BODY", v.Id),
            _ => Any("SPRIT", v.Id),
        };
    }

    /// <summary>
    /// Draws <paramref name="v"/> into the window whose top-left pixel is (<paramref name="x"/>, <paramref name="y"/>);
    /// false (nothing drawn) when the content has no such art. <paramref name="recolour"/>: Curse's spirit, its PIC frames
    /// recoloured on each draw (DOS art; <see cref="CotabRecolouredPicture"/>).
    /// </summary>
    public bool Draw(IndexedFrame f, int x, int y, ViewPicture v, int frame = 0, CotabRecolouredPicture? recolour = null)
    {
        switch (v.Kind)
        {
            case ViewPictureKind.Picture:
            {
                if (Find("PIC", v.Id, v.Disk) is not { Frames: [var p, ..] } img)
                    return false;
                int b = Base(img);
                f.FillRect(x, y, Window, Window, (byte)b);
                var rc = recolour is { } r && r.Id == v.Id && img.LaidOutAsDos ? r : null;
                frame = rc?.PassFrame(img.Frames.Count) ?? frame; // the menu wait under $4CFF: a frame a pass
                if (frame > 0 && frame < img.Frames.Count)
                    p = Composed(p, img.Frames[frame]);
                if (rc is not null)
                    p = rc.Draw(frame, p);
                Blit(f, x, y, 0, 0, p, b, transparent: false, own: Own(img));
                return true;
            }
            case ViewPictureKind.Portrait:
            {
                var head = Find("HEAD", v.Head ?? 0, v.Disk);
                var body = Find("BODY", v.Id, v.Disk);
                if (head is null || body is null || head.Variant != body.Variant)
                {
                    head = Find("HEAD", v.Head ?? 0, v.Disk, PorArtChoice.Dos);
                    body = Find("BODY", v.Id, v.Disk, PorArtChoice.Dos);
                }
                if (head is not { Frames: [var h, ..] } || body is not { Frames: [var bd, ..] })
                    return false;
                int b = Base(head);
                f.FillRect(x, y, Window, Window, (byte)b);
                int hx = head.LaidOutAsDos ? h.X * 8 : AmigaHeadX;
                Blit(f, x, y, hx, 0, h, b, transparent: false, clipRows: HeadRows, own: Own(head));
                Blit(f, x, y, bd.X * 8, HeadRows, bd, Base(body), transparent: false, own: Own(body));
                return true;
            }
            default:
                return DrawSprite(f, x, y, v);
        }
    }

    /// <summary>
    /// The shop and temple screen's portrait (START 0x3379 case 1, 0x33BA–0x33D0; Amiga hunk 13 +0x5B5C–0x5B8A): the
    /// head and body last given to the head + body loader (DS:49FD / 49FE, Amiga hunk 32 +0xC4 / +0xC5, set only by
    /// GAME.OVR 0x79E4 / hunk 4 +0x5DC) are loaded part by part (0xFF = none; a part the files lack is not
    /// loaded) and drawn at (3, 3). Each part present is drawn; the Amiga's single head.dax and body.dax serve every
    /// disk (hunk 19 +0x1592), DOS opens the current disk's HEAD / BODY. False when neither part exists.
    /// </summary>
    public bool DrawVenuePortrait(IndexedFrame f, int x, int y, int head, int body, int disk)
    {
        bool anyDisk = _choice != PorArtChoice.Dos;
        var h = head == 255 ? null : Find("HEAD", head, disk, anyDisk: anyDisk);
        var bd = body == 255 ? null : Find("BODY", body, disk, anyDisk: anyDisk);
        if (h is not { Frames: [_, ..] })
            h = null;
        if (bd is not { Frames: [_, ..] })
            bd = null;
        if (h is null && bd is null)
            return false;
        f.FillRect(x, y, Window, Window, (byte)Base(h ?? bd!));
        if (h is { Frames: [var hf, ..] })
            Blit(f, x, y, h.LaidOutAsDos ? hf.X * 8 : AmigaHeadX, 0, hf, Base(h), transparent: false, clipRows: HeadRows, own: Own(h));
        if (bd is { Frames: [var bf, ..] })
            Blit(f, x, y, bf.X * 8, HeadRows, bf, Base(bd), transparent: false, own: Own(bd));
        return true;
    }

    private bool DrawSprite(IndexedFrame f, int x, int y, ViewPicture v)
    {
        switch (v.Kind)
        {
            case ViewPictureKind.Sprite:
            {
                if (Find("SPRIT", v.Id, v.Disk) is not { Frames.Count: > 0 } img)
                    return false;
                // The renderer 0x2E7D6 (read s60) draws frame table entry distance + 1 (2 on the overland); the loader
                // frees and zeroes the table before a new block (0x2E55D), so an entry past a DOS block's frames is nil
                // and nothing is drawn (SPRIT6 10, 67, 74, 119 and SPRIT8 113, 116 have two frames: no sprite at
                // distance 2). An entry outside 1..3 stops the program with an error line (not modelled).
                if (img.LaidOutAsDos && (v.OnOverland ? 1 : v.Distance) >= img.Frames.Count)
                    return true;
                var p = img.Frames[SpriteFrame(v.Distance, img.Frames.Count, v.OnOverland)];
                Blit(f, x, y, p.X * 8, p.Y * 8, p, Base(img), transparent: true,
                    blackenMagenta: img.LaidOutAsDos);
                return true;
            }
            case ViewPictureKind.SpriteSetFrame:
            {
                // root:2c23 with both flags 0: the plain copy of the set's first frame as the loader keeps it (no
                // mask), the frame's own cell offsets not read. The loaded pixels hold 0 where the file has the
                // outline colour 13, as in the masked draw. Seen in DOSBox-X s125 (a test script: SETUPMON 2, 2, 2,
                // a menu, CLEARBOX, a menu; 0 pixels apart; before, the outline showed as colour 13: 267 pixels).
                if (Find("SPRIT", v.Id, v.Disk) is not { Frames: [var first, ..] } img)
                    return false;
                Blit(f, x, y, 0, 0, first, Base(img), transparent: false, blackenMagenta: img.LaidOutAsDos);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The frame delays of the picture <paramref name="v"/> shows (units of 100 ms, <see cref="PictureAnimation"/>):
    /// one per frame of an animated PIC, empty otherwise.
    /// </summary>
    public IReadOnlyList<uint> Delays(ViewPicture v) =>
        v.Kind == ViewPictureKind.Picture && Find("PIC", v.Id, v.Disk) is { Frames.Count: > 1 } img
            ? [.. img.Frames.Select(p => p.Delay ?? 0)]
            : [];

    /// <summary>A later frame as the loader 0x2E170 makes it: its pixels XORed with the first frame's (item 0).</summary>
    public static DaxPicture Composed(DaxPicture first, DaxPicture delta)
    {
        if (first.Items.Count == 0 || delta.Items.Count == 0 || first.Width != delta.Width || first.Height != delta.Height)
            return delta;
        var a = first.Items[0];
        var d = delta.Items[0];
        var px = new byte[d.Length];
        for (int i = 0; i < px.Length; i++)
            px[i] = (byte)(a[i] ^ d[i]);
        return DaxPicture.Create(delta.Width, delta.Height, delta.X, delta.Y, [px], delay: delta.Delay);
    }

    /// <summary>
    /// The encounter renderer selects a one-based slot of distance + 1 in 3D, or slot 2 on the overland.
    /// Short art variants use their last available frame.
    /// </summary>
    public static int SpriteFrame(int distance, int frames, bool onOverland = false) =>
        Math.Clamp(onOverland ? 1 : distance, 0, Math.Max(0, frames - 1));

    /// <summary>
    /// Curse's big picture (<c>BIGPIC&lt;disk&gt;</c> block <paramref name="id"/>, 304 × 120) whole with its top-left at
    /// (<paramref name="x"/>, <paramref name="y"/>) (<c>root:3347</c>, unmasked); false when the content has no such block.
    /// </summary>
    /// <param name="seeThrough">Colour 13 leaves what is under it (Gateway's pictures over others, <c>tpov_0149:2e52</c>).</param>
    /// <param name="ownPlace">At the picture's own place (its column × 8, row × 8) instead.</param>
    public bool DrawBig(IndexedFrame f, int x, int y, int id, int disk, bool seeThrough = false, bool ownPlace = false)
    {
        if (Find("BIGPIC", id, disk) is not { Frames: [var p, ..] } img || p.Items.Count == 0)
            return false;
        if (ownPlace)
            (x, y) = (p.X * 8, p.Y * 8);
        int b = Base(img), own = Own(img);
        var px = p.Items[0];
        for (int r = 0; r < p.Height; r++)
            for (int c = 0; c < p.Width; c++)
                if (x + c < f.Width && y + r < f.Height && !(seeThrough && px[r * p.Width + c] == 13))
                    f[x + c, y + r] = Shown(px[r * p.Width + c], b, own);
        return true;
    }

    /// <summary>
    /// Champions' party marker on the overland (<see cref="CokOverland.MarkerCell"/>): <c>CURSOR</c> block 1 at
    /// (<paramref name="x"/>, <paramref name="y"/>), DOS's in either art (the Amiga disks hold no such file), its
    /// see-through colour left showing the map. False when the content has no such block.
    /// </summary>
    public bool DrawOverlandMarker(IndexedFrame f, int x, int y)
    {
        // Death Knights' is 8X8D1 block 204 (DS:DB89, loaded by the start-up tpov_0065), one 8 x 8 tile with the same see-through colour.
        var marker = _content?.Game == GameProfiles.Dkk ? _content.Picture("8X8D1", DkkPictures.MarkerBlock) : _content?.Picture("CURSOR", CokOverland.MarkerBlock);
        if (marker is not [{ Items: [var px, ..] } p, ..])
            return false;
        for (int r = 0; r < p.Height; r++)
            for (int c = 0; c < p.Width; c++)
                if (px[r * p.Width + c] != CokOverland.MarkerTransparent && x + c < f.Width && y + r < f.Height)
                    f[x + c, y + r] = px[r * p.Width + c];
        return true;
    }

    private int Base(PorArtImage img) => img.Variant == "dos" || _paletteBase is null ? 0 : _paletteBase(img.PaletteRgb);

    /// <summary>The run of a five-plane picture's own colours, or -1 for any other picture.</summary>
    private int Own(PorArtImage img) => img.OwnRgb is { } own && _ownRun is not null ? _ownRun(own) : -1;

    private static byte Shown(byte v, int b, int own) => own >= 0 ? PorArtImage.OnScreen(v, own) : (byte)(b + v);

    /// <summary>The first screen index of <paramref name="img"/>'s palette run (0 for DOS art).</summary>
    public int RunBase(PorArtImage img) => Base(img);

    /// <summary>
    /// Copies item 0 of <paramref name="p"/> to (<paramref name="dx"/>, <paramref name="dy"/>) inside the window at
    /// (<paramref name="x"/>, <paramref name="y"/>), its indices moved into the run at <paramref name="b"/>, at most
    /// <paramref name="clipRows"/> rows, clipped to the window. Skip source index 0 for sprites. For DOS sprites the
    /// loader changes index 13 to black after making the mask (GAME.OVR 0x2E4CE / 0x2E508).
    /// </summary>
    private static void Blit(IndexedFrame f, int x, int y, int dx, int dy, DaxPicture p, int b, bool transparent,
        int clipRows = Window, bool blackenMagenta = false, int own = -1)
    {
        if (p.Items.Count == 0)
            return;
        var px = p.Items[0];
        for (int r = 0; r < p.Height && r < clipRows; r++)
            for (int c = 0; c < p.Width; c++)
            {
                byte v = px[r * p.Width + c];
                int wx = dx + c, wy = dy + r, xx = x + wx, yy = y + wy;
                if ((transparent && v == 0) || wx < 0 || wy < 0 || wx >= Window || wy >= Window
                    || xx < 0 || yy < 0 || xx >= f.Width || yy >= f.Height)
                    continue;
                if (blackenMagenta && v == 13)
                    v = 0;
                f[xx, yy] = Shown(v, b, own);
            }
    }
}
