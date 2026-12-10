using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Sotsb;

/// <summary>
/// SotSB's record recalculations (<see cref="SotsbRecalc"/>, <c>tpov_0151:2141</c> / <c>tpov_0164:0366</c>) from an
/// imported module, which has no data segment (docs/re/sotsb-save.md §2b "From a module"): the segment is rebuilt from
/// the files the import writes, as the fight kit's (<see cref="SotsbFight.DataSegment"/>): <c>rules/levelStats.json</c>
/// (THAC0 DS:4C0C, saves DS:5592 with the thief row DS:57AE inside it, thief base / race / Dexterity DS:4CAD / 4D3D /
/// 4D48, the slot gains DS:50A1 / 52D2 / 538D / 5448), <c>rules/spells.json</c> (DS:449D), <c>rules/experience.json</c>
/// (the rows the slot gains are the tails of), <c>rules/recalc.json</c> (<see cref="RecalcCellsDocument"/>: the
/// program's bytes around the tables, which a level, race or ability outside a table reads),
/// <c>records/itemTypes.json</c>'s <c>classBits</c> (DS:4C92) and its table (DS:7524). A module imported before
/// <c>rules/recalc.json</c> existed (s156) reads 0 at those cells.
/// </summary>
public static class SotsbRecalcRules
{
    /// <summary>
    /// The recalculations from <paramref name="rules"/>, <paramref name="classBits"/> (DS:4C92, class 0..6) and
    /// <paramref name="items"/>, or null when <c>levelStats.json</c> or <c>spells.json</c> is missing, names another
    /// profile, or does not place its tables at v1.30's offsets (the port reads them there), or the class bits are not
    /// seven.
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static SotsbRecalc? From(PorRulesSet rules, IReadOnlyList<int> classBits, BaseItemTable items,
        RecalcCellsDocument? cells = null) =>
        Segment(rules, classBits, cells) is { } ds ? SotsbRecalc.Segment(ds, items) : null;

    /// <summary>The data segment <see cref="From"/> rebuilds (the item table at DS:7524 still zero), or null as there.</summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static byte[]? Segment(PorRulesSet rules, IReadOnlyList<int> classBits, RecalcCellsDocument? cells = null)
    {
        var profile = PorRulesProfiles.Sotsb13.Name;
        if (rules.LevelStats is not { } ls || rules.Spells is not { } sp || ls.Profile != profile || sp.Profile != profile
            || classBits.Count != SotsbItemClassBits.ClassCount)
            return null;
        if (ls.Thac0.DsOffset != SotsbRecalc.Thac0 || ls.Saves.DsOffset != SotsbRecalc.Saves
            || ls.ThiefBase.DsOffset != SotsbRecalc.ThiefBase || ls.ThiefRace.DsOffset != SotsbRecalc.ThiefRace
            || ls.ThiefDex.DsOffset != SotsbRecalc.ThiefDex || sp.DsOffset != SotsbRecalc.Spells
            || ls.SlotGains is not { } gains
            || !gains.Select(g => g.DsOffset).SequenceEqual([SotsbRecalc.ClericGain, SotsbRecalc.PaladinGain,
                SotsbRecalc.RangerGain, SotsbRecalc.MageGain]))
            return null;
        var ds = SotsbFight.DataSegment(rules);
        if (cells is not null)
        {
            if (cells.Profile != profile)
                return null;
            cells.WriteTo(ds);
        }
        for (int k = 0; k < classBits.Count; k++)
            ds[SotsbRecalc.ClassItemBits + k] = (byte)classBits[k];
        return ds;
    }

    /// <summary>The usability bits of class 0..6 from <paramref name="doc"/> (<c>records/itemTypes.json</c>'s <c>classBits</c>), or null unless all
    /// seven are there.</summary>
    public static IReadOnlyList<int>? ClassBits(ItemClassBitsDocument? doc) =>
        doc is { Classes: { Count: SotsbItemClassBits.ClassCount } c }
        && c.Select(x => x.Class).Order().SequenceEqual(Enumerable.Range(0, SotsbItemClassBits.ClassCount))
            ? [.. c.OrderBy(x => x.Class).Select(x => x.Bit)] : null;
}
