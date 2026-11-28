using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The land's recovery 0x20D50 against the program itself: the private fixture <c>program-v1.3/recovery.json</c>
/// (<c>tools/scripts/por_recovery_oracle.py</c>) logs every call the routine makes, still (0) and animated (1): the
/// recolour START 0x649C (sheet, random flag, tile, colour maps), the view 0x2DE38, the redraw and PauseOnly.
/// <see cref="OverlandRecovery.Run"/> on the tables the importer reads from the program must make the same sequence
/// (a tile below 0x80 on the low sheet DS:5E52, else tile AND 0x7F on DS:5E56; the random flag seen as draws).
/// </summary>
public class RecoveryProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "recovery.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_) || !PorData.Present)
                Skip = "needs the private fixture program-v1.3/recovery.json and the game files";
        }
    }

    [OracleFact]
    public void Recovery_makes_the_program_calls()
    {
        var t = GoldBox.Data.Por.PorProgramData.Open(PorData.Open()!)!.Overland!.Recovery!;
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            bool animated = c.GetProperty("animated").GetInt32() != 0;
            var want = c.GetProperty("log").EnumerateArray().Select(e => e[0].GetString() switch
            {
                "recolour" => $"recolour {e[1].GetString()} {e[2].GetInt32()} {e[3].GetInt32()} {(e[5].GetInt32() == 0x92D ? "A" : e[5].GetInt32() == 0x93D ? "B" : "?")} {e[4].GetInt32():X}",
                "view" => $"view {e[1].GetInt32()} {e[2].GetInt32()}",
                var s => s!,
            }).ToList();
            var got = new List<string>();
            int draws = 0, index = 0;
            (int Tile, bool B)? pending = null;
            void Flush()
            {
                if (pending is var (p, b))
                    got.Add($"recolour {(p < 0x80 ? "low" : "high")} {(draws > 0 ? 1 : 0)} {p & 0x7F} {(b ? "B" : "A")} 91D");
                pending = null;
                draws = 0;
            }
            OverlandRecovery.Run(t, animated,
                tile =>
                {
                    Flush();
                    // a pass: list A with map ToA (DS:092D), then list B with ToB (DS:093D)
                    pending = (tile, index++ % (t.ListA.Count + t.ListB.Count) >= t.ListA.Count);
                    return null;
                },
                _ => { draws++; return 0; },
                (x, y) => { Flush(); got.Add($"view {x} {y}"); got.Add("redraw"); },
                () => { Flush(); got.Add("pause"); });
            Flush();
            Assert.Equal(want, got);
        }
    }
}
