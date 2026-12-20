using GoldBox.Data.Pod;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// PoD Amiga art for the Client's VGA drawers (docs/re/pod-amiga-art.md section 7): the PoD Client draws DOS blocks
/// (<see cref="PodStill"/>, <see cref="PodAnimation"/>) by file name and id, with their colours in a range of the
/// 256-colour DAC. <see cref="Block(string, int)"/> gives the same kind of block built from the module's
/// <c>art/amiga</c> document (<see cref="PodAmigaArtImport"/>, format <c>amiga-32</c>) when the art choice asks for
/// the Amiga variant of the block's category, else the DOS block. A presentation choice (s193), the drawers unchanged:
/// <list type="bullet">
/// <item>The DOS block's header, sizes and colour range stay; Amiga pen p is DAC colour <c>first + p</c> and the
/// range's first 32 colours are the document's palette (8-bit to 6-bit, v &gt;&gt; 2); the rest of the range keeps
/// DOS's colours (unused). A DOS block of fewer than 32 colours (the area map's 8X8D0 202, 16 colours) stays DOS.</item>
/// <item>A see-through pixel (index <see cref="PodAmigaArtImport.Hole"/>) becomes the drawer's see-through colour:
/// 13 for the wall tiles (8X8D1, PoD <c>tpov_017e:004b</c>), 8 for the combat icons (CPIC, COMSPR, CBODY, CHEAD);
/// in an animation frame the whole frame 0's pixel (the Amiga's PIC frames after 0 are sparse); else pen 0.</item>
/// <item>A party member's CBODY and CHEAD are recoloured with the member's EGA colours 0–15 (PoD <c>root:3051</c>,
/// <c>PodMemberIcon</c>): their pens go back to the EGA colour the Amiga program's table <see cref="EgaPens"/> gives
/// them, and after the recolour <see cref="MemberPens"/> turns EGA colour c into pen <c>EgaPens[c]</c> of the range.</item>
/// <item>SPRIT (not drawn by the PoD Client) and the blocks the import left to DOS stay DOS.</item>
/// </list>
/// </summary>
public sealed class PodAmigaArtBlocks(GameModule module, Func<PorArtChoice> choice)
{
    /// <summary>
    /// The Amiga program's EGA colour → pen table (16 bytes at file offset 0x4FD16 of <c>Pools of Darkness</c>, v1.0):
    /// the CBODY / CHEAD pens are the DOS pictures' EGA colours through it (cbody 0–3, 5–12, 14, 15 one for one).
    /// </summary>
    public static ReadOnlySpan<byte> EgaPens => [0, 17, 5, 31, 25, 13, 19, 6, 4, 18, 11, 10, 28, 27, 9, 15];

    /// <summary>The wall tiles' see-through colour (8X8D1) and the combat icons' (PoD's see-through 8).</summary>
    public const byte WallSeeThrough = 13, IconSeeThrough = 8;

    private readonly Dictionary<(string, int), (byte[]? Block, bool Amiga)> _cache = [];

    /// <summary>The block (file name with its disk digit, any case) in the chosen variant: Amiga-built or DOS.</summary>
    public byte[]? Block(string file, int id) => Get(file, id).Block;

    /// <summary>Whether <see cref="Block(string, int)"/> gives the Amiga-built block for (file, id).</summary>
    public bool IsAmiga(string file, int id) => Get(file, id).Amiga;

    private (byte[]? Block, bool Amiga) Get(string file, int id)
    {
        file = file.ToUpperInvariant();
        if (!_cache.TryGetValue((file, id), out var r))
        {
            var dos = module.ArtData(file, id);
            r = (dos, false);
            var (container, bank) = ArtDocument.SplitName(file);
            container = container.ToLowerInvariant();
            if (dos is not null && container != "sprit" && module.AmigaChosen(container, choice())
                && module.Modules.File(ArtDocument.PathOf(PodAmigaArtImport.Variant, container, bank, id) + ".json") is { } p
                && ModuleJson.Read<ArtDocument>(p) is { Format: PodAmigaArtImport.Format, Frames.Count: > 0 } doc
                && Build(container, dos, doc, p) is { } amiga)
                r = (amiga, true);
            _cache[(file, id)] = r;
        }
        return r;
    }

    /// <summary>The see-through colour of a container's drawer, or null (drawn whole).</summary>
    public static byte? SeeThrough(string container) => container.ToLowerInvariant() switch
    {
        "8x8d" => WallSeeThrough,
        "cpic" or "comspr" or "cbody" or "chead" => IconSeeThrough,
        _ => null,
    };

    /// <summary>A member icon container (recoloured in EGA colours, <see cref="MemberPens"/>).</summary>
    public static bool MemberIcon(string container) => container.ToLowerInvariant() is "cbody" or "chead";

