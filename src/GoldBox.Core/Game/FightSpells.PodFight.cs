using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: the spell unit's routines that work on the combat map (tpov_00bb; docs/re/pod-spells.md
// section 8, s176 lane E3), confirmed by tools/scripts/pod_spell_fight_oracle.py (PodSpellFightTests).
public sealed partial class FightSpells
{
    /// <summary>[Test seam] Each call of the bolt's hit PoD <c>tpov_00bb:3716</c>(x, y, damage) (the fight oracle logs them).</summary>
    internal Action<int, int, int>? PodBoltHitSeen { get; set; }

    /// <summary>
    /// PoD <c>tpov_00bb:3716</c>(x, y, damage), the bolt's hit: the creature in the cell's slot (PoD
    /// <c>tpov_0135:060f</c>), if any, makes a saving throw of type 4 (modifier 0, PoD <c>tpov_00e2:12c9</c>) and takes the
    /// damage as non-weapon damage halved when saved (PoD <c>tpov_00e2:1d19</c>(c, damage, 2, saved)); the sound 0x12.
    /// DS:A7D2 stays as the routine set it. No last-slot test (Curse's <c>:3986</c> had one).
    /// </summary>
    private void PodBoltHit(CombatMap map, int x, int y, int damage)
    {
        PodBoltHitSeen?.Invoke(x, y, damage);
        var (slot, _) = map.Contents(x, y);
        if (slot != 0 && map.SlotCreature(slot) is { } c)
        {
            bool saved = Effects.SavingThrow(c, 4, 0);
            Effects.PodNonWeaponDamage(c, (ushort)damage, 2, saved);
        }
    }

    /// <summary>
    /// PoD <c>tpov_00bb:3783</c>(length, damage, bonus), the bolt of 51 (length 7, bonus) and 60 (length 3): the sound;
    /// the caster's square (c) and the aim (a, signed bytes); the aimed cell is hit first (<see cref="PodBoltHit"/>),
    /// its slot is the last one hit. left = 2 × length; DS:A7DC = 1; used = 0; dir = 1. While left: a line (PoD
    /// <c>tpov_0130:01a0</c> / <c>:0247</c>, <see cref="CotabLine"/>) from a to a + (a − c) × dir × left (16-bit). Stepping:
    /// the flight starts at the line's current cell; a line whose start is its end stops at once; else step until the
    /// line ends, a slot other than 0 and the last one hit, terrain 0, a move cost (DS:3EBA) above 1, or the walked
    /// distance (a byte) reaching left. Terrain 0 leaves nothing more (left = 0). A cell off the map goes back to the
    /// cell before. The flight; the cell is hit unless its slot is the last one hit; that slot becomes the last.
    /// A move cost above 1 with global byte 0x21 = 1: the rebound: the aim moves to the cell, dir = −1, and with the
    /// bonus, a line from there back to the caster shorter than 9 doubles the walked distance (bonus gone). Then
    /// used := walked − used (a byte, at least 2); left −= used (0 when not above); used := walked. Left 0 ends; a move
    /// cost above 1 indoors (0x21 = 1) starts a new line (used kept), otherwise the same line goes on. DS:A7DC = 0.
    /// <b>Machine artifact:</b> when the caster stands on the aimed square the first line's start is its end and the
    /// program compares an unset stack byte as the slot (a second hit on that square); here no second hit (rule (b)).
    /// </summary>
    internal void PodBoltFor(int length, int damage, bool bonus) => PodBolt(length, damage, bonus);

    private void PodBolt(int length, int damage, bool bonus)
    {
        if (_fight?.Geometry is not CombatMap map || Current is not { } cur || !map.OnMap(cur))
        {
            Diag("(b) a host without that part (play wires it): PoD's bolt tpov_00bb:3783 needs the combat map; skipped");
            return;
        }
        // no sound here: PoD's bolt tpov_00bb:3783 plays none (the cast's flight played DS:3DFA, tpov_00bb:1421)
        var (sx0, sy0) = map.Position(cur);
        int cx = (sbyte)(byte)sx0, cy = (sbyte)(byte)sy0;
        int ax = (sbyte)(byte)Aim.X, ay = (sbyte)(byte)Aim.Y;
        PodBoltHit(map, ax, ay, damage);
        var (lastSlot, terrain) = map.Contents(ax, ay);
        int slot = lastSlot; // the program's unset byte on a degenerate first line (see above)
        int left = (ushort)(length * 2);
        Effects.Cells.MultiTarget = 1;
        byte used = 0;
        int dir = 1;
        while (left != 0)
        {
            var line = new CotabLine(ax, ay, (short)(ax + (short)((ax - cx) * dir) * left), (short)(ay + (short)((ay - cy) * dir) * left));
            bool newLine, ranOff = false; // kept for the whole line, as the program does
            do
            {
                int fx = (sbyte)(byte)line.Cx, fy = (sbyte)(byte)line.Cy;
                if (line.Sx != line.Ex || line.Sy != line.Ey)
                {
                    while (true)
                    {
                        int px = line.Cx, py = line.Cy;
                        bool moved = line.Step();
                        (slot, terrain) = map.Contents(line.Cx, line.Cy);
                        if (!moved || (slot != 0 && slot != lastSlot) || terrain == 0 || map.Tables.Cost(terrain) > 1 ||
                            line.Dist >= left)
                        {
                            if (line.Cx is < 0 or > 0x31 || line.Cy is < 0 or > 0x18)
                            {
                                ranOff = true;
                                line.Cx = (short)px;
                                line.Cy = (short)py;
                            }
                            break;
                        }
                    }
                }
                if (terrain == 0)
                    left = 0;
                bool offMap = Dqk && ranOff; // 0x56E32: a bolt that ran off the map does not come back
                F.Flight?.Invoke(FlightAnimation.Bolt(fx, fy, line.Cx, line.Cy));
                if (lastSlot != slot)
                    PodBoltHit(map, line.Cx, line.Cy, damage);
                lastSlot = slot;
                bool indoors = (PodMemory ?? _fight.Memory).PodGlobals[0x21] == 1;
                bool wall = map.Tables.Cost(terrain) > 1;
                if (wall && indoors && !offMap)
                {
                    ax = line.Cx;
                    ay = line.Cy;
                    dir = -1;
                    var back = new CotabLine(ax, ay, cx, cy);
                    while (back.Step())
                    {
                    }
                    if (bonus && back.Dist <= 8)
                        line.Dist = (byte)(line.Dist * 2);
                    bonus = false;
                }
                used = (byte)(line.Dist - used);
                if (used < 2)
                    used = 2;
                left = used < left ? left - used : 0;
                used = line.Dist;
                newLine = left == 0 || (wall && indoors);
            }
            while (!newLine);
        }
        Effects.Cells.MultiTarget = 0;
    }

