using GoldBox.Core.Game;

namespace GoldBox.Core.Ecl;

/// <summary>
/// Death Knights' monster loader and item makers for the encounter opcodes (docs/re/dkk-ecl.md section 5). LOADMON
/// <c>tpov_002f:0472</c>, CLRMON and the undead count are Champions' (<see cref="CokEclMonsters"/>).
/// </summary>
public static class DkkEclMonsters
{
    /// <summary>The .GAM half and the caster part (.WIZ) of a record, the sizes of the MON?CHA and MON?WIZ blocks.</summary>
    public const int MainSize = 0xD8, CasterSize = 0xDC, RecordSize = MainSize + CasterSize;

    /// <summary>The pointers the loader clears (offset, bytes): not the monster file's to keep.</summary>
    private static readonly (int Offset, int Bytes)[] Pointers = [(0x3A, 4), (0x7D, 4), (0xB9, 8), (0xC2, 4)];

    /// <summary>
    /// The loader <c>tpov_005a:19a2</c>: the record block (0xD8 bytes, with the 0xDC-byte caster part behind it when the
    /// monster has one), its pointers zeroed, then the effects (9 bytes, next +5) and items (0x3F bytes, next +0x2A), each
    /// next pointer zeroed. No rolls. Null when there is no block (a message, and the program quits).
    /// </summary>
    public static EclCharacter? Load(MonsterData? monster)
    {
        if (monster?.Record is not { Length: > 0 } block)
            return null;
        var record = new byte[RecordSize];
        block.AsSpan(0, Math.Min(block.Length, RecordSize)).CopyTo(record);
        foreach (var (offset, bytes) in Pointers)
            record.AsSpan(offset, bytes).Clear();
        if (block.Length > MainSize && DkkRecord.HasCaster(block))
            DkkRecord.SetCaster(record, true); // the pointer is set again when the caster part is read
        var c = new EclCharacter(record, RecordSize, CreatureLayout.Dkk);
        c.Effects.AddRange(monster.Effects.Select(e => Linked(e, EclCharacter.EffectRecordSize, 5)));
        c.Items.AddRange(monster.Items.Select(i => Linked(i, EclCharacter.ItemRecordSize, 0x2A)));
        return c;
    }

    private static byte[] Linked(byte[] part, int size, int link)
    {
        var r = new byte[size];
        part.AsSpan(0, Math.Min(size, part.Length)).CopyTo(r);
        r.AsSpan(link, 4).Clear();
        return r;
    }

    /// <summary>Item byte 0x35 (template byte 7), whose low three bits SHOP clears.</summary>
    public const int ShopMaskedByte = 0x35;

    /// <summary>
    /// An item record from its 17-byte template (<c>tpov_002f:1933</c>, <c>:28d2</c>): the template at +0x2E..+0x3E, the
    /// rest zero (the name bytes are stack residue in the program, composed again when shown). Null when the
    /// template's first byte is 0xFF: the id makes no item.
    /// </summary>
    public static byte[]? Item(byte[]? template)
    {
        if (template is not { Length: >= 17 } || template[0] == 0xFF)
            return null;
        var item = new byte[EclCharacter.ItemRecordSize];
        template.AsSpan(0, 17).CopyTo(item.AsSpan(0x2E));
        return item;
    }

    /// <summary>The pool indices of steel, gems and jewelry in <see cref="EncounterState.Money"/> (Champions' own places,
    /// so its shared money code reads them; the program has three dwords, DS:BE58, BE5C, BE60).</summary>
    public const int Steel = 4, Gems = 5, Jewelry = 6;
}
