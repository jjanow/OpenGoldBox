using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The after-combat summary (GAME.OVR 0x5E94) against the program itself (combat-format.md): the private fixture
/// <c>program-v1.3/summary.json</c> (<c>tools/scripts/por_summary_oracle.py</c>) holds, for every combination of the
/// four flags and many shares, the window, the fixed-cell lines (column, row, colour, text) and the menu text the
/// program draws; <see cref="VenueScreens.Summary"/> must show the same, with the program's texts.
/// </summary>
public class SummaryProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "summary.json") : null;

    private static string? GameDir => Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR") is { Length: > 0 } s && Directory.Exists(s) ? s : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/summary.json";
            else if (GameDir is null)
                Skip = "needs GOLDBOX_POR_DIR (the program's texts)";
        }
    }

    [OracleFact]
    public void The_summary_matches_0x5E94()
    {
        var program = new PorGameDirectory(GameDir!).Program()!;
        var text = new GameText(program);
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        var fails = new List<string>();
        int n = 0;
        foreach (var k in root.GetProperty("summary").EnumerateArray())
        {
            var windows = new List<IReadOnlyList<WindowLine>>();
            var asked = new List<PlayerRequest>();
            var party = new EclParty();
            party.Members.Add(new EclCharacter { Name = "A" });
            var t = new TradeContext
            {
                Dialog = new Dialog(r => { asked.Add(r); return null; }, new TextWindow()),
                Text = text,
                Party = party,
                Pool = new uint[7],
                Treasure = [],
                Random = x => x - 1,
                Word = _ => null,
                ShowWindow = w => { if (w is not null) windows.Add(w); },
                RosterDrawn = () => { },
            };
            bool I(string p) => k.GetProperty(p).GetInt32() != 0;
            var outcome = new AfterCombatOutcome(false, I("fled"), I("winner"), I("hostile"), (int)k.GetProperty("share").GetUInt32(), 0);
            VenueScreens.Summary(t, outcome, I("duel"));

            var want = new List<string>();
            foreach (var e in k.GetProperty("log").EnumerateArray())
                switch (e[0].GetString())
                {
                    case "window":
                        // START 0x41F8 (1, 1, 38, 22): the full-screen window every ShowWindow is
                        if (string.Join(",", e[1].EnumerateArray().Take(4).Select(v => v.GetInt32())) != "1,1,38,22")
                            fails.Add($"case {n}: window {e[1]}");
                        break;
                    case "text":
                        // the DOS glyph routines draw UpCase(c) (GameText.Cased): the strings as the screen shows them
                        want.Add($"{e[1].GetInt32()},{e[2].GetInt32()} c{e[3].GetInt32()} '{e[4].GetString()!.ToUpperInvariant()}'");
                        break;
                    case "menu":
                        want.Add($"menu '{e[1].GetString()!.ToUpperInvariant()}'");
                        break;
                }
            var got = windows.SelectMany(w => w).Select(l => $"{l.Column},{l.Row} c{l.Colour} '{l.Text}'").ToList();
            got.AddRange(asked.OfType<KeyRequest>().Select(r => $"menu '{r.Prompt}'"));
            if (!got.SequenceEqual(want))
                fails.Add($"case {n} (hostile {I("hostile")}, duel {I("duel")}, fled {I("fled")}, winner {I("winner")}, share {k.GetProperty("share")}): " +
                    $"[{string.Join(" | ", got)}] vs [{string.Join(" | ", want)}]");
            n++;
        }
        Assert.True(n >= 150, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(20)));
    }
}
