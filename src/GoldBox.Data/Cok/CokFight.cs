using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Data.Cok;

/// <summary>
/// Champions of Krynn v1.2's <see cref="FightKit"/> (G6, s219; docs/re/cok-program-tables.md section 2), built as
/// <see cref="Cotab.CotabFight"/> and <see cref="Pod.PodFight"/>: from a game folder's program
/// (<see cref="Kit(CokProgram, BaseItemTable)"/>, its own data segment) or a module's decoded rules files under
/// <c>cok-1.2</c> encoded back into an empty data segment (<see cref="Kit(PorRulesSet, BaseItemTable)"/>). The fight
/// runs Curse's routines (<see cref="FightKit.Program"/> = <see cref="FightProgram.Cotab"/>, <see cref="FightKit.Sotsb"/>
/// false) with CoK's variants (<see cref="FightKit.Cok"/>).
/// </summary>
/// <remarks>
/// Carried: the combat map (<see cref="CokFightTables.CombatMap12"/>: directions, terrain, icon cells, placement rings,
/// feature steps, wild class), the spells (107 ids), the AI step pattern (DS:0396, 40 bytes), CoK's turn-undead table
/// raw (<see cref="FightKit.CokTurnUndead"/>, 13 bytes a row) and experience rows (<see cref="FightKit.CokExperienceRows"/>).
/// Null by design: <see cref="FightKit.TurnUndead"/> (Core's table is Curse's 10-byte rows; CoK turns through its own
/// <c>tpov_0088:12b7</c> / <c>:14a2</c>, <see cref="CokTurnUndead"/>, on <see cref="FightKit.CokTurnUndead"/>'s rows),
/// <see cref="FightKit.CotabExperienceRows"/> and
/// <see cref="FightKit.CotabMageSlotRows"/> (their readers, Curse's Restoration and item handler, have no CoK partner).
/// <see cref="FightKit.CotabClassLevels"/> carries CoK's own table DS:3903 (<see cref="ClassLevels"/>), read by CoK's
/// <c>tpov_00db:1743</c> (<see cref="CokAbilities"/>), never by Curse's routine.
/// </remarks>
public static partial class CokFight
{
    private const int DsSize = 0x10000;

    /// <summary>The kit of a CoK game folder (its program and <c>ITEMS</c>), or null when one is missing or a table is
    /// not found.</summary>
    public static FightKit? Kit(DaxGameDirectory dir) =>
        CokProgram.Open(dir) is { } program && dir.Find("ITEMS") is { } items
            ? Kit(program, BaseItemTable.FromItemsFile(File.ReadAllBytes(items))) : null;

    /// <summary>The kit from the program in a game folder (its own data segment), or null when a table is not found.</summary>
    public static FightKit? Kit(CokProgram program, BaseItemTable items) =>
        Kit(CokProgramImport.Decode(program), items, program.Program.Ds.ToArray());

    /// <summary>
    /// The kit from <paramref name="rules"/> (spells, AI steps, combat map, turn undead, all under <c>cok-1.2</c>) and
    /// the item types, or null when one of those files is missing or names another profile.
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static FightKit? Kit(PorRulesSet rules, BaseItemTable items) => Kit(rules, items, null);

    /// <summary>The kit of an imported CoK module (its rules files and item types; its recalculation and training on
    /// <see cref="CokRecalcRules.SegmentOf"/>'s segment, unset for a module without <c>rules/recalc.json</c>); null as
    /// <see cref="Kit(PorRulesSet, BaseItemTable)"/> or without item types.</summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static FightKit? Kit(GameModule module) =>
        module.ItemTypes() is { } items ? Kit(PorRulesTables.Read(module.Modules), items, CokRecalcRules.SegmentOf(module)) : null;

