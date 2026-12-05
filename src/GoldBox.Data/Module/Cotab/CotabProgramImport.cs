using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Cotab;

/// <summary>
/// The program part of Curse's import (docs/module-format.md §16.1; docs/re/cotab-program-tables.md): <c>text/en.json</c>
/// (the catalogue's strings, spell names 1–100, the page prompt) and the decoded rules files Curse's program was
/// located for, under the <c>cotab-1.3</c> rules profile. No <c>rules/program.json</c>: the engine's raw-DS readers
/// use PoR's fixed offsets, so Curse's data segment is not handed to them.
/// </summary>
public static class CotabProgramImport
{
    /// <summary>Imports the program in <paramref name="game"/>; notes what is missing in the report.</summary>
    internal static void Run(CotabGameDirectory game, DaxImport im)
    {
        var report = im.Report;
        if (CotabProgram.Open(game) is not { } program)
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
            report.Notes.Add($"text/en.json: {CotabTextCatalog.Overlay.Count} of PoR's {PorTextCatalog.Overlay.Count + PorTextCatalog.Image.Count} " +
                             "text keys (PoR-only, other wording or not found: re/cotab-program-tables.md §1)");

        if (ViewTables(game) is { } view)
            ModuleJson.Write(im.Out(ViewTablesDocument.RelativePath), ViewTablesDocument.From(view));
        else
            report.Notes.Add("START.EXE: wall-piece table not found: no rules/view.json");

        if (program.OverlandPicture() is { } marker)
            ModuleJson.Write(im.Out(OverlandPictureDocument.RelativePath), marker);
        else
            report.Notes.Add("GAME.OVR: the overland marker's tables not found: no rules/overlandPicture.json");

        if (CotabWindowFrame.Read(program.Program) is { } frame)
            ModuleJson.Write(im.Out(WindowFrameDocument.RelativePath), frame);
        else
            report.Notes.Add("START.EXE: the window frame's tables not found: no rules/windowFrame.json");

        var set = Decode(program);
        var ds = program.Program.Ds.ToArray();
        foreach (var (path, doc) in set.Present())
        {
            ModuleJson.Write(im.Out(path), (object)doc);
            // Each file's fields must give the program's bytes back (as PoR's RULES round trip).
            if (PorRulesTables.Encode(doc).Any(kv => kv.Key >= ds.Length || ds[kv.Key] != kv.Value))
                report.Notes.Add($"{path}: does not rebuild the program's bytes");
        }
        report.RulesTables = set.Present().Count();
        var missing = PorRulesProfiles.Cotab13.RequiredFiles.Except(set.Present().Select(p => p.Path)).ToList();
        if (missing.Count > 0)
            report.Notes.Add("rules tables not found in the program: " + string.Join(", ", missing));
        report.Notes.Add("rules/ not located yet (re/cotab-program-tables.md §5): the spell-slot tables (levelStats.json has " +
                         "none), NPC portraits; no rules/program.json (the temple names travel as text keys, Curse has no effect name lists)");
    }

    /// <summary>
    /// The 3D view's tables in the folder's START.EXE (<see cref="PorStartExe"/>, found by structure), or null when the
    /// file or the table is missing.
    /// </summary>
    public static PorViewTables? ViewTables(CotabGameDirectory game)
    {
        if (game.Find("START.EXE") is not { } exe)
            return null;
        try
        {
            var bytes = File.ReadAllBytes(exe);
            var s = new PorStartExe(bytes);
            return new PorViewTables(s.Layout, SkyColours(bytes, s.LayoutOffset) ?? s.SkyColours, s.ExploreCommands);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// Curse's sky list DS:0A8A (the redraw <c>tpov_010d:00ba</c> indexes it by $4BFD / $4BFE), 80 bytes before the
    /// piece table DS:0ADA; PoR's list sits 102 bytes before its table (cotab-program-tables.md §4b). Null when out of
    /// range or not 16 EGA colours.
    /// </summary>
    public static byte[]? SkyColours(byte[] exe, int layoutOffset)
    {
        const int before = 0x0ADA - 0x0A8A;
        int at = layoutOffset - before;
        if (at < 0 || at + 16 > exe.Length)
            return null;
        var sky = exe.AsSpan(at, 16).ToArray();
        return sky.Any(c => c > 15) ? null : sky;
    }

    /// <summary>The decoded rules files of the tables found (each null when its table was not found).</summary>
    public static PorRulesSet Decode(CotabProgram program)
    {
        const string profile = "cotab-1.3";
        var ds = program.Program.Ds.ToArray();
        var o = program.Offsets;
        return new PorRulesSet
        {
            Spells = o.Spells is { } sp ? PorRulesTables.DecodeSpells(ds, sp, profile) : null,
            Experience = o.Experience is { } xp && o.ExperienceStride == PorRulesProfiles.Cotab13.ExperienceStride
                ? PorRulesTables.DecodeExperience(ds, xp, profile) : null,
            LevelStats = o.LevelTables is { } l
                ? PorRulesTables.DecodeLevelStats(ds, l.Thac0, null, null, l.Saves, l.ThiefBase, l.ThiefRace, l.ThiefDex, profile,
                    ds.Length >= GoldBox.Core.Game.CotabAbilities.ClassLevelsDs + GoldBox.Core.Game.CotabAbilities.ClassLevelsLength
                        ? GoldBox.Core.Game.CotabAbilities.ClassLevelsDs : null)
                : null,
            TurnUndead = o.TurnUndead is { } tu ? PorRulesTables.DecodeTurnUndead(ds, tu, profile) : null,
            AiSteps = o.AiSteps is { } ai ? PorRulesTables.DecodeAiSteps(ds, ai, profile) : null,
            RandomItems = o.RandomItems is { } ri ? PorRulesTables.DecodeRandomItems(ds, ri, profile) : null,
            CombatMap = CombatMapAt(ds, o.CombatMap) ? PorRulesTables.DecodeCombatMap(ds, profile) : null,
        };
    }

    /// <summary>
    /// The located combat map offsets are the ones the <c>cotab-1.3</c> profile names (the module's file is checked
    /// against them) and hold the tables (the direction table checks).
    /// </summary>
    private static bool CombatMapAt(byte[] ds, CombatMapOffsets? at)
    {
        if (at != PorRulesProfiles.Cotab13.CombatMap)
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
