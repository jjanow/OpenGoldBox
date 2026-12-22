namespace GoldBox.Core.Game;

/// <summary>
/// One frame of the moving icon's sprite (DS:6E36), as START 0x2432 (0xBA:0x1892) copies it in: the picture of the icon
/// cell holding COMSPR <paramref name="Block"/> (the fight start 0xEADC loads COMSPR 0–11 into cells 13–24 and COMSPR 25,
/// the cursor box, into cell 25), its first or second picture (DS:5E5A + cell·8 + sub·4: the Client's sprite + 128),
/// mirrored left to right or not.
/// </summary>
public readonly record struct FlightFrame(int Block, bool Second, bool Mirror);

/// <summary>
/// The moving icon START 0x25C9 (0xBA:0x1A29, 12 bytes of arguments; read s25, docs/re/combat-menu.md "Moving icon"):
/// the sprite flies from square (<see cref="FromX"/>, <see cref="FromY"/>) to (<see cref="ToX"/>, <see cref="ToY"/>),
/// one third of a square per step, cycling through <see cref="Frames"/>, Delay(<see cref="DelayMs"/>) per drawn
/// position (a fixed delay, not the game speed; 0 = drawn only on whole squares, no wait, left drawn at the end). The
/// missile and cast callers call it inside a resident sound bracket, so the cue played before it sounds for the flight's
/// length; the effect handlers' and the aim's flights have none. A display hook only: no game state changes.
/// </summary>
public sealed record FlightAnimation(int FromX, int FromY, int ToX, int ToY, IReadOnlyList<FlightFrame> Frames, int DelayMs)
{
    /// <summary>
    /// The Amiga's Delay per drawn position in 50 Hz ticks (the flight hunk 13 +0x4D6C takes it as its last argument;
    /// read s134 in <c>poramiga10</c>): the missile hunk 4 +0x4542 passes DOS's milliseconds / 10 (+0x4712, so 1, 5 or 2
    /// ticks), the spell flights 5 (the cast hunk 22 +0x2BAA, Hold Person's further targets +0x34F4, the bolt +0x47B2,
    /// the lightning breath +0x4E34), the gazes 4 (hunk 7 +0x1D9E, +0x1E42, +0x1F70), the acid breath 3 (+0x2D72), the
    /// aim's cursor 0 (hunk 4 +0x55DC). Each drawn position is also copied with a beam wait (hunk 25 +0x896).
    /// </summary>
    public int AmigaTicks { get; init; } = DelayMs / 10;

    /// <summary>
    /// START 0x257E (0xBA:0x19DE): the four frames of one icon cell: first picture, first mirrored, second mirrored,
    /// second.
    /// </summary>
    public static IReadOnlyList<FlightFrame> Burst(int block) =>
    [
        new(block, false, false), new(block, false, true), new(block, true, true), new(block, true, false),
    ];

    /// <summary>COMSPR block of icon cell 0x12 (the spell flight, 0x27DA9 / 0x28706, and the gazes 0x10948 / 0x10B87),
    /// 0x13 (the bolt, 0x2997C, and the breath 0x2A1C9), 0x17 (the acid breath, 0x118F1) and 0x19 (the cursor box, the
    /// aim's 0x2432(0x19, 0, 0, 0) at 0x15D66).</summary>
    public const int SpellBlock = 5, BoltBlock = 6, AcidBlock = 10, CursorBlock = 25;

    /// <summary>
    /// The path (thirds of a square from the start square to the end one) has under two entries, so the moving icon
    /// draws nothing and returns at once (START 0x2688: the entry count below 2 jumps to the end, 0x2B85): the same
    /// square at both ends.
    /// </summary>
    public bool DrawsNothing => FromX == ToX && FromY == ToY;

    /// <summary>The cast's flight to the aimed square (0x27E37–0x27E4D) and Hold Person's to a further target (0x28745).</summary>
    public static FlightAnimation Spell(int fromX, int fromY, int toX, int toY) =>
        new(fromX, fromY, toX, toY, Burst(SpellBlock), 30) { AmigaTicks = 5 };

