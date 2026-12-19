using System.Text.Json;
using GoldBox.Core.Game;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The end game 0x20941 against the program: the fixture <c>program-v1.3/end_game.json</c> (private, from
/// <c>tools/scripts/por_endgame_oracle.py</c>) logs every call the routine makes for party sizes 0..8 ($6E3E) and game
/// speeds 0..9 (DS:49E2): the text window cleared (START 0x7E63, rows 17–22), the text lines (START 0x76B6: row,
/// column, colour), each block loaded (START 0x4751) and drawn (START 0x53B1, 0-based column / row), the animations
/// 0x206A3 (block, column, row, loop count) and the pauses (START 0x7E4E). <see cref="EndGame.Steps"/> must give the
/// same sequence (the screen redraws START 0x3379 at both ends are the Client's own frame and are not steps), with the
/// page waits it adds (standard since s207, not the program's) taken out: the first two dropped, the last one read as
/// the three pauses it stands in for.
/// </summary>
public class EndGameProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "end_game.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/end_game.json";
        }
    }

    [OracleFact]
    public void The_end_game_0x20941_runs_the_engine_s_steps()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            int size = k.GetProperty("size").GetInt32(), speed = k.GetProperty("speed").GetInt32();
            var want = new List<string>();
            int block = -1;
            foreach (var x in k.GetProperty("log").EnumerateArray())
            {
                var a = x.EnumerateArray().ToArray();
                int A(int i) => a[i].GetInt32();
                switch (a[0].GetString())
                {
                    case "t7E63":
                        want.Add("clear");
                        break;
                    case "line":
                        // [length, colour, row, column]: every line in colour 10 at column 1
                        want.Add($"line {A(3)} c{A(2)} col{A(4)}");
                        break;
                    case "load":
                        block = A(5);
                        break;
                    case "draw":
                        want.Add($"pic {block} {A(8) + 1},{A(7) + 1}");
                        break;
                    case "anim":
                        want.Add($"anim {A(2)} {A(4)},{A(3)} x{A(1)}");
                        break;
                    case "t7E4E":
                        want.Add("pause");
                        break;
                }
            }
            var got = new List<string>();
            var steps = EndGame.Steps(size, speed);
            foreach (var s in steps)
                if (s is EndGameKey && ReferenceEquals(s, steps[^1]))
                    got.AddRange(["pause", "pause", "pause"]);
                else if (s is not EndGameKey)
                    got.Add(s switch
                {
                    EndGameClearText => "clear",
                    EndGameLine l => $"line {l.Row} c10 col1",
                    EndGamePicture p => $"pic {p.Block} {p.Column},{p.Row}",
                    EndGameAnimation an => $"anim {an.Block} {an.Column},{an.Row} x{an.Loops}",
                    _ => s.ToString()!,
                });
            // the program's first clear comes before its lines, as the engine's first step
            if (string.Join(" / ", want) != string.Join(" / ", got))
                fails.Add($"size {size} speed {speed}:\n  program {string.Join(" / ", want)}\n  engine  {string.Join(" / ", got)}");
        }
        Assert.Equal(90, n);
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(4)));
    }
}
