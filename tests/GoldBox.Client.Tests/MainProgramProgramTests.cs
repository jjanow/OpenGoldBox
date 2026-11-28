using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The main program START 0x0006 against the program itself: the private fixture <c>program-v1.3/main_program.json</c>
/// (<c>tools/scripts/por_main_oracle.py</c>) runs it from the entry point with every far call trapped and logged and
/// ParamStr reading a made-up PSP command tail. The order of its stages must be the Client's start-up flow
/// (Program.cs): the configuration among the unit inits, the start-up 0xE600, then the introduction and the code wheel
/// unless ParamStr(1) is the program's word (<see cref="HallScreens.IsProgramWord"/> on the same tail; the code wheel is
/// N, not ported), the party menu, the view colours 0x2EA4C (never drawn: the script init recomputes them), the area
/// loop and the exit.
/// </summary>
public class MainProgramProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "main_program.json") : null;
    private static readonly string? Game = Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR") is { Length: > 0 } g && Directory.Exists(g) ? g : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_) || Game is null)
                Skip = "needs the private fixture program-v1.3/main_program.json and GOLDBOX_POR_DIR";
        }
    }

    [OracleFact]
    public void Main_program_stages_match_the_client_flow()
    {
        var text = new HallText(new PorGameDirectory(Game!).Program());
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int skipped = 0, n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string tail = c.GetProperty("tail").GetString()!;
            var stages = c.GetProperty("log").EnumerateArray().Select(e => e.GetString()!).Where(s => !s.Contains(':')).ToList();
            bool word = HallScreens.IsProgramWord(text, tail);
            List<string> want = ["config", "startup", .. word ? Array.Empty<string>() : ["intro", "codewheel"], "partymenu", "colours", "arealoop", "exit"];
            Assert.True(want.SequenceEqual(stages), $"tail '{tail}': [{string.Join(",", stages)}] vs Client [{string.Join(",", want)}]");
            skipped += word ? 1 : 0;
            n++;
        }
        Assert.True(n >= 10 && skipped >= 4, $"{n} tails, {skipped} with the word");
    }
}
