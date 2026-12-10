using GoldBox.Data.Module.Por;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Sotsb;

/// <summary>
/// The data segment SotSB's start menu routines read (Create <c>tpov_00ef:07c6</c>, Train <c>:4a8e</c>, Modify
/// <c>:2653</c>, H <c>tpov_0164:0f49</c>, the Curse import <c>tpov_00f8</c>) rebuilt from an imported module, which has
/// no data segment (docs/re/sotsb-start-menu.md §5): the recalculations' segment (<see cref="SotsbRecalcRules"/>:
/// the rules files, the class bits, <c>rules/recalc.json</c>, which hold every table in DS 44AD..5A2D) with
/// <c>rules/startMenu.json</c>'s tables outside that window (<see cref="StartMenuCellsDocument"/>).
/// </summary>
public static class SotsbStartMenuRules
{
    /// <summary>The segment, or null when the recalculations' segment cannot be rebuilt or a file is missing.</summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static byte[]? Segment(PorRulesSet rules, IReadOnlyList<int> classBits, RecalcCellsDocument? cells,
        StartMenuCellsDocument? start)
    {
        if (cells is null || start is null || start.Profile != PorRulesProfiles.Sotsb13.Name)
            return null;
        if (SotsbRecalcRules.Segment(rules, classBits, cells) is not { } ds)
            return null;
        start.WriteTo(ds);
        return ds;
    }
}
