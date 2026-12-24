using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>A key from the aim's menus (PoD <c>tpov_0108:1009</c>): the entry's key, or with <see cref="Extended"/>
/// (DS:AAE6 set) the key's scan code (0x48 up … 0x1B Escape).</summary>
public readonly record struct PodAimKey(byte Key, bool Extended);

/// <summary>
/// What PoD's player aim (<see cref="PodAim.PlayerAimRun"/>) asks of the host: the menus, what it draws, and the rules of
/// other units it calls (the fight kit's or the Client's). docs/re/pod-combat-ai.md section 11.
/// </summary>
public interface IPodAimHost
{
    /// <summary>PoD <c>tpov_0108:00ab</c> then <c>:1009</c>: the menu with these entries (Aim: 0 Next, 1 Prev, 2 Manual,
    /// 3 Target, 4 Center, 5 Exit; the walk: 0 Target or 1 Exit); the key read.</summary>
    PodAimKey Menu(IReadOnlyList<byte> entries);
    /// <summary>PoD <c>tpov_0135:0429</c>: the view centred on a square.</summary>
    void View(int x, int y);
    /// <summary>PoD <c>tpov_0135:0a4d</c>(x, y, mode, direction): a square drawn (mode 2 the cursor, 0 plain, 3 the
    /// target).</summary>
    void Draw(int x, int y, int mode, int dir);
    /// <summary>PoD <c>tpov_0135:141f</c>(creature, 3, 1): its panel.</summary>
    void Panel(EclCharacter c);
    /// <summary>PoD <c>tpov_00ec:0c95</c>: the creature shown (DS:AEEF = 1 first).</summary>
    void Show(EclCharacter c);
    /// <summary>PoD <c>tpov_00ec:1f07</c>(from x, from y, to x, to y, 1, 0): the cursor flown between squares.</summary>
    void Flight(int fromX, int fromY, int toX, int toY);
    /// <summary>Root 0142:0217(a, b, c, d): a part of the text window cleared (the arguments in the order pushed).</summary>
    void ClearText(int a, int b, int c, int d);
    /// <summary>The range line in attack mode ("Range = n", root 047F:0354 on row 0x17).</summary>
    void PrintRange(int distance);
    /// <summary>DS:94E2 + 16·type: the range of a weapon type (Aim's range 0xFF).</summary>
    byte WeaponRange(EclCharacter c);
    /// <summary>The readied weapon's presence (+0x1AB not nil).</summary>
    bool HasWeapon(EclCharacter c);
    /// <summary>PoD <c>tpov_00ec:3280</c>: a ranged weapon readied.</summary>
    bool Ranged(EclCharacter c);
    /// <summary>PoD <c>tpov_00ec:330e</c>(creature, var item): ammunition; the item (opaque) when there is.</summary>
    bool Ammo(EclCharacter c, out object? item);
    /// <summary>PoD <c>tpov_00ec:32c3</c>: the weapon may be thrown.</summary>
    bool Throwable(EclCharacter c);
    /// <summary>PoD <c>tpov_00ec:2a6f</c>(creature, 1, 0): the enemies within range 1.</summary>
    int EnemiesNear(EclCharacter c);
    /// <summary>PoD <c>tpov_00ec:2c22</c>(a, b): the distance.</summary>
    int Distance(EclCharacter a, EclCharacter b);
    /// <summary>PoD <c>tpov_0108:2254</c>: the attack-an-ally question answered yes.</summary>
    bool AskAttackAlly();
    /// <summary>The ally attack accepted (DS:AE8C and byte 0x35 of the global area := 1).</summary>
    void AllyAttacked();
    /// <summary>PoD <c>tpov_00a1:182a</c>(creature, target): the attack set up.</summary>
    void PrepareAttack(EclCharacter c, EclCharacter? target);
    /// <summary>PoD <c>tpov_00a1:18b9</c>(creature, target, 0, ammunition, var done): the attack; returns done.</summary>
    bool Attack(EclCharacter c, EclCharacter? target, object? ammo, bool done);
}

public sealed partial class PodAim
{
    /// <summary>DS:AAE5, the aim's state for the screen: 1 while aiming, 3 after a walk left without a target, 4 when a
    /// target was taken or the cursor starts off the aimer.</summary>
    public byte AimState { get; private set; }

