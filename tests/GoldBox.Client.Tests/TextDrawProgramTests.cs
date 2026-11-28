using System.IO.Compression;
using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// DOS's text-cell drawing against the program itself (s64 lane T): the fixture <c>program-v1.3/text_draw.json.gz</c>
/// (private, from <c>tools/scripts/por_textdraw_oracle.py</c>) holds START routines run under emulation with an EGA plane
/// model over a patterned screen and a made-up 256-glyph font: the glyph routine 0x726F, the string draw 0x76B6, the cell
/// blank 0x767B, the box blanks 0x4047 / 0x7E63, the frame 0x3F10 (its symbols logged), the window 0x41F8, the row-24
/// lines 0x7C85 / 0x7DF8 / 0x2233 (their Delay and key read logged), the game-speed delay 0x7E4E, GetTime 0x7CCF and the
/// key poll 0x8AB2. The Client's drawing (<see cref="TextFont.Draw"/>, <see cref="Chrome"/>) on the same patterned frame
/// must leave the same pixels in every cell the program wrote and nothing elsewhere.
/// </summary>
public class TextDrawProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "text_draw.json.gz") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/text_draw.json.gz";
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() =>
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        return JsonDocument.Parse(gz);
    });

    private static JsonElement Root => Doc.Value.RootElement;

    private static TextFont Font() => new(Convert.FromHexString(Root.GetProperty("font").GetString()!));

    private static int[] Ints(JsonElement e) => [.. e.EnumerateArray().Select(x => x.GetInt32())];

    private static string Str(JsonElement k, string name) =>
        new([.. Convert.FromHexString(k.GetProperty(name).GetString()!).Select(b => (char)b)]);

    /// <summary>The oracle's background: pixel (x, y) = (7x + 13y + seed) mod 16.</summary>
    internal static IndexedFrame Patterned(int seed)
    {
        var f = new IndexedFrame(320, 200);
        for (int y = 0; y < 200; y++)
            for (int x = 0; x < 320; x++)
                f[x, y] = (byte)((7 * x + 13 * y + seed) & 15);
        return f;
    }

    /// <summary>The program's screen after a case: the pattern, the logged frame symbols (as the Client's frame cells),
    /// then every cell it wrote into the planes.</summary>
    internal static IndexedFrame ProgramScreen(JsonElement k)
    {
        var f = Patterned(k.GetProperty("seed").GetInt32());
        foreach (var ev in k.GetProperty("events").EnumerateArray())
            if (ev[0].GetString() == "s" && ev[1].GetInt32() <= 39 && ev[2].GetInt32() <= 24)
                Chrome.FrameCell(f, ev[1].GetInt32(), ev[2].GetInt32(), (Chrome.FramePiece)(ev[3].GetInt32() - Chrome.FrameSymbol));
        foreach (var c in k.GetProperty("cells").EnumerateArray())
            Paint(f, c[0].GetInt32(), c[1].GetInt32(), Convert.FromHexString(c[2].GetString()!));
        return f;
    }

    private static void Paint(IndexedFrame f, int col, int row, byte[] px)
    {
        for (int j = 0; j < 8; j++)
            for (int i = 0; i < 8; i++)
                f[col * 8 + i, row * 8 + j] = px[j * 8 + i];
    }

    internal static string? Diff(IndexedFrame want, IndexedFrame got)
    {
        for (int y = 0; y < 200; y++)
            for (int x = 0; x < 320; x++)
                if (want[x, y] != got[x, y])
                    return $"pixel ({x},{y}) cell ({x / 8},{y / 8}): {got[x, y]}, program {want[x, y]}";
        return null;
    }

    private static void Check(string section, Func<JsonElement, IndexedFrame?> client, int minimum)
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.GetProperty(section).EnumerateArray())
        {
            Assert.True(k.GetProperty("error").ValueKind == JsonValueKind.Null || section == "frame", k.GetProperty("error").ToString());
            Assert.True(k.GetProperty("pages").GetBoolean(), $"{section}: page 1 differs from page 0"); // both pages drawn
            var got = client(k);
            if (got is null)
                continue;
            n++;
            if (Diff(ProgramScreen(k), got) is { } d)
                fails.Add($"{section} case {n} {k.GetProperty("args")}: {d}");
        }
        Assert.True(n >= minimum, $"{section}: {n} cases compared");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    /// <summary>
    /// START 0x726F (column, row, colour, count, character, upper-case flag): nothing past column 39 or row 24 (tested
    /// once, on entry); the glyph UpCase(c) mod 64 with the flag, the byte itself without; the cell opaque (unset bits 0)
    /// on both pages; count glyphs in a row. The Client: <see cref="TextFont.Draw"/> with background 0 of
    /// <see cref="TextWindow.DosGlyph"/> / <see cref="TextFont.RawGlyph"/>. Counts that run past column 39 (the program
    /// then writes into the next pixel row; no caller does) are left out.
    /// </summary>
    [OracleFact]
    public void Glyph_routine_matches_0x726F()
    {
        var font = Font();
        int wraps = 0;
        Check("glyph", k =>
        {
            var a = Ints(k.GetProperty("args"));
            var (col, row, colour, count, ch, flag) = (a[0], a[1], a[2], a[3], a[4], a[5]);
            var f = Patterned(k.GetProperty("seed").GetInt32());
            if (col > 39 || row > 24)
                return f;
            if (col + count - 1 > 39)
            {
                wraps++;
                return null;
            }
            char g = flag != 0 ? TextWindow.DosGlyph((char)ch) : TextFont.RawGlyph((byte)ch);
            for (int i = 0; i < count; i++)
                font.Draw(f, (col + i) * 8, row * 8, g.ToString(), (byte)colour, 0);
            return f;
        }, 600);
        Assert.True(wraps > 20, $"{wraps} wrapping counts");
    }

    /// <summary>
    /// START 0x76B6 (column, row, colour, text): nothing when the column or row is above 39, else one glyph per character
    /// with the upper-case flag (the glyph routine cuts at column 39 / row 24). The Client's string draw
    /// (<see cref="TextFont.Draw"/> of the raw text, background 0; <see cref="Chrome.Text"/> draws the same without the
    /// background) must map every byte as the program does (UpCase mod 64).
    /// </summary>
    [OracleFact]
    public void String_draw_matches_0x76B6()
    {
        var font = Font();
        Check("string", k =>
        {
            var a = Ints(k.GetProperty("args"));
            var f = Patterned(k.GetProperty("seed").GetInt32());
            if (a[0] <= 39 && a[1] <= 39)
                font.Draw(f, a[0] * 8, a[1] * 8, Str(k, "text"), (byte)a[2], 0);
            return f;
        }, 300);
    }

    /// <summary>START 0x767B (column, row, colour, count): count blank glyphs (the font's space) from the cell, nothing past
    /// column 39 / row 24 on entry. The Client: <see cref="Chrome.Clear"/>. Counts past column 39 left out (as above).</summary>
    [OracleFact]
    public void Cell_blank_matches_0x767B()
    {
        Check("blank", k =>
        {
            var a = Ints(k.GetProperty("args"));
            var f = Patterned(k.GetProperty("seed").GetInt32());
            if (a[0] > 39 || a[1] > 24)
                return f;
            if (a[0] + a[3] > 40)
                return null;
            Chrome.Clear(f, a[0], a[1], a[3]);
            return f;
        }, 100);
    }

    /// <summary>START 0x4047 and 0x7E63 (x0, y0, x1, y1): the cells blanked to 0 on both pages (EGA: 0x7147 per page).
    /// The Client: <see cref="Chrome.Clear"/> per row (<see cref="TextWindow.ClearRect"/> in the cell model).</summary>
    [OracleFact]
    public void Box_blanks_match_0x4047_and_0x7E63()
    {
        Check("box", k =>
        {
            var a = Ints(k.GetProperty("args"));
            var f = Patterned(k.GetProperty("seed").GetInt32());
            for (int r = a[1]; r <= a[3]; r++)
                Chrome.Clear(f, a[0], r, a[2] - a[0] + 1);
            return f;
        }, 240);
    }

    /// <summary>
    /// START 0x3F10 (x0, y0, x1, y1, style): the ring one cell outside the box, corners symbol 0x114 + 3 · style, the
    /// left / right columns + 1, the top / bottom rows + 2. Every caller passes style 0 (the Client's only one); boxes
    /// whose ring leaves the screen are left out (the Client's callers never draw one).
    /// </summary>
    [OracleFact]
    public void Frame_matches_0x3F10()
    {
        Check("frame", k =>
        {
            var a = Ints(k.GetProperty("args"));
            if (a[4] != 0 || a[0] == 0 || a[1] == 0 || a[2] == 39 || a[3] == 24)
                return null;
            var f = Patterned(k.GetProperty("seed").GetInt32());
            Chrome.Box(f, a[0] - 1, a[1] - 1, a[2] + 1, a[3] + 1);
            return f;
        }, 100);
    }

    /// <summary>
    /// START 0x41F8 (x0, y0, x1, y1, style, colour, title): the inside blanked (0x4047), the frame (0x3F10), then a
    /// non-empty title (string[40]) through 0x76B6 at ((x0 + x1 − length) idiv 2, y0) in the colour. The Client draws
    /// its windows from the same pieces (<see cref="Chrome.Clear"/>, <see cref="Chrome.Box"/>, <see cref="Chrome.Text"/>).
    /// </summary>
    [OracleFact]
    public void Window_matches_0x41F8()
    {
        var font = Font();
        Check("window", k =>
        {
            var a = Ints(k.GetProperty("args"));
            string title = Str(k, "text");
            if (title.Length > 40)
                title = title[..40];
            var f = Patterned(k.GetProperty("seed").GetInt32());
            for (int r = a[1]; r <= a[3]; r++)
                Chrome.Clear(f, a[0], r, a[2] - a[0] + 1);
            Chrome.Box(f, a[0] - 1, a[1] - 1, a[2] + 1, a[3] + 1);
            int col = (a[0] + a[2] - title.Length) / 2;
            if (title.Length > 0 && col is >= 0 and <= 39)
                font.Draw(f, col * 8, a[1] * 8, title, (byte)a[5], 0);
            return f;
        }, 200);
    }

    /// <summary>Row 24 as the Client draws a bottom line: the row blank, the text cut to 40 at column 0 (ExploreScreen's
    /// DrawBottomLine / DrawKeyLine, <see cref="Chrome.Text"/> over the cleared row).</summary>
    private static IndexedFrame Row24(TextFont font, int seed, string text, byte colour)
    {
        var f = Patterned(seed);
        Chrome.Clear(f, 0, 24, 40);
        font.Draw(f, 0, 24 * 8, text.Length > 40 ? text[..40] : text, colour, 0);
        return f;
    }

    /// <summary>
    /// The row-24 lines. START 0x7C85 (colour, text): the row blanked, the text cut to 40 at column 0 in the colour, one
    /// key read (GetKey 0x89E9). START 0x7DF8 (text, colour) and 0x2233 (text; colour 10): the same line, then the
    /// game-speed delay 0x7E4E (Delay(DS:49E2 × 225)) with the line on screen, then the row blanked. The Client: the
    /// line over the cleared row for the length of <see cref="AmigaView.MessagePause(int, bool)"/> (DOS), nothing at
    /// speed 0 (the program's Delay(0) shows nothing either).
    /// </summary>
    [OracleFact]
    public void Row_24_lines_match_0x7C85_0x7DF8_and_0x2233()
    {
        var font = Font();
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.GetProperty("line").EnumerateArray())
        {
            n++;
            string kind = k.GetProperty("routine").GetString()!, text = Str(k, "text");
            int seed = k.GetProperty("seed").GetInt32(), speed = k.GetProperty("speed").GetInt32();
            byte colour = kind == "2233" ? TextWindow.ScriptColour : (byte)k.GetProperty("colour").GetInt32();
            var events = k.GetProperty("events").EnumerateArray().ToList();
            var line = Row24(font, seed, text, colour);
            if (kind == "7C85")
            {
                if (events.Count != 1 || events[0][0].GetString() != "k")
                    fails.Add($"{kind} case {n}: events {events.Count}");
                if (Diff(ProgramScreen(k), line) is { } d)
                    fails.Add($"{kind} case {n}: {d}");
                continue;
            }
            if (events.Count != 1 || events[0][0].GetString() != "d")
            {
                fails.Add($"{kind} case {n}: events {events.Count}");
                continue;
            }
            int ms = events[0][1].GetInt32();
            if (ms != (225 * speed & 0xFFFF))
                fails.Add($"{kind} case {n}: Delay {ms} at speed {speed}");
            if (speed <= 9 && AmigaView.MessagePause(speed, false) != TimeSpan.FromMilliseconds(ms))
                fails.Add($"{kind} case {n}: Client pause {AmigaView.MessagePause(speed, false)}, program {ms} ms");
            // The row during the Delay: every cell of row 24 as the Client's line.
            var cells = events[0][2].EnumerateArray().Select(c => Convert.FromHexString(c.GetString()!)).ToList();
            for (int c = 0; c < 40; c++)
                for (int j = 0; j < 8; j++)
                    for (int i = 0; i < 8; i++)
                        if (cells[c][j * 8 + i] != line[c * 8 + i, 192 + j])
                        {
                            fails.Add($"{kind} case {n}: row 24 cell {c} during the pause");
                            goto next;
                        }
            next:
            // After: row 24 blank, nothing else touched.
            var after = Patterned(seed);
            Chrome.Clear(after, 0, 24, 40);
            if (Diff(ProgramScreen(k), after) is { } d2)
                fails.Add($"{kind} case {n} after: {d2}");
        }
        Assert.True(n >= 240, $"{n} cases");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    /// <summary>START 0x7E4E: Delay(DS:49E2 × 225) ms (a 16-bit product), nothing drawn; the Client's DOS pause for the
    /// speeds the game sets (0–9) and Core's <see cref="EndGame.Pause"/> for every byte.</summary>
    [OracleFact]
    public void Game_speed_delay_matches_0x7E4E()
    {
        foreach (var s in Root.GetProperty("speed").EnumerateArray())
        {
            int speed = s[0].GetInt32();
            var delays = Ints(s[1]);
            Assert.Equal([(225 * speed) & 0xFFFF], delays);
            Assert.Equal(0, s[2].GetInt32());
            Assert.Equal(TimeSpan.FromMilliseconds(delays[0]), EndGame.Pause(speed));
            if (speed <= 9)
                Assert.Equal(TimeSpan.FromMilliseconds(delays[0]), AmigaView.MessagePause(speed, false));
        }
    }

    /// <summary>
    /// START 0x7CCF GetTime: h · 360000 + (m · 6000 mod 65536) + s · 100 + hundredths. The minutes' product keeps only
    /// its low word (0x7D02–0x7D0C: <c>mul</c>, then <c>xor dx, dx</c>), so from minute 11 the value is off and it drops
    /// back about 595 s at minutes 11, 22, 33, 44 and 55 (an original slip; docs/re/s64-lane-T.md question 1).
    /// <see cref="DosClock.GetTime"/> is the routine.
    /// </summary>
    [OracleFact]
    public void GetTime_matches_0x7CCF()
    {
        int wrapped = 0;
        foreach (var c in Root.GetProperty("clock").EnumerateArray())
        {
            var v = Ints(c);
            long want = (uint)c[4].GetInt64();
            Assert.Equal(want, DosClock.GetTime(v[0], v[1], v[2], v[3]));
            if (want != v[0] * 360000L + v[1] * 6000L + v[2] * 100L + v[3])
                wrapped++;
        }
        Assert.True(wrapped > 1000, $"{wrapped} readings off by the minutes' high word");
    }

    /// <summary>
    /// START 0x8AB2: KeyPressed, then one GetKey (0x89E9), which reads a key and, when it is not 0, reads on while
    /// KeyPressed: every waiting key is taken (the Client's <see cref="Input.ActionInput.Discard"/>). An extended key
    /// (0 first) is taken as its 0 alone: its scan code and the keys after it stay (docs/re/s64-lane-T.md question 2).
    /// Ctrl-S (0x13) read here toggles the sound state DS:5372 as anywhere GetKey reads it.
    /// </summary>
    [OracleFact]
    public void Key_poll_matches_0x8AB2()
    {
        int extended = 0, plain = 0;
        foreach (var p in Root.GetProperty("poll").EnumerateArray())
        {
            var keys = Ints(p.GetProperty("keys"));
            var left = Ints(p.GetProperty("left"));
            if (keys.Length > 0 && keys[0] == 0)
            {
                extended++;
                Assert.Equal(keys[1..], left);
            }
            else
            {
                plain++;
                Assert.Empty(left);
                // The Client: the same keys waiting, the fight start's read (FightKit.AiKey = TakeAiKey) leaves none.
                var map = new Dictionary<int, Microsoft.Xna.Framework.Input.Keys>
                {
                    [0x0D] = Microsoft.Xna.Framework.Input.Keys.Enter, [0x20] = Microsoft.Xna.Framework.Input.Keys.Space,
                    [0x41] = Microsoft.Xna.Framework.Input.Keys.A, [0x61] = Microsoft.Xna.Framework.Input.Keys.A,
                    [0x1B] = Microsoft.Xna.Framework.Input.Keys.Escape, [0x48] = Microsoft.Xna.Framework.Input.Keys.H,
                };
                var input = new Input.ActionInput(Input.InputBindings.Defaults());
                foreach (int key in keys.Where(map.ContainsKey))
                {
                    input.Update(new Microsoft.Xna.Framework.Input.KeyboardState(map[key]), default, default, TimeSpan.Zero, _ => null);
                    input.Update(default, default, default, TimeSpan.Zero, _ => null);
                }
                input.ReadingKeys(false);
                input.TakeAiKey();
                Assert.False(input.HasBuffered);
            }
        }
        Assert.True(extended > 3 && plain > 100, $"{extended} extended, {plain} plain");
    }
}
