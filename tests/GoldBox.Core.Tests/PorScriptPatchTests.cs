using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Patches;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>Pool of Radiance v1.3's script mistakes, each shown without its repair and gone with it (POR-B1).</summary>
public sealed class PorScriptPatchTests
{
    private const int Result = 0x6DC7, Won = 0, Fled = 129;

    private static byte[] Block(int script)
    {
        var dir = PorData.Open();
        return Enumerable.Range(1, 8).Select(d => dir.LoadBlock(d, script)).First(b => b is not null)!;
    }

    private static PatchRig Rig(int script, bool repaired, params (int Cell, int Value)[] cells)
    {
        var rig = new PatchRig(EclProfiles.Default, "por", script, Block(script), repaired);
        foreach (var (cell, value) in cells)
            rig[cell] = (ushort)value;
        return rig;
    }

    [PorFact]
    public void Every_repair_fits_and_still_decodes()
    {
        var profile = EclProfiles.Default;
        foreach (var script in ScriptPatches.All.Where(p => p.Game == "por").GroupBy(p => p.Block))
        {
            var original = Block(script.Key);
            foreach (var p in script)
                Assert.Equal((p.Id, PatchState.Applied),
                    (p.Id, ScriptPatches.Check(p, original.AsSpan(profile.ScriptPrefix), profile.ScriptBase)));
            var repaired = ScriptPatches.Apply([.. script], original, profile.ScriptPrefix, profile.ScriptBase, profile.ScriptAreaSize);
            Assert.True(repaired.Length <= profile.ScriptPrefix + profile.ScriptAreaSize);
            var (before, after) = (new EclAnalysis(original, profile), new EclAnalysis(repaired, profile));
            Assert.Equal(before.Errors.Count, after.Errors.Count);
            // Nothing jumps into the middle of a changed instruction.
            Assert.True(after.Overlaps.Count <= before.Overlaps.Count, $"script {script.Key}: {after.Overlaps.Count} overlaps, {before.Overlaps.Count} before");
        }
    }

    /// <summary>The Slums' set fights: from just after the fight, the count $4ABB and the scene's "done" cell.</summary>
    [PorTheory]
    [InlineData(0x9E6D, 0x4ACA, 255)]
    [InlineData(0xA0B8, 0x4A81, 255)]
    [InlineData(0xAA81, 0x4ACE, 250)]
    [InlineData(0xABF8, 0x4AD0, 255)]
    [InlineData(0x9F08, 0x4ACB, 255)]
    [InlineData(0xA514, 0x4A85, 255)]
    [InlineData(0xB10D, 0x4AD9, 255)]
    public void Fleeing_a_set_fight_in_the_Slums_wins_nothing(int at, int doneCell, int done)
    {
        (int Count, int Done) After(bool repaired, int result, int count)
        {
            var rig = Rig(20, repaired, (Result, result), (0x4ABB, count));
            rig.RunAt(at);
            return (rig[0x4ABB], rig[doneCell]);
        }
        Assert.Equal((4, done), After(false, Fled, 3));
        Assert.Equal((3, 0), After(true, Fled, 3));
        foreach (int count in new[] { 0, 3, 23, 24, 254, 255 })
            Assert.Equal(After(false, Won, count), After(true, Won, count));
        Assert.Equal((254, done), After(true, Won, 24));
    }

    [PorFact]
    public void Fleeing_a_chance_fight_in_the_plaza_wins_nothing()
    {
        int Count(bool repaired, int result)
        {
            var rig = Rig(18, repaired, (Result, result), (0x4A34, 5));
            rig.RunAt(0x9DEE);
            return rig[0x4A34];
        }
        Assert.Equal((6, 6), (Count(false, Won), Count(true, Won)));
        Assert.Equal((6, 5), (Count(false, Fled), Count(true, Fled)));
    }

    [PorFact]
    public void Rest_in_the_plaza_keeps_the_better_odds()
    {
        (int, int) Odds(bool repaired, int count)
        {
            var rig = Rig(18, repaired, (0x4A34, count));
            rig.RunAt(0x9914);
            return (rig[0x6DD2], rig[0x6DD3]);
        }
        Assert.Equal(((2, 16), (2, 16)), (Odds(false, 5), Odds(true, 5)));
        Assert.Equal(((2, 16), (1, 99)), (Odds(false, 64), Odds(true, 64)));
    }

