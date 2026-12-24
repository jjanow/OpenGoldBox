using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's player aim in a fight on the menu's chooser: the menu's Aim (PoD <c>tpov_00a1:3713</c>,
/// <see cref="PodAim.PlayerAimRun"/>) and the player's spell aim (the pick <c>tpov_00a1:1f46</c> with ai 0 and its aim
/// <c>:1e3e</c>, <see cref="PodAim.Pick"/>), taken when <see cref="Fight.Pod"/> is set and the fight has PoD's aim
/// unit and combat map. <see cref="PodMenuAimHost"/> answers the program's menus through
/// <see cref="IFightMenuChooser.ChooseAim"/> / <see cref="IFightMenuChooser.ChooseManual"/>, so the keys, clicks and pad
/// of the shared aim drive it.
/// </summary>
public sealed partial class FightMenu
{
    /// <summary>A PoD fight that runs PoD's own player aim.</summary>
    private bool PodAiming => Fight.Pod && Fight.PodAim is not null && Fight.Map is CombatMap { Pod: true };

    /// <summary>PoD <c>tpov_00a1:3713</c>(creature, range, attack mode, squares, creatures, var done, var result) on the
    /// fight's <see cref="Fight.PodAim"/>: the menu's Aim is (0xFF, 1, 0, 1).</summary>
    private bool PodAimAt(int range, bool attack, bool squares, bool creatures, out EclCharacter? result,
        out (int X, int Y)? square)
    {
        var aim = Fight.PodAim!;
        bool done = aim.PlayerAimRun(new PodMenuAimHost(this, aim), Creature, (byte)range, attack ? (byte)1 : (byte)0,
            squares, creatures, out var r);
        result = done ? r.Creature : null;
        square = done ? (r.X, r.Y) : null;
        return done;
    }

    /// <summary>
    /// PoD's player pick for a cast or an item's spell: <c>tpov_00a1:1f46</c>(var found, ai 0, spell)
    /// (<see cref="PodAim.Pick"/>), its aims <c>:1e3e</c> → Aim <c>:3713</c>(current, the spell's range, 0, area, the
    /// creature flag) through <see cref="PodMenuAimHost"/>, the line for a creature aimed at twice. The pick is handed
    /// to the spell unit whole (<see cref="FightSpells.PodPlayerPick"/>). Returns found, the creatures listed and the
    /// aimed square DS:AE5B / AE5C.
    /// </summary>
    private (bool Picked, List<EclCharacter> Targets, (int X, int Y)? Square) PodAimSpell(FightSpells fs, int spell)
    {
        var aim = EffectHandlers.PodPickAim(Fight, fs); // PoD tpov_00bb:0d5b range, tpov_00ec:2d90 casting level
        var host = new PodMenuAimHost(this, aim);
        aim.PlayerAim = (_, area, takes, range) =>
            aim.PlayerAimRun(host, Creature, range, 0, area, takes, out var r) ? (r.Creature, (r.X, r.Y)) : null;
        aim.PickRepeated = self => Notice(self ? FightNotice.SotsbCannotTargetSelf : FightNotice.AlreadyTargeted,
            Fight.Record(Creature).Other);
        aim.CentreView = host.View;
        bool found = aim.Pick(spell, ai: false);
        fs.PodPlayerPick = (Creature, spell, found, [.. aim.Targets], aim.AimSquare, aim.MultiTarget, aim.OverBudget);
        return (found, [.. aim.Targets.OfType<EclCharacter>()], aim.AimSquare);
    }

    /// <summary>
    /// PoD <c>tpov_00a1:24cd</c>(0, 0, var done), the turn menu's Cast (<see cref="Game.PodCast.Cast"/>) on the turn order
    /// DS:AEED / DS:B011 (<see cref="Fight.PodOrder"/>, <see cref="Fight.PodSlot"/>), with <see cref="PodMenuCastHost"/>.
    /// Outside the turn loop (the creature not in its slot: a test calling the menu alone) the shared Cast.
    /// </summary>
    internal bool PodCastDefault(EclCharacter c)
    {
        var order = (IList<EclCharacter?>)(object)Fight.PodOrder;
        int at = Fight.PodSlot;
        if (Fight.Spells is not FightSpells fs || at < 1 || at > order.Count || !ReferenceEquals(order[at - 1], c))
            return Cast();
        bool done = Game.PodCast.Cast(new PodMenuCastHost(this), Fight, fs.Table, 0, 0, order, ref at);
        Fight.PodSlot = at; // lowered when the caster moved down: the loop runs the slot again
        return done;
    }

