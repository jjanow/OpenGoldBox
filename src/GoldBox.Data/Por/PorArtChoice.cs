using GoldBox.Data.Dax;

namespace GoldBox.Data.Por;

/// <summary>
/// Which art the player picked (PLAN §4.3): the original DOS art, the module's per-category mix ("Best",
/// <c>module.json</c> <c>art.defaults</c>), or the Amiga art wherever the module has it. Every choice falls back to DOS
/// where the chosen variant has no such asset.
/// </summary>
public enum PorArtChoice
{
    Dos,
    Best,
    Amiga,
}

/// <summary>
/// One art asset in the variant that was found: its frames (colour indices, as <see cref="DaxPicture"/>) and the
/// 16-colour palette they index (RGB triplets; the standard EGA colours for DOS art, the program's table for Amiga
/// art). An Amiga asset keeps its own shape: frame sizes and counts can differ from the DOS asset
/// (docs/re/por-art-formats.md §3, §6).
/// </summary>
/// <param name="DosLayout">
/// The frames are laid out as the DOS block (<see cref="Module.ArtDocument.Layout"/> <c>dos</c>: Curse's Amiga art), so
/// they are drawn as DOS art is, with <see cref="PaletteRgb"/>; always true for DOS art.
/// </param>
public sealed record PorArtImage(string Variant, IReadOnlyList<DaxPicture> Frames, byte[] PaletteRgb, bool DosLayout = false)
{
    /// <summary>Whether the frames are drawn the DOS way (DOS art, or a variant laid out as DOS's).</summary>
    public bool LaidOutAsDos => DosLayout || Variant == "dos";

    /// <summary>
    /// Gateway's five-plane pictures: the picture's own colours for its indices 16–31 (RGB triplets, <see cref="DaxPicture.OwnColours"/>), or null.
    /// Its indices 0–15 are the EGA colours (<see cref="PaletteRgb"/>), so whoever draws it moves only 16–31 (<see cref="OnScreen"/>).
    /// </summary>
    public byte[]? OwnRgb { get; init; }

    /// <summary><see cref="PaletteRgb"/>, with <see cref="OwnRgb"/> after it: every colour the pixels index.</summary>
    public byte[] AllRgb => OwnRgb is { } own ? [.. PaletteRgb, .. own] : PaletteRgb;

    /// <summary>DOS art: the EGA colours and what the frames bring of their own.</summary>
    public static PorArtImage Dos(IReadOnlyList<DaxPicture> frames) =>
        new("dos", frames, Module.IndexedPng.EgaPalette) { OwnRgb = frames.Select(f => f.OwnColours).FirstOrDefault(c => c is not null) };

    /// <summary>The screen index of pixel <paramref name="v"/> with the picture's own colours at <paramref name="run"/>.</summary>
    public static byte OnScreen(byte v, int run) => v < 16 ? v : (byte)(run + v - 16);

    /// <summary>The pixels with the own colours at <paramref name="run"/> (the array itself when it holds none).</summary>
    public static byte[] OnScreen(byte[] px, int run) => Array.Exists(px, v => v >= 16) ? Array.ConvertAll(px, v => OnScreen(v, run)) : px;
}
