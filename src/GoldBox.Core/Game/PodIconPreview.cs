namespace GoldBox.Core.Game;

/// <summary>One far call of a PoD screen model: the routine, its argument words in the caller's push order and the
/// string it is given (if any).</summary>
public readonly record struct PodCall(string Routine, int[] Words, string? Text = null)
{
    public override string ToString() =>
        Routine + (Words.Length == 0 ? "" : "," + string.Join(",", Words)) + (Text is null ? "" : "," + Text);
}

/// <summary>
/// The icon editor's preview PoD <c>tpov_0075:3a62</c>(column, row, unused) (docs/re/pod-start-menu.md section 3):
/// the backdrop blit root:3727(column·3, row·0x18, 0x0C, 0x18, 0, DS:3DC0, the list DS:8836) (a 3-column, 0x18-line
/// block), then the icon PoD <c>tpov_013e @04b3</c>(column, row, 0, frame, kind) four times: kind 0x1C (the ready
/// pose) frame 0 at the column and at column + 3, kind 0x0C (the action pose) frame 0 at the column and frame 1 at
/// column + 3 (byte columns), then the screen update root:2d2d. The editor calls it at (1, 2) for the old icon and
/// (1, 4) for the new. Confirmed under emulation (<c>tools/scripts/pod_icon_preview_oracle.py</c>, 200 cases,
/// <c>PodIconPreviewTests</c>).
/// </summary>
public static class PodIconPreview
{
    public static IReadOnlyList<PodCall> Calls(byte column, byte row, int list = 0, int listSeg = 0)
    {
        byte c3 = (byte)(column + 3);
        return
        [
            new("root:3727", [column * 3, row * 0x18, 0x0C, 0x18, 0, 0x9E7, 0x3DC0, listSeg, list]),
            new("tpov_013e:04b3", [column, row, 0, 0, 0x1C]),
            new("tpov_013e:04b3", [c3, row, 0, 0, 0x1C]),
            new("tpov_013e:04b3", [column, row, 0, 0, 0x0C]),
            new("tpov_013e:04b3", [c3, row, 0, 1, 0x0C]),
            new("root:2d2d", []),
        ];
    }
}
