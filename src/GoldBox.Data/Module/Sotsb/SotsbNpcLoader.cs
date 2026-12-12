using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// Secret of the Silver Blades v1.30's monster loader <c>tpov_00f8:22e6(record, id)</c> (docs/re/sotsb-party.md section 3), which
/// LOADMON (<c>tpov_007d:040c</c>) and ADDNPC (<c>tpov_00f8:25c3</c>) call: block <c>id</c> of <c>MON1CHA.DAX</c> (the
/// file name's "1" is a constant: every disk reads <c>MON1</c>), 0x1B7 bytes copied into the record (a missing block
/// shows a message and halts), the far pointers 0x161 (items), 0xFB (effects), 0x19D and 0x1A1 zeroed; then the same
/// block of <c>MON1SPC.DAX</c> as a chain of 9-byte effects (link +5 zeroed) and of <c>MON1ITM.DAX</c> as a chain of
/// 0x3F-byte file records, each copied into a 0x43-byte item (+0x3F..+0x42 and the link +0x2A zeroed); a missing file
/// or block gives none. No random draws, no icon colours, no portrait rolls (as Curse's <c>tpov_00a1:329c</c>).
/// </summary>
public static class SotsbNpcLoader
{
    /// <summary>The disk every monster file is read from (the constant in the loader's file name).</summary>
    public const int Disk = 1;
    /// <summary>The item file's record size (0x3F) and the item in memory (0x43, as the save's <c>.STF</c>).</summary>
    public const int FileItemSize = 0x3F, ItemSize = SotsbSaveGame.ItemFileRecordSize;

    /// <summary>
    /// The record from the content's monster (<see cref="Games.IGameContent.Monster"/> of <see cref="Disk"/>: a folder's
    /// blocks or a module's record with its lists), or null when there is none (the program halts).
    /// </summary>
    public static EclCharacter? Load(MonsterData? monster)
    {
        if (monster?.Record is not { Length: > 0 } cha)
            return null;
        var record = new byte[EclCharacter.SotsbRecordSize];
        cha.AsSpan(0, Math.Min(cha.Length, record.Length)).CopyTo(record); // (b) heap residue: a short block makes the program copy heap bytes; zero here
        foreach (int o in (int[])[0x161, 0xFB, 0x19D, 0x1A1])
            record.AsSpan(o, 4).Clear();
        var c = new EclCharacter(record, EclCharacter.SotsbRecordSize);
        c.Effects.AddRange(Chain([.. monster.Effects.SelectMany(e => e)], EclCharacter.EffectRecordSize,
            EclCharacter.EffectRecordSize, 5));
        c.Items.AddRange(Chain([.. monster.Items.SelectMany(i => i)], FileItemSize, ItemSize, 0x2A));
        return c;
    }

    /// <summary>The loader's chain: a node per <paramref name="fileSize"/> bytes of <paramref name="block"/> below its
    /// end, <paramref name="nodeSize"/> bytes long (the bytes past the file record zero), the link at
    /// <paramref name="link"/> zeroed. A partial last record reads past the block (rule (b) heap residue); zero here.</summary>
    private static IEnumerable<byte[]> Chain(byte[] block, int fileSize, int nodeSize, int link)
    {
        for (int k = 0; k < block.Length; k += fileSize)
        {
            var r = new byte[nodeSize];
            block.AsSpan(k, Math.Min(fileSize, block.Length - k)).CopyTo(r);
            r.AsSpan(link, 4).Clear();
            yield return r;
        }
    }
}
