using GoldBox.Core.Explore;

namespace GoldBox.Data.Por;

/// <summary>Death Knights' 3D view and area map (docs/re/dkk-view3d.md sections 3 and 4), drawn by <see cref="DrawView"/>.</summary>
public sealed partial class PorGame
{
    private void DrawDkkView(IndexedFrame f, int x, int y, bool areaMap, AreaMap map)
    {
        var p = Memory.Position;
        if (areaMap)
        {
            ViewRaster.DrawAreaMap(f, x, y, DkkPictures.ComposeAreaMap(map, p.X, p.Y, p.Facing), Art.Symbols);
            return;
        }
        DrawDkkBackdrop(f, x, y);
        ViewRaster.DrawSymbols(f, x, y, View3D.Compose(map, p.X, p.Y, p.Facing, Art.Layout, Art.Walls), Art.Symbols, masked: true);
    }

    /// <summary>
    /// The backdrop <c>tpov_00f7:0177</c>: the sky colour over 44 rows (DS:C06E), black over 2 (DS:C070), grey 8 over 42
    /// (DS:C071), then the pictures of <see cref="DkkPictures.Backdrop"/> as they are. The event byte is the map's now
    /// (the redraw <c>tpov_00ef:00a6</c> reads it again).
    /// </summary>
    private void DrawDkkBackdrop(IndexedFrame f, int x, int y)
    {
        int ev = Loop.EventHere();
        byte sky = Art.Program.SkyColours[Memory.Read(DkkPictures.SkyIndexCell(Memory, ev)) & 15];
        f.FillRect(x, y, ViewRaster.ViewPixels, 44, sky);
        f.FillRect(x, y + 44, ViewRaster.ViewPixels, 2, 0);
        f.FillRect(x, y + 46, ViewRaster.ViewPixels, 42, 8);
        int hour = GameClock.First(Memory) is { } c ? Memory.Read((ushort)(c + GameClock.Hours)) : 0;
        foreach (var b in DkkPictures.Backdrop(ev, hour, Art.DkkBackSet))
        {
            if (Art.ViewPicture(b.File, b.Block) is not var (pic, run) || pic.Items.Count == 0)
                continue;
            var px = pic.Items[0];
            for (int r = 0; r < Math.Min(pic.Height, ViewRaster.ViewPixels) && y + r < f.Height; r++)
                for (int col = 0; col < Math.Min(pic.Width, ViewRaster.ViewPixels) && x + col < f.Width; col++)
                    f[x + col, y + r] = (byte)(run + px[r * pic.Width + col]);
        }
    }
}
