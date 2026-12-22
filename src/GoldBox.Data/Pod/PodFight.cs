using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Data.Pod;

/// <summary>
/// Pools of Darkness v1.10's <see cref="FightKit"/> (docs/re/pod-combat.md section 1), built as SotSB's
/// <see cref="Sotsb.SotsbFight.Kit"/>: from a game folder's program (<see cref="Kit(PodProgram, BaseItemTable)"/>) or a
/// module's decoded rules files under <c>pod-1.10</c> encoded back into an empty data segment
/// (<see cref="Kit(PorRulesSet, BaseItemTable)"/>), read at PoD's offsets (the combat map at
/// <see cref="CombatMapOffsets.Pod110"/>, the spells at the file's own offset, 126 ids). The fight runs SotSB's routines
/// (<see cref="FightKit.Sotsb"/>, on Curse's <see cref="FightProgram.Cotab"/>) with PoD's variants (<see cref="FightKit.Pod"/>).
/// </summary>
/// <remarks>
/// The turn-undead table DS:09FB comes from the program's segment or from <c>rules/turnUndead.json</c> (none: a module
/// imported before s185); the recalculation (<see cref="FightKit.PodRecalc"/>) from the program's segment or, built from
/// a module (<see cref="Kit(GameModule)"/>), from the segment its files rebuild (<see cref="PodRecalcRules"/>, with
/// <c>rules/recalc.json</c>). Not carried yet: SotSB's item-handler gains and
/// class table (PoD's own tables are other lanes' ports). The item table is used as given (every field PoD reads is settled, docs/re/pod-records.md "Item"; +8 and +15 have no reader).
/// The host's <c>PodCombat</c> hook builds its fights with <see cref="FightKit.Create"/> on this kit (LANE-NOTES).
/// </remarks>
public static class PodFight
{
    private const int DsSize = 0x10000;

    /// <summary>The kit from the program in a game folder (its own data segment), or null when a table is not found.</summary>
    public static FightKit? Kit(PodProgram program, BaseItemTable items)
    {
        var rules = PodProgramImport.Decode(program);
        return Kit(rules, items, program.Program.Ds.ToArray(), fromProgram: true);
    }

    /// <summary>
    /// The kit from <paramref name="rules"/> (spells, combat map, AI steps, all under <c>pod-1.10</c>) and the item
    /// types, or null when one of those files is missing or names another profile.
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static FightKit? Kit(PorRulesSet rules, BaseItemTable items) => Kit(rules, items, null, fromProgram: false);

    /// <summary>
    /// The kit from <paramref name="rules"/> and the item types as <see cref="Kit(PorRulesSet, BaseItemTable)"/>, its
    /// recalculation (PoD <c>tpov_00ec:0ebf</c>) on <paramref name="recalcSegment"/>: the data segment the recalculations
    /// read (<see cref="PodProgram.SegmentFor"/>: a game folder's program segment with ITEMS, or a module's rebuilt one);
    /// null leaves it unset.
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static FightKit? Kit(PorRulesSet rules, BaseItemTable items, byte[]? recalcSegment) =>
        Kit(rules, items, null, fromProgram: false, recalcSegment);

    /// <summary>The kit of an imported PoD module: its rules files, item types and the recalculations' segment its files
    /// rebuild (<see cref="PodRecalcRules.SegmentOf"/>); null as <see cref="Kit(PorRulesSet, BaseItemTable)"/> or without
    /// item types.</summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static FightKit? Kit(GameModule module) =>
        module.ItemTypes() is { } items ? Kit(PorRulesTables.Read(module.Modules), items, PodRecalcRules.SegmentOf(module)) : null;

