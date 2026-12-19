using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The session's rest re-memorising (<see cref="EclMemory.KeepCastSpells"/>, step 18c): null = the program's rule (PoD
/// keeps a cast spell pending, <c>tpov_00ec:186d</c>; the others empty the slot), true / false = the module's override.
/// PoD's Memorize (<c>tpov_006b:0920</c>) fills an emptied slot as it fills one its own ClearPending emptied.
/// </summary>
public class KeepCastSessionTests
{
    private const int Rec = 0x1FE;

    private static EclCharacter Pod() => new(new byte[Rec], Rec, CreatureLayout.Pod);

    [Fact]
    public void Null_follows_the_program()
    {
        var pod = Pod();
        pod.Record[PodCampMagic.MemorisedBase] = 3;
        FightSpells.RemoveSpell(pod, 3, (bool?)null);
        Assert.Equal(0x83, pod.Record[PodCampMagic.MemorisedBase]);
        var por = new EclCharacter();
        por[FightSpells.Memorised] = 3;
        FightSpells.RemoveSpell(por, 3, (bool?)null);
        Assert.Equal(0, por[FightSpells.Memorised]);
    }

    [Fact]
    public void The_module_override_wins_both_ways()
    {
        var pod = Pod();
        pod.Record[PodCampMagic.MemorisedBase] = 3;
        FightSpells.RemoveSpell(pod, 3, (bool?)false);
        Assert.Equal(0, pod.Record[PodCampMagic.MemorisedBase]);
        var por = new EclCharacter();
        por[FightSpells.Memorised] = 3;
        FightSpells.RemoveSpell(por, 3, (bool?)true);
        Assert.Equal(0x83, por[FightSpells.Memorised]);
    }

    [Fact]
    public void The_effect_engine_reads_its_session()
    {
        Assert.Null(new EffectHandlers(_ => 0).KeepCastSpells);
        var m = new EclMemory();
        var fx = new EffectHandlers(_ => 0) { Session = m };
        Assert.Null(fx.KeepCastSpells);
        m.KeepCastSpells = false;
        Assert.False(fx.KeepCastSpells);
        m.KeepCastSpells = true;
        Assert.True(fx.KeepCastSpells);
    }

    [Fact]
    public void A_fight_reads_its_memory()
    {
        var m = new EclMemory { KeepCastSpells = false };
        var fight = new Fight(m, new EncounterState(), new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]),
            _ => 0, null!, null!);
        Assert.False(fight.State.KeepCastSpells());
        var c = Pod();
        c.Record[PodCampMagic.MemorisedBase] = 3;
        new PodAttackCalls(fight).ForgetSpell(c, 3); // PoD tpov_00ec:186d with the module's false
        Assert.Equal(0, c.Record[PodCampMagic.MemorisedBase]);
    }

    [Fact]
    public void Pod_memorize_refills_a_slot_the_module_emptied()
    {
        var c = Pod();
        c.Record[PodCampMagic.InPlay] = 1;
        c.Record[PodCampMagic.SlotBase + 0 * 9 + 1] = 2; // two class-0 level-1 slots
        c.Record[PodCampMagic.MemorisedBase] = 3;
        c.Record[PodCampMagic.MemorisedBase + 1] = 4;
        var magic = new PodCampMagic(_ => 0, _ => 1);
        FightSpells.RemoveSpell(c, 3, (bool?)false);
        Assert.Equal(0, c.Record[PodCampMagic.MemorisedBase]);
        Assert.Equal(1, magic.SlotsLeft(c, 0, 1, out _));
        var m = new EclMemory { Party = new EclParty() };
        m.Party.Members.Add(c);
        m.Party.SetCurrent(c);
        new PodCampSpells(m, magic, new Picks([(0, false), (3, false)])).RunMemorize();
        var held = Enumerable.Range(0, PodCampMagic.MemorisedLast + 1).Select(i => c.Record[PodCampMagic.MemorisedBase + i])
            .Where(b => b != 0).OrderBy(b => b).ToArray();
        Assert.Equal([0x04, 0x83], held);
        Assert.Equal(0, magic.SlotsLeft(c, 0, 1, out _));
        Assert.True(magic.PrepMinutes(c) > 0); // the next rest learns it
    }

    /// <summary>The lists answer from <paramref name="picks"/>, then none picked.</summary>
    private sealed class Picks((int, bool)[] picks) : IPodMagicUi
    {
        private int _n;
        public (int Spell, bool More) List(int mode, int action, ref int index) => _n < picks.Length ? picks[_n++] : (0, false);
        public void ClearWindow() { }
        public void Cast(int spell) { }
        public void MemberMessage(EclCharacter c, int text) { }
        public void Message(int text) { }
        public bool AskNo() => true;
        public void Redraw() { }
        public void SlotTable(IReadOnlyList<PodSlotRow> rows) { }
        public void DisplayList(IReadOnlyList<PodDisplayEntry> entries) { }
    }
}
