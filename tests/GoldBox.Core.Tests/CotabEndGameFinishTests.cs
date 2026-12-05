using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's end game after the pages (s115): DS:8B89 (free training), the save question <c>tpov_003c:30db</c>, the
/// animation hold of <c>tpov_00ac:0b79</c> and the launch draws of the closing loop <c>:09f4</c> (cotab-ecl.md §5b).
/// </summary>
public class CotabEndGameFinishTests
{
    private static EclMemory Memory() => new(profile: EclProfiles.Cotab13) { Party = new EclParty() };

    [Fact]
    public void Finish_sets_ds_8b89_so_training_is_free()
    {
        var m = Memory();
        Assert.False(m.EndGameTrainFree);
        CotabEndGame.Finish(m); // tpov_003c:3169
        Assert.True(m.EndGameTrainFree);
    }

    [Fact]
    public void Save_question_is_the_pascal_string_at_tpov_003c_30db()
    {
        var ovr = new byte[0x4000];
        int at = CotabEndGame.ProgramUnitFileOffset + CotabEndGame.SaveQuestionOffset;
        Assert.Equal(0x39E4, at); // bin/cotabaddr tpov_003c:30db
        var text = "SAVE?"u8.ToArray();
        ovr[at] = (byte)text.Length;
        text.CopyTo(ovr, at + 1);
        Assert.Equal("SAVE?", CotabEndGame.SaveQuestion(ovr));
        Assert.Null(CotabEndGame.SaveQuestion(new byte[0x100]));
    }

    [Tests.Support.CotabFact]
    public void Save_question_is_found_in_the_retail_game_ovr()
    {
        var ovr = File.ReadAllBytes(Path.Combine(Tests.Support.CotabData.Dir!, "GAME.OVR"));
        var q = CotabEndGame.SaveQuestion(ovr);
        Assert.NotNull(q);
        Assert.Equal(34, q!.Length);
        Assert.EndsWith("? ", q);
    }

    [Fact]
    public void Animation_hold_is_the_passes_times_the_frame_times()
    {
        uint[] delays = [2, 1, 2, 1];
        var one = delays.Aggregate(TimeSpan.Zero, (t, d) => t + EndGame.FrameTime(4, d));
        Assert.Equal(one, CotabEndGame.AnimationTime(4, delays, 1));
        Assert.Equal(one * 12, CotabEndGame.AnimationTime(4, delays, CotabEndGame.SpiritLoops(4)));
        // speed 10: byte((10 − 10) × 2) = 0, the do-while stops after the first draw
        Assert.Equal(TimeSpan.Zero, CotabEndGame.AnimationTime(10, delays, CotabEndGame.SpiritLoops(10)));
        Assert.Equal(TimeSpan.Zero, CotabEndGame.AnimationTime(4, [], 3));
    }

    [Fact]
    public void Closing_loop_fires_a_burst_only_on_random_10000_equal_0()
    {
        // Find seeds whose first Random(10000) is 0 and check the launch draws against a replay of the generator.
        int fired = 0;
        for (uint seed = 0; seed < 400_000 && fired < 5; seed++)
        {
            var probe = new TurboPascalRandom(seed);
            if (probe.Next(10000) != 0)
            {
                var r0 = new TurboPascalRandom(seed);
                Assert.Null(CotabEndBursts.Launch(r0));
                Assert.Equal(1, r0.Draws);
                continue;
            }
            fired++;
            var r = new TurboPascalRandom(seed);
            var b = CotabEndBursts.Launch(r);
            Assert.NotNull(b);
            var replay = new TurboPascalRandom(seed);
            replay.Next(10000);
            int groups = replay.Next(2) + 1;
            Assert.Equal(groups, b!.Groups);
            Assert.InRange(b.Groups, 1, 2);
            for (int i = 0; i < 3; i++)
                if (i < groups)
                {
                    Assert.Equal(replay.Next(5) + 2, b.Sizes[i]);
                    Assert.InRange(b.Sizes[i], 2, 6);
                }
                else
                    Assert.Equal(1, b.Sizes[i]); // root:aa42(1, 3, DS:4AFB)
            Assert.Equal(replay.Next(20) + 35, b.SpeedX);
            Assert.Equal(-(replay.Next(5) + 50), b.SpeedY);
            Assert.Equal(replay.Draws, r.Draws);
        }
        Assert.True(fired > 0);
    }
}
