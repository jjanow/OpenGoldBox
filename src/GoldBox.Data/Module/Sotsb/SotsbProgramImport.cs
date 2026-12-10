using GoldBox.Data.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;
using GoldBox.Data.Sotsb;

namespace GoldBox.Data.Module.Sotsb;

/// <summary>
/// The program part of SotSB's import (docs/re/sotsb-program-tables.md), as Curse's <c>CotabProgramImport</c>:
/// <c>text/en.json</c> (the catalogue's strings, the item name words, spell names 1–117, the page prompt) and the decoded
/// rules files located so far, under the <c>sotsb-1.3</c> rules profile. No <c>rules/program.json</c>.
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

        var set = Decode(program);
        var ds = program.Program.Ds.ToArray();
        foreach (var (path, doc) in set.Present())
        {
            ModuleJson.Write(im.Out(path), (object)doc);
            if (PorRulesTables.Encode(doc).Any(kv => kv.Key >= ds.Length || ds[kv.Key] != kv.Value))
                report.Notes.Add($"{path}: does not rebuild the program's bytes");
        }
        report.RulesTables = set.Present().Count();
        var missing = PorRulesProfiles.Sotsb13.RequiredFiles.Except(set.Present().Select(p => p.Path)).ToList();
        if (missing.Count > 0)
            report.Notes.Add("rules tables not found in the program: " + string.Join(", ", missing));
        if (!texts.Keys.Any(k => k.StartsWith(SotsbTextCatalog.ItemWordKey, StringComparison.Ordinal)))
            report.Notes.Add("text/en.json: the item name words were not found (items show no names)");
        report.Notes.Add("not written yet (re/sotsb-program-tables.md §5): rules/turnUndead.json, rules/aiSteps.json, " +
                         "rules/combatMap.json, rules/creation.json (races in SotSB's order), the spell-slot gains, the view");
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
                ? PorRulesTables.DecodeLevelStats(ds, l.Thac0, null, null, l.Saves, l.ThiefBase, l.ThiefRace, l.ThiefDex, profile)
                : null,
            RandomItems = o.RandomItems is { } ri ? PorRulesTables.DecodeRandomItems(ds, ri, profile) : null,
        };
    }
}
