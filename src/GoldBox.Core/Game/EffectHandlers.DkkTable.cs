using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>How Death Knights of Krynn runs an effect id (docs/re/dkk-effects.md section 1).</summary>
public enum DkkEffectKind : byte
{
    /// <summary>The empty routine <c>tpov_0068:28df</c> and its likes.</summary>
    Empty,
    /// <summary>The routine of a CoK id (<see cref="DkkDispatchEntry.Cok"/>): CoK's port runs on the DKoK record.</summary>
    Cok,
    /// <summary>The same, but only in a fight (DS:8C4E = 5): DKoK tests it, CoK does not.</summary>
    CokInFight,
    /// <summary>DKoK's own routine (EffectHandlers.Dkk.cs, EffectHandlers.DkkDrain.cs).</summary>
    Own,
}

/// <summary>One id of DKoK's handler table: its kind and, for the CoK kinds, the CoK id whose port runs.</summary>
public readonly record struct DkkDispatchEntry(DkkEffectKind Kind, byte Cok = 0);

public sealed partial class EffectHandlers
{
    /// <summary>DKoK's handler table DS:BE7E + 4 x id, index id (0 unused), ids 1..121.</summary>
    public static readonly DkkDispatchEntry[] DkkHandlers = BuildDkkHandlers();

    /// <summary>The highest id of DKoK's table, which is also the item power (<c>tpov_0068:28e6</c>).</summary>
    public const byte DkkItemPower = 121;

    private static DkkDispatchEntry[] BuildDkkHandlers()
    {
        var t = new DkkDispatchEntry[DkkItemPower + 1]; // Empty where nothing below sets it
        foreach (byte id in (ReadOnlySpan<byte>)[1, 3, 8, 10, 11, 15, 17, 18, 20, 22, 23, 25, 27, 28, 29, 33, 36, 39, 42, 47, 49, 50,
                     54, 62, 63, 71, 72, 73, 77, 79, 85, 89, 94, 95, 96, 97, 98, 99, 103, 111, 112, 118])
            t[id] = new(DkkEffectKind.Cok, id);
        foreach (byte id in (ReadOnlySpan<byte>)[7, 26, 35, 41, 64, 69, 86, 88, 105, 114, 115])
            t[id] = new(DkkEffectKind.CokInFight, id);
        foreach (byte id in (ReadOnlySpan<byte>)[6, 31, 52, 53])
            t[id] = new(DkkEffectKind.Cok, 27);
        t[45] = new(DkkEffectKind.Cok, 8);
        t[DkkItemPower] = new(DkkEffectKind.Cok, 120);
        foreach (byte id in (ReadOnlySpan<byte>)[2, 4, 13, 21, 30, 32, 34, 37, 48, 57, 58, 59, 60, 65, 66, 67, 68, 70, 74, 75, 76, 78, 80, 81,
                     83, 84, 87, 90, 92, 93, 100, 101, 104, 106, 107, 108, 110, 117])
            t[id] = new(DkkEffectKind.Own);
        return t;
    }

    /// <summary>The handler an item's power runs (CoK DS:713C / DKoK DS:C466 set): CoK 120, DKoK 121.</summary>
    public byte ItemPowerId => Dkk ? DkkItemPower : CokItemCalls.ItemPowerHandler;

    /// <summary>DKoK's dispatch <c>tpov_00c5:0185</c>: true when the id was settled here; otherwise <paramref name="id"/>
    /// becomes the CoK id whose port <see cref="CokDispatch"/> runs.</summary>
    private bool DkkDispatch(ref byte id, EclCharacter c, byte[]? node, bool removed)
    {
        if (id is 0 or > DkkItemPower)
        {
            Diag($"DKoK effect handler {id}: outside the table DS:BE7E (ids 1..121); nothing done");
            return true;
        }
        if (id == DkkFeeblemindEffect && !DkkFeeblemindAsProgram)
        {
            if (!removed)
                CotabFeebleminded(c); // empty in the program (docs/re/original-bugs.md)
            return true;
        }
        var e = DkkHandlers[id];
        switch (e.Kind)
        {
            case DkkEffectKind.Own:
                DkkHandler(id, c, node, removed);
                return true;
            case DkkEffectKind.Cok when removed && id is 39 or 42:
                return true; // haste and slow: DKoK leaves the rate alone when they go (:0d88, :0f0d)
            case DkkEffectKind.Cok:
            case DkkEffectKind.CokInFight when InCombat:
                id = e.Cok;
                return false;
            default:
                return true;
        }
    }

    /// <summary>
    /// <c>tpov_00c5:055b</c>'s lists in the program's order. Classes 6 and 9 roll magic resistance first; a class not
    /// listed runs nothing (24, the fight begun, too: CoK's 0x52 is empty here).
    /// </summary>
    public static readonly IReadOnlyDictionary<int, byte[]> DkkClasses = new Dictionary<int, byte[]>
    {
        [1] = [0x19, 0x20, 0x25],
        [2] = [0x02, 0x40, 0x43, 0x44, 0x45, 0x4A, 0x56, 0x58],
        [3] = [0x40, 0x43, 0x44, 0x45, 0x4A, 0x56],
        [4] = [0x07, 0x1D, 0x22, 0x69, 0x6C, 0x72, 0x73, 0x75],
        [5] = [0x1C, 0x29, 0x42, 0x67, 0x5D, 0x70],
        [6] = [0x0A, 0x11, 0x14, 0x1C, 0x3B, 0x3F, 0x41, 0x47, 0x49, 0x4B, 0x4C, 0x53, 0x57, 0x62, 0x65],
        [7] = [0x03, 0x06, 0x1B, 0x1F, 0x39, 0x34, 0x35],
        [8] = [0x59],
        [9] = [0x12, 0x39, 0x3B, 0x3F, 0x47, 0x50, 0x57, 0x5C, 0x5F, 0x60, 0x61, 0x62, 0x63, 0x65, 0x74],
        [10] = [0x01, 0x07, 0x1A, 0x21, 0x24, 0x31, 0x6C, 0x76],
        [11] = [0x04, 0x08, 0x0D, 0x11, 0x1E, 0x21, 0x2D, 0x30, 0x39, 0x3C],
        [12] = [0x08, 0x0A, 0x11, 0x14, 0x21, 0x24, 0x2D, 0x30, 0x31, 0x32, 0x36, 0x39, 0x5E, 0x63],
        [14] = [0x51, 0x55, 0x4E, 0x5A, 0x64, 0x68, 0x6A],
        [15] = [0x0B, 0x15, 0x1E, 0x3D, 0x46, 0x48, 0x4F, 0x4D, 0x54],
        [16] = [0x19, 0x20, 0x25, 0x2F, 0x59],
        [17] = [0x01, 0x0B],
        [18] = [0x09, 0x27, 0x2A],
        [19] = [0x0B, 0x17],
        [20] = [0x32, 0x36],
        [21] = [0x23],
    };

    /// <summary><c>tpov_00c5:140c</c>'s ids DS:0686..0695: the first record of each leaves a creature that drops.</summary>
    public static readonly byte[] DkkDroppedEffects =
        [0x03, 0x06, 0x0B, 0x15, 0x17, 0x1B, 0x1E, 0x1F, 0x23, 0x34, 0x35, 0x4D, 0x6A, 0x6B, 0x6F, 0x76];
}