    /// <summary>
    /// PoD <c>tpov_00bb:1736</c>(length, width, aim y, aim x, caster y, caster x), the cone: Curse's
    /// <c>tpov_00c2:17cf</c> (<see cref="CotabCone"/>: the path, the aim moved on, the sight walk, the main line, the
    /// sides DS:0C56 / 0C5E then DS:0C46 / 0C4E (PoD's copies of Curse's tables), the targets without the current
    /// creature) with one change: <b>the sight walk's range is set</b>, 2 × length (a byte) as a word (Curse passed an
    /// unset stack word). The listing's sticky "already listed" flag and the side direction with no creature on the main
    /// line are the same original bugs as Curse's, fixed the same way (<see cref="CotabAsProgram"/> replays the first).
    /// Width 0xFF (the fire breath 0x5A) has no sides: the area search of radius 3 at the end square (PoD
    /// <c>tpov_0130:08d7</c>(end, 3, 0xFF, size 1)) writes its slots over the start of the main line's list (the rest of
    /// that list stays after them).
    /// </summary>
    internal bool PodCone(int length, int width, (int X, int Y)? origin = null) =>
        CotabCone(length, width, origin, range: (ushort)(byte)(length * 2), podEndArea: (x, y, listed) =>
        {
            if (_fight?.Geometry is not CombatMap map)
                return;
            map.PodAreaSearch(x, y, 3, 0xFF, 1);
            int k = 0;
            foreach (var t in map.Targets)
            {
                if (k < listed.Count)
                    listed[k] = t.Slot;
                else
                    listed.Add(t.Slot);
                k++;
            }
        });

    /// <summary>
    /// PoD <c>tpov_00bb:34ad</c>, 47 / 64 / 115 (Fireball, the wand, 115): DS:A7DC = 1; L = 1d3 × 2 + 1 for 64, else the
    /// casting level (cap 0). With global byte 0x21 = 0 the targets are rebuilt by the area search round the aim (PoD
    /// <c>tpov_0130:08d7</c>(aim, radius 2, filter 0xFF, size 1): every listed slot's creature, the caster too); else the
    /// pick's list stays (Curse tested VM $4BE6). The redraw; damage = L d6 (<c>tpov_00e2:13bf</c>, DS:A7D6 = L) plus L
    /// for 115, a word; element 9; the resolution with strength 0, no removal.
    /// </summary>
    private void PodFireball(int spell, EclCharacter caster)
    {
        if (Dqk)
        {
            DqkFireball(spell, caster); // 0x56BD9
            return;
        }
        PodA7DC = 1;
        byte level = PodId(spell) == 0x40 ? (byte)(Dice(1, 3) * 2 + 1) : CasterLevel(spell);
        if ((PodMemory ?? _fight?.Memory)?.PodGlobals[0x21] == 0)
        {
            if (_fight?.Geometry is CombatMap map)
            {
                map.PodAreaSearch((sbyte)(byte)Aim.X, (sbyte)(byte)Aim.Y, 2, 0xFF, 1);
                Targets.Clear();
                foreach (var c in map.TargetCreatures())
                    Targets.Add(c);
            }
            else
                Diag("(b) a host without that part (play wires it): PoD Fireball's area search (tpov_0130:08d7) needs the combat map; the list kept");
        }
        ushort damage = (ushort)(PodDamageDice(level, 6) + (spell == 0x73 ? level : 0));
        PodResolve(spell, 0, false, damage, 9, caster);
    }

    /// <summary>
    /// PoD <c>tpov_00bb:121c</c>(spell, ai 1, announce, var done) in a fight for a computer-run caster (the AI's cast
    /// <c>tpov_00a1:24cd</c>(spell, 1) and a spell begun earlier, PoD <c>tpov_0062:000f</c>): <see cref="CastNow"/> with
    /// the pick DS:AB3E entry 0 = PoD <c>tpov_00a1:1f46</c>(var found, ai 1, spell) (<see cref="PodAim.Pick"/>, the
    /// handlers' <see cref="EffectHandlers.PodFightPick"/>). Returns true when the routine ran.
    /// </summary>
    internal bool PodCastNowAi(Fight fight, EclCharacter caster, int spell) =>
        CastNow(fight, caster, spell, () => Effects.PodFightPick(fight, this, spell));

    /// <summary>PoD <c>tpov_00ec:1b08</c> with the caster's name and CS:24BE (<c>tpov_00a1:24cd</c>): the spell begins.</summary>
    internal void PodBeginsCasting(EclCharacter caster, int spell) => Event?.Invoke(caster, spell, EffectEvent.BeginsCasting);
}
