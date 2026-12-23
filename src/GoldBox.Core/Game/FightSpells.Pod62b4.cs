using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: spell 126's routine tpov_00bb:62b4 and the entry into the fight tpov_00e2:21fc it calls (s185
// lane C; FightSpells.Pod2860.cs).
public sealed partial class FightSpells
{
    /// <summary>[Test seam] Run <see cref="PodGate"/> as the program does at the map's edge (it never ends there).</summary>
    internal bool PodGateAsProgram { get; set; }

    /// <summary>
    /// PoD <c>tpov_00bb:62b4</c>, 126 (the gate): the creatures waiting in the creature list DS:9CF2 (along +0x1E3) with
    /// status 0x1ED = 9 come in, at most two, each beside a creature on the map. p := the list's first with status 9;
    /// q := the list's head; the square type looked for: 0x17 with global byte 0x21 set (outdoors), else 0x45. Round
    /// after round: when the direction d is past 7, q moves on along the list (to the caster DS:9CEE, and the last
    /// round, when q is nil, has no next, or has status 9) and d := 0. No p left or two placed ends it. p takes the
    /// caster's side (0x1EF); q's slot square (<c>tpov_0135:0ca2</c> / <c>:0cca</c>); for d = 0.. while none placed and
    /// d ≤ 7: the square one step in direction d (DS:3EAC / 3EB5); on the map (x 0..49, y 0..24, signed), no slot
    /// there and its terrain the type (<c>tpov_0135:060f</c>): p's slot (<c>tpov_0135:0d1a</c>) gets size +0x131 AND 7
    /// and that square, and p enters (<see cref="PodEnterFight"/>, its hit points +0xB2, "gates in"); placed: the count
    /// up, p := its next, and a next that is nil or not status 9 ends it. With none placed: the caster's line "summons
    /// is not answered" (<c>tpov_00ec:1b08</c>(caster, CS:629C, 1, row 10)).
    /// <b>Original bug, fixed:</b> a square off the map skips the step of d, so with q at the map's edge the program
    /// never ends; here d steps on. <see cref="PodGateAsProgram"/> keeps the program's way (stopped after 10,000 steps,
    /// with a diagnostic).
    /// </summary>
    private void PodGate(int spell, EclCharacter cur)
    {
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): PoD's tpov_00bb:62b4 needs the combat map; skipped");
            return;
        }
        var list = (Effects.List?.Invoke() ?? []).ToList();
        EclCharacter? Next(EclCharacter? c) => c is null ? null : list.IndexOf(c) is var i && i >= 0 && i + 1 < list.Count ? list[i + 1] : null;
        EclCharacter? p = list.FirstOrDefault(c => c.Pools[0x1ED] == 9);
        EclCharacter? q = list.Count > 0 ? list[0] : null;
        byte type = (PodMemory ?? _fight?.Memory)?.PodGlobals[0x21] != 0 ? (byte)0x17 : (byte)0x45;
        bool done = false;
        int dir = 0, placed = 0, steps = 0;
        do
        {
            if (dir > 7)
            {
                if (q is null || Next(q) is null || q.Pools[0x1ED] == 9)
                {
                    q = cur;
                    done = true;
                }
                else
                    q = Next(q);
                dir = 0;
            }
            if (p is null || placed == 2)
            {
                done = true;
                continue;
            }
            p.Pools[0x1EF] = cur.Pools[0x1EF];
            var (qx, qy) = map.SlotPosition(map.Slot(q));
            bool ok = false;
            do
            {
                int x = (sbyte)(byte)(qx + CombatTables.DirDx[dir]), y = (sbyte)(byte)(qy + CombatTables.DirDy[dir]);
                if (x is >= 0 and <= 0x31 && y is >= 0 and <= 0x18)
                {
                    var (slot, terrain) = map.Contents(x, y);
                    if (slot == 0 && terrain == type)
                    {
                        int s = map.Slot(p);
                        map.SetSlotSize(s, p.Pools[0x131] & 7);
                        map.SetSlotPosition(s, x, y);
                        ok = PodEnterFight(p, p.HpMax);
                        if (ok)
                        {
                            placed++;
                            p = Next(p);
                            if (p is null || p.Pools[0x1ED] != 9)
                                done = true;
                        }
                    }
                    dir++;
                }
                else if (!PodGateAsProgram)
                    dir++; // the fix (see above)
                else if (++steps > 10_000)
                {
                    Diag("PoD tpov_00bb:62b4 at the map's edge: the program never ends here; stopped");
                    return;
                }
            } while (!ok && dir <= 7);
        } while (!done);
        if (placed == 0)
            Effects.PodLine(cur, EffectTexts.PodNotAnswered); // PoD tpov_00ec:1b08(caster, CS:629C, 1, row 10)
    }

    /// <summary>
    /// PoD <c>tpov_00e2:21fc</c>(creature, hit points, text), a creature enters the fight: put on its slot's square
    /// (<c>tpov_0135:122b</c>(lay 1, y, x, creature), <see cref="CombatMap.TryPlace"/>); refused → false. Else status
    /// 0x1ED := 0, in play 0x1EE := 1, hit points 0x1FC := <paramref name="hp"/>; in a fight (DS:880C = 5) its icon shown
    /// (<c>tpov_0135:141f</c>(creature, 3, 0) with DS:AEF0 = 1, display); the effect message
    /// <c>tpov_00ec:2601</c>(creature, 1, text) ("gates in" from 126); the sides counted (<c>tpov_00ec:2a17</c>,
    /// <see cref="FightRules.CountTeams"/>); true. (Curse's <c>tpov_00e3:24c7</c>, PoR's 0x2C753, set the same three bytes
    /// on their records.)
    /// </summary>
    private bool PodEnterFight(EclCharacter c, int hp)
    {
        if (_fight?.Geometry is CombatMap map)
        {
            var (x, y) = map.SlotPosition(map.Slot(c));
            if (!map.TryPlace(c, x, y, true, F))
                return false;
        }
        c.Pools[0x1ED] = 0;
        c.Pools[0x1EE] = 1;
        c.Hp = hp;
        // tpov_0135:141f(creature, 3, 0) with DS:AEF0 = 1: the view stepped to the creature with margin 3 (its origin
        // the screen then shows; the port had left it out, so a creature gated in out of view was not seen)
        if (_fight?.Geometry is CombatMap shown && shown.PodSquares.GameMode == 5)
        {
            shown.PodSquares.Drawing = true;
            shown.PodSquares.Panel(0, 3, c);
        }
        Effects.EffectMessage(c, EffectTexts.PodGatesIn); // PoD tpov_00ec:2601(creature, 1, CS:6293)
        FightRules.CountTeams(Effects.List?.Invoke() ?? [], F);
        return true;
    }
}
