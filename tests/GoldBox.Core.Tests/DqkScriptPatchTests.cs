using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Module.Patches;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>The Dark Queen v1.0's script faults, each shown without its repair and gone with it (DQK-B1).</summary>
public sealed class DqkScriptPatchTests : IDisposable
{
    private readonly string _out = Directory.CreateTempSubdirectory("goldbox-dqk10-").FullName;

    public void Dispose() => Directory.Delete(_out, true);

    private static PatchRig Rig(int script, bool repaired, string? only = null)
    {
        var rig = new PatchRig(EclProfiles.Dqk11, "dqk", script, new DqkFiles(DqkData.Dir10!).LoadBlock(1, script)!, repaired, only);
        var party = new EclParty();
        for (int i = 0; i < 2; i++)
            party.Members.Add(new EclCharacter(new byte[DqkRecord.Size], recordSize: DqkRecord.Size));
        party.CurrentIndex = 0;
        rig.Memory.Party = party;
        return rig;
    }

    [Dqk10Fact]
    public void Every_repair_fits_v10_and_the_report_says_so()
    {
        var report = DqkImporter.Import(DqkData.Dir10!, _out);
        Assert.All(report.Patches, r => Assert.Equal((r.Patch.Id, PatchState.Applied), (r.Patch.Id, r.State)));
        Assert.Equal(ScriptPatches.All.Count(p => p.Game == "dqk"), report.Patches.Count);
        Assert.Equal(report.Patches.Count, report.Notes.Count(n => n.StartsWith("repaired in play", StringComparison.Ordinal)));
        var module = GameModule.OpenContent(_out);
        Assert.Empty(DqkImporter.Check(new DqkFiles(DqkData.Dir10!), module).Mismatches); // originals are compared
        Assert.NotEqual(module.OriginalBlock(1, 49), module.LoadBlock(1, 49));
        Assert.Equal(module.OriginalBlock(1, 1), module.LoadBlock(1, 1));
        // The repaired scripts still decode: no more faults than the originals have.
        foreach (int id in ScriptPatches.All.Where(p => p is { Game: "dqk", Target: PatchTarget.Script }).Select(p => p.Block).Distinct())
        {
            var before = new EclAnalysis(module.OriginalBlock(1, id)!, EclProfiles.Dqk11);
            var after = new EclAnalysis(module.LoadBlock(1, id)!, EclProfiles.Dqk11);
            Assert.Equal(before.Errors.Count, after.Errors.Count);
            Assert.True(after.Overlaps.Count <= before.Overlaps.Count, $"script {id}: {after.Overlaps.Count} overlaps, {before.Overlaps.Count} before");
        }
    }

    [DqkFact]
    public void V11_needs_none()
    {
        var report = DqkImporter.Import(DqkData.Dir!, _out);
        Assert.DoesNotContain(report.Patches, r => r.State == PatchState.Applied);
        Assert.DoesNotContain(report.Notes, n => n.Contains("repaired", StringComparison.OrdinalIgnoreCase));
        var module = GameModule.OpenContent(_out);
        foreach (int id in DqkData.Open().ScriptIds)
            Assert.Equal(module.OriginalBlock(1, id), module.LoadBlock(1, id));
    }

    /// <summary>Script 49's lift: $0175's other bits stand for whatever was done before.</summary>
    [Dqk10Fact]
    public void The_lift_goes_by_the_answer()
    {
        (EclStopReason Reason, bool Book) Open(bool repaired, int answer, int flags, int read = 0)
        {
            var rig = Rig(49, repaired);
            rig[0x0175] = (ushort)flags;
            rig[0x0074] = (ushort)read;
            rig.Host.MenuChoices.Enqueue((ushort)answer);
            var r = rig.RunAt(0x8646);
            return (r.Reason, rig.Called("Journal 25"));
        }
        Assert.Equal((EclStopReason.NewScript, false), Open(false, answer: 0, flags: 4)); // yes, and the lift stays shut
        Assert.True(Open(false, answer: 1, flags: 0).Book);                              // no, and it opens
        Assert.True(Open(true, answer: 0, flags: 4).Book);
        Assert.True(Open(true, answer: 0, flags: 0).Book);
        Assert.Equal((EclStopReason.NewScript, false), Open(true, answer: 1, flags: 0));
        Assert.Equal((EclStopReason.NewScript, false), Open(true, answer: 0, flags: 4, read: 1)); // the way out after the book
    }

    [Dqk10Fact]
    public void Map_38_has_no_closed_room()
    {
        DqkImporter.Import(DqkData.Dir10!, _out);
        var module = GameModule.OpenContent(_out);
        var before = module.OriginalMapDocument(38)!;
        var after = module.MapDocument(38)!;
        int n = 14 * before.Width + 22, s = 15 * before.Width + 22;
        int[] Door(MapDocument m) => [m.Layers["wallS"][n], m.Layers["wallN"][s], m.Layers["barrierS"][n], m.Layers["barrierN"][s]];
        Assert.Equal([1, 1, 0, 2], Door(before));
        Assert.Equal([5, 5, 1, 3], Door(after));
        var map = module.LoadMap(1, 38)!;
        Assert.Equal((before.Width, before.Height), (map.Width, map.Height));
    }

