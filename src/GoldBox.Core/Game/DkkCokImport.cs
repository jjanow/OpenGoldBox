using System.Buffers.Binary;
using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Death Knights of Krynn v1.10's import of a Champions of Krynn character: the load <c>tpov_005a:10d7</c> with DS:C468 = 0
/// (docs/re/dkk-cok-import.md), on our joined record (<see cref="DkkRecord"/>). The 409-byte record is copied field block by
/// field block, a caster part made unless the class is fighter, thief or fighter / thief, the age brought under its race's cap,
/// every item taken but seven types, every effect taken; then the three recalculations every load runs. Spell ids are copied as
/// they are. Oracle: <c>tools/scripts/dkk_import_oracle.py</c>; the program's own import of Champions' shipped party:
/// <c>tests/fixtures-private/dkk/dosbox-v1.10/import</c>.
/// </summary>
public static class DkkCokImport
{
    /// <summary>Champions' record (<c>.SAV</c>, <c>.WHO</c>), an item (<c>.STF</c>) and an effect (<c>.SFX</c>).</summary>
    public const int CokSize = 0x199, ItemSize = 0x3F, EffectSize = 9;

    /// <summary>The ten copies to the 216-byte record (<c>:1266</c>-<c>:1371</c>): Champions' offset, ours, bytes.</summary>
    public static readonly (int From, int To, int Count)[] Moves =
    [
        (0x000, 0x00, 0x1E), (0x058, 0x1E, 0x0B), (0x0CF, 0x29, 0x08), (0x0DA, 0x31, 0x0C), (0x0F3, 0x3F, 0x27),
        (0x11A, 0x6B, 0x02), (0x130, 0x6D, 0x03), (0x135, 0x70, 0x0C), (0x142, 0x7C, 0x46), (0x188, 0xC7, 0x11),
    ];

    /// <summary>The copies to the caster part: memorised spells, known spells, four slot lists of five levels (of eight here).</summary>
    public static readonly (int From, int To, int Count)[] CasterMoves =
    [
        (0x01E, 0x00, 0x3A), (0x063, 0x4A, 0x6B),
        (0x11C, 0xBC, 5), (0x121, 0xC4, 5), (0x126, 0xCC, 5), (0x12B, 0xD4, 5),
    ];

    /// <summary>The item types (item byte 0x2E) left behind, the set CS:10B7.</summary>
    public static readonly IReadOnlyList<byte> DroppedItemTypes = [42, 47, 58, 60, 63, 69, 72];

    /// <summary>Champions' NPC byte.</summary>
    public const int CokNpcByte = 0xE7;

    /// <summary>The bank's balance of a Champions save: file bytes 0x267 and 0x268 (its word cell $4C33), which the save import
    /// <c>tpov_005a:1ef0</c> puts in the byte cells $4C33 and $4C34 (the vault's steel, <c>:2e1d</c>).</summary>
    public const int BankFileOffset = 0x267;
    public const ushort BankCell = 0x4C33;

    /// <summary>The converted record alone, no list attached and nothing recalculated. A short record leaves zeroes.</summary>
    public static byte[] Record(ReadOnlySpan<byte> cok)
    {
        Span<byte> src = stackalloc byte[CokSize];
        src.Clear();
        cok[..Math.Min(cok.Length, CokSize)].CopyTo(src);
        var r = new byte[DkkRecord.Size];
        foreach (var (from, to, count) in Moves)
            src.Slice(from, count).CopyTo(r.AsSpan(to));
        // the lists' heads, the fight's block, the next member and the caster pointer (:1376-:13b8)
        foreach (int pointer in (int[])[0x7D, 0x3A, 0xBD, 0xB9, DkkRecord.CasterPointer])
            r.AsSpan(pointer, 4).Clear();
        if (r[0x21] is not (2 or 6 or 0x0E)) // :13bd
        {
            DkkRecord.SetCaster(r, true);
            foreach (var (from, to, count) in CasterMoves)
                src.Slice(from, count).CopyTo(r.AsSpan(DkkRecord.CharacterSize + to));
        }
        var age = r.AsSpan(0x26, 2);
        BinaryPrimitives.WriteUInt16LittleEndian(age, Age(r[0x20], BinaryPrimitives.ReadUInt16LittleEndian(age)));
        return r;
    }

    /// <summary>The age after the import (<c>:14aa</c>): elves at most 1,200, half-elves 200, dwarves 300, humans 50; a kender above
    /// 199 becomes 70.</summary>
    public static ushort Age(byte race, ushort age) => race switch
    {
        0 or 1 => Math.Min(age, (ushort)1200),
        2 => Math.Min(age, (ushort)200),
        3 or 4 => Math.Min(age, (ushort)300),
        5 => age > 199 ? (ushort)70 : age,
        6 => Math.Min(age, (ushort)50),
        _ => age,
    };

    /// <summary>The whole load: <see cref="Record"/>, the items of <paramref name="stf"/> but the dropped types, the effects of
    /// <paramref name="sfx"/> (null: no file), then <paramref name="recalculate"/> (<see cref="Recalculations"/>; null: the record
    /// keeps the copied values).</summary>
    public static EclCharacter Import(ReadOnlySpan<byte> cok, byte[]? stf, byte[]? sfx, Action<EclCharacter>? recalculate)
    {
        var c = new EclCharacter(Record(cok), DkkRecord.Size);
        foreach (var item in Whole(stf, ItemSize, 0x2A))
            if (!DroppedItemTypes.Contains(item[0x2E]))
                c.Items.Add(item);
        c.Effects.AddRange(Whole(sfx, EffectSize, 5));
        recalculate?.Invoke(c);
        return c;
    }

    /// <summary>The load's last three calls in the program's order: the statistics <c>tpov_00cf:0e46</c>, the strength
    /// <c>tpov_00c5:16d8(0)</c>, the class values <c>tpov_00e5:050b</c>.</summary>
    public static Action<EclCharacter> Recalculations(CokRecalc recalc) => c =>
    {
        recalc.Stat(c);
        CokAbilities.Recalculate(0, c);
        recalc.Class(c);
    };

    /// <summary>The same from the steps the game host attached to <paramref name="vm"/>; null when one is missing.</summary>
    public static Action<EclCharacter>? Recalculations(EclVm vm) =>
        vm.CokStatRecalc is { } stat && vm.CokClassRecalc is { } cls
            ? c =>
            {
                stat(c);
                CokAbilities.Recalculate(0, c);
                cls(c);
            }
            : null;

    /// <summary>
    /// Whether the load of a Champions save leaves a member out: an NPC. The program tests the NPC byte 0x3E of the converted
    /// record (<c>tpov_005a:1ef0</c>), which no copy fills, so it never dropped one and Champions' NPCs came along as player
    /// characters: an original bug, fixed here by testing the Champions record (docs/re/original-bugs.md).
    /// <paramref name="faithful"/>: the program's way.
    /// </summary>
    public static bool LoadDrops(ReadOnlySpan<byte> cok, bool faithful = false) =>
        !faithful && cok.Length > CokNpcByte && cok[CokNpcByte] >= 0x80;

    /// <summary>Whole records of a list file, each with its next pointer cleared; a short tail ends the list.</summary>
    private static IEnumerable<byte[]> Whole(byte[]? file, int size, int next)
    {
        for (int at = 0; file is not null && at + size <= file.Length; at += size)
        {
            var r = file[at..(at + size)];
            r.AsSpan(next, 4).Clear();
            yield return r;
        }
    }
}
