using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The engine's fixes in CoK's ability recount <c>tpov_00db:1743</c> (<see cref="CokAbilities.Recalculate"/>):
/// Intelligence and Wisdom are stored (the program works them out and drops them; docs/re/original-bugs.md), and the
/// Constitution hit points use the int HP (no wrap past 255). The program's way is checked by
/// <see cref="CokEffectsProgramTests.Cok_abilities_match_tpov_00db_1743"/>.
/// </summary>
public class CokAbilitiesFixTests
{
    private static readonly byte[] Table = [10, 15, 10, 10, 11, 12, 11, 10];

    private static EclCharacter Record() => new(new byte[0x199], 0x199, CreatureLayout.Cok);

    private static byte[] Item(int kind, int power)
    {
        var it = new byte[0x40];
        it[0x3E] = (byte)(0x80 | kind);
        it[0x3D] = (byte)power;
        it[0x34] = 1; // readied
        return it;
    }

    [Theory]
    [InlineData(1, 1)] // Intelligence, kind 8 power 1
    [InlineData(2, 2)] // Wisdom, kind 8 power 2
    public void Int_and_wis_item_bonus_is_stored(int ability, int power)
    {
        var c = Record();
        c[CreatureField.AbilitiesPermanent + ability] = 12;
        c[CreatureField.Abilities + ability] = 12;
        c.Items.Add(Item(8, power));
        var program = Record();
        Array.Copy(c.Record, program.Record, c.Record.Length);
        program.Items.Add(Item(8, power));

        CokAbilities.Recalculate(ability, c, Table);
        CokAbilities.Recalculate(ability, program, Table, asProgram: true);

        Assert.Equal(13, c[CreatureField.Abilities + ability]);
        Assert.Equal(12, program[CreatureField.Abilities + ability]); // the program drops it
    }

    [Fact]
    public void Int_fixed_by_an_item_and_restored_without_it()
    {
        var c = Record();
        c[CreatureField.AbilitiesPermanent + 1] = 15;
        c[CreatureField.Abilities + 1] = 15;
        c.Items.Add(Item(0x0C, 0));
        CokAbilities.Recalculate(1, c, Table);
        Assert.Equal(7, c[CreatureField.Abilities + 1]);
        c.Items.Clear();
        CokAbilities.Recalculate(1, c, Table);
        Assert.Equal(15, c[CreatureField.Abilities + 1]);
    }

    [Fact]
    public void Constitution_hit_points_past_255_do_not_wrap()
    {
        var c = Record();
        c[CreatureField.AbilitiesPermanent + 4] = 0x19;       // Con 25: a warrior takes 7 a level
        c[CreatureField.Levels + 2] = 9;                      // fighter 9 (DS:3903 caps at 10 - 1)
        c.HpRolled = 250;
        c.HpMax = 250;
        c.Hp = 200;

        CokAbilities.Recalculate(4, c, Table);

        Assert.Equal(250 + 63, c.HpMax);
        Assert.Equal(200 + 63, c.Hp);
        Assert.Equal(0x19, c[CreatureField.Abilities + 4]);
    }
}

/// <summary>The spells' Strength recount (Strength 21, Enlarge, Reduce, Strength) goes through
/// <see cref="EffectHandlers.CotabRecalculate"/>, so a CoK engine runs CoK's <c>tpov_00db:1743</c>, which reads
/// Strength 21's effect 0x71 (Curse's <c>tpov_00e3:18d9</c> does not).</summary>
public class CokSpellRecountRoutingTests
{
    [Fact]
    public void Cok_engine_reads_effect_0x71()
    {
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        c[CreatureField.AbilitiesPermanent] = 12;
        c[CreatureField.Abilities] = 12;
        EffectHandlers.AddEffect(c, 0x71, 50, EffectHandlers.StrengthCode(0x15, 0), true);
        new EffectHandlers(_ => 0) { Cok = true, Cotab = true }.CotabRecalculate(0, c);
        Assert.Equal(0x15, c[CreatureField.Abilities]);
    }

    /// <summary>CoK's removal <c>tpov_00db:01e9</c> recounts Strength after 0x0C and 0x26 only: unlike Curse's
    /// <c>tpov_00e3:010a</c> not after 0x92 (s221 B3, cok12 decompile).</summary>
    [Theory]
    [InlineData(0x92, 18)]
    [InlineData(0x26, 12)]
    [InlineData(0x0C, 12)]
    public void Cok_removal_recounts_strength_after_0x0C_and_0x26_only(int id, int after)
    {
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        c[CreatureField.AbilitiesPermanent] = 12;
        c[CreatureField.Abilities] = 18;
        EffectHandlers.AddEffect(c, (byte)id, 50, 0, false);
        new EffectHandlers(_ => 0) { Cok = true, Cotab = true }.RemoveEffect(c, (byte)id);
        Assert.Empty(c.Effects);
        Assert.Equal(after, c[CreatureField.Abilities]);
    }
}
