using GoldBox.Core.Ecl;
using GoldBox.Data.Module.Patches;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>The repair table and how it is applied (no game files).</summary>
public sealed class ScriptPatchTests
{
    private static ScriptPatch Patch(params PatchEdit[] edits) =>
        new() { Id = "t", Game = "por", Releases = ["1.3"], Block = 1, Reason = "test", Edits = edits };

    [Fact]
    public void All_old_bytes_must_match_or_nothing_changes()
    {
        byte[] block = [0x88, 0x13, 1, 2, 3, 4];
        var p = Patch(new(0x9901, "02", "12"), new(0x9904, "", "AA BB"));
        Assert.Equal(PatchState.Applied, ScriptPatches.Check(p, block.AsSpan(2), 0x9900));
        var done = ScriptPatches.Apply([p], block, 2, 0x9900, 16);
        Assert.Equal([0x88, 0x13, 1, 0x12, 3, 4, 0xAA, 0xBB], done);
        Assert.Equal([0x88, 0x13, 1, 2, 3, 4], block); // the module's copy stays
        Assert.Equal(PatchState.AlreadyThere, ScriptPatches.Check(p, done.AsSpan(2), 0x9900));
        Assert.Same(done, ScriptPatches.Apply([p], done, 2, 0x9900, 16));

        byte[] other = [0x88, 0x13, 1, 2, 3, 4, 5]; // longer than the script the repair knows: its code would cover something
        Assert.Equal(PatchState.OtherBytes, ScriptPatches.Check(p, other.AsSpan(2), 0x9900));
        Assert.Same(other, ScriptPatches.Apply([p], other, 2, 0x9900, 16));
        Assert.Throws<InvalidOperationException>(() => ScriptPatches.Apply([p], block, 2, 0x9900, 5));
    }

    [Fact]
    public void A_saved_script_area_is_repaired_in_place()
    {
        byte[] area = [1, 2, 3, 4, 0, 0, 0, 0];
        ScriptPatches.ApplyToArea([Patch(new(0x9901, "02", "12"), new(0x9904, "", "AA BB"))], area, 0x9900);
        Assert.Equal([1, 0x12, 3, 4, 0xAA, 0xBB, 0, 0], area);
        // The end of a longer script that was there before is no obstacle; a changed script is.
        area = [1, 2, 3, 4, 9, 9, 9, 0];
        ScriptPatches.ApplyToArea([Patch(new(0x9901, "02", "12"), new(0x9904, "", "AA BB"))], area, 0x9900);
        Assert.Equal([1, 0x12, 3, 4, 0xAA, 0xBB, 9, 0], area);
        area = [1, 7, 3, 4, 0, 0, 0, 0];
        ScriptPatches.ApplyToArea([Patch(new(0x9901, "02", "12"), new(0x9904, "", "AA BB"))], area, 0x9900);
        Assert.Equal([1, 7, 3, 4, 0, 0, 0, 0], area);
    }

    [Fact]
    public void The_table_is_well_formed()
    {
        Assert.Equal(ScriptPatches.All.Count, ScriptPatches.All.Select(p => p.Id).Distinct().Count());
        foreach (var p in ScriptPatches.All)
        {
            Assert.NotEmpty(p.Edits);
            Assert.NotEmpty(p.Releases);
            foreach (var e in p.Edits)
            {
                Assert.InRange(e.OldBytes.Length, 1, e.NewBytes.Length);
                Assert.Equal(e.OldBytes.Length < e.NewBytes.Length, e.OldHash is not null);
                Assert.False(e.OldBytes.AsSpan().SequenceEqual(e.NewBytes), $"{p.Id} ${e.At:X4} changes nothing");
            }
        }
        // Two repairs of one release's block never touch the same bytes, so their order doesn't matter.
        foreach (var block in ScriptPatches.All.SelectMany(p => p.Releases.Select(r => (Patch: p, Release: r)))
            .GroupBy(x => (x.Patch.Game, x.Patch.Target, x.Patch.Block, x.Release), x => x.Patch))
        {
            var taken = new HashSet<int>();
            foreach (var (p, e) in block.SelectMany(p => p.Edits.Select(e => (p, e))))
                for (int i = 0; i < e.NewBytes.Length; i++)
                    Assert.True(taken.Add(e.At + i), $"{p.Id} ${e.At + i:X4} is in two edits");
        }
    }
}
