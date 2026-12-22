using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

public sealed partial class CombatChooser
{
    /// <summary>The path array of START 0x25C9 ([bp−0x94], 0x94 bytes, filled with 8 = no step).</summary>
    private const int FlightPathMax = 0x94;
    /// <summary>The last position (in thirds of a square) a 3 × 3 icon fits in the 7 × 7 view.</summary>
    private const int FlightCellMax = 0x12;

    /// <summary>
    /// The moving icon START 0x25C9 (read s25; docs/re/combat-menu.md "Moving icon"), as the program runs it:
    /// <list type="bullet">
    /// <item>The path is the line 0x2FCF2 / 0x2FE1E from (from × 3) to (to × 3) in thirds of a square; each step stores
    /// its direction (DS:25C0 by the step, +0x19 of the line record); the failing last call (0x2FF4A with no step
    /// taken) stores DS:25C0's centre entry, no step; fewer than 2 entries: nothing. The walk reads entry 1 first, so
    /// the first step's direction is skipped and the last pass draws again where the one before it was, one third
    /// short of the target (a quirk of the program; DOSBox-X s30: two pictures there, then the end frame on the
    /// target).</item>
    /// <item>The view: both ends in view → redrawn where it is; else when both distances are at most 6 it is centred on
    /// the midpoint; else it stays and follows the icon (ScrollView(…, 255) each time).</item>
    /// <item>Each position: when the delay is above 0 (or, with 0, the position is on a whole square on either axis) the
    /// frame is drawn, Delay(delay), erased; the frame advances only when drawn. Then one step along the path; a
    /// position past 0..18 in either axis leaves the view: in follow mode the view centre goes 3 squares past the icon on
    /// the axis it moved along and the walk goes on, else the flight ends there.</item>
    /// <item>At the end: the view brought to the target (ScrollView(target, 3)) when it is out of it, the frame drawn
    /// on the target, Delay, erased. With delay 0 (only the aim's cursor box, 0x15D02) it stays drawn until its cell is
    /// redrawn; the Client leaves it to the aim's own cursor box (`CombatView.Cursor`), which ChooseAim puts on the
    /// new candidate next.</item>
    /// </list>
    /// </summary>
    internal void Flight(FlightAnimation a)
    {
        if (a.Frames.Count == 0)
            return;
        if (View.Fight is { Program: FightProgram.Cotab })
        {
            FlightCotab(a);
            return;
        }
        int x0 = a.FromX, y0 = a.FromY, x1 = a.ToX, y1 = a.ToY;
        int ms = FlightPositionMs(a);
        // 0x25DE–0x2691: the path.
        var path = new List<int>();
        var line = CombatMap.LineWalk.Start(x0 * 3, y0 * 3, x1 * 3, y1 * 3);
        int dir = 0;
        while (path.Count < FlightPathMax)
        {
            int px = line.Cx, py = line.Cy;
            bool more = line.Next();
            dir = more ? Direction(line.Cx - px, line.Cy - py) : CombatTables.Center;
            path.Add(dir);
            if (!more)
                break;
        }
        int total = path.Count;
        if (total < 2)
            return;

        // 0x2692–0x27BB: where the view goes first.
        bool fixedView;
        int cx, cy;
        bool startIn = View.InView(x0, y0), endIn = View.InView(x1, y1);
        if (startIn && endIn)
            (fixedView, cx, cy) = (true, View.ViewX + 3, View.ViewY + 3);
        else if (Math.Abs(x1 - x0) <= 6 && Math.Abs(y1 - y0) <= 6)
            (fixedView, cx, cy) = (true, x0 + (x1 - x0) / 2, y0 + (y1 - y0) / 2);
        else
            (fixedView, cx, cy) = (false, View.ViewX + 3, View.ViewY + 3);
        View.Scroll(cx, cy, 255);

        int step = 0, subX = 0, subY = 0, frame = 0;
        while (true)
        {
            // 0x27CF: the position from the view, the start square of this pass kept.
            int c1 = (x0 - View.ViewX) * 3 + subX, c2 = (y0 - View.ViewY) * 3 + subY;
            int passX = x0, passY = y0;
            bool off = false;
            do
            {
                if (ms > 0 || c1 % 3 == 0 || c2 % 3 == 0)
                {
                    DrawFlying(c1, c2, a.Frames[frame], ms);
                    if (++frame >= a.Frames.Count)
                        frame = 0;
                }
                step++;
                int d = step < path.Count ? path[step] : CombatTables.Center;
                int dx = CombatTables.DirDx[d], dy = CombatTables.DirDy[d];
                c1 += dx;
                c2 += dy;
                if (c1 < 0 || c1 > FlightCellMax || c2 < 0 || c2 > FlightCellMax)
                    off = true;
                if (!off && step < total)
                {
                    subX += dx;
                    subY += dy;
                    if (Math.Abs(subX) == 3)
                    {
                        x0 += Math.Sign(subX);
                        cx += Math.Sign(subX);
                        subX = 0;
                    }
                    if (Math.Abs(subY) == 3)
                    {
                        y0 += Math.Sign(subY);
                        cy += Math.Sign(subY);
                        subY = 0;
                    }
                }
            }
            while (step < total && !off);
            if (step >= total)
                break;
            // 0x29CB–0x2A92: the icon left the view.
            if (Math.Sign(passX - x0) != 0)
            {
                if (x0 >= View.ViewX + 6)
                    cx = x0 + 3;
                else if (x0 <= View.ViewX)
                    cx = x0 - 3;
            }
            if (Math.Sign(passY - y0) != 0)
            {
                if (y0 >= View.ViewY + 6)
                    cy = y0 + 3;
                else if (y0 <= View.ViewY)
                    cy = y0 - 3;
            }
            View.Scroll(cx, cy, 255);
            if (fixedView)
                return;
        }
        // 0x2A95–0x2B80: on the target.
        if (!View.InView(x1, y1))
            View.Scroll(x1, y1, 3);
        if (ms > 0)
            DrawFlying((x1 - View.ViewX) * 3, (y1 - View.ViewY) * 3, a.Frames[frame], ms);
    }

