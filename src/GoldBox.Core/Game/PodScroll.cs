using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's two scroll helpers (s176 lane W3, read from the disassembly): PoD <c>tpov_00bb:6c36</c>(item),
/// the item is a scroll (type +0x2E 0x27 or 0x28; nil: no), and PoD <c>tpov_00bb:6c6b</c>(spell, item, member), the
/// spell taken off the scroll: the last of the three spell bytes +0x3C..+0x3E whose low seven bits are the spell is
/// cleared, +0x2F (the scroll's count of spells, 100 and up while any is left) goes down by one, and below 100 the
/// item leaves the member's list (PoD <c>tpov_00ec:18ef</c>).
/// </summary>
public static class PodScroll
{
    /// <summary>PoD <c>tpov_00bb:6c36</c>: a scroll (type 0x27 or 0x28).</summary>
    public static bool IsScroll(byte[]? item) => item is not null && item[0x2E] is 0x27 or 0x28;

    /// <summary>The same for <paramref name="owner"/>'s game: Dark Queen's 0x59AB7 has bundles (type 0x49) too.</summary>
    public static bool IsScroll(EclCharacter? owner, byte[]? item) =>
        owner is { PoolsRecord.IsDqk: true } ? DqkBundles.Readable(item) : IsScroll(item);

    /// <summary>PoD <c>tpov_00bb:6c6b</c>(spell, item, member): true when a spell byte matched.</summary>
    public static bool Spend(EclCharacter member, byte[] item, int spell)
    {
        if (DqkBundles.IsBundle(item) && member.PoolsRecord.IsDqk)
        {
            DqkBundles.Spend(member.Items, item, spell);
            return true;
        }
        int at = 0;
        for (int k = 1; k <= 3; k++)
            if ((item[0x3B + k] & 0x7F) == (byte)spell)
                at = k;
        if (at == 0)
            return false;
        item[0x3B + at] = 0;
        item[0x2F]--;
        if (item[0x2F] < 100)
            member.Items.Remove(item); // PoD tpov_00ec:18ef
        return true;
    }
}
