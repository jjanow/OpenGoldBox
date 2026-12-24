using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Gtsf;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Gtsf;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's program tables, texts and <c>ITEMS.1</c> (docs/re/gtsf-tables.md), against the program's bytes and Curse's.</summary>
public sealed class GtsfProgramTests
{
    private static readonly Lazy<GtsfProgram> Gateway = new(() => GtsfProgram.Open(GtsfData.Open())!);

    [GtsfFact]
    public void Another_program_is_refused()
    {
        var game = GtsfData.Open();
        var exe = File.ReadAllBytes(game.Find("GAME.EXE")!);
        var ovr = File.ReadAllBytes(game.Find("GAME.OVR")!);
        Assert.NotNull(GtsfProgram.From(exe, ovr));
        Assert.Null(GtsfProgram.From(exe, ovr[..^1]));
        ovr[0x42C8A + 2]++; // the THAC0 reader's address
        Assert.Null(GtsfProgram.From(exe, ovr));
    }

    [GtsfFact]
    public void Every_rules_file_rebuilds_the_program_bytes_and_feeds_the_fight_kit()
    {
        var ds = Gateway.Value.Program.Ds.ToArray();
        var set = GtsfProgramImport.Decode(Gateway.Value);
        Assert.Equal(PorRulesProfiles.Gtsf12.RequiredFiles.Order(), set.Present().Select(p => p.Path).Order());
        foreach (var (path, doc) in set.Present())
        {
            Assert.Equal("gtsf-1.2", doc.Profile);
            Assert.All(PorRulesTables.Encode(doc), kv => Assert.True(ds[kv.Key] == kv.Value, $"{path}: DS:{kv.Key:X4}"));
        }
        var kit = CotabFight.Kit(set, GtsfData.Open().ItemTypes()!, gtsf: true)!;
        Assert.Equal(ds.AsSpan(GtsfProgram.ClassLevels, 8).ToArray(), kit.CotabClassLevels);
        Assert.Equal(ds.AsSpan(GtsfProgram.MageSlotRows, CotabItemHandler.MageSlotRowsLength).ToArray(), kit.CotabMageSlotRows);
        Assert.NotNull(kit.CotabExperienceRows);
    }

    [GtsfFact]
    public void The_catalogue_reads_every_string()
    {
        var texts = Gateway.Value.Texts();
        Assert.All(GtsfTextCatalog.Overlay.Keys.Concat(GtsfTextCatalog.Image.Keys), k => Assert.True(texts.ContainsKey(k), k));
        Assert.All(texts, kv => Assert.True(kv.Value.Length > 0 && kv.Value.All(c => c is >= ' ' and <= '~'), kv.Key));
        Assert.Equal(100, Gateway.Value.SpellNameList().Count);
        Assert.Equal(Gateway.Value.Program.PascalString(0x18D + 41), texts[CotabTextCatalog.TempleKey + 0]);
        Assert.NotNull(Gateway.Value.PagePrompt());
        Assert.Equal(7, Gateway.Value.ViewTables().ExploreCommands!.Count);
    }

    [GtsfFact]
    public void The_tables_differ_from_Curses_only_where_the_notes_say()
    {
        if (!CotabData.Present)
            return;
        var curseGame = new CotabGameDirectory(CotabData.Dir!);
        var c = CotabProgram.Open(curseGame)!.Program.Ds.ToArray();
        var g = GoldBox.Characters.CotabProgram.FromGateway(Gateway.Value, GtsfData.Open().ItemTypes());
        var differ = GtsfProgram.CharacterTables.SelectMany(t => Enumerable.Range(t.Curse, t.Length)).Where(i => c[i] != g.At(i)).ToList();
        Assert.Equal([35, 42, 45, 45, 50, 50], differ.Where(i => i is >= 0x37DC and < 0x3E3A).Select(i => (i - 0x37DC) / 16).Order());
        // race limits row 0 (under Gateway's experience longints) and one starting age
        Assert.All(differ.Where(i => i >= 0x3E3A), i => Assert.True(i is >= 0x3F88 and < 0x3F98 or 0x40CE or 0x40D0 or 0x40D1, $"{i:X4}"));
        Assert.DoesNotContain(differ, i => i < 0x37DC);

        var curseView = curseGame.ViewTables()!;
        var view = Gateway.Value.ViewTables();
        Assert.Equal(curseView.SkyColours, view.SkyColours);
        Assert.Equivalent(curseView.Layout, view.Layout, strict: true);

        var old = curseGame.ItemTypes()!;
        var items = GtsfData.Open().ItemTypes()!;
        Assert.Equal([9, 28, 67, 73, 88, 89], Enumerable.Range(0, 128).Where(t => Enumerable.Range(0, 16).Any(k => old[t, k] != items[t, k])));
        Assert.Equal(items[67, 6], g.Item(67, 6));
    }

    [GtsfFact]
    public void The_import_writes_what_the_folder_gives()
    {
        var dir = TestTemp.Create("gtsf-program-");
        var report = GtsfImporter.Import(GtsfData.Dir!, dir);
        Assert.Equal(8, report.RulesTables);
        Assert.Equal(128, report.ItemTypes);
        Assert.DoesNotContain(report.Notes, n => n.Contains("does not rebuild", StringComparison.Ordinal));
        var game = GtsfData.Open();
        var module = GameModule.OpenContent(dir);
        var file = File.ReadAllBytes(game.Find(GtsfProgramImport.ItemsFile)!);
        var types = module.ItemTypesDocument()!;
        Assert.Equal(2 + 128 * 24, file.Length);
        Assert.Equal(file, PorModuleCodec.ItemsFile(types));
        Assert.Equal(game.ItemTypes()!.Raw.ToArray(), module.ItemTypes()!.Raw.ToArray());
        Assert.Equal(game.ItemClassBits(), module.ItemClassBits());
        var set = module.RulesTables()!;
        var ds = Gateway.Value.Program.Ds.ToArray();
        Assert.All(set.Present().SelectMany(p => PorRulesTables.Encode(p.Doc)), kv => Assert.Equal(ds[kv.Key], kv.Value));
        Assert.Equal(7, set.Experience!.Increments!.PerLevel.Length);
        Assert.Equal([6, 6, 8, 8, 7, 6, 8], set.LevelStats!.TrainingLimits!.Levels);
        Assert.Equal(game.ModuleTexts()!.Count, report.Texts);
        // what is left are the art files
        Assert.DoesNotContain(PorRoundTrip.Check(game, module).Mismatches, m => m.StartsWith("ITEMS", StringComparison.Ordinal));
    }
}
