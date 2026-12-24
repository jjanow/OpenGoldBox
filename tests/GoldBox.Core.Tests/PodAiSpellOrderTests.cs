using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The computer's spell list in Pools (docs/re/original-bugs.md): the program (<c>tpov_0062:02e8</c>) begins at the second
/// memorised byte, so a spell in the first is never cast. Ours reads all 141.
/// </summary>
public class PodAiSpellOrderTests
{
    private const int Rec = 0x1FE, Slots = 0x8D;

    private sealed class EveryWorth(Fight f) : PodAiCalls(f)
    {
        public override sbyte AreaWorth(EclCharacter c, byte spell) => 1;
    }

    private static (PodAi Ai, EclCharacter Caster) Make(bool asProgram, Action<EclCharacter> fill)
    {
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod);
        fill(c);
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.Add(c);
        var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16], new byte[16],
            new byte[4], new byte[8], new byte[8], new byte[60]);
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * BaseItemTable.Count]), _ => 0,
            new EndActionsController(), new CombatMap(tables)) { Program = FightProgram.Cotab, Sotsb = true, Pod = true };
        SpellInfo Row(int priority)
        {
            var e = new byte[16];
            e[0x0B] = 1;
            e[0x0D] = (byte)priority;
            return SpellInfo.From(e);
        }
        var spells = new SpellTable(new Dictionary<int, SpellInfo> { [0x0F] = Row(6), [0x22] = Row(3) }, 0x7F);
        return (new PodAi(fight, new EveryWorth(fight), new byte[64], spells) { SpellOrderAsProgram = asProgram }, c);
    }

    [Theory]
    [InlineData(false, 0x0F)]
    [InlineData(true, 0)]
    public void The_only_spell_in_the_first_slot_is_chosen(bool asProgram, int want)
    {
        var (ai, c) = Make(asProgram, c => c[PodAi.Spells] = 0x0F);
        Assert.Equal(want, ai.ChooseSpell(c));
    }

    [Theory]
    [InlineData(false, 0x0F)]
    [InlineData(true, 0x22)]
    public void The_first_slot_counts_by_its_priority(bool asProgram, int want)
    {
        var (ai, c) = Make(asProgram, c =>
        {
            c[PodAi.Spells] = 0x0F;
            c[PodAi.Spells + 1] = 0x22;
        });
        Assert.Equal(want, ai.ChooseSpell(c));
    }

    /// <summary>A spell still to be memorised (bit 7) in the first slot stays out.</summary>
    [Fact]
    public void A_pending_spell_in_the_first_slot_is_not_chosen()
    {
        var (ai, c) = Make(false, c => c[PodAi.Spells] = 0x8F);
        Assert.Equal(0, ai.ChooseSpell(c));
    }

    /// <summary>All 141 bytes filled: every one is listed and the list still ends with a 0.</summary>
    [Fact]
    public void A_full_memory_is_listed_whole()
    {
        var (ai, c) = Make(false, c =>
        {
            for (int k = 0; k < Slots; k++)
                c[PodAi.Spells + k] = 0x22;
            c[PodAi.Spells] = 0x0F;
        });
        var list = ai.SpellOrder(c);
        Assert.Equal(0x0F, list[0]);
        Assert.Equal(Slots, list.Count(s => s != 0));
        Assert.Equal(0, list[^1]);
        Assert.Equal(0x0F, ai.ChooseSpell(c));
    }
}
