using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// DKoK v1.10's turn undead <c>tpov_0089:119b</c> (docs/re/dkk-combat.md section 6): CoK's <see cref="CokTurnUndead"/> with
/// paladins, folded high columns, a script cell that makes turning harder, and a stronger count against undead that are
/// destroyed. The target search <c>tpov_0089:13bc</c> is CoK's (<see cref="CokTurnUndead.Target"/>). Oracle:
/// <c>tools/scripts/dkk_fight_oracle.py</c> (<c>DkkFightProgramTests</c>).
/// </summary>
public static class DkkTurnUndead
{
    /// <summary>The script cell (DS:8C2D + 0x1FF) taken off the column.</summary>
    public const ushort HarderCell = 0x4CFF;

    /// <summary>A paladin turns as a cleric two levels lower, so from level 3 on (<c>tpov_004e:0251</c>, <c>tpov_004b:08af</c>).</summary>
    public const int PaladinLag = 2;

    /// <summary>Levels: cleric byte 0x45, paladin byte 0x48.</summary>
    public const int Cleric = 0, Paladin = 3;

    /// <summary>The deity whose clerics turn as if two levels higher.</summary>
    public const int StrongerDeity = 2;

    /// <summary>The gate's level test: a cleric level above 0, or a paladin level above 2 (both signed).</summary>
    public static bool Turns(EclCharacter c) =>
        (sbyte)c[CreatureField.Levels + Cleric] > 0 || (sbyte)c[CreatureField.Levels + Paladin] > PaladinLag;

    /// <summary>
    /// The column: the greater of the cleric level and the paladin level - 2 (signed), + 2 for deity 2; above 8 it is 9 below
    /// 14, else 10; less <paramref name="harder"/>, or 0 when that is larger.
    /// </summary>
    public static sbyte Column(KrynnRecord cleric, byte harder)
    {
        sbyte level = (sbyte)cleric[CreatureField.Levels + Cleric];
        int paladin = (sbyte)cleric[CreatureField.Levels + Paladin] - PaladinLag;
        if (level < paladin)
            level = (sbyte)paladin;
        if (cleric[CreatureField.Deity] == StrongerDeity)
            level = (sbyte)(level + 2);
        if (level > 8)
            level = (sbyte)(level < 14 ? 9 : 10);
        return level < harder ? (sbyte)0 : (sbyte)(level - harder);
    }

    /// <summary>
    /// <c>tpov_0089:119b</c>(cleric): as <see cref="CokTurnUndead.Run"/>, but only the 1d20 is rolled first; the count is
    /// rolled at the first undead found: 1d6 + 6 when its table value v is negative, else 1d12.
    /// </summary>
    public static bool Run(Fight fight, EclCharacter cleric, CokTurnCalls calls)
    {
        calls.Line(cleric, FightNotice.TurnsUndead);
        fight.Record(cleric)[CombatRecord.TriedTurning]++;
        sbyte limit = CokTurnUndead.RowLimit;
        byte left = 6;
        byte roll = FightRules.Dice(fight.Random, 1, 20);
        sbyte column = Column(cleric.Record, (byte)fight.Memory.Read(HarderCell));
        int count = -1; // the program's byte 0xFF: not rolled yet
        bool affected = false;
        while (CokTurnUndead.Target(fight, calls.Enemies(cleric), ref limit, out var t) && count != 0)
        {
            sbyte v = calls.Table(FightKit.DkkTurnUndeadStride * (sbyte)t![CokTurnUndead.Row] + column);
            if (count == -1)
                count = v < 0 ? FightRules.Dice(fight.Random, 1, 6) + 6 : FightRules.Dice(fight.Random, 1, 12);
            if (roll < Math.Abs((int)v))
            {
                limit--;
                continue;
            }
            affected = true;
            calls.Shown(t);
            if (v < 1)
            {
                calls.Line(t, FightNotice.Destroyed);
                calls.RemoveFromMap(t);
                t[FightRules.Status] = (byte)CreatureStatus.Gone;
                t[FightRules.InPlay] = 0;
            }
            else
                calls.Flees(t);
            if (left > 0)
                left--;
            count--;
            if (count == 0 && left > 0 && v < 0)
                count++;
        }
        if (!affected)
            calls.Line(null, FightNotice.NothingHappens);
        calls.CountTeams();
        return calls.EndActions(cleric);
    }
}
