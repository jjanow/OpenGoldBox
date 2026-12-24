using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse of the Azure Bonds v1.3: the two spell routines of DS:72BA that work on the combat map itself, Dimension Door
// (tpov_00c2:4931) and Cloud Kill (tpov_00c2:4f95); docs/re/cotab-spells.md section 15. Each was read in the cotab13 project and
// confirmed under emulation (cotab_spell_oracle.py, kind "lowroutine" with a map; CotabMapSpellTests).
public sealed partial class FightSpells
{
    /// <summary>
    /// tpov_00c2:4931 Dimension Door (83), on the current character (DS:6520). When it carries 0x3A (held or drained):
    /// the target list around its square with range 1 (<c>tpov_011c:08d8</c>(x, y, 1, 0xFF, 1): the caster's own slot
    /// included) is walked in order; a creature carrying 0x90 (its record tested) or, without one, 0x8B, whose record's
    /// param (+3) is the caster's combat slot (DS:6D4F), loses its first 0x90 and its first 0x8B
    /// (<c>tpov_00e3:010a</c>, each with its removal handler). Then the caster's old cells are drawn again
    /// (<c>tpov_0121:0572</c>), it is put on the aimed square DS:7573 / 7574 (<c>tpov_0121:115a</c>(c, x, y, 0):
    /// <see cref="CombatMap.PlaceCotab"/>; a blocked square leaves it with icon size 0, off the map), drawn there and
    /// its line shown (row 10, <see cref="EffectEvent.SpellTeleported"/>). DS:6FB7 is not set. A blocked square (another
    /// creature there, terrain 0 or move cost 0xFF) is never offered to the player's aim (the cursor walk
    /// <c>tpov_008d:3395</c> refuses creatures and cost 0xFF, and terrain 0 blocks its line) but is what the AI's aim
    /// always picks (<c>tpov_008d:201c</c> → <c>:3e44</c>: an enemy's square; spell table +0x0E = 1); the program then
    /// leaves the caster off the map: an original bug, fixed (the caster stays where it was);
    /// <see cref="CotabAsProgram"/> keeps the program's way.
    /// </summary>
    private void CotabDimensionDoor(int spell, EclCharacter caster) => DimensionDoorOn(spell, caster, held: true);

    /// <summary>
    /// <c>tpov_00ba:4446</c> (id 83) Dimension Door, CoK: Curse's <see cref="CotabDimensionDoor"/> without the 0x3A part
    /// (read s222 S1): the caster's slot (<c>tpov_0116:0c43</c>) has its old cells drawn again (<c>:0500</c>), is put on
    /// the aimed square DS:710F / 7110 (<c>tpov_0116:10f3</c>(c, x, y, 0), CoK's <see cref="CombatMap.PlaceCotab"/>),
    /// drawn there (<c>:096b</c>) and its line shown (row 10). Program oracle tools/scripts/cok_dimdoor_oracle.py (s226,
    /// 4446 and 10f3 run live) and CokDimensionDoorProgramTests; Curse's blocked-square fix applies.
    /// </summary>
    private void CokDimensionDoor(int spell, EclCharacter caster) => DimensionDoorOn(spell, caster, held: false);

