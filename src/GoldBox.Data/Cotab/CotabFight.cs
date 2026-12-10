using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Data.Cotab;

/// <summary>
/// Curse of the Azure Bonds' <see cref="FightKit"/> (docs/re/cotab-program-tables.md §7): the fight's tables from the
/// decoded rules files (a module's <c>rules/*.json</c> under <c>cotab-1.3</c>, or the same files decoded from the
/// folder's program by <see cref="Module.Cotab.CotabProgramImport.Decode"/>). A Curse module carries no
/// <c>rules/program.json</c>, so the files are encoded back into an empty data segment
/// (<see cref="PorRulesTables.Encode"/>) and read there at Curse's offsets; bytes no file owns read 0. The two the
/// program reads beyond the tables are owned (docs/re/cotab-fight.md "The arena"): terrain 64 and 65 (the fords) are
/// in <c>combatMap.json</c>'s terrain, and the AI step pattern's row 6 attempt 6 (base + 36) is its ring-direction
/// table's first byte. Rows 0 of the step pattern and of the turn-undead table are not indexed.
/// </summary>
/// <remarks>
/// Not put into Core's PoR-shaped readers (Curse's own routines read their own copies, listed with each): the experience table as
/// PoR's (Core reads PoR's flat class × 14 + level longints; Curse's rows are 0x63 bytes, §4; Restoration gets its rows
/// from <see cref="ExperienceRows"/>), the level-stats tables (PoR's
/// 0x2AA87 indexes THAC0 × 11 and saves × 0x2D; Curse's <c>tpov_00fe:000f</c> is CHANGED-logic, × 13 and × 0x3C; its
/// slot tables are <c>rules/levelStats.json</c>'s <c>slotGains</c>, read by the record recalculations) and the effect
/// handlers' name lists (Curse has none, §5). The spell table keeps all 100 ids;
/// its casting-class byte is numbered anew in Curse (§2: 0 cleric, 1 druid, 2 magic-user, 3 item power).
/// </remarks>
public static class CotabFight
{
    /// <summary>The data segment the files are encoded into (Curse's is under 0x4800 bytes).</summary>
    private const int DsSize = 0x10000;

    /// <summary>
    /// The kit from <paramref name="rules"/> (spells, AI steps, turn undead, combat map, all under <c>cotab-1.3</c>)
    /// and the item types, or null when one of those files is missing or names another profile.
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static FightKit? Kit(PorRulesSet rules, BaseItemTable items)
    {
        var profile = PorRulesProfiles.Cotab13;
        if (rules.Spells is not { } spells || rules.AiSteps is not { } ai || rules.TurnUndead is not { } turn
            || rules.CombatMap is not { } map)
            return null;
        IRulesDocument[] docs = [spells, ai, turn, map];
        if (docs.Any(d => d.Profile != profile.Name))
            return null;
        var ds = DataSegment(rules);
        if (PorDsTables.Spells(ds, spells.DsOffset, profile.SpellCount) is not { } table
            || PorDsTables.TurnUndead(ds, turn.DsOffset) is not { } turnUndead)
            return null;
        return new FightKit
        {
            Tables = PorCombatTables.Load(ds, null, profile.CombatMap, checkDirections: false),
            Spells = table,
            Items = items,
            AiSteps = PorDsTables.Bytes(ds, ai.DsOffset, 40),
            TurnUndead = turnUndead,
            Program = FightProgram.Cotab,
            // Restoration's rows DS:4293: the experience file's longints with the slot gains in the rows' tails, as
            // the program's bytes lie (rules/levelStats.json's slotGains; without them the tails read 0).
            CotabExperienceRows = rules.Experience is { } xp && xp.Profile == profile.Name
                && profile.ExperienceStride == FightSpells.CotabExperienceStride
                ? ds.AsSpan(xp.DsOffset, 8 * FightSpells.CotabExperienceStride).ToArray() : null,
            // DS:3EBB from rules/levelStats.json (s116; a module imported before carries none: null, the Constitution
            // branch of the recalculation and the fixed Raise Dead then do nothing; the import cache re-imports).
            CotabClassLevels = ClassLevels(rules.LevelStats, profile),
            // DS:44AB from rules/levelStats.json (s117; a module imported before carries none: the item handler's
            // kind 1 is then reported and not run).
            CotabMageSlotRows = MageSlotRows(rules.LevelStats, profile),
        };
    }

