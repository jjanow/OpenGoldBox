using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;
using GoldBox.Data.Cotab;
using GoldBox.Data.Dkk;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// DKoK v1.10's program tables (docs/re/dkk-program-tables.md): each named by the instruction that reads it, decoded under
/// <c>dkk-1.10</c>, encoded back to the program's bytes; the texts; and the fight kit from the folder and from the
/// decoded files. <c>GOLDBOX_DKK_DIR</c>; skipped without.
/// </summary>
public sealed class DkkProgramTests
{
    private static readonly Lazy<DkkProgram> Krynn = new(() => DkkProgram.Open(DkkData.Open())!);
    private static readonly Lazy<PorRulesSet> Rules = new(() => DkkProgramImport.Decode(Krynn.Value));

    [DkkFact]
    public void Every_table_is_named_by_its_reader()
    {
        Assert.Equal(new DkkProgramOffsets(0x6A80, 0x5825, 0x37EA, 0x7638, 0x7673, 0x71F2, 0x7F0F, 0x728A, 0x72A4, 0x72AB, 0x7343,
            0x734E, 0x7423, 0x05A5, 0x0312, DkkFightTables.CombatMap110, DkkShopStock.First, DkkShopStock.Count, DkkShopStock.Ids),
            Krynn.Value.Offsets);
        Assert.Equal(DkkFightTables.CombatMap110, PorRulesProfiles.Dkk110.CombatMap);
        Assert.Equal(PorRulesProfiles.Dkk110, PorRulesProfiles.ForRules(GoldBox.Data.Games.GameProfiles.Dkk.Rules));
    }

    [CokFact]
    public void Another_program_gives_nothing()
    {
        var p = DkkProgram.Open(CokData.Open())!;
        Assert.Null(p.Offsets);
        Assert.Empty(p.Texts());
        Assert.True(DkkProgramImport.Decode(p).IsEmpty);
    }

    [DkkFact]
    public void Every_document_rebuilds_the_program_bytes()
    {
        var ds = Krynn.Value.Program.Ds.ToArray();
        var present = Rules.Value.Present().ToList();
        Assert.Equal(PorRulesProfiles.Dkk110.RequiredFiles.Order(), present.Select(p => p.Path).Order());
        foreach (var (path, doc) in present)
        {
            var bytes = PorRulesTables.Encode(doc);
            Assert.NotEmpty(bytes);
            Assert.All(bytes, kv => Assert.True(ds[kv.Key] == kv.Value, $"{path} DS:{kv.Key:X4}"));
        }
    }

    [DkkFact]
    public void Experience_and_slots_hold_the_paladin_and_the_higher_levels()
    {
        var xp = Rules.Value.Experience!;
        Assert.Equal(11, xp.Classes.Count);
        // CoK's rows go on: the fighter's levels 2..4, and level 2 of the paladin row.
        Assert.Equal([2001, 4001, 8001], xp.Classes[2].Levels.Take(3));
        Assert.All(xp.Classes, c => Assert.Equal(17, c.Levels.Length));
        Assert.Equal(-1, xp.Classes[2].Levels[^1]);     // the cap is level 14 ...
        Assert.True(xp.Classes[9].Levels[^1] > 0);      // ... the thief's 18
        var gains = Rules.Value.LevelStats!.SlotGains!;
        Assert.Equal([0, 1, 3, 4, 5, 6, 7, 8, 10], gains.Select(g => g.Class));
        int First(int row) => gains.Single(g => g.Class == row).Levels.First(l => l.Gains.Any(v => v > 0)).Level;
        Assert.Equal((6, 8, 9), (First(4), First(6), First(10))); // Sword knight, ranger, paladin (tpov_00e5:0000's own tests)
        if (CokData.Dir is null)
            return;
        var cok = GoldBox.Data.Module.Cok.CokProgramImport.Decode(CokProgram.Open(CokData.Open())!).Experience!;
        for (int r = 0; r < 10; r++) // up to CoK's caps the rows are the same
            Assert.All(cok.Classes[r].Levels.Zip(xp.Classes[r].Levels).Where(p => p.First != -1), p => Assert.Equal(p.First, p.Second));
    }

    [DkkFact]
    public void Creation_lets_a_paladin_in_and_the_turning_rows_run_down()
    {
        var races = Rules.Value.Creation!.ClassesByRace.Races;
        Assert.Equal([0, 3, 6], races.Where(r => r.Classes.Contains(3)).Select(r => r.Race));
        var turn = Rules.Value.TurnUndead!.Rows;
        Assert.Equal([99, 10, 7, 4, 1, 1, 0, 0, -1, -1, -1], turn[0].Columns);
        Assert.Equal([99, 99, 99, 99, 99, 99, 99, 99, 20, 19, 13], turn[^1].Columns);
        // A higher level never turns worse.
        Assert.All(turn, r => Assert.Equal(r.Columns.OrderByDescending(v => v), r.Columns));
    }

