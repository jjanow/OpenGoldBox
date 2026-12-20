using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>How CoK runs one entry of its dispatch tables (docs/re/cok-effects.md).</summary>
public enum CokEffectKind : byte
{
    /// <summary>The ledger grades the routine reuse / reuse + CoK layout: Curse's port of its partner runs.</summary>
    Curse,
    /// <summary>A CoK variant of the Curse partner (variant / small variant), not ported yet: a <c>[?]</c> diagnostic,
    /// then Curse's port of the partner (the closest code Core has) until a lane ports the variant.</summary>
    Variant,
    /// <summary>CoK's own routine (new port / SotSB variant), not ported yet: a Missing diagnostic, nothing done.</summary>
    Own,
}

/// <summary>One entry of a CoK dispatch table: the routine (unit · 0x10000 + offset, e.g. 0x00650124 =
/// <c>tpov_0065:0124</c>), how Core runs it, and Curse's partner (an effect id for the handler table, a
/// <c>tpov_00c2</c> offset for the spell table; 0 for none).</summary>
public readonly record struct CokDispatchEntry(uint Routine, CokEffectKind Kind, ushort Curse)
{
    /// <summary>The routine as <c>tpov_XXXX:YYYY</c>.</summary>
    public string Address => $"tpov_{Routine >> 16:x4}:{Routine & 0xFFFF:x4}";
}

