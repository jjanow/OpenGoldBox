using GoldBox.Data.Module.Pod;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// Death Knights' vault, <c>VAULTx.DAT</c> per save slot and <c>tmpvault.dat</c> while it changed (docs/re/dkk-save.md section 4;
/// reader <c>tpov_005a:2e1d</c>, writer <c>:302d</c>). The file, its names and the save writer's step are PoD's
/// (<see cref="PodVault"/>); the three dwords are steel, gems and jewelry (DS:BE58), and a slot without a file starts with the
/// money of Champions' bank.
/// </summary>
public static class DkkVault
{
    /// <summary>DS:FB79 at the start: no slot yet, its file never exists.</summary>
    public const char NoSlot = 'Q';

    /// <summary>The script cells of Champions' bank word, low byte first (the import copies the word from the Champions save).</summary>
    public const ushort BankCell = 0x4C33;

    /// <summary>
    /// The reader <c>:2e1d</c>: the file's money and whole items; without a file no items and no money, except
    /// <paramref name="bank"/> x 100 steel when the bank word is not 0 (CS:3009-3020). <c>FromBank</c> is the flag the reader sets then
    /// (the vault menu <c>tpov_0032:000e</c> shows the money; it and the save writer both write the vault file, which is what stops a
    /// second payment).
    /// </summary>
    public static (uint[] Money, List<byte[]> Items, bool FromBank) Load(byte[]? file, ushort bank)
    {
        if (file is null)
            return ([bank * 100u, 0, 0], [], bank != 0);
        var (money, items, _) = PodVault.Read(file);
        return (money, items, false);
    }
}