    /// <summary>
    /// The wait per drawn position. DOS: Delay(<see cref="FlightAnimation.DelayMs"/>). The Amiga's flight (hunk 13
    /// +0x4D6C, read s134; the same walk, view and end as START 0x25C9) draws each position, copies it with the beam wait
    /// (hunk 25 +0x896) and calls Delay(<see cref="FlightAnimation.AmigaTicks"/>) before the background goes back, so
    /// under the Amiga art (PoR) a position takes its ticks plus that video frame, 20 ms each; 0 ticks (the aim's
    /// cursor) draws only on whole squares with no wait, as DOS. FS-UAE s134 (50 fps): a dart (1 tick) 3 frames a
    /// position, Sleep's flight (5 ticks) 7–8; the frame or so more than ticks + 1 is the A500's drawing time.
    /// </summary>
    private int FlightPositionMs(FlightAnimation a) =>
        a.DelayMs;

    /// <summary>
    /// Curse's moving icon <c>tpov_00ed:1aa4</c>(delay, frames, to, from) (read s131), every Curse flight (the missiles
    /// <c>tpov_008d:2bf1</c>, the casts <c>tpov_00c2:12e1</c>, the aim's box, the specials). Differences from PoR's:
    /// <list type="bullet">
    /// <item>The path is Curse's line (<see cref="FightSpells.CotabLine"/>) from (from × 3) to (to × 3), one entry per
    /// call including the failing one (the centre, 8); with n entries the walk covers entries 0 .. n − 3 (n − 2 &lt; 2:
    /// nothing at all). Each pass steps first, then draws: the first picture is one third out of the start.</item>
    /// <item>The view: both ends in view → redrawn where it is; else both distances under 7 → centred on the midpoint
    /// (fixed); else redrawn where it is (follow).</item>
    /// <item>When the icon leaves the view (a position past 0..18; it was drawn there first) the view is rebuilt centred
    /// on the target (ScrollView(…, 0xFF); the program's edge offsets: target + 3 − target below 3, target + (target −
    /// 49) / (target − 24) at the far edges, 46 / 21 clamped by the scroll), and the path is walked back from its last
    /// step to the square where it enters that view, drawing nothing. In follow mode the walk goes on from there into
    /// the view; in fixed mode the flight ends.</item>
    /// <item>At the end: the view brought to the target (ScrollView(target, 3)) when it is out of it, the frame drawn on
    /// the target, Delay, erased (delay 0: left drawn).</item>
    /// </list>
    /// DOSBox-X s131 (Curse's demo fight from seed 0): Grendel's sling from (27, 14) at a dragon at (17, 2) ends with the
    /// view on the dragons.
    /// </summary>
    internal void FlightCotab(FlightAnimation a)
    {
        if (View.Fight is { Pod: true })
            a = PodFlightEnds.Clamp(a); // PoD tpov_00ec:1f07's first step: both ends kept on the map (tpov_00ec:1eb8)
        int fromX = a.FromX, fromY = a.FromY, toX = a.ToX, toY = a.ToY;
        var line = new FightSpells.CotabLine(fromX * 3, fromY * 3, toX * 3, toY * 3);
        var path = new List<int>();
        while (path.Count < FlightPathMax)
        {
            bool moved = line.Step();
            path.Add(line.Dir);
            if (!moved)
                break;
        }
        int last = path.Count - 2;
        if (last < 2)
            return;

        bool fixedView;
        int cx, cy;
        if (View.InView(fromX, fromY) && View.InView(toX, toY))
            (fixedView, cx, cy) = (true, View.ViewX + 3, View.ViewY + 3);
        else if (Math.Abs(toX - fromX) < 7 && Math.Abs(toY - fromY) < 7)
            (fixedView, cx, cy) = (true, fromX + (toX - fromX) / 2, fromY + (toY - fromY) / 2);
        else
            (fixedView, cx, cy) = (false, View.ViewX + 3, View.ViewY + 3);
        FlightScroll(cx, cy, 255);

        int step = 0, subX = 0, subY = 0, frame = 0;
        int px = fromX, py = fromY; // the square the pass starts from (BP+0x0A / +0x08)
        int Dx(int i) => CombatTables.DirDx[i < path.Count ? path[i] : CombatTables.Center];
        int Dy(int i) => CombatTables.DirDy[i < path.Count ? path[i] : CombatTables.Center];
        bool done = false;
        while (!done)
        {
            int c1 = (px - View.ViewX) * 3 + subX, c2 = (py - View.ViewY) * 3 + subY;
            bool off = false;
            do
            {
                int dx = Dx(step), dy = Dy(step);
                c1 += dx;
                c2 += dy;
                if (a.DelayMs > 0 || c1 % 3 == 0 || c2 % 3 == 0)
                {
                    DrawFlying(c1, c2, a.Frames[frame], a.DelayMs);
                    if (++frame >= a.Frames.Count)
                        frame = 0;
                }
                step++;
                if (c1 < 0 || c1 > FlightCellMax || c2 < 0 || c2 > FlightCellMax)
                    off = true;
                if (!off && step < last)
                {
                    subX += dx;
                    subY += dy;
                    if (Math.Abs(subX) == 3)
                    {
                        px += Math.Sign(subX);
                        subX = 0;
                    }
                    if (Math.Abs(subY) == 3)
                    {
                        py += Math.Sign(subY);
                        subY = 0;
                    }
                }
            }
            while (step < last && !off);
            if (step < last)
            {
                // :1d85: the icon left the view: the view onto the target, the path walked back to where it enters.
                subX = subY = 0;
                px = toX;
                py = toY;
                int ox = toX + 3 < 50 ? (toX < 3 ? 3 - toX : 0) : toX - 49;
                int oy = toY + 3 < 25 ? (toY < 3 ? 3 - toY : 0) : toY - 24;
                FlightScroll(toX + ox, toY + oy, 255);
                int r1 = (toX - View.ViewX) * 3, r2 = (toY - View.ViewY) * 3;
                step = last;
                // (b) stack residue: a start inside the target's view would walk the byte index below 0 into the stack
                // above the path (BP − 0x95 …); the both-in-view and distance tests keep it from happening, so the walk
                // stops at step 0 here.
                while (step >= 0)
                {
                    int dx = Dx(step), dy = Dy(step);
                    r1 -= dx;
                    r2 -= dy;
                    if (r1 > FlightCellMax)
                        px = View.ViewX + 6;
                    else if (r1 < 0)
                        px = View.ViewX;
                    if (r2 > FlightCellMax)
                        py = View.ViewY + 6;
                    else if (r2 < 0)
                        py = View.ViewY;
                    if (r1 < 0 || r1 > FlightCellMax || r2 < 0 || r2 > FlightCellMax)
                        break;
                    subX -= dx;
                    subY -= dy;
                    if (Math.Abs(subX) == 3)
                    {
                        px += Math.Sign(subX);
                        subX = 0;
                    }
                    if (Math.Abs(subY) == 3)
                    {
                        py += Math.Sign(subY);
                        subY = 0;
                    }
                    step--;
                }
                done = fixedView;
                continue;
            }
            // :2030: on the target.
            done = true;
            if (!View.InView(toX, toY))
                FlightScroll(toX, toY, 3);
            if (a.DelayMs > 0)
                DrawFlying((toX - View.ViewX) * 3, (toY - View.ViewY) * 3, a.Frames[frame], a.DelayMs);
        }
    }