    /// <summary>Spell 41 is the mages' Dispel Magic, 46 the clerics'; $041F is the member's spell list.</summary>
    [Dqk10Theory]
    [InlineData(58, 0x946B)]
    [InlineData(61, 0x9E9B)]
    public void Clerics_dispel_too(int script, int at)
    {
        bool Cast(bool repaired, int spell)
        {
            var rig = Rig(script, repaired);
            rig[0x041F] = (ushort)spell;
            rig[0x05EE] = 0; // the member can act
            rig.Host.CharacterPicks.Enqueue(0);
            rig.RunAt(at, 3000); // both looks through the list
            return rig[0x041F] == 169; // the spell is spent
        }
        Assert.True(Cast(false, 41));
        Assert.False(Cast(false, 46));
        Assert.True(Cast(true, 41));
        Assert.True(Cast(true, 46));
        Assert.False(Cast(true, 12));
    }

    /// <summary>The sealed door: $00BF is the spell's number in the list on the way in.</summary>
    [Dqk10Fact]
    public void The_sealed_door_takes_a_clerics_spell()
    {
        bool Cast(bool repaired, int spell)
        {
            var rig = Rig(59, repaired);
            rig[0x041F] = (ushort)spell;
            rig[0x05EE] = 0;
            rig[0x00BF] = 41;
            rig.Host.CharacterPicks.Enqueue(0);
            rig.RunAt(0x9B9F, 3000);
            return rig[0x041F] == 169;
        }
        Assert.True(Cast(false, 41));
        Assert.False(Cast(false, 46));
        Assert.True(Cast(true, 41));
        Assert.True(Cast(true, 46));
    }

    [Dqk10Fact]
    public void The_experience_comes_with_the_answer()
    {
        int Given(bool repaired, int at) // the first steps only: the entry leads on to the answer
        {
            var rig = Rig(54, repaired);
            rig[0x00BF] = 1;
            rig.RunAt(at, 8);
            return rig.Host.Calls.Count(c => c.StartsWith("ExperienceMessage", StringComparison.Ordinal));
        }
        Assert.Equal((1, 0), (Given(false, 0x99A0), Given(false, 0x9BD7)));
        Assert.Equal((0, 1), (Given(true, 0x99A0), Given(true, 0x9BD7)));
    }

    [Dqk10Fact]
    public void Leftover_counts_and_flags_are_cleared()
    {
        int After(int script, bool repaired, int at, int cell, int value)
        {
            var rig = Rig(script, repaired);
            rig[cell] = (ushort)value;
            foreach (int _ in Enumerable.Range(0, 8))
                rig.Host.MenuChoices.Enqueue(1); // no
            rig.RunAt(at);
            return rig[cell];
        }
        Assert.NotEqual(After(27, false, 0x8F7C, 0x00B5, 0), After(27, false, 0x8F7C, 0x00B5, 5));
        Assert.Equal(After(27, false, 0x8F7C, 0x00B5, 0), After(27, true, 0x8F7C, 0x00B5, 5));
        Assert.Equal((32, 0), (After(51, false, 0x92E1, 0x00B5, 32) & 32, After(51, true, 0x92E1, 0x00B5, 32) & 32));
        Assert.Equal((1, 0), (After(18, false, 0x801C, 0x001A, 1), After(18, true, 0x801C, 0x001A, 1)));
    }

    /// <summary>Script 43: the square guarded from both sides ($00CB, facing $0011), and the two rooms that share a text.</summary>
    [Dqk10Fact]
    public void The_coffin_is_guarded_from_both_sides()
    {
        bool Held(bool repaired, int from, int facing)
        {
            var rig = Rig(43, repaired);
            rig[0x00CB] = (ushort)from;
            rig[0x0011] = (ushort)facing;
            rig.RunAt(0x98A8);
            return rig[0x0003] == 255;
        }
        Assert.False(Held(false, 14, 0));
        Assert.True(Held(true, 14, 0));
        Assert.Equal(Held(false, 0, 2), Held(true, 0, 2));

        List<string> Room(bool repaired, int at)
        {
            var rig = Rig(43, repaired);
            rig.RunAt(at);
            return [.. rig.Host.Calls.Select(c => c.Replace("WALLS,", "WALLS.", StringComparison.Ordinal))]; // the two texts differ in this
        }
        Assert.Equal(Room(false, 0x9D27), Room(true, 0x9D27));
        Assert.Equal(Room(false, 0x9BC0), Room(true, 0x9D2F));
    }
}

public sealed class Dqk10TheoryAttribute : TheoryAttribute
{
    public Dqk10TheoryAttribute()
    {
        if (DqkData.Dir10 is null)
            Skip = "needs The Dark Queen of Krynn v1.0: set " + DqkData.EnvVar10;
    }
}
