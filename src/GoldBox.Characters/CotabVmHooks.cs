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
/// (docs/re/original-bugs.md "Thief skills +7", "Thief-skill bonus of a special item"), as are the two mistyped entries of the Dexterity table;
/// <paramref name="faithful"/> keeps the program's values (7 on the class recalculation, the bonus left in the local)
/// for byte comparisons; the item handler's call of the thief skills starts from 0 in both (below).
/// </summary>
public static class CotabVmHooks
{
    /// <summary><c>tpov_00fe:0aea</c> as the program runs it with its bonus local [bp-2] holding
    /// <paramref name="local"/> at the entry (the oracle's cases set it; no fix applied).</summary>
    public static void ThiefSkillsAsProgram(EclCharacter c, CotabProgram ds, int local) =>
        CotabPorImport.RecalcThiefSkills(c.Record, ds.AsProgram(), local, c.Items);

    public static void Attach(EclVm vm, CotabProgram ds, bool faithful = false)
    {
        int residue = faithful ? 7 : 0;
        if (faithful)
            ds = ds.AsProgram();
        vm.CotabClassRecalc = c => CotabPorImport.RecalcClassStats(c.Record, ds, residue, c.Items, new int?[13], !faithful);
        // tpov_00fe:0aea from the item handler tpov_00af:1b04 (kinds 2 and 11): the bonus local [bp-2] is not a rule
        // value there (traced s117 under emulation, cotab_items_oracle.py kind thiefsite). Kind 2: the low byte of the
        // handler's own frame pointer, which the Dexterity recalculation tpov_00e3:18d9 called just before pushed into
        // that stack byte, so it follows the stack depth of the screen the item was readied from. Kind 11: nothing in
        // the handler writes the byte (what the handler's caller, or an interrupt, last left below the stack). Both
        // runs start from 0 (docs/re/original-bugs.md "Thief skills from a readied item"); faithful keeps only the
        // special-0xB bonus carried into skills 3-8.
        vm.CotabThiefSkills = c => CotabPorImport.RecalcThiefSkills(c.Record, ds, 0, c.Items, !faithful);
        vm.CotabStatRecalc = c => CotabPorImport.RecalcStats(c.Record, c.Items, ds);
        var fixes = faithful ? CotabPorImport.LoadFixes.Faithful : CotabPorImport.LoadFixes.Fixed;
        vm.CotabLoadRecalc = c => CotabPorImport.RecalcLoad(c.Record, c.Items, ds, fixes, npcPass: true);
    }
}
