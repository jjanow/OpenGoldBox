namespace GoldBox.Core.Game;

/// <summary>One drawing call of a PoD screen model: the routine, its byte arguments in the caller's push order, and
/// the string for a text draw.</summary>
public readonly record struct PodDraw(string Kind, byte[] Args, string? Text = null)
{
    public override string ToString() => Kind + "," + string.Join(",", Args) + (Text is null ? "" : "," + Text);
}

/// <summary>
/// Modify's field drawing, PoD <c>tpov_0075:2526</c>(lit) (docs/re/pod-start-menu.md section 4): fields 0..5 the
/// ability line PoD <c>tpov_00aa @0ae5</c>(field, lit); 7 the hit points PoD <c>tpov_00ec @0baa</c>(record, 0x1F, 3,
/// lit, 0); 6 the name: lit, the row blanked from column 1 for length + 1 cells (root:4afb(length + 1, 1, 0, 1)), the
/// name at column 1 row 1 in colour 13, then the character under the cursor (record byte <c>cursor</c>, a space shown
/// as CS:2524 '%') at its column in colour 15; unlit, the name in colour 10. Any other field draws nothing.
/// Confirmed by <c>tools/scripts/pod_modify_field_oracle.py</c> (<c>PodModifyFieldTests</c>).
/// </summary>
public static class PodModifyField
{
    public static IReadOnlyList<PodDraw> Draw(int field, bool lit, byte[] record, int cursor)
    {
        byte l = (byte)(lit ? 1 : 0);
        if (field is >= 0 and <= 5)
            return [new PodDraw("ability", [(byte)field, l])];
        if (field == 7)
            return [new PodDraw("hp", [0x1F, 3, l, 0])];
        if (field != 6)
            return [];
        string name = System.Text.Encoding.Latin1.GetString(record, 1, record[0]);
        if (!lit)
            return [new PodDraw("text", [1, 1, 10, 0], name)];
        byte at = record[cursor];
        string glyph = at == 0x20 ? "%" : System.Text.Encoding.Latin1.GetString([at]);
        return
        [
            new PodDraw("blank", [(byte)(record[0] + 1), 1, 0, 1]),
            new PodDraw("text", [1, 1, 13, 0], name),
            new PodDraw("text", [(byte)cursor, 1, 15, 0], glyph),
        ];
    }
}
