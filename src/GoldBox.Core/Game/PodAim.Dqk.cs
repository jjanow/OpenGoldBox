using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The Dark Queen of Krynn v1.1's aim (docs/re/dqk-routine-ledger.md "Combat"): Pools' routines with her own worths of a target
/// (0x2902C), areas (0x2960A, 0x26CD8), search for an enemy (0x28AFE) and step through the targets (0x281C5).
/// </summary>
public sealed partial class PodAim
{
    /// <summary>The effect that draws its carrier to the taunting kender (0x24550, 0x28AFE; Pools' 0x5B).</summary>
    public const byte DqkLureEffect = 0x8C;

    /// <summary>
    /// DS:5A40 as <see cref="AreaShape"/>: her table has a row for each of the seven lines of an area and in it the half width for
    /// radius 1, 2 and 3 (-3: no square); the four bytes before it bring its middle line to Pools' place.
    /// </summary>
    public static readonly byte[] DqkAreaShape = [.. ((sbyte[])[
        0, 0, 0, 0,
        -3, -3, 1,  -3, 1, 2,  1, 2, 3,  1, 2, 3,  1, 2, 3,  -3, 1, 2,  -3, -3, 1]).Select(b => (byte)b)];

    /// <summary>The radius of an area spell: its table byte less 8, but under water 3 for Ice Storm and 2 for Lightning Bolt
    /// (0x57, 0x33). <paramref name="tight"/> (0x26CD8, whom it hits): 2 for the fireballs 0x2F and 0x73 outdoors; the computer's
    /// aim takes one off for those itself.</summary>
    private byte DqkAreaRadius(int spell, bool tight)
    {
        if (Fight.DqkUnderWater && spell is (0x57 or 0x33))
            return spell == 0x57 ? (byte)3 : (byte)2;
        if (tight && spell is (0x2F or 0x73) && (GlobalByte21?.Invoke() ?? 0) == 0)
            return 2;
        byte area = Spells[spell].Area;
        return tight ? (byte)(area & 7) : (byte)(area - 8);
    }

    /// <summary>0x26CD8's cost of a target: as <see cref="BudgetCost"/>, but a size of none of the four costs 1.</summary>
    public static int BudgetCostDqk(int spell, EclCharacter t) =>
        spell == 0x4F && t[CreatureField.Size] is (0 or > 4) ? 1 : BudgetCost(spell, t);

    /// <summary>
    /// 0x2902C: -40 on the other side; else 4 when the spell does something to the target, 0 when not. Then nothing for a spell
    /// below level 5 against effect 0x39 or below level 4 against 0x3F; a magic resistance above 40 makes it 3, above 70 2, above
    /// 100 1 and above 130 0. The program sets that last number over a 0 the two effects gave only when the spell was of use, and
    /// so does this.
    /// </summary>
    private sbyte WorthDqk(EclCharacter t, int spell, byte side)
    {
        if (t[FightRules.Hostile] != side)
            return -40;
        var info = Spells[spell];
        byte type = t.Pools[0x1A4], kind = t.Pools[MonsterAi.PodCrossBits], level = t[CreatureField.LevelHighest];
        bool person = (sbyte)t[CreatureField.Race] < 7;
        bool use = spell switch
        {
            1 => !t.HasEffect(1) && (EnemiesNearSeam?.Invoke(t, 1, false) ?? NearList(t, 1, false).Count) == 0,
            0x2A => !Current.HasEffect(0x31),
            0x24 => t.Hp < t.HpMax || t.HasEffect(0xB9),
            3 or 0x3A or 0x47 => t.Hp < t.HpMax,
            0x60 => person || (type & 2) != 0,
            10 => (kind & 2) != 0 && t[CreatureField.Size] == 1,
            0x0F or 134 => !t.HasEffect(0x11),
            0x15 => level < 5 && !t.HasEffect(0x8D) && !t.HasEffect(0x35),
            0x17 or 0x31 => person && !t.HasEffect(0x8E) && (kind & 2) != 0 && !t.HasEffect(0x34),
            0x25 => t.HasEffect(0x21),
            0x2B => t.HasEffect(0x24),
            0x2F or 0x4A or 0x73 or 133 => !t.HasEffect(0x5D),
            0x33 => !t.HasEffect(6),
            0x4C or 0x6E => (kind & 8) == 0,
            0x44 => (kind & 0x10) == 0 && !t.HasEffect(0x8F),
            0x5E => (kind & 2) != 0 && !t.HasEffect(0x8E),
            130 => !t.HasEffect(0x8E),
            0x51 or 0x78 => (kind & 2) != 0,
            0x52 => !t.HasEffect(0x8A),
            0x54 => !t.HasEffect(0x5C),
            0x5B => level < 6,
            _ => info.Effect == 0 || !t.HasEffect(info.Effect),
        };
        if (!use)
            return 0;
        byte resistance = t.Pools[0x1EB];
        if (resistance > 0x28)
            return resistance switch { > 0x82 => 0, > 0x64 => 1, > 0x46 => 2, _ => 3 };
        return (sbyte)((info.Level < 5 && t.HasEffect(0x39)) || (info.Level < 4 && t.HasEffect(0x3F)) ? 0 : 4);
    }

    /// <summary>
    /// 0x28AFE's pass over the enemies in range: a roll that goes nowhere, then as many tries as there are enemies, each one of
    /// them at random (an entry already refused wastes its try). The lure comes first for a carrier of effect 0x8C, but only with
    /// 20 enemies listed: the program compares the tries left with 0x13.
    /// </summary>
    private bool SearchListDqk(EclCharacter c, CombatRecord rec, List<EclCharacter?> list, bool own, bool relaxed)
    {
        int count = list.Count;
        if (count == 0)
            return false;
        Dice(count, 1);
        for (int left = count - 1; left >= 0; left--)
        {
            bool lured = left == 0x13 && c.HasEffect(DqkLureEffect) && Fight.State.SotsbLure is { } lure && ReferenceEquals(list[0], lure);
            int k = lured ? 1 : Dice(count, 1);
            if (list[k - 1] is not { } e)
                continue;
            if ((relaxed && Fight.State.IgnoreObstacles) || CanTarget(own, e, c))
            {
                rec.Other = e;
                return true;
            }
            list[k - 1] = null;
            if (list.All(x => x is null))
                return false;
        }
        return false;
    }

    /// <summary>0x281C5: Next and Previous pass over the party's side (which the list holds only as the aimer itself), once round
    /// at most.</summary>
    private int DqkSkipOwn(int index, int step)
    {
        for (int n = 0; n < _aimList.Count && Map.SlotCreature(_aimList[index - 1].Slot)?[FightRules.Hostile] == 0; n++)
        {
            index += step;
            if (index == 0)
                index = _aimList.Count;
            else if (index > _aimList.Count)
                index = 1;
        }
        return index;
    }
}
