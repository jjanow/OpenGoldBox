using GoldBox.Core.Ecl;

namespace GoldBox.Characters;

/// <summary>
/// Curse's record recalculations wired into the script VM: ADDNPC's <c>tpov_00fe:03c6</c> on the loaded record
/// (<see cref="EclVm.CotabClassRecalc"/>; called from <c>tpov_00a1:360a</c> before any <c>0c20</c>, so it sees the
/// record's readied-item pointers 0x151–0x184, which are 0 in every shipped MON record: no equipment) and
/// <c>tpov_00ed:0c20</c> on the current record with its own items (<see cref="EclVm.CotabStatRecalc"/>), and the save
/// loader's per-member LoadChar recalculation (<see cref="EclVm.CotabLoadRecalc"/>, <see cref="CotabPorImport.RecalcLoad(byte[], IReadOnlyList{byte[]}, CotabProgram, CotabPorImport.LoadFixes, bool)"/>;
/// fixed: the unreadied item's stats too, docs/re/original-bugs.md "Stats of an unreadied item").
/// The thief skills' stale bonus and the special-0xB bonus are the original bugs fixed by default
/// (docs/re/original-bugs.md "Thief skills +7", "Thief-skill bonus of a special item");
/// <paramref name="faithful"/> keeps the program's values (7, the bonus left in the local) for byte comparisons.
/// </summary>
public static class CotabVmHooks
{
    public static void Attach(EclVm vm, CotabProgram ds, bool faithful = false)
    {
        int residue = faithful ? 7 : 0;
        vm.CotabClassRecalc = c => CotabPorImport.RecalcClassStats(c.Record, ds, residue, c.Items, new int?[13], !faithful);
        // tpov_00fe:0aea from the item handler tpov_00af:1b04 (kinds 2 and 11): the bonus local [bp-2] there holds what
        // the handler's caller left `[?]` (not traced); faithful keeps 7 as on 03c6, fixed uses 0 like every other caller
        vm.CotabThiefSkills = c => CotabPorImport.RecalcThiefSkills(c.Record, ds, residue, c.Items, !faithful);
        vm.CotabStatRecalc = c => CotabPorImport.RecalcStats(c.Record, c.Items, ds);
        var fixes = faithful ? CotabPorImport.LoadFixes.Faithful : CotabPorImport.LoadFixes.Fixed;
        vm.CotabLoadRecalc = c => CotabPorImport.RecalcLoad(c.Record, c.Items, ds, fixes, npcPass: true);
    }
}