    private static FightKit? Kit(PorRulesSet rules, BaseItemTable items, byte[]? programDs)
    {
        var profile = PorRulesProfiles.Cok12;
        if (rules.Spells is not { } spells || rules.AiSteps is not { } ai || rules.TurnUndead is not { } turn
            || rules.CombatMap is not { } map)
            return null;
        IRulesDocument[] docs = [spells, ai, turn, map];
        if (docs.Any(d => d.Profile != profile.Name))
            return null;
        var ds = programDs ?? DataSegment(rules);
        if (PorDsTables.Spells(ds, spells.DsOffset, profile.SpellCount) is not { } table)
            return null;
        var recalc = programDs is null ? null : CokRecalc.Segment(programDs, items);
        return new FightKit
        {
            Tables = PorCombatTables.Load(ds, null, profile.CombatMap, checkDirections: false),
            Spells = table,
            Items = ReferenceEquals(items.ScrollTypes, BaseItemTable.CokScrollTypes) ? items : items.WithCokTypes(), // arrows 0x1E, bolts 0x0C, scrolls 0x27 / 0x28
            AiSteps = PorDsTables.Bytes(ds, ai.DsOffset, 40),
            Program = FightProgram.Cotab,
            Sotsb = false,
            Cok = true,
            // CoK's record recalculation: the stat pass tpov_00e6:0d20 alone, as the fight start tpov_005e:10d9, the turn
            // tpov_0088 and the attack call it. The class pass tpov_00f7:0433 has no caller in a fight unit (only tpov_009e
            // and tpov_00a4): it unreadies what no class may use, so it disarmed every monster. It reads the program's
            // segment, or a module's (CokRecalcRules). From the rules files alone the records keep the values the game
            // stored (PoR's StatRecalc reads PoR's money words, which a CoK record does not have).
            // CoK's class table DS:3903 for its ability recalculation tpov_00db:1743 (CokAbilities, through
            // EffectHandlers.CotabRecalculate on a CoK engine; CokFight.ClassLevels.cs).
            CotabClassLevels = ClassLevels(rules, programDs),
            CokRecalc = recalc,
            CokTraining = programDs is null || recalc is null ? null : new CokTraining(programDs, recalc),
            Recalculate = recalc is null ? NoRecalculation : c =>
            {
                if (c.Record.Length == 0x199)
                    recalc.Stat(c);
            },
            CokTurnUndead = turn.DsOffset + CokFightTables.TurnUndeadLength <= ds.Length
                ? ds.AsSpan(turn.DsOffset, CokFightTables.TurnUndeadLength).ToArray() : null,
            CokExperienceRows = rules.Experience is { } xp && xp.Profile == profile.Name
                && profile.ExperienceStride == FightKit.CokExperienceStride
                && xp.DsOffset + profile.ExperienceRows * FightKit.CokExperienceStride <= ds.Length
                ? ds.AsSpan(xp.DsOffset, profile.ExperienceRows * FightKit.CokExperienceStride).ToArray() : null,
        };
    }

    /// <summary>The kit's stand-in recalculation: leaves the record as it is; only for a kit without the program's
    /// recalculation tables (a module imported before rules/recalc.json, s227).</summary>
    public static void NoRecalculation(EclCharacter c) { }

    /// <summary>
    /// CoK's data segment as the decoded files give it: every file of <paramref name="rules"/> under <c>cok-1.2</c>
    /// encoded at its own offsets into an empty segment (cells no file owns read 0).
    /// </summary>
    /// <exception cref="RulesTablesException">Two files give a byte different values, or a file does not encode.</exception>
    public static byte[] DataSegment(PorRulesSet rules)
    {
        var ds = new byte[DsSize];
        var owner = new Dictionary<int, IRulesDocument>();
        foreach (var (_, doc) in rules.Present())
        {
            if (doc.Profile != PorRulesProfiles.Cok12.Name)
                continue;
            foreach (var (off, b) in PorRulesTables.Encode(doc))
            {
                if (off >= ds.Length)
                    throw new RulesTablesException($"{doc.GetType().Name}: DS:{off:X4} is past the data segment");
                // The turn-undead table's row 1 column 0 is the wild class table's last byte (DS:0451), as in Curse.
                if (!owner.TryAdd(off, doc) && ds[off] != b)
                    throw new RulesTablesException($"{doc.GetType().Name}: DS:{off:X4} is also owned by {owner[off].GetType().Name} with another value");
                ds[off] = b;
            }
        }
        return ds;
    }
}
