using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness's turn undead in unit <c>tpov_00a1</c> (docs/re/pod-combat.md section 6): the target <c>:1329</c>
/// and the turning <c>:10d8</c>, from the menu's Turn (PoD <c>tpov_005f:0b14</c>) and the AI (PoD <c>tpov_0062:02c7</c>,
/// its test <c>:02b4</c>). Curse's <c>tpov_008d:1228</c> / <c>:1433</c> (<see cref="TurnUndead"/>) reworked: the
/// highest row at or below a limit, a failed roll lowering the limit instead of stopping, the count drawn at the first
/// target, PoD's table DS:09FB (11 columns) and the turned fleeing.
/// </summary>
public static class PodTurnUndead
{
    /// <summary>PoD's table DS:09FB: row (the creature's +0x13A) × 11 + column, signed bytes.</summary>
    public const int TableOffset = 0x09FB, Columns = 11;

    /// <summary>The creature's undead row (PoD +0x13A, signed; 0 = not undead).</summary>
    public const int RowByte = 0x13A;

    /// <summary>The row limit a turning starts with (PoD <c>:10d8</c> and the AI's test: 0x0D).</summary>
    public const byte RowLimit = 0x0D;

    /// <summary>
    /// PoD <c>tpov_00a1:1329</c>(creature, var limit, var target): the target nil; over the creature's enemies at any
    /// range (<c>tpov_00ec:2a6f</c>(c, 0xFF, 0), DS:AE8E) the one not turned (combat +0x0F = 0) whose row (+0x13A,
    /// signed) is above 0, above the best so far (starting at 0) and at most the limit: the highest such row, the first
    /// of equals. The limit := that row (0 for none). True when one was found.
    /// </summary>
    public static bool Target(Fight fight, IReadOnlyList<EclCharacter?> enemies, ref byte limit, out EclCharacter? target)
    {
        target = null;
        sbyte best = 0;
        bool found = false;
        foreach (var e in enemies)
        {
            if (e is null)
                continue;
            sbyte row = (sbyte)e.PoolsRecord[RowByte];
            if (fight.Record(e)[CombatRecord.Turned] == 0 && row > 0 && best < row && row <= (sbyte)limit)
            {
                best = row;
                target = e;
                found = true;
            }
        }
        limit = (byte)best;
        return found;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:10d8</c>(cleric): the line "turns undead" and a pause; the try count (combat +0x10) + 1; the limit
    /// 13, left 6, roll = 1d20 (first); the level L = the cleric level (<c>tpov_0102:1276</c>, class 0), or the paladin
    /// level (class 3) − 2 when that is higher; above 8: 9 (below 14) or 10; then less the global byte +0x0E (0 when that
    /// is above L). While a target is found (<see cref="Target"/>, the limit by reference) and the count is not 0: v = the
    /// table at row × 11 + L (signed); at the first target the count is drawn: v below 0 → 1d6 + 6, else 1d12 (the
    /// program's 0xFF stands for "not drawn"); roll ≥ |v|: affected, the target shown (<c>tpov_0135:141f</c>, panel);
    /// v above 0 → it flees (<c>tpov_00e2:149c</c>, status 3); else the line "is destroyed", off the map
    /// (<c>tpov_0135:0f14</c>), status 8, out of play; left − 1 when above 0; count − 1; count back to 1 when it reached 0
    /// with left above 0 and v below 0. Roll below |v|: the limit − 1 (a lower row is looked for). Nothing affected: the
    /// line "nothing happens". The teams counted (<c>tpov_00ec:2a17</c>), DS:AEDB = the end of actions
    /// <c>tpov_00ec:2cf6</c>.
    /// </summary>
    public static bool Run(Fight fight, EclCharacter cleric, PodTurnCalls calls)
    {
        calls.Line(cleric, PodTurnLine.Turns);
        fight.Record(cleric)[CombatRecord.TriedTurning]++;
        byte limit = RowLimit, left = 6;
        byte roll = FightRules.Dice(fight.Random, 1, 20);
        sbyte level = (sbyte)calls.ClassLevel(cleric, 0);
        if (level < calls.ClassLevel(cleric, 3) - 2)
            level = (sbyte)(calls.ClassLevel(cleric, 3) - 2); // the program asks again
        if (fight.Dqk && cleric[CreatureField.Deity] == DkkTurnUndead.StrongerDeity)
            level += 2; // 0x25E77, as Death Knights
        if (level > 8)
            level = level < 0x0E ? (sbyte)9 : (sbyte)10;
        byte g = calls.Global(0x0E);
        level = g > level ? (sbyte)0 : (sbyte)(level - g);
        byte count = 0xFF;
        bool affected = false;
        while (true)
        {
            if (!Target(fight, calls.Enemies(cleric), ref limit, out var t) || count == 0 || t is null)
                break;
            sbyte v = calls.Table((sbyte)t.PoolsRecord[RowByte] * Columns + level);
            if (count == 0xFF)
                count = v < 0 ? (byte)(FightRules.Dice(fight.Random, 1, 6) + 6) : FightRules.Dice(fight.Random, 1, 12);
            if (roll >= Math.Abs((int)v))
            {
                affected = true;
                calls.Shown(t);
                if (v > 0)
                    calls.Flees(t);
                else
                {
                    calls.Line(t, PodTurnLine.Destroyed);
                    calls.RemoveFromMap(t);
                    t[FightRules.Status] = (byte)CreatureStatus.Gone;
                    t[FightRules.InPlay] = 0;
                }
                if (left > 0)
                    left--;
                count--;
                if (count == 0 && left > 0 && v < 0)
                    count++;
            }
            else
                limit--;
        }
        if (!affected)
            calls.Line(null, PodTurnLine.NothingHappens);
        calls.CountTeams();
        return calls.EndActions(cleric);
    }
}

/// <summary>The lines PoD's turn undead prints.</summary>
public enum PodTurnLine { Turns, Destroyed, NothingHappens, Turned }

/// <summary>The routines PoD's turn undead calls (<see cref="PodTurnUndead"/>), each the fight's own port; the oracle
/// test replaces them.</summary>
public class PodTurnCalls(Fight fight, Func<int, sbyte> table)
{
    /// <summary>PoD <c>tpov_00ec:2a6f</c>(creature, 0xFF, 0): the enemies on the map (lane D's <see cref="PodAim"/>).</summary>
    public virtual IReadOnlyList<EclCharacter?> Enemies(EclCharacter c) =>
        (fight.PodAim ??= new PodAim(fight, new SpellTable(new Dictionary<int, SpellInfo>()))).NearList(c, 0xFF, false);
    /// <summary>PoD <c>tpov_0102:1276</c>(creature, class).</summary>
    public virtual byte ClassLevel(EclCharacter c, byte cls) => PodRecalc.Level(c.Record, cls);
    /// <summary>A global byte (DS:87F8's area).</summary>
    public virtual byte Global(int n) => fight.Memory.PodGlobals is { Length: > 0x0E } g ? g[n] : (byte)0;
    /// <summary>DS:09FB + <paramref name="index"/>, signed.</summary>
    public virtual sbyte Table(int index) => table(index);
    /// <summary>The target shown (<c>tpov_0135:141f</c>, the panel <c>tpov_00ec:0c95</c>): display.</summary>
    public virtual void Shown(EclCharacter t) => fight.PanelShown?.Invoke(t);
    /// <summary>PoD <c>tpov_00e2:149c</c>(text, 3, creature): it flees. In play: first its text "is turned" (CS:10AE,
    /// passed at <c>tpov_00a1:1275</c>) by <c>tpov_00ec:1b08</c>(creature, text, 10, 1) (<c>:14f3</c>; s188 lane T).</summary>
    public virtual void Flees(EclCharacter t)
    {
        if (t[FightRules.InPlay] != 0)
            Line(t, PodTurnLine.Turned);
        if (fight.OwnMoves is { } m)
            m.PutOutOfPlay(fight, t, CreatureStatus.Fled);
        else
        {
            t[FightRules.Status] = (byte)CreatureStatus.Fled;
            t[FightRules.InPlay] = 0;
        }
    }
    /// <summary>PoD <c>tpov_0135:0f14</c>(creature): off the map.</summary>
    public virtual void RemoveFromMap(EclCharacter t) => fight.Map?.Remove(t);
    /// <summary>A line (read s187 lane T): "turns undead" (CS:109E) by <c>tpov_00ec:1b08</c>(cleric, 10, 0) and the
    /// hold; "is destroyed" (CS:10B8) by <c>:1b08</c>(target, 10, 0), cleared after the removal (<c>:1bef</c>); "nothing
    /// happens" (CS:10C5) by <c>:1aac</c> (row 24, colour 10, the hold, the row cleared). Display: the front end's turn
    /// notices (<see cref="Noticed"/>), worded from the catalogue's CombatMsg keys at PoD's offsets.</summary>
    public virtual void Line(EclCharacter? c, PodTurnLine line) => Noticed?.Invoke(line switch
    {
        PodTurnLine.Turns => FightNotice.TurnsUndead,
        PodTurnLine.Destroyed => FightNotice.Destroyed,
        PodTurnLine.Turned => FightNotice.Turned,
        _ => FightNotice.NothingHappens,
    }, c);

    /// <summary>The front end's notices (the Client's combat chooser); null: the lines are not shown.</summary>
    public Action<FightNotice, EclCharacter?>? Noticed { get; set; }
    /// <summary>PoD <c>tpov_00ec:2a17</c>: the teams counted.</summary>
    public virtual void CountTeams() => FightRules.CountTeams(fight.List, fight.State);
    /// <summary>PoD <c>tpov_00ec:2cf6</c>(creature): the end of actions; true.</summary>
    public virtual bool EndActions(EclCharacter c)
    {
        FightRules.EndActions(fight.Record(c));
        return true;
    }
}
