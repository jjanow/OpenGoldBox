using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// PoD's attack-side rules of the player's aim family in unit <c>tpov_00a1</c> (docs/re/pod-combat-ai.md section 11):
/// the backstab test (PoD <c>tpov_00a1:2720</c>). Reads PoD's 510-byte records and the combat record's bytes (PoD
/// +8 the facing, +0x0E the attacks taken this turn; <see cref="PodCombatRecordRaw"/>, raw PoD offsets, read through
/// <see cref="PodCombatRecord.ToModel"/> since a fight's record holds our layout).
/// </summary>
public static class PodAimRules
{
    /// <summary>The record's readied weapon pointer (+0x1AB, an item whose type is +0x2E) and size byte (+0x131).</summary>
    public const int Weapon = 0x1AB, ItemType = 0x2E, Size = 0x131;

    /// <summary>The weapon types a backstab takes (the set at CS:2700): 3, 4, 0x11, 0x12, 0x13, 0x3F, 0x43; no weapon
    /// also does.</summary>
    public static readonly byte[] BackstabWeapons = [3, 4, 0x11, 0x12, 0x13, 0x3F, 0x43];

    /// <summary>
    /// PoD <c>tpov_00a1:2720</c>(attacker, defender), the backstab test (Curse <c>tpov_008d:28d7</c>, SotSB
    /// <c>tpov_00c9:2783</c>): the attacker's thief level (<paramref name="thiefLevel"/>, PoD <c>tpov_0102:1276</c>(6,
    /// attacker): the higher of the current and the former class's) above 0, and no readied weapon
    /// (<paramref name="weaponType"/> null) or one of <see cref="BackstabWeapons"/>; then the defender attacked more
    /// than once this turn (combat +0x0E above 1), the distance (<paramref name="distance"/>, PoD
    /// <c>tpov_00ec:2c22</c>(attacker, defender)) below 2, the defender's size (+0x131 AND 0x7F) below 2 and the
    /// attacker's direction toward it (<paramref name="direction"/>, PoD <c>tpov_00ec:36c5</c>(attacker, defender))
    /// its facing (combat +8).
    /// </summary>
    public static bool IsBackstab(EclCharacter attacker, EclCharacter defender, CombatRecord defenderCombat,
        Func<EclCharacter, byte> thiefLevel, byte? weaponType, Func<byte> distance, Func<byte> direction)
    {
        if (thiefLevel(attacker) == 0)
            return false;
        if (weaponType is { } t && !BackstabWeapons.Contains(t))
            return false;
        // A live PoD fight's record is ours (PodCombatRecord.Load): raw +0x0E / +8 are our FlankCount / Facing.
        return defenderCombat[PodCombatRecord.ToModel(PodCombatRecordRaw.FlankCount)] > 1 && distance() < 2 &&
               (defender.PoolsRecord[Size] & 0x7F) < 2 &&
               direction() == defenderCombat[PodCombatRecord.ToModel(PodCombatRecordRaw.Facing)];
    }

    /// <summary>The status Alt-X gives each enemy (+0x1ED).</summary>
    public const byte AltXStatus = 6;

    /// <summary>
    /// PoD <c>tpov_00a1:3d7e</c>, Alt-X in a fight (Curse <c>tpov_008d:48d9</c>): only when the program's third
    /// command-line parameter equals its word at CS:3D65 (<paramref name="enabled"/>; the caller compares). Then the
    /// message, and over the creature list every creature of side 1 leaves play (+0x1EE := 0, status +0x1ED := 6, its
    /// slot's icon size DS:9EF4 + 4·slot := 0, the slot found by PoD <c>tpov_0135:0d1a</c>), each creature in the list
    /// asked after (PoD <c>tpov_00ec:2cf6</c>); the view redrawn. Returns whether it ran.
    /// </summary>
    public static bool AltX(IPodAltXHost host, Fight fight, CombatMap map, bool enabled)
    {
        if (!enabled)
            return false;
        host.Message();
        foreach (var c in fight.List)
        {
            if (c.PoolsRecord[PodFightRecord.Side] == 1)
            {
                c.PoolsRecord[PodFightRecord.InPlay] = 0;
                c.PoolsRecord[PodFightRules.Status] = AltXStatus;
                // a creature with no slot: the program writes slot 0's size byte, the slot count DS:9EF4 (PoR's Alt-X
                // did the same, decided s51: not copied, see CombatMap.Slot)
                if (map.Slot(c) is > 0 and var slot)
                    map.SetSlotSize(slot, 0);
            }
            host.AfterAction(c);
        }
        host.Draw((sbyte)map.Arena.Bytes[2] + 3, (sbyte)map.Arena.Bytes[3] + 3, 0xFF, 8);
        return true;
    }