    [DkkFact]
    public void Texts_and_names_read()
    {
        var texts = Krynn.Value.Texts();
        Assert.All(DkkTextCatalog.Overlay.Keys.Concat(DkkTextCatalog.Image.Keys), k => Assert.False(string.IsNullOrEmpty(texts.GetValueOrDefault(k)), k));
        Assert.Equal(125, Krynn.Value.ItemWords().Count);
        Assert.Equal(("Battle Axe", "Paladin", "Qualinesti Elf"), (texts[CotabTextCatalog.ItemWordKey + 1], texts["PartyMsg.Class3"], texts["PartyMsg.Race1"]));
        Assert.Equal(("1st Level", "8th Level"), (texts["Msg.SpellLevel1"], texts["Msg.SpellLevel8"]));
        Assert.Equal(["White", "Red", "Black"], Enumerable.Range(1, 3).Select(k => texts[CokTextCatalog.RobeKey + k]));
        Assert.Equal(["Paladine", "Shinare"], new[] { 1, 7 }.Select(k => texts[CokTextCatalog.DeityKey + k]));
        Assert.Equal(["Silver", "Steel"], new[] { "Msg.CoinCopper", "Msg.CoinPlatinum" }.Select(k => texts[k]));
        Assert.Equal("aim: ", texts["CombatMsg.AimPrompt"]); // the Aim line with Target is 40 cells only with this prompt
        // No key stands twice, so none silently hides another.
        Assert.Equal(125 + DkkTextCatalog.Overlay.Count + DkkTextCatalog.Image.Count, texts.Count);
        var names = Krynn.Value.SpellNames()!;
        Assert.Equal(114, names.Count);
        Assert.Equal(("Bless", "Power Word Blind"), (names[0], names[113]));
    }

