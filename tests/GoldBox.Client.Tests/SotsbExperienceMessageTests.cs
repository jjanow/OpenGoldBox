using GoldBox.Client.Play;
using GoldBox.Core.Ecl;

namespace GoldBox.Client.Tests;

/// <summary>
/// SotSB ADD EP's message (<c>tpov_0050:37f4</c>, read s173 in sotsb13): the text window cleared, the line printed by
/// <c>root:58b9</c> from (1, 17), then the game-speed hold <c>root:5ff7</c>; no key asked.
/// </summary>
public class SotsbExperienceMessageTests
{
    private static string Row(ClientPlayer p, int row) =>
        new string(Enumerable.Range(1, 38).Select(c => p.Text.Cell(row, c).Char).Select(ch => ch == '\0' ? ' ' : ch).ToArray()).TrimEnd();

    [Theory]
    [InlineData("ALIAS", "WELL DONE, ALIAS EARNS EXPERIENCE")]
    [InlineData(null, "THE PARTY EARNS EXPERIENCE")]
    public void The_message_is_printed_then_held(string? name, string want)
    {
        var memory = new EclMemory(profile: GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13) { GameSpeed = 2, TypesText = false }; // DS:4A00 down outside PRINT: printed at once
        using var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => memory);
        runner.Start(() => player.ExperienceMessage(name));
        var seen = new List<PlayerRequest>();
        string row = Row(player, 17);
        for (int guard = 0; runner.Pending is { } p && guard < 20; guard++)
        {
            seen.Add(p);
            runner.Answer(null);
        }
        Assert.Equal(want, row);
        Assert.IsType<DelayRequest>(Assert.Single(seen)); // root:5ff7's hold, no key
        Assert.False(runner.Busy);
    }
}
