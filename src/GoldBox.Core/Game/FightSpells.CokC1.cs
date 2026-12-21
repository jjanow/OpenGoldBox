namespace GoldBox.Core.Game;

public sealed partial class FightSpells
{
    /// <summary>
    /// CoK effect handler 74 (<c>tpov_0065:26a5</c>) calls the spell routine table's entry 41 (<c>CALLF [DS:6EDE]</c>,
    /// <c>tpov_00ba:320f</c>, Dispel Magic) with no arguments: the routine reads the spell being cast (DS:6B33), the
    /// target list and the aim as they stand.
    /// </summary>
    internal void CokDispelFromEffect() => CotabDispelMagic(Effects.Cells.Spell);
}