    private static FightKit? Kit(PorRulesSet rules, BaseItemTable items, byte[]? programDs, bool fromProgram,
        byte[]? recalcSegment = null)
    {
        var profile = PorRulesProfiles.Pod110;
        if (rules.Spells is not { } spells || rules.CombatMap is not { } map || rules.AiSteps is not { } ai)
            return null;
        IRulesDocument[] docs = [spells, map, ai];
        if (docs.Any(d => d.Profile != profile.Name))
            return null;
        var ds = programDs ?? DataSegment(rules);
        if (PorDsTables.Spells(ds, spells.DsOffset, profile.SpellCount) is not { } table)
            return null;
        var tables = Tables(ds, fromProgram);
        return new FightKit
        {
            Tables = tables,
            // PoD tpov_0135:0000's table DS:3FC6 (sizes 0..5), carried by the combat map file as the icon cells.
            PodIconCells = tables.IconDeltaBytes.Length >= FightKit.PodIconCellBytes
                ? tables.IconDeltaBytes.AsSpan(0, FightKit.PodIconCellBytes).ToArray() : null,
            Spells = table,
            // PoD's stat recalculation tpov_00ec:0ebf: arrows 0x1E, bolts 0x0C and 0x4A
            Items = items.SecondBoltType is not null ? items : items.WithPodTypes(),
            // tpov_00ec:0ebf with DS:94D6 the ITEMS table: the program's segment, or the one the module's files rebuild
            // (rules/recalc.json, the class bits, ITEMS: PodRecalcRules)
            PodRecalc = fromProgram ? GoldBox.Core.Game.PodRecalc.WithItems(ds, items.Raw)
                : recalcSegment is not null ? new GoldBox.Core.Game.PodRecalc(recalcSegment) : null,
            AiSteps = PorDsTables.Bytes(ds, ai.DsOffset, 40),
            // PoD's turn-undead table DS:09FB (row × 11 + level), read by tpov_00a1:11ef in the turning :10d8: the
            // program's, or rules/turnUndead.json's rows 1..13 (row 0 is never read: the target's row is above 0)
            PodTurnTable = TurnTable(ds, fromProgram ? null : rules.TurnUndead, fromProgram),
            PodAreaShape = AreaShape(programDs ?? recalcSegment),
            TurnUndead = null,
            Program = FightProgram.Cotab,
            Sotsb = true,
            Pod = true,
            SotsbSpellBytes = ds.AsSpan(spells.DsOffset, 16 * (profile.SpellCount + 1)).ToArray(),
        };
    }

    /// <summary>The bytes the turning reads, DS:09FB + 0 .. row 13's level 10 (<see cref="PodTurnUndead"/>): the program's,
    /// or the segment's when <paramref name="doc"/> names <c>pod-1.10</c> and v1.10's offset; else null.</summary>
    private static byte[]? TurnTable(byte[] ds, TurnUndeadDocument? doc, bool fromProgram)
    {
        var shape = PorRulesProfiles.Pod110;
        int length = shape.TurnUndeadStride * shape.TurnUndeadLastRow + shape.TurnUndeadFirstColumn + shape.TurnUndeadColumns;
        if (!fromProgram && (doc is null || doc.Profile != shape.Name || doc.DsOffset != PodTurnUndead.TableOffset))
            return null;
        return ds.AsSpan(PodTurnUndead.TableOffset, length).ToArray();
    }

    /// <summary>The area shapes DS:0A92..0AAA the computer's area aim <c>tpov_00a1:4334</c> reads, or null when the segment
    /// has none (a module imported before s232: import it again; its computer aims areas as single squares).</summary>
    private static byte[]? AreaShape(byte[]? ds) =>
        ds?.AsSpan(PodAim.AreaShapeDs, PodAim.AreaShapeLength).ToArray() is { } s && s[^1] != 0 ? s : null;

    /// <summary>The combat map's tables from a PoD data segment (the program's, or one rebuilt from the rules files,
    /// which hold no direction table: Core's).</summary>
    public static CombatTables Tables(ReadOnlySpan<byte> ds, bool fromProgram = false) =>
        PorCombatTables.Load(ds, null, CombatMapOffsets.Pod110, checkDirections: fromProgram);

    /// <summary>
    /// PoD's data segment as the decoded files give it: every file of <paramref name="rules"/> under <c>pod-1.10</c>
    /// encoded at its own offsets into an empty segment (cells no file owns read 0).
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static byte[] DataSegment(PorRulesSet rules)
    {
        var ds = new byte[DsSize];
        var owner = new Dictionary<int, IRulesDocument>();
        foreach (var (_, doc) in rules.Present())
        {
            if (doc.Profile != PorRulesProfiles.Pod110.Name)
                continue;
            foreach (var (off, b) in PorRulesTables.Encode(doc))
            {
                if (off >= ds.Length)
                    throw new RulesTablesException($"{doc.GetType().Name}: DS:{off:X4} is past the data segment");
                if (!owner.TryAdd(off, doc) && ds[off] != b)
                    throw new RulesTablesException($"{doc.GetType().Name}: DS:{off:X4} is also owned by {owner[off].GetType().Name} with another value");
                ds[off] = b;
            }
        }
        return ds;
    }
}