    /// <summary>DS:AB0D := 0xFF when the list's first pick is not the aimer (null = untouched).</summary>
    public byte? AimCursorFlag { get; private set; }

    /// <summary>What the aim's menu is on when <see cref="IPodAimHost.Menu"/> is asked (display only, for a host that draws
    /// the menu itself): the creature (none), the square (the walk's DS:AEE5 / AEE6), the distance (half squares ÷ 2), the
    /// sight walk reaching the square, the walk's menu or Aim's, the attack mode and the range.</summary>
    public readonly record struct AimMenuView(EclCharacter? Creature, int X, int Y, int Distance, bool Reached, bool Walk,
        byte Attack, byte Range);

    /// <summary>The menu's <see cref="AimMenuView"/>, set before each <see cref="IPodAimHost.Menu"/>.</summary>
    public AimMenuView MenuView { get; private set; }

    /// <summary>The aim's candidates (the list at the aim's frame − 0xDB + 3k: slot, distance, direction) and the index.</summary>
    private readonly List<CombatMap.Target> _aimList = [];
    private int _aimIndex;

    /// <summary>
    /// PoD <c>tpov_00a1:3713</c>(creature, range, attack mode, squares allowed, creatures allowed, var done, var result),
    /// the player's Aim (Curse <c>tpov_008d:3b25</c>, SotSB <c>tpov_00c9:37db</c>), with its nested routines PoD
    /// <c>tpov_00a1:3586</c> (the list), PoD <c>tpov_00a1:3344</c> / PoD <c>tpov_00a1:349f</c> (the step), PoD <c>tpov_00a1:2abb</c> (the menu), PoD
    /// <c>tpov_00a1:2de8</c> / PoD <c>tpov_00a1:30f0</c> (the walk) and PoD <c>tpov_00a1:2ca5</c> (the attack). docs/re/pod-combat-ai.md section 11. Range 0xFF is the
    /// weapon's (none: 1); 0 or 0xFF → 1. The view centres on the aimer; the list is the area search from its square
    /// (range and cone 0xFF, its size) kept to the creatures the target test (own side no) passes, the first pick the
    /// aimer's target when listed; the step flies the cursor. The menu offers Target when the distance (walls ignored)
    /// is within the range, the square allowed, and: in attack mode 0 a creature with creatures allowed or none with
    /// squares allowed; else not the aimer and, with a ranged weapon, ammunition and no enemy near unless throwable.
    /// Keys: Next / Prev step (allowed again); Manual walks (<see cref="AimWalk"/>): a target taken there ends the aim
    /// as Target, else the walk's square and creature stay; Target takes the creature and square (done) and in attack
    /// mode 1 makes the attack; Center redraws; Exit and an extended Escape end it (not done). An extended key other
    /// than Escape does nothing. Returns done; <paramref name="result"/> the creature and square (cleared when not done
    /// through the walk's Escape or the attack's refusal).
    /// </summary>
    public bool PlayerAimRun(IPodAimHost host, EclCharacter creature, byte range, byte attack, bool squares, bool creaturesOk,
        out (EclCharacter? Creature, int X, int Y) result)
    {
        AimState = 1;
        AimCursorFlag = null;
        result = (null, 0, 0);
        bool done = false;
        byte db = range;
        if (db == 0xFF)
            db = host.HasWeapon(creature) ? host.WeaponRange(creature) : (byte)1;
        if (db is 0 or 0xFF)
            db = 1;
        var (sx, sy) = Square(creature);
        host.View(sx, sy);
        AimList(host, creature, sx, sy);
        var cand = AimStep(host, creature, 0);
        if (!ReferenceEquals(cand, creature))
        {
            AimCursorFlag = 0xFF;
            AimState = 4;
        }
        var (cx, cy) = Square(cand);
        bool allowed = true, end = false;
        while (!end)
        {
            var key = AimMenu(host, creature, cand, cx, cy, db, attack, squares, creaturesOk, allowed);
            byte k = key.Key;
            if (!key.Extended)
            {
                switch (k)
                {
                    case 0:
                    case 1:
                        allowed = true;
                        cand = AimStep(host, creature, k == 0 ? (byte)1 : (byte)0xFF);
                        break;
                    case 2:
                    {
                        var walk = AimWalk(host, creature, cx, cy, db, attack, squares, creaturesOk, ref allowed);
                        result = walk.Result;
                        cand = result.Creature;
                        (cx, cy) = (result.X, result.Y);
                        if (allowed && walk.Done)
                        {
                            k = 3;
                            end = true;
                            AimState = 4;
                            done = true;
                            if (attack == 1)
                                done = AimAttack(host, creature, cand, ref result);
                            if (!done)
                                host.Draw(cx, cy, 0, 8);
                        }
                        else
                        {
                            if (!walk.Done)
                                host.Show(creature);
                            if (Fight.Dqk && !walk.Done && _aimList.Count > 0)
                            {
                                // 0x2853D: a walk left without a target is as if never made, the list's creature aimed at again
                                allowed = true;
                                cand = Map.SlotCreature(_aimList[_aimIndex - 1].Slot) ?? creature;
                            }
                            AimState = 3;
                        }
                        break;
                    }
                    case 3:
                        result = (cand, cx, cy);
                        done = true;
                        if (attack == 1)
                            done = AimAttack(host, creature, cand, ref result);
                        if (!done)
                            host.Draw(cx, cy, 0, 8);
                        end = true;
                        break;
                    case 4:
                        host.Draw(cx, cy, 0, 8);
                        break;
                    case 5:
                        host.Draw(cx, cy, 0, 8);
                        end = true;
                        break;
                }
            }
            else if (k == 0x1B)
            {
                host.View(cx, cy);
                host.Draw(sx, sy, 0, 8);
                k = 5;
                end = true;
            }
            if (k is 0 or 1 or 3 && cand is not null)
                (cx, cy) = Square(cand);
        }
        if (attack != 0)
            host.ClearText(0, 0x17, 0x27, 0x17);
        return done;
    }

