using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Data.Por;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cok;

/// <summary>
/// The program part of CoK's import (docs/re/cok-program-tables.md), as SotSB's <c>SotsbProgramImport</c>:
/// <c>text/en.json</c> (the item name words, spell names 1–107, the page prompt; the catalogue of the overlay's
/// messages is <see cref="Data.Cok.CokTextCatalog"/>) and the decoded rules files located so far, under the <c>cok-1.2</c> rules
/// profile, the turn-undead table and the combat map's tables included (<see cref="CokFightTables"/>, s219). No
/// <c>rules/program.json</c> yet.
/// </summary>
public static class CokProgramImport
{
    public const string Profile = "cok-1.2";

    /// <summary>Imports the program in <paramref name="game"/>; notes what is missing in the report.</summary>
    internal static void Run(DaxGameDirectory game, DaxImport im)
    {
        var report = im.Report;
        if (CokProgram.Open(game) is not { } program)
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
            report.Notes.Add("text/en.json: the item name words were not found (items show no names)");
        report.Notes.Add("text/en.json: item words, spell names, the page prompt and the messages of CokTextCatalog (re/cok-program-tables.md section 1)");

        if (program.ViewTables() is { } view)
            ModuleJson.Write(im.Out(ViewTablesDocument.RelativePath), ViewTablesDocument.From(view));
        else
            report.Notes.Add("START.EXE: wall-piece table not found in the expanded image: no rules/view.json");

        var set = Decode(program);
        var ds = program.Program.Ds.ToArray();
        foreach (var (path, doc) in set.Present())
        {
            ModuleJson.Write(im.Out(path), (object)doc);
            if (PorRulesTables.Encode(doc).Any(kv => kv.Key >= ds.Length || ds[kv.Key] != kv.Value))
                report.Notes.Add($"{path}: does not rebuild the program's bytes");
        }
        // The rest of what the recalculation, Train, K, Create and Modify read, so the module plays without the folder.
        ModuleJson.Write(im.Out(Sotsb.RecalcCellsDocument.RelativePath), CokRecalcRules.Cells(set, ds));
        report.RulesTables = set.Present().Count();
        var missing = PorRulesProfiles.Cok12.RequiredFiles.Except(set.Present().Select(p => p.Path)).ToList();
        if (missing.Count > 0)
            report.Notes.Add("rules tables not found in the program: " + string.Join(", ", missing));
    }

    /// <summary>The decoded rules files of the tables found (each null when its table was not found or does not have
    /// the <c>cok-1.2</c> shape).</summary>
    public static PorRulesSet Decode(CokProgram program)
    {
        var shape = PorRulesProfiles.Cok12;
        var ds = program.Program.Ds.ToArray();
        var o = program.Offsets;
        return new PorRulesSet
        {
            Spells = o.Spells is { } sp && o.SpellCount == shape.SpellCount && sp + 16 * (shape.SpellCount + 1) <= ds.Length
                ? PorRulesTables.DecodeSpells(ds, sp, Profile) : null,
            Experience = o.Experience is { } xp && o.ExperienceStride == shape.ExperienceStride
                         && xp + shape.ExperienceStride * shape.ExperienceRows <= ds.Length
                ? PorRulesTables.DecodeExperience(ds, xp, Profile) : null,
            LevelStats = o.LevelTables is { } l && SlotGainTables(o, ds.Length) is { } gains
                ? Guarded(() => PorRulesTables.DecodeLevelStats(ds, l.Thac0, null, null, l.Saves, l.ThiefBase, l.ThiefRace,
                    l.ThiefDex, Profile, classLevels: o.ClassLevels, slotGains: gains))
                : null,
            AiSteps = o.AiSteps is { } ai && ai + 5 * 7 <= ds.Length ? PorRulesTables.DecodeAiSteps(ds, ai, Profile) : null,
            RandomItems = o.RandomItems is { } ri ? Guarded(() => PorRulesTables.DecodeRandomItems(ds, ri, Profile) with
            {
                ScrollSpellsDsOffset = o.ScrollSpells is { } ss && ss + CokTreasureMaker.ScrollBytes <= ds.Length ? ss : null,
                ScrollSpells = o.ScrollSpells is { } s2 && s2 + CokTreasureMaker.ScrollBytes <= ds.Length
                    ? [.. ds.AsSpan(s2, CokTreasureMaker.ScrollBytes).ToArray().Select(b => (int)b)] : null,
            }) : null,
            Creation = Creation(ds, o.ClassesByRace),
            TurnUndead = CokFightTables.TurnUndeadBase(program.Program) is { } tu
                         && tu + CokFightTables.TurnUndeadLength <= ds.Length
                ? PorRulesTables.DecodeTurnUndead(ds, tu, Profile) : null,
            CombatMap = CokFightTables.CombatMap(program.Program) == shape.CombatMap
                ? Guarded(() => PorRulesTables.DecodeCombatMap(ds, Profile)) : null,
        };
    }

    /// <summary>A table whose locator hit lies too near the segment's end (another release's program): null, so the import
    /// notes it as not found instead of stopping.</summary>
    private static T? Guarded<T>(Func<T> decode) where T : class
    {
        try
        {
            return decode();
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or IndexOutOfRangeException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>
    /// The slot-gain tables of the rows that have them (<see cref="CokProgram.SlotGainRows"/>), keyed by the experience
    /// row (the document's <c>class</c>): the slot base plus the stride times the row. Null unless the slot base is the
    /// experience table's row 0 plus 0x29 (the tails of the rows, as Curse's) and the last row's level 12 lies in the
    /// segment.
    /// </summary>
    public static IReadOnlyList<(int Class, int DsOffset)>? SlotGainTables(CokProgramOffsets o, int dsLength)
    {
        var shape = PorRulesProfiles.Cok12;
        if (o.LevelTables is not { } l || o.Experience is not { } xp || o.ExperienceStride != shape.ExperienceStride
            || l.SlotGains != xp + 0x29)
            return null;
        var tables = CokProgram.SlotGainRows.Select(r => (Class: r, DsOffset: l.SlotGains + shape.ExperienceStride * r)).ToList();
        int end = shape.SlotGainSpellLevels * (shape.SlotGainLastLevel + 1) + 1;
        return tables[^1].DsOffset + end <= dsLength ? tables : null;
    }

    private static CreationDocument? Creation(byte[] ds, int? classesByRace)
    {
        var shape = PorRulesProfiles.Cok12;
        if (classesByRace is not { } b || b + shape.CreationRowSize * (shape.CreationLastRace + 1) > ds.Length)
            return null;
        try
        {
            return PorRulesTables.DecodeCreation(ds, b, Profile);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
