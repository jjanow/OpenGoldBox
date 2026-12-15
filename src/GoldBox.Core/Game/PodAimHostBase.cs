using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The parts of <see cref="IPodAimHost"/> that are PoD's own routines, ported (docs/re/pod-combat-ai.md sections 22 and
/// 23): the view calls on <see cref="PodCombatSquares"/> (PoD <c>tpov_0135:0a4d</c>, <c>:141f</c>; <c>:0429</c> only draws), the
/// weapon tests (PoD <c>tpov_00ec:3280</c>, <c>:330e</c>, <c>:32c3</c> on <see cref="PodCombatRows.Readied"/>) and the
/// distance (PoD <c>tpov_00ec:2c22</c>, <see cref="CombatMap.DistancePod"/>). The menus, the text, the creature shown,
/// the cursor flight, the enemies count and the attack stay with the fight kit or the Client.
/// </summary>
public abstract class PodAimHostBase(PodCombatSquares squares, BaseItemTable items) : IPodAimHost
{
    public PodCombatSquares Squares { get; } = squares;
    public BaseItemTable Items { get; } = items;

    public abstract PodAimKey Menu(IReadOnlyList<byte> entries);
    public abstract void Show(EclCharacter c);
    public abstract void Flight(int fromX, int fromY, int toX, int toY);
    public abstract void ClearText(int a, int b, int c, int d);
    public abstract void PrintRange(int distance);
    public abstract int EnemiesNear(EclCharacter c);
    public abstract bool AskAttackAlly();
    public abstract void AllyAttacked();
    public abstract void PrepareAttack(EclCharacter c, EclCharacter? target);
    public abstract bool Attack(EclCharacter c, EclCharacter? target, object? ammo, bool done);

    /// <summary>PoD <c>tpov_0135:0429</c>(y, x): the square redrawn with its creature (drawing only: the shell's screen
    /// draws from the state).</summary>
    public virtual void View(int x, int y) { }

    /// <summary>PoD <c>tpov_0135:0a4d</c>(direction, margin, y, x): the cursor stepped with the scroll margin
    /// (<see cref="PodCombatSquares.Step"/>; the Aim's "mode" is the margin: 0, 2, 3 or 0xFF).</summary>
    public virtual void Draw(int x, int y, int mode, int dir) => Squares.Step(dir, mode, y, x);

    /// <summary>PoD <c>tpov_0135:141f</c>(cursor 1, margin 3, creature) (<see cref="PodCombatSquares.Panel"/>).</summary>
    public virtual void Panel(EclCharacter c) => Squares.Panel(1, 3, c);

    /// <summary>DS:94E2 + 16·type: the readied weapon's range (base item table byte 12).</summary>
    public virtual byte WeaponRange(EclCharacter c) =>
        PodCombatRows.Readied(c, Items)[FightRules.SlotWeapon] is { } w ? Items[w[0x2E], BaseItemTable.Range] : (byte)0;

    /// <summary>The readied weapon pointer (+0x1AB) not nil.</summary>
    public virtual bool HasWeapon(EclCharacter c) => PodCombatRows.Readied(c, Items)[FightRules.SlotWeapon] is not null;

    public virtual bool Ranged(EclCharacter c) => PodCombatRows.HasRangedWeapon(c, Items);

    public virtual bool Ammo(EclCharacter c, out object? item)
    {
        bool found = PodCombatRows.FindAmmo(c, Items, out var ammo);
        item = ammo;
        return found;
    }

    public virtual bool Throwable(EclCharacter c) => PodCombatRows.HasThrowableWeapon(c, Items);

    public virtual int Distance(EclCharacter a, EclCharacter b) => Squares.Map.DistancePod(a, b);
}
