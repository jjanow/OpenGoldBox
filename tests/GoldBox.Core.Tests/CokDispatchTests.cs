using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's effect-handler table DS:6B94 and spell-routine table DS:6E3A (s219 lane K2, docs/re/cok-effects.md):
/// <see cref="EffectHandlers.CokHandlers"/> / <see cref="FightSpells.CokRoutines"/> against the tables the program
/// builds (private fixture <c>cok/program-v1.2/dispatch.json</c>, <c>tools/scripts/cok_oracle_tables.py</c>), and the
/// dispatch: Curse-graded ids run Curse's handler of the mapped id, CoK's own ids report Missing.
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
}
