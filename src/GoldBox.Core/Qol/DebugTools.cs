using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Core.Qol;

/// <summary>
/// The debug tools' game-side actions (phase 6 lane J, docs/debug-tools.md; Gold Box Companion features 4, 5 and 10).
/// No original Gold Box program has any of them: GBC wrote these bytes into the running DOSBox's memory, and these do
/// the same to the engine's state. Nothing here runs unless the DEBUG TOOLS switch is on.
/// </summary>
public static class DebugTools
{
    /// <summary>Why a teleport was refused (null: done).</summary>
    public enum Refusal { NoMap, NotIn3D, Ended, OffMap, NotCardinal }

    /// <summary>
    /// Moves the party to (<paramref name="x"/>, <paramref name="y"/>) facing <paramref name="facing"/> on the map in
    /// memory, as the program's move 0x16E06 lands the party on a square (<see cref="AreaLoop.Move"/>: the position
    /// cells $C04B–$C04D, the wall type ahead $C04E and the event byte $C04F read again, the door-menu flags reset), but
    /// with no step sound and no clock, then the view redraw 0x2DCF4 (<see cref="AreaLoop.Redraw"/>: $C04F again,
    /// the area map switched off where $49FB ≠ 0, the Client's view and the automap follow). No vector runs, no time
    /// passes, and $49F0/$49F1 (the square before the last step) are left as they are: the square's own event runs at
    /// the next step onto it, or with the game's Look there (vector 1). Only within the current 3D map.
    /// </summary>
    public static Refusal? Teleport(AreaLoop loop, int x, int y, int facing)
    {
        if (loop.Ended)
            return Refusal.Ended;
        if (loop.Map is not { } map)
            return Refusal.NoMap;
        if (!loop.InView3D)
            return Refusal.NotIn3D;
        if (!AreaMap.InMap(x, y))
            return Refusal.OffMap;
        if (!Facing.IsCardinal(facing))
            return Refusal.NotCardinal;
        var p = loop.Memory.Position;
        p.X = (byte)x;
        p.Y = (byte)y;
        p.Facing = (byte)facing;
        p.WallAhead = (byte)map.Wall(x, y, facing);
        p.EventByte = loop.EventHere();
        loop.DoorFlags.Reset();
        loop.Redraw();
        return null;
    }

    /// <summary>
    /// Sets the event byte (plane 2) of square (<paramref name="x"/>, <paramref name="y"/>) of the map in memory, as
    /// GBC's "set event" writes it into the game's map buffer. The encounter host reads the same planes. On the party's
    /// own square $C04F is read again at once (else the next step or redraw reads it). The edit lasts until the map is
    /// loaded again (any LOADFILES of it, a Load, leaving the area): the program never saves the map buffer
    /// (docs/re/geo-format.md "These edits are not saved").
    /// </summary>
    public static bool SetEvent(AreaLoop loop, int x, int y, byte value)
    {
        if (loop.Map is not { } map || !AreaMap.InMap(x, y))
            return false;
        map.Planes[2 * AreaMap.PlaneSize + y * AreaMap.Size + x] = value;
        var p = loop.Memory.Position;
        if (p.X == x && p.Y == y)
            p.EventByte = value;
        return true;
    }

    /// <summary>
    /// GBC's debug Ctrl+W: every enemy still in the fight (hostile, in play) with more than 1 hit point drops to 1
    /// (record byte 0x11B). Party members and creatures already at 0 or 1 are left alone. The number changed.
    /// </summary>
    public static int EnemiesToOneHp(IEnumerable<EclCharacter> combatants)
    {
        int n = 0;
        foreach (var c in combatants)
            if (c[FightRules.Hostile] == 1 && c[FightRules.InPlay] != 0 && c[FightRules.Hp] > 1)
            {
                c[FightRules.Hp] = 1;
                n++;
            }
        return n;
    }

    /// <summary>
    /// The automap's EVENTS overlay text for a square (<see cref="AutomapRender.EventOverlay"/>): the event byte in hex
    /// (two digits), or null where it is 0 or only the sky bit (0x80, which 2,216 squares of PoR hold).
    /// </summary>
    public static string? EventLabel(AreaMap map, int x, int y)
    {
        int e = map.Event(x, y);
        return (e & 0x7F) == 0 ? null : e.ToString("X2", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Reads a typed number: decimal, or hex after <c>$</c> (or <c>0X</c>). Null when it is not a number or above
    /// <paramref name="max"/>.
    /// </summary>
    public static int? ParseNumber(string text, int max)
    {
        var t = text.Trim().ToUpperInvariant();
        bool hex = false;
        if (t.StartsWith('$'))
            (t, hex) = (t[1..], true);
        else if (t.StartsWith("0X", StringComparison.Ordinal))
            (t, hex) = (t[2..], true);
        if (t.Length == 0)
            return null;
        bool ok = hex
            ? int.TryParse(t, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int v)
            : int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out v);
        return ok && v >= 0 && v <= max ? v : null;
    }
}
