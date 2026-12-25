using System.Buffers.Binary;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Gtsf;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Data.Module.Gtsf;

/// <summary>
/// The program part of Gateway's import (docs/re/gtsf-tables.md), as Curse's (<see cref="CotabProgramImport"/>):
/// <c>text/en.json</c>, the rules files under <c>gtsf-1.2</c>, the view tables and the item types of <c>ITEMS.1</c>.
/// </summary>
public static class GtsfProgramImport
{
    private const string Profile = "gtsf-1.2";
    public const string ItemsFile = "ITEMS.1";
    private static readonly SourceRef Exe = new() { Container = "GAME.EXE" };

    /// <summary>Imports the program in <paramref name="game"/>; notes what is missing in the report.</summary>
    internal static void Run(GtsfGameDirectory game, DaxImport im)
    {
        var report = im.Report;
        var program = GtsfProgram.Open(game);
        if (program is null)
            report.Notes.Add("GAME.EXE and GAME.OVR are missing or neither v1.2 nor v1.00: text/en.json and rules/ not written");
        else
        {
            im.Read.Add("GAME.EXE");
            im.Read.Add("GAME.OVR");
            var texts = program.Texts();
            ModuleJson.Write(im.Out(TextDocument.RelativePath), new TextDocument
            {
                Strings = new Dictionary<string, string>(texts.OrderBy(kv => kv.Key, StringComparer.Ordinal)),
                SpellNames = program.SpellNameList(),
                PagePrompt = program.PagePrompt(),
            });
            report.Texts = texts.Count;
            ModuleJson.Write(im.Out(ViewTablesDocument.RelativePath), ViewTablesDocument.From(program.ViewTables()));
            report.Notes.Add("the overland marker's tables were not found in the program: no rules/overlandPicture.json");

            var set = Decode(program);
            var ds = program.Program.Ds.ToArray();
            foreach (var (path, doc) in set.Present())
            {
                ModuleJson.Write(im.Out(path), (object)doc);
                if (PorRulesTables.Encode(doc).Any(kv => kv.Key >= ds.Length || ds[kv.Key] != kv.Value))
                    report.Notes.Add($"{path}: does not rebuild the program's bytes");
            }
            report.RulesTables = set.Present().Count();
            ModuleJson.Write(im.Out(Sotsb.StartMenuCellsDocument.RelativePath), GtsfStartMenu.From(ds));
        }

        if (game.Find(ItemsFile) is not { } items)
        {
            report.Notes.Add($"no {ItemsFile}: records/itemTypes.json not written");
            return;
        }
        im.Read.Add(ItemsFile);
        var types = PorModuleCodec.ItemTypes(File.ReadAllBytes(items), entrySize: GtsfProgram.ItemTypeSize) with
        {
            ClassBits = program is null ? null : ClassBits(program),
            Source = new SourceRef { Container = ItemsFile },
        };
        ModuleJson.Write(im.Out(ItemTypesDocument.RelativePath), types);
        report.ItemTypes = types.Types.Count;
    }

    /// <summary>The decoded rules files of <paramref name="program"/>, in Curse's shapes.</summary>
    public static PorRulesSet Decode(GtsfProgram program)
    {
        var ds = program.Program.Ds.ToArray();
        var shape = PorRulesProfiles.Gtsf12;
        PorCombatTables.Load(ds, null, shape.CombatMap); // checks the direction table
        return new PorRulesSet
        {
            Spells = PorRulesTables.DecodeSpells(ds, GtsfProgram.Spells, Profile) with { Source = Exe },
            Experience = PorRulesTables.DecodeExperience(ds, GtsfProgram.Experience, Profile) with
            {
                Increments = new ExperienceIncrements
                {
                    DsOffset = GtsfProgram.ExperienceIncrements,
                    PerLevel = [.. Enumerable.Range(0, shape.IncrementRows)
                        .Select(c => BinaryPrimitives.ReadInt32LittleEndian(ds.AsSpan(GtsfProgram.ExperienceIncrements + 4 * c)))],
                },
                Source = Exe,
            },
            LevelStats = PorRulesTables.DecodeLevelStats(ds, GtsfProgram.Thac0, null, null, GtsfProgram.Saves, GtsfProgram.ThiefBase,
                GtsfProgram.ThiefRace, GtsfProgram.ThiefDex, Profile, shape.ClassLevelsDs,
                [.. CotabProgramImport.SlotGainClasses.Select(c => (c, GtsfProgram.SlotGain + shape.ExperienceStride * c))],
                (shape.MageSlotRowsDs, CotabItemHandler.MageSlotRowsLength)) with
            {
                TrainingLimits = new ClassLevelTable
                {
                    DsOffset = GtsfProgram.TrainingLimits,
                    Levels = [.. ds.AsSpan(GtsfProgram.TrainingLimits, GtsfProgram.IncrementRows).ToArray().Select(b => (int)b)],
                },
                Source = Exe,
            },
            TurnUndead = PorRulesTables.DecodeTurnUndead(ds, GtsfProgram.TurnUndead, Profile) with { Source = Exe },
            AiSteps = PorRulesTables.DecodeAiSteps(ds, GtsfProgram.AiSteps, Profile) with { Source = Exe },
            RandomItems = PorRulesTables.DecodeRandomItems(ds, GtsfProgram.RandomItems, Profile) with { Source = Exe },
            CombatMap = PorRulesTables.DecodeCombatMap(ds, Profile) with { Source = Exe },
            Creation = PorRulesTables.DecodeCreation(ds, GtsfProgram.ClassesByRace, Profile) with { Source = Exe },
        };
    }

    /// <summary>The labels of the item types' usability mask (byte 13): DS:4A24 by class 0..7, the names DS:17C4.</summary>
    public static ItemClassBitsDocument ClassBits(GtsfProgram program)
    {
        var classes = Enumerable.Range(0, 8).Select(c => new ItemClassBitDocument
        {
            Class = c, Bit = program.Program.Ds[GtsfProgram.ClassBits + c],
            Name = program.Program.PascalString(GtsfProgram.ClassNames + 27 * c, 26),
        }).ToList();
        int owned = classes.Aggregate(0, (sum, c) => sum | c.Bit);
        return new ItemClassBitsDocument
        {
            Classes = classes,
            Unowned = [.. Enumerable.Range(0, 8).Select(b => 1 << b).Where(b => (owned & b) == 0)],
            Source = new ItemClassBitsSource { Container = "GAME.EXE", Bits = GtsfProgram.ClassBits, Names = GtsfProgram.ClassNames },
        };
    }
}
