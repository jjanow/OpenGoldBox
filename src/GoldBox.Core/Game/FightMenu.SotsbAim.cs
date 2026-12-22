using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.3's Aim <c>tpov_00c9:37db</c> and its cursor walk <c>:302d</c> (read s156, lanes X
/// and F3; docs/re/sotsb-party.md section 8 "Aim", "The cursor walk"), taken when <see cref="Fight.Sotsb"/> is set
/// (<see cref="AimAt"/>). Checked: <c>sotsb_round_oracle.py --aim</c> (SotsbAimProgramTests).
/// Champions of Krynn v1.2 has the same Aim (<c>tpov_0088:3b80</c>, menu <c>:3026</c>, walk <c>:33ce</c>, list
/// <c>:38d2</c>, step <c>:39ad</c>) with its own rules under it (<c>FightMenu.CokAim.cs</c>): <see cref="Fight.Cok"/>
/// takes it too.
/// </summary>
public sealed partial class FightMenu
{
    /// <summary>Tests: answers Aim's attack <c>:2e7c</c> in place of <see cref="SotsbTargetAttack"/> (the target may be
    /// none: the program calls it so after a walk in square mode).</summary>
    internal Func<EclCharacter?, bool>? SotsbAimAttackSeam;

    /// <summary>
    /// <c>tpov_00c9:37db</c>(creature, range, attack mode, squares allowed, creatures allowed, var done, var result): the
    /// result (7 bytes) and done cleared; range 0xFF from the weapon (<see cref="AimRange"/>: item byte 12 − 1, none 1;
    /// 0 or 0xFF → 1). The candidate list <c>:353b</c> is the area search from the creature (range 0x7F,
    /// <c>tpov_0186:08d1</c>) <b>kept only where the target test <c>:1144</c> passes</b>
    /// (<see cref="FightMoves.CanTargetSotsb"/>); the step <c>:3610</c> starts on its first entry and moves only for N
    /// (+1) and P (−1), wrapping, and every call flies the cursor (<c>tpov_0151:1a5e</c>) from the old entry's square to
    /// the new one's (its own at the start). The menu <c>:2c85</c> is on a creature (or none) and a square: "Range = n"
    /// in attack mode (the path from the aimer to the square with walls ignored, <see cref="CombatMap.Distance(int,int,int,int)"/>),
    /// the creature's panel, then Next Prev Manual [Target] Center Exit through <c>tpov_016b:03c9</c> with extended keys
    /// allowed. Target is shown when the distance is within the range and the square's "allowed" byte is set (1 on a
    /// list entry; after a walk the walk's own); in attack mode also not on the aimer, and with a ranged weapon
    /// (<c>tpov_0151:3466</c>) only with ammunition (<c>:34fd</c>) and no adjacent enemy (<c>:2b70</c>) unless
    /// throwable (<c>:34a9</c>). The creatures-allowed byte is not tested here (only the walk tests it). <b>An extended
    /// key (DS:8A62 set) does nothing</b>: the cursor keys, keypad '+' and the digits through DS:33ED are read and
    /// dropped (corrected s156 lane F3: the CMP at <c>:390e</c>). Keys: N / P step; C centres; M runs the walk
    /// <see cref="SotsbWalk"/> from the menu's square: with a target taken (Target or Return on Target) that is a
    /// Target (DS:8A61 = 4); else the menu goes on with what the walk left (DS:8A61 = 3): on Escape no creature on the
    /// starting square, its allowed byte that of the last square walked. T stores the creature and its square, done := 1,
    /// and in attack mode the attack <c>:2e7c</c> (<see cref="SotsbTargetAttack"/>, which can clear done). <b>The loop
    /// ends on a key of the set CS:0x37BB {Escape (0), Return, E, T}</b>: a Target ends the aim whether the attack was
    /// made or not. <b>Original bug fixed</b> (docs/re/original-bugs.md): after a walk left by Escape the menu can offer
    /// Target with no creature, and T then attacks nothing (<c>:2e7c</c> reads a nil pointer) or hands a creature
    /// spell no creature; here no creature is offered only when squares are allowed.
    /// </summary>
    private bool SotsbAim(int range, bool attack, bool squaresAllowed, bool creaturesAllowed, out EclCharacter? result,
        out (int X, int Y)? square)
    {
        var c = Creature;
        result = null;
        square = null;
        range = range == RangeFromWeapon ? AimRange(c, Fight.Items) : (byte)range;
        if (range is 0 or 0xFF)
            range = 1;
        var list = SotsbAimList(c);
        if (list.Count == 0 || Fight.Geometry is not CombatMap map)
            return false; // the creature itself always passes :1144; an empty list cannot happen in a fight
        // DKoK tpov_0089:36f2 starts on the creature's remembered target (combat +0xA) when the list has it
        int idx = Fight.Dkk && Fight.Record(c).Other is { } last ? Math.Max(0, list.IndexOf(last)) : 0;
        AimFlight(list[idx], list[idx]);
        EclCharacter? cand = list[idx];
        var at = map.Position(cand);
        bool allowed = true;
        while (true)
        {
            var (cx, cy) = map.Position(c);
            int dist = map.Distance(cx, cy, at.X, at.Y);
            bool offered = SotsbTargetOffered(c, cand, dist, range, attack, allowed, squaresAllowed);
            var view = new AimView(cand, dist, range, offered) { Attack = attack, Square = at };
            var key = Chooser.ChooseAim(this, view);
            switch (key)
            {
                case AimKey.Next:
                case AimKey.Prev:
                {
                    int from = idx;
                    idx = Wrap(idx + (key == AimKey.Prev ? -1 : 1), list.Count);
                    AimFlight(list[from], list[idx]);
                    cand = list[idx];
                    at = map.Position(cand);
                    allowed = true;
                    break;
                }
                case AimKey.Manual:
                {
                    var walk = SotsbWalk(at, range, attack, squaresAllowed, creaturesAllowed);
                    cand = walk.Creature;
                    at = walk.Square;
                    allowed = walk.Allowed;
                    if (walk.Done && walk.Allowed)
                        return SotsbAimTarget(cand, at, attack, out result, out square);
                    break;
                }
                case AimKey.Target:
                    if (!offered)
                        break; // the menu routine returns only its entries' hotkeys
                    return SotsbAimTarget(cand, at, attack, out result, out square);
                case AimKey.Center:
                case AimKey.Other:
                    break;
                default:
                    return false; // E, Escape
            }
        }
    }

