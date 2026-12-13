using System.Security.Cryptography;
using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's text drawing in VGA (docs/re/pod-art.md section 8) against the program (fixture
/// <c>pod/program-v1.10/text.json</c>, <c>tools/scripts/pod_text_oracle.py</c>) and DOSBox-X (the welcome frames).
/// </summary>
public sealed class PodTextTests
{
    private static string Path_(params string[] parts)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", "pod", .. parts]);
            if (File.Exists(p))
                return p;
        }
        throw new FileNotFoundException(string.Join("/", parts));
    }

    private static readonly Lazy<JsonElement> Oracle =
        new(() => JsonDocument.Parse(File.ReadAllText(Path_("program-v1.10", "text.json"))).RootElement);

    /// <summary>Records the calls as the oracle logs them; stops (as the oracle) at a glyph limit.</summary>
    private sealed class Log(int limit = int.MaxValue) : IPodTextOut
    {
        public sealed class Stop : Exception;
        public List<int[]> Events { get; } = [];
        private int _glyphs;
        public void Glyph(int col, int row, byte ch, int count, byte bg, byte fg, bool upper)
        {
            Events.Add(['g', col & 0xFF, row & 0xFF, ch, count, bg, fg, upper ? 1 : 0]);
            if (++_glyphs >= limit)
                throw new Stop();
        }
        public void Clear(int x0, int y0, int x1, int y1) => Events.Add(['c', x0, y0, x1, y1]);
        public void ClearBox(int x0, int y0, int x1, int y1) => Events.Add(['b', x0 & 0xFF, y0 & 0xFF, x1, y1 & 0xFF]);
        public void PagePrompt() => Events.Add(['p']);
        public void Delay(int ms) => Events.Add(['d', ms]);
    }

    private static List<int[]> Events(JsonElement log) => [.. log.EnumerateArray().Select(e =>
        e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString()![0] : v.GetInt32()).ToArray())];

    private static void Same(List<int[]> want, List<int[]> got, string what)
    {
        Assert.True(want.Count == got.Count, $"{what}: {got.Count} events, the program {want.Count}");
        for (int i = 0; i < want.Count; i++)
            Assert.True(want[i].SequenceEqual(got[i]), $"{what}: event {i}: [{string.Join(",", got[i])}], the program [{string.Join(",", want[i])}]");
    }


    /// <summary>A player that draws PRINT / PRINTCLR and the horizontal menu as the program does, into a VGA screen.</summary>
    private sealed class DrawingPlayer(PodGame Game, PodText Text) : IPodPlayer
    {
        public PodGame? G { get; set; } = Game;
        public List<string> Log { get; } = [];
        public int Menus { get; private set; }
        public void Print(string text, bool clearFirst)
        {
            // tpov_0040:09e9: PRINT (0x11) keeps the cursor, PRINTCLR sets it to (1, 17) and clears; typing on.
            Log.Add("print");
            if (Menus > 0)
                return; // the frame was taken at the first menu
            if (!clearFirst)
                Text.Print(1, 17, 38, 22, PodText.PrintColour(G!.Memory.PodGlobals[0x38]), 0, false, text);
            else
            {
                Text.Column = 1;
                Text.Row = 17;
                Text.Print(1, 17, 38, 22, PodText.PrintColour(G!.Memory.PodGlobals[0x38]), 0, true, text);
            }
        }
        public void PrintReturn() { }
        public void ClearText() => Log.Add("clear");
        public void Pause(int milliseconds) { }
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            Log.Add("menu " + items.Count);
            if (Menus++ == 0)
            {
                var line = PodText.Bytes(string.Join(" ", items));
                Text.MenuLine(line, 0, PodText.MenuRow(line), PodText.MenuRanges(line, out _), 0);
            }
            return 1;
        }
        public int InputNumber() => 0;
        public string InputString() => " ";
        public void WaitKey() { }
        public int? PickMember(string prompt) => 0;
        public void Refused(string what) { }
    }

    private static (int[] Px, byte[] Rgb) Frame(string name)
    {
        var bytes = File.ReadAllBytes(Path_("dosbox-v1.10", "view", name + ".png"));
        var (w, h, px) = IndexedPng.Decode(bytes);
        Assert.Equal((320, 200), (w, h));
        return ([.. px], IndexedPng.Palette(bytes)!);
    }

    private static int Diff((int[] Px, byte[] Rgb) frame, IndexedFrame f, VgaPalette dac, int x0, int y0, int w, int h)
    {
        int diff = 0;
        for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++)
            {
                var c = dac.Colour(f[x, y]);
                int k = frame.Px[y * 320 + x];
                if (c != (frame.Rgb[3 * k], frame.Rgb[3 * k + 1], frame.Rgb[3 * k + 2]))
                    diff++;
            }
        return diff;
    }

    /// <summary>
    /// Slot A's welcome as the program draws it in VGA, against DOSBox-X (<c>welcome_a</c>): script 16's PRINT through
    /// PoD <c>root:4c88</c> in the colour of global byte 0x38 on 0 in the box (1, 17)–(38, 22), the glyphs from the font
    /// <c>8X8D0</c> 201 (<c>root:5996</c>), and its YES / NO menu through <c>tpov_0108:0135</c> / <c>:025a</c> on row 24
    /// (the first entry lit): 0 of the 38 × 6 cells' pixels and 0 of row 24's differ, in VGA and in EGA
    /// (<c>ega_welcome</c>).
    /// </summary>
    [PodFact]
    public void The_welcome_text_matches_dosbox()
    {
        var font = PodArtFiles.Open(PodData.Dir!, "8X8D0")!.Block(201)!;
        var screen = new IndexedFrame(320, 200);
        var text = new PodText(new PodTextScreen(screen, font));
        var player = new DrawingPlayer(null!, text);
        var content = GameModule.OpenContent(PodGameTests.Module());
        var game = new PodGame(content, player, 1);
        player.G = game;
        game.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
        game.Begin();
        Assert.Equal(1, player.Menus);
        var dac = VgaPalette.WithEga();
        var frame = Frame("welcome_a");
        Assert.Equal(0, Diff(frame, screen, dac, 8, 136, 304, 48));
        Assert.Equal(0, Diff(frame, screen, dac, 0, 192, 320, 8));
        // EGA mode (the glyph routine's EGA branch root:5827): the same cells (frame ega_welcome).
        var ega = Frame("ega_welcome");
        Assert.Equal(0, Diff(ega, screen, dac, 8, 136, 304, 48));
        Assert.Equal(0, Diff(ega, screen, dac, 0, 192, 320, 8));
    }

    /// <summary>
    /// PoD <c>root:49cf</c> with its VGA pixel loop <c>root:5996</c>: 150 random calls (columns and rows past the screen,
    /// counts 0–5, upper-case flag, all 256 characters) on a random font; the 64,000-byte screen after each equals the
    /// program's (SHA-256).
    /// </summary>
    [PodFact]
    public void The_glyph_draw_is_the_programs()
    {
        var font = Convert.FromHexString(Oracle.Value.GetProperty("font").GetString()!);
        int n = 0;
        foreach (var c in Oracle.Value.GetProperty("glyphs").EnumerateArray())
        {
            var a = c.GetProperty("args").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            // pushed: column, row, foreground, background, count, character, flag
            var screen = Enumerable.Repeat((byte)0xEE, 64000).ToArray();
            PodText.DrawGlyph(screen, font, a[0], a[1], (byte)a[5], a[4], (byte)a[3], (byte)a[2], a[6] != 0);
            Assert.Equal(c.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(screen)));
            n++;
        }
        Assert.Equal(150, n);
    }

    /// <summary>
    /// PoD <c>root:4c88</c> (with <c>:4bd3</c>, <c>:4c4e</c>) on 403 cases: every glyph, clear, page prompt and Delay in
    /// order and the cursor after; the 44 that hang in the program (a word ending at character 255, a box with x1 &lt; x0)
    /// hang here too with <see cref="PodText.OriginalWordEndHang"/> on, and with it off a 255-character text ends.
    /// </summary>
    [PodFact]
    public void The_print_is_the_programs()
    {
        int hung = 0, n = 0;
        foreach (var c in Oracle.Value.GetProperty("print").EnumerateArray())
        {
            var box = c.GetProperty("box").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            var cur = c.GetProperty("cursor").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            var text = Convert.FromHexString(c.GetProperty("text").GetString()!);
            var want = Events(c.GetProperty("events"));
            bool programHung = c.GetProperty("hung").GetBoolean();
            var log = new Log(programHung ? text.Length + 600 : int.MaxValue);
            bool hang = false;
            var t = new PodText(log)
            {
                Column = (byte)cur[0], Row = (byte)cur[1], Typing = c.GetProperty("typing").GetInt32() != 0,
                Speed = (byte)c.GetProperty("speed").GetInt32(), OriginalWordEndHang = true, Hang = () => hang = true,
            };
            try
            {
                t.Print(box[0], box[1], box[2], box[3], (byte)c.GetProperty("fg").GetInt32(), (byte)c.GetProperty("bg").GetInt32(),
                    c.GetProperty("clear").GetInt32() != 0, text);
            }
            catch (Log.Stop)
            {
                hang = true;
            }
            Same(want, log.Events, $"case {n}");
            Assert.Equal(programHung, hang);
            if (programHung)
                hung++;
            else
                Assert.Equal(c.GetProperty("after").EnumerateArray().Select(v => v.GetInt32()), [t.Column, t.Row]);
            n++;
        }
        Assert.Equal((403, 44), (n, hung));
        // Fixed (OriginalWordEndHang off): the 255-character text ends, every character drawn once.
        var fixedLog = new Log();
        var f = new PodText(fixedLog) { Column = 1, Row = 17 };
        f.Print(1, 17, 38, 22, 10, 0, true, ("LONG TEST TEXT FOR THE PRINT " + string.Concat(Enumerable.Repeat("LONG TEST TEXT FOR THE PRINT ", 8)))[..255]);
        Assert.InRange(fixedLog.Events.Count(e => e[0] == 'g'), 200, 255);
    }

    /// <summary>PoD <c>root:4b44</c>: 100 random strings at random cells, every glyph in order.</summary>
    [PodFact]
    public void The_string_draw_is_the_programs()
    {
        foreach (var c in Oracle.Value.GetProperty("strings").EnumerateArray())
        {
            var log = new Log();
            new PodText(log).String(c.GetProperty("col").GetInt32(), c.GetProperty("row").GetInt32(), (byte)c.GetProperty("fg").GetInt32(),
                (byte)c.GetProperty("bg").GetInt32(), Convert.FromHexString(c.GetProperty("text").GetString()!));
            Same(Events(c.GetProperty("events")), log.Events, "string");
        }
    }

    /// <summary>
    /// PoD <c>tpov_0108:025a</c> on 150 made-up menu lines ('@' row breaks, cut lines, lit colour 0, columns and rows):
    /// every glyph (colours, the lit entry) and CLEARBOX in order; and the range builder <c>tpov_0108:0135</c> on each
    /// line (every entry's first and last, the count, the '@' entry).
    /// </summary>
    [PodFact]
    public void The_menu_line_is_the_programs()
    {
        int n = 0;
        foreach (var c in Oracle.Value.GetProperty("menus").EnumerateArray())
        {
            var log = new Log();
            var ranges = c.GetProperty("ranges").EnumerateArray().Select(r => (r[0].GetInt32(), r[1].GetInt32())).ToList();
            new PodText(log).MenuLine(Convert.FromHexString(c.GetProperty("line").GetString()!), c.GetProperty("col").GetInt32(),
                c.GetProperty("row").GetInt32(), ranges, c.GetProperty("current").GetInt32(), (byte)c.GetProperty("normal").GetInt32(),
                (byte)c.GetProperty("lit").GetInt32());
            var line = Convert.FromHexString(c.GetProperty("line").GetString()!);
            Same(Events(c.GetProperty("events")), log.Events, $"menu {n}");
            // tpov_0108:0135 on the same line
            var built = PodText.MenuRanges(line, out int breakEntry);
            Assert.Equal(c.GetProperty("count").GetInt32(), built.Count);
            Assert.Equal(c.GetProperty("built").EnumerateArray().Select(r => (r[0].GetInt32(), r[1].GetInt32())), built);
            Assert.Equal(c.GetProperty("breakEntry").GetInt32(), breakEntry);
            n++;
        }
        Assert.Equal(150, n);
    }

    /// <summary>
    /// PoD <c>root:5715</c>, the page prompt, run whole (the key read answering Return): row 24 blanked (40 spaces, 0 on
    /// 0), the prompt DS:0E12 in 0 on 15 (inverse), row 24 cleared; the prompt's characters from the program here.
    /// </summary>
    [PodFact]
    public void The_page_prompt_is_the_programs()
    {
        var page = Oracle.Value.GetProperty("page");
        var prompt = PodProgram.Open(PodData.Dir!)!.Program.PascalString(0x0E12)!;
        Assert.Equal(page.GetProperty("promptLength").GetInt32(), prompt.Length);
        var log = new Log();
        PodText.PagePrompt(log, PodText.Bytes(prompt), null);
        // the oracle keeps the prompt's characters out of the fixture (stored as 0)
        foreach (var e in log.Events.Where(e => e[0] == 'g' && e[4] == 1))
            e[3] = 0;
        Same(Events(page.GetProperty("events")), log.Events, "page");
    }
}
