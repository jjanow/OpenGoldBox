using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's spells where they are not Curse's (<see cref="FightKit.Cok"/>).</summary>
public sealed partial class FightSpells
{
    /// <summary>CoK's spells (set by the CoK kit and the CoK camp).</summary>
    public bool Cok { get; init; }

    /// <summary>Death Knights of Krynn v1.10 (backlog step 5): set together with <see cref="Cok"/>, whose routines run where the
    /// two programs agree; a test for a Death Knights difference comes before the Champions one.</summary>
    public bool Dkk { get; init; }

    /// <summary>
    /// <c>tpov_0088:2337</c>, the picks one by one (area modes 1-7): spells 0x17 and 0x31 count the caster (DS:6096) as
    /// already listed. Curse's <c>tpov_008d:2231</c> has no such test.
    /// </summary>
    public static bool CokPickRefuses(int spell, EclCharacter caster, EclCharacter target) =>
        spell is 0x17 or 0x31 && ReferenceEquals(caster, target);

    /// <summary><c>tpov_0088:2337</c>'s mode 5 cost of a target: <see cref="CotabBudgetCost"/>'s on CoK's record, by
    /// icon size +0xCF for 0x4F, else by the level byte +0xD6 (signed).</summary>
    public static int CokBudgetCost(int spell, EclCharacter t) => spell == 0x4F
        ? t[CreatureField.Size] switch { 1 => 1, 2 or 3 => 2, 4 => 4, _ => 0 }
        : (sbyte)t[CreatureField.LevelHighest] switch { 0 or 1 => 1, 2 => 2, 3 => 4, _ => 8 };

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
            KrynnRecord r = cur.Record;
            const int cleric = 0, ranger = 4, mage = 5, knight = 7; // the level bytes' classes
            sbyte S(int cls) => (sbyte)r[CreatureField.Levels + cls];
            if (S(cleric) == 0 && S(mage) == 0 && S(knight) < 9 && S(ranger) < 8)
                lvl = 6;
            else
            {
                int f = CokRecalc.SecondClassActive(r) ? 1 : 0;
                sbyte L(int cls) => (sbyte)(S(cls) + (sbyte)r[CreatureField.LevelsOld + cls] * f);
                switch (castClass)
                {
                    case 0 or 2:
                    {
                        sbyte x = L(cleric);
                        lvl = (sbyte)(L(knight) - 8);
                        if (lvl < x)
                            lvl = x;
                        break;
                    }
                    case 1:
                        lvl = (sbyte)(L(ranger) - 7);
                        if (lvl < 1)
                            lvl = 0;
                        break;
                    case 3:
                    {
                        sbyte x = L(mage);
                        lvl = (sbyte)(L(ranger) - 8);
                        byte robe = r[CreatureField.Robe];
                        if (memory is not null && S(mage) > 0 && robe != 0) // no memory (a bare test): no moon
                        {
                            ushort phase = CokMoons.Phase(memory, robe);
                            if (phase == 0)
                                x--;
                            else if (phase == 2 && S(mage) > 5)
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
