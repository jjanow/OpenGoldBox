using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Dax;

namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// Curse of the Azure Bonds v1.3's monster loader <c>tpov_00a1:329c(record, id)</c> (docs/re/cotab-ecl.md section 7, ADDNPC):
/// from the disk byte DS:5C08 it reads block <c>id</c> of <c>MON&lt;disk&gt;CHA.DAX</c> through the DAX lookup
/// <c>0000:64a8</c> (size 0 when the file or the block is missing) and copies 0x1A6 bytes into the record; a missing
/// block shows a message and halts (<c>0000:561a</c>, <c>0000:6700</c>). It then zeroes the record's four far-pointer
/// words (0x14D/0x14F items, 0xF2/0xF4 effects, 0x189–0x190), and with DS:5D0A = 1 reads the same block of
/// <c>MON&lt;disk&gt;SPC.DAX</c> as a chain of 9-byte effects and of <c>MON&lt;disk&gt;ITM.DAX</c> as a chain of
/// 63-byte items (each missing file or block: none), then DS:5D0A = 0 and the keyboard buffer is drained
/// (<c>0000:6952</c>, input only). No random draws, no icon colours, no portrait rolls (PoR's loader has them).
/// </summary>
public static class CotabNpcLoader
{
    /// <summary>The record bytes the loader copies (0x1A6).</summary>
    public const int RecordSize = 0x1A6;

    /// <summary>
    /// The record monster <paramref name="id"/> of <paramref name="disk"/> as the loader leaves it, or null when its
    /// <c>MON&lt;disk&gt;CHA.DAX</c> block is missing (the program shows an error and halts). <paramref name="readFile"/>
    /// gives a game file's bytes by name (null when absent).
    /// </summary>
    public static EclCharacter? Load(Func<string, byte[]?> readFile, int disk, byte id) =>
        FromBlocks(Block(readFile, $"MON{disk}CHA.DAX", id), Block(readFile, $"MON{disk}SPC.DAX", id),
            Block(readFile, $"MON{disk}ITM.DAX", id));

    /// <summary>
    /// The same from the content's monster (<see cref="Games.IGameContent.Monster"/>: a module's record and its item and
    /// effect lists, the blocks' bytes in order), or null when the content has none (the program halts).
    /// </summary>
    public static EclCharacter? Load(GoldBox.Core.Game.MonsterData? monster) =>
        monster is null ? null : FromBlocks(monster.Record, [.. monster.Effects.SelectMany(e => e)], [.. monster.Items.SelectMany(i => i)]);

    private static EclCharacter? FromBlocks(byte[]? cha, byte[]? spc, byte[]? itm)
    {
        if (cha is not { Length: > 0 })
            return null;
        // (b) heap residue: a block shorter than 0x1A6 bytes makes the program copy past its
        // end; zero here.
        var record = new byte[RecordSize];
        cha.AsSpan(0, Math.Min(cha.Length, RecordSize)).CopyTo(record);
        foreach (int o in (int[])[0x14D, 0x14F, 0xF2, 0xF4, 0x189, 0x18B, 0x18D, 0x18F])
            record[o] = record[o + 1] = 0;
        var c = new EclCharacter(record, EclProfiles.Cotab13.RecordSize);
        c.Effects.AddRange(Chain(spc is { Length: > 0 } ? spc : null, EclCharacter.EffectRecordSize, 5));
        c.Items.AddRange(Chain(itm is { Length: > 0 } ? itm : null, EclCharacter.ItemRecordSize, 0x2A));
        return c;
    }

    private static byte[]? Block(Func<string, byte[]?> readFile, string file, byte id) =>
        readFile(file) is { } bytes ? new DaxFile(bytes, file).Block(id) is { Length: > 0 } b ? b : null : null;

    /// <summary>
    /// The loader's chain: a record of <paramref name="size"/> bytes at every multiple of <paramref name="size"/> below
    /// the block size, its next-pointer (4 bytes at <paramref name="link"/>) zeroed as the loader zeroes it before
    /// linking the next one (the list order stands for the links here). A partial last record reads past the block (rule (b) heap
    /// residue): the missing bytes are zero here.
    /// </summary>
    private static IEnumerable<byte[]> Chain(byte[]? block, int size, int link)
    {
        if (block is null)
            yield break;
        for (int k = 0; k < block.Length; k += size)
        {
            var r = new byte[size];
            block.AsSpan(k, Math.Min(size, block.Length - k)).CopyTo(r);
            r.AsSpan(link, 4).Clear();
            yield return r;
        }
    }
}
