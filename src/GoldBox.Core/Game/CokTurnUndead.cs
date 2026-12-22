using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// CoK v1.2's turn undead in unit <c>tpov_0088</c> (docs/re/cok-rules.md section 2): the turning <c>:12b7</c> (the
/// table read at <c>:1397</c>) and its target search <c>:14a2</c>, from the menu's Turn (<c>tpov_0058:08d5</c>) and the
/// AI's gate (<c>tpov_005b:024b</c>, <see cref="MonsterAi.TryTurnUndeadCok"/>). Curse's <c>tpov_008d:1228</c> /
/// <c>:1433</c> (<see cref="TurnUndead"/>) reworked as PoD later has it (<see cref="PodTurnUndead"/>): the highest row
/// at or below a limit, a failed roll lowering the limit instead of stopping, the turned leaving the fight (status 3);
/// CoK's own: the 13-byte table DS:0444 (<see cref="FightKit.CokTurnUndead"/>), the unclamped column, the count drawn
/// first. Oracle: <c>tools/scripts/cok_turn_oracle.py</c> (<c>CokTurnUndeadTests</c>).
/// </summary>
public static class CokTurnUndead
{
    /// <summary>The target's row (signed; CoK record +0xDA).</summary>
    public static readonly CreatureField Row = CreatureField.UndeadTurnIndex;

    /// <summary>
    /// <c>tpov_0088:1397</c>: the column is the cleric level +0xF9 plus the old cleric level +0x101 times
    /// <c>tpov_00f7:0efb</c> (<see cref="CokRecalc.SecondClassActive"/>), a signed byte, + 2 for deity +0x5D = 2; no
    /// clamp (unlike Curse's 9 / 10 bands).
    /// </summary>
    public static sbyte Column(KrynnRecord cleric)
    {
        sbyte level = (sbyte)(cleric[CreatureField.Levels] + cleric[CreatureField.LevelsOld] * (CokRecalc.SecondClassActive(cleric) ? 1 : 0));
        if (cleric[CreatureField.Deity] == 2)
            level = (sbyte)(level + 2);
        return level;
    }

    /// <summary>The signed byte at DS:0444 + 13 × row + column (<paramref name="table"/> from DS:0444 on). Null when
    /// that lies outside the table's bytes: a degenerate level or row reads the program's memory past the table, not
    /// modelled (rule (b)).</summary>
    public static sbyte? Value(byte[] table, int row, int column)
    {
        int i = FightKit.CokTurnUndeadStride * row + column;
        return i >= 0 && i < table.Length ? (sbyte)table[i] : null;
    }

    /// <summary><see cref="Value"/> for <paramref name="cleric"/> against <paramref name="target"/>.</summary>
    public static sbyte? Value(byte[] table, KrynnRecord cleric, KrynnRecord target) =>
        Value(table, (sbyte)target[Row], Column(cleric));

    /// <summary>The row limit a turning starts with (<c>tpov_0088:12b7</c>: 0x0D).</summary>
    public const sbyte RowLimit = 13;

    /// <summary>
    /// <c>tpov_0088:14a2</c>(var limit, var target, creature): the target nil; over the creature's enemies at any range
    /// (<c>tpov_00e6:26e2</c>(0xFF, c), DS:714C) the one not turned (combat +0x10 = 0) whose row (+0xDA, signed) is
    /// above 0, above the best so far (starting at 0) and at most the limit: the highest such row, the first of equals.
    /// The limit := that row (0 for none). True when one was found.
    /// </summary>
    public static bool Target(Fight fight, IEnumerable<EclCharacter> enemies, ref sbyte limit, out EclCharacter? target)
    {
        target = null;
        sbyte best = 0;
        foreach (var e in enemies)
        {
            sbyte row = (sbyte)e[Row];
            if (fight.Record(e)[CombatRecord.Turned] == 0 && row > 0 && best < row && row <= limit)
            {
                best = row;
                target = e;
            }
        }
        limit = best;
        return target is not null;
    }