// CoK v1.2's effect-handler table DS:6B94 + 4·id (ids 1..120), read under emulation after its builders tpov_0065:38ea
// and tpov_00ba:58ed (tools/scripts/cok_oracle_tables.py; dispatcher GAME.OVR 0x3418C `lcall [di+6B94h]`). CoK numbers
// its effects its own way: from id 6 on many ids run the routine Curse runs under another id (CoK 57 is Curse's 0x3A,
// CoK 95..99 are Curse's 107..111), so Core maps the CoK id to Curse's before running Curse's port. A Curse id whose
// routine CoK lacks (cok-routine-ledger.md "GONE") is never reached: every CoK id goes through this table.
// [?] A Curse handler run for a mapped id still names other effects by Curse's numbers inside (FindEffect / AddEffect).
public sealed partial class EffectHandlers
{
    /// <summary>CoK's handler table, index id − 1 (ids 1..120).</summary>
    public static readonly CokDispatchEntry[] CokHandlers =
    [
        new(0x00650124, CokEffectKind.Curse, 0x01), // 1 reuse (Curse tpov_0064:0096)
        new(0x00650134, CokEffectKind.Curse, 0x02), // 2 reuse (Curse tpov_0064:00a6)
        new(0x0065016A, CokEffectKind.Variant, 0x03), // 3 variant (Curse tpov_0064:00dc)
        new(0x00BA4AB8, CokEffectKind.Own, 0x00), // 4 new port
        new(0x00653881, CokEffectKind.Own, 0x00), // 5 new port
        new(0x00BA546E, CokEffectKind.Variant, 0x80), // 6 variant (Curse tpov_00c2:5f04)
        new(0x00650208, CokEffectKind.Own, 0x00), // 7 new port
        new(0x00650344, CokEffectKind.Curse, 0x08), // 8 reuse + CoK layout (Curse tpov_0064:0224)
        new(0x00650379, CokEffectKind.Curse, 0x09), // 9 reuse + CoK layout (Curse tpov_0064:0259)
        new(0x006503AE, CokEffectKind.Curse, 0x0A), // 10 reuse (Curse tpov_0064:028e)
        new(0x006503CD, CokEffectKind.Variant, 0x0B), // 11 variant (Curse tpov_0064:02ad)
        new(0x006504B1, CokEffectKind.Curse, 0x0C), // 12 reuse (Curse tpov_0064:0367)
        new(0x006504C2, CokEffectKind.Own, 0x00), // 13 new port
        new(0x006505BC, CokEffectKind.Curse, 0x0E), // 14 reuse (Curse tpov_0064:03b5)
        new(0x006505C3, CokEffectKind.Variant, 0x0F), // 15 variant (Curse tpov_0064:03bc)
        new(0x00650625, CokEffectKind.Curse, 0x10), // 16 reuse (Curse tpov_0064:0418)
        new(0x0065062C, CokEffectKind.Variant, 0x11), // 17 small variant (Curse tpov_0064:041f)
        new(0x0065065D, CokEffectKind.Curse, 0x7C), // 18 reuse + CoK layout (Curse tpov_0064:25d0)
        new(0x00653881, CokEffectKind.Own, 0x00), // 19 new port
        new(0x00650681, CokEffectKind.Curse, 0x14), // 20 reuse (Curse tpov_0064:0480)
        new(0x006506B2, CokEffectKind.Variant, 0x15), // 21 variant (Curse tpov_0064:04b1)
        new(0x00650725, CokEffectKind.Variant, 0x16), // 22 variant (Curse tpov_0064:0517)
        new(0x006507B5, CokEffectKind.Variant, 0x17), // 23 variant (Curse tpov_0064:0583)
        new(0x00653881, CokEffectKind.Own, 0x00), // 24 new port
        new(0x006509B3, CokEffectKind.Curse, 0x19), // 25 reuse (Curse tpov_0064:06c6)
        new(0x006509E8, CokEffectKind.Variant, 0x1A), // 26 small variant (Curse tpov_0064:06fb)
        new(0x006500F7, CokEffectKind.Variant, 0x1B), // 27 variant (Curse tpov_0064:0071)
        new(0x00650A2F, CokEffectKind.Variant, 0x1C), // 28 variant (Curse tpov_0064:073f)
        new(0x00650AB8, CokEffectKind.Curse, 0x1D), // 29 reuse (Curse tpov_0064:07c0)
        new(0x00650AE0, CokEffectKind.Variant, 0x1E), // 30 variant (Curse tpov_0064:07e8)
        new(0x006500F7, CokEffectKind.Variant, 0x1F), // 31 variant (Curse tpov_0064:0071)
        new(0x00650BC9, CokEffectKind.Own, 0x00), // 32 new port
        new(0x00650CF0, CokEffectKind.Variant, 0x21), // 33 small variant (Curse tpov_0064:0951)
        new(0x00650D19, CokEffectKind.Variant, 0x22), // 34 variant (Curse tpov_0064:0974)
        new(0x00650D7C, CokEffectKind.Variant, 0x23), // 35 variant (Curse tpov_0064:09d9)
        new(0x00650F3F, CokEffectKind.Curse, 0x24), // 36 reuse (Curse tpov_0064:0b6f)
        new(0x00650F50, CokEffectKind.Variant, 0x25), // 37 small variant (Curse tpov_0064:0b80)
        new(0x006504B1, CokEffectKind.Curse, 0x26), // 38 reuse (Curse tpov_0064:0367)
        new(0x00650F78, CokEffectKind.Variant, 0x27), // 39 variant (Curse tpov_0064:0ba5)
        new(0x00650FF7, CokEffectKind.Variant, 0x28), // 40 variant (Curse tpov_0064:0c1d)
        new(0x00651412, CokEffectKind.Variant, 0x29), // 41 variant (Curse tpov_0064:0fe0)
        new(0x0065144C, CokEffectKind.Curse, 0x2A), // 42 reuse (Curse tpov_0064:101b)
        new(0x00651469, CokEffectKind.Variant, 0x2B), // 43 variant (Curse tpov_0064:1038)
        new(0x00651504, CokEffectKind.Variant, 0x2C), // 44 variant (Curse tpov_0064:10c2)
        new(0x00650344, CokEffectKind.Curse, 0x2D), // 45 reuse + CoK layout (Curse tpov_0064:0224)
        new(0x00650379, CokEffectKind.Curse, 0x2E), // 46 reuse + CoK layout (Curse tpov_0064:0259)
        new(0x006515A3, CokEffectKind.Variant, 0x30), // 47 variant (Curse tpov_0064:11a2)
        new(0x006515CD, CokEffectKind.Own, 0x00), // 48 new port
        new(0x006516EF, CokEffectKind.Variant, 0x31), // 49 variant (Curse tpov_0064:11c9)
        new(0x0065173A, CokEffectKind.Curse, 0x32), // 50 reuse (Curse tpov_0064:1212)
        new(0x006500F7, CokEffectKind.Variant, 0x33), // 51 variant (Curse tpov_0064:0071)
        new(0x006500F7, CokEffectKind.Variant, 0x34), // 52 variant (Curse tpov_0064:0071)
        new(0x006500F7, CokEffectKind.Variant, 0x35), // 53 variant (Curse tpov_0064:0071)
        new(0x0065176B, CokEffectKind.Curse, 0x36), // 54 reuse (Curse tpov_0064:1243)
        new(0x0065179C, CokEffectKind.Curse, 0x37), // 55 reuse (Curse tpov_0064:1274)
        new(0x006517A3, CokEffectKind.Variant, 0x38), // 56 variant (Curse tpov_0064:127b)
        new(0x006517C6, CokEffectKind.Variant, 0x3A), // 57 variant (Curse tpov_0064:129a)
        new(0x006517EA, CokEffectKind.Own, 0x00), // 58 new port
        new(0x00651891, CokEffectKind.Variant, 0x3B), // 59 variant (Curse tpov_0064:12ba)
        new(0x006518B9, CokEffectKind.Own, 0x00), // 60 new port
        new(0x00651A72, CokEffectKind.Curse, 0x3D), // 61 reuse + CoK layout (Curse tpov_0064:132b)
        new(0x00651ACD, CokEffectKind.Variant, 0x3E), // 62 variant (Curse tpov_0064:1386)
        new(0x00651B18, CokEffectKind.Variant, 0x3F), // 63 small variant (Curse tpov_0064:13ca)
        new(0x00651C21, CokEffectKind.Variant, 0x41), // 64 variant (Curse tpov_0064:1534)
        new(0x00651C34, CokEffectKind.Variant, 0x42), // 65 variant (Curse tpov_0064:1548)
        new(0x00651C54, CokEffectKind.Own, 0x00), // 66 new port
        new(0x00651DC5, CokEffectKind.Own, 0x00), // 67 new port
        new(0x00651F97, CokEffectKind.Own, 0x00), // 68 new port
        new(0x0065200B, CokEffectKind.Variant, 0x46), // 69 variant (Curse tpov_0064:1671)
        new(0x00652037, CokEffectKind.Own, 0x00), // 70 new port
        new(0x006523A4, CokEffectKind.Own, 0x00), // 71 SotSB variant
        new(0x006524F4, CokEffectKind.Own, 0x00), // 72 SotSB variant
        new(0x00652665, CokEffectKind.Variant, 0x49), // 73 variant (Curse tpov_0064:16d2)
        new(0x006526A5, CokEffectKind.Variant, 0x4A), // 74 variant (Curse tpov_0064:170e)
        new(0x006526BF, CokEffectKind.Variant, 0x4B), // 75 variant (Curse tpov_0064:171a)
        new(0x0065272A, CokEffectKind.Own, 0x00), // 76 new port
        new(0x006529D5, CokEffectKind.Variant, 0x4D), // 77 variant (Curse tpov_0064:17b3)
        new(0x00BA4DC2, CokEffectKind.Variant, 0x56), // 78 variant (Curse tpov_00c2:5bee)
        new(0x00652B5F, CokEffectKind.Own, 0x00), // 79 new port
        new(0x00652CAD, CokEffectKind.Variant, 0x5B), // 80 variant (Curse tpov_0064:1ab9)
        new(0x00653009, CokEffectKind.Variant, 0x4E), // 81 variant (Curse tpov_0064:18d9)
        new(0x0065303C, CokEffectKind.Own, 0x00), // 82 new port
        new(0x00BA546E, CokEffectKind.Variant, 0x80), // 83 variant (Curse tpov_00c2:5f04)
        new(0x00BA4EEA, CokEffectKind.Own, 0x00), // 84 new port
        new(0x00BA50CF, CokEffectKind.Variant, 0x58), // 85 variant (Curse tpov_00c2:5a5d)
        new(0x006531BC, CokEffectKind.Variant, 0x4F), // 86 variant (Curse tpov_0064:1919)
        new(0x006531CF, CokEffectKind.Variant, 0x50), // 87 variant (Curse tpov_0064:194c)
        new(0x006531E2, CokEffectKind.Variant, 0x43), // 88 variant (Curse tpov_0064:155c)
        new(0x0065320F, CokEffectKind.Curse, 0x59), // 89 reuse (Curse tpov_0064:1a55)
        new(0x00BA5227, CokEffectKind.Variant, 0x5A), // 90 variant (Curse tpov_00c2:5d24)
        new(0x00653258, CokEffectKind.Variant, 0x5D), // 91 variant (Curse tpov_0064:1d98)
        new(0x00653881, CokEffectKind.Own, 0x00), // 92 new port
        new(0x0065325F, CokEffectKind.Variant, 0x5E), // 93 small variant (Curse tpov_0064:1db2)
        new(0x006532A8, CokEffectKind.Variant, 0x61), // 94 variant (Curse tpov_0064:1e42)
        new(0x00653328, CokEffectKind.Curse, 0x6B), // 95 reuse + CoK layout (Curse tpov_0064:216b)
        new(0x0065334C, CokEffectKind.Curse, 0x6C), // 96 reuse + CoK layout (Curse tpov_0064:218f)
        new(0x00653361, CokEffectKind.Curse, 0x6D), // 97 reuse + CoK layout (Curse tpov_0064:21a4)
        new(0x0065336F, CokEffectKind.Curse, 0x6E), // 98 reuse + CoK layout (Curse tpov_0064:21b2)
        new(0x00653386, CokEffectKind.Curse, 0x6F), // 99 reuse + CoK layout (Curse tpov_0064:21c9)
        new(0x006533A7, CokEffectKind.Variant, 0x73), // 100 small variant (Curse tpov_0064:2260)
        new(0x00653406, CokEffectKind.Variant, 0x75), // 101 small variant (Curse tpov_0064:22f9)
        new(0x00653449, CokEffectKind.Variant, 0x76), // 102 variant (Curse tpov_0064:233c)
        new(0x00653450, CokEffectKind.Variant, 0x77), // 103 variant (Curse tpov_0064:2356)
        new(0x00BA546E, CokEffectKind.Variant, 0x80), // 104 variant (Curse tpov_00c2:5f04)
        new(0x0065349C, CokEffectKind.Variant, 0x86), // 105 small variant (Curse tpov_0064:277c)
        new(0x006534DB, CokEffectKind.Variant, 0x88), // 106 variant (Curse tpov_0064:27cc)
        new(0x006534F9, CokEffectKind.Variant, 0x89), // 107 variant (Curse tpov_0064:27e0)
        new(0x00653619, CokEffectKind.Variant, 0x8A), // 108 variant (Curse tpov_0064:28d0)
        new(0x0065363C, CokEffectKind.Own, 0x00), // 109 new port
        new(0x00653643, CokEffectKind.Variant, 0x8D), // 110 variant (Curse tpov_0064:28ef)
        new(0x00653692, CokEffectKind.Variant, 0x8E), // 111 small variant (Curse tpov_0064:2932)
        new(0x006536E1, CokEffectKind.Variant, 0x8F), // 112 variant (Curse tpov_0064:2975)
        new(0x00653768, CokEffectKind.Curse, 0x05), // 113 reuse (Curse tpov_0064:2ad1)
        new(0x0065376F, CokEffectKind.Variant, 0x04), // 114 variant (Curse tpov_0064:015f)
        new(0x006537B0, CokEffectKind.Variant, 0x12), // 115 variant (Curse tpov_0064:044a)
        new(0x006537E8, CokEffectKind.Own, 0x00), // 116 new port
        new(0x006537FC, CokEffectKind.Own, 0x00), // 117 new port
        new(0x0065386A, CokEffectKind.Own, 0x00), // 118 new port
        new(0x00653876, CokEffectKind.Own, 0x00), // 119 new port
        new(0x00653888, CokEffectKind.Variant, 0x93), // 120 variant (Curse tpov_0064:26d3)
    ];

