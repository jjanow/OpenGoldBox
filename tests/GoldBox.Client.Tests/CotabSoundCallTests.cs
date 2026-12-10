using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Sound;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>Curse's CALL $B200 (<c>tpov_003c:2feb</c>, read s151): $03DE (DS:8B66) = 10 → DS:25C4, any other value → the
/// step DS:25C2. PoR's id is $BA03.</summary>
public class CotabSoundCallTests
{
    [Theory]
    [InlineData(8, "Step")]
    [InlineData(10, "Fireball")]
    [InlineData(3, "Step")]
    public void Call_b200_plays_the_sound_picked_by_03de(ushort value, string cue)
    {
        var memory = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Cotab13);
        using var runner = new ScriptRunner();
        var log = new SoundLog();
        var player = new ClientPlayer(runner, () => memory) { Sound = log };
        memory.Write(0x03DE, value);
        player.Call(ClientPlayer.CallCotabSound);
        Assert.Equal([cue], log.Calls);
    }

    [Fact]
    public void Call_b200_on_pool_of_radiance_plays_nothing()
    {
        var memory = new EclMemory();
        using var runner = new ScriptRunner();
        var log = new SoundLog();
        var player = new ClientPlayer(runner, () => memory) { Sound = log };
        player.Call(ClientPlayer.CallCotabSound);
        Assert.Empty(log.Calls);
    }
}