    /// <summary>One flight of the Lightning Bolt routine 0x29973 (0x29AEC–0x29B02): from the line's start to the cell
    /// about to be hit.</summary>
    public static FlightAnimation Bolt(int fromX, int fromY, int toX, int toY) =>
        new(fromX, fromY, toX, toY, Burst(BoltBlock), 50) { AmigaTicks = 5 };

    /// <summary>The gaze handlers' flights (the sprite 0x257E(cell 0x12), 4 frames, 45 ms, no sound): handler 83's gaze
    /// from the gazer to its last target (0x10987) and, reflected, back from the target to the gazer (0x10A59); handler
    /// 84's charm gaze (0x10BC6).</summary>
    public static FlightAnimation Gaze(int fromX, int fromY, int toX, int toY) =>
        new(fromX, fromY, toX, toY, Burst(SpellBlock), 45) { AmigaTicks = 4 };

    /// <summary>Handler 121's acid breath (0x11930): 0x257E(cell 0x17) but a frame count of 1, so only COMSPR 10's
    /// first picture, 30 ms, from the breather to its last target.</summary>
    public static FlightAnimation AcidBreath(int fromX, int fromY, int toX, int toY) =>
        new(fromX, fromY, toX, toY, [new(AcidBlock, false, false)], 30) { AmigaTicks = 3 };

    /// <summary>Curse's specials and rays (<c>tpov_00ed:1a59</c>(cell 0xD + block), then <c>:1aa4</c> with a frame count
    /// of 1, 30 ms): the block's first picture from one square to another (0x57's rays, the cone breaths).</summary>
    public static FlightAnimation Ray(int block, int fromX, int fromY, int toX, int toY) =>
        new(fromX, fromY, toX, toY, [new(block, false, false)], 30);

    /// <summary>
    /// The aim's Next / Prev (0x15B84 with its fly flag, the call at 0x15D02): the cursor box (cell 0x19, set up by
    /// 0x2432(0x19, 0, 0, 0) at 0x15D66 and again after Manual / Target) from the shown candidate's square to the next
    /// entry of the list, one frame, delay 0 (drawn only on whole squares with no wait, so in effect the view scrolling
    /// along the way and the box left on the new square).
    /// </summary>
    public static FlightAnimation AimCursor(int fromX, int fromY, int toX, int toY) =>
        new(fromX, fromY, toX, toY, [new(CursorBlock, false, false)], 0);

    /// <summary>
    /// A missile's flight (0x14EAB, before 0x15057), by the missile item's type (+0x2E) and the direction 0–7 from
    /// attacker to defender (0x14E38): types 9, 0x15, 0x1C, 0x1F, 0x49 one frame for 10 ms (straight: COMSPR 0 for
    /// north / south, 2 for east / west, the second picture for south and west; diagonal: COMSPR 1, the second picture
    /// for south-east and south-west, mirrored for south-west and north-west); 2, 7, 0x14 the four frames of COMSPR 3
    /// for 50 ms; 0x55, 0x56 those of COMSPR 4; 0x2F COMSPR 8 and any other type COMSPR 7, two frames (first picture,
    /// second mirrored) for 20 ms.
    /// </summary>
    public static FlightAnimation Missile(int fromX, int fromY, int toX, int toY, byte itemType, int direction)
    {
        int d = direction & 7;
        switch (itemType)
        {
            case 9 or 0x15 or 0x1C or 0x1F or 0x49:
                FlightFrame f = (d & 1) != 0
                    ? new(1, d is 3 or 5, d is 5 or 7)
                    : new(d % 4, d / 4 == 1, false);
                return new(fromX, fromY, toX, toY, [f], 10);
            case 2 or 7 or 0x14:
                return new(fromX, fromY, toX, toY, Burst(3), 50);
            case 0x55 or 0x56:
                return new(fromX, fromY, toX, toY, Burst(4), 50);
            default:
                int b = itemType == 0x2F ? 8 : 7;
                return new(fromX, fromY, toX, toY, [new(b, false, false), new(b, true, false)], 20);
        }
    }

