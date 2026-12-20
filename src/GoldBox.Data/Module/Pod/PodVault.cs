using System.Buffers.Binary;

namespace GoldBox.Data.Module.Pod;

/// <summary>
/// Pools of Darkness' vault file, one per save slot (<c>VAULTx.DAT</c> beside <c>SAVGAMx.PTY</c>) plus
/// <c>tmpVault.dat</c> while the vault changed this session (docs/re/pod-save.md). The layout is the treasure buffer's:
/// 12 bytes from DS:A7BE, three dwords (platinum, gems, jewellery: dword k gets the record's money word 0x14B + 2k,
/// <c>tpov_004f:02d6</c>–<c>:02fd</c>; TREASURE adds to them in that order), then every item of the treasure list
/// DS:A7CA as 63 bytes in list order (the stale next pointer +0x2A included; no containers). Writer
/// <c>tpov_006e:3314(name)</c> (<c>:33fd</c>–<c>:3467</c>), reader <c>tpov_006e:30b1</c> (<c>:31b6</c>–<c>:32a0</c>:
/// 12 bytes, then 63-byte reads while a whole one comes; each item appended to the list). The vault menu
/// <c>tpov_0046:000e</c> loads it into the treasure with <c>:30b1</c> and writes it back as <c>tmpVault.dat</c>
/// (<c>:025e</c>–<c>:026d</c>; <c>:3314</c> sets DS:D924 := 1).
/// </summary>
public static class PodVault
{
    /// <summary>The money bytes at the file's start (three dwords).</summary>
    public const int MoneySize = 12;

    /// <summary>The working copy's name in the save directory DS:93D4 (<c>tpov_006e</c> CS:3099).</summary>
    public const string TempFileName = "tmpVault.dat";

    /// <summary>A slot's vault file (directory + <c>vault</c> + letter + <c>.dat</c>, CS:30A6 / CS:30AC; upper case here).</summary>
    public static string FileName(char letter) => $"VAULT{char.ToUpperInvariant(letter)}.DAT";

    /// <summary>The three money dwords and the 63-byte items of a vault file, plus the bytes after the last whole item
    /// (the reader ignores them). A file shorter than 12 bytes (never written by the program) is refused.</summary>
    public static (uint[] Money, List<byte[]> Items, byte[]? Trailing) Read(byte[] file)
    {
        var money = new uint[3];
        if (file.Length < MoneySize)
            throw new FormatException($"PoD vault file is {file.Length} bytes, at least {MoneySize} expected");
        for (int k = 0; k < 3; k++)
            money[k] = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(4 * k));
        var items = new List<byte[]>();
        int at = MoneySize;
        for (; at + PodSaveGame.ItemSize <= file.Length; at += PodSaveGame.ItemSize)
            items.Add(file[at..(at + PodSaveGame.ItemSize)]);
        return (money, items, at < file.Length ? file[at..] : null);
    }

    /// <summary><c>tpov_006e:3314</c>'s file: the three dwords, then each item's 63 bytes in list order.</summary>
    public static byte[] Write(IReadOnlyList<uint> money, IEnumerable<byte[]> items, byte[]? trailing = null)
    {
        var bytes = new List<byte>(MoneySize);
        var b = new byte[4];
        for (int k = 0; k < 3; k++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(b, k < money.Count ? money[k] : 0);
            bytes.AddRange(b);
        }
        foreach (var it in items)
        {
            if (it.Length != PodSaveGame.ItemSize)
                throw new ArgumentException($"a vault item is {PodSaveGame.ItemSize} bytes");
            bytes.AddRange(it);
        }
        if (trailing is not null)
            bytes.AddRange(trailing);
        return [.. bytes];
    }

    /// <summary>
    /// The save writer's vault step (<c>tpov_006e:2989</c>, <c>:2eba</c>–<c>:3089</c>) for slot <paramref name="letter"/>:
    /// with DS:D924 ≠ 0 (<paramref name="changed"/>) <c>VAULTx.DAT</c> is erased and <c>tmpVault.dat</c> renamed onto it
    /// (<c>0x5c3:0174</c> = PoD <c>root:5da4</c>, <c>0x5c3:01c3</c> = PoD <c>root:5df3</c>: <see cref="PodFileOps"/>; <c>:3314</c> is skipped); else, when DS:D925 (<paramref name="currentSlot"/>,
    /// the slot whose vault is current) is not this letter, that slot's vault is read into the treasure
    /// (<c>:30b1</c>) and written under the new name (<c>:3314</c>); else nothing. Then DS:D925 := letter, DS:D924 := 0,
    /// DS:94D5 := 1. The directory is DS:8750 for slot Z, else DS:93D4.
    /// </summary>
    public static PodVaultStep SaveStep(char letter, bool changed, char currentSlot)
    {
        letter = char.ToUpperInvariant(letter);
        if (changed)
            return PodVaultStep.RenameTemp;
        return char.ToUpperInvariant(currentSlot) == letter ? PodVaultStep.None : PodVaultStep.CopyCurrentSlot;
    }

    /// <summary>
    /// The file <c>tpov_006e:30b1</c> reads: <c>tmpVault.dat</c> when DS:D924 ≠ 0, else slot DS:D925's
    /// <c>VAULTx.DAT</c> (directory DS:8750 for slot Z, else DS:93D4). A missing file reads nothing (<c>root:618e</c>
    /// fails: the treasure keeps what it held; file handling, s193). With DS:D925 = 'Z' the file is erased after reading
    /// (<c>:32aa</c>–<c>:32b7</c>).
    /// </summary>
    public static (string Name, bool EraseAfter) LoadName(bool changed, char currentSlot) =>
        changed ? (TempFileName, false)
        : (FileName(currentSlot), char.ToUpperInvariant(currentSlot) == PodSaveGame.AutoSlot);
}

/// <summary>What the save writer does with the vault (<see cref="PodVault.SaveStep"/>).</summary>
public enum PodVaultStep
{
    /// <summary>The slot's vault is already current: nothing written.</summary>
    None,
    /// <summary><c>tmpVault.dat</c> renamed onto <c>VAULTx.DAT</c> (the old one erased first).</summary>
    RenameTemp,
    /// <summary>The current slot's vault read (<c>:30b1</c>) and written as <c>VAULTx.DAT</c> (<c>:3314</c>).</summary>
    CopyCurrentSlot,
}
