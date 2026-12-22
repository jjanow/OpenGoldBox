namespace GoldBox.Core.Game;

public sealed partial class FightKit
{
    /// <summary>CoK's record recalculations (<c>tpov_00e6:0d20</c> / <c>tpov_00f7:0433</c>) on the kit's data segment,
    /// the routine behind <see cref="Recalculate"/> on a CoK kit built from a game folder or a module with <c>rules/recalc.json</c>; a host attaches it to its VM
    /// (<see cref="CokRecalc.Attach"/>: ADDNPC's <see cref="Ecl.EclVm.CokStatRecalc"/> / <see cref="Ecl.EclVm.CokClassRecalc"/>).
    /// Null: no CoK kit, or a module's rules files without <c>recalc.json</c> (imported before s227).</summary>
    public CokRecalc? CokRecalc { get; init; }
}
