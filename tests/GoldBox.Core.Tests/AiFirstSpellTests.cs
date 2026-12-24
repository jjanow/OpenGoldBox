using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The computer's spell list from Curse to Death Knights (docs/re/original-bugs.md): the programs begin at the second
/// memorised byte, so a spell in the first is never cast. Ours reads them all; Pools has <see cref="PodAiSpellOrderTests"/>.
/// </summary>
public class AiFirstSpellTests
{
    public enum Game { Curse, SilverBlades, Champions }

    private sealed class EverySpell : IFightSpells
    {
        public int Chosen;
        public IReadOnlyList<int> Castable(Fight fight, EclCharacter caster) => [];
        public bool Cast(Fight fight, EclCharacter caster, int spell, EclCharacter? target, (int X, int Y)? square) => false;
        public (byte Priority, byte Targeted, byte Area) AiInfo(int spell) => (7, 0, 0);
        public bool CastAuto(Fight fight, EclCharacter caster, int spell)
        {
            Chosen = spell;
            return true;
        }
    }

    private static (Fight Fight, EclCharacter Caster, EverySpell Spells) Make(Game game, List<int> rolled)
    {
        var (size, layout) = game switch
        {
            Game.Curse => (0x1A6, CreatureLayout.Cotab),
            Game.SilverBlades => (0x1FE, CreatureLayout.Sotsb),
            _ => (0x199, CreatureLayout.Cok),
        };
        var c = new EclCharacter(new byte[size], size, layout);
        c[CombatRules.Npc] = 0xFF;
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.Add(c);
        var spells = new EverySpell();
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * BaseItemTable.Count]),
            sides => { rolled.Add(sides); return (ushort)(sides - 1); }, new EndActionsController(), new GridGeometry())
        {
            Program = FightProgram.Cotab, Sotsb = game == Game.SilverBlades, Cok = game == Game.Champions, Spells = spells,
        };
        fight.State.TeamCount[0] = fight.State.TeamCount[1] = 1;
        fight.Record(c)[CombatRecord.CastAllowed] = 1;
        if (game == Game.SilverBlades)
            fight.Record(c)[CombatRecord.SotsbMayCast] = 1;
        return (fight, c, spells);
    }

    [Theory]
    [InlineData(Game.Curse)]
    [InlineData(Game.SilverBlades)]
    [InlineData(Game.Champions)]
    public void The_only_spell_in_the_first_slot_is_cast(Game game)
    {
        var (fight, c, spells) = Make(game, []);
        c[CreatureField.SpellsMemorised] = 0x0F;
        Assert.False(new MonsterAi([]) { SpellListAsProgram = true }.CastSpell(fight, c));
        Assert.Equal(0, spells.Chosen);

        (fight, c, spells) = Make(game, []);
        c[CreatureField.SpellsMemorised] = 0x0F;
        Assert.True(new MonsterAi([]).CastSpell(fight, c));
        Assert.Equal(0x0F, spells.Chosen);
    }

    /// <summary>Every place filled: the draw is over all of them, the first and the last included.</summary>
    [Theory]
    [InlineData(Game.Curse, 84)]
    [InlineData(Game.SilverBlades, 75)]
    [InlineData(Game.Champions, 58)]
    public void A_full_memory_is_drawn_from_whole(Game game, int slots)
    {
        var rolled = new List<int>();
        var (fight, c, spells) = Make(game, rolled);
        for (int i = 0; i < slots; i++)
            c[CreatureField.SpellsMemorised + i] = 0x22;
        c[CreatureField.SpellsMemorised + (slots - 1)] = 0x0F;
        Assert.True(new MonsterAi([]).CastSpell(fight, c));
        Assert.Equal([7, slots], rolled);
        Assert.Equal(0x0F, spells.Chosen); // the draw above is the highest
    }

    [Fact]
    public void Death_Knights_list_begins_at_the_first_slot()
    {
        var c = new EclCharacter(new byte[DkkRecord.Size], DkkRecord.Size, CreatureLayout.Dkk);
        SpellInfo Row(int priority)
        {
            var e = new byte[16];
            e[0x0B] = 1;
            e[0x0D] = (byte)priority;
            return SpellInfo.From(e);
        }
        var table = new SpellTable(new Dictionary<int, SpellInfo> { [0x0F] = Row(6), [0x22] = Row(3) }, 0x7F);
        c[CreatureField.SpellsMemorised] = 0x0F;
        c[CreatureField.SpellsMemorised + 1] = 0x22;
        Assert.Equal([0x22], MonsterAi.SpellOrderDkk(c, table, asProgram: true));
        Assert.Equal([0x0F, 0x22], MonsterAi.SpellOrderDkk(c, table));
        c[CreatureField.SpellsMemorised] = 0x8F; // still to be memorised
        Assert.Equal([0x22], MonsterAi.SpellOrderDkk(c, table));
    }
}
