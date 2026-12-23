using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// PoD <c>tpov_00a1:4943</c>, new in PoD, run at the fight start (from <c>tpov_005f:010e</c>): who of the fight is under
/// the AI (+0x1F0, autocombat), and a paladin's command of the party's NPCs (nested chance PoD <c>tpov_00a1:48b2</c>).
/// docs/re/pod-combat-ai.md section 6.
/// </summary>
public static class PodLeadership
{
    /// <summary>The record bytes read: NPC +0x147 (above 0x7F), status +0x1ED (0 = fine), side +0x1EF (0 = the party's),
    /// autocombat +0x1F0, current Intelligence +0x13, current Charisma +0x1B.</summary>
    public const int Npc = 0x147, Status = 0x1ED, Side = 0x1EF, Autocombat = 0x1F0, Intelligence = 0x13, Charisma = 0x1B;

    /// <summary>The paladin class (PoD <c>tpov_0102:1276</c>(3, creature): the level in it, the higher of the current
    /// and the former class's level for a dual-class character).</summary>
    public const int PaladinClass = 3;

    /// <summary>
    /// PoD <c>tpov_00a1:4943</c> over the fight's list (DS:9CF2 order): first every creature of the party's side is under
    /// the AI when it is an NPC (+0x147 above 0x7F), not otherwise; every other creature is. Then for each party
    /// character that is not an NPC, has a paladin level (<paramref name="paladinLevel"/>, asked once for it) and a
    /// status of 0, each party NPC still under the AI with a status of 0 and Intelligence above 3 is put under the
    /// player's command when PoD <c>tpov_00a1:48b2</c> succeeds: 1d100 below the chance, by paladin level (asked again)
    /// 0 → 0, 1 → 20, 2 → 40, more → 80, plus 5 × (Charisma − 13) for a Charisma of 14 or more.
    /// </summary>
    public static void Apply(IReadOnlyList<EclCharacter> list, Func<EclCharacter, byte> paladinLevel, Func<ushort, ushort> random)
    {
        foreach (var c in list)
            c.PoolsRecord[Autocombat] = c.PoolsRecord[Side] == 0 ? (byte)(c.PoolsRecord[Npc] > 0x7F ? 1 : 0) : (byte)1;
        foreach (var p in list)
        {
            if (p.PoolsRecord[Side] != 0 || p.PoolsRecord[Npc] >= 0x80 || paladinLevel(p) == 0 || p.PoolsRecord[Status] != 0)
                continue;
            foreach (var q in list)
                if (q.PoolsRecord[Side] == 0 && q.PoolsRecord[Npc] > 0x7F && q.PoolsRecord[Autocombat] != 0 && q.PoolsRecord[Status] == 0
                    && q.PoolsRecord[Intelligence] > 3 && Commands(p, paladinLevel, random))
                    q.PoolsRecord[Autocombat] = 0;
        }
    }

    /// <summary>PoD <c>tpov_00a1:48b2</c>, nested in <c>:4943</c>: the paladin's chance to command an NPC.</summary>
    private static bool Commands(EclCharacter paladin, Func<EclCharacter, byte> paladinLevel, Func<ushort, ushort> random)
    {
        int chance = paladinLevel(paladin) switch { 0 => 0, 1 => 0x14, 2 => 0x28, _ => 0x50 };
        byte cha = paladin.PoolsRecord[Charisma];
        if (cha >= 0x0E)
            chance += (byte)((cha - 0x0D) * 5);
        int roll = (byte)(random(100) + 1); // tpov_00e2:1374(100, 1)
        return roll < chance;
    }
}
