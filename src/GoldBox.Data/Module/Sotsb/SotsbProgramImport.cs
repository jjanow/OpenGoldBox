using GoldBox.Data.Cotab;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;
using GoldBox.Data.Sotsb;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// The program part of SotSB's import (docs/re/sotsb-program-tables.md), as Curse's <c>CotabProgramImport</c>:
/// <c>text/en.json</c> (the catalogue's strings, the item name words, spell names 1–117, the page prompt) and the decoded
/// rules files located so far, under the <c>sotsb-1.3</c> rules profile, and <c>rules/view.json</c> (the 3D view's
/// tables, docs/re/sotsb-view3d.md). No <c>rules/program.json</c>.
/// </summary>
public static class SotsbProgramImport
{
    /// <summary>Imports the program in <paramref name="game"/>; notes what is missing in the report.</summary>
    internal static void Run(DaxGameDirectory game, DaxImport im)
    {
        var report = im.Report;
        if (SotsbProgram.Open(game) is not { } program)
        {
            report.Notes.Add("no START.EXE: text/en.json and rules/ not written");
            return;
        }
        im.Read.Add("START.EXE");
        if (program.Program.Overlay is not null)
            im.Read.Add("GAME.OVR");

        var texts = program.Texts();
        ModuleJson.Write(im.Out(TextDocument.RelativePath), new TextDocument
        {
            Strings = new Dictionary<string, string>(texts.OrderBy(kv => kv.Key, StringComparer.Ordinal)),
            SpellNames = program.SpellNames(),
            PagePrompt = program.PagePrompt(),
        });
        report.Texts = texts.Count;
        if (texts.Count == 0)
            report.Notes.Add("GAME.OVR is not the v1.3 overlay: no program texts");
        else
            report.Notes.Add($"text/en.json: {SotsbTextCatalog.PairedWithCotab} of Curse's " +
                             $"{CotabTextCatalog.Overlay.Count + CotabTextCatalog.Image.Count} text keys, " +
                             $"{SotsbTextCatalog.OwnKeys.Count} of SotSB's own (the others: re/sotsb-program-tables.md §1)");

        if (program.ViewTables() is { } view)
            ModuleJson.Write(im.Out(ViewTablesDocument.RelativePath), ViewTablesDocument.From(view));
        else
            report.Notes.Add("START.EXE: wall-piece table not found in the expanded image: no rules/view.json");

        // The window frame's symbols (root:1a90, root:1c69; sotsb-start-menu.md §6).
        if (SotsbWindowFrame.Read(program.Program) is { } frame)
            ModuleJson.Write(im.Out(LineFrameDocument.RelativePath), frame);
        else
            report.Notes.Add("START.EXE: the frame symbols were not found: no rules/lineFrame.json (the braid is drawn)");

        var set = Decode(program);
        var ds = program.Program.Ds.ToArray();
        foreach (var (path, doc) in set.Present())
        {
            ModuleJson.Write(im.Out(path), (object)doc);
            if (PorRulesTables.Encode(doc).Any(kv => kv.Key >= ds.Length || ds[kv.Key] != kv.Value))
                report.Notes.Add($"{path}: does not rebuild the program's bytes");
        }
        report.RulesTables = set.Present().Count();
        // The cells the record recalculations can reach outside the files' tables (rules/recalc.json).
        ModuleJson.Write(im.Out(RecalcCellsDocument.RelativePath), RecalcCells(set, ds));
        // The start menu's tables outside that window (rules/startMenu.json): Create, Train, Modify, H, the Curse import.
        if (StartMenuCellsDocument.From(ds) is { } start)
            ModuleJson.Write(im.Out(StartMenuCellsDocument.RelativePath), start);
        else
            report.Notes.Add("START.EXE: the data segment is too short for rules/startMenu.json");
        var missing = PorRulesProfiles.Sotsb13.RequiredFiles.Except(set.Present().Select(p => p.Path)).ToList();
        if (missing.Count > 0)
            report.Notes.Add("rules tables not found in the program: " + string.Join(", ", missing));
        if (!texts.Keys.Any(k => k.StartsWith(SotsbTextCatalog.ItemWordKey, StringComparison.Ordinal)))
            report.Notes.Add("text/en.json: the item name words were not found (items show no names)");
        report.Notes.Add("rules/turnUndead.json is not written: SotSB has no turning (re/sotsb-program-tables.md §5)");
    }