    /// <summary>Aim's T (and M with a target): the result is the creature (or none) and its square, done := 1; in attack
    /// mode the attack <c>:2e7c</c> decides done. Returns done; the result is kept only when done.</summary>
    private bool SotsbAimTarget(EclCharacter? cand, (int X, int Y) at, bool attack, out EclCharacter? result,
        out (int X, int Y)? square)
    {
        result = null;
        square = null;
        if (attack && Fight.Cok && cand is not null && Fight.Geometry is CombatMap map)
            at = map.Position(cand); // CoK :3219 leaves the target's own square, not the one walked to
        bool done = !attack || (SotsbAimAttackSeam is { } seam ? seam(cand) : cand is not null && AimAttack(cand));
        if (cand is not null)
            Fight.AimCellRedrawn?.Invoke(cand);
        if (done)
        {
            result = cand;
            square = at;
        }
        return done;
    }

    /// <summary>What the walk <c>tpov_00c9:302d</c> leaves: done (a target taken), the last square's allowed byte, the
    /// creature (none on Escape) and the square (the starting one on Escape).</summary>
    internal readonly record struct SotsbWalkResult(bool Done, bool Allowed, EclCharacter? Creature, (int X, int Y) Square);

    /// <summary>
    /// The cursor walk <c>tpov_00c9:302d</c>(…, x, y) from Aim's M: DS:8E21 = 1, the cursor DS:8E1F / 8E20 = the menu's
    /// square, no step at first. Each pass: the cursor steps by the direction tables DS:1A91 / DS:1A9A, clamped to
    /// 0..49 × 0..24; the square read (<c>tpov_018b:0483</c>: terrain, slot); allowed = the path <c>tpov_0186:03e3</c>
    /// from the aimer reaches it (walls block; in attack mode "Range = " path / 2 on row 23, else that row cleared);
    /// the creature there is the slot's, or on a body square (terrain 0x1E / 0x1C, slot 0) the last body listed on it
    /// (DS:868E + 7k); its panel, or the panel cleared. Not allowed when path / 2 is above the range or the terrain's
    /// cost is 0xFF; with no creature, unless squares are allowed; with one, when <c>:1144</c> fails or creatures are not
    /// allowed, and in attack mode when it is the aimer or a body, or with a ranged weapon no ammunition, or an adjacent
    /// enemy and not throwable. The menu <c>tpov_016b:03c9</c> with extended keys has <b>one word</b>: "Target"
    /// (CS:300E) when allowed, else "Exit" (CS:3015), after "(Use Cursor keys) ": so Return is T on an allowed square and
    /// E elsewhere (the <c>[?]</c> of s156 settled: Return never takes a square Target is not shown on), T works only on
    /// an allowed square and E only elsewhere; Escape always. T / Return → done, the creature (or none) and the cursor
    /// square; E / Escape → not done, no creature, the starting square. The cursor keys (and the digits through DS:33ED,
    /// '4' / '6' too: one word) step 0–7; space (and '5') centres the view (no step); any other key no step.
    /// </summary>
    internal SotsbWalkResult SotsbWalk((int X, int Y) start, int range, bool attack, bool squaresAllowed, bool creaturesAllowed)
    {
        var c = Creature;
        var map = (CombatMap)Fight.Geometry;
        var (x, y) = start;
        int dir = CombatTables.Center;
        while (true)
        {
            x = Math.Clamp(x + CombatTables.DirDx[dir], 0, CombatArena.Width - 1);
            y = Math.Clamp(y + CombatTables.DirDy[dir], 0, CombatArena.Height - 1);
            var (slot, ground) = map.Contents(x, y);
            var (cx, cy) = map.Position(c);
            int tx = x, ty = y, dist = 0xFF;
            bool allowed = map.WalkLine(cx, cy, ref tx, ref ty, ref dist);
            bool reached = allowed;
            dist >>= 1;
            EclCharacter? who = null;
            if (allowed)
            {
                if (slot > 0)
                    who = map.SlotCreature(slot);
                else if (CombatMap.IsBodyGround(ground, Sotsb))
                    foreach (var b in map.Bodies)
                        if (b is not null && (byte)b.X == x && (byte)b.Y == y)
                            who = b.Creature;
            }
            if ((byte)range < dist || map.Tables.Cost((byte)ground) == 0xFF)
                allowed = false;
            if (who is null)
            {
                if (!squaresAllowed)
                    allowed = false;
            }
            else
            {
                if (!AimCanTarget(c, who) || !creaturesAllowed)
                    allowed = false;
                if (attack)
                {
                    if (ReferenceEquals(who, c) || (slot == 0 && CombatMap.IsBodyGround(ground, Sotsb)))
                        allowed = false;
                    else if (AimRangedWeapon(c, out bool throwable)
                             && (!AimHasAmmo(c) || (FightSearch.EnemiesNear(Fight, c, 1).Count > 0 && !throwable)))
                        allowed = false;
                }
            }
            var key = Chooser.ChooseManual(this, new ManualView(x, y, who, dist, range, allowed, attack) { LineReached = reached });
            if (key == ManualInput.Target && allowed)
                return new SotsbWalkResult(true, allowed, who, (x, y));
            if (key == ManualInput.Exit || key == ManualInput.Target)
                return new SotsbWalkResult(false, allowed, null, start); // Return where Target is not shown: its word is Exit
            dir = key.IsDirection ? key.Direction : CombatTables.Center;
        }
    }

