using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;
using GoldBox.Data.Games;

namespace GoldBox.Client.Tests;

/// <summary>
/// The end-game animation GAME.OVR 0x206A3 run against the program: the fixture <c>program-v1.3/endgame_anim.json.gz</c>
/// (private, from <c>tools/scripts/por_endgame_anim_oracle.py</c>: FINAL5's animated blocks, game speeds 0–9, a BIOS
/// tick clock behind the trapped GetTime) holds the order of the frames the program drew with the tick each one came,
/// the tick it ended and the picture left on the screen. The Client's animation (frames in order, every loop, each
/// held <see cref="EndGame.FrameTime"/>: HallScreens' Animate) must give the same frames in the same order, each hold
/// within the DOS clock's phase (one tick) of the program's, and <see cref="HallView.DrawScene"/> the same last picture.
/// </summary>
public class EndGameAnimationProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "endgame_anim.json.gz") : null;

    private static string? Game => Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR") is { } g && Directory.Exists(g) ? g : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/endgame_anim.json.gz";
            else if (Game is null)
                Skip = "needs GOLDBOX_POR_DIR";
        }
    }

    [OracleFact]
    public void Frame_order_hold_times_and_the_last_frame_match_the_program()
    {
        using var doc = DrawProgramTests.Load(File_!);
        IGameContent content = PorModule.Open(PorModuleCache.Ensure(Game!, Path.Combine(Path.GetTempPath(), "goldbox-tests", "client-module-cache")));
        var pictures = new ViewPictures(content);
        var fails = new List<string>();
        int n = 0, totalHolds = 0, totalPhaseOff = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            int block = k.GetProperty("block").GetInt32(), speed = k.GetProperty("speed").GetInt32();
            int loops = k.GetProperty("loops").GetInt32();
            int col = k.GetProperty("column").GetInt32(), row = k.GetProperty("row").GetInt32();
            string tag = $"FINAL5 {block} speed {speed} loops {loops}";
            var img = pictures.Find("FINAL", block, 5, PorArtChoice.Dos, anyDisk: true);
            if (img is not { Frames.Count: > 0 })
            {
                fails.Add($"{tag}: no engine picture");
                continue;
            }
            var delays = img.Frames.Select(f => f.Delay ?? 0).ToArray();
            // The program's rule: frame f stays until the DOS clock (hundredths from BIOS ticks, INT 21h 2Ch) has moved
            // more than (speed + 3) × delay hundredths since the frame came. With the oracle's clock (tick 20000 + t)
            // that gives the exact ticks; the engine's EndGame.FrameTime is the same rule for a frame that starts on a
            // hundredths boundary, so it may be one tick off either way where the clock's phase falls otherwise.
            static long Hund(long t) => 5 * (t + 20000) * 65536 / 59659;
            var want = new List<(int Frame, long Tick)>();
            long t = 0;
            int phaseOff = 0, holds = 0;
            for (int l = 0; l < loops; l++)
                for (int f = 0; f < delays.Length; f++)
                {
                    if (want.Count == 0 || want[^1].Frame != f)
                        want.Add((f, t));
                    long h = (long)(speed + 3) * delays[f], start = t;
                    while (Hund(t) - Hund(start) <= h)
                        t++;
                    long engine = EndGame.FrameTime(speed, delays[f]).Ticks / DosClock.Tick.Ticks;
                    holds++;
                    if (t - start != engine)
                        phaseOff++;
                    if (Math.Abs(t - start - engine) > 1)
                        fails.Add($"{tag}: frame {f} held {t - start} ticks, engine {engine}");
                }
            totalHolds += holds;
            totalPhaseOff += phaseOff;
            var got = k.GetProperty("changes").EnumerateArray()
                .Select(c => (c[0].GetInt32(), c[1].GetInt64())).ToList();
            if (k.GetProperty("frames").GetInt32() != delays.Length)
                fails.Add($"{tag}: {k.GetProperty("frames")} frames drawn, engine has {delays.Length}");
            if (!got.SequenceEqual(want))
                fails.Add($"{tag}: program {string.Join(" ", got.Take(10))} rule {string.Join(" ", want.Take(10))}");
            if (k.GetProperty("end_tick").GetInt64() != t)
                fails.Add($"{tag}: ends at tick {k.GetProperty("end_tick")}, rule {t}");
            // The picture left: the last frame.
            var screen = DrawProgramTests.Background(320, 200, k.GetProperty("seed").GetInt32());
            var scene = new EndScene(5);
            scene.Layers.Add(new EndLayer(block, col, row, delays.Length - 1, true));
            HallView.DrawScene(screen, scene, pictures);
            var region = new byte[88 * 88];
            for (int y = 0; y < 88; y++)
                for (int x = 0; x < 88; x++)
                    region[y * 88 + x] = row * 8 + y < 200 && col * 8 + x < 320 ? screen[col * 8 + x, row * 8 + y] : (byte)0;
            string d = DrawProgramTests.Diff(DrawProgramTests.Hex(k.GetProperty("last").GetString()!), region, 88);
            if (d != "")
                fails.Add($"{tag} last frame: {d}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(12)));
        // Most holds are the engine's exactly; the rest are the clock phase.
        Assert.True(totalPhaseOff * 4 < totalHolds, $"{totalPhaseOff} of {totalHolds} holds off the engine's by the phase");
    }
}
