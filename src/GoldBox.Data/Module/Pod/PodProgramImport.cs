using GoldBox.Data.Dax;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Pod;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Pod;

/// <summary>What <see cref="PodProgramImport.Import"/> read and wrote.</summary>
public sealed record PodProgramImportResult
{
    /// <summary>The player's files read (GAME.EXE, GAME.OVR, MUSIC.DAX, ZOUNDS.DAX).</summary>
    public List<string> Read { get; } = [];
    /// <summary>Module paths written, relative to the module folder.</summary>
    public List<string> Written { get; } = [];
    /// <summary>Text keys in <c>text/en.json</c> (catalogue keys and item words).</summary>
    public int Texts { get; set; }
    /// <summary>Rules files written.</summary>
    public int RulesTables { get; set; }
    /// <summary>What is missing or unread, for the import report.</summary>
    public List<string> Notes { get; } = [];
}

/// <summary>
/// The program part of PoD's import (docs/re/pod-program-tables.md, docs/re/sound.md section 11): <c>text/en.json</c>
/// (the catalogue's strings, the item name words, spell names 1–126), the decoded rules files under the <c>pod-1.10</c>
/// rules profile (spells, experience, level stats, race / class list, AI steps, combat map) and the sound data (<see cref="PodSound"/>). The
/// records importer calls <see cref="Import"/> with the player's folder and the module folder.
/// </summary>
public static class PodProgramImport
{
    public const string Profile = "pod-1.10";