    private void DimensionDoorOn(int spell, EclCharacter caster, bool held)
    {
        var cur = Current ?? caster;
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): Curse's Dimension Door needs the combat map; skipped");
            return;
        }
        if (held && EffectHandlers.FindEffect(cur, 0x3A) is not null)
        {
            var (x, y) = map.Position(cur);
            map.BuildTargetList(x, y, 1, 0xFF, 1);
            foreach (var tg in map.Targets)
            {
                if (map.SlotCreature(tg.Slot) is not { } o)
                    continue;
                var rec = EffectHandlers.FindEffect(o, 0x90) ?? (Gtsf ? EffectHandlers.FindEffect(o, 0x96) : null) ?? EffectHandlers.FindEffect(o, 0x8B);
                if (rec is null || !ReferenceEquals(map.SlotCreature(rec[3]), cur))
                    continue;
                if (Gtsf)
                    Effects.RemoveEffect(o, 0x96); // tpov_00d3:4e2a
                Effects.RemoveEffect(o, 0x90);
                Effects.RemoveEffect(o, 0x8B);
            }
        }
        int slot = map.Slot(cur);
        var from = map.SlotPosition(slot);
        int size = map.SlotSize(slot);
        if (!map.PlaceCotab(cur, (sbyte)(byte)Aim.X, (sbyte)(byte)Aim.Y) && !CotabAsProgram)
        {
            // Original bug, fixed (docs/re/original-bugs.md "Curse: Dimension Door onto a taken square"): the program
            // leaves the caster in play with icon size 0, off the map for the rest of the fight (no move puts it back);
            // here it stays on the square it left (the spell spent). CotabAsProgram keeps the program's way.
            map.SetSlotPosition(slot, from.X, from.Y);
            map.SetSlotSize(slot, size);
            map.Rebuild();
        }
        Event?.Invoke(cur, spell, EffectEvent.SpellTeleported);
    }

    /// <summary>
    /// tpov_00c2:4f95 Cloud Kill (91): DS:6FB7 = 1. A new zeroed node goes at the end of the second cloud list DS:7579
    /// (<see cref="EffectHandlers.CotabClouds2"/>), numbered by the clouds the current character has there not counting
    /// the list's last node; the current character gets effect 0x5B for (casting level) minutes, param = number × 16 +
    /// level, removal on (handler 91 ends the cloud). The node: caster, number, the aimed square. For its nine cells
    /// (DS:27DD + i: the aimed square, then north and on clockwise): the slot there is kept; a cell whose terrain is not
    /// 0 and whose move cost is not 0xFF is clouded. The terrain kept under a cell is its own, except:
    /// <list type="bullet">
    /// <item>under a stinking cloud (0x1E): from the first node of the first list (in list order) with that cell (DS:27D9
    /// + j, j = 1..4) clouded and a kept terrain other than 0x1E and 0x1C; within that node the last such cell;</item>
    /// <item>under a cloudkill (0x1C): the same over the second list (the new node skipped, cells DS:27DD + j, j = 1..9);</item>
    /// <item>under a body (0x1F, with bodies on the map): the last body entry on the cell (the entry's pointer not
    /// tested, as Stinking Cloud: rule (b), Core takes the entry as listed).</item>
    /// </list>
    /// Clouded cells become 0x1C. Message (row 10), drawing, pause. Then every cell's slot that is not 0 gets the terrain
    /// check <c>tpov_00e3:0e47(1, c)</c>, in cell order. The program does not make the slots unique (unlike Stinking
    /// Cloud), so a creature over several cells is checked once per cell: an original bug, fixed (decided s108,
    /// docs/re/original-bugs.md "Curse: Cloud Kill checks a big creature once per square"): the slots are made unique as
    /// Stinking Cloud's (a later cell's equal slot dropped), each creature checked once; <see cref="CotabAsProgram"/>
    /// keeps the program's way.
    /// </summary>
    private void CotabCloudKill(int spell, EclCharacter caster)
    {
        Effects.Cells.MultiTarget = 1;
        byte lvl = CasterLevel(spell);
        var cur = Current ?? caster;
        var list = Effects.CotabClouds2;
        int n = list.Take(Math.Max(0, list.Count - 1)).Count(k => ReferenceEquals(k.Caster, cur));
        var cloud = new CotabCloud { Caster = cur, Index = (byte)n, X = (sbyte)(byte)Aim.X, Y = (sbyte)(byte)Aim.Y };
        list.Add(cloud);
        EffectHandlers.AddEffect(cur, 0x5B, lvl, (byte)(lvl + n * 16), true);
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): Curse's Cloud Kill needs the combat map; skipped");
            return;
        }
        // SotSB's tpov_0113:4f39 is this routine with its own square types (EffectHandlers.LayCloud); Curse's last
        // cell is written twice (the loop's last pass unrolled), SotSB's once: the same bytes.
        var slots = EffectHandlers.LayCloud(map, cloud, CotabCloud.Cells2, list, Effects.CotabClouds, CloudTypes, kill: true);
        Event?.Invoke(cur, spell, EffectEvent.SpellDeadlyCloudFormed);
        if (!CotabAsProgram) // original bug, fixed: one check per creature
            for (int i = 2; i <= 9; i++)
                for (int j = 1; j < i; j++)
                    if (slots[i] == slots[j])
                        slots[i] = 0;
        for (int i = 1; i <= 9; i++)
            if (slots[i] != 0 && map.SlotCreature(slots[i]) is { } c)
            {
                if (CotabCloudTerrain is { } hook)
                    hook(c);
                else if (Effects.Sotsb)
                    Effects.TerrainSotsb(c, true);
                else
                    Effects.TerrainCotab(c, true);
            }
    }
}
