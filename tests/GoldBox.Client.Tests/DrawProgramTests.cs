using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Client.Tests;

/// <summary>
/// START's picture primitives (segment 0464) run against the program: the fixture <c>program-v1.3/draw.json.gz</c>
/// (private, from <c>tools/scripts/por_draw_oracle.py</c>: unicorn with an EGA card model, EGA mode) holds generated
/// pictures and the off-screen buffer / EGA page the program left. Each section is redrawn here with the engine's own
/// drawing (<see cref="IndexedFrame.FillRect"/>, <see cref="IndexedFrame.DrawTile"/>, <see cref="CombatArt.Draw"/>,
/// <see cref="IndexedFrame.Blit"/>, the palette rules of <see cref="Intro.FlashRegister"/> and
/// <see cref="CombatScreen.SwapGrey"/>) from the same inputs and must give the same pixels.
/// </summary>
public class DrawProgramTests
{
    private const int W = 168;

    internal static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "draw.json.gz") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/draw.json.gz";
        }
    }

    private static JsonDocument? _doc;
    private static JsonElement Section(string name)
    {
        _doc ??= Load(File_!);
        return _doc.RootElement.GetProperty(name);
    }

    internal static JsonDocument Load(string path)
    {
        using var z = new System.IO.Compression.GZipStream(File.OpenRead(path), System.IO.Compression.CompressionMode.Decompress);
        return JsonDocument.Parse(z);
    }

    /// <summary>The oracle's background pattern.</summary>
    internal static IndexedFrame Background(int w, int h, int seed)
    {
        var f = new IndexedFrame(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                f[x, y] = (byte)((7 * x + 13 * y + 5 * seed + x * y % 11) & 15);
        return f;
    }

    internal static byte[] Hex(string s)
    {
        var b = new byte[s.Length];
        for (int i = 0; i < s.Length; i++)
            b[i] = (byte)Convert.ToInt32(s[i].ToString(), 16);
        return b;
    }

    internal static string Diff(byte[] want, byte[] got, int width)
    {
        if (want.Length != got.Length)
            return $"length {got.Length} vs {want.Length}";
        int n = 0, first = -1;
        for (int i = 0; i < want.Length; i++)
            if (want[i] != got[i])
            {
                n++;
                if (first < 0)
                    first = i;
            }
        return n == 0 ? "" : $"{n} px differ, first at {first % width},{first / width}: program {want[first]}, engine {got[first]}";
    }

    private static void Report(List<string> fails, int n, string what)
    {
        Assert.True(n > 0, $"no {what} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} {what} cases differ:\n" + string.Join("\n", fails.Take(12)));
    }

    /// <summary>The colour a 200-line EGA palette register shows for an INT 10h AX=1000h value (bit 4 = intensity).</summary>
    private static int Shown(int bh) => (bh & 7) | ((bh & 0x10) != 0 ? 8 : 0);

    [OracleFact]
    public void Palette_register_flash_0x704D_and_the_combat_palette_0x3081D_0x3083F_match_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Section("palette").EnumerateArray())
        {
            n++;
            var calls = k.GetProperty("int10").EnumerateArray().Select(c => c.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToList();
            string routine = k.GetProperty("routine").GetString()!;
            if (routine == "704D")
            {
                int reg = k.GetProperty("reg").GetInt32(), colour = k.GetProperty("colour").GetInt32();
                // The engine's model (the title's lightning, Intro.FlashRegister): palette register reg shows EGA colour c.
                if (calls.Count != 1 || calls[0][0] != 0x10 || calls[0][1] != 0x1000 || (calls[0][2] & 0xFF) != reg
                    || Shown(calls[0][2] >> 8) != colour)
                    fails.Add($"704D({reg},{colour}): {string.Join(" ", calls.Select(c => string.Join(",", c.Select(v => v.ToString("X")))))}");
                continue;
            }
            int mode = k.GetProperty("mode").GetInt32();
            // The program's palette after the calls, applied to a frame of every index.
            var map = Enumerable.Range(0, 16).ToArray();
            foreach (var c in calls)
                map[c[2] & 0xFF] = Shown(c[2] >> 8);
            var shown = new IndexedFrame(16, 1);
            for (int i = 0; i < 16; i++)
                shown[i, 0] = (byte)map[i];
            var engine = new IndexedFrame(16, 1);
            for (int i = 0; i < 16; i++)
                engine[i, 0] = (byte)i;
            // EGA (mode 1): the combat palette swaps 0 and 8 (0x3081D) and 0x3083F puts it back; the engine draws EGA only
            // and other modes make no call.
            if (routine == "3081D" && mode == 1)
                CombatScreen.SwapGrey(engine);
            if (mode != 1 && calls.Count != 0)
                fails.Add($"{routine} mode {mode}: {calls.Count} calls");
            string d = Diff(engine.Pixels, shown.Pixels, 16);
            if (d != "")
                fails.Add($"{routine} mode {mode}: {d}");
        }
        // The title's lightning as the engine draws it (IntroScreen.Recolour of index FlashRegister to each flash colour)
        // against the program's palette after 0x704D(FlashRegister, colour).
        int flashes = 0;
        foreach (var (colour, _) in Intro.Flash)
        {
            var k = Section("palette").EnumerateArray().First(c => c.GetProperty("routine").GetString() == "704D"
                && c.GetProperty("reg").GetInt32() == Intro.FlashRegister && c.GetProperty("colour").GetInt32() == colour);
            var call = k.GetProperty("int10")[0].EnumerateArray().Select(v => v.GetInt32()).ToArray();
            var program = new IndexedFrame(16, 1);
            var engine = new IndexedFrame(16, 1);
            for (int i = 0; i < 16; i++)
            {
                program[i, 0] = (byte)(i == (call[2] & 0xFF) ? Shown(call[2] >> 8) : i);
                engine[i, 0] = (byte)i;
            }
            IntroScreen.Recolour(engine, Intro.FlashRegister, colour);
            string d = Diff(program.Pixels, engine.Pixels, 16);
            if (d != "")
                fails.Add($"flash colour {colour}: {d}");
            flashes++;
        }
        Assert.Equal(Intro.Flash.Count, flashes);
        Report(fails, n, "palette");
    }

    [OracleFact]
    public void Buffer_rectangle_fill_0x6C72_matches_IndexedFrame_FillRect()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Section("fill").EnumerateArray())
        {
            n++;
            var f = Background(W, W, k.GetProperty("seed").GetInt32());
            int c = k.GetProperty("col").GetInt32(), r = k.GetProperty("row").GetInt32();
            f.FillRect(c * 8, r, k.GetProperty("w").GetInt32() * 8, k.GetProperty("h").GetInt32(),
                (byte)k.GetProperty("colour").GetInt32());
            string d = Diff(Hex(k.GetProperty("after").GetString()!), f.Pixels, W);
            if (d != "")
                fails.Add($"fill {c},{r}: {d}");
        }
        Report(fails, n, "fill");
    }

    private static CombatPicture Pic(int w8, int h, string px) => new(w8 * 8, h, Hex(px));

    [OracleFact]
    public void Picture_block_draw_0x53B1_matches_CombatArt_Draw_clipped_to_the_buffer()
    {
        var fails = new List<string>();
        int n = 0, saved = 0;
        foreach (var k in Section("block").EnumerateArray())
        {
            n++;
            int w8 = k.GetProperty("w8").GetInt32(), h = k.GetProperty("h").GetInt32();
            int x = k.GetProperty("x").GetInt32(), y = k.GetProperty("y").GetInt32();
            int flags = k.GetProperty("flags").GetInt32();
            bool masked = (flags & 1) != 0 && k.GetProperty("maskload").GetBoolean();
            var items = k.GetProperty("items").EnumerateArray().Select(i => i.GetString()!).ToArray();
            var pic = Pic(w8, h, items[k.GetProperty("item").GetInt32()]);
            var before = Background(W, W, k.GetProperty("seed").GetInt32());
            var f = Background(W, W, k.GetProperty("seed").GetInt32());
            CombatArt.Draw(f, pic, x * 8, y * 8, mirror: false, (0, 0, W, W), opaque: !masked);
            int r0 = k.GetProperty("r0").GetInt32(), r1 = k.GetProperty("r1").GetInt32();
            string tag = $"block {w8 * 8}x{h} at {x},{y} flags {flags}";
            if (k.GetProperty("other_rows_changed").GetBoolean())
                fails.Add($"{tag}: the program changed rows outside {r0}..{r1}");
            if (r1 > r0)
            {
                string d = Diff(Hex(k.GetProperty("rows").GetString()!), f.Pixels[(r0 * W)..(r1 * W)], W);
                if (d != "")
                    fails.Add($"{tag}: {d}");
            }
            // Bit 2: the background under the picture saved into the 24 x 24 scratch record DS:4A24 (EGA plane bytes, the
            // picture's row stride) before drawing; compared where the picture lies wholly inside the buffer.
            if ((flags & 4) != 0 && x >= 0 && y >= 0 && x + w8 <= 21 && y * 8 + h <= W)
            {
                saved++;
                var planes = Section("planes").EnumerateArray().Select(p => p.GetInt32()).ToArray();
                var raw = Convert.FromHexString(k.GetProperty("scratch").GetString()!);
                for (int r = 0; r < h; r++)
                    for (int c = 0; c < w8 * 8; c++)
                    {
                        int g = (r * w8 + c / 8) * 4, v = 0;
                        for (int p = 0; p < 4; p++)
                            if ((raw[g + p] & (0x80 >> (c % 8))) != 0)
                                v |= planes[p];
                        if (v != before[x * 8 + c, y * 8 + r])
                        {
                            fails.Add($"{tag}: saved background {c},{r} = {v}, buffer had {before[x * 8 + c, y * 8 + r]}");
                            r = h;
                            break;
                        }
                    }
            }
        }
        Assert.True(saved > 10, $"only {saved} background saves");
        Report(fails, n, "block");
    }

    [OracleFact]
    public void Mirrored_picture_copy_0x5C07_matches_CombatArt_Draw_mirrored()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Section("mirror").EnumerateArray())
        {
            n++;
            int w8 = k.GetProperty("w8").GetInt32(), h = k.GetProperty("h").GetInt32();
            var src = Pic(w8, h, k.GetProperty("pixels").GetString()!);
            var f = new IndexedFrame(w8 * 8, h);
            CombatArt.Draw(f, src, 0, 0, mirror: true, (0, 0, w8 * 8, h), opaque: true);
            string d = Diff(Hex(k.GetProperty("after").GetString()!), f.Pixels, w8 * 8);
            if (d != "")
                fails.Add($"mirror {w8 * 8}x{h}: {d}");
            // The mask follows the pixels: see-through (1) where the mirrored pixel is colour 0.
            string mask = k.GetProperty("mask").GetString()!;
            if (k.GetProperty("maskload").GetBoolean())
            {
                var want = string.Concat(f.Pixels.Select(p => p == 0 ? '1' : '0'));
                if (mask != want)
                    fails.Add($"mirror {w8 * 8}x{h}: mask differs");
            }
            else if (mask != "")
                fails.Add($"mirror {w8 * 8}x{h}: a mask with none loaded");
        }
        Report(fails, n, "mirror");
    }

    [OracleFact]
    public void Masked_piece_draw_0x4F14_matches_IndexedFrame_DrawTile()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Section("piece").EnumerateArray())
        {
            n++;
            var items = k.GetProperty("items").EnumerateArray().Select(i => Hex(i.GetString()!)).ToArray();
            var f = Background(W, W, k.GetProperty("seed").GetInt32());
            int col = k.GetProperty("col").GetInt32(), row = k.GetProperty("row").GetInt32();
            bool masked = k.GetProperty("flag").GetInt32() == 1 && k.GetProperty("maskload").GetBoolean();
            f.DrawTile(col * 8, row * 8, items[k.GetProperty("item").GetInt32()], masked);
            string d = Diff(Hex(k.GetProperty("after").GetString()!), f.Pixels, W);
            if (d != "")
                fails.Add($"piece {col},{row} masked {masked}: {d}");
        }
        Report(fails, n, "piece");
    }

    [OracleFact]
    public void Screen_cell_draw_0x5F91_matches_an_opaque_draw_on_the_screen()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Section("cell").EnumerateArray())
        {
            n++;
            int w8 = k.GetProperty("w8").GetInt32(), h = k.GetProperty("h").GetInt32();
            int x = k.GetProperty("x").GetInt32(), y = k.GetProperty("y").GetInt32();
            var f = Background(320, 200, k.GetProperty("seed").GetInt32());
            CombatArt.Draw(f, Pic(w8, h, k.GetProperty("items")[0].GetString()!), x * 8, y * 8, mirror: false,
                (0, 0, 320, 200), opaque: true);
            string d = Diff(Hex(k.GetProperty("screen").GetString()!), f.Pixels, 320);
            if (d != "")
                fails.Add($"cell {w8 * 8}x{h} at {x},{y}: {d}");
        }
        Report(fails, n, "cell");
    }

    [OracleFact]
    public void Buffer_flush_0x6192_shows_the_composed_window_at_cell_1_1()
    {
        var fails = new List<string>();
        int n = 0, drawn = 0;
        foreach (var k in Section("flush").EnumerateArray())
        {
            n++;
            var screen = Background(320, 200, k.GetProperty("seed").GetInt32());
            var window = new IndexedFrame(W, W);
            window.Blit(screen, 8, 8, W, W, 0, 0);
            foreach (var d in k.GetProperty("draws").EnumerateArray())
            {
                drawn++;
                if (d.GetProperty("kind").GetString() == "fill")
                    window.FillRect(d.GetProperty("col").GetInt32() * 8, d.GetProperty("row").GetInt32(),
                        d.GetProperty("w").GetInt32() * 8, d.GetProperty("h").GetInt32(), (byte)d.GetProperty("colour").GetInt32());
                else
                    CombatArt.Draw(window, Pic(d.GetProperty("w8").GetInt32(), d.GetProperty("h").GetInt32(),
                            d.GetProperty("pixels").GetString()!), d.GetProperty("x").GetInt32() * 8,
                        d.GetProperty("y").GetInt32() * 8, mirror: false, (0, 0, W, W), opaque: d.GetProperty("flags").GetInt32() == 0);
            }
            screen.Blit(window, 0, 0, W, W, 8, 8);
            string diff = Diff(Hex(k.GetProperty("screen").GetString()!), screen.Pixels, 320);
            if (diff != "")
                fails.Add($"flush {n}: {diff}");
            if (k.GetProperty("dirty_after").GetArrayLength() != 0)
                fails.Add($"flush {n}: dirty rows left");
        }
        Assert.True(drawn > 50, $"only {drawn} draws");
        Report(fails, n, "flush");
    }
}
