namespace GoldBox.Core.Explore;

/// <summary>
/// PoD's EGA mode (POOL4.CFG's graphics letter E, DS:8834 = 0; docs/re/pod-art.md section 4): every art load writes its
/// remap nibbles to DS:D81E[first + i] (the module's <c>egaFallback</c>), and the loader's EGA branch (PoD <c>root:202f</c>
/// = <c>01C3:03FF</c>) builds each pixel's four planes from DS:D81E[pixel], so a 256-colour picture shows as the 16 EGA
/// colours D81E[pixel]. The text takes EGA colours directly (the glyph routine's EGA branch PoD <c>root:5827</c>: the same
/// cells as VGA in DOSBox-X). The window frame (BORDERS) through its remap equals DOSBox-X too. Colours 0..15 map to themselves (no load sets them otherwise:
/// CURSOR's remap is 0..15). Checked against DOSBox-X in EGA (PodEgaTests: slot A's welcome picture, 0 of 7,744 pixels; the 3D screen's frame cells, 0).
/// </summary>
public sealed class PodEgaTable
{
    /// <summary>
    /// DS:D81E: the EGA colour of each of the 256 colours. Before any load: 0..15 themselves (CURSOR's remap, loaded at
    /// start-up), the rest 0 (the program's BSS; not checked in DOSBox-X `[?]`).
    /// </summary>
    public byte[] Map { get; } = Enumerable.Range(0, 256).Select(i => (byte)(i < 16 ? i : 0)).ToArray();

    /// <summary>A load's remap: colour <paramref name="first"/> + i takes nibble i (<c>egaFallback</c>).</summary>
    public void Load(int first, IReadOnlyList<byte> nibbles)
    {
        for (int i = 0; i < nibbles.Count && first + i < 256; i++)
            Map[first + i] = (byte)(nibbles[i] & 0xF);
    }

    /// <summary>The frame's pixels as EGA colours (a copy).</summary>
    public IndexedFrame ToEga(IndexedFrame f)
    {
        var r = new IndexedFrame(f.Width, f.Height);
        for (int i = 0; i < f.Pixels.Length; i++)
            r.Pixels[i] = Map[f.Pixels[i]];
        return r;
    }
}
