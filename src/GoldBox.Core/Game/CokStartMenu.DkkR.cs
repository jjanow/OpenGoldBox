using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Death Knights v1.10's hall (<c>tpov_0061:010b</c>, <c>:343c</c>) where it differs from Champions', docs/re/dkk-party.md
/// section 5.</summary>
public static partial class CokStartMenu
{
    /// <summary>
    /// Add's join test (<c>tpov_0061:343c</c>): Champions' walk (<see cref="AddTest"/>) without the paladin and evil rule. A
    /// character of the same name and id byte is in the party already; six PCs, eight members, three rangers.
    /// </summary>
    public static (bool Joins, AddRefusal? Refusal, int Pcs) DkkAddTest(IReadOnlyList<EclCharacter> party, EclCharacter c, int partySize)
    {
        if (party.Count == 0)
            return (true, null, 0);
        int pcs = 0, rangers = 0;
        bool matched = false;
        foreach (var m in party)
        {
            if (SameName(m.Record, c.Record) && m[CreatureField.RandomByte] == c[CreatureField.RandomByte])
            {
                matched = true;
                break;
            }
            if (!IsNpc(m))
                pcs++;
            if ((sbyte)m[CreatureField.Levels + 4] > 0)
                rangers++;
        }
        if (!matched && (IsNpc(c) ? partySize < 8 : pcs < 6) && (c[CreatureField.Levels + 4] == 0 || rangers < 3))
            return (true, null, IsNpc(c) ? pcs : pcs + 1);
        return (false, (sbyte)c[CreatureField.Levels + 4] > 0 && rangers > 2 ? AddRefusal.TooMany : null, pcs);
    }
}