    /// <summary>The decoded rules files of the tables found (each null when its table was not found or does not
    /// have the <c>sotsb-1.3</c> shape).</summary>
    public static PorRulesSet Decode(SotsbProgram program)
    {
        const string profile = "sotsb-1.3";
        var shape = PorRulesProfiles.Sotsb13;
        var ds = program.Program.Ds.ToArray();
        var o = program.Offsets;
        return new PorRulesSet
        {
            Spells = o.Spells is { } sp && o.SpellCount == shape.SpellCount && sp + 16 * (shape.SpellCount + 1) <= ds.Length
                ? PorRulesTables.DecodeSpells(ds, sp, profile) : null,
            Experience = o.Experience is { } xp && o.ExperienceStride == shape.ExperienceStride
                         && xp + shape.ExperienceStride * shape.Classes <= ds.Length
                ? PorRulesTables.DecodeExperience(ds, xp, profile) : null,
            LevelStats = o.LevelTables is { } l
                ? PorRulesTables.DecodeLevelStats(ds, l.Thac0, null, null, l.Saves, l.ThiefBase, l.ThiefRace, l.ThiefDex, profile,
                    // the ability recalculation's class table DS:4CA9 (7 bytes read; 8 carried, s156)
                    classLevels: GoldBox.Core.Game.SotsbAbilities.ClassLevelsDs + 8 <= ds.Length ? GoldBox.Core.Game.SotsbAbilities.ClassLevelsDs : null,
                    slotGains: SlotGainTables(l, o.ExperienceStride, ds.Length))
                : null,
            AiSteps = o.AiSteps is { } ai && ai + 5 * 7 <= ds.Length ? PorRulesTables.DecodeAiSteps(ds, ai, profile) : null,
            RandomItems = o.RandomItems is { } ri ? PorRulesTables.DecodeRandomItems(ds, ri, profile) : null,
            CombatMap = CombatMapAt(ds, o.CombatMap) ? PorRulesTables.DecodeCombatMap(ds, profile) : null,
            Creation = Creation(ds, o.ClassesByRace, profile),
        };
    }

    /// <summary><c>rules/recalc.json</c>: the program's bytes in the recalculations' reach that neither a file of
    /// <paramref name="set"/> nor the class bits DS:4C92 (<c>records/itemTypes.json</c>) own.</summary>
    public static RecalcCellsDocument RecalcCells(PorRulesSet set, ReadOnlySpan<byte> ds)
    {
        var owned = new HashSet<int>(set.Present().SelectMany(p => PorRulesTables.Encode(p.Doc).Keys));
        owned.UnionWith(Enumerable.Range(Core.Game.SotsbRecalc.ClassItemBits, SotsbItemClassBits.ClassCount));
        return RecalcCellsDocument.From(ds, owned);
    }

    private static CreationDocument? Creation(byte[] ds, int? classesByRace, string profile)
    {
        if (classesByRace is not { } b || b + CreationDocument.RowSize * (PorRulesProfiles.Sotsb13.CreationLastRace + 1) > ds.Length)
            return null;
        try
        {
            return PorRulesTables.DecodeCreation(ds, b, profile);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// The four slot-gain tables with their classes (<c>tpov_0164:0000</c>'s order: the cleric's <c>:062c</c>, the
    /// paladin's from level 9, the ranger's from level 8, the magic-user's; the locator sorts them, which is the same
    /// order), or null unless each is the first plus the experience stride times its class (the tails of the
    /// experience rows, as Curse's) and level 18's row lies in the segment.
    /// </summary>
    public static IReadOnlyList<(int Class, int DsOffset)>? SlotGainTables(SotsbLevelTables l, int stride, int dsLength)
    {
        var classes = CotabProgramImport.SlotGainClasses;
        var shape = PorRulesProfiles.Sotsb13;
        if (l.SlotTables.Length != classes.Count || stride != shape.ExperienceStride)
            return null;
        var tables = classes.Select((c, i) => (Class: c, DsOffset: l.SlotTables[i])).ToList();
        int end = shape.SlotGainSpellLevels * (shape.SlotGainLastLevel + 1) + 1;
        return tables.All(t => t.DsOffset == l.SlotTables[0] + stride * t.Class && t.DsOffset + end <= dsLength) ? tables : null;
    }

    /// <summary>The located combat map offsets are the ones the <c>sotsb-1.3</c> profile names and hold the tables (the
    /// direction table checks).</summary>
    private static bool CombatMapAt(byte[] ds, CombatMapOffsets? at)
    {
        if (at != PorRulesProfiles.Sotsb13.CombatMap)
            return false;
        try
        {
            PorCombatTables.Load(ds, null, at);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
