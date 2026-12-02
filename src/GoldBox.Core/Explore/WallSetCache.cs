using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// The program's wall-set cache: per slot 1..3 a set word DS:6AAE + 4·slot and a slot word DS:6AB0 + 4·slot, which the
/// game save copies into $4AFA + k / $4AFD + k (0x1FE70, k = slot − 1) and the load puts back (0x1FBEE, location type
/// ≤ 1) before it reloads every slot whose set word is not negative. Written by the wall-set loader 0x2F6FF (run under
/// emulation, tools/scripts/por_wallcache_oracle.py): both words of every slot its record fills become 0xFFFF, then the
/// first slot gets (the set, 10 stored as 0; the slot's number); a refused slot, a missing record or one that does not
/// fit (fatal) leaves it as it was. LOADPIECES's 255 (handler 0x19BA) sets both words of that slot to 0xFFFF. The
/// start-up (0xE926–0xE963) leaves slot 1 = (0, 1), slots 2 and 3 = 0xFFFF.
/// </summary>
public sealed class WallSetCache
{
    public const ushort SaveSetCell = 0x4AFA, SaveSlotCell = 0x4AFD;

    private readonly ushort[] _set = new ushort[WallBuffer.Slots];
    private readonly ushort[] _slot = new ushort[WallBuffer.Slots];

    /// <summary>The cache as the start-up leaves it.</summary>
    public WallSetCache()
    {
        _set[1] = _set[2] = _slot[1] = _slot[2] = 0xFFFF;
        _slot[0] = 1;
    }

    /// <summary>Every word 0, as fresh memory before the start-up (the oracle's machine).</summary>
    public void Zero()
    {
        Array.Clear(_set);
        Array.Clear(_slot);
    }

    /// <summary>The set word of slot 1..3 (DS:6AAE + 4·slot).</summary>
    public ushort Set(int slot) => _set[slot - 1];

    /// <summary>The slot word of slot 1..3 (DS:6AB0 + 4·slot).</summary>
    public ushort Slot(int slot) => _slot[slot - 1];

    /// <summary>
    /// PoR's loader stores set 10 as 0 in the set word (0x2F6FF). Curse's <c>tpov_0116:1025(slot, id)</c> stores the id
    /// byte as it is (DS:722E + 4(slot − 1)): false for Curse.
    /// </summary>
    public bool StoresTenAsZero { get; set; } = true;

    /// <summary>0x2F6FF after a record of <paramref name="blocks"/> blocks of set <paramref name="set"/> went into
    /// <paramref name="slot"/> (Curse's <c>tpov_0116:1025</c> alike: the record's slots 0xFFFF, then the first
    /// (set, slot)).</summary>
    public void Loaded(int slot, int set, int blocks)
    {
        for (int f = 0; f < blocks; f++)
            _set[slot - 1 + f] = _slot[slot - 1 + f] = 0xFFFF;
        _set[slot - 1] = (ushort)(StoresTenAsZero && set == 10 ? 0 : set & 0xFF);
        _slot[slot - 1] = (ushort)slot;
    }

    /// <summary>The start-up's words again (slot 1 = (0, 1), slots 2 and 3 = 0xFFFF; Curse's <c>tpov_0060:06e5</c> too).</summary>
    public void Reset()
    {
        _set[0] = 0;
        _slot[0] = 1;
        _set[1] = _set[2] = _slot[1] = _slot[2] = 0xFFFF;
    }

    /// <summary>Curse's loader: the three slots' words from the save (offset 12808), before the reloads.</summary>
    public void Restore(IReadOnlyList<(short Id, short Slot)> slots)
    {
        for (int i = 0; i < WallBuffer.Slots && i < slots.Count; i++)
        {
            _set[i] = (ushort)slots[i].Id;
            _slot[i] = (ushort)slots[i].Slot;
        }
    }

    /// <summary>The three slots' words as Curse's save writes them (signed).</summary>
    public IReadOnlyList<(short Id, short Slot)> Slots =>
        [.. Enumerable.Range(0, WallBuffer.Slots).Select(i => ((short)_set[i], (short)_slot[i]))];

    /// <summary>LOADPIECES with 255 for <paramref name="slot"/> (handler 0x19BA): both words 0xFFFF, the loader not called.</summary>
    public void Emptied(int slot) => _set[slot - 1] = _slot[slot - 1] = 0xFFFF;

    /// <summary>The load (0x1FBEE): every slot's words from the save's $4AF9 + i / $4AFC + i, before the reloads.</summary>
    public void Restore(EclMemory m)
    {
        for (int i = 1; i <= WallBuffer.Slots; i++)
        {
            _set[i - 1] = m.Read((ushort)(SaveSetCell - 1 + i));
            _slot[i - 1] = m.Read((ushort)(SaveSlotCell - 1 + i));
        }
    }

    /// <summary>The save (0x1FE70): $4AFA + k := set word, $4AFD + k := slot word of slot k + 1.</summary>
    public void WriteTo(EclMemory m)
    {
        for (int k = 0; k < WallBuffer.Slots; k++)
        {
            m.Write((ushort)(SaveSetCell + k), _set[k]);
            m.Write((ushort)(SaveSlotCell + k), _slot[k]);
        }
    }
}