    /// <summary>PoD <c>tpov_00a1:3586</c>: the aim's list (see <see cref="PlayerAimRun"/>), index 1 or the aimer's
    /// target's entry (the last such).</summary>
    private void AimList(IPodAimHost host, EclCharacter creature, int x, int y)
    {
        _aimIndex = 1;
        _aimList.Clear();
        Map.PodAreaSearch(x, y, 0xFF, 0xFF, Size(creature));
        var target = Fight.Record(creature).Other;
        foreach (var t in Map.Targets)
        {
            var c = Map.SlotCreature(t.Slot);
            if (!CanTarget(false, c, creature))
                continue;
            _aimList.Add(t);
            if (c is not null && ReferenceEquals(c, target))
                _aimIndex = _aimList.Count;
        }
    }

    /// <summary>
    /// PoD <c>tpov_00a1:3344</c>(step) with its tail PoD <c>tpov_00a1:349f</c>: the entry's creature (nil: the aimer) and square
    /// (the slot's, DS:9EF1 + 4·slot); the index moves by <paramref name="step"/> (a byte: 0xFF back), 0 wrapping to the
    /// count and past the count to 1; the new entry's creature, unless it is nil or its square has x or y below 0
    /// (then the old one stays), with the cursor flown from the old square to the new. An empty list halts the
    /// program (it cannot be: the aimer always lists itself on ground it can see from); here the aimer stays.
    /// </summary>
    private EclCharacter? AimStep(IPodAimHost host, EclCharacter creature, byte step)
    {
        if (_aimList.Count == 0)
            return creature;
        int oldSlot = _aimList[_aimIndex - 1].Slot;
        var old = Map.SlotCreature(oldSlot) ?? creature;
        var (ox, oy) = Map.SlotPosition(oldSlot);
        int idx = (byte)(_aimIndex + step);
        if (idx == 0)
            idx = _aimList.Count;
        if (idx > _aimList.Count)
            idx = 1;
        if (Fight.Dqk && step != 0)
            idx = DqkSkipOwn(idx, step == 1 ? 1 : -1); // 0x281C5
        _aimIndex = idx;
        int slot = _aimList[idx - 1].Slot;
        var now = Map.SlotCreature(slot);
        var (nx, ny) = Map.SlotPosition(slot);
        if (now is null || nx < 0 || ny < 0)
            return old;
        host.Flight(ox, oy, nx, ny);
        return now;
    }