    /// <summary>The missile kinds of PoD <c>tpov_00a1:27fa</c> by item type: arrows (a picture turned to the direction),
    /// three things thrown with a four-frame picture 0x10, three with the picture set 0x14; anything else the set 0x13.</summary>
    public static readonly byte[] Arrows = [5, 7, 0x0C, 0x1E, 0x42, 0x4A, 4], Spun = [2, 3, 6], Set14 = [0x1C, 0x1D, 0x43];

    /// <summary>
    /// PoD <c>tpov_00a1:27fa</c>(attacker, defender, item), a missile's flight (Curse <c>tpov_008d:2bf1</c>, SotSB
    /// <c>tpov_00c9:2872</c>): the direction from the attacker to the defender; by the item's type (+0x2E): an arrow
    /// (<see cref="Arrows"/>) the picture 0x0D turned to the direction and the arrow sound, 1 frame, delay 10; one of
    /// <see cref="Spun"/> the picture 0x10, 4 frames, delay 0x32; one of <see cref="Set14"/> the set 0x14 (frames 0 and
    /// 1), 2 frames, delay 10; else the set 0x13, 2 frames, delay 0x14; the other three with the thrown sound. Then the
    /// flight from the attacker's square to the defender's.
    /// </summary>
    public static void Missile(IPodMissileHost host, EclCharacter attacker, EclCharacter defender, byte itemType,
        Func<EclCharacter, (int X, int Y)> square)
    {
        byte dir = host.Direction(attacker, defender);
        byte frames = 1, delay = 10;
        if (Arrows.Contains(itemType))
        {
            host.DirectedPicture(0x0D, dir);
            host.Sound(true);
        }
        else if (Spun.Contains(itemType))
        {
            host.Picture(0x10);
            (frames, delay) = (4, 0x32);
            host.Sound(false);
        }
        else
        {
            byte set = Set14.Contains(itemType) ? (byte)0x14 : (byte)0x13;
            host.Frame(set, 0, 0, 0);
            host.Frame(set, 1, 1, 0);
            (frames, delay) = (2, set == 0x14 ? (byte)10 : (byte)0x14);
            host.Sound(false);
        }
        var (fx, fy) = square(attacker);
        var (tx, ty) = square(defender);
        host.Fly(fx, fy, tx, ty, frames, delay);
    }
}

/// <summary>What PoD's Alt-X in a fight (<see cref="PodAimRules.AltX"/>) asks of the host.</summary>
public interface IPodAltXHost
{
    /// <summary>PoD <c>tpov_00ec:1aac</c> with the text at CS:3D6A.</summary>
    void Message();
    /// <summary>PoD <c>tpov_00ec:2cf6</c>(creature), asked of every creature in the list.</summary>
    void AfterAction(EclCharacter c);
    /// <summary>PoD <c>tpov_0135:0a4d</c>(x, y, 0xFF, 8): the view redrawn at its origin + 3.</summary>
    void Draw(int x, int y, int mode, int dir);
}

/// <summary>What PoD's missile flight (<see cref="PodAimRules.Missile"/>) draws and plays.</summary>
public interface IPodMissileHost
{
    /// <summary>PoD <c>tpov_00ec:36c5</c>(attacker, defender): the direction from one to the other.</summary>
    byte Direction(EclCharacter from, EclCharacter to);
    /// <summary>PoD <c>tpov_00ec:3e76</c>(0x0D, direction): the arrow picture turned to the direction.</summary>
    void DirectedPicture(byte set, byte dir);
    /// <summary>PoD <c>tpov_00ec:1e6d</c>(n): a picture loaded.</summary>
    void Picture(byte n);
    /// <summary>PoD <c>tpov_00ec:1cbc</c>(a, b, c, d) in the order pushed: a frame of a picture set loaded.</summary>
    void Frame(byte a, byte b, byte c, byte d);
    /// <summary>Root 05A0:0000(DS word): the sound DS:3E02 (an arrow) or DS:3DFC (anything else thrown).</summary>
    void Sound(bool arrow);
    /// <summary>PoD <c>tpov_00ec:1f07</c>(from x, from y, to x, to y, frames, delay): the flight.</summary>
    void Fly(int fromX, int fromY, int toX, int toY, byte frames, byte delay);
}

/// <summary>PoD's combat record (GetMem'd per creature, its pointer at +0x1E7): +8 the facing, +9 the target (far
/// pointer, <see cref="CombatRecord.Other"/>), +0x0E the attacks taken this turn. Read by PoD
/// <c>tpov_00a1:2720</c>.</summary>
public static class PodCombatRecordRaw
{
    public const int Facing = 8, FlankCount = 0x0E;
}
