namespace GoldBox.Core.Game;

using GoldBox.Core.Ecl;

// SotSB's cone tpov_0113:1910 (docs/re/sotsb-spells.md section 12), Curse's tpov_00c2:17cf with SotSB's tables.
public sealed partial class FightSpells
{
    /// <summary>
    /// <c>tpov_0113:1910</c>(length, width, aim y, aim x, y, x): Curse's cone <see cref="CotabCone"/> instruction for
    /// instruction (the same walk, aim extension, sight walk <c>tpov_0186:03e3</c> with the same unset range word, the
    /// same main-line listing and side tables: SotSB's DS:0A0A / 0A12 / 0A1A / 0A22 hold Curse's values; the targets
    /// without the current creature DS:7D38), plus a width 0xFF branch (the area search radius 3 around the end;
    /// no caller found: rule (b) unreachable, not ported). Here from <paramref name="c"/>'s square towards <see cref="Aim"/>; the
    /// targets (<see cref="Targets"/>).
    /// </summary>
    internal IReadOnlyList<EclCharacter> SotsbCone(Fight fight, EclCharacter c, int length, int width)
    {
        Bind(fight);
        if (fight.Geometry is not CombatMap map || !map.OnMap(c))
        {
            Diag("(b) a host without that part (play wires it): SotSB's cone (tpov_0113:1910) needs the combat map; skipped");
            Targets.Clear();
            return [];
        }
        if (width == 0xFF)
            Diag("(b) unreachable (no caller passes width 0xFF): SotSB's cone with width 0xFF (the area branch) is not ported; nothing drawn");
        CotabCone(length, width, map.Position(c));
        return [.. Targets];
    }
}
