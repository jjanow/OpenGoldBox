using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's camp FIX (<see cref="GtsfCampFix"/>, docs/re/gtsf-town.md section 1), on the player's files.</summary>
public class GtsfTownTests
{
    private sealed class Ui : ICampRestUi
    {
        public int Interrupts;
        public bool ChooseRestTime(RestTimeMenu menu) => throw new InvalidOperationException("FIX asks for no rest time");
        public bool StopAsked() => throw new InvalidOperationException("FIX asks nothing");
        public void ShowRestTime() { }
        public void PartyHealed(bool anyone) { }
        public void Memorised(EclCharacter c, int spell) => throw new InvalidOperationException("no spell ends in FIX's rest");
        public void Scribed(EclCharacter c, int spell) => throw new InvalidOperationException("no spell ends in FIX's rest");
        public void Interrupted() => Interrupts++;
    }

    private sealed class Quiet : ICotabTempleCalls
    {
        public void MemberMessage(EclCharacter c, CotabVenues.Said text, CotabVenues.Cure cure, int row, bool pause) { }
        public bool YesNo(CotabVenues.Asked question, CotabVenues.Cure cure) => true;
        public void ClearBox() { }
        public void PriceText(CotabVenues.Cure cure, ushort price) { }
        public void NoMoney() { }
        public void SpellMessage(EclCharacter c, EffectEvent e) { }
    }

    [GtsfTheory]
    [InlineData(CotabVenues.Cure.RaiseDead, true)]
    [InlineData(CotabVenues.Cure.RaiseDead, false)]
    [InlineData(CotabVenues.Cure.Poison, true)]
    [InlineData(CotabVenues.Cure.Poison, false)]
    public void The_temple_brings_back_who_died_of_poison(CotabVenues.Cure cure, bool poison)
    {
        var s = New();
        var c = s.Party[0];
        c[CreatureField.Race] = 7;
        (c[CreatureField.Status], c[CreatureField.InPlay], c.Hp) = (6, 0, 0);
        c[CreatureField.AbilitiesPermanent + 4] = 12;
        if (poison)
            EffectHandlers.AddEffect(c, 0x37, 0, 0, false);
        FightItemScreens.SetCoins(c, 3, 20000);
        new CotabVenues(s.Effects, _ => 0, new Quiet(), null).Run(cure, c, new uint[7]);
        bool alive = cure == CotabVenues.Cure.RaiseDead || poison;
        Assert.Equal(alive ? 0 : 6, c[CreatureField.Status]);
        Assert.Equal(alive ? 1 : 0, c.Hp);
        Assert.False(c.HasEffect(0x37));
        Assert.Equal(cure == CotabVenues.Cure.RaiseDead && !poison ? 11 : 12, c[CreatureField.AbilitiesPermanent + 4]);
    }

    private sealed record Set(PorGame Game, GtsfCampFix Fix, CampState State, EffectHandlers Effects, IReadOnlyList<EclCharacter> Party);

    private static Set New()
    {
        var (g, kit) = GtsfGame.New();
        g.Memory.Write(g.Memory.Profile.Cells.ViewFlag, 0);
        var effects = g.OutsideEffects;
        var casts = new FightSpells(kit.Spells!, effects, g.Rng.Next) { Globals = g.Memory.SpellGlobals, Cotab = true, Gtsf = true };
        var state = new CampState { Camping = true };
        var spells = new CampSpells(kit.Spells!, _ => false) { Gtsf = true };
        var rest = new CampRest(g.Memory, state, spells, g.Rng.Next, (c, e) => effects.RemoveEffect(c, e[0], e),
            c => effects.RestoreHitPoints(c, 1, false));
        var fix = new CampFix(rest, g.Rng.Next, (c, n) => effects.RestoreHitPoints(c, n, false));
        var party = g.Memory.Party!.Members;
        foreach (var c in party)
            for (int i = 0; i < 0x51; i++)
                c[CampSpells.Memorised + i] = 0;
        return new(g, new GtsfCampFix(fix, effects, casts.CureDiseaseOf), state, effects, party);
    }

    /// <summary>The rest's preparation (<c>tpov_00c7:08c7</c>, <c>:09b1</c>) passes over a member out of play.</summary>
    [GtsfTheory]
    [InlineData(1, 1)]
    [InlineData(0, 0x81)]
    public void Only_members_in_play_finish_a_spell(int inPlay, int slot)
    {
        var s = New();
        var c = s.Party[0];
        c[CampSpells.Memorised + 0] = 0x81;
        c[CreatureField.InPlay] = (byte)inPlay;
        bool done = false;
        new CampSpells(s.Game.Kit!.Spells!, _ => false) { Gtsf = true }.FinishMemorise(c, ref done, (_, _) => { });
        Assert.Equal((slot, inPlay == 1), (c[CampSpells.Memorised + 0], done));
    }

    [GtsfFact]
    public void Fix_does_nothing_for_a_healthy_party()
    {
        var s = New();
        Assert.False(s.Fix.Needed());
        Assert.False(s.Fix.Run(new Ui()));
        Assert.Equal(0, s.State.HealTicks); // no rest
    }

    [GtsfFact]
    public void Fix_heals_in_up_to_four_rounds()
    {
        var s = New();
        foreach (var c in s.Party)
            c.Hp = 1;
        int missing = s.Fix.Missing();
        Assert.False(s.Fix.Run(new Ui()));
        Assert.True(s.Fix.Missing() < missing);
        Assert.All(s.State.RestTime, w => Assert.Equal(0, w)); // the rest time put back
    }

    [GtsfFact]
    public void Fix_finishes_the_spells_being_memorised()
    {
        var s = New();
        var c = s.Party[0];
        c[CampSpells.Memorised] = 0x80 | 3;
        Assert.Equal(15, s.Fix.PendingMinutes());
        s.Fix.Run(new Ui());
        Assert.Equal(3, c[CampSpells.Memorised]);
        Assert.False(s.Fix.Needed());
    }

    [GtsfFact]
    public void Fix_cures_a_disease_and_the_rest_costs_no_strength()
    {
        var s = New();
        var curer = s.Party[0];
        var sick = s.Party[1];
        EffectHandlers.AddEffect(sick, 0x2B, 60, 0xFF, true);
        Assert.False(s.Fix.Needed()); // nobody can cure it
        curer[CampSpells.Known + GtsfCampFix.CureDiseaseSpell] = 1;
        Assert.Equal(45, s.Fix.DiseaseMinutes());
        byte strength = sick[CreatureField.Abilities];
        s.Fix.Run(new Ui());
        Assert.False(sick.HasEffect(0x2B));
        Assert.Equal(strength, sick[CreatureField.Abilities]);
        Assert.False(s.Effects.DiseaseHeld);
    }

    [GtsfFact]
    public void An_interrupted_fix_heals_nobody()
    {
        var s = New();
        s.Party[0].Hp = 1;
        s.Game.Memory.Write(CampRest.CotabSafeTicksCell, 1);
        s.Game.Memory.Write(CampRest.CotabInterruptPercentCell, 100);
        var ui = new Ui();
        Assert.True(s.Fix.Run(ui));
        Assert.Equal(1, ui.Interrupts);
        Assert.Equal(1, s.Party[0].Hp);
        Assert.False(s.Effects.DiseaseHeld);
    }
}
