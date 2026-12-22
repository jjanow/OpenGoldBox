using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>What the encounter draw <c>tpov_0055:046d</c> (PoD) did, for the host to draw.</summary>
/// <param name="Redrawn">The view redraw <c>tpov_010e:0000</c> ran (before the sprite).</param>
/// <param name="SpriteLoaded">The sprite was loaded (<c>tpov_0111:01f1</c>(sprite, 1)).</param>
/// <param name="SpriteDistance">The sprite drawn at this distance + 1 (<c>tpov_0111:0a91</c>), or null.</param>
/// <param name="CloseUp">The close-up picture loaded (<c>tpov_0111:01f1</c>(picture, 0)) and its frame 0 drawn at
/// (3, 3) (<c>tpov_0111:00a8</c>).</param>
public readonly record struct PodEncounterDrawResult(bool Redrawn, bool SpriteLoaded, byte? SpriteDistance, bool CloseUp);

/// <summary>
/// PoD <c>tpov_0055:046d</c>(sprite, picture, distance, var C56E): the encounter draw of SETUPMON <c>tpov_0040:02e3</c>
/// (DS:B027, DS:B028, the global byte 0x36) and APPROACH <c>tpov_0040:07a0</c> (the same after its count-down)
/// (docs/re/pod-explore.md section 15). With C56F clear and a sprite (≠ 0xFF): C56E clear → with DS:A9F2 set A9F2 := 0,
/// AE7E := 1, D91E := 1 and the view redrawn; then with $0022 ≠ 0 the sprite loaded, C56E := 1, <b>C586 := 1</b>;
/// C56E set → AE7E := 1 and the view redrawn; then in game mode 4 the sprite drawn at distance + 1. Then, with C56F
/// still clear, a close-up picture (≠ 0xFF), the distance 0 or no sprite, and game mode 4: <b>C584 := 1</b>, the
/// picture loaded, C56F := 1, its frame 0 at (3, 3), D91E := 1. These are the C584 / C586 the CALL 1 refresh tests.
/// Confirmed under emulation (<c>tools/scripts/pod_vm_control_oracle.py</c> "encounter").
/// </summary>
public static class PodEncounterDraw
{
    // PoD tpov_0055:046d the encounter draw (Run)

    public static PodEncounterDrawResult Run(EclMemory m, PodViewFlags f, byte sprite, byte picture, byte distance,
        Action redraw)
    {
        bool redrawn = false, loaded = false, closeUp = false;
        byte? at = null;
        if (!f.PictureOn && sprite != 0xFF)
        {
            if (!f.C56E)
            {
                if (m.PodA9F2 != 0)
                {
                    m.PodA9F2 = 0;
                    f.Full = true;
                    f.FrameCopy = true;
                    redraw();
                    redrawn = true;
                }
                if (m.PodGlobals[0x21] != 0)
                {
                    loaded = true;
                    f.C56E = true;
                    f.C586 = true;
                }
            }
            else
            {
                f.Full = true;
                redraw();
                redrawn = true;
            }
            if (m.GameMode == 4)
                at = (byte)(distance + 1);
        }
        if (!f.PictureOn && picture != 0xFF && (distance == 0 || sprite == 0xFF) && m.GameMode == 4)
        {
            f.PictureShown = true;
            f.LoadedPicture = picture;
            f.PictureOn = true;
            f.FrameCopy = true;
            closeUp = true;
        }
        return new(redrawn, loaded, at, closeUp);
    }
}
