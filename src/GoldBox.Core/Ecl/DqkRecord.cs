namespace GoldBox.Core.Ecl;

/// <summary>
/// The Dark Queen of Krynn's 414-byte character record outside <see cref="CreatureLayout.Dqk"/> (docs/re/dqk-ecl.md section 2):
/// the C-string name, the spell bits and the item and effect conversions. In memory the engine keeps Dark Queen's items and
/// effects in Pools of Darkness' 63- and 9-byte node form (<see cref="ItemFromFile"/>, <see cref="EffectFromFile"/>): the
/// 17 template fields are the same ones in another order, so every item rule reads them where it always does.
/// </summary>
public static class DqkRecord
{
    /// <summary>The record's size; no other game's record has it.</summary>
    public const int Size = 0x19E;

    public const int NameOffset = 0x68, NameSize = 16;

    /// <summary>The known spells: one bit per spell id.</summary>
    public const int KnownSpells = 0x157, KnownSpellBytes = 16;

    /// <summary>Byte 0xCD: can train (ADDEXP 0x434A0).</summary>
    public const int CanTrain = 0xCD;

    /// <summary>Byte 0xBD: the monster id of an NPC that joined (0x359E6).</summary>
    public const int NpcId = 0xBD;

    /// <summary>An item in the files: the template of ITEM.DAT (254 of them) and of a monster's tail.</summary>
    public const int FileItemSize = 17;

    /// <summary>An effect in a monster's tail.</summary>
    public const int FileEffectSize = 5;

    public static string Name(ReadOnlySpan<byte> record)
    {
        var s = new System.Text.StringBuilder();
        for (int i = 0; i < NameSize - 1 && record[NameOffset + i] != 0; i++)
            s.Append((char)record[NameOffset + i]);
        return s.ToString();
    }

    /// <summary>Stores up to 15 characters and zeroes the rest of the 16 bytes.</summary>
    public static void SetName(Span<byte> record, string name)
    {
        record.Slice(NameOffset, NameSize).Clear();
        for (int i = 0; i < Math.Min(name.Length, NameSize - 1); i++)
            record[NameOffset + i] = (byte)name[i];
    }

    /// <summary>
    /// File order (item +0x28 in the program) to Pools' order (item +0x2E): type, three name words, weight, value, plus, save
    /// bonus, readied, unidentified-name bits, cursed, amount, three effect bytes; Pools has the weight after "cursed"
    /// and the value after the amount. The program's own reads place type 0x28, weight 0x2C (ROB 0x41591), plus 0x30
    /// (DESTROYITEMS 0x433AC), readied 0x32, name bits 0x33 (SHOP 0x436DB); the rest by the community's item list.
    /// </summary>
    private static readonly int[] TemplateOrder = [0, 1, 2, 3, 8, 9, 10, 11, 12, 4, 5, 13, 6, 7, 14, 15, 16];

    /// <summary>A 17-byte item of the files as a template in Pools' order (what <c>PodItemTemplate</c> hands to the VM).</summary>
    public static byte[] TemplateFromFile(ReadOnlySpan<byte> file)
    {
        var t = new byte[FileItemSize];
        for (int i = 0; i < t.Length; i++)
            t[i] = file[TemplateOrder[i]];
        return t;
    }

    /// <summary>The inverse of <see cref="TemplateFromFile"/>.</summary>
    public static byte[] TemplateToFile(ReadOnlySpan<byte> template)
    {
        var f = new byte[FileItemSize];
        for (int i = 0; i < f.Length; i++)
            f[TemplateOrder[i]] = template[i];
        return f;
    }

    /// <summary>A 17-byte item of the files as the engine's 63-byte item.</summary>
    public static byte[] ItemFromFile(ReadOnlySpan<byte> file)
    {
        var item = new byte[EclCharacter.ItemRecordSize];
        TemplateFromFile(file).CopyTo(item, PodRecord.ItemType);
        return item;
    }

    /// <summary>A 5-byte effect of the files (id, duration word, data, flag) as the engine's 9-byte effect.</summary>
    public static byte[] EffectFromFile(ReadOnlySpan<byte> file)
    {
        var e = new byte[EclCharacter.EffectRecordSize];
        file[..FileEffectSize].CopyTo(e);
        return e;
    }

    /// <summary>
    /// A monster of MONCHA.GLB, unpacked: the 414-byte record, the two counts (effects, items), the 5-byte effects, then
    /// the 17-byte items (then a zero when the length would be odd). Null for a block too short for its own counts.
    /// </summary>
    public static EclCharacter? MonsterFromFile(ReadOnlySpan<byte> block)
    {
        if (block.Length < Size + 2)
            return null;
        int effects = block[Size], items = block[Size + 1];
        if (block.Length < Size + 2 + effects * FileEffectSize + items * FileItemSize)
            return null;
        var c = new EclCharacter(block[..Size].ToArray(), Size, CreatureLayout.Dqk);
        // The loader's list heads and links are run-time pointers: zero in the engine.
        foreach (int o in (int[])[0x000, 0x004, 0x008, 0x040])
            c.Record.AsSpan(o, 4).Clear();
        var rest = block[(Size + 2)..];
        for (int i = 0; i < effects; i++)
            c.Effects.Add(EffectFromFile(rest.Slice(i * FileEffectSize, FileEffectSize)));
        rest = rest[(effects * FileEffectSize)..];
        for (int i = 0; i < items; i++)
            c.Items.Add(ItemFromFile(rest.Slice(i * FileItemSize, FileItemSize)));
        return c;
    }
}
