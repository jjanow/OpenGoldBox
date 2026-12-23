using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness's step parts in unit <c>tpov_00a1</c> (docs/re/pod-combat.md section 6): the free attacks
/// <c>:0979</c>, the flee <c>:0daa</c> and the guards <c>:067f</c> (<see cref="GuardsAttackPod"/>); the move <c>:076d</c>
/// is SotSB's (<see cref="MoveOneCotab"/>) instruction for instruction but for PoD's record and data offsets. Taken when <see cref="Fight.Pod"/> is set.
/// </summary>
public sealed partial class FightMoves
{
    /// <summary>The calls PoD's free attacks and flee make; the oracle tests replace them.</summary>
    internal PodMoveCalls? PodCalls { get; set; }

    private PodMoveCalls Calls(Fight fight) => PodCalls ??= new PodMoveCalls(fight, this);

    internal bool IsInConePublic(EclCharacter from, EclCharacter to, int dir) => IsInCone(from, to, dir);

    /// <summary>
    /// PoD <c>tpov_00a1:0979</c>(direction, mover), the free attacks before a step: SotSB's <c>tpov_00c9:0902</c>
    /// (<see cref="FreeAttacksSotsb"/>) with PoD's enemy count <c>tpov_00ec:2a6f</c>(0, 1, mover) (the list DS:AE8E) and
    /// target test <c>tpov_00a1:0fae</c>(0, mover, attacker), <b>an adjacent enemy carrying effect 0x1B
    /// (<c>tpov_00ec:27c1</c>) left out</b> (with the helpless <c>tpov_00ec:0e7a</c> and the forced to flee, combat +0x0F),
    /// and the weapon tests <c>tpov_00ec:3280</c> / <c>:32c3</c> (no type 0x43 rule). Those still adjacent from the square
    /// one step on (the slot moved there for the count and back) are struck out. Each one left, while the mover is in
    /// play: may it target the mover, with no ranged weapon or a throwable one: for f = facing + 6 .. facing + 10 the
    /// first that passes (initiative +3 above 0, or the flank count +0x0E 0, or the mover in its cone
    /// <c>tpov_0130:0549</c>(f mod 8)): the phase (2 when +0x168 is 0, else 1; the last of 1, 2 with attacks left; none →
    /// that phase gets 1) in +4, its target +9 kept, the attack <c>tpov_00a1:18b9</c> from behind with no ammunition,
    /// +9 put back, the mover's panel when still in play.
    /// </summary>
    public void FreeAttacksPod(Fight fight, EclCharacter c, int direction)
    {
        var calls = Calls(fight);
        var near = calls.Enemies(c);
        if (near.Count == 0)
            return;
        var kept = new List<EclCharacter?>();
        foreach (var a in near)
            if (a is not null && !calls.Helpless(a) && fight.Record(a)[CombatRecord.Turned] == 0 && !calls.HasEffect(a, 0x1B))
                kept.Add(a);
        var after = calls.EnemiesAfterStep(c, direction);
        for (int i = 0; i < kept.Count; i++)
            if (after.Any(e => ReferenceEquals(e, kept[i])))
                kept[i] = null;
        foreach (var attacker in kept)
        {
            if (attacker is null || c[FightRules.InPlay] == 0)
                continue;
            if (!calls.CanTarget(c, attacker))
                continue;
            if (calls.Ranged(attacker) && !calls.Thrown(attacker))
                continue;
            var a = fight.Record(attacker);
            byte facing = a[CombatRecord.Facing];
            for (int f = (byte)(facing + 6); f <= (byte)(facing + 10); f++)
            {
                if ((sbyte)a.InitiativeValue < 1 && a[CombatRecord.FlankCount] != 0 && !calls.InCone(attacker, c, f % 8))
                    continue;
                int phase = attacker[FightRules.BaseAttacksPrimary] == 0 ? 2 : 1;
                for (int p = 1; p <= 2; p++)
                    if (attacker[FightRules.AttacksLeft + p] != 0)
                        phase = p;
                if (attacker[FightRules.AttacksLeft + phase] == 0)
                    attacker[FightRules.AttacksLeft + phase] = 1;
                a[CombatRecord.AttackPhase] = (byte)phase;
                var saved = a.Other;
                if (!(fight.Dqk && Fight.DqkNoFreeAttack.Any(id => calls.HasEffect(attacker, id)))) // 0x25646
                    calls.Attack(attacker, c);
                a.Other = saved;
                if (c[FightRules.InPlay] != 0)
                    calls.Panel(c); // DS:AEEF = 1, tpov_00ec:0c95
                break;
            }
        }
    }

