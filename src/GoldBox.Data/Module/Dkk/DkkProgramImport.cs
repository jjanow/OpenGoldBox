using GoldBox.Data.Dkk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Dkk;

/// <summary>
/// The program part of DKoK's import (docs/re/dkk-program-tables.md), as <see cref="Cok.CokProgramImport"/>:
/// <c>text/en.json</c>, the decoded rules files under <c>dkk-1.10</c>, <c>rules/recalc.json</c> (the segment's cells the
/// record routines and the shop stock lists read that no other file owns). No <c>rules/randomItems.json</c>: the
/// program has no random item maker (treasure and shops use <c>ITEM0</c>'s templates).
/// </summary>
public static class DkkProgramImport
{
    public const string Profile = "dkk-1.10";

    /// <summary>Imports the program in <paramref name="game"/>; notes what is missing in the report.</summary>
    internal static void Write(DaxGameDirectory game, DaxImport im)
    {
        var report = im.Report;
        if (DkkProgram.Open(game) is not { } program)
        {
            report.Notes.Add("no START.EXE: text/en.json and rules/ not written");
            return;
        }
        im.Read.Add("START.EXE");
        if (program.Program.Overlay is not null)
            im.Read.Add("GAME.OVR");
        if (program.Offsets is null)
        {
            report.Notes.Add("GAME.OVR is not v1.10's: text/en.json and rules/ not written");
            return;
        }

        var texts = program.Texts();
        ModuleJson.Write(im.Out(TextDocument.RelativePath), new TextDocument
        {
            Strings = new Dictionary<string, string>(texts.OrderBy(kv => kv.Key, StringComparer.Ordinal)),
            SpellNames = program.SpellNames(),
            PagePrompt = program.Program.PagePrompt(),
        });
        report.Texts = texts.Count;

        var set = Decode(program);
        var ds = program.Program.Ds.ToArray();
        foreach (var (path, doc) in set.Present())
        {
            ModuleJson.Write(im.Out(path), (object)doc);
            if (PorRulesTables.Encode(doc).Any(kv => kv.Key >= ds.Length || ds[kv.Key] != kv.Value))
                report.Notes.Add($"{path}: does not rebuild the program's bytes");
        }
        ModuleJson.Write(im.Out(Sotsb.RecalcCellsDocument.RelativePath), DkkRecalcRules.Cells(set, ds));
        // The usability bits are the program's: labels for the item types, which the importer writes from ITEMS before this.
        if (File.Exists(im.Out(ItemTypesDocument.RelativePath)))
            ModuleJson.Write(im.Out(ItemTypesDocument.RelativePath),
                ModuleJson.Read<ItemTypesDocument>(im.Out(ItemTypesDocument.RelativePath)) with { ClassBits = DkkItemClassBits.Read(program) });
        else
            report.Notes.Add($"{ItemTypesDocument.RelativePath}: missing, so its class bits are not written (the fight kit needs them)");
        report.RulesTables = set.Present().Count();
        var missing = PorRulesProfiles.Dkk110.RequiredFiles.Except(set.Present().Select(p => p.Path)).ToList();
        if (missing.Count > 0)
            report.Notes.Add("rules tables not found in the program: " + string.Join(", ", missing));
    }

    /// <summary>The decoded rules files; empty when the program is not v1.10's.</summary>
    public static PorRulesSet Decode(DkkProgram program)
    {
        if (program.Offsets is not { } o)
            return new PorRulesSet();
        var ds = program.Program.Ds.ToArray();
        int stride = PorRulesProfiles.Dkk110.ExperienceStride;
        return new PorRulesSet
        {
            Spells = PorRulesTables.DecodeSpells(ds, o.Spells, Profile),
            Experience = PorRulesTables.DecodeExperience(ds, o.Experience, Profile),
            LevelStats = PorRulesTables.DecodeLevelStats(ds, o.Thac0, null, null, o.Saves, o.ThiefBase, o.ThiefRace, o.ThiefDex,
                Profile, classLevels: o.ClassLevels,
                slotGains: [.. DkkProgram.SlotGainRows.Select(r => (r, o.SlotGains + stride * r))]),
            AiSteps = PorRulesTables.DecodeAiSteps(ds, o.AiSteps, Profile),
            Creation = PorRulesTables.DecodeCreation(ds, o.ClassesByRace, Profile),
            TurnUndead = PorRulesTables.DecodeTurnUndead(ds, o.TurnUndead, Profile),
            CombatMap = PorRulesTables.DecodeCombatMap(ds, Profile),
        };
    }
}