    /// <summary>
    /// <c>tpov_00db:01e9</c>'s dispatch on CoK (GAME.OVR 0x3418C): true when the id was settled here (no entry, CoK's
    /// own routine); otherwise <paramref name="id"/> becomes the Curse id whose port runs.
    /// </summary>
    private bool CokDispatch(ref byte id, EclCharacter c, byte[]? node, bool removed)
    {
        if (id is 0 or > 120)
        {
            Diag($"CoK effect handler {id}: outside the table DS:6B94 (ids 1..120); nothing done");
            return true;
        }
        var e = CokHandlers[id - 1];
        switch (e.Kind)
        {
            case CokEffectKind.Own:
                CokEffectOwn(id, e);
                return true;
            case CokEffectKind.Variant:
                Diag($"[?] CoK effect handler {id} ({e.Address}): a CoK variant not ported; Curse's handler {e.Curse} runs");
                break;
        }
        if (e.Curse == 0)
            return true;
        id = (byte)e.Curse;
        return false;
    }

    /// <summary>CoK's own handlers (<see cref="CokEffectKind.Own"/>): each a named stub until its lane ports it.</summary>
    private void CokEffectOwn(byte id, CokDispatchEntry e)
    {
        switch (e.Routine)
        {
            case 0x00650208: CokEffect_00650208(id); return;
            case 0x006504C2: CokEffect_006504C2(id); return;
            case 0x00650BC9: CokEffect_00650BC9(id); return;
            case 0x006515CD: CokEffect_006515CD(id); return;
            case 0x006517EA: CokEffect_006517EA(id); return;
            case 0x006518B9: CokEffect_006518B9(id); return;
            case 0x00651C54: CokEffect_00651C54(id); return;
            case 0x00651DC5: CokEffect_00651DC5(id); return;
            case 0x00651F97: CokEffect_00651F97(id); return;
            case 0x00652037: CokEffect_00652037(id); return;
            case 0x006523A4: CokEffect_006523A4(id); return;
            case 0x006524F4: CokEffect_006524F4(id); return;
            case 0x0065272A: CokEffect_0065272A(id); return;
            case 0x00652B5F: CokEffect_00652B5F(id); return;
            case 0x0065303C: CokEffect_0065303C(id); return;
            case 0x0065363C: CokEffect_0065363C(id); return;
            case 0x006537E8: CokEffect_006537E8(id); return;
            case 0x006537FC: CokEffect_006537FC(id); return;
            case 0x0065386A: CokEffect_0065386A(id); return;
            case 0x00653876: CokEffect_00653876(id); return;
            case 0x00653881: CokEffect_00653881(id); return;
            case 0x00BA4AB8: CokEffect_00BA4AB8(id); return;
            case 0x00BA4EEA: CokEffect_00BA4EEA(id); return;
            default:
                Diag($"Missing: CoK effect handler {id} ({e.Address}) has no stub");
                return;
        }
    }

