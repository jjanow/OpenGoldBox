using System.IO.Compression;
using System.Text.Json;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// The introduction against the program itself (start-menu.md §1a): the fixture <c>program-v1.3/intro.json.gz</c> (private, from
/// <c>tools/scripts/por_intro_oracle.py</c>) holds GAME.OVR 0x6FB run whole under emulation (its waits 0xD4 and the
/// credits page 0x2DA inside it) on a simulated clock of 40 loop passes per millisecond, with scripted Random draws and
/// key times: the pictures loaded and shown, every palette write and Delay, the end time and the credits page's pixels.
/// Core's <see cref="Intro"/>, given the same draws, rate and keys, must show the same page at each point, the same
/// flash colours, and end at the same time; <see cref="IntroScreen.DrawCredits"/> must draw the same page.
/// </summary>
public class IntroProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "intro.json.gz") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/intro.json.gz";
        }
    }

    /// <summary>An oracle fact that also reads the player's PoR files.</summary>
    public sealed class OraclePorFactAttribute : FactAttribute
    {
        public OraclePorFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/intro.json.gz";
            else if (!PorData.Present)
                Skip = PorData.SkipReason;
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() =>
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        return JsonDocument.Parse(gz);
    });

    private static TimeSpan Ms(double ms) => TimeSpan.FromTicks((long)Math.Round(ms * TimeSpan.TicksPerMillisecond));

    /// <summary>Core's intro for a case: the program's Random draws in order (n checked), 40 passes a millisecond.</summary>
    private static Intro Core(JsonElement k, bool full)
    {
        var draws = new Queue<(int N, int V)>(k.GetProperty("randoms").EnumerateArray().Select(r => (r[0].GetInt32(), r[1].GetInt32())));
        return new Intro(true, full, full, full, n =>
        {
            if (!draws.TryDequeue(out var d))
            {
                Extra++;
                return 0;
            }
            var (dn, v) = d;
            Assert.Equal(dn, n);
            return v;
        }, passesPerMillisecond: 40);
    }

    /// <summary>Draws Core made past the program's (a pass more at a page's end; asserted small).</summary>
    private static int Extra;

    private static IntroStep At(Intro intro, double ms)
    {
        intro.Advance(Ms(ms));
        return intro.Step;
    }

    [OracleFact]
    public void Pages_flashes_and_end_match_0x6FB()
    {
        int compared = 0, flashes = 0;
        var extras = new List<int>();
        foreach (var k in Doc.Value.RootElement.GetProperty("cases").EnumerateArray())
        {
            bool full = k.GetProperty("full").GetBoolean();
            double end = k.GetProperty("end").GetDouble();
            double? key = k.GetProperty("key").ValueKind == JsonValueKind.Null ? null : k.GetProperty("key").GetDouble();
            int start = k.GetProperty("start").GetInt32();
            var log = k.GetProperty("log").EnumerateArray().ToList();
            var loads = log.Where(e => e[0].GetString() == "load").ToList();
            if (start % 360000 / 6000 == 10)
            {
                // The GetTime minute slip (0x7CCF, question 1): from 10:57 the logo's wait passes minute 11, where the
                // clock drops back about 595 s, so the logo stays until the key at 30 s. Core waits 5 s (not followed).
                Assert.True(loads[1][1].GetDouble() >= key, "the title waited for the key");
                continue;
            }
            compared++;
            extras.Add(Extra);
            Extra = 0;
            var intro = Core(k, full);
            // Logo-only (DS:49D1 = 0, POOL.CFG line 5 not F): one picture, then the routine returns.
            Assert.Equal(full ? 2 : 1, loads.Count);
            Assert.Equal(1, loads[0][2].GetInt32());
            Assert.Equal(IntroStep.Logo, At(intro, 0.5));
            if (key is { } kt)
            {
                // The key: Core's Key at its time (after a running burst), the intro over at the program's end.
                bool keyed = false;
                foreach (var e in Palette(log))
                {
                    if (!keyed && e[1].GetDouble() + 1 > kt)
                    {
                        intro.Advance(Ms(kt));
                        intro.Key(Ms(kt));
                        keyed = true;
                    }
                    if (keyed) // a key during a burst: the burst runs out first (KeyPressed only after it)
                        Assert.NotEqual(IntroStep.Done, At(intro, e[1].GetDouble() - 1));
                    CheckFlash(intro, e, ref flashes);
                }
                if (!keyed)
                {
                    intro.Advance(Ms(kt));
                    intro.Key(Ms(kt));
                }
                Assert.Equal(IntroStep.Done, At(intro, end + 0.5));
                continue;
            }
            if (!full)
            {
                Assert.Equal(IntroStep.Logo, At(intro, end - 1));
                continue;
            }
            double title = loads[1][1].GetDouble();
            Assert.Equal(IntroStep.Logo, At(intro, title - 1));
            Assert.Equal(IntroStep.Title, At(intro, title + 1));
            foreach (var e in Palette(log))
                CheckFlash(intro, e, ref flashes);
            // The credits page: 10 s (0xD4(10)) to the end.
            double credits = end - 10000;
            Assert.Equal(IntroStep.Title, At(intro, credits - 1));
            Assert.Equal(IntroStep.Credits, At(intro, credits + 1));
            Assert.Equal(IntroStep.Credits, At(intro, end - 1));
            Assert.Equal(IntroStep.Done, At(intro, end + 1));
        }
        extras.Add(Extra);
        Assert.True(extras.All(x => x <= 2), $"Core drew more than the program: {string.Join(",", extras)}");
        Assert.True(compared >= 10 && flashes >= 20, $"{compared} cases, {flashes} palette writes");
    }

    // The palette writes, the last of those at one time (a flash's closing 1 and the next flash's 9 come together).
    private static IEnumerable<JsonElement> Palette(List<JsonElement> log)
    {
        var p = log.Where(e => e[0].GetString() == "palette").ToList();
        return p.Where((e, i) => i + 1 == p.Count || p[i + 1][1].GetDouble() != e[1].GetDouble());
    }

    // A palette write at t: register 1 := c (9, 11, 15, 11, 9, then 1 again); Core's colour just after it.
    private static void CheckFlash(Intro intro, JsonElement e, ref int flashes)
    {
        double t = e[1].GetDouble();
        Assert.Equal(Intro.FlashRegister, e[2].GetInt32());
        int c = e[3].GetInt32();
        intro.Advance(Ms(t + 1));
        Assert.True((c == Intro.FlashRegister ? null : (byte?)c) == intro.FlashColour(Ms(t + 1)),
            $"at {t} ms the program sets {c}, Core shows {intro.FlashColour(Ms(t + 1))}");
        flashes++;
    }

    /// <summary>The credits page 0x2DA (two windows 0x41F8, the lines 0x76B6) as drawn under emulation, against
    /// <see cref="IntroScreen.DrawCredits"/> with the program's texts (needs GOLDBOX_POR_DIR) and the oracle's font.</summary>
    [OraclePorFact]
    public void Credits_page_matches_0x2DA()
    {
        var dir = PorData.Dir!;
        var program = PorProgramData.Open(new PorGameDirectory(dir))!;
        var root = Doc.Value.RootElement;
        var font = new TextFont(Convert.FromHexString(root.GetProperty("font").GetString()!));
        var k = root.GetProperty("cases")[0];
        Assert.True(k.GetProperty("pages").GetBoolean());
        var want = TextDrawProgramTests.ProgramScreen(k);
        var got = TextDrawProgramTests.Patterned(k.GetProperty("seed").GetInt32());
        IntroScreen.DrawCredits(got, font, i => program.Text($"Intro.{i}"));
        Assert.Null(TextDrawProgramTests.Diff(want, got));
    }
}
