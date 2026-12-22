namespace GoldBox.Core.Ecl;

/// <summary>
/// Death Knights of Krynn's character record in our joined form (docs/re/dkk-records.md section 1): the program's 216-byte record
/// (<c>.GAM</c>, <c>MON1CHA</c>) followed by the 220-byte caster part (<c>.WIZ</c>, <c>MON1WIZ</c>) that it keeps behind the far
/// pointer at record byte 0xC2. The pointer says whether the caster part exists: the member writer <c>tpov_005a:0abc</c> writes a
/// <c>.wiz</c> only when it is not nil, and the readers test it before they touch the lists. Here its four bytes keep that
/// meaning: nonzero = the 220 bytes are the member's, zero = there is no caster part and the bytes are zero.
/// </summary>
public static class DkkRecord
{
    /// <summary>The three sizes: the program's record (0xD8), its caster part (0xDC) and the joined record.</summary>
    public const int CharacterSize = CreatureLayout.DkkCasterPart, CasterSize = 0xDC, Size = CharacterSize + CasterSize;

    /// <summary>The far pointer to the caster part in the program's record.</summary>
    public const int CasterPointer = 0xC2;

    /// <summary>True when the joined (or the 216-byte) record has a caster part.</summary>
    public static bool HasCaster(ReadOnlySpan<byte> record) => record.Slice(CasterPointer, 4).IndexOfAnyExcept((byte)0) >= 0;

    /// <summary>
    /// Joins the two parts. With <paramref name="caster"/> the pointer bytes stay as they are, or become 1 when they were nil
    /// (the loaders set the pointer when they read the part: <c>tpov_005a:10d7</c>, <c>:19a2</c>); without one they are cleared
    /// (a pointer saved by another run points nowhere: seven of MON1CHA's records hold one).
    /// </summary>
    public static byte[] Join(ReadOnlySpan<byte> character, ReadOnlySpan<byte> caster)
    {
        if (character.Length != CharacterSize)
            throw new FormatException($"a Death Knights character record is {CharacterSize} bytes, not {character.Length}");
        if (caster.Length is not (0 or CasterSize))
            throw new FormatException($"a Death Knights caster record is {CasterSize} bytes, not {caster.Length}");
        var r = new byte[Size];
        character.CopyTo(r);
        caster.CopyTo(r.AsSpan(CharacterSize));
        SetCaster(r, caster.Length > 0);
        return r;
    }

    /// <summary>Gives the record a caster part (the bytes stay as they are) or takes it away (pointer and bytes cleared).</summary>
    public static void SetCaster(Span<byte> record, bool present)
    {
        if (present)
        {
            if (!HasCaster(record))
                record[CasterPointer] = 1;
            return;
        }
        record.Slice(CasterPointer, 4).Clear();
        record[CharacterSize..].Clear();
    }

    /// <summary>The program's two parts of a joined record; the caster part is null when the member has none.</summary>
    public static (byte[] Character, byte[]? Caster) Split(ReadOnlySpan<byte> record)
    {
        if (record.Length != Size)
            throw new FormatException($"a joined Death Knights record is {Size} bytes, not {record.Length}");
        return (record[..CharacterSize].ToArray(), HasCaster(record) ? record[CharacterSize..].ToArray() : null);
    }
}