    [PorFact]
    public void The_buccaneer_beaten_once_stays_beaten()
    {
        bool There(bool repaired, bool beaten)
        {
            var rig = Rig(18, repaired);
            if (beaten)
                rig.RunAt(0xAA1A, 6);
            rig.RunAt(0xAAA6, 6);
            Assert.True(rig.Called("LoadMonster 4 "));
            return rig.Called("LoadMonster 41 ");
        }
        Assert.True(There(false, beaten: true));
        Assert.False(There(true, beaten: true));
        Assert.True(There(true, beaten: false));
    }

    [PorTheory]
    [InlineData(0x9AEB)]
    [InlineData(0x9B30)]
    [InlineData(0x9B85)]
    [InlineData(0x9BD6)]
    [InlineData(0x9C1B)]
    public void Fleeing_a_chance_fight_in_the_Textile_House_wins_nothing(int afterFight)
    {
        int Count(int result, int place = 0)
        {
            var rig = Rig(2, true, (Result, result), (0x4AE4, 5), (0x6E82, place));
            rig.RunAt(afterFight);
            return rig[0x4AE4];
        }
        Assert.Equal((6, 5), (Count(Won), Count(Fled)));
        Assert.Equal(5, Count(Won, place: 22)); // the fight of that place never counted
    }

    [PorFact]
    public void The_Textile_House_counts_and_clears_as_before()
    {
        (int Count, int Cleared) Start(bool repaired, int count, int chief)
        {
            var rig = Rig(2, repaired, (Result, Fled), (0x4AE4, count), (0x4A75, chief));
            rig.RunAt(0x9A2A);
            return (rig[0x4AE4], rig[0x4AE6]);
        }
        Assert.Equal((6, 0), Start(false, 5, 0));
        Assert.Equal((5, 0), Start(true, 5, 0));
        Assert.Equal((9, 0), Start(true, 9, 0));
        Assert.Equal(254, Start(false, 9, 255).Cleared);
        Assert.Equal(254, Start(true, 9, 255).Cleared);
    }

    [PorFact]
    public void The_chest_is_opened_once()
    {
        bool Offered(PatchRig rig)
        {
            rig[0x4A97] = 255;
            rig[0x4AC8] = 1;
            rig[0x4A17] = 0; // cleared on entering an area
            int before = rig.Host.Calls.Count;
            rig.RunAt(0xAE5B);
            return rig.Host.Calls.Skip(before).Any(c => c.StartsWith("Treasure", StringComparison.Ordinal));
        }
        var (was, now) = (Rig(2, false), Rig(2, true));
        Assert.True(Offered(was) && Offered(was));
        Assert.True(Offered(now));
        Assert.False(Offered(now));
    }

    /// <summary>Map 31's sides: north and east lead on, south is no way ($6DC9 = 255 takes the step back).</summary>
    [PorFact]
    public void South_of_the_Wealthy_Area_is_no_way()
    {
        (bool Leaves, bool Steps) Go(bool repaired, int facing)
        {
            var rig = Rig(24, repaired, (0x6DD5, 1), (0x49C5, 31), (0xC04D, facing));
            var r = rig.RunAt(0x992E);
            if (repaired && facing == 2)
                Assert.Equal(255, rig[0x6DC9]);
            return (r.Reason != EclStopReason.Exit, rig.Host.Calls.Any(c => c.Contains("C01E", StringComparison.OrdinalIgnoreCase)));
        }
        Assert.Equal((true, true), Go(false, 2));
        Assert.Equal((false, false), Go(true, 2));
        for (int facing = 0; facing < 4; facing++)
            if (facing != 2)
                Assert.Equal(Go(false, facing), Go(true, facing));
    }

