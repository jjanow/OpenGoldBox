using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Tests;

/// <summary>
/// DISPLAY: SHRINK TO FIT (docs/info-panels.md "Placement", s77 decision 5): off = the s76 layout exactly (a side panel
/// with no room at the frame's own scale is left out); on = frame and panels scaled down together until every panel
/// switched on fits, under each scaling and the 4:3 stretch.
/// </summary>
public class ShrinkToFitTests
{
    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static readonly (int W, int H)[] Hud = [(128, 200)], Map = [(200, 200)], Both = [(128, 200), (200, 200)];

    /// <summary>The s76 layout as GoldBoxGame.Draw computed it, kept verbatim as the off reference.</summary>
    private static GoldBoxGame.ScreenLayout S76(FrameScaling scaling, int vw, int vh, int frameH, (int W, int H)[] panels)
    {
        var (scale, shown) = GoldBoxGame.PanelLayout(vw, vh, frameH, [.. panels.Select(p => p.W)]);
        var pictures = panels.Take(shown).ToList();
        int panelsWidth = pictures.Sum(p => p.W) * scale;
        var (left, top, w, h) = FrameScalers.Place(scaling, vw - panelsWidth, vh, 320, frameH);
        var rects = new List<(int, int, int, int)>();
        int x = left + w;
        foreach (var p in pictures)
        {
            rects.Add((x, top, p.W * scale, p.H * h / 200));
            x += p.W * scale;
        }
        return new GoldBoxGame.ScreenLayout((left, top, w, h), rects);
    }

    private static readonly int[] Widths = [200, 320, 448, 640, 647, 648, 960, 1024, 1280, 1343, 1344, 1366, 1600, 1920, 1944, 2560];
    private static readonly int[] Heights = [100, 200, 240, 400, 480, 600, 720, 768, 800, 1080, 1440];

    public static IEnumerable<object[]> Sweep()
    {
        foreach (var s in Enum.GetValues<FrameScaling>())
            foreach (int fh in new[] { 200, 240 })
                yield return [s, fh];
    }

    [Theory]
    [MemberData(nameof(Sweep))]
    public void Off_is_the_s76_layout_for_every_window_panel_set_and_scaling(FrameScaling s, int frameH)
    {
        foreach (int vw in Widths)
            foreach (int vh in Heights)
                foreach (var set in new[] { Array.Empty<(int, int)>(), Hud, Map, Both })
                {
                    var want = S76(s, vw, vh, frameH, set);
                    var off = GoldBoxGame.Layout(s, false, vw, vh, frameH, set);
                    Assert.Equal(want.Frame, off.Frame);
                    Assert.Equal(want.Panels, off.Panels);
                    // On changes nothing where the off rule already shows every panel.
                    if (want.Panels.Count == set.Length)
                    {
                        var on = GoldBoxGame.Layout(s, true, vw, vh, frameH, set);
                        Assert.Equal(want.Frame, on.Frame);
                        Assert.Equal(want.Panels, on.Panels);
                    }
                }
    }

    [Theory]
    [MemberData(nameof(Sweep))]
    public void On_shows_every_panel_inside_the_window_side_by_side(FrameScaling s, int frameH)
    {
        foreach (int vw in Widths)
            foreach (int vh in Heights)
                foreach (var set in new[] { Hud, Map, Both })
                {
                    var on = GoldBoxGame.Layout(s, true, vw, vh, frameH, set);
                    // Original never goes below one window pixel a frame pixel: a window under the group at 1× keeps
                    // the off rule.
                    if (s == FrameScaling.Sharp && (vw < 320 + set.Sum(p => p.W) || vh < frameH))
                    {
                        Assert.Equal(S76(s, vw, vh, frameH, set).Panels, on.Panels);
                        continue;
                    }
                    Assert.Equal(set.Length, on.Panels.Count);
                    var f = on.Frame;
                    Assert.True(f.X >= 0 && f.Y >= 0 && f.Y + f.H <= vh, $"{s} {vw}x{vh}: frame {f}");
                    int x = f.X + f.W;
                    for (int i = 0; i < set.Length; i++)
                    {
                        var p = on.Panels[i];
                        Assert.Equal((x, f.Y, set[i].H * f.H / 200), (p.X, p.Y, p.H));
                        x += p.W;
                    }
                    Assert.True(x <= vw, $"{s} {vw}x{vh}: right edge {x}");
                    // Centred: the two margins differ by at most a pixel.
                    Assert.InRange(vw - x - f.X, 0, 1);
                    // Never larger than the frame alone would be drawn.
                    Assert.True(f.H <= FrameScalers.Place(s, vw, vh, 320, frameH).H);
                }
    }

    [Theory]
    // Original: frame and panels at one whole multiple. 1920 × 1080: alone scale 5, the strip has no room (off drops
    // it); on: 448 × 4 = 1792 across, 800 rows, centred.
    [InlineData(FrameScaling.Sharp, 1920, 1080, 200, 1, 64, 140, 1280, 800, 512)]
    // Both panels at 1920 × 1080: 648 × 2 = 1296 (scale 2, 400 rows).
    [InlineData(FrameScaling.Sharp, 1920, 1080, 200, 2, 312, 340, 640, 400, 256)]
    // 1280 × 720, both: 648 × 1, scale 1.
    [InlineData(FrameScaling.Sharp, 1280, 720, 200, 2, 316, 260, 320, 200, 128)]
    // 4:3 at 1024 × 768 with the strip: 448 × 2 = 896, 480 rows; the strip's 200 rows drawn 480 tall like the frame.
    [InlineData(FrameScaling.Sharp, 1024, 768, 240, 1, 64, 144, 640, 480, 256)]
    // Smooth at 1920 × 1080, both: 648 across fills 1920 → 592 rows; parts 948 + 379 + 592 = 1919.
    [InlineData(FrameScaling.Smooth, 1920, 1080, 200, 2, 0, 244, 948, 592, 379)]
    // Fill at 1024 × 768, the strip: 448 across → 1024 × 457; parts 731 + 292.
    [InlineData(FrameScaling.Fill, 1024, 768, 200, 1, 0, 155, 731, 457, 292)]
    public void On_shrinks_to_the_documented_sizes(FrameScaling s, int vw, int vh, int frameH, int panels, int x, int y, int w, int h, int stripW)
    {
        var set = panels == 1 ? Hud : Both;
        Assert.True(GoldBoxGame.Layout(s, false, vw, vh, frameH, set).Panels.Count < panels);
        var on = GoldBoxGame.Layout(s, true, vw, vh, frameH, set);
        Assert.Equal((x, y, w, h), on.Frame);
        Assert.Equal((stripW, h), (on.Panels[0].W, on.Panels[0].H));
    }

