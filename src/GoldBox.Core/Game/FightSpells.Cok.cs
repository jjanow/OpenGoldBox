using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's spells where they are not Curse's (<see cref="FightKit.Cok"/>).</summary>
public sealed partial class FightSpells
{
    /// <summary>CoK's spells (set by the CoK kit and the CoK camp).</summary>
    public bool Cok { get; init; }

    /// <summary>
    /// <c>tpov_0088:2337</c>, the picks one by one (area modes 1-7): spells 0x17 and 0x31 count the caster (DS:6096) as
    /// already listed. Curse's <c>tpov_008d:2231</c> has no such test.
    /// </summary>
    public static bool CokPickRefuses(int spell, EclCharacter caster, EclCharacter target) =>
        spell is 0x17 or 0x31 && ReferenceEquals(caster, target);

    /// <summary><c>tpov_0088:2337</c>'s mode 5 cost of a target: <see cref="CotabBudgetCost"/>'s on CoK's record, by
    /// icon size +0xCF for 0x4F, else by the level byte +0xD6 (signed).</summary>
    public static int CokBudgetCost(int spell, EclCharacter t) => spell == 0x4F
        ? t.Record[0xCF] switch { 1 => 1, 2 or 3 => 2, 4 => 4, _ => 0 }
        : (sbyte)t.Record[0xD6] switch { 0 or 1 => 1, 2 => 2, 3 => 4, _ => 8 };

    /// <summary>
    /// <c>tpov_00e6:29fe(spell)</c> on the current character (DS:6096), signed bytes; f = <c>tpov_00f7:0efb</c>
    /// (<see cref="CokRecalc.SecondClassActive"/>). Levels 0xF9 + class, old levels 0x101 + class. Cleric (0xF9) and
    /// magic-user (0xFE) 0, knight (0x100) under 9 and ranger (0xFD) under 8 → 6. Else by casting class (the spell table
    /// DS:31B3 + 16·spell): 0 and 2 → the larger of cleric + old × f and knight + old knight × f − 8; 1 → ranger + old ranger
    /// × f − 7, below 1 → 0; 3 → the larger of magic-user + old × f, moved by the robe's moon (robe 0x5E ≠ 0 and magic-user
    /// level above 0: phase 0 (low sanction) − 1, phase 2 (high sanction) + 1 from magic-user level 6; the phase word
    /// $4CF8 + robe, <see cref="CokMoons.Phase"/>) and ranger + old ranger × f − 8; 4 → 12; another class: the program's
    /// local is unset (rule (b) stack residue; no CoK id has one): 0. With an item in use (the byte DS:711D) any class but
    /// 4 → 6. Curse's (<see cref="CotabCasterLevel"/>) has no moon and casting classes 0..3.
    /// Oracle: tools/scripts/cok_caster_oracle.py (CokCasterLevelTests).
    /// </summary>
    public static byte CokCasterLevel(EclCharacter? cur, byte castClass, bool usingItem, EclMemory? memory)
    {
        sbyte lvl = 0;
        if (cur is null)
            lvl = 0;
        else
        {
            var r = cur.Record;
            sbyte S(int o) => (sbyte)r[o];
            if (S(0xF9) == 0 && S(0xFE) == 0 && S(0x100) < 9 && S(0xFD) < 8)
                lvl = 6;
            else
            {
                int f = CokRecalc.SecondClassActive(r) ? 1 : 0;
                sbyte L(int now) => (sbyte)(S(now) + S(now + 8) * f);
                switch (castClass)
                {
                    case 0 or 2:
                    {
                        sbyte x = L(0xF9);
                        lvl = (sbyte)(L(0x100) - 8);
                        if (lvl < x)
                            lvl = x;
                        break;
                    }
                    case 1:
                        lvl = (sbyte)(L(0xFD) - 7);
                        if (lvl < 1)
                            lvl = 0;
                        break;
                    case 3:
                    {
                        sbyte x = L(0xFE);
                        lvl = (sbyte)(L(0xFD) - 8);
                        byte robe = r[CokMoons.RobeOffset];
                        if (memory is not null && S(0xFE) > 0 && robe != 0) // no memory (a bare test): no moon
                        {
                            ushort phase = CokMoons.Phase(memory, robe);
                            if (phase == 0)
                                x--;
                            else if (phase == 2 && S(0xFE) > 5)
                                x++;
                        }
                        if (lvl < x)
                            lvl = x;
                        break;
                    }
                    case 4:
                        lvl = 12;
                        break;
                }
            }
        }
        if (usingItem && castClass != 4)
            lvl = 6;
        return (byte)lvl;
    }
}