    /// <summary>
    /// Curse's missile <c>tpov_008d:2bf1</c> (read s131): the direction is Curse's <c>29bc</c> (attacker → defender);
    /// types 9, 0x15, 0x1C, 0x1F, 0x49 and 0x64 one arrow picture as PoR's (<c>tpov_00ed:1924</c>(mirror, slot,
    /// picture, cell 0x0D + block)), 10 ms; 2, 7, 0x14 the four frames of COMSPR 3 (<c>:1a59</c>(0x10)) and 0x55, 0x56
    /// those of COMSPR 4 (0x11), 50 ms; 0x2F, 0x62, 0x65 COMSPR 8 (cell 0x15), any other type COMSPR 7 (0x14): its first
    /// and second pictures, neither mirrored, 10 ms and 20 ms. The flight is <c>tpov_00ed:1aa4</c>.
    /// </summary>
    public static FlightAnimation MissileCotab(int fromX, int fromY, int toX, int toY, byte itemType, int direction)
    {
        int d = direction & 7;
        switch (itemType)
        {
            case 9 or 0x15 or 0x1C or 0x1F or 0x49 or 0x64:
                FlightFrame f = (d & 1) != 0
                    ? new(1, d is 3 or 5, d is 5 or 7)
                    : new(d % 4, d / 4 == 1, false);
                return new(fromX, fromY, toX, toY, [f], 10);
            case 2 or 7 or 0x14:
                return new(fromX, fromY, toX, toY, Burst(3), 50);
            case 0x55 or 0x56:
                return new(fromX, fromY, toX, toY, Burst(4), 50);
            case 0x2F or 0x62 or 0x65:
                return new(fromX, fromY, toX, toY, [new(8, false, false), new(8, true, false)], 10);
            default:
                return new(fromX, fromY, toX, toY, [new(7, false, false), new(7, true, false)], 20);
        }
    }

    /// <summary>
    /// CoK's missile <c>tpov_0088:2beb</c> (read s227): Curse's pictures and holds by CoK's own item types (+0x2E):
    /// 5, 7, 0x0C, 0x1E the arrow (cell 0x0D + block), 10 ms; 2, 3, 6 the four frames of COMSPR 3
    /// (<c>tpov_00e6:1b5b</c>(0x10)) and 0x36, 0x37 those of COMSPR 4 (0x11), 50 ms; 0x1C, 0x1D, 0x43 COMSPR 8
    /// (cell 0x15), 10 ms; any other COMSPR 7 (0x14), 20 ms. The flight is <c>tpov_00e6:1ba6</c>. DKoK's
    /// <c>tpov_0089:28a0</c> (<paramref name="dkk"/>) is the same but for type 0x42, an arrow there.
    /// </summary>
    public static FlightAnimation MissileCok(int fromX, int fromY, int toX, int toY, byte itemType, int direction, bool dkk = false) =>
        MissileCotab(fromX, fromY, toX, toY, itemType switch
        {
            0x42 when dkk => 9,
            5 or 7 or 0x0C or 0x1E => 9,  // Curse's arrow
            2 or 3 or 6 => 2,             // the spinning group
            0x36 or 0x37 => 0x55,
            0x1C or 0x1D or 0x43 => 0x2F,
            _ => 0,                       // no group
        }, direction);

    /// <summary>
    /// PoD <c>tpov_00ec:3e76</c>(direction, slot) (read s211): one frame of icon slot <paramref name="slot"/> turned to
    /// direction d through <c>tpov_00ec:1cbc</c>(slot', second, item, mirror): d even → slot + d mod 4, the second picture
    /// for d ≥ 4; d odd → slot + 1, the second picture for 3 and 5, mirrored for 5 and 7 (Curse's arrow, on any slot).
    /// Icon slot n holds COMSPR n − 0x0D (<c>tpov_0065:1c1e</c>).
    /// </summary>
    public static FlightFrame PodTurned(int slot, int direction)
    {
        int d = direction & 7, block = slot - 0x0D;
        return (d & 1) != 0 ? new(block + 1, d is 3 or 5, d is 5 or 7) : new(block + d % 4, d >= 4, false);
    }

    /// <summary>The spells whose cast flight is the turned picture of slot 0x1E (PoD's set CS:11FC).</summary>
    public static bool PodTurnedCast(int spell) => spell is 0x2F or 0x40 or 0x4A or 0x73;

