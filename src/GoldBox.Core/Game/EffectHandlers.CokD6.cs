using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// CoK v1.2's effect handler 76 (tpov_0065:272a, s221 lane D6; docs/re/cok-effects.md section 2): a creature below half
// its hit points gates in the waiting creatures (status 9) around its foes, then loses its own effect 0x4C. Oracle:
// tools/scripts/cok_effects_d6_oracle.py, CokEffectsD6Tests.
public sealed partial class EffectHandlers
{
    /// <summary>The status of a creature waiting to be gated in (+0x188 = 9).</summary>
    public const byte CokWaiting = 9;

    /// <summary>[Test seam] Replaces the entry into the fight <c>tpov_00db:22b7</c>(creature, hit points, text) of handler
    /// 76 (<see cref="CokEnterFight"/>): its answer is whether the creature came in.</summary>
    internal Func<EclCharacter, byte, string, bool>? CokGateSeam { get; set; }

    /// <summary>
    /// <c>tpov_0065:272a</c> (id 76), on any call, when the creature's HP (+0x197) is below half its maximum (+0x62,
    /// shifted right once); else nothing. In the creature list (DS:609A, link +0x17F) the foe walk starts at the first
    /// creature on another side (+0x18A), the waiting walk at the first with status 9 (none: nothing gated). Around the
    /// foe, direction by direction (0..7, DS:1ED6 / 1EDF), a cell inside the map (x 0..49, y 0..24) that holds no
    /// creature and whose terrain is 0x17 (<c>tpov_0116:0493</c>) takes the waiting creature: its slot
    /// (<c>tpov_0116:0c43</c>) gets the cell and the icon size +0xCF AND 7 (DS:623F / 6240 / 6242 + 4 × slot), then it
    /// enters the fight with its maximum HP and "gates in" (CS:2721, <c>tpov_00db:22b7</c>, <see cref="CokEnterFight"/>);
    /// came in or not, the waiting walk takes the next creature in the list, and none or one not waiting ends the
    /// handler. One that came in ends the pass; the next pass goes on at the next direction of the same foe. After the
    /// eighth direction the foe walk takes the next creature in the list; one on the creature's own side ends the foes:
    /// one last pass then goes round the creature itself. Then effect 0x4C is removed (<c>tpov_00db:01e9</c>(c, 0x4C,
    /// nil), the first with that id).
    /// Original bugs, fixed (docs/re/original-bugs.md "CoK gate-in"): a cell off the map does not advance the direction
    /// (the program hangs); after a gate-in that failed with the waiting walk at its end, the program goes on gating
    /// the creature it stopped on (nil, or one not waiting, which then comes in at full HP; here the handler ends); the
    /// foe walk past the list's end compares the side byte of the nil record (here the walk ends there as at a
    /// creature of its own side; with no foe at all the program reads the nil record's square, here the one pass goes
    /// round the creature itself).
    /// </summary>
    private void CokGateIn(EclCharacter c)
    {
        if (c[CreatureField.Hp] >= c[CreatureField.HpMax] >> 1) // the program's bytes (+0x197 HP, +0x62 maximum)
            return;
        var list = List?.Invoke() ?? [];
        var map = Map;
        int bi = Next(list, x => x[Hostile] != c[Hostile]);
        int fi = Next(list, x => x[Status] == CokWaiting);
        bool done = false;
        int dir = 0;
        EclCharacter b = c;
        if (bi < 0) // original bug fixed: the program goes on with nil
            done = true;
        else
            b = list[bi];
        while (true)
        {
            if (dir > 7)
            {
                bi++;
                if (bi >= list.Count || list[bi][Hostile] == c[Hostile]) // past the end: original bug fixed
                {
                    done = true;
                    b = c;
                }
                else
                    b = list[bi];
                dir = 0;
            }
            if (fi < 0)
                break;
            if (map is null)
            {
                Diag("(b) a host without that part (play wires it): CoK's gate-in (76) needs the combat map; nothing gated");
                break;
            }
            var (bx, by) = map.Position(b);
            bool placed = false, exhausted = false;
            do
            {
                int x = (sbyte)(byte)(bx + CombatTables.DirDx[dir]), y = (sbyte)(byte)(by + CombatTables.DirDy[dir]);
                if (x is >= 0 and <= 0x31 && y is >= 0 and <= 0x18)
                {
                    var (slot, terrain) = map.Contents(x, y);
                    if (slot == 0 && terrain == 0x17)
                    {
                        var f = list[fi];
                        int k = map.Slot(f);
                        map.SetSlotPosition(k, x, y);
                        map.SetSlotSize(k, f[FightRules.Size] & 7);
                        F.Sound.AmigaWord(Sound.CokAmigaSound.GateWord); // CoK Amiga h27:2f4a, before it is known to come in; DOS plays nothing
                        placed = CokGateSeam is { } seam ? seam(f, f[0x62], CokD5Texts.GatesIn)
                            : CokEnterFight(f, f[0x62], CokD5Texts.GatesIn);
                        fi = fi + 1 < list.Count && list[fi + 1][Status] == CokWaiting ? fi + 1 : -1;
                        if (fi < 0) // the end; a failed gate-in then: original bug fixed (the program goes on gating the creature it stopped on)
                            exhausted = true;
                    }
                }
                dir++; // original bug fixed: the program does not count a cell off the map and hangs
            } while (!placed && !exhausted && dir <= 7);
            if (exhausted || done)
                break;
        }
        RemoveEffect(c, 0x4C);

        static int Next(IReadOnlyList<EclCharacter> l, Func<EclCharacter, bool> p)
        {
            for (int i = 0; i < l.Count; i++)
                if (p(l[i]))
                    return i;
            return -1;
        }
    }
}