    /// <summary>
    /// The DOS block <paramref name="dos"/> with the pixels and palette of the <c>amiga-32</c> document
    /// <paramref name="doc"/> (at <paramref name="jsonPath"/>), or null when the two do not fit (sizes, frame counts, a
    /// range under 32 colours).
    /// </summary>
    public static byte[]? Build(string container, byte[] dos, ArtDocument doc, string jsonPath)
    {
        var rel = jsonPath[..^".json".Length];
        var frames = new List<byte[]>(doc.Frames!.Count);
        byte[]? palette = null;
        for (int i = 0; i < doc.Frames.Count; i++)
        {
            var path = PodArtImport.FramePath(rel, doc.Animation, i);
            if (!File.Exists(path))
                return null;
            var png = File.ReadAllBytes(path);
            var (w, h, px) = IndexedPng.Decode(png);
            if (w != doc.Frames[i].Width || h != doc.Frames[i].Height * doc.Frames[i].Items)
                return null;
            palette ??= IndexedPng.Palette(png);
            frames.Add(px);
        }
        if (palette is not { Length: >= 96 })
            return null;
        if (doc.Animation)
        {
            if (PodAnimation.TryDecode(dos) is not { } a || a.Colours.Count < 32 || a.Frames.Count != frames.Count
                || frames.Any(f => f.Length != a.Width * a.Height))
                return null;
            var first = a.Colours.First;
            var whole = new List<byte[]>(frames.Count);
            foreach (var f in frames)
            {
                var o = new byte[f.Length];
                for (int k = 0; k < f.Length; k++)
                {
                    byte p = f[k];
                    if (p == PodAmigaArtImport.Hole)
                        p = frames[0][k] == PodAmigaArtImport.Hole ? (byte)0 : frames[0][k];
                    o[k] = (byte)(first + p);
                }
                whole.Add(o);
            }
            var bas = whole[a.BaseFrame];
            var stored = whole.Select((f, i) => new PodAnimationFrame(a.Frames[i].Delay,
                i == a.BaseFrame ? f : [.. f.Select((v, k) => (byte)(v ^ bas[k]))])).ToList();
            return (a with { Colours = Colours(a.Colours, palette), Frames = stored }).Encode();
        }
        if (PodStill.TryDecode(dos) is not { } s || s.Colours.Count < 32 || frames.Count != 1
            || frames[0].Length != s.Width * s.Height * s.Items.Count)
            return null;
        var items = new List<byte[]>(s.Items.Count);
        int size = s.Width * s.Height;
        for (int i = 0; i < s.Items.Count; i++)
            items.Add(Pixels(container, frames[0].AsSpan(i * size, size), s.Colours.First));
        return (s with { Colours = Colours(s.Colours, palette), Items = items }).Encode();
    }

    /// <summary>A still's pixels: pen p → <c>first + p</c> (a member icon's pens → their EGA colour), hole → the see-through colour.</summary>
    public static byte[] Pixels(string container, ReadOnlySpan<byte> pens, int first)
    {
        var see = SeeThrough(container);
        bool member = MemberIcon(container);
        var o = new byte[pens.Length];
        for (int k = 0; k < pens.Length; k++)
        {
            byte p = pens[k];
            o[k] = p == PodAmigaArtImport.Hole ? see ?? (byte)first
                : member && Ega(p) is { } c ? c
                : (byte)(first + p);
        }
        return o;
    }

    /// <summary>The EGA colour whose pen is <paramref name="pen"/> (<see cref="EgaPens"/>), never the see-through 8; or null.</summary>
    public static byte? Ega(byte pen)
    {
        for (int c = 0; c < 16; c++)
            if (c != IconSeeThrough && EgaPens[c] == pen)
                return (byte)c;
        return null;
    }

    /// <summary>
    /// A built member icon's pixels after the recolour: EGA colour c (0–15, not the see-through 8) → pen
    /// <c>EgaPens[c]</c> of the range from <paramref name="first"/> (the Amiga's palette there).
    /// </summary>
    public static byte[] MemberPens(byte[] px, int first)
    {
        var o = (byte[])px.Clone();
        for (int k = 0; k < o.Length; k++)
            if (o[k] < 16 && o[k] != IconSeeThrough)
                o[k] = (byte)(first + EgaPens[o[k]]);
        return o;
    }

    /// <summary>The DOS colours with the first 32 of the range set to the Amiga palette (6-bit).</summary>
    private static PodColours Colours(PodColours dos, byte[] palette)
    {
        var rgb = (byte[])dos.Rgb6.Clone();
        for (int i = 0; i < 96; i++)
            rgb[i] = (byte)(palette[i] >> 2);
        return dos with { Rgb6 = rgb };
    }
}
