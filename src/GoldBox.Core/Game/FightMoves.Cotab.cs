using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Curse of the Azure Bonds v1.3's step (unit <c>tpov_008d</c>, docs/re/cotab-fight.md "The step"): the free attacks
/// <c>:0954</c>, the move <c>:0748</c> with the guards <c>:065d</c>, and the terrain <c>tpov_00e3:0e47</c>. Taken when
/// <see cref="Fight.Program"/> is <see cref="FightProgram.Cotab"/>. Confirmed under emulation
/// (<c>cotab_moves_oracle.py</c>, <c>CotabMovesProgramTests</c>).
/// </summary>
public sealed partial class FightMoves
{
    /// <summary>
    /// Curse's step after the facing and the caller's own tests, shared by the turn menu's Move (<c>tpov_0057:0b26</c>)
    /// and the AI (<c>tpov_005a:09d1</c>'s tail): the free attacks (<see cref="FreeAttacksCotab"/>); a mover out of play
    /// after them ends its actions and nothing more happens; else the move (<see cref="MoveOneCotab"/>) <b>only while the
    /// movement left (+6) is not 0</b> (PoR always calls its move); out of play after it → actions end; then the terrain
    /// <c>tpov_00e3:0e47(1, c)</c> (<see cref="IFightEffects.TerrainCotab"/>). The callers then end the actions of a
    /// creature out of play or helpless.
    /// </summary>
    public void StepCotab(Fight fight, EclCharacter c, int direction) =>
        StepCotab(fight, c, () => FreeAttacksCotab(fight, c, direction), () => MoveOneCotab(fight, c, direction));

    /// <summary>The step's order and its tests on the free attacks and the move given (the oracle tests script those two:
    /// CokAiProgramTests).</summary>
    internal static void StepCotab(Fight fight, EclCharacter c, Action freeAttacks, Action move)
    {
        var rec = fight.Record(c);
        freeAttacks();
        if (c[FightRules.InPlay] == 0)
        {
            FightRules.EndActions(rec);
            return;
        }
        if (rec[CombatRecord.Movement] != 0)
            move();
        // SotSB's AI step tpov_0090:08ce ends the actions of a creature out of play or helpless (tpov_0151:0e75) here,
        // before the terrain tpov_0145:0c52(1, c), and not after it (read s160); its menu Move tpov_0089:1194 tests the
        // helpless status after the terrain, as Curse's callers do.
        if (c[FightRules.InPlay] == 0 || ((fight.Sotsb || fight.Cok) && fight.SotsbAiStepping && FightRules.IsHelpless(c)))
            FightRules.EndActions(rec);
        fight.Effects.TerrainCotab(c, fight.State, true);
    }

    /// <summary>
    /// <c>tpov_008d:0954</c>, the free attacks before a step: PoR's 0x130AD (<see cref="AttacksOfOpportunity"/>) on the
    /// Curse record, the same in every part run under emulation: the enemies adjacent now (<c>tpov_00ed:25e0</c>, range
    /// 1) less those still adjacent one step on; each, while the mover is in play, not helpless (<c>tpov_00ed:0bdb</c>,
    /// the ids DS:27CC–27CF = PoR's), able to target the mover (<c>:1143</c>), with neither effect 0x4B nor 0x4A, and
    /// with initiative (combat +3) above 0, or not attacked this turn (+0x0F = 0), or the mover in the cone of one of its
    /// facing − 2 … + 2 (<c>tpov_011c:054a</c>), makes one attack from behind (<c>:19db</c> with 1) in its last phase
    /// with attacks left (at least 1); its +0x0A–0x0D put back after; the mover's panel when still in play. DS:75FF /
    /// DS:7600 = 1 (display).
    /// </summary>
    public void FreeAttacksCotab(Fight fight, EclCharacter c, int direction)
    {
        if (fight.Pod)
            FreeAttacksPod(fight, c, direction); // PoD tpov_00a1:0979 (FightMoves.Pod.cs)
        else if (fight.Sotsb)
            FreeAttacksSotsb(fight, c, direction); // tpov_00c9:0902
        else if (fight.Cok)
            FreeAttacksCok(fight, c, direction); // tpov_0088:0986 (FightMoves.Cok.cs)
        else
            AttacksOfOpportunity(fight, c, direction);
    }

    /// <summary>
    /// <c>tpov_008d:0748</c>, the one-square move (PoR 0x12F0D). <b>The cost is the destination cell's terrain</b> (one
    /// cell: the slot's square plus the direction, whatever the icon's size), its cost byte (DS:26A4 + 4 × terrain) × 3
    /// for a diagonal (odd direction), × 2 otherwise, kept as a byte (PoR: 3 or 2 whatever the terrain). Cost above the
    /// movement left (+6): +6 = 0, <b>and the creature still moves</b> (PoR refuses the move); else +6 − cost. The slot
    /// moves, the grid is rebuilt (<c>tpov_0121:03e7</c>), +0x0F and +0x12 = 0, the step sound (<c>root:69b0</c>), the
    /// guards (<see cref="GuardsAttack"/>, <c>:065d</c>: PoR's with Curse's attack), and then a creature out of play or
    /// helpless has +6 = 0. Display: <see cref="Fight.StepDrawing"/> / <see cref="Fight.StepDrawn"/> as PoR's.
    /// </summary>
    public void MoveOneCotab(Fight fight, EclCharacter c, int direction)
    {
        var rec = fight.Record(c);
        int slot = Map.Slot(c);
        var (x, y) = Map.SlotPosition(slot);
        int nx = (sbyte)(byte)(x + CombatTables.DirDx[direction & 0xFF]), ny = (sbyte)(byte)(y + CombatTables.DirDy[direction & 0xFF]);
        byte terrain = RawCell(nx, ny);
        byte cost = (byte)(Map.Tables.Cost(terrain) * ((direction & 1) != 0 ? 3 : 2));
        if (rec[CombatRecord.Movement] < cost)
            rec[CombatRecord.Movement] = 0;
        else
            rec[CombatRecord.Movement] -= cost;
        fight.StepDrawing?.Invoke(c, (nx, ny)); // tpov_0121:0730 / 09dd / 0572
        Map.SetSlotPosition(slot, nx, ny);
        Map.Rebuild();
        fight.StepDrawn?.Invoke(c, (x, y)); // tpov_0121:09dd
        rec[CombatRecord.FlankCount] = 0;
        rec[CombatRecord.FlankSpread] = 0;
        if (fight.Pod)
            fight.State.Sound.PodEffect(Sound.PodSoundWords.Step); // PoD tpov_00a1:093d (DS:3DFE)
        else
            fight.State.Sound.Cue(Sound.SoundCue.Step, Sound.CokAmigaSound.MoveWord(Map.SlotSize(slot))); // root:69b0
        if (fight.Pod)
            GuardsAttackPod(fight, c); // PoD tpov_00a1:067f
        else
            GuardsAttack(fight, c);
        if (c[FightRules.InPlay] == 0 || FightRules.IsHelpless(c))
            rec[CombatRecord.Movement] = 0;
    }

    /// <summary>The arena byte at <c>[DS:6EAC] + 7 + y × 50 + x</c> as the program reads it (signed x and y); a read
    /// outside the arena's 0x4E9 bytes gives 0 (rule (b), unreachable: the program reads whatever lies there, but the
    /// callers' tests keep the square on the arena).</summary>
    private byte RawCell(int x, int y)
    {
        int i = CombatArena.HeaderSize + y * CombatArena.Width + x;
        return i >= 0 && i < CombatArena.Size ? Map.Arena.Bytes[i] : (byte)0;
    }
}