    [Theory]
    [InlineData(FrameScaling.Sharp, 1920, 1080)]
    [InlineData(FrameScaling.Smooth, 1920, 1080)]
    [InlineData(FrameScaling.Scale3x, 1024, 768)]
    public void Clicks_map_through_the_shrunk_frame_and_not_the_panels(FrameScaling s, int vw, int vh)
    {
        var on = GoldBoxGame.Layout(s, true, vw, vh, 200, Both);
        var f = on.Frame;
        Assert.Equal((0, 0), GoldBoxGame.FramePoint(f, f.X, f.Y));
        Assert.Equal((319, 199), GoldBoxGame.FramePoint(f, f.X + f.W - 1, f.Y + f.H - 1));
        // The party list's right-click spot (column 20, row 6) lands on that cell of the frame.
        var cell = GoldBoxGame.FramePoint(f, f.X + (20 * 8 + 4) * f.W / 320, f.Y + (6 * 8 + 4) * f.H / 200);
        Assert.Equal((20, 6), (cell!.Value.X / 8, cell.Value.Y / 8));
        foreach (var p in on.Panels)
            Assert.Null(GoldBoxGame.FramePoint(f, p.X + p.W / 2, p.Y + p.H / 2));
        Assert.Null(GoldBoxGame.FramePoint(f, f.X - 1, f.Y));
    }

    [Fact]
    public void On_by_default_remembered_and_stepped_by_keys_pad_and_mouse()
    {
        var settings = new ClientSettings();
        Assert.True(settings.ShrinkToFit);                          // on by default since s207
        settings.ShrinkToFit = false;
        Assert.False(ClientSettings.FromJson(settings.ToJson()).ShrinkToFit);
        Assert.True(ClientSettings.FromJson("{}").ShrinkToFit);

        settings = new ClientSettings();
        var applied = new List<bool>();
        int saves = 0;
        var shrink = SettingToggle.ShrinkToFit(settings, applied.Add, () => saves++);
        Assert.Equal("SHRINK TO FIT: ON", shrink.Row);
        Assert.All(shrink.Help, h => Assert.True(h.Length <= 37, h));
        var screen = new OptionsScreen(new TextFont(new byte[177 * 8]), new Host(),
            [new OptionGroup("DISPLAY", [SettingToggle.Scaling(settings, saved: () => { }), shrink])]);
        var input = new ActionInput(InputBindings.Defaults());
        void Press(GameAction a)
        {
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
            input.Inject(a);
            screen.Update(input);
        }
        Press(GameAction.MenuDown);
        Press(GameAction.Confirm);                                  // keyboard Enter / pad A
        Assert.Equal("SHRINK TO FIT: OFF", shrink.Row);
        Press(GameAction.MenuRight);                                // arrow / D-pad right
        // Rows: DISPLAY 3, SCALING 4, SHRINK TO FIT 5.
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (screen.MapClick(new ScreenClick(40, 5 * 8 + 4, false)) is { } a)
            input.Inject(a);
        screen.Update(input);
        Assert.Equal([false, true, false], applied);
        Assert.Equal((false, 3), (settings.ShrinkToFit, saves));
    }

    [Fact]
    public void The_window_makes_room_only_when_a_panel_gets_a_picture()
    {
        bool[] shown = [];
        // The start-up party menu: no member, no game, nothing to show: no room made.
        Assert.Null(PanelRoom.Widen(ref shown, [0, 0], 320, 2, 640));
        // Add: the strip appears: room for the frame and the strip.
        Assert.Equal((320 + 128) * 2, PanelRoom.Widen(ref shown, [128, 0], 320, 2, 640));
        // The next frames: nothing new, nothing done (the player's own narrower window stays).
        Assert.Null(PanelRoom.Widen(ref shown, [128, 0], 320, 2, 640));
        // Begin: the automap panel appears beside the strip: room for both.
        Assert.Equal((320 + 128 + 200) * 2, PanelRoom.Widen(ref shown, [128, 200], 320, 2, 896));
        // A window already wide enough is left as it is; only ever wider.
        shown = [];
        Assert.Null(PanelRoom.Widen(ref shown, [128, 200], 320, 2, 1920));
        // A panel that goes away (PARTY HUD off, the party menu after a wipe) and comes back makes room again.
        Assert.Null(PanelRoom.Widen(ref shown, [0, 200], 320, 2, 800));
        Assert.Equal((320 + 128 + 200) * 2, PanelRoom.Widen(ref shown, [128, 200], 320, 2, 800));
        // The automap panel alone (PARTY HUD off) gets room too.
        shown = [];
        Assert.Equal((320 + 200) * 3, PanelRoom.Widen(ref shown, [0, 200], 320, 3, 960));
    }
}