    private void CokEffectMissing(byte id, string address) =>
        Diag($"Missing: CoK effect handler {id} ({address}): CoK's own routine, not ported [?]; nothing done");

    /// <summary><c>tpov_0065:0208</c> (CoK effect id 7): not ported [?].</summary>
    private void CokEffect_00650208(byte id) => CokEffectMissing(id, "tpov_0065:0208");

    /// <summary><c>tpov_0065:04c2</c> (CoK effect id 13): not ported [?].</summary>
    private void CokEffect_006504C2(byte id) => CokEffectMissing(id, "tpov_0065:04c2");

    /// <summary><c>tpov_0065:0bc9</c> (CoK effect id 32): not ported [?].</summary>
    private void CokEffect_00650BC9(byte id) => CokEffectMissing(id, "tpov_0065:0bc9");

    /// <summary><c>tpov_0065:15cd</c> (CoK effect id 48): not ported [?].</summary>
    private void CokEffect_006515CD(byte id) => CokEffectMissing(id, "tpov_0065:15cd");

    /// <summary><c>tpov_0065:17ea</c> (CoK effect id 58): not ported [?].</summary>
    private void CokEffect_006517EA(byte id) => CokEffectMissing(id, "tpov_0065:17ea");

    /// <summary><c>tpov_0065:18b9</c> (CoK effect id 60): not ported [?].</summary>
    private void CokEffect_006518B9(byte id) => CokEffectMissing(id, "tpov_0065:18b9");

