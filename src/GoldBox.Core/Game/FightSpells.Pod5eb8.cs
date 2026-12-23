using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: spell 124's routine tpov_00bb:5eb8 with its nested :5dbd (s185 lane C; FightSpells.Pod2860.cs).
public sealed partial class FightSpells
{
    /// <summary>PoD DS:0C65 + n and DS:0C69 + n (n = 1..4): the four aims of <c>tpov_00bb:5eb8</c> around the aimed
    /// square (x, y offsets: north-west, north-east, south-west, south-east).</summary>
    private static readonly sbyte[] PodBurstDx = [0, -1, 1, -1, 1], PodBurstDy = [0, -1, -1, 1, 1];

    /// <summary>
    /// PoD <c>tpov_00bb:5eb8</c>, 124: DS:A7DC = 1, DS:A7D2 = 9 (both left set). The caster's square (c: its slot's,
    /// <c>tpov_0135:0ca2</c> / <c>:0cca</c>) and the aim (a: DS:AE5B / AE5C as the routine began). Four passes n = 1..4:
    /// <list type="number">
    /// <item>The target list DS:AD3B zeroed (0x120 bytes; its count DS:AD3A is left to the cone).</item>
    /// <item>The burst square t by the nested <c>:5dbd</c>(n, mode), modes 1..4 until one returns true: range := 0xFF;
    /// mode 1 t = a + (DS:0C65 + n, DS:0C69 + n); mode 3 t = (a.x + DS:0C65 + n, a.y); modes 2 and 4 set t.x = a.x only
    /// (t.y stays as the last sight walk left it); then the sight walk <c>tpov_0130:03ec</c>(c, var t, var range)
    /// (<see cref="CombatMap.PodSightWalk"/>: a blocked walk moves t to where it stopped), range := range shr 1, its
    /// result returned. After four failures the last t stands.</item>
    /// <item>Display: the facing toward the aim (<c>tpov_0130:0549</c> from a direction byte the routine never sets
    /// presentation, s193), DS:AEF0 = 1, the caster's icon (<c>tpov_0135:0baf</c>), the sound 0x1E, the arrow picture
    /// <c>tpov_00ec:3e76</c>, the flight <c>tpov_00ec:1f07</c> from c to t. The aim DS:AE5B / AE5C := t. The picture
    /// <c>tpov_00ec:3b46</c>(DS:3E00, 0x17, 1).</item>
    /// <item>The cone <c>:1736</c>(length range (a byte), width 1, t, c) (<see cref="PodCone"/>): its targets the line
    /// targets; then the area search <c>tpov_0130:08d7</c>(t, radius 1, filter 0xFF, size 1)
    /// (<see cref="CombatMap.PodAreaSearch"/>) appends each listed slot's creature (the caster too; one on the line
    /// may be listed twice and is hit twice).</item>
    /// <item>Each target in play (0x1EE): 10d4 (<c>tpov_00e2:13bf</c>, DS:A7D6 = 10) as non-weapon damage
    /// <c>tpov_00e2:1d19</c>: a line target with no save (0, 0), an area target halved on a saving throw of type 4
    /// (<c>tpov_00e2:12c9</c>(t, 4, 0), drawn after the dice).</item>
    /// <item>The caster's icon redrawn when in view (<c>tpov_0135:0805</c> / <c>:0baf</c>, display).</item>
    /// </list>
    /// </summary>
    private void PodFourBursts(int spell, EclCharacter cur)
    {
        PodA7DC = 1;
        F.DamageFlags = 9;
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): PoD's tpov_00bb:5eb8 needs the combat map; skipped");
            return;
        }
        var (cx, cy) = map.SlotPosition(map.Slot(cur));
        int ax = (sbyte)(byte)Aim.X, ay = (sbyte)(byte)Aim.Y;
        int tx = 0, ty = 0, range = 0;
        for (int n = 1; n <= 4; n++)
        {
            Targets.Clear();
            bool seen = false;
            for (int mode = 1; mode <= 4 && !seen; mode++)
                seen = PodBurstSquare(map, n, mode, cx, cy, ax, ay, ref tx, ref ty, ref range);
            // :5f59–:5fbc (s211): the flight from c to t (slot 0x1E turned to the cone search's direction toward the
            // aim as it stands; the search starts from a byte the routine never sets: stack residue, s193; the shell from 0), the aim
            // := t, the burst (1, 0x17, DS:3E00) with its Random draws
            var (px, py) = Aim;
            F.Flight?.Invoke(FlightAnimation.PodTurnedFlight(cx, cy, (sbyte)(byte)tx, (sbyte)(byte)ty,
                map.DirectionToward(cx, cy, (sbyte)(byte)px, (sbyte)(byte)py)));
            Aim = ((byte)tx, (byte)ty);
            PodBurstAt(1, 0x17, (sbyte)(byte)tx, (sbyte)(byte)ty);
            PodCone((byte)range, 1, (cx, cy));
            int lineCount = Targets.Count;
            map.PodAreaSearch((sbyte)(byte)tx, (sbyte)(byte)ty, 1, 0xFF, 1);
            foreach (var t in map.Targets)
                Targets.Add(map.SlotCreature(t.Slot));
            for (int i = 0; i < Targets.Count; i++)
            {
                if (Targets[i] is not { } t || t[FightRules.InPlay] == 0)
                    continue;
                bool savedFirst = Dqk && i >= lineCount && Effects.SavingThrow(t, 4, 0); // 0x59259 rolls the save before the dice
                byte damage = PodDamageDice(10, 4);
                if (i < lineCount)
                    Effects.PodNonWeaponDamage(t, damage, 0, false);
                else
                {
                    bool saved = Dqk ? savedFirst : Effects.SavingThrow(t, 4, 0);
                    Effects.PodNonWeaponDamage(t, damage, 2, saved);
                }
            }
        }
    }

    /// <summary>PoD <c>tpov_00bb:5dbd</c>(n, mode), nested in <c>:5eb8</c> (its frame's c, a, t and range): see
    /// <see cref="PodFourBursts"/> step 2. t is kept as bytes (signed on the walk).</summary>
    private static bool PodBurstSquare(CombatMap map, int n, int mode, int cx, int cy, int ax, int ay,
        ref int tx, ref int ty, ref int range)
    {
        range = 0xFF;
        switch (mode)
        {
            case 1:
                tx = (sbyte)(byte)(ax + PodBurstDx[n]);
                ty = (sbyte)(byte)(ay + PodBurstDy[n]);
                break;
            case 2 or 4:
                tx = ax;
                break;
            case 3:
                tx = (sbyte)(byte)(ax + PodBurstDx[n]);
                ty = ay;
                break;
        }
        bool seen = map.PodSightWalk(cx, cy, ref tx, ref ty, ref range);
        range = (ushort)range >> 1;
        return seen;
    }
}
