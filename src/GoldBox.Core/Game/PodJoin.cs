using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness's join, PoD <c>tpov_006e:1ea6(record)</c> (Curse's <c>tpov_00a1:360a</c>, SotSB's
/// <c>tpov_00f8:2676</c>), called by the game load for each member and by Add (docs/re/pod-characters.md section 3):
/// icon slot 0x19C := 0xFF; the record appended to the party list (DS:9CF2, next 0x1E3) and made current (DS:9CEE);
/// its icon slot := the lowest of 0..7 no member holds (a slot is held when it is in the set CS:1E86 = [0..7]; with all
/// eight held it stays 8); global byte 0x1F ($0020, the party size) + 1; and, for an NPC (0x147 above 0x7F), the class
/// recalculation PoD <c>tpov_0102:02f5</c>. Confirmed: <c>tools/scripts/pod_join_oracle.py</c>, <c>PodJoinTests</c>.
/// </summary>
public static class PodJoin
{
    public const int IconSlot = 0x19C, Npc = 0x147, PartySizeGlobal = 0x1F;

    /// <summary>The join (PoD <c>tpov_006e:1ea6</c>) of <paramref name="c"/> into <paramref name="party"/>; the global
    /// area <paramref name="globals"/> (1,024 bytes, <see cref="EclMemory.PodGlobals"/>); <paramref name="classRecalc"/>
    /// PoD <c>tpov_0102:02f5</c> (null: skipped; returns false when it was needed and missing).</summary>
    public static bool Join(EclParty party, EclCharacter c, Span<byte> globals, Action<EclCharacter>? classRecalc)
    {
        c.Pools[IconSlot] = 0xFF;
        party.Members.Add(c);
        party.CurrentIndex = party.Members.Count - 1;
        var held = new bool[8];
        foreach (var m in party.Members)
            if (m.Pools[IconSlot] < 8)
                held[m.Pools[IconSlot]] = true;
        byte slot = 0;
        while (slot < 8 && held[slot])
            slot++;
        c.Pools[IconSlot] = slot;
        globals[PartySizeGlobal]++;
        if (c.Pools[Npc] > 0x7F)
        {
            if (classRecalc is null)
                return false;
            classRecalc(c);
        }
        return true;
    }
}