    /// <summary>
    /// PoD's cast flight (<c>tpov_00bb:13c7</c>–<c>:144c</c>, read s211): the spells of CS:11FC (0x2F, 0x40, 0x4A, 0x73)
    /// one frame of slot 0x1E turned to the caster's new facing (<c>:3e76</c>, <see cref="PodTurned"/>), any other the
    /// four items root <c>3d50</c>(0x11) built (COMSPR 4: first, first mirrored, second mirrored, second); the flight
    /// <c>tpov_00ec:1f07</c> with delay 0x1E.
    /// </summary>
    public static FlightAnimation PodCast(int spell, int fromX, int fromY, int toX, int toY, int facing) =>
        new(fromX, fromY, toX, toY, PodTurnedCast(spell) ? [PodTurned(0x1E, facing)] : Burst(0x11 - 0x0D), 30);

    /// <summary>PoD <c>tpov_00bb:5eb8</c>'s flight to each burst square (<c>:5f73</c>–<c>:5fa1</c>): slot 0x1E turned to
    /// the direction, one frame, delay 0x1E.</summary>
    public static FlightAnimation PodTurnedFlight(int fromX, int fromY, int toX, int toY, int facing) =>
        new(fromX, fromY, toX, toY, [PodTurned(0x1E, facing)], 30);

    /// <summary>
    /// PoD's missile <c>tpov_00a1:27fa</c> (<see cref="PodAimRules.Missile"/>, its oracle the program's): by PoD's own item
    /// types (+0x2E) an arrow (<see cref="PodAimRules.Arrows"/>) slot 0x0D turned to the direction, one frame, delay 10;
    /// <see cref="PodAimRules.Spun"/> the four items of slot 0x10 (COMSPR 3), delay 0x32; <see cref="PodAimRules.Set14"/>
    /// slot 0x14's first and second pictures (COMSPR 7), delay 10; any other slot 0x13's (COMSPR 6), delay 0x14.
    /// </summary>
    public static FlightAnimation MissilePod(int fromX, int fromY, int toX, int toY, byte itemType, int direction)
    {
        if (PodAimRules.Arrows.Contains(itemType))
            return new(fromX, fromY, toX, toY, [PodTurned(0x0D, direction)], 10);
        if (PodAimRules.Spun.Contains(itemType))
            return new(fromX, fromY, toX, toY, Burst(0x10 - 0x0D), 50);
        bool set14 = PodAimRules.Set14.Contains(itemType);
        int block = (set14 ? 0x14 : 0x13) - 0x0D;
        return new(fromX, fromY, toX, toY, [new(block, false, false), new(block, true, false)], set14 ? 10 : 20);
    }

    /// <summary>
    /// SotSB's missile <c>tpov_00c9:2872</c> (read s156, lane Z): Curse's pictures and holds by SotSB's own item types
    /// (+0x2E): 0x42, 5, 7, 0x0C, 0x1E one arrow picture (cell 0x0D + block, as Curse's), 10 ms; 2, 3, 6 the four frames of
    /// COMSPR 3 (<c>tpov_0151:1a11</c>(0x10)), 50 ms; 0x1C, 0x1D COMSPR 8 (cell 0x15), 10 ms; any other COMSPR 7 (0x14),
    /// 20 ms (Curse's fourth group, COMSPR 4, is gone). The flight is <c>tpov_0151:1a5e</c>.
    /// </summary>
    public static FlightAnimation MissileSotsb(int fromX, int fromY, int toX, int toY, byte itemType, int direction)
    {
        int d = direction & 7;
        switch (itemType)
        {
            case 0x42 or 5 or 7 or 0x0C or 0x1E:
                FlightFrame f = (d & 1) != 0
                    ? new(1, d is 3 or 5, d is 5 or 7)
                    : new(d % 4, d / 4 == 1, false);
                return new(fromX, fromY, toX, toY, [f], 10);
            case 2 or 3 or 6:
                return new(fromX, fromY, toX, toY, Burst(3), 50);
            case 0x1C or 0x1D:
                return new(fromX, fromY, toX, toY, [new(8, false, false), new(8, true, false)], 10);
            default:
                return new(fromX, fromY, toX, toY, [new(7, false, false), new(7, true, false)], 20);
        }
    }
}