    /// <summary>DS:25C0: the direction 0–7 of a step (dx, dy), 8 for none.</summary>
    private static int Direction(int dx, int dy)
    {
        for (int d = 0; d < 8; d++)
            if (CombatTables.DirDx[d] == Math.Sign(dx) && CombatTables.DirDy[d] == Math.Sign(dy))
                return d;
        return CombatTables.Center;
    }

    /// <summary>
    /// START 0x464:0xD71 (the frame at the position), 0x1B52 (shown), Delay, then the saved background back. The
    /// position is in 8-pixel units from the view's corner, as the map's own cell draws (0x31679, 0x32097: cell × 3)
    /// into the same buffer DS:4A20, so the Client places it as the squares. With delay 0 nothing waits (the program's
    /// Delay(0)); the positions go by within one frame.
    /// </summary>
    /// <summary>
    /// The flight's view scroll: Curse's ScrollView; PoD <c>tpov_00ec:1f07</c> calls <c>tpov_0135:0a4d</c>(8, margin,
    /// y, x) instead, which moves the program's own origin (arena +2 / +3, <see cref="PodCombatView.Scroll"/>, PoD
    /// <c>tpov_0135:08bf</c>) that the PoD view follows (<see cref="CombatView.Rebuild"/>). Before s188 PoD's flights
    /// moved nothing (the view's own scroll is a no-op on PoD's path). <c>:0a4d</c> draws the cursor box
    /// only while the arena's byte +4 is set, which no flight sets, so none is drawn (docs/re/pod-combat.md; DOSBox-X s188).
    /// </summary>
    private void FlightScroll(int x, int y, int margin)
    {
        if (View.Fight is { Pod: true, Map: CombatMap pm })
            PodCombatView.Scroll(pm.Arena, (byte)margin, y, x);
        View.Scroll(x, y, margin);
    }

