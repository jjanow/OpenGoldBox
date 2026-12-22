using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// DKoK v1.10's aim for the computer (unit <c>tpov_0089</c>, docs/re/dkk-combat.md section 5): PoD's routines on DKoK's
/// record, with its own worths, a grid of 19 x 19 squares and no spell of its own box.
/// </summary>
public sealed partial class PodAim
{
    /// <summary><c>tpov_0089:44f8</c>: the largest reach (PoD 0x12), and the spell that beside 0x2F aims one square tighter
    /// while $4BE6 is 0 (PoD 0x73).</summary>
    public const byte DkkReach = 9, DkkTightSpell = 0x6C;

    /// <summary>DS:063C, the first byte of <see cref="AreaShape"/> in DKoK (PoD DS:0A92).</summary>
    public const int DkkAreaShapeDs = 0x648 - AreaShapeCentre;

    /// <summary>
    /// <c>tpov_0089:3fd5</c>(side, spell, target): PoD's <see cref="Worth"/> with DKoK's cases. -10 on the other side; else 1 or
    /// 0 by the spell; a worth of 1 drops to 0 for a spell below level 5 when the target has effect 0x3B, below level 4 when
    /// it has 0x3F, and when its magic resistance is above 50.
    /// </summary>
    private sbyte WorthDkk(EclCharacter t, int spell, byte side)
    {
        if (t[FightRules.Hostile] != side)
            return -10;
        var info = Spells[spell];
        byte type = t[CreatureField.CreatureTypeFlags], kind = t[CreatureField.TypeByte];
        bool person = (sbyte)t[CreatureField.Race] < 7;
        if (spell is 0x2F or 0x40 or 0x4A or 0x6C && t.HasEffect(0x4C))
            return -10;
        bool w = spell switch
        {
            1 or 0x69 => !t.HasEffect(1) && (EnemiesNearSeam?.Invoke(t, 1, false) ?? FightSearch.EnemiesNear(Fight, t, 1).Count) == 0,
            0x2A => !Current.HasEffect(0x31),
            3 or 0x3A or 0x47 or 0x35 => t.Hp < t.HpMax,
            4 => person || (type & 0x10) != 0,
            0x0A or 0x6A => (type & 2) != 0 || t[CreatureField.Size] == 1,
            0x0F or 0x41 => !t.HasEffect(0x11),
            0x15 => (sbyte)t[CreatureField.LevelHighest] < 5 && !t.HasEffect(0x60) && !t.HasEffect(0x35),
            0x17 or 0x31 => person && !t.HasEffect(0x61) && !t.HasEffect(0x34),
            0x25 => t.HasEffect(0x21),
            0x2B or 0x68 => t.HasEffect(0x24),
            0x2F or 0x40 or 0x4A or 0x6C => true,
            0x33 => !t.HasEffect(0x41),
            0x38 or 0x4C => (kind & 8) == 0,
            0x3D => !t.HasEffect(0x61),
            0x44 => !t.HasEffect(0x63),
            0x51 or 0x6F => (type & 2) != 0,
            0x52 => !t.HasEffect(0x50),
            0x54 => !t.HasEffect(0x5C),
            0x5B => (sbyte)t[CreatureField.LevelHighest] < 6,
            0x5E => !t.HasEffect(0x61),
            _ => info.Effect == 0 || !t.HasEffect(info.Effect),
        };
        if (w && ((info.Level < 5 && t.HasEffect(0x3B)) || (info.Level < 4 && t.HasEffect(0x3F))
                  || t[CreatureField.MagicResistance] > 0x32))
            w = false;
        return (sbyte)(w ? 1 : 0);
    }
}
