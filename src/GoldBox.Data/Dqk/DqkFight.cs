using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Data.Dqk;

/// <summary>
/// The Dark Queen of Krynn v1.1's <see cref="FightKit"/>: Pools' (<see cref="Pod.PodFight"/>) with <see cref="FightKit.Dqk"/> set
/// and her own tables, from a game folder or an imported module (both through <see cref="DqkRules"/>).
/// </summary>
public static class DqkFight
{
    /// <summary>The kit for <paramref name="content"/>, or null for another game or when a table is missing.</summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static FightKit? Kit(IGameContent content) =>
        DqkRules.Files(content) is var (rules, cells) && content.ItemTypes() is { } items ? Kit(rules, cells, items) : null;

    public static FightKit? Kit(PorRulesSet rules, Module.Sotsb.RecalcCellsDocument cells, BaseItemTable items)
    {
        if (rules.Spells is not { } spells || rules.AiSteps is not { } ai || rules.CombatMap is null
            || DqkRules.Segment(rules, cells, items.Raw) is not { } ds
            || PorDsTables.Spells(ds, PodRecalc.Spells, DqkProgram.SpellTableCount) is not { } table)
            return null;
        var tables = PorCombatTables.Load(ds, null, DqkProgram.CombatMap11, checkDirections: false);
        return new FightKit
        {
            Tables = tables,
            PodIconCells = tables.IconDeltaBytes.Length >= FightKit.PodIconCellBytes
                ? tables.IconDeltaBytes.AsSpan(0, FightKit.PodIconCellBytes).ToArray() : null,
            Spells = table,
            Items = items.SecondBoltType is not null ? items : items.WithPodTypes(),
            PodRecalc = new PodRecalc(ds, PodTables.Dqk),
            AiSteps = AiSteps(ai),
            PodTurnTable = TurnTable(ds, rules.TurnUndead),
            PodAreaShape = PodAim.DqkAreaShape,
            TurnUndead = null,
            Program = FightProgram.Cotab,
            Sotsb = true,
            Dqk = true,
            SotsbSpellBytes = DqkRules.SpellBytes(spells),
        };
    }

    /// <summary>Her AI steps (6 x row + attempt, 0x2E248) as Pools' code indexes them (5 x row + attempt). Rows are 1 to 6 in both (combat
    /// byte 0x16); her row 0 is never read, and her column 0, the plain direction, drops out.</summary>
    internal static byte[] AiSteps(AiStepsDocument doc)
    {
        const int Stride = 5;
        var t = new byte[Stride * (doc.Rows.Max(r => r.Row) + 1) + 1];
        foreach (var row in doc.Rows)
            for (int n = 1; n <= Stride && Stride * row.Row + n < t.Length; n++)
                t[Stride * row.Row + n] = (byte)row.Attempts[n];
        return t;
    }

    /// <summary>The turning table from row 0 on (<see cref="PodTurnUndead"/>), 11 a row; row 0 is never read.</summary>
    private static byte[]? TurnTable(byte[] ds, TurnUndeadDocument? doc)
    {
        if (doc is null)
            return null;
        var t = new byte[PodTurnUndead.Columns * (doc.Rows.Count + 1)];
        ds.AsSpan(doc.DsOffset + PodTurnUndead.Columns, PodTurnUndead.Columns * doc.Rows.Count).CopyTo(t.AsSpan(PodTurnUndead.Columns));
        return t;
    }
}