    /// <summary><c>tpov_00c9:353b</c>: the area search's creatures (range 0x7F) that pass <c>:1144</c>.</summary>
    internal List<EclCharacter> SotsbAimList(EclCharacter c) =>
        FightSearch.Nearby(Fight, c, AimSearchRange).Where(x => Fight.Dkk
            ? MonsterAi.CanTargetDkk(Fight, c, x) // DKoK tpov_0089:36f2 steps over enemies (and itself) only
            : AimCanTarget(c, x)).ToList();

    /// <summary><c>tpov_00c9:2c85</c>'s Target entry (see <see cref="SotsbAim"/>); <paramref name="dist"/> is the path
    /// to the menu's square. No creature is offered only when squares are allowed (the original-bug fix).</summary>
    internal bool SotsbTargetOffered(EclCharacter c, EclCharacter? cand, int dist, int range, bool attack, bool allowed,
        bool squaresAllowed)
    {
        if (!allowed || dist > range)
            return false;
        if (cand is null && !squaresAllowed)
            return false;
        if (!attack)
            return true;
        if (ReferenceEquals(cand, c))
            return false;
        if (!AimRangedWeapon(c, out bool throwable))
            return true;
        if (!AimHasAmmo(c))
            return false;
        return FightSearch.EnemiesNear(Fight, c, 1).Count == 0 || throwable;
    }

    /// <summary>
    /// SotSB's player pick for a cast or an item's spell: the target pick DS:8A8E = <c>tpov_00c9:1fa1</c>(spell, ai = 0)
    /// (<see cref="FightSpells.SotsbPick"/>, under the oracle), its aims Aim <c>:37db</c>(creature, the spell's range
    /// <c>tpov_0113:0ee1</c>, attack mode 0, squares = area, creatures = the flag <c>:1d7c</c> passes) and its line for a
    /// creature already listed (<see cref="FightNotice.AlreadyTargeted"/>). Returns picked, the creatures listed and the
    /// aimed square DS:8D8B. Before s156 lane F3 the menu took Curse's pick (<see cref="AimSpell"/>'s own loop).
    /// </summary>
    private (bool Picked, List<EclCharacter> Targets, (int X, int Y)? Square) SotsbAimSpell(FightSpells fs, int spell)
    {
        var c = Creature;
        int range = Fight.Spells.Range(Fight, c, spell);
        var (keepAim, keepLine) = (fs.SotsbPlayerAim, fs.SotsbPickRepeated);
        fs.SotsbPlayerAim = (_, area, takes) =>
        {
            _cotabAimTakesCreature = takes;
            try
            {
                return AimAt(range, false, area, out var t, out var sq) && sq is { } s ? (t, s) : null;
            }
            finally
            {
                _cotabAimTakesCreature = true;
            }
        };
        fs.SotsbPickRepeated = (who, self) => Notice(self ? FightNotice.SotsbCannotTargetSelf : FightNotice.AlreadyTargeted, who);
        try
        {
            bool found = fs.SotsbPick(Fight, c, spell, ai: false);
            return (found, [.. fs.Targets.OfType<EclCharacter>()], fs.Aim);
        }
        finally
        {
            (fs.SotsbPlayerAim, fs.SotsbPickRepeated) = (keepAim, keepLine);
        }
    }
}