    /// <summary>
    /// <c>tpov_0088:12b7</c>(cleric): the line "turns undead" (CS:127D) and a pause; the tries (combat +0x11) + 1; the
    /// limit 13, left 6, count = 1d12, roll = 1d20 (<c>tpov_00db:1216</c>, both first); the column
    /// (<see cref="Column"/>). While a target is found (<see cref="Target"/>, the limit by reference) and the count is not
    /// 0: v = the table at 13 × row + column (signed); roll below |v|: the limit − 1 (a lower row is looked for); else
    /// affected, the target marked (<c>tpov_0116:12ef</c>) and its panel (<c>tpov_00e6:0af6</c>); v below 1: the line
    /// "is destroyed" (CS:1297), off the map (<c>tpov_0116:0e08</c>), status 8, out of play; else it leaves the fight
    /// with status 3 (<c>tpov_00db:133c</c>, the line CS:128D); left − 1 when above 0; count − 1, back to 1 when it
    /// reached 0 with left above 0 and v below 0. Nothing affected: the line "nothing happens" (CS:12A4). The teams
    /// counted (<c>tpov_00e6:268a</c>), DS:7199 = the end of actions <c>tpov_00e6:2964</c>.
    /// </summary>
    public static bool Run(Fight fight, EclCharacter cleric, CokTurnCalls calls)
    {
        if (fight.Dkk)
            return DkkTurnUndead.Run(fight, cleric, calls); // DKoK tpov_0089:119b
        calls.Line(cleric, FightNotice.TurnsUndead);
        fight.Record(cleric)[CombatRecord.TriedTurning]++;
        sbyte limit = RowLimit;
        byte left = 6;
        byte count = FightRules.Dice(fight.Random, 1, 12);
        byte roll = FightRules.Dice(fight.Random, 1, 20);
        sbyte column = Column(cleric.Record);
        bool affected = false;
        while (Target(fight, calls.Enemies(cleric), ref limit, out var t) && count != 0)
        {
            sbyte v = calls.Table(FightKit.CokTurnUndeadStride * (sbyte)t![Row] + column);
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
            {
                calls.Flees(t);
                fight.State.Sound.AmigaWord(Sound.CokAmigaSound.TurnWord); // CoK Amiga h96:1a4c; DOS plays nothing
            }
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

/// <summary>The routines CoK's turn undead calls (<see cref="CokTurnUndead.Run"/>), each the fight's own port; the oracle
/// test replaces them.</summary>
public class CokTurnCalls(Fight fight, Func<int, sbyte> table)
{
    /// <summary><c>tpov_00e6:26e2</c>(0xFF, c): the creature's enemies at any range (Curse's START 0x2FD3 search,
    /// <see cref="FightSearch.EnemiesNear"/>).</summary>
    public virtual IReadOnlyList<EclCharacter> Enemies(EclCharacter c) => FightSearch.EnemiesNear(fight, c, 0xFF);

    /// <summary>DS:0444 + <paramref name="index"/>, signed.</summary>
    public virtual sbyte Table(int index) => table(index);

    /// <summary>The target marked (<c>tpov_0116:12ef</c>(0, 3, t)) and its panel (<c>tpov_00e6:0af6</c>): display.</summary>
    public virtual void Shown(EclCharacter t) => fight.PanelShown?.Invoke(t);

    /// <summary><c>tpov_00db:133c</c>(text, 3, t) (Curse's <c>tpov_00e3:14a7</c>): in play, its line "is turned" (CS:128D)
    /// and it leaves the fight with status 3 (<see cref="FightMoves.PutOutOfPlay"/>).</summary>
    public virtual void Flees(EclCharacter t)
    {
        if (t[FightRules.InPlay] == 0)
            return;
        Line(t, FightNotice.Turned);
        if (fight.OwnMoves is { } m)
            m.PutOutOfPlay(fight, t, CreatureStatus.Fled);
        else
        {
            t[FightRules.Status] = (byte)CreatureStatus.Fled;
            t[FightRules.InPlay] = 0;
            fight.Map?.Remove(t);
        }
    }

    /// <summary><c>tpov_0116:0e08</c>(t): off the map, shown (Curse's <c>tpov_0121:0e6f</c>).</summary>
    public virtual void RemoveFromMap(EclCharacter t)
    {
        if (fight.Map is CombatMap shown)
            shown.Remove(t, shown: true);
        else
            fight.Map?.Remove(t);
    }

    /// <summary>A line through <c>tpov_00e6:1883</c> (the creature's name, colour 10) or <c>:1827</c> (nothing happens):
    /// the front end's turn notices (<see cref="Noticed"/>).</summary>
    public virtual void Line(EclCharacter? c, FightNotice notice) => Noticed?.Invoke(notice, c);

    /// <summary>The front end's notices (the Client's combat chooser); null: the lines are not shown.</summary>
    public Action<FightNotice, EclCharacter?>? Noticed { get; set; }

    /// <summary><c>tpov_00e6:268a</c>: the teams counted.</summary>
    public virtual void CountTeams() => FightRules.CountTeams(fight.List, fight.State);

    /// <summary><c>tpov_00e6:2964</c>(c): the end of actions; true.</summary>
    public virtual bool EndActions(EclCharacter c)
    {
        FightRules.EndActions(fight.Record(c));
        return true;
    }
}
