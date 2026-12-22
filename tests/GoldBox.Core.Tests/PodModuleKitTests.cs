using GoldBox.Core.Explore;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// A PoD fight kit built from an imported module (no game folder) carries what the folder's kit does: the turn-undead
/// table DS:09FB (<c>rules/turnUndead.json</c>, read by PoD <c>tpov_00a1:11ef</c> in the turning <c>:10d8</c>) and the
/// stat recalculation <c>tpov_00ec:0ebf</c> / class recalculation <c>tpov_0102:02f5</c> on the segment the module's
/// files rebuild (<c>rules/recalc.json</c>, <see cref="PodRecalcRules"/>), not PoR's.
/// </summary>
public sealed class PodModuleKitTests
{
    /// <summary>The cells the turning reads: row 1..13 × 11 + level 0..10 (row 0 is never read: the target's row is above 0).</summary>
    private static readonly int[] TurnReach = [.. Enumerable.Range(1, 13).SelectMany(r => Enumerable.Range(r * 11, 11))];

    private static FightKit FolderKit() =>
        PodFight.Kit(PodProgram.Open(PodData.Dir!)!, new PodGameDirectory(PodData.Dir!).ItemTypes()!)!;

    private static GameModule ModuleContent() => (GameModule)GameModule.OpenContent(PodGameTests.Module());

    [PodFact]
    public void The_turn_undead_table_is_located_by_its_reader_and_decodes_13_rows_of_11_levels()
    {
        var p = PodProgram.Open(PodData.Dir!)!;
        Assert.Equal(PodTurnUndead.TableOffset, p.Offsets.TurnUndead);
        var doc = PodProgramImport.Decode(p).TurnUndead;
        Assert.NotNull(doc);
        Assert.Equal(13, doc.Rows.Count);
        Assert.All(doc.Rows, r => Assert.Equal(11, r.Columns.Length));
        // the file stands for exactly the turning's cells, with the program's bytes
        var cells = PorRulesTables.Encode(doc);
        Assert.Equal(TurnReach.Select(i => PodTurnUndead.TableOffset + i), cells.Keys);
        Assert.All(cells, kv => Assert.Equal(p.Program.Ds[kv.Key], kv.Value));
    }

    [PodFact]
    public void The_module_writes_turnUndead_json_and_its_kit_has_the_folders_turn_table()
    {
        Assert.NotNull(ModuleContent().Modules.File(TurnUndeadDocument.RelativePath));
        var folder = FolderKit().PodTurnTable!;
        var module = PodFight.Kit(ModuleContent())!.PodTurnTable;
        Assert.NotNull(module);
        Assert.Equal(TurnReach.Select(i => folder[i]), TurnReach.Select(i => module[i]));
    }

    [PodFact]
    public void A_module_kit_without_turnUndead_json_has_no_turn_table()
    {
        var rules = PorRulesTables.Read(ModuleContent().Modules) with { TurnUndead = null };
        Assert.Null(PodFight.Kit(rules, ModuleContent().ItemTypes()!)!.PodTurnTable);
    }

    [PodFact]
    public void The_module_kit_recalculates_the_shipped_party_as_the_folders_kit()
    {
        var folder = FolderKit().PodRecalc!;
        // the kit the game builds from the module (PodGame.Kit), not only the overload
        var game = PodGameTests.ShippedA(new PodGameTests.QueuePlayer());
        var kit = game.Kit;
        Assert.NotNull(kit);
        var module = kit.PodRecalc;
        Assert.NotNull(module);
        Assert.Equal(TurnReach.Select(i => FolderKit().PodTurnTable![i]), TurnReach.Select(i => kit.PodTurnTable![i]));
        // PoD's ITEMS has no header: the module's and the folder's kits read the file whole (2048 bytes)
        var itemsFile = File.ReadAllBytes(Directory.EnumerateFiles(PodData.Dir!)
            .First(f => Path.GetFileName(f).Equals("ITEMS", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(itemsFile, kit.Items.Raw.ToArray());
        Assert.Equal(itemsFile, FolderKit().Items.Raw.ToArray());
        var members = game.Memory.Party!.Members;
        Assert.NotEmpty(members);
        foreach (var c in members)
            foreach (sbyte mod in new sbyte[] { 0, 2, -3 })
            {
                byte[] a = (byte[])c.Record.Clone(), b = (byte[])c.Record.Clone();
                List<byte[]> ia = [.. c.Items.Select(x => (byte[])x.Clone())], ib = [.. c.Items.Select(x => (byte[])x.Clone())];
                List<byte[]> ea = [.. c.Effects.Select(x => (byte[])x.Clone())], eb = [.. c.Effects.Select(x => (byte[])x.Clone())];
                folder.Stat(a, ia, ea, mod);
                module.Stat(b, ib, eb, mod);
                Assert.Equal(a, b);
                folder.Class(a, ia);
                module.Class(b, ib);
                Assert.Equal(a, b);
            }
    }

    [PodFact]
    public void The_rules_only_kit_still_has_no_recalculation()
    {
        // the rules files alone hold neither the cells nor the class bits: the recalculation needs the content's segment
        var p = PodProgram.Open(PodData.Dir!)!;
        Assert.Null(PodFight.Kit(PodProgramImport.Decode(p), new PodGameDirectory(PodData.Dir!).ItemTypes()!)!.PodRecalc);
    }

    /// <summary>The computer's area aim <c>tpov_00a1:4334</c> gets the program's shapes DS:0A92 and the global byte 0x21 in a
    /// fight of the folder's kit and of the module's: before s232 neither was set, and every area counted as one column.</summary>
    [PodFact]
    public void The_area_aim_has_the_program_shapes_and_global_byte_21()
    {
        var ds = PodProgram.Open(PodData.Dir!)!.Program.Ds;
        var shapes = ds.Slice(PodAim.AreaShapeDs, PodAim.AreaShapeLength).ToArray();
        int Half(int row, int r) => (sbyte)shapes[PodAim.AreaShapeCentre + 3 * row + r];
        Assert.Equal([1, 2, 3, 3, 3, 2, 1], Enumerable.Range(-3, 7).Select(j => Half(j, 3)));
        foreach (var kit in new[] { FolderKit(), PodFight.Kit(ModuleContent())!, PodGameTests.ShippedA(new PodGameTests.QueuePlayer()).Kit! })
        {
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            var fight = kit.Create(memory, new EncounterState(), _ => 0, new FightStartArea());
            Assert.Equal(shapes, fight.PodAim!.AreaShape);
            Assert.Equal(0, fight.PodAim.GlobalByte21!());
            memory.PodGlobals[0x21] = 1;
            Assert.Equal(1, fight.PodAim.GlobalByte21());
        }
    }

    /// <summary>A module imported before the shapes were written still gives a kit, without them.</summary>
    [PodFact]
    public void A_rules_only_kit_has_no_area_shapes() =>
        Assert.Null(PodFight.Kit(PodProgramImport.Decode(PodProgram.Open(PodData.Dir!)!), ModuleContent().ItemTypes()!)!.PodAreaShape);
}
