using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's effect-handler table DS:6B94 and spell-routine table DS:6E3A (s219 lane K2, docs/re/cok-effects.md):
/// <see cref="EffectHandlers.CokHandlers"/> / <see cref="FightSpells.CokRoutines"/> against the tables the program
/// builds (private fixture <c>cok/program-v1.2/dispatch.json</c>, <c>tools/scripts/cok_oracle_tables.py</c>), and the
/// dispatch: Curse-graded ids run Curse's handler of the mapped id, CoK's own ids run their ports.
/// </summary>
public class CokDispatchTests
{
    private static readonly string? File_ = CokOracleTests.Find("dispatch.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/dispatch.json";
        }
    }

    private static readonly HashSet<string> SameVerdicts = ["reuse", "reuse + CoK layout"];
    private static readonly HashSet<string> VariantVerdicts = ["variant", "small variant"];

    private static CokEffectKind KindOf(string verdict) =>
        SameVerdicts.Contains(verdict) ? CokEffectKind.Curse
        : VariantVerdicts.Contains(verdict) ? CokEffectKind.Variant
        : CokEffectKind.Own;

    [OracleFact]
    public void Handler_table_matches_the_program_and_the_ledger()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        var ledger = root.GetProperty("ledger");
        var curse = root.GetProperty("curse_handlers").EnumerateObject()
            .ToDictionary(p => int.Parse(p.Name), p => p.Value.GetString());
        var gone = root.GetProperty("gone").EnumerateArray().Select(g => g.GetString()).ToHashSet();
        Assert.Equal(120, EffectHandlers.CokHandlers.Length);
        foreach (var p in root.GetProperty("cok_handlers").EnumerateObject())
        {
            int id = int.Parse(p.Name);
            var e = EffectHandlers.CokHandlers[id - 1];
            Assert.Equal(p.Value.GetString(), e.Address);
            var row = ledger.GetProperty(e.Address);
            Assert.Equal(KindOf(row.GetProperty("verdict").GetString()!), e.Kind);
            if (e.Kind == CokEffectKind.Own)
            {
                Assert.Equal(0, e.Curse);
                continue;
            }
            // the Curse id run is one whose Curse routine is the CoK routine's ledger partner, never a GONE routine
            var partner = row.GetProperty("curse").GetString();
            Assert.Equal(partner, curse[e.Curse]);
            Assert.DoesNotContain(curse[e.Curse], gone);
        }
    }

    [OracleFact]
    public void Spell_table_matches_the_program_and_the_ledger()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        var ledger = root.GetProperty("ledger");
        Assert.Equal(108, FightSpells.CokRoutines.Length);
        foreach (var p in root.GetProperty("cok_spells").EnumerateObject())
        {
            var e = FightSpells.CokRoutines[int.Parse(p.Name)];
            Assert.Equal(p.Value.GetString(), e.Address);
            var row = ledger.GetProperty(e.Address);
            Assert.Equal(KindOf(row.GetProperty("verdict").GetString()!), e.Kind);
            if (e.Kind == CokEffectKind.Own)
                Assert.Equal(0, e.Curse);
            else
                Assert.Equal(row.GetProperty("curse").GetString(), $"tpov_00c2:{e.Curse:x4}");
        }
    }

    private static EffectHandlers CokEffects() => new(_ => 0) { Cotab = true, Cok = true };

    [Fact]
    public void Own_handler_76_is_ported_and_full_hp_does_nothing()
    {
        var fx = CokEffects();
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        var before = c.Record.ToArray();
        fx.CallHandler(76, c, null, false); // tpov_0065:272a, the gate-in (CokEffectsD6Tests): 0 HP of 0 is not below half
        Assert.DoesNotContain(fx.Diagnostics, d => d.StartsWith("Missing"));
        Assert.Equal(before, c.Record);
    }

    [Fact]
    public void Every_spell_id_runs_a_port()
    {
        var bad = new List<string>();
        for (int id = 1; id < FightSpells.CokRoutines.Length; id++)
        {
            var caster = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
            var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, List = () => [caster] };
            var info = SpellInfo.From(Convert.FromHexString("00000000000000010000000000000000"));
            var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo> { [id] = info }, 108), fx, _ => 0)
            {
                Cotab = true, Cok = true,
            };
            spells.Routine(id, caster);
            bad.AddRange(spells.Diagnostics.Concat(fx.Diagnostics).Select(d => $"{id}: {d}"));
        }
        Assert.DoesNotContain(bad, d => d.Contains("Missing") || d.Contains("not ported") || d.Contains("no stub"));
    }

    /// <summary>The one save routine tpov_00db:113a reads the moon of a robed magic-user in a fight as well.</summary>
    [Theory]
    [InlineData(1, 1, 0, 9, false)] // low sanction: 10 - 1 against 10
    [InlineData(1, 1, 1, 10, true)]
    [InlineData(1, 1, 2, 11, true)] // high sanction
    [InlineData(1, 0, 0, 10, true)] // no robe
    [InlineData(0, 1, 0, 10, true)] // no magic-user level
    [InlineData(0xFF, 1, 0, 10, true)] // level byte signed
    public void Fight_save_reads_the_moon(int level, int robe, int phase, int roll, bool saved)
    {
        var memory = new EclMemory(profile: EclProfiles.Cok12);
        memory.Write((ushort)(CokExploreRolls.MoonPhaseBase + 1), (ushort)phase);
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        c[CokExploreRolls.MagicUserLevel] = (byte)level;
        c[CokExploreRolls.Robe] = (byte)robe;
        c[CokExploreRolls.Saves + 4] = 10;
        var fx = new EffectHandlers(_ => 9) { Cotab = true, Cok = true, Session = memory };
        Assert.Equal(saved, fx.SavingThrow(c, 4, 0));
        Assert.Equal(roll, fx.Cells.SaveRoll);
    }

    [Fact]
    public void Ids_outside_the_table_do_nothing()
    {
        var fx = CokEffects();
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        fx.CallHandler(0x83, c, null, false); // a Curse id (0x83, a monster special) past CoK's 120
        Assert.Contains(fx.Diagnostics, d => d.Contains("outside the table DS:6B94"));
    }

    [Fact]
    public void Remapped_curse_id_runs_curse_handler()
    {
        // CoK 113 is tpov_0065:3768, Curse's empty routine tpov_0064:2ad1 (Curse id 5): nothing done, no diagnostic
        Assert.Equal(new CokDispatchEntry(0x00653768, CokEffectKind.Curse, 0x05), EffectHandlers.CokHandlers[112]);
        var fx = CokEffects();
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        fx.CallHandler(113, c, null, false);
        Assert.Empty(fx.Diagnostics);
    }

    /// <summary>tpov_0088:2beb's groups: the picture, the hold and the second cue by CoK's item type.</summary>
    [Theory]
    [InlineData(5, 0, 1, 10, "MissileIn")]
    [InlineData(7, 0, 1, 10, "MissileIn")]
    [InlineData(0x0C, 0, 1, 10, "MissileIn")]
    [InlineData(0x1E, 0, 1, 10, "MissileIn")]
    [InlineData(2, 3, 4, 50, "Miss")]
    [InlineData(3, 3, 4, 50, "Miss")]
    [InlineData(6, 3, 4, 50, "Miss")]
    [InlineData(0x36, 4, 4, 50, "MissileOut")]
    [InlineData(0x37, 4, 4, 50, "MissileOut")]
    [InlineData(0x1C, 8, 2, 10, "MissileOut")]
    [InlineData(0x1D, 8, 2, 10, "MissileOut")]
    [InlineData(0x43, 8, 2, 10, "MissileOut")]
    [InlineData(9, 7, 2, 20, "Miss")] // Curse's arrow is no missile type here
    [InlineData(0x55, 7, 2, 20, "Miss")]
    public void Missiles_fly_by_their_own_types(int type, int block, int frames, int delay, string cue)
    {
        var f = FlightAnimation.MissileCok(0, 0, 5, 0, (byte)type, 0);
        Assert.Equal((block, frames, delay), ((int)f.Frames[0].Block, f.Frames.Count, f.DelayMs));
        Assert.Equal(cue, Fight.CokMissileCue((byte)type).ToString());
    }
}