    /// <summary>
    /// PoD <c>tpov_00a1:067f</c>(mover), the guards after a step (called by the move <c>:076d</c>): SotSB's
    /// <c>tpov_00c9:060e</c> (<see cref="GuardsAttack"/>) with PoD's enemy count <c>tpov_00ec:2a6f</c>(0, 1, mover) (the
    /// list DS:AE8E, pointers DS:A583). For each in list order, while the mover is in play (+0x1EE): one on guard (combat
    /// +6) and not helpless (<c>tpov_00ec:0e7a</c>): the view on the mover's square (<c>tpov_0135:0a4d</c>(x, y, 2, 8)),
    /// guard := 0, the mover notes the attack (<c>tpov_00a1:182a</c>) and the guard attacks it (<c>tpov_00a1:18b9</c>(var
    /// done, nil, 0, mover, guard): not from behind). Confirmed under emulation (<c>pod_attack_oracle.py guards</c>).
    /// </summary>
    public void GuardsAttackPod(Fight fight, EclCharacter c)
    {
        var calls = Calls(fight);
        foreach (var guard in calls.Enemies(c))
        {
            if (c[FightRules.InPlay] == 0 || guard is null)
                continue;
            var g = fight.Record(guard);
            if (g[CombatRecord.Guarding] == 0 || calls.Helpless(guard))
                continue;
            calls.GuardView(c);
            g[CombatRecord.Guarding] = 0;
            calls.GuardAttack(guard, c);
        }
    }

    /// <summary>
    /// PoD <c>tpov_00a1:0daa</c>(creature), the flee: SotSB's <c>tpov_00c9:0d3b</c> (<see cref="FleeSotsb"/>) with PoD's
    /// enemy count <c>tpov_00ec:2a6f</c>(0, 0xFF, c), its movement <c>tpov_00ec:12e6</c> (the global byte 0x1B) shifted
    /// right once (unsigned) and the fastest enemy <c>tpov_00a1:29d4</c> (<see cref="PodFightRules.FastestEnemyMove"/>):
    /// away with no enemy, a slower fastest enemy, or an equal one and 1d2 = 1. Away: put out of play, fled
    /// (<c>tpov_00e2:149c</c>, its message first); else the message. The actions end (<c>tpov_00ec:2cf6</c>), whose 1 the
    /// program returns either way: so does this (every caller ends the move after one try).
    /// </summary>
    public bool FleePod(Fight fight, EclCharacter c)
    {
        var calls = Calls(fight);
        bool away = false;
        if (fight.Dqk && fight.DqkTerrain == Fight.DqkFiveHeads)
        {
            // 0x25B86: nobody escapes the five-headed dragon
        }
        else if (calls.EnemiesInRange(c, 0xFF) == 0)
            away = true;
        else
        {
            byte own = (byte)(calls.Movement(c) >> 1);
            byte fastest = calls.FastestEnemy(c);
            if (fastest < own)
                away = true;
            else if (fastest == own && FightRules.Dice(fight.Random, 1, 2) == 1)
                away = true;
        }
        if (!away || c[FightRules.InPlay] != 0)
            fight.State.FleeMessage?.Invoke(c, away);
        if (away)
            calls.Fled(c);
        calls.EndActions(c);
        return true;
    }
}

/// <summary>The routines PoD's free attacks and flee call (<see cref="FightMoves.FreeAttacksPod"/>,
/// <see cref="FightMoves.FleePod"/>), each the fight's own port.</summary>
internal class PodMoveCalls(Fight fight, FightMoves moves)
{
    // a fight built without the PoD kit gets its own (the count and the target test read no spell)
    private PodAim Aim => fight.PodAim ??= new PodAim(fight, new SpellTable(new Dictionary<int, SpellInfo>()));

    private byte Global(int n) => fight.Memory.PodGlobals is { Length: > 0x1B } g ? g[n] : (byte)0;

