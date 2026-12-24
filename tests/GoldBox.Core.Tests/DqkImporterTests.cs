using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Por;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>The Dark Queen's detection and <c>goldbox-import dqk</c>'s content part (PLAN step 6 G4).</summary>
public sealed class DqkImporterTests : IDisposable
{
    private readonly string _out = Directory.CreateTempSubdirectory("goldbox-dqk-").FullName;

    public void Dispose() => Directory.Delete(_out, true);

    [DqkFact]
    public void The_folder_is_detected_and_other_importers_refuse_it()
    {
        var d = GameDetector.Detect(DqkData.Dir!);
        Assert.Equal((GameProfiles.Dqk, "1.1"), (d.Game, d.Release));
        Assert.Throws<WrongGameFolderException>(() => GameDetector.Require(DqkData.Dir!, GameProfiles.Pod));
        Assert.True(GameProfiles.Dqk.Importable); // offered since s239
    }

    [DqkFact]
    public void The_module_holds_every_script_map_monster_and_item_unchanged()
    {
        var report = DqkImporter.Import(DqkData.Dir!, _out);
        Assert.Empty(report.Warnings);
        Assert.Equal((47, 20, 98, 128), (report.Scripts, report.Maps, report.Monsters, report.ItemTypes));
        var module = GameModule.OpenContent(_out);
        Assert.Equal(GameProfiles.Dqk, module.Game);
        var check = DqkImporter.Check(DqkData.Open(), module);
        Assert.Empty(check.Mismatches);
        Assert.Equal(167, check.Total);
        // The engine gets the folder's maps: same size, walls and barriers.
        var files = DqkData.Open();
        foreach (int id in files.MapIds)
        {
            var (a, b) = (module.LoadMap(1, id)!, files.Map(id)!.ToAreaMap());
            Assert.Equal((b.Width, b.Height, true), (a.Width, a.Height, a.OneBitBarriers));
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                    Assert.Equal(b.Event(x, y), a.Event(x, y));
        }
        var names = ModuleJson.Read<SpecialItemsDocument>(Path.Combine(_out, "rules", "specialItems.json"));
        Assert.Equal((0x6F, 40, 10), (names.FirstCell, names.Names.Length, names.Names.Count(n => n.StartsWith("Item ", StringComparison.Ordinal))));
        Assert.Equal(GameProfiles.Dqk, GameModule.Open(_out).Game); // the host plays it
    }

    /// <summary>A library cut short stops the import, and the message names the file.</summary>
    [DqkFact]
    public void A_cut_library_is_named()
    {
        var game = Path.Combine(_out, "game");
        foreach (var dir in DqkFiles.Folders(DqkData.Dir!))
        {
            var to = Directory.CreateDirectory(Path.Combine(game, Path.GetRelativePath(DqkData.Dir!, dir))).FullName;
            foreach (var f in Directory.GetFiles(dir))
                File.WriteAllBytes(Path.Combine(to, Path.GetFileName(f)), File.ReadAllBytes(f));
        }
        var monsters = DqkFiles.Find(game, "MONCHA.GLB")!;
        File.WriteAllBytes(monsters, File.ReadAllBytes(monsters)[..5000]);
        var e = Assert.Throws<InvalidDataException>(() => DqkImporter.Import(game, Path.Combine(_out, "module")));
        Assert.StartsWith("MONCHA.GLB is damaged or cut short", e.Message);
    }

    /// <summary>The Sahuagin Lord's short record (docs/re/original-bugs.md) is repaired on its way in, every other one stays as it is.</summary>
    [DqkFact]
    public void The_sahuagin_lord_has_his_hit_points_and_his_arms()
    {
        var files = DqkData.Open();
        var library = files.Library("MONCHA.GLB")!;
        byte[] AsShipped(int id) => HlibFile.Unpack(library.Entry(id)!);
        Assert.Equal([DqkFiles.ShortMonster], files.MonsterIds.Where(id => !AsShipped(id).AsSpan().SequenceEqual(files.MonsterBlock(id))));

        byte[] shipped = AsShipped(DqkFiles.ShortMonster), mended = files.MonsterBlock(DqkFiles.ShortMonster)!;
        Assert.Equal((434, 450), (shipped.Length, mended.Length));
        Assert.Empty(DqkRecord.MonsterFromFile(shipped)!.Items);
        Assert.Equal(mended, DqkFiles.MendMonster(DqkFiles.ShortMonster, mended)); // a complete record, as the German release has, stays

        var report = DqkImporter.Import(DqkData.Dir!, _out);
        Assert.DoesNotContain(report.Notes, n => n.Contains("bytes past its counted", StringComparison.Ordinal));
        Assert.Equal(2, GameModule.OpenContent(_out).Monster(1, DqkFiles.ShortMonster)!.Items.Count);
        var lord = files.Monster(DqkFiles.ShortMonster)!;
        Assert.Equal((48, 48), (lord.Hp, lord.HpMax));
        Assert.Equal([(0x15, 1), (0x25, 1)], lord.Items.Select(i => ((int)i[PodRecord.ItemType], (int)i[0x34]))); // trident and shield, both readied
    }

    /// <summary>A map of any size goes through the document and back (no game files).</summary>
    [Fact]
    public void A_map_of_its_own_size_rebuilds()
    {
        const int w = 13, h = 5;
        var block = new byte[8 + 4 * w * h];
        new Random(6).NextBytes(block);
        var doc = PorModuleCodec.MapFromPlanes(block, 8, w, h, 1, new SourceRef { Container = "GEO.GLB", Block = 2 });
        Assert.Equal((w, h), (doc.Width, doc.Height));
        Assert.Equal(block, PorModuleCodec.GeoBlock(doc));
        Assert.Throws<FormatException>(() => PorModuleCodec.MapFromPlanes(block, 8, w + 1, h, 1, new SourceRef { Container = "GEO.GLB", Block = 2 }));
    }

    /// <summary>INV's names are found by their shape: forty far pointers, the strings right behind them.</summary>
    [Fact]
    public void Special_item_names_are_found_by_shape()
    {
        var names = Enumerable.Range(0, DqkSpecialItems.Count).Select(i => $"Thing {i}").ToList();
        var table = new List<byte>();
        int offset = 0x1234;
        foreach (var n in names)
        {
            table.AddRange([(byte)offset, (byte)(offset >> 8), 0x2E, 0x32]);
            offset += n.Length + 1;
        }
        foreach (var n in names)
            table.AddRange([.. System.Text.Encoding.ASCII.GetBytes(n), 0]);
        Assert.Equal(names, DqkSpecialItems.Read([.. new byte[33], .. table, 0]));
        table[4]++; // one pointer off
        Assert.Null(DqkSpecialItems.Read([.. new byte[33], .. table, 0]));
    }
}
