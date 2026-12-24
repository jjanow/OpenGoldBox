namespace GoldBox.Core.Ecl;

/// <summary>
/// Gateway to the Savage Frontier's $7C00 view where it differs from Curse's (docs/re/gtsf-scripts.md section 4; reader
/// <c>tpov_0053:087e</c>, writer <c>:0c08</c>). Every other offset runs Curse's cases.
/// </summary>
public sealed partial class EclMemory
{
    /// <summary>DS:038E: the class column (record 0x109 + n, old levels 0x111 + n) of view offsets 0xC9–0xD0.</summary>
    private static ReadOnlySpan<byte> GtsfClassColumns => [5, 0, 6, 2, 7, 1, 3, 4];

    private static bool GtsfViewReads(int k) => k is (>= 0x14 and <= 0x19) or (>= 0x20 and <= 0x70) or 0xC5 or 0xC7 or (>= 0xC9 and <= 0xD0);

    private bool TryRedirectReadGtsf(ushort a, int k, out ushort v)
    {
        v = 0;
        if (CurrentCharacter(a) is not { } c)
            return false;
        v = k switch
        {
            <= 0x19 => c[0x11 + 2 * (k - 0x14)],
            <= 0x70 => c[k - 2],
            0xC5 or 0xC7 => c.Word(0xFB + (k - 0xBB)),
            _ => (ushort)(CotabSecondClassActive(c) * (sbyte)c[0x111 + GtsfClassColumns[k - 0xC9]]
                + (sbyte)c[0x109 + GtsfClassColumns[k - 0xC9]]),
        };
        return true;
    }

    private static bool GtsfViewWrites(int k) => k is (>= 0x20 and <= 0x70) or 0xC5 or 0xC7 or 0x100;

    private void WriteSideEffectsGtsf(ushort a, int k, ushort value)
    {
        if (k == 0x100 && value == 0)
            Ds84D2 = true; // DS:9E7A := 1 (arms LOADCHAR's removal with DS:9E7B)
        if (CurrentCharacter(a) is not { } c)
            return;
        switch (k)
        {
            case <= 0x70:
                SetRecordCell(c, a, k - 2, value); // Curse: k - 1
                return;
            case 0xC5 or 0xC7:
                SetRecordWord(c, a, 0xFB + (k - 0xBB), value);
                return;
        }
        if (value >= 0x80)
            SetRecordByte(c, a, 0x196, 0);
        int? status = (value & 0x7F) switch { 1 => 0, 2 => 8, 3 => 6, 4 => 5, 5 => 4, 6 => 3, 7 => 7, _ => null };
        if (status is { } s)
            SetRecordByte(c, a, 0x195, (byte)s); // for a value below 0x80 too
    }
}
