using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Sound;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>CoK's script commands on the Client's player (read s227): CALL <c>tpov_003e:329b</c>'s $B203 and $6803, and
/// CLEARBOX <c>tpov_003e:3063</c>.</summary>
public class CokScriptScreenTests
{
    private static readonly string? CallFixture = FindFixture();

    private static string? FindFixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "ecl_combat_call.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class CallFactAttribute : FactAttribute
    {
        public CallFactAttribute()
        {
            if (CallFixture is null)
                Skip = "needs the private fixture cok/program-v1.2/ecl_combat_call.json";
        }
    }

    private static (ClientPlayer Player, EclMemory Memory, SoundLog Log) Rig(ScriptRunner runner)
    {
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty() };
        var log = new SoundLog();
        return (new ClientPlayer(runner, () => memory) { Sound = log, PositionLineSource = () => "LINE" }, memory, log);
    }

    [Theory]
    [InlineData(8, "Step")]
    [InlineData(10, "Fireball")]
    [InlineData(3, "Step")]
    public void Call_b203_plays_the_sound_picked_by_03de(ushort value, string cue)
    {
        using var runner = new ScriptRunner();
        var (player, memory, log) = Rig(runner);
        memory.Write(0x03DE, value);
        player.Call(ClientPlayer.CallSotsbSound);
        Assert.Equal([cue], log.Calls);
    }

    /// <summary>Every CALL id of the program's run (tools/scripts/cok_ecl_combat_call_oracle.py): its sound and frame step.</summary>
    [CallFact]
    public void Call_329b_sounds_and_steps_the_frame_as_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(CallFixture!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("call").EnumerateArray())
        {
            n++;
            using var runner = new ScriptRunner();
            var (player, memory, log) = Rig(runner);
            memory.GameSpeed = 0;
            memory.Write(0x03DE, (ushort)c.GetProperty("sound").GetInt32());
            player.Call((ushort)c.GetProperty("id").GetInt32());
            string[] program = [.. c.GetProperty("calls").EnumerateArray().Select(x => x.GetString()!)];
            Assert.True(program.Where(x => x is "Step" or "Fireball").SequenceEqual(log.Calls), $"{c}: {string.Join(",", log.Calls)}");
            Assert.True(program.Count(x => x == "frame") == player.TakePictureFrameSteps(), c.ToString());
        }
        Assert.Equal(312, n);
    }

    [Fact]
    public void Call_6803_steps_the_pictures_frame()
    {
        using var runner = new ScriptRunner();
        var (player, memory, _) = Rig(runner);
        memory.GameSpeed = 0; // no hold: the runner is not started
        player.Call(ClientPlayer.CallPictureFrame);
        Assert.Equal(1, player.TakePictureFrameSteps());
    }

    /// <summary>DS:4B4E := 0, the text window cleared, and the position line drawn from memory except in game mode 3.</summary>
    [Theory]
    [InlineData(4, "LINE")]
    [InlineData(3, null)]
    public void Clearbox_draws_the_areas_layout(byte mode, string? line)
    {
        using var runner = new ScriptRunner();
        var (player, memory, _) = Rig(runner);
        memory.GameMode = mode;
        memory.BigPictureCovers = true;
        player.ClearBox();
        Assert.False(memory.BigPictureCovers);
        Assert.Equal(line, player.DrawnPositionLine);
    }
}