    /// <summary>The keys are CoK's, matched by wording: the two programs say the same under each, but for the ones listed.</summary>
    [DkkFact]
    public void A_shared_key_says_what_champions_says()
    {
        if (CokData.Dir is null)
            return;
        static string Bare(string s) => new([.. s.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit)]);
        var cok = CokProgram.Open(CokData.Open())!.Texts();
        var differ = Krynn.Value.Texts().Where(kv => cok.TryGetValue(kv.Key, out var c) && Bare(c) != Bare(kv.Value))
            .Select(kv => kv.Key).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(string.Join(" ", Reworded.Order(StringComparer.Ordinal)), string.Join(" ", differ));
    }

    private static readonly string[] Reworded =
    [
        "CombatMsg.StatusPoisonDeath", "Item.Word124", "Item.Word125", "Item.Word75",
        "Item.Word76", "Item.Word96", "Msg.AlreadyScribing", "Msg.ClericSpells",
        "Msg.CokBonusSpells", "Msg.CokSpecialSpells", "Msg.DruidSpells", "Msg.HmenuButton",
        "Msg.MageSpells", "Msg.NothingNew", "Msg.ShopMoneyLeft", "Msg.TempleGoBack",
        "Msg.TempleMoneyLeft", "PartyMsg.AddRangers", "PartyMsg.Class17",
    ];

    /// <summary>The live import step itself (internal, called by DkkImporter), on an item types file as it stands before it.</summary>
    [DkkFact]
    public void The_import_step_writes_every_file_and_the_class_bits()
    {
        var game = DkkData.Open();
        string dir = TestTemp.Create("test-");
        var data = typeof(DkkProgramImport).Assembly;
        object im = data.GetType("GoldBox.Data.Module.Por.DaxImport")!.GetMethod("Begin")!.Invoke(null, [game, dir])!;
        ModuleJson.Write(Path.Combine(dir, ItemTypesDocument.RelativePath), PorModuleCodec.ItemTypes(File.ReadAllBytes(game.Find("ITEMS")!)));
        typeof(DkkProgramImport).GetMethod("Write", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .Invoke(null, [game, im]);
        var report = (PorImportReport)im.GetType().GetProperty("Report")!.GetValue(im)!;
        Assert.Empty(report.Notes);
        Assert.Equal((7, Krynn.Value.Texts().Count), (report.RulesTables, report.Texts));
        new ModuleManifest
        {
            FormatVersion = ModuleManifest.CurrentFormatVersion, Id = "dkk", Title = "test", Kind = "game", Game = "dkk",
            Rules = DkkProgramImport.Profile, Vm = GoldBox.Data.Games.GameProfiles.Dkk.Vm,
        }.Save(dir);
        SameAsFolder(GameModule.OpenContent(dir), game);
    }

    [DkkFact]
    public void Class_bits_and_shop_stock()
    {
        var bits = DkkItemClassBits.Read(Krynn.Value)!;
        Assert.Equal([0x02, 0x20, 0x08, 0x40, 0x80, 0x01, 0x04, 0x10], bits.Classes.Select(c => c.Bit));
        Assert.Empty(bits.Unowned);
        var game = DkkData.Open();
        var templates = game.ItemTemplates()!;
        var lists = Enumerable.Range(1, DkkShopStock.Lists).Select(n => DkkShopStock.Of(game, n)).ToList();
        Assert.Equal([15, 7, 6, 2, 3, 3, 3, 30], lists.Select(l => l.Length));
        Assert.All(lists.SelectMany(l => l), id => Assert.True((id + 1) * 17 <= templates.Length));
        Assert.Equal(lists[0], DkkShopStock.Of(game, 9)); // tpov_002f:2931: outside 1..8 is list 1
    }

    [DkkFact]
    public void The_folder_gives_the_dkk_kit()
    {
        var game = DkkData.Open();
        var items = BaseItemTable.FromItemsFile(File.ReadAllBytes(game.Find("ITEMS")!));
        var kit = PorFight.Kit(game)!; // the host's own way in
        Assert.True(kit.Dkk && kit.Cok && !kit.Pod && !kit.Sotsb);
        Assert.Equal((FightProgram.Cotab, 114), (kit.Program, kit.Spells!.Size));
        Assert.Null(kit.CokTurnUndead); // CoK's stride would misread it
        Assert.Equal(-1, (sbyte)kit.DkkTurnUndead![11 * 1 + 10]);
        Assert.Equal(70 * 4, kit.Tables!.Terrain.Length);

        // The decoded files alone give the same tables (row 0 of the AI steps is nobody's).
        var files = DkkFight.Kit(Rules.Value, items, null)!;
        Assert.Equal(kit.AiSteps!.Skip(5), files.AiSteps!.Skip(5));
        Assert.Equal(kit.DkkTurnUndead.Skip(11), files.DkkTurnUndead!.Skip(11));
        Assert.Equal(kit.CotabClassLevels, files.CotabClassLevels);
        Assert.Equal(kit.Tables.Terrain, files.Tables!.Terrain);
        Assert.Equal(kit.Tables.IconDeltaBytes, files.Tables.IconDeltaBytes);
        Assert.Equal(kit.Tables.RowBand, files.Tables.RowBand);
        Assert.Equal(kit.Tables.FeatureSteps, files.Tables.FeatureSteps);
        Assert.Equal(kit.Tables.WildClass, files.Tables.WildClass);
    }

    [DkkFact]
    public void Rules_files_and_recalc_cells_rebuild_the_segment_windows()
    {
        var ds = Krynn.Value.Program.Ds.ToArray();
        var cells = DkkRecalcRules.Cells(Rules.Value, ds);
        var seg = DkkFight.DataSegment(Rules.Value);
        cells.WriteTo(seg);
        for (int k = 0; k < DkkRecalcRules.ClassCount; k++) // records/itemTypes.json's
            seg[DkkRecalcRules.ClassItemBits + k] = ds[DkkRecalcRules.ClassItemBits + k];
        foreach (var (start, end) in DkkRecalcRules.Windows)
            for (int i = start; i < Math.Min(end, ds.Length); i++)
                Assert.True(ds[i] == seg[i], $"DS:{i:X4}");
    }

    /// <summary>The module's kit and stock lists are the folder's.</summary>
    private static void SameAsFolder(GameModule module, GoldBox.Data.Games.DkkGameDirectory game)
    {
        var kit = PorFight.Kit(module)!;
        var folder = PorFight.Kit(game)!;
        Assert.True(kit.Dkk);
        Assert.Equal(folder.DkkTurnUndead!.Skip(11), kit.DkkTurnUndead!.Skip(11));
        Assert.Equal(folder.DkkExperienceRows, kit.DkkExperienceRows);
        Assert.Equal(folder.Tables!.Terrain, kit.Tables!.Terrain);
        for (int n = 1; n <= DkkShopStock.Lists; n++)
            Assert.Equal(DkkShopStock.Of(game, n), DkkShopStock.Of(module, n));
    }
}
