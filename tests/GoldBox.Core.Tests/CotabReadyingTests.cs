using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's AI readying <c>tpov_005a:1673</c> and the move / attack pass's DS:75FE (<c>tpov_005a:0db1</c>), read s132
/// (docs/re/cotab-fight.md "The monster AI" and "Turn").
/// </summary>
public class CotabReadyingTests
{
    private const int Staff = 0x10;

    private static BaseItemTable Items()
    {
        var t = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]);
        t.Set(Staff, BaseItemTable.Slot, 0);
        t.Set(Staff, 1, 2);    // two hands
        t.Set(Staff, 9, 1);    // 1d6
        t.Set(Staff, 10, 6);
        t.Set(Staff, 13, 1);   // usable by class bit 0
        return t;
    }

    private static (Fight F, EclCharacter C, byte[] Staff) Rig(FightProgram program)
    {
        var layout = program == FightProgram.Cotab ? CreatureLayout.Cotab : CreatureLayout.Por;
        var c = new EclCharacter(null, program == FightProgram.Cotab ? 0x1A6 : 0x11D, layout)
        {
            [MonsterAi.ClassMask] = 1,
            [MonsterAi.NaturalDice] = 1,
            [MonsterAi.NaturalSides] = 2,
            [FightRules.InPlay] = 1,
        };
        var staff = new byte[0x3F];
        staff[0x2E] = Staff;
        staff[CombatRules.ItemPlus] = 1;
        c.Items.Add(staff);
        var f = new Fight(new EclMemory(), new EncounterState(), Items(), _ => 0, new EndActionsController(), new GridGeometry())
        { Program = program };
        return (f, c, staff);
    }

    /// <summary>
    /// The weapon is readied as PoR's 0xBF8A readies it (the staff, worth 6 + 8, over the natural 1d2), but the panel
    /// <c>tpov_00ed:0a2d</c> the readying calls draws only while DS:75FF is pending, and clears it; PoR's redraws.
    /// </summary>
    [Theory]
    [InlineData(FightProgram.Cotab, false, 0)]
    [InlineData(FightProgram.Cotab, true, 1)]
    [InlineData(FightProgram.Por, false, 1)]
    public void The_readying_redraws_the_panel_only_while_DS_75FF_is_pending(FightProgram program, bool pending, int draws)
    {
        var (f, c, staff) = Rig(program);
        f.State.CotabPanelPending = pending;
        int drawn = 0;
        var ai = new MonsterAi(new byte[40]) { PanelRedrawn = _ => drawn++ };
        ai.EquipWeapon(f, c);
        Assert.Equal(1, staff[CombatRules.ItemEquipped]);
        Assert.Equal(draws, drawn);
        Assert.False(f.State.CotabPanelPending);
        // Nothing to change the second time: no redraw whatever the flag.
        f.State.CotabPanelPending = true;
        ai.EquipWeapon(f, c);
        Assert.Equal(draws, drawn);
    }

    /// <summary>The turn start's panel (<c>tpov_0057:0339</c> / <c>:0344</c>) leaves DS:75FF clear, so the readying at
    /// the AI turn's top (<c>tpov_005a:01df</c>) never redraws.</summary>
    [Fact]
    public void The_turn_start_clears_the_pending_panel()
    {
        var (f, c, _) = Rig(FightProgram.Cotab);
        f.Record(c).InitiativeValue = 5;
        f.State.CotabPanelPending = true;
        f.Turn(c);
        Assert.False(f.State.CotabPanelPending);
    }

    private sealed class Moves : IFightMoves
    {
        public List<byte> Seen { get; } = [];
        public StepResult Step(Fight fight, EclCharacter c, int direction) => throw new InvalidOperationException("PoR's step");
        public bool Flee(Fight fight, EclCharacter c) => true;
        public void StepCotab(Fight fight, EclCharacter c, int direction) => fight.Record(c)[CombatRecord.Movement] = 0;
    }

    /// <summary>
    /// A fleeing creature's steps at the pass's top (<c>tpov_005a:0e6c</c>) come before the pass stores DS:75FE = 0
    /// (<c>:0ecc</c>): the step's map flag (<c>:0cd9</c>) reads what the last pass left (here 1, an attacking pass of
    /// another creature); the pass then stores 0, and with no enemy and no target it finishes the round.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void A_fleeing_creatures_steps_read_the_last_passs_DS_75FE(byte left)
    {
        var terrain = new byte[64 * 4];
        terrain[4] = 1; // terrain 1 costs 1
        var tables = new CombatTables(terrain, Enumerable.Repeat((byte)0xFF, 64).Select((b, i) => i is 8 or 9 ? (byte)0 : b).ToArray(),
            new byte[16], new byte[16], [7, 2, 3, 6], new byte[8], new byte[8], new byte[60]);
        var map = new CombatMap(tables);
        map.Arena.Bytes.AsSpan(CombatArena.HeaderSize, CombatArena.Width * 25).Fill(1);
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab) { [FightRules.InPlay] = 1, [FightRules.Hostile] = 1 };
        map.SetSlotCreature(1, c);
        map.SetSlotSize(1, 1);
        map.SetSlotPosition(1, 20, 12);
        map.SlotCount = 2;
        map.Rebuild();
        var moves = new Moves();
        var f = new Fight(new EclMemory(), new EncounterState(), Items(), _ => 0, new EndActionsController(), map)
        { Program = FightProgram.Cotab, Moves = moves };
        var rec = f.Record(c);
        rec.InitiativeValue = 5;
        rec[CombatRecord.Movement] = 12;
        rec[MonsterAi.Fleeing] = 1;
        f.State.CotabAttacking = left;
        f.State.CotabStepFaced = (_, _) => moves.Seen.Add(f.State.CotabAttacking);
        var ai = new MonsterAi(new byte[40]);
        ai.MoveAttack(f, c);
        Assert.Equal([left], moves.Seen);
        Assert.Equal(0, f.State.CotabAttacking);
    }
}
