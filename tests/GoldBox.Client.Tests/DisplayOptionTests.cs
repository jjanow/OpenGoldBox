using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Tests;

/// <summary>
/// Lane I's DISPLAY options: SCALING (<see cref="FrameScaling"/>, off = the whole-multiple sharp scale) and FONT
/// (<see cref="ReadableFont"/>, off = the game's glyphs); both off by default, saved, reached on the OPTIONS page.
/// </summary>
public class DisplayOptionTests
{
    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static void Click(IScreen s, ActionInput input, int row)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (s.MapClick(new ScreenClick(40, row * 8 + 4, false)) is { } a)
            input.Inject(a);
        s.Update(input);
    }

    [Fact]
    public void Both_are_off_by_default_and_remembered()
    {
        var settings = new ClientSettings();
        Assert.Equal(FrameScaling.Original, settings.ScalingChoice);
        Assert.False(settings.ReadableFont);
        settings.ScalingChoice = FrameScaling.Scale3x;
        settings.ReadableFont = true;
        var back = ClientSettings.FromJson(settings.ToJson());
        Assert.Equal((FrameScaling.Scale3x, true), (back.ScalingChoice, back.ReadableFont));
        Assert.Equal(FrameScaling.Original, ClientSettings.FromJson("""{ "Scaling": "blurry" }""").ScalingChoice);
    }

    [Fact]
    public void The_options_page_steps_scaling_and_font_with_keys_pad_and_mouse()
    {
        var settings = new ClientSettings();
        var scalings = new List<FrameScaling>();
        var fonts = new List<bool>();
        int saves = 0;
        var scaling = SettingToggle.Scaling(settings, scalings.Add, () => saves++);
        var font = SettingToggle.Font(settings, fonts.Add, () => saves++);
        Assert.Equal(("SCALING: ORIGINAL", "FONT: ORIGINAL"), (scaling.Row, font.Row));
        Assert.All(scaling.Help.Concat(font.Help), h => Assert.True(h.Length <= 37, h));
        var screen = new OptionsScreen(new TextFont(new byte[177 * 8]), new Host(), [new OptionGroup("DISPLAY", [scaling, font])]);
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.MenuRight);                // FILL
        Press(screen, input, GameAction.Confirm);                  // SMOOTH
        Press(screen, input, GameAction.MenuLeft);                 // FILL
        Assert.Equal([FrameScaling.Fill, FrameScaling.Smooth, FrameScaling.Fill], scalings);
        Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.Confirm);
        Assert.Equal("FONT: READABLE", font.Row);
        // Rows: DISPLAY 3, SCALING 4, FONT 5.
        Click(screen, input, 5);
        Click(screen, input, 4);
        Assert.Equal([true, false], fonts);
        Assert.Equal((FrameScaling.Smooth, false, 6), (settings.ScalingChoice, settings.ReadableFont, saves));
        Assert.Equal(["ORIGINAL", "FILL", "SMOOTH", "SCALE2X", "SCALE3X"], Enum.GetValues<FrameScaling>().Select(FrameScalers.Label));
    }

    [Theory]
    // Original: whole multiples, centred (as the Client always drew it); 4:3 on a 240-row basis.
    [InlineData(FrameScaling.Original, 1000, 700, 200, 20, 50, 960, 600)]
    [InlineData(FrameScaling.Original, 1000, 700, 240, 180, 110, 640, 480)]
    [InlineData(FrameScaling.Original, 100, 100, 200, -110, -50, 320, 200)]
    // The others: the largest size with the aspect kept.
    [InlineData(FrameScaling.Fill, 1000, 700, 200, 0, 37, 1000, 625)]
    [InlineData(FrameScaling.Smooth, 1000, 500, 200, 100, 0, 800, 500)]
    [InlineData(FrameScaling.Scale2x, 1000, 900, 240, 0, 75, 1000, 750)]
    public void The_frame_is_placed_by_the_scaling(FrameScaling s, int vw, int vh, int h, int x0, int y0, int w0, int h0) =>
        Assert.Equal((x0, y0, w0, h0), FrameScalers.Place(s, vw, vh, 320, h));

    [Fact]
    public void Only_the_scalers_filter_and_change_the_texture_size()
    {
        Assert.Equal([1, 1, 1, 2, 3], Enum.GetValues<FrameScaling>().Select(FrameScalers.Factor));
        Assert.Equal([false, false, true, true, true], Enum.GetValues<FrameScaling>().Select(FrameScalers.Filtered));
    }

    /// <summary>Scale2x: a diagonal edge gets its corner cells filled, flat areas and lone pixels stay as they were.</summary>
    [Fact]
    public void Scale2x_rounds_a_diagonal_and_keeps_flat_areas()
    {
        byte[] src =
        [
            1, 0, 0,
            1, 1, 0,
            1, 1, 1,
        ];
        var dst = new byte[36];
        FrameScalers.Scale2x(src, 3, 3, dst);
        // Centre pixel (1, 1) = 1: B (up) = 0, D (left) = 1, F (right) = 0, H (down) = 1; B ≠ H and D ≠ F.
        // Top-left: D = B? no (1 ≠ 0) → 1; top-right: B = F (0 = 0) → 0; bottom-left: D = H → 1; bottom-right: H = F? no → 1.
        Assert.Equal([1, 0, 1, 1], new[] { dst[2 * 6 + 2], dst[2 * 6 + 3], dst[3 * 6 + 2], dst[3 * 6 + 3] });
        var flat = new byte[16];
        Array.Fill(flat, (byte)7);
        var big = new byte[64];
        FrameScalers.Scale2x(flat, 4, 4, big);
        Assert.All(big, b => Assert.Equal(7, b));
        byte[] lone = [0, 0, 0, 0, 5, 0, 0, 0, 0];
        FrameScalers.Scale2x(lone, 3, 3, dst);
        Assert.Equal(4, dst.Count(b => b == 5));               // a lone pixel stays a 2×2 square
    }

    [Fact]
    public void Scale3x_keeps_the_centre_and_uses_only_the_frames_indices()
    {
        byte[] src =
        [
            1, 0, 0,
            1, 1, 0,
            1, 1, 1,
        ];
        var dst = new byte[81];
        FrameScalers.Scale3x(src, 3, 3, dst);
        for (int y = 0; y < 3; y++)
            for (int x = 0; x < 3; x++)
                Assert.Equal(src[y * 3 + x], dst[(3 * y + 1) * 9 + 3 * x + 1]);
        // The centre pixel's top-right corner follows B = F (both 0); its bottom-left stays 1.
        Assert.Equal(0, dst[3 * 9 + 5]);
        Assert.Equal(1, dst[5 * 9 + 3]);
        Assert.All(dst, b => Assert.Contains(b, src));
    }

    [Fact]
    public void The_readable_font_replaces_letters_digits_and_punctuation_only()
    {
        var game = new byte[177 * 8];
        Array.Fill(game, (byte)0xFF);                            // every game glyph a full block
        var font = new TextFont(game);
        var f = new IndexedFrame(320, 200);
        font.Draw(f, 0, 0, "A%@" + TextFont.RawGlyph(1), 15);
        Assert.Equal(64 * 4, f.Pixels.Count(p => p == 15));     // off: four blocks
        font.Readable = ReadableFont.Instance;
        f.Clear(0);
        font.Draw(f, 0, 0, "A%@" + TextFont.RawGlyph(1), 15);
        // 'A' from the readable font (column 7 empty, row 7 empty); '%', '@' and the raw glyph keep the game's blocks.
        for (int y = 0; y < 8; y++)
            Assert.Equal(0, f[7, y]);
        Assert.Equal(0, f[0, 7]);
        Assert.Equal(15, f[2, 0]);
        Assert.Equal(64 * 3, Enumerable.Range(8, 24).Sum(x => Enumerable.Range(0, 8).Count(y => f[x, y] == 15)));
        // Lower case is drawn as the capital through the game font's path (UpCase).
        var g = new IndexedFrame(320, 200);
        font.Draw(g, 0, 0, "a", 15);
        Assert.Equal(Enumerable.Range(0, 64).Select(i => f[i % 8, i / 8]), Enumerable.Range(0, 64).Select(i => g[i % 8, i / 8]));
    }

    [Fact]
    public void The_amiga_face_draws_the_readable_glyphs_in_both_passes()
    {
        var face = new TextFont.TwoPassFace(Enumerable.Repeat((byte)0xFF, 256 * 8).ToArray(), [3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3],
            [4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4]);
        var font = new TextFont(new byte[177 * 8]) { Face = face, Readable = ReadableFont.Instance };
        var f = new IndexedFrame(320, 200);
        font.Draw(f, 0, 0, "I~", 10);
        // 'I' (readable): row 0 is columns 2–5 in the pen, then the second pass one pixel right in the next pen.
        Assert.Equal((0, 3, 4, 4, 0), (f[1, 0], f[2, 0], f[3, 0], f[6, 0], f[7, 0]));
        Assert.Equal((0, 3, 4, 0), (f[2, 1], f[3, 1], f[5, 1], f[6, 1])); // rows 1–5: the stem (columns 3–4) and its shadow
        // Lower case draws the same capital (the Amiga font's lower-case codes are capitals too).
        var g = new IndexedFrame(320, 200);
        font.Draw(g, 0, 0, "i", 10);
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                Assert.Equal(f[x, y], g[x, y]);
        // '~' is not in the readable font: the face's own (here a full block) in both passes.
        Assert.Equal(3, f[8, 4]);
    }

    [Fact]
    public void The_readable_font_has_the_documented_characters()
    {
        string have = new([.. Enumerable.Range(32, 96).Select(c => (char)c).Where(ReadableFont.Instance.Has)]);
        Assert.Equal(" !\"#$&'()*+,-./0123456789:;<=>?ABCDEFGHIJKLMNOPQRSTUVWXYZ", have);
    }
}
