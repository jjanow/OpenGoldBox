using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// PoD's target test and target search (docs/re/pod-combat-ai.md section 5): PoD <c>tpov_00a1:0fae</c> (Curse
/// <c>tpov_008d:1143</c>, SotSB <c>tpov_00c9:1144</c>) and PoD <c>tpov_00a1:3b4f</c> (SotSB <c>tpov_00c9:3bf1</c>,
/// <see cref="MonsterAi.AcquireTarget"/>), which in PoD walk the list from one random start instead of 20 random tries
/// and take an own-side flag for spells that help.
/// </summary>
public sealed partial class PodAim
{
    /// <summary>The effect triggers of the target test: 1 on the defender (with the attacker as the current creature),
    /// 0 on the attacker (with the defender as its target). Either may set DS:A7DA (<see cref="FightState.TargetBlocked"/>).</summary>
    public const int TriggerTargetDefender = 1, TriggerTargetAttacker = 0;

    /// <summary>[Test seam] The list <see cref="NearList"/> as the search reads it; null = <see cref="NearList"/>.</summary>
    public Func<EclCharacter, int, bool, List<EclCharacter?>>? NearListSeam { get; set; }

    /// <summary>The effect whose carrier's list puts the lure (DS:AEEA, here <see cref="FightState.SotsbLure"/>) first.</summary>
    public const byte LureEffect = 0x5B;

    /// <summary>
    /// PoD <c>tpov_00ec:2a6f</c>(own side, range, creature) (Curse <c>tpov_00ed:25e0</c>, SotSB <c>tpov_0151:2b70</c>):
    /// the area search round the creature's square (radius the range, no cone, its icon size; <see cref="AreaSeam"/>)
    /// kept to the other side (own side: the creature's side), in order (DS:A6E2, count DS:A6E4 when any was listed),
    /// their slots copied to DS:AE8E; for a carrier of 0x5B the first entry that is the lure changes places with the
    /// first. The count is the answer (<see cref="EnemiesNearSeam"/>'s default).
    /// </summary>
    public List<EclCharacter?> NearList(EclCharacter c, int range, bool own)
    {
        var (x, y) = Square(c);
        var listed = AreaList(x, y, range, Size(c));
        byte side = own ? c.PoolsRecord[PodFightRecord.Side] : OtherSide(c);
        var list = listed.Where(e => e.PoolsRecord[PodFightRecord.Side] == side).Select(e => (EclCharacter?)e).ToList();
        if (c.HasEffect(Fight.Dqk ? DqkLureEffect : LureEffect) && Fight.State.SotsbLure is { } lure)
        {
            int i = list.FindIndex(e => ReferenceEquals(e, lure));
            if (i > 0)
                (list[0], list[i]) = (list[i], list[0]);
        }
        return list;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:0fae</c>(own side, defender, attacker): may <paramref name="attacker"/> take
    /// <paramref name="defender"/> as its target. Nil → no; itself → yes. Else DS:A7DA := 0 and the defender's trigger 1
    /// runs with the attacker as the current creature (DS:9CEE, put back after); not blocked and (another side or
    /// <paramref name="own"/>) → the attacker's trigger 0 runs with its target (+9) set to the defender (put back
    /// after); a same-side defender without <paramref name="own"/> counts as blocked (DS:A7DA := 1). Yes when DS:A7DA is 0.
    /// </summary>
    public bool CanTarget(bool own, EclCharacter? defender, EclCharacter attacker)
    {
        if (defender is null)
            return false;
        if (ReferenceEquals(defender, attacker))
            return true;
        var st = Fight.State;
        st.TargetBlocked = 0;
        var saved = st.Current;
        st.Current = attacker;
        Fight.Effects.Trigger(TriggerTargetDefender, defender, st);
        st.Current = saved;
        if (st.TargetBlocked != 0)
            st.TargetBlocked = 1;
        else
        {
            if (defender.PoolsRecord[PodFightRecord.Side] == attacker.PoolsRecord[PodFightRecord.Side] && !own)
                st.TargetBlocked = 1;
            else
            {
                var rec = Fight.Record(attacker);
                var old = rec.Other;
                rec.Other = defender;
                Fight.Effects.Trigger(TriggerTargetAttacker, attacker, st);
                rec.Other = old;
            }
        }
        return st.TargetBlocked == 0;
    }

    /// <summary>
    /// PoD <c>tpov_00a1:3b4f</c>(own side, new target, relaxed, range, creature): the creature's target (+9) is kept
    /// unless <paramref name="forceNew"/>, or it is on the creature's own side (whatever <paramref name="own"/>), out of
    /// play (+0x1EE) or refused by <see cref="CanTarget"/>; else cleared. With none, up to two passes (the second with
    /// obstacles ignored, arena byte +6 = 1, unless <paramref name="forceNew"/>): the list (<see cref="NearListSeam"/>)
    /// and, when not empty, one roll 1d(count) for the start k; then at most count looks, k going round 1..count: an
    /// entry not struck out is taken (the target) when relaxed with obstacles ignored, or <see cref="CanTarget"/> lets
    /// it; else it is struck out (and the walk starts over at 1), and when none is left the pass ends. The arena byte is 0 at the end.
    /// </summary>
    public bool Search(EclCharacter c, int range, bool own, bool forceNew, bool relaxed)
    {
        var rec = Fight.Record(c);
        var t = rec.Other;
        if (forceNew || (t is not null && (t.PoolsRecord[PodFightRecord.Side] == c.PoolsRecord[PodFightRecord.Side]
                                           || t.PoolsRecord[PodFightRecord.InPlay] == 0 || !CanTarget(own, t, c))))
            rec.Other = null;
        bool found = rec.Other is not null, pass = false, lastPass = false;
        while (!found && !lastPass)
        {
            if (pass && !forceNew)
                SetIgnoreObstacles(true);
            var list = NearListSeam?.Invoke(c, range, own) ?? NearList(c, range, own);
            if (Fight.Dqk)
            {
                found = SearchListDqk(c, rec, list, own, relaxed); // PodAim.Dqk.cs
                lastPass = pass;
                pass = true;
                continue;
            }
            byte left = (byte)list.Count, count = left;
            byte k = 0;
            if (left != 0)
                k = Dice(left, 1);
            while (left != 0 && !found && count != 0)
            {
                left--;
                if (list[k - 1] is { } e)
                {
                    if ((relaxed && Fight.State.IgnoreObstacles) || CanTarget(own, e, c))
                    {
                        found = true;
                        rec.Other = e;
                    }
                    else
                    {
                        // the program's scan for an entry left reuses k: it ends at count, so the walk starts over at 1
                        list[k - 1] = null;
                        if (!list.Take(count).Any(x => x is not null))
                            count = 0;
                        k = count;
                    }
                }
                if (!found && ++k > count)
                    k = 1;
            }
            lastPass = pass;
            pass = true;
        }
        SetIgnoreObstacles(false);
        return found;
    }

    private void SetIgnoreObstacles(bool on)
    {
        Fight.State.IgnoreObstacles = on;
        if (Fight.Map is CombatMap map)
            map.Arena.LineMode = (byte)(on ? 1 : 0);
    }
}