    /// <summary>
    /// Curse's data segment as the decoded files give it: every file of <paramref name="rules"/> under
    /// <c>cotab-1.3</c> encoded at its own offsets into an empty segment (cells no file owns read 0).
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static byte[] DataSegment(PorRulesSet rules)
    {
        var ds = new byte[DsSize];
        var owner = new Dictionary<int, IRulesDocument>();
        foreach (var (_, doc) in rules.Present())
        {
            if (doc.Profile != PorRulesProfiles.Cotab13.Name)
                continue;
            foreach (var (off, b) in PorRulesTables.Encode(doc))
            {
                if (off >= ds.Length)
                    throw new RulesTablesException($"{doc.GetType().Name}: DS:{off:X4} is past the data segment");
                // levelStats.json's raw mageSlotRows run on over other files' tables: a shared byte must agree.
                if (!owner.TryAdd(off, doc) && ds[off] != b)
                    throw new RulesTablesException($"{doc.GetType().Name}: DS:{off:X4} is also owned by {owner[off].GetType().Name} with another value");
                ds[off] = b;
            }
        }
        return ds;
    }

    /// <summary>The item handler's magic-user slot rows DS:44AB (<see cref="FightKit.CotabMageSlotRows"/>) from
    /// <c>rules/levelStats.json</c>'s <c>mageSlotRows</c>; null without it, under another profile, or when it is not
    /// the 641 bytes at DS:44AB.</summary>
    public static byte[]? MageSlotRows(LevelStatsDocument? stats, PorRulesProfile profile) =>
        stats is { MageSlotRows: { } t } && stats.Profile == profile.Name && t.DsOffset == CotabItemHandler.MageSlotRowsDs
            && t.Bytes.Length == CotabItemHandler.MageSlotRowsLength && t.Bytes.All(v => v is >= 0 and <= 255)
            ? [.. t.Bytes.Select(v => (byte)v)] : null;

    /// <summary>The class table DS:3EBB (<see cref="FightKit.CotabClassLevels"/>) from <c>rules/levelStats.json</c>'s
    /// <c>classLevels</c>; null without it, under another profile, or when it is not 8 bytes at DS:3EBB.</summary>
    public static byte[]? ClassLevels(LevelStatsDocument? stats, PorRulesProfile profile) =>
        stats is { ClassLevels: { } t } && stats.Profile == profile.Name && t.DsOffset == CotabAbilities.ClassLevelsDs
            && t.Levels.Length == CotabAbilities.ClassLevelsLength && t.Levels.All(v => v is >= 0 and <= 255)
            ? [.. t.Levels.Select(v => (byte)v)] : null;

    /// <summary>
    /// Restoration's experience rows (DS:4293, 8 × 0x63 bytes, <see cref="FightSpells.CotabExperienceRows"/>) rebuilt
    /// from <c>rules/experience.json</c> (levels 2–12 under <c>cotab-1.3</c>); null without that file. The bytes the file
    /// does not carry read 0 `[?]`: levels 0 and 1 (Restoration reads level + 1, so never these) and the flag bytes
    /// after level 12, which the program reads as the next level's longint for a class at level 12 or 13 (0 here: no
    /// such class is chosen; docs/re/cotab-program-tables.md §4).
    /// </summary>
    public static byte[]? ExperienceRows(ExperienceDocument? xp, PorRulesProfile profile)
    {
        if (xp is null || xp.Profile != profile.Name || profile.ExperienceStride != FightSpells.CotabExperienceStride)
            return null;
        var rows = new byte[8 * FightSpells.CotabExperienceStride];
        foreach (var c in xp.Classes)
            for (int i = 0; i < c.Levels.Length; i++)
            {
                int at = FightSpells.CotabExperienceStride * c.Class + 4 * (ExperienceDocument.FirstLevel + i);
                if (c.Class is >= 0 and < 8 && at + 4 <= FightSpells.CotabExperienceStride * (c.Class + 1))
                    System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(rows.AsSpan(at), c.Levels[i]);
            }
        return rows;
    }
}
