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

    [PorFact]
    public void The_heir_is_met_once()
    {
        bool There(bool repaired, int state)
        {
            var rig = Rig(1, repaired, (0x4AA9, state));
            rig.RunAt(0xB4C7, 8);
            return rig.Host.Calls.Any(c => c.Contains("SLAVE PEN", StringComparison.Ordinal));
        }
        Assert.True(There(false, 254));
        Assert.True(There(true, 0));
        foreach (int gone in new[] { 1, 128, 254, 255 })
            Assert.False(There(true, gone));
    }

    /// <summary>After a chance fight of the Slums: the district's count and the chance fights', by result.</summary>
    [PorFact]
    public void Rests_in_the_Slums_clear_no_more_than_the_chance_fights()
    {
        (int District, int Fights) After(bool repaired, int result, int district, int fights, int dead = 0)
        {
            var rig = Rig(20, repaired, (Result, result), (0x4ABB, district), (0x4A80, fights), (0x6DC8, dead));
            rig.RunAt(0xB118);
            return (rig[0x4ABB], rig[0x4A80]);
        }
        foreach (int fights in new[] { 0, 7, 14 })
            foreach (var (result, dead) in new[] { (0, 0), (1, 0), (1, 3), (Fled, 0) })
                Assert.Equal(After(false, result, 5, fights, dead), After(true, result, 5, fights, dead));
        Assert.Equal((6, 15), After(true, Won, 5, 14));
        Assert.Equal((21, 16), After(false, Won, 20, 15));
        Assert.Equal((20, 16), After(true, Won, 20, 15));
    }

    [PorTheory]
    [InlineData(3, 3, 0, 9, true, true)]
    [InlineData(3, 3, 4, 7, true, true)]
    [InlineData(3, 3, 26, 11, true, true)]
    [InlineData(9, 14, 0, 3, false, true)]
    [InlineData(9, 14, 0, 0, false, false)]
    [InlineData(10, 0, 0, 3, false, false)] // the other door of that kind: the way to another area
    [InlineData(3, 3, 4, 3, false, false)]
    public void The_armourers_south_door_is_locked_at_night(int x, int y, int place, int wall, bool before, bool after)
    {
        bool Locked(bool repaired)
        {
            var rig = Rig(0, repaired, (0x6E82, place));
            (rig.Memory.Position.X, rig.Memory.Position.Y, rig.Memory.Position.WallAhead) = ((byte)x, (byte)y, (byte)wall);
            rig.RunAt(0x997E, 20);
            return rig.Host.Calls.Any(c => c.Contains("DOOR IS LOCKED", StringComparison.Ordinal));
        }
        Assert.Equal((before, after), (Locked(false), Locked(true)));
    }

    [PorTheory]
    [InlineData(false, true, 1, false)]
    [InlineData(true, false, 0, false)]
    [InlineData(true, true, 0, true)]
    [InlineData(true, false, 1, true)]
    public void A_ring_of_feather_falling_works_in_the_well(bool repaired, bool ring, int worn, bool floats)
    {
        var rig = Rig(2, repaired);
        rig.Host.FindItemResults.Enqueue(ring);
        rig.Host.PartyCheckValue = new EclPartyCheck(0, 0, 0, (ushort)worn);
        rig.RunAt(0xACEF, 900);
        Assert.Equal(floats, rig.Host.Calls.Any(c => c.Contains("FLOAT DOWN", StringComparison.Ordinal)));
        Assert.NotEqual(floats, rig.Host.Calls.Any(c => c.Contains("STONE FLOOR", StringComparison.Ordinal)));
    }

    /// <summary>The same with a party, as in play: the game's own ring in the pack, or the effect on a member.</summary>
    [PorFact]
    public void The_games_own_ring_works_in_the_well()
    {
        var dir = PorData.Open();
        byte[] ring = dir.Dax("ITEM1.DAX")!.Block(6)![..63];
        Assert.Equal(90, ring[0x2E]);
        bool Floats(bool hasRing, bool hasEffect)
        {
            var rig = Rig(2, true);
            var member = new EclCharacter();
            if (hasRing)
                member.Items.Add([.. ring]);
            if (hasEffect)
                GoldBox.Core.Game.EffectHandlers.AddEffect(member, 27, 0, 0, false);
            rig.Memory.Party = new EclParty { CurrentIndex = 0 };
            rig.Memory.Party.Members.AddRange([new EclCharacter(), member]);
            rig.RunAt(0xACEF, 12);
            return rig.Host.Calls.Any(c => c.Contains("FLOAT DOWN", StringComparison.Ordinal));
        }
        Assert.Equal((false, true, true), (Floats(false, false), Floats(true, false), Floats(false, true)));
    }

    [PorFact]
    public void A_rest_in_the_Textile_House_is_only_broken_off_by_a_fight()
    {
        foreach (int cleared in new[] { 0, 254 })
            foreach (int fights in new[] { 0, 8, 9 })
                foreach (int chief in new[] { 0, 255 })
                    foreach (int place in new[] { 0, 22 })
                    {
                        (int, int)[] cells = [(0x4AE6, cleared), (0x4AE4, fights), (0x4A75, chief), (0x6E82, place)];
                        var odds = Rig(2, true, cells);
                        odds.RunAt(0x993D);
                        var rest = Rig(2, true, cells);
                        rest.RunAt(0x9957);
                        bool fight = rest.Called("Combat");
                        if (cleared == 0) // a cleared house was safe already
                            Assert.Equal((fight ? 12 : 0, 6), (odds[0x6DD2], odds[0x6DD3]));
                        else
                            Assert.Equal(0, odds[0x6DD2]);
                    }
        var before = Rig(2, false, (0x4AE4, 9));
        before.RunAt(0x993D);
        Assert.Equal(12, before[0x6DD2]);
    }

    [PorFact]
    public void The_pyramid_leaves_the_councils_commission_alone()
    {
        foreach (int at in new[] { 0xAF2B, 0xAF3B })
        {
            int Mark(bool repaired)
            {
                var rig = Rig(26, repaired);
                rig.RunAt(at, 1);
                return rig[0x4A9A];
            }
            Assert.NotEqual(0, Mark(false));
            Assert.Equal(0, Mark(true));
        }
    }

    /// <summary>The council's last commission: the gate and the commission's own mark, before and after a visit's start.</summary>
    [PorTheory]
    [InlineData(0, 255, 0)]
    [InlineData(254, 255, 0)] // a save made after the pyramid, the gate taken and not paid for
    [InlineData(255, 254, 254)]
    [InlineData(255, 255, 255)]
    public void A_visit_to_the_clerk_wipes_the_pyramids_mark(int gate, int mark, int markAfter)
    {
        foreach (bool repaired in new[] { false, true })
        {
            var rig = Rig(8, repaired, (0x4AB9, gate), (0x4A9A, mark));
            rig.RunAt(0x9BA1, 12);
            Assert.Equal((repaired ? markAfter : mark, 1, 1), (rig[0x4A9A], rig[0x4A06], rig[0x4A01]));
            Assert.Contains(rig.Host.Calls, c => c.Contains("COUNCIL CLERK", StringComparison.Ordinal));
        }
    }

    [PorFact]
    public void The_Outposts_enemies_get_no_dinner()
    {
        (int Percent, int Ticks) Odds(bool repaired, int destroyed, int guards, int later)
        {
            var rig = Rig(28, repaired, (0x4AB4, destroyed), (0x4A0E, guards), (0x4A10, later));
            rig.RunAt(0xB625);
            return (rig[0x6DD3], rig[0x6DD2]);
        }
        foreach (int d in new[] { 0, 253 })
            foreach (int g in new[] { 0, 1 })
                foreach (int l in new[] { 0, 1 })
                {
                    var (before, after) = (Odds(false, d, g, l), Odds(true, d, g, l));
                    Assert.Equal(before.Ticks, after.Ticks);
                    if (after.Ticks != 0) // 0: no roll is made
                        Assert.Equal(before.Percent, after.Percent);
                }

        string Rest(bool repaired, int guards, int later)
        {
            var rig = Rig(28, repaired, (0x4A0E, guards), (0x4A10, later));
            rig.RunAt(0xB678, 12);
            return rig[0x49C9] == 14 ? "dinner" : rig[0x6DE1] == 57 ? "fight" : "?";
        }
        Assert.Equal(("dinner", "dinner"), (Rest(false, 0, 0), Rest(true, 0, 0)));
        Assert.Equal(("dinner", "fight"), (Rest(false, 1, 0), Rest(true, 1, 0)));
        Assert.Equal(("fight", "fight"), (Rest(false, 0, 1), Rest(true, 0, 1)));

        string[] Guards(int alarms)
        {
            var rig = Rig(28, true, (0x4A0E, 1), (0x4A17, alarms), (0x6E79, 200));
            rig.RunAt(0xB678, 60);
            Assert.True(rig.Called("Combat"));
            return [.. rig.Host.Calls.Where(c => c.StartsWith("LoadMonster", StringComparison.Ordinal))];
        }
        Assert.Equal(["LoadMonster 96 0 11", "LoadMonster 54 0 11"], Guards(0)); // the loader makes one of 0
        Assert.Equal(["LoadMonster 96 10 11", "LoadMonster 54 2 11"], Guards(2));

        bool Quarters(bool repaired, int guards)
        {
            var rig = Rig(28, repaired, (0x4A0E, guards));
            rig.RunAt(0xA400, 8);
            return rig.Host.Calls.Any(c => c.Contains("QUARTERS", StringComparison.Ordinal));
        }
        Assert.Equal((true, true, true, false), (Quarters(false, 0), Quarters(true, 0), Quarters(false, 1), Quarters(true, 1)));
    }

    /// <summary>Reported as a fault, and none: nobody is surprised when a rest at Kuto's Well is broken off.</summary>
    [PorFact]
    public void A_rest_at_Kutos_Well_ends_face_to_face()
    {
        var rig = new PatchRig(EclProfiles.Default, "por", 29, Block(29), repaired: false);
        rig[0x6DCB] = 2;
        rig.RunAt(0x9C2B, 60);
        Assert.Equal(0, rig[0x6DCB]);
    }

    /// <summary>Reported as a fault, and none: a searched room can be searched again after another room.</summary>
    [PorFact]
    public void The_Wealthy_Areas_rooms_can_be_searched_later()
    {
        bool Entered(int lastRoom)
        {
            var rig = new PatchRig(EclProfiles.Default, "por", 24, Block(24), repaired: false);
            rig[0x6E7F] = 4;
            rig[0x4A01] = (ushort)lastRoom;
            rig.RunAt(0x9B5C, 6);
            return rig.Host.Calls.Any(c => c.StartsWith("Print", StringComparison.Ordinal));
        }
        Assert.False(Entered(4));
        Assert.True(Entered(0));
        Assert.True(Entered(1));
    }
}
