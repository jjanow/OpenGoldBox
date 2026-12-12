using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Data.Sotsb;

/// <summary>
/// Secret of the Silver Blades' <see cref="FightKit"/> (docs/re/sotsb-party.md §4b "Wiring"), built as Curse's
/// <see cref="Cotab.CotabFight.Kit"/>: the decoded rules files under <c>sotsb-1.3</c> encoded back into an empty data
/// segment and read at SotSB's offsets (the combat map at <see cref="CombatMapOffsets.Sotsb13"/>, the spells at the
/// file's own offset, 117 ids). The fight runs Curse's routines (<see cref="FightProgram.Cotab"/>) with SotSB's parts
/// read so far (<see cref="FightKit.Sotsb"/>).
/// </summary>
/// <remarks>
/// SotSB has no turning (no Turn in its combat menu, sotsb-program-tables.md §5): the kit has no turn-undead table.
/// Without <c>rules/aiSteps.json</c> the kit is null rather than built on zeros. Not carried yet: the item handler's slot rows, the class table and the experience
/// rows Curse's kit adds (a build gap of the kit, not an open question about the program).
/// </remarks>
public static class SotsbFight
{
    private const int DsSize = 0x10000;

    /// <summary>
    /// The kit from <paramref name="rules"/> (spells, combat map, AI steps, all under <c>sotsb-1.3</c>) and
    /// the item types, or null when one of those files is missing or names another profile.
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static FightKit? Kit(PorRulesSet rules, BaseItemTable items)
    {
        var profile = PorRulesProfiles.Sotsb13;
        if (rules.Spells is not { } spells || rules.CombatMap is not { } map || rules.AiSteps is not { } ai)
            return null;
        IRulesDocument[] docs = [spells, map, ai];
        if (docs.Any(d => d.Profile != profile.Name))
            return null;
        var ds = DataSegment(rules);
        if (PorDsTables.Spells(ds, spells.DsOffset, profile.SpellCount) is not { } table)
            return null;
        return new FightKit
        {
            Tables = Tables(ds),
            Spells = table,
            Items = items.Sotsb ? items : items.WithSotsbTypes(), // arrows 0x1E, bolts 0x0C, scrolls by type
            AiSteps = PorDsTables.Bytes(ds, ai.DsOffset, 40),
            TurnUndead = null, // SotSB has no turning (sotsb-program-tables.md §5)
            Program = FightProgram.Cotab,
            Sotsb = true,
            SotsbSpellBytes = ds.AsSpan(spells.DsOffset, 16 * (profile.SpellCount + 1)).ToArray(),
            // The item handler's kind 1 (tpov_0100:1a23) reads the magic-user gains DS:5448 + 7 × level + 5.
            SotsbMageGains = rules.LevelStats is { SlotGains: { Count: > 0 } }
                ? ds.AsSpan(SotsbItemHandler.MageGainsDs, 7 * 128).ToArray() : null,
            // The ability recalculation's class table DS:4CA9 (tpov_0145:16c0's Constitution branch).
            SotsbClassLevels = rules.LevelStats is { ClassLevels: { DsOffset: SotsbAbilities.ClassLevelsDs } cl } && cl.Levels.Length >= SotsbAbilities.ClassLevelsLength
                ? [.. cl.Levels.Take(SotsbAbilities.ClassLevelsLength).Select(v => (byte)v)] : null,
        };
    }

    /// <summary>The combat map's tables from a SotSB data segment (the program's, or one rebuilt from the rules files:
    /// <see cref="DataSegment"/>, which holds no direction table: Core's).</summary>
    public static CombatTables Tables(ReadOnlySpan<byte> ds, bool fromProgram = false) =>
        PorCombatTables.Load(ds, null, CombatMapOffsets.Sotsb13, checkDirections: fromProgram);

    /// <summary>
    /// SotSB's data segment as the decoded files give it: every file of <paramref name="rules"/> under
    /// <c>sotsb-1.3</c> encoded at its own offsets into an empty segment (cells no file owns read 0).
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static byte[] DataSegment(PorRulesSet rules)
    {
        var ds = new byte[DsSize];
        var owner = new Dictionary<int, IRulesDocument>();
        foreach (var (_, doc) in rules.Present())
        {
            if (doc.Profile != PorRulesProfiles.Sotsb13.Name)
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