    /// <summary>Imports the program and sound data in <paramref name="gameDir"/> into <paramref name="moduleDir"/>.</summary>
    public static PodProgramImportResult Import(string gameDir, string moduleDir)
    {
        var result = new PodProgramImportResult();
        string Out(string rel)
        {
            result.Written.Add(rel);
            var path = Path.Combine(moduleDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            return path;
        }

        if (PodProgram.Open(gameDir) is not { } program)
        {
            result.Notes.Add("no GAME.EXE: text/en.json and rules/ not written");
        }
        else
        {
            result.Read.Add("GAME.EXE");
            if (program.Program.Overlay is not null)
                result.Read.Add("GAME.OVR");
            if (program.Program.DataSegment != PodProgram.DataSegmentImage)
                result.Notes.Add($"GAME.EXE: data segment at image 0x{program.Program.DataSegment:X}, not v1.10's 0x{PodProgram.DataSegmentImage:X}");
            var texts = program.Texts();
            ModuleJson.Write(Out(TextDocument.RelativePath), new TextDocument
            {
                Strings = new Dictionary<string, string>(texts.OrderBy(kv => kv.Key, StringComparer.Ordinal)),
                SpellNames = program.SpellNames(),
                PagePrompt = program.Program.PagePrompt(),
            });
            result.Texts = texts.Count;
            if (texts.Count == 0)
                result.Notes.Add("GAME.OVR is not the v1.10 overlay: no program texts");

            var set = Decode(program);
            var ds = program.Program.Ds.ToArray();
            foreach (var (path, doc) in set.Present())
            {
                ModuleJson.Write(Out(path), (object)doc);
                if (PorRulesTables.Encode(doc).Any(kv => kv.Key >= ds.Length || ds[kv.Key] != kv.Value))
                    result.Notes.Add($"{path}: does not rebuild the program's bytes");
            }
            result.RulesTables = set.Present().Count();
            // rules/recalc.json: the recalculations' cells no rules file owns (PoD tpov_00e2:186e, tpov_00ec:0ebf,
            // tpov_0102:02f5 from a module: PodRecalcRules)
            ModuleJson.Write(Out(Sotsb.RecalcCellsDocument.RelativePath), PodRecalcRules.Cells(set, ds));
            PodViewImport.Write(program, Out, result.Notes); // rules/view.json (lane B, s176: docs/re/pod-view3d.md)
            var missing = PorRulesProfiles.Pod110.RequiredFiles.Except(set.Present().Select(p => p.Path)).ToList();
            if (missing.Count > 0)
                result.Notes.Add("rules tables not found in the program: " + string.Join(", ", missing));
            if (set.TurnUndead is null)
                result.Notes.Add("rules/turnUndead.json: the turn-undead table's reader tpov_00a1:11ef not found");
            result.Notes.Add("no table in PoD's program: random items are code (tpov_0055:1abe, PodTreasureMaker), the temple lists spell names (re/pod-program-tables.md section 6)");
        }

        PodSound.Import(gameDir, moduleDir, result, Out);
        PodVaceImport.Import(gameDir, result, Out); // the intro and the ending (docs/re/pod-vace.md)
        return result;
    }

    private static readonly SourceRef GameExe = new() { Container = "GAME.EXE" };

    /// <summary>The decoded rules files of the tables found (each null when its table was not found or does not have
    /// the <c>pod-1.10</c> shape).</summary>
    public static PorRulesSet Decode(PodProgram program)
    {
        var shape = PorRulesProfiles.Pod110;
        var ds = program.Program.Ds.ToArray();
        var o = program.Offsets;
        return new PorRulesSet
        {
            Spells = o.Spells is { } sp && o.SpellCount == shape.SpellCount && sp + 16 * (shape.SpellCount + 1) <= ds.Length
                ? PorRulesTables.DecodeSpells(ds, sp, Profile) with { Source = GameExe } : null,
            Experience = o.Experience is { } xp && o.ExperienceStride == shape.ExperienceStride
                         && xp + shape.ExperienceStride * shape.Classes <= ds.Length && o.ExperienceIncrements is { } inc
                         && inc + 4 * shape.Classes <= ds.Length
                ? PorRulesTables.DecodeExperience(ds, xp, Profile) with
                {
                    Source = GameExe,
                    Increments = new ExperienceIncrements
                    {
                        DsOffset = inc,
                        PerLevel = [.. Enumerable.Range(0, shape.Classes)
                            .Select(c => System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(ds.AsSpan(inc + 4 * c)))],
                    },
                }
                : null,
            LevelStats = o.LevelTables is { } l && SlotTablesFit(l, ds.Length)
                ? PorRulesTables.DecodeLevelStats(ds, l.Thac0, null, null, l.Saves, l.ThiefBase, l.ThiefRace, l.ThiefDex, Profile,
                    slotGains: l.SlotTables) with { Source = GameExe }
                : null,
            Creation = Creation(ds, o.ClassesByRace),
            AiSteps = o.AiSteps is { } ai && ai + 5 * 7 <= ds.Length
                ? PorRulesTables.DecodeAiSteps(ds, ai, Profile) with { Source = GameExe } : null,
            CombatMap = CombatMapAt(ds, o.CombatMap) ? PorRulesTables.DecodeCombatMap(ds, Profile) with { Source = GameExe } : null,
            // DS:09FB, rows 1..13 × levels 0..10 (PoD tpov_00a1:11ef in the turning :10d8)
            TurnUndead = o.TurnUndead is { } tu
                         && tu + shape.TurnUndeadStride * shape.TurnUndeadLastRow + shape.TurnUndeadFirstColumn + shape.TurnUndeadColumns <= ds.Length
                ? PorRulesTables.DecodeTurnUndead(ds, tu, Profile) with { Source = GameExe } : null,
        };
    }

    /// <summary>The located combat map offsets are the ones the <c>pod-1.10</c> profile names and hold the tables (the
    /// direction table checks).</summary>
    private static bool CombatMapAt(byte[] ds, CombatMapOffsets? at)
    {
        if (at != PorRulesProfiles.Pod110.CombatMap)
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

    /// <summary>Level 29's row of every slot table lies in the data segment.</summary>
    private static bool SlotTablesFit(PodLevelTables l, int dsLength)
    {
        var shape = PorRulesProfiles.Pod110;
        return l.SlotTables.All(t => t.DsOffset + shape.SlotGainSpellLevels * (shape.SlotGainLastLevel + 1) + 1 <= dsLength)
            && l.Saves + shape.SaveStride * shape.Classes + 5 <= dsLength
            && l.Thac0 + shape.Thac0Levels * shape.Classes <= dsLength;
    }

    private static CreationDocument? Creation(byte[] ds, int? classesByRace)
    {
        var shape = PorRulesProfiles.Pod110;
        if (classesByRace is not { } b || b + CreationDocument.RowSize * (shape.CreationLastRace + 1) > ds.Length)
            return null;
        try
        {
            return PorRulesTables.DecodeCreation(ds, b, Profile) with { Source = GameExe };
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
