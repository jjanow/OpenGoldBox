using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>Gateway to the Savage Frontier's profile, detection and script blocks (docs/re/survey-gtsf.md; <c>GOLDBOX_GTSF_DIR</c>).</summary>
public class GtsfProfileTests
{
    [Fact]
    public void The_profile_is_curses_with_its_own_opcode_table()
    {
        var g = EclProfiles.Get("ecl-gtsf-1.2");
        Assert.True(EclProfiles.IsCurse(g) && EclProfiles.IsGtsf(g));
        Assert.False(EclProfiles.IsGtsf(EclProfiles.Cotab13));
        Assert.Equal(4, g.Opcodes.Get(EclOpcodes.FindItem)!.FixedCount);
        Assert.Equal(4, g.Opcodes.Get(EclOpcodes.DestroyItems)!.FixedCount);
        Assert.Equal(1, g.Opcodes.SkipCount(EclOpcodes.FindItem));
        Assert.True(g.Opcodes.IsHandled(EclOpcodes.AddEp));
        Assert.Equal(1, EclProfiles.Cotab13.Opcodes.Get(EclOpcodes.FindItem)!.FixedCount);
    }

    [GtsfFact]
    public void The_folder_is_detected_and_every_script_decodes()
    {
        var dir = GtsfData.Dir;
        var d = GameDetector.Detect(dir!);
        Assert.Same(GameProfiles.Gtsf, d.Game);
        Assert.Equal("1.2", d.Release);
        var game = new GtsfGameDirectory(dir!);
        var blocks = game.EclFiles().SelectMany(f => f.File.Entries.Select(e => (Id: (int)e.Id, Block: f.File.Block(e.Id)!))).ToList();
        Assert.Equal(26, blocks.Count);
        Assert.All(blocks, b => Assert.NotEmpty(new EclAnalysis(b.Block, EclProfiles.Gtsf12).Instructions));
    }
}