    /// <summary>The shell's pause after each ring of a PoD burst: the program has none (its pace is the machine's Real
    /// arithmetic between the flushes); ours shows each ring.</summary>
    private const int BurstRingMs = 25;

    /// <summary>
    /// PoD's burst <c>tpov_00ec:3b46</c> (<see cref="PodBurstPicture"/>): the view on the aimed square
    /// (<c>tpov_0135:0a4d</c>), the rings drawn one after the other and left standing until the end, then the view again
    /// (which wipes them). Display only: the Random draws were made in Core.
    /// </summary>
    internal void Burst(PodBurstPicture b)
    {
        if (!View.InView(b.X, b.Y))
            FlightScroll(b.X, b.Y, 3);
        var cells = new List<(int, int, int, bool)>();
        View.Burst = (b.X, b.Y, cells);
        foreach (var ring in b.Rings)
        {
            foreach (var (c, r, f) in ring)
                cells.Add((c, r, f.Block + (f.Second ? 128 : 0), f.Mirror));
            if (Pauses)
                ask(new DelayRequest(TimeSpan.FromMilliseconds(BurstRingMs)) { Chained = true, Animation = true });
        }
        View.Burst = null;
    }

    private void DrawFlying(int c1, int c2, FlightFrame f, int ms)
    {
        View.Flying = (c1, c2, f.Block + (f.Second ? 128 : 0), f.Mirror);
        if (Pauses && ms > 0)
            ask(new DelayRequest(TimeSpan.FromMilliseconds(ms)) { Chained = true, Animation = true }); // positions follow back to back
        View.Flying = null;
    }
}
