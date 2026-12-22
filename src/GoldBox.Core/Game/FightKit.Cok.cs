namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's fight kit (backlog step 4, G6; docs/re/cok-routine-ledger.md). The shape, for every lane
/// that ports a CoK rules part:
/// <list type="bullet">
/// <item>A CoK kit is built by GoldBox.Data's <c>Cok.CokFight.Kit</c> (from a game folder or a module's rules files
/// under <c>cok-1.2</c>) with <see cref="Program"/> = <see cref="FightProgram.Cotab"/>, <see cref="Sotsb"/> = false and
/// <see cref="Cok"/> = true: every routine the ledger grades <i>reuse</i> runs Curse's port; a CoK variant tests
/// <see cref="Fight.Cok"/> / <see cref="CombatMap.Cok"/> / <see cref="FightSpells.Cok"/> / <see cref="EffectHandlers.Cok"/>
/// in a <c>*.Cok.cs</c> partial (or a <c>Cok*</c> class) and cites its <c>tpov_XXXX:YYYY</c> CoK address. A ledger row
/// whose partner is SotSB-only starts from SotSB's port.</item>
/// <item>The creature record is <see cref="Ecl.CreatureLayout.Cok"/> (409 bytes, docs/re/cok-records.md); fields it
/// lacks throw.</item>
/// </list>
/// </summary>
public sealed partial class FightKit
{
    /// <summary>Champions of Krynn's fight: Curse's routines (<see cref="Program"/> = Cotab) with CoK's variants.</summary>
    public bool Cok { get; init; }

    /// <summary>Death Knights of Krynn v1.10 (backlog step 5): set together with <see cref="Cok"/>, whose routines run where the
    /// two programs agree; a test for a Death Knights difference comes before the Champions one.</summary>
    public bool Dkk { get; init; }
}