    /// <summary><c>tpov_0065:1c54</c> (CoK effect id 66): not ported [?].</summary>
    private void CokEffect_00651C54(byte id) => CokEffectMissing(id, "tpov_0065:1c54");

    /// <summary><c>tpov_0065:1dc5</c> (CoK effect id 67): not ported [?].</summary>
    private void CokEffect_00651DC5(byte id) => CokEffectMissing(id, "tpov_0065:1dc5");

    /// <summary><c>tpov_0065:1f97</c> (CoK effect id 68): not ported [?].</summary>
    private void CokEffect_00651F97(byte id) => CokEffectMissing(id, "tpov_0065:1f97");

    /// <summary><c>tpov_0065:2037</c> (CoK effect id 70): not ported [?].</summary>
    private void CokEffect_00652037(byte id) => CokEffectMissing(id, "tpov_0065:2037");

    /// <summary><c>tpov_0065:23a4</c> (CoK effect id 71): not ported [?].</summary>
    private void CokEffect_006523A4(byte id) => CokEffectMissing(id, "tpov_0065:23a4");

    /// <summary><c>tpov_0065:24f4</c> (CoK effect id 72): not ported [?].</summary>
    private void CokEffect_006524F4(byte id) => CokEffectMissing(id, "tpov_0065:24f4");