    /// <summary>PoD <c>tpov_00a1:2abb</c>: the aim's menu on (x, y) and <paramref name="cand"/> (see
    /// <see cref="PlayerAimRun"/>); the distance is the sight walk from the aimer with the arena's line mode 1.</summary>
    private PodAimKey AimMenu(IPodAimHost host, EclCharacter creature, EclCharacter? cand, int x, int y, byte range,
        byte attack, bool squares, bool creaturesOk, bool allowed)
    {
        var (fx, fy) = Square(creature);
        byte mode = Map.Arena.LineMode;
        Map.Arena.LineMode = 1;
        int tx = x, ty = y, d = 0xFF;
        Map.PodSightWalk(fx, fy, ref tx, ref ty, ref d);
        Map.Arena.LineMode = mode;
        d >>= 1;
        if (attack != 0)
            host.PrintRange(d);
        var entries = new List<byte> { 0, 1, 2 };
        bool offered = false;
        if (range >= d && allowed)
        {
            if (attack == 0)
                offered = (creaturesOk && cand is not null) || (squares && cand is null);
            else if (!ReferenceEquals(cand, creature))
                offered = (!host.Ranged(creature) ||
                           (host.Ammo(creature, out _) && (host.EnemiesNear(creature) == 0 || host.Throwable(creature)))) &&
                          (cand is not null || attack != 1); // fixed: no attack on nothing (original-bugs.md); asked as before
        }
        if (offered)
            entries.Add(3);
        entries.Add(4);
        entries.Add(5);
        if (cand is not null)
        {
            host.Panel(cand);
            host.Show(cand);
        }
        MenuView = new AimMenuView(cand, x, y, d, true, false, attack, range);
        return host.Menu(entries);
    }

    /// <summary>The walk's outcome: done (a target taken) and the result (creature, square).</summary>
    private readonly record struct AimWalkResult(bool Done, (EclCharacter? Creature, int X, int Y) Result);

