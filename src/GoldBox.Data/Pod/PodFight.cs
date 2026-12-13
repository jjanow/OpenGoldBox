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
/// No turn-undead table (none located, pod-program-tables.md <c>[?]</c>). Not carried yet: SotSB's item-handler gains and
/// class table (PoD's own tables are other lanes' ports). The item table is used as given (PoD's item types <c>[?]</c>).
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

    private static FightKit? Kit(PorRulesSet rules, BaseItemTable items, byte[]? programDs, bool fromProgram)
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
            // tpov_00ec:0ebf with DS:94D6 the ITEMS table; the rules files lack its tables (DS:6DB2, 6DDB, 79FA...): open
            PodRecalc = fromProgram ? GoldBox.Core.Game.PodRecalc.WithItems(ds, items.Raw) : null,
            AiSteps = PorDsTables.Bytes(ds, ai.DsOffset, 40),
            // PoD's turn-undead table DS:09FB (rows × 11 columns), read by tpov_00a1:10d8; the rules files lack it
            PodTurnTable = fromProgram ? ds.AsSpan(PodTurnUndead.TableOffset, 0x100).ToArray() : null,
            TurnUndead = null,
            Program = FightProgram.Cotab,
            Sotsb = true,
            Pod = true,
            SotsbSpellBytes = ds.AsSpan(spells.DsOffset, 16 * (profile.SpellCount + 1)).ToArray(),
        };
    }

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