    /// <summary><see cref="IPodCastHost"/> on the menu: the spell list is the chooser's
    /// (<see cref="IFightMenuChooser.ChooseSpell"/>), the cast now the menu's (its aim PoD's, <see cref="AimSpell"/>), the
    /// lines the chooser's notices.</summary>
    internal sealed class PodMenuCastHost(FightMenu menu) : IPodCastHost
    {
        public byte ChooseSpell() =>
            menu.Chooser.ChooseSpell(menu, menu.Fight.Spells.Castable(menu.Fight, menu.Creature)) is int s and > 0 and < 256
                ? (byte)s : (byte)0;
        public void CannotCastHere() => menu.Notice(FightNotice.CampOnlySpell);
        public void FailsUnderWater() => menu.Notice(FightNotice.DqkNoEffectUnderwater);
        public void PlayerCastScreen(EclCharacter caster) { }
        public void CastNow(int spell, byte flag) => menu.CastNow(spell, false);
        public bool AfterCast(EclCharacter caster)
        {
            menu.Fight.EndActions(caster);
            return true;
        }
        public void Begins(EclCharacter caster) => menu.Notice(FightNotice.BeginsCasting, caster);
        public int RollD2() => FightRules.Dice(menu.Fight.Random, 1, 2);
    }

    /// <summary>
    /// <see cref="IPodAimHost"/> on the menu: the view, panel and weapon calls are PoD's ports
    /// (<see cref="PodAimHostBase"/> on the map's <see cref="CombatMap.PodSquares"/>); the menus go to the chooser with
    /// what <see cref="PodAim.MenuView"/> says they are on; the text lines are the chooser's (it draws the range line and
    /// the panel with the menu); the cursor flies by <see cref="FightState.Flight"/>; the ally question is
    /// <see cref="IFightMenuChooser.ConfirmAttackAlly"/>; the attack is <see cref="Fight.Attack"/> (the note
    /// <c>tpov_00a1:182a</c> and the attack <c>:18b9</c>).
    /// </summary>
    internal sealed class PodMenuAimHost(FightMenu menu, PodAim aim)
        : PodAimHostBase(((CombatMap)menu.Fight.Map!).PodSquares, menu.Fight.Items)
    {
        /// <summary>The walk's extended cursor keys by direction 0..7 (PoD <c>tpov_00a1:2de8</c>).</summary>
        private static readonly byte[] CursorScan = [0x48, 0x49, 0x4D, 0x51, 0x50, 0x4F, 0x4B, 0x47];

        private Fight Fight => menu.Fight;

        public override bool Ammo(EclCharacter c, out object? item)
        {
            bool found = Fight.PodFindAmmo(c, out var ammo); // none under water in Dark Queen
            item = ammo;
            return found;
        }

        /// <summary>DS:AAE5 as the aim last wrote it (<see cref="PodAim.AimState"/>); 0 = to pass on at the next menu.</summary>
        private byte _seenLit;

        /// <summary>
        /// PoD <c>tpov_0108:1009</c> on Aim's menu (Next Prev Manual [Target] Center Exit) or the walk's one word
        /// (Target or Exit). The menu routine returns only its entries' codes and extended keys: a Target not offered
        /// is asked again (up to the menu's rejection cap, then Exit). Aim: a key Aim has no use for is an extended key
        /// that does nothing. The walk: a direction is its cursor key, Center a space, Exit Escape, Target the lit word
        /// (Target where offered, else Exit).
        /// </summary>
        public override PodAimKey Menu(IReadOnlyList<byte> entries)
        {
            var v = aim.MenuView;
            if (v.Walk)
            {
                var view = new ManualView(v.X, v.Y, v.Creature, v.Distance, v.Range, entries[0] == 0, v.Attack != 0)
                {
                    LineReached = v.Reached,
                };
                _seenLit = 0; // the walk's menu leaves DS:AAE5 on its word; the aim writes it again after the walk
                var input = menu.Chooser.ChooseManual(menu, view);
                if (input.IsDirection)
                    return new PodAimKey(CursorScan[input.Direction], true);
                if (input == ManualInput.Center)
                    return new PodAimKey(0x20, true);
                if (input == ManualInput.Target)
                    return new PodAimKey(entries[0], false);
                return new PodAimKey(0x1B, true);
            }
            bool offered = entries.Contains((byte)3);
            int dist = v.Distance;
            // DS:AAE5 (1-based, the lit word of tpov_0108:1009): the aim's own writes (1 at the start, 4 with the cursor
            // off the aimer or a target taken, 3 after a walk) light that word; between them the menu keeps the word it
            // answered (the chooser's shared highlight)
            int? lit = aim.AimState != _seenLit ? Math.Clamp(aim.AimState - 1, 0, entries.Count - 1) : null;
            _seenLit = aim.AimState;
            while (true)
            {
                var aimView = new AimView(v.Creature, dist, v.Range, offered)
                {
                    Attack = v.Attack != 0, Square = (v.X, v.Y), Lit = lit,
                };
                switch (menu.Chooser.ChooseAim(menu, aimView))
                {
                    case AimKey.Next:
                        return new PodAimKey(0, false);
                    case AimKey.Prev:
                        return new PodAimKey(1, false);
                    case AimKey.Manual:
                        return new PodAimKey(2, false);
                    case AimKey.Target when offered:
                        return new PodAimKey(3, false);
                    case AimKey.Target:
                        if (menu.Reject())
                            return new PodAimKey(5, false);
                        continue;
                    case AimKey.Center:
                        return new PodAimKey(4, false);
                    case AimKey.Other:
                        return new PodAimKey(0, true);
                    default:
                        return new PodAimKey(5, false);
                }
            }
        }

        /// <summary>PoD <c>tpov_00ec:0c95</c>: the chooser shows the creature with its menu.</summary>
        public override void Show(EclCharacter c) { }

        /// <summary>PoD <c>tpov_00ec:1f07</c>: the aim cursor's flight (<see cref="FlightAnimation.AimCursor"/>).</summary>
        public override void Flight(int fromX, int fromY, int toX, int toY) =>
            Fight.State.Flight?.Invoke(FlightAnimation.AimCursor(fromX, fromY, toX, toY));

        /// <summary>Root 0142:0217: the chooser draws the text rows with its menu.</summary>
        public override void ClearText(int a, int b, int c, int d) { }

        /// <summary>The range line: the chooser's, from <see cref="PodAim.MenuView"/>.</summary>
        public override void PrintRange(int distance) { }

        /// <summary>PoD <c>tpov_00ec:2a6f</c>(creature, 1, 0) (<see cref="PodAim.NearList"/>).</summary>
        public override int EnemiesNear(EclCharacter c) => aim.NearList(c, 1, false).Count;

        /// <summary>PoD <c>tpov_0108:2254</c> with "attack ally?" (DS:21A1) on the creature the menu was on.</summary>
        public override bool AskAttackAlly() =>
            menu.Chooser.ConfirmAttackAlly(menu, aim.MenuView.Creature ?? menu.Creature);

        public override void AllyAttacked() => Fight.PodAllyAttack();

        /// <summary>PoD <c>tpov_00a1:182a</c>: made by <see cref="Fight.Attack"/> with the attack (one note).</summary>
        public override void PrepareAttack(EclCharacter c, EclCharacter? target) { }

        /// <summary>PoD <c>tpov_00a1:182a</c> + <c>:18b9</c> (<see cref="Fight.Attack"/>, not from behind, the ammunition).</summary>
        public override bool Attack(EclCharacter c, EclCharacter? target, object? ammo, bool done)
        {
            if (target is null)
                return false;
            bool d = Fight.Attack(c, target, false, ammo as byte[]).ActionsDone;
            Fight.AimCellRedrawn?.Invoke(target);
            return d;
        }
    }
}