    /// <summary>
    /// PoD <c>tpov_00a1:2de8</c> with its tail PoD <c>tpov_00a1:30f0</c>, the Manual walk from (x, y): each round the cursor square is
    /// drawn (mode 2), moved one step in the direction (8: none) and kept to x 0..0x31, y 0..0x18; the square's slot and
    /// terrain (PoD <c>tpov_0135:060f</c>); allowed when the sight walk from the aimer reaches it within 0xFF (attack
    /// mode: the range line, or the line cleared when not); the creature there (a slot's, or a body's on terrain 0x1F, the
    /// last body listed on the square) shown, else the line cleared; not allowed past the range or on a square of cost
    /// 0xFF; with a creature, not allowed unless the target test (own side yes) passes and creatures are allowed, and in
    /// attack mode 1 not on the aimer or a body, nor with a ranged weapon short of ammunition or with an enemy near and
    /// no throw; without one, unless squares are allowed. The menu is Target (allowed) or Exit. Its key 0 takes the
    /// creature and square (done); 1 and an extended Escape leave (not done, the result cleared to the starting square);
    /// the extended arrows (0x48, 0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47) set the direction 0..7, a space redraws
    /// the square; any other key stays still.
    /// </summary>
    private AimWalkResult AimWalk(IPodAimHost host, EclCharacter creature, int x, int y, byte range, byte attack,
        bool squares, bool creaturesOk, ref bool allowed)
    {
        sbyte cx = (sbyte)x, cy = (sbyte)y;
        (EclCharacter? Creature, int X, int Y) result = (null, 0, 0);
        bool done = false;
        int key = 0xFF, dir = 8;
        var (fx, fy) = Square(creature);
        while (key > 1)
        {
            host.Draw(cx, cy, 2, dir);
            cx = (sbyte)(cx + CombatTables.DirDx[dir]);
            cy = (sbyte)(cy + CombatTables.DirDy[dir]);
            if (cx < 0)
                cx = 0;
            if (cy < 0)
                cy = 0;
            if (cx > 0x31)
                cx = 0x31;
            if (cy > 0x18)
                cy = 0x18;
            var (slot, terrain) = Map.Contents(cx, cy);
            allowed = false;
            int tx = cx, ty = cy, d = 0xFF;
            bool reached = Map.PodSightWalk(fx, fy, ref tx, ref ty, ref d);
            if (reached)
            {
                allowed = true;
                if (attack != 0)
                    host.PrintRange(d >> 1);
            }
            else if (attack != 0)
                host.ClearText(0, 0x17, 0x27, 0x17);
            d >>= 1;
            EclCharacter? c = null;
            if (allowed)
            {
                if (slot > 0)
                    c = Map.SlotCreature(slot);
                else if (Map.IsPodBody(terrain))
                    foreach (var b in Map.Bodies)
                        if (b is not null && (byte)b.X == (byte)cx && (byte)b.Y == (byte)cy)
                            c = b.Creature;
            }
            if (c is not null)
                host.Show(c);
            else
                host.ClearText(0x17, 1, 0x26, 0x15);
            if (range < d || Map.Tables.Cost(terrain) == 0xFF)
                allowed = false;
            if (c is not null)
            {
                if (!CanTarget(true, c, creature) || !creaturesOk)
                    allowed = false;
                if (attack == 1)
                {
                    if (ReferenceEquals(c, creature) || (slot == 0 && (Fight.Dqk ? terrain == 0x1F : Map.IsPodBody(terrain))))
                        allowed = false;
                    else if (host.Ranged(creature) && !(Fight.Dqk && d == 1 && host.Throwable(creature)) && // 0x27BFC: in reach of the hand
                             (!host.Ammo(creature, out _) || (host.EnemiesNear(creature) > 0 && !host.Throwable(creature))))
                        allowed = false;
                }
            }
            else if (!squares)
                allowed = false;
            MenuView = new AimMenuView(c, cx, cy, d, reached, true, attack, range);
            var k = host.Menu(allowed ? [0] : [1]);
            key = k.Key;
            if (k.Extended)
            {
                switch (key)
                {
                    case 0x48: dir = 0; break;
                    case 0x49: dir = 1; break;
                    case 0x4D: dir = 2; break;
                    case 0x51: dir = 3; break;
                    case 0x50: dir = 4; break;
                    case 0x4F: dir = 5; break;
                    case 0x4B: dir = 6; break;
                    case 0x47: dir = 7; break;
                    case 0x20:
                        host.Draw(cx, cy, 0, 8);
                        dir = 8;
                        break;
                    case 0x1B:
                        done = false;
                        host.View(cx, cy);
                        result = (null, x, y);
                        host.Draw(x, y, 0, 8);
                        host.View(x, y);
                        key = 1;
                        break;
                    default:
                        dir = 8;
                        break;
                }
            }
            else if (key == 0)
            {
                done = true;
                result = (c, cx, cy);
                host.View(cx, cy);
            }
            else if (key == 1)
            {
                done = false;
                host.View(cx, cy);
                result = (null, x, y);
                host.Draw(x, y, 0, 8);
                host.View(x, y);
            }
            else
                dir = 8;
        }
        return new AimWalkResult(done, result);
    }

    /// <summary>
    /// PoD <c>tpov_00a1:2ca5</c>(creature, target, 1, var done, var result), the aim's attack: the ally check
    /// (<see cref="PodFightRules.AllyAttackOk"/>, the target in the first place); refused → the result cleared, not done.
    /// Else the result is the target and its square, the target square drawn (mode 3, at the view origin + 3), the
    /// attack set up (<c>:182a</c>) and made (<c>:18b9</c>) with the ammunition (none when the weapon is ranged,
    /// loaded, throwable and the target at distance 1); its done is the answer.
    /// </summary>
    private bool AimAttack(IPodAimHost host, EclCharacter creature, EclCharacter? cand,
        ref (EclCharacter? Creature, int X, int Y) result)
    {
        // fixed (original-bugs.md): the program goes on with no creature (a walk's square in attack mode with squares
        // allowed) and reads its side and square through a nil pointer; here that is no attack
        bool done = cand is not null && PodFightRules.AllyAttackOk(cand, creature, host.AskAttackAlly, host.AllyAttacked);
        if (!done)
        {
            result = (null, 0, 0);
            return false;
        }
        var (x, y) = Square(cand);
        result = (cand, x, y);
        host.Draw((sbyte)Map.Arena.Bytes[2] + 3, (sbyte)Map.Arena.Bytes[3] + 3, 3, 8);
        host.PrepareAttack(creature, cand);
        object? ammo = null;
        if (host.Ranged(creature) && host.Ammo(creature, out ammo) && host.Throwable(creature) &&
            cand is not null && host.Distance(creature, cand) == 1)
            ammo = null;
        return host.Attack(creature, cand, ammo, true);
    }
}