    /// <summary>PoD <c>tpov_00ec:2a6f</c>(0, 1, creature): the adjacent enemies (DS:AE8E).</summary>
    public virtual List<EclCharacter?> Enemies(EclCharacter c) => Aim.NearList(c, 1, false);

    /// <summary>The same count with the creature's slot one step on in <paramref name="direction"/> (and back).</summary>
    public virtual List<EclCharacter?> EnemiesAfterStep(EclCharacter c, int direction)
    {
        if (fight.Geometry is not CombatMap map)
            return [];
        int slot = map.Slot(c);
        var (x, y) = map.SlotPosition(slot);
        map.SetSlotPosition(slot, (sbyte)(byte)(x + CombatTables.DirDx[direction & 0xFF]),
            (sbyte)(byte)(y + CombatTables.DirDy[direction & 0xFF]));
        var list = Aim.NearList(c, 1, false);
        map.SetSlotPosition(slot, x, y);
        return list;
    }

    /// <summary>PoD <c>tpov_00ec:2a6f</c>(0, range, creature): the count.</summary>
    public virtual int EnemiesInRange(EclCharacter c, int range) => Aim.NearList(c, range, false).Count;
    /// <summary>PoD <c>tpov_00ec:0e7a</c>.</summary>
    public virtual bool Helpless(EclCharacter c) => FightRules.IsHelpless(c);
    /// <summary>PoD <c>tpov_00ec:27c1</c>(creature, id).</summary>
    public virtual bool HasEffect(EclCharacter c, byte id) => c.HasEffect(id);
    /// <summary>PoD <c>tpov_00a1:0fae</c>(0, mover, attacker).</summary>
    public virtual bool CanTarget(EclCharacter mover, EclCharacter attacker) => Aim.CanTarget(false, mover, attacker);
    /// <summary>PoD <c>tpov_00ec:3280</c>.</summary>
    public virtual bool Ranged(EclCharacter c) => FightRules.HasRangedWeapon(c, fight.Items);
    /// <summary>PoD <c>tpov_00ec:32c3</c>.</summary>
    public virtual bool Thrown(EclCharacter c) => FightRules.HasThrowableWeapon(c, fight.Items);
    /// <summary>PoD <c>tpov_0130:0549</c>(dir, mover's square, attacker's square): the mover in the attacker's cone.</summary>
    public virtual bool InCone(EclCharacter attacker, EclCharacter mover, int dir) => moves.IsInConePublic(attacker, mover, dir);
    /// <summary>PoD <c>tpov_00a1:18b9</c>(var done, nil, 1, mover, attacker).</summary>
    public virtual void Attack(EclCharacter attacker, EclCharacter mover) => fight.MakeAttack(attacker, mover, fromBehind: true);
    /// <summary>PoD <c>tpov_0135:0a4d</c>(x, y, 2, 8) on the mover's square, before a guard's attack.</summary>
    public virtual void GuardView(EclCharacter mover) => fight.GuardAttacking?.Invoke(mover);
    /// <summary>PoD <c>tpov_00a1:182a</c>(mover, guard) then <c>tpov_00a1:18b9</c>(var done, nil, 0, mover, guard).</summary>
    public virtual void GuardAttack(EclCharacter guard, EclCharacter mover) => fight.Attack(guard, mover);
    /// <summary>PoD <c>tpov_00ec:0c95</c>(mover): the panel.</summary>
    public virtual void Panel(EclCharacter c) => fight.PanelShown?.Invoke(c);
    /// <summary>PoD <c>tpov_00ec:12e6</c>(creature): the movement (<see cref="PodRoundStart.Movement"/>).</summary>
    public virtual byte Movement(EclCharacter c) => fight.PodMovement(c);
    /// <summary>PoD <c>tpov_00a1:29d4</c>(creature): the fastest enemy's movement / 2.</summary>
    public virtual byte FastestEnemy(EclCharacter c) => PodFightRules.FastestEnemyMove(fight.List, c, Movement);
    /// <summary>PoD <c>tpov_00e2:149c</c>(text, 3, creature): out of play, fled.</summary>
    public virtual void Fled(EclCharacter c) => moves.PutOutOfPlay(fight, c, CreatureStatus.Fled);
    /// <summary>PoD <c>tpov_00ec:2cf6</c>.</summary>
    public virtual void EndActions(EclCharacter c) => FightRules.EndActions(fight.Record(c));
}