    [PorFact]
    public void Kovel_Mansion_has_21_thieves()
    {
        (int First, int Second) Ambush(bool repaired, int dead)
        {
            var rig = Rig(14, repaired, (0x4A45, dead), (0x6E7B, 77));
            rig.RunAt(0xAAB9);
            int Of(int monster) => rig.Host.Calls.Where(c => c.StartsWith($"LoadMonster {monster} ", StringComparison.Ordinal))
                .Sum(c => int.Parse(c.Split(' ')[2], System.Globalization.CultureInfo.InvariantCulture));
            return (Of(45), Of(51));
        }
        Assert.Equal((5, 0), Ambush(false, 7));
        Assert.Equal((0, 6), (Ambush(false, 13).First > 5 ? 0 : 1, Ambush(false, 13).Second));
        Assert.Equal((77, 5), Ambush(false, 16));
        for (int dead = 0; dead <= 12; dead++)
            Assert.Equal(Ambush(false, dead), Ambush(true, dead));
        for (int dead = 8; dead <= 17; dead++)
        {
            int first = Math.Max(0, 12 - dead);
            Assert.Equal((first, Math.Min(5, 21 - dead) - first), Ambush(true, dead));
        }
    }

    [PorFact]
    public void The_tombs_have_their_own_treasure()
    {
        string Treasure(bool repaired, int at)
        {
            var rig = Rig(10, repaired);
            rig.RunAt(at, 3);
            return rig.Host.Calls.Single(c => c.StartsWith("Treasure", StringComparison.Ordinal)).Split(' ')[^1];
        }
        Assert.Equal(("26", "29"), (Treasure(false, 0xA3D1), Treasure(false, 0xAD16)));
        Assert.Equal(("29", "26"), (Treasure(true, 0xA3D1), Treasure(true, 0xAD16)));
    }

    [PorFact]
    public void The_old_lizardman_remembers_the_place()
    {
        int Place(bool repaired)
        {
            var rig = Rig(16, repaired, (0x6E81, 2));
            rig.RunAt(0x9A64, 2);
            return rig[0x6E81];
        }
        Assert.Equal((0, 2), (Place(false), Place(true)));
    }

    [PorFact]
    public void Giant_lizards_killed_are_missing_below()
    {
        int Lizards(bool repaired, int killed)
        {
            var rig = Rig(16, repaired, (0x4A5F, killed), (0x6E7F, 4));
            rig.RunAt(0x9971, 17);
            return rig[0x6E7C];
        }
        Assert.Equal((10, 10), (Lizards(false, 0), Lizards(true, 0)));
        Assert.Equal((10, 3), (Lizards(false, 7), Lizards(true, 7)));
        Assert.Equal(0, Lizards(true, 10));
    }

    [PorFact]
    public void The_impostor_gives_in_to_the_strong()
    {
        bool Fights(bool repaired, int score)
        {
            var rig = Rig(5, repaired, (0x6E82, score));
            rig.RunAt(0xA9E8, 3);
            return rig.Vm.Pc == 0xAAE5;
        }
        Assert.True(Fights(false, 85) && !Fights(false, 84));
        Assert.True(!Fights(true, 85) && Fights(true, 84));
    }

    [PorFact]
    public void Dead_tower_guards_stay_dead()
    {
        string[] Guards(bool repaired, int flags)
        {
            var rig = Rig(9, repaired, (0x4A77, flags));
            rig.RunAt(0xB11F, 16);
            return [.. rig.Host.Calls.Where(c => c.StartsWith("LoadMonster", StringComparison.Ordinal)).Select(c => c[12..])];
        }
        string[] both = ["24 2 14", "53 2 11", "71 6 71"];
        Assert.Equal(both, Guards(false, 0));
        Assert.Equal(both, Guards(false, 4));
        Assert.Equal(both, Guards(true, 0));
        Assert.Equal(["24 1 14", "53 1 11", "71 3 71"], Guards(true, 4));
        Assert.Equal(["89 1 14", "53 1 11", "71 3 71"], Guards(true, 8));
    }

    [PorFact]
    public void Tyranthraxus_stays_beaten()
    {
        int Flag(bool repaired)
        {
            var rig = Rig(7, repaired, (0x4A6D, 4));
            rig.RunAt(0xA803);
            Assert.Equal(254, rig[0x4ABA]);
            return rig[0x4A6D];
        }
        Assert.Equal((4, 20), (Flag(false), Flag(true)));
    }
}