    /// <summary><c>tpov_0065:272a</c> (CoK effect id 76): not ported [?].</summary>
    private void CokEffect_0065272A(byte id) => CokEffectMissing(id, "tpov_0065:272a");

    /// <summary><c>tpov_0065:2b5f</c> (CoK effect id 79): not ported [?].</summary>
    private void CokEffect_00652B5F(byte id) => CokEffectMissing(id, "tpov_0065:2b5f");

    /// <summary><c>tpov_0065:303c</c> (CoK effect id 82): not ported [?].</summary>
    private void CokEffect_0065303C(byte id) => CokEffectMissing(id, "tpov_0065:303c");

    /// <summary><c>tpov_0065:363c</c> (CoK effect id 109): not ported [?].</summary>
    private void CokEffect_0065363C(byte id) => CokEffectMissing(id, "tpov_0065:363c");

    /// <summary><c>tpov_0065:37e8</c> (CoK effect id 116): not ported [?].</summary>
    private void CokEffect_006537E8(byte id) => CokEffectMissing(id, "tpov_0065:37e8");

    /// <summary><c>tpov_0065:37fc</c> (CoK effect id 117): not ported [?].</summary>
    private void CokEffect_006537FC(byte id) => CokEffectMissing(id, "tpov_0065:37fc");

    /// <summary><c>tpov_0065:386a</c> (CoK effect id 118): not ported [?].</summary>
    private void CokEffect_0065386A(byte id) => CokEffectMissing(id, "tpov_0065:386a");

    /// <summary><c>tpov_0065:3876</c> (CoK effect id 119): not ported [?].</summary>
    private void CokEffect_00653876(byte id) => CokEffectMissing(id, "tpov_0065:3876");

    /// <summary><c>tpov_0065:3881</c> (CoK effect ids 5, 19, 24, 92): not ported [?].</summary>
    private void CokEffect_00653881(byte id) => CokEffectMissing(id, "tpov_0065:3881");

    /// <summary><c>tpov_00ba:4ab8</c> (CoK effect id 4): not ported [?].</summary>
    private void CokEffect_00BA4AB8(byte id) => CokEffectMissing(id, "tpov_00ba:4ab8");

    /// <summary><c>tpov_00ba:4eea</c> (CoK effect id 84): not ported [?].</summary>
    private void CokEffect_00BA4EEA(byte id) => CokEffectMissing(id, "tpov_00ba:4eea");

}
