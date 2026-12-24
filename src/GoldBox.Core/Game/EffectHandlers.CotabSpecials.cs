using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Curse's monster specials (docs/re/cotab-spells.md section 10 "The specials"): the eight DS:6FC4 entries tpov_00c2:658f sets
// (0x53, 0x56, 0x58, 0x5A, 0x7E, 0x80, 0x83, 0x84; tpov_0064:2ad8 leaves them alone) and the rays 0x57
// (tpov_008d:42f2). They run in a fight (class 14, the monster's turn; 0x57 class 3 too) and outside one when a handler
// call reaches them there (an item power 0x93 whose effect +0x3D is one of them: no shipped item, s125). They pick
// through DS:72BA entry 0 with ai = 1: in a fight tpov_008d:2231 (FightSpells.PickAuto for the current character),
// outside the camp's tpov_00c2:114d (CampCast.PickFor); the breaths hit through Curse's bolt (tpov_00c2:3986 / :3a44)
// and cone (:17cf). Matched under emulation in and outside a fight (cotab_handler_oracle.py, CotabHandlerTableTests);
// outside a fight the arena is nil and those that read it stop there (s114 fix, CotabArenaNil).
public sealed partial class EffectHandlers
{
    /// <summary>The handlers of this file; true when handled.</summary>
    private bool CotabSpecial(byte id, EclCharacter c, byte[]? node)
    {
        switch (id)
        {
            case 0x53: // tpov_00c2:585e, the stoning gaze
                CotabStoningGaze(c);
                return true;
            case 0x56: // tpov_00c2:5bee, the acid spit
                CotabSpit(c, 0x41, 7, 0x1F, CombatSpit.Acid);
                return true;
            case 0x83: // tpov_00c2:6091, the fire bite
                CotabSpit(c, 0x41, 2, 0x33, CombatSpit.Fire);
                return true;
            case 0x58: // tpov_00c2:5a5d, the lightning breath (PoR's handler 88 on Curse's cells)
                CotabLightningBreath(c, node);
                return true;
            case 0x5A: // tpov_00c2:5d24, the acid breath (a cone)
                CotabConeBreath(c, node, 0x30, 6, 1, enemiesOnly: true, EffectTexts.CotabBreathesAcid);
                return true;
            case 0x80: // tpov_00c2:5f04, the fire breath (a cone)
                CotabConeBreath(c, node, 0x21, 9, 3, enemiesOnly: false, EffectTexts.CotabBreathesFire);
                return true;
            case 0x84: // tpov_00c2:61b1, the thrown lightning
                CotabThrownLightning(c);
                return true;
            case 0x7E: // tpov_00c2:62a4, the paralysing gaze
                CotabParalysingGaze(c);
                return true;
            case 0x57: // tpov_008d:42f2, the rays
                CotabRays(c);
                return true;
            default:
                return false;
        }
    }

    private enum CombatSpit { Acid, Fire }

    /// <summary>The fight (null outside one when none is attached) and the spells (the fight's, else
    /// <see cref="CampSpells"/>), or null with a diagnostic.</summary>
    private (Fight? Fight, FightSpells Spells)? CotabSpecialFight(byte id)
    {
        if (_attached is { Spells: FightSpells s } f)
        {
            // the spells bound to this fight: a monster's special before any cast of the fight found the spells
            // without their fight, so the cone (FightSpells.CotabCone) and the other map reads stopped and only the
            // pick's target was hit (s190 lane F: PoD's poison breath 0x5A hit one member, DOSBox-X the cone's area)
            s.BindFight(f);
            return (f, s);
        }
        if (!InCombat && CampSpells is { } cs)
            return (null, cs);
        Diag($"(b) a host without that part (play wires it): Curse's special 0x{id:X2} needs the spells (FightSpells); skipped");
        return null;
    }

    /// <summary>
    /// Outside a fight the arena DS:6EAC is nil: the fight's end <c>tpov_0057:004b</c> frees it and only the next
    /// fight's start <c>tpov_005d:1030</c> allocates it again (the slots DS:66BD / 66C0 and their creatures DS:6D4F
    /// stay as the last fight left them). A special that then reads the arena (the distance <c>tpov_00ed:2708</c>, the
    /// flight <c>:1aa4</c>, the bolt, the search <c>tpov_008d:3e44</c>) reads the interrupt table and the BIOS data as
    /// terrain, and the distance writes 0000:0006: the machine's data, an original bug (confirmed under emulation, the
    /// handler oracle's camp cases read low memory). Fixed: the special stops at that read, with everything before it
    /// done (docs/re/original-bugs.md). True when the arena is nil.
    /// </summary>
    private bool CotabArenaNil => !InCombat;

    /// <summary>
    /// DS:72BA entry 0 (spell, ai = 1, var done) for the current character: in a fight <c>tpov_008d:2231</c>, the AI's
    /// pick (<see cref="FightSpells.PickAuto"/>): the targets DS:744E / 744F, the aim DS:7573 / 7574 and the combat
    /// record's other creature; outside a fight the camp's <c>tpov_00c2:114d</c> (<see cref="CampCast.PickFor"/>): the
    /// list is the current character, then by the spell's target mode; the specials' spells 0x41, 0x33 and 0x3D are
    /// mode 0 (done 0, the list left as the current character), 0x24 mode 4 (every creature of the list); neither
    /// touches the aim or the other creature. Returns done (DS:7760).
    /// </summary>
    private bool CotabSpecialPick(Fight? f, FightSpells s, int spell)
    {
        if (Current is not { } cur)
        {
            Diag("(b) degenerate: a Curse special's pick with no current character reads DS:6520 = nil; nothing done");
            return false;
        }
        if (!InCombat)
            return CampCast.PickFor(s, spell, cur, List(), CampHooks?.PickMember);
        if (f is null)
        {
            Diag("(b) a host without that part (play wires it): a Curse special's pick in a fight needs the fight; skipped");
            return false;
        }
        return s.PickAuto(f, cur, spell);
    }

    /// <summary>The flight (<c>tpov_00ed:1a59</c>(cell) then <c>:1aa4</c>(from, to, frames, delay)) between two creatures
    /// on the map.</summary>
    private void CotabFly(EclCharacter from, EclCharacter? to, Func<int, int, int, int, FlightAnimation> flight) =>
        Fly(from, to, flight);

    /// <summary>
    /// <c>tpov_00c2:585e</c> (0x53), the stoning gaze (PoR's handler 83 with a pick): the combat record's other creature
    /// cleared, the pick (spell 0x41). With an other creature then: DS:6FBD = it, the text "gazes" (row 10, no pause),
    /// the gaze's flight (cell 0x12, 4 frames, 45 ms). When the gazer carries 0x7F, the first readied item (+0x34) of the
    /// target with 0x76 at +0x2F, +0x30 or +0x31 reflects it: its text on the target (row 12, no pause), the flight
    /// back, and the gazer is the victim (DS:6FBD). The victim saves (type 1); failed: stone (status 7, its text,
    /// <c>tpov_00e3:0014</c>).
    /// </summary>
    private void CotabStoningGaze(EclCharacter c)
    {
        if (CotabSpecialFight(0x53) is not var (f, s))
            return;
        var rec = F.Record(c);
        rec.Other = null;
        CotabSpecialPick(f, s, 0x41);
        if (rec.Other is not { } o)
            return;
        CotabGazeAt(c, o);
    }

    /// <summary>The gaze itself, from its text on (<see cref="CotabStoningGaze"/>).</summary>
    private void CotabGazeAt(EclCharacter c, EclCharacter o)
    {
        Cells.Other = o;
        CotabLine(c, EffectTexts.CotabGazes, 10, false);
        CotabFly(c, o, FlightAnimation.Gaze);
        var victim = o;
        if (FindEffect(c, 0x7F) is not null)
            foreach (var it in o.Items)
                if (it.Length > 0x34 && it[0x34] != 0 && (it[0x2F] == 0x76 || it[0x30] == 0x76 || it[0x31] == 0x76))
                {
                    CotabLine(o, EffectTexts.CotabReflects, 12, false);
                    CotabFly(o, c, FlightAnimation.Gaze);
                    victim = c;
                    Cells.Other = c;
                    break;
                }
        if (!SavingThrow(victim, 1, 0))
            CotabDies(victim, 7, EffectTexts.CotabStoned);
    }

    /// <summary>
    /// <c>tpov_00c2:5bee</c> (0x56, the acid spit) and <c>:6091</c> (0x83, the fire bite): the pick (spell 0x41),
    /// DS:6FBD = the combat record's other creature, 1d100. The spit: other within <paramref name="reach"/> − 1 squares
    /// (<c>tpov_00ed:2708</c> below 7) and the roll below <paramref name="below"/> (0x1F): "spits acid" (row 10, pause),
    /// the flight (cell 0x17, 1 frame, 30 ms), the other saves (type 3) and takes the spitter's max HP (+0x78) as
    /// non-weapon damage, halved when saved; within reach but the roll missed: "spits acid and misses". The bite: the
    /// roll below 0x33 first, then the other adjacent (distance below 2): DS:6FAF = 1, the actions end (DS:7760 = 1),
    /// "breathes fire", the same flight, a save (type 3) and 7 damage halved when saved. No other creature: nothing
    /// (the program reads the distance through the nil pointer first).
    /// </summary>
    private void CotabSpit(EclCharacter c, int spell, int reach, byte below, CombatSpit kind)
    {
        if (CotabSpecialFight(kind == CombatSpit.Acid ? (byte)0x56 : (byte)0x83) is not var (f, s))
            return;
        CotabSpecialPick(f, s, spell);
        var o = F.Record(c).Other;
        Cells.Other = o;
        byte roll = Dice(1, 100);
        if (o is null)
        {
            Diag("(b) degenerate: a Curse spit or bite with no other creature: the distance reads 0000:xxxx; nothing done");
            return;
        }
        // outside a fight the distance reads the nil arena (the bite first tests its roll): stopped there (fixed)
        if (CotabArenaNil)
            return;
        if (Geometry is null)
        {
            Diag("(b) a host without that part (play wires it): a Curse spit or bite needs the distance (IFightGeometry); skipped");
            return;
        }
        if (kind == CombatSpit.Acid)
        {
            if (Geometry.Distance(o, c) >= reach)
                return;
            if (roll >= below)
            {
                CotabLine(c, EffectTexts.CotabSpitsAndMisses, 10, true);
                return;
            }
            CotabLine(c, EffectTexts.CotabSpitsAcid, 10, true);
        }
        else
        {
            if (roll >= below || Geometry.Distance(o, c) >= reach)
                return;
            F.DamageFlags = 1;
            FightRules.EndActions(F.Record(c));
            CotabLine(c, EffectTexts.CotabBitesFire, 10, true);
        }
        CotabFly(c, o, FlightAnimation.AcidBreath);
        bool saved = SavingThrow(o, 3, 0);
        NonWeaponDamage(o, kind == CombatSpit.Acid ? c.HpMax : 7, 2, saved);
    }

    /// <summary>
    /// <c>tpov_00c2:5a5d</c> (0x58), the lightning breath, PoR's handler 88 on Curse's cells: not when the round counter
    /// (DS:75A7) is not 0 and 1d100 ≤ 50. DS:6FAF = 0x24; "breathes" (row 10, pause); the pick (spell 0x33); the aim
    /// becomes the breather's square + the sign of (aim − square) on each axis, one more where that is + 1; the
    /// breather's invisibility goes; the flight (cell 0x13, 4 frames, 50 ms) to the aim; Curse's bolt hit on the aim
    /// and the bolt (length 10, no bonus), both save type 3 and damage = the breather's max HP (+0x78). The record's
    /// byte 3 above 0xFD counts down, else the record goes; the actions end.
    /// </summary>
    private void CotabLightningBreath(EclCharacter c, byte[]? node)
    {
        if (F.RoundCounter != 0 && Dice(1, 100) <= 0x32)
            return;
        if (CotabSpecialFight(0x58) is not var (f, s))
            return;
        var map = Geometry as CombatMap;
        if (!CotabArenaNil && (map is null || !map.OnMap(c)))
        {
            Diag("(b) a host without that part (play wires it): Curse's lightning breath needs the combat map; skipped");
            return;
        }
        F.DamageFlags = 0x24;
        CotabLine(c, EffectTexts.CotabBreathes, 10, true);
        CotabSpecialPick(f, s, 0x33);
        if (CotabArenaNil)
        {
            // outside a fight: the square comes from the slots the last fight left (Core keeps none) and the aim moved
            // from it is not read before the next fight's pick; the invisibility goes, then the flight reads the nil
            // arena: stopped there (fixed)
            RemoveInvisibility(c);
            return;
        }
        var (px, py) = map!.Position(c);
        int ax = (sbyte)(byte)(px + Math.Sign((sbyte)(byte)s.Aim.X - px)), ay = (sbyte)(byte)(py + Math.Sign((sbyte)(byte)s.Aim.Y - py));
        if (ax == px + 1)
            ax++;
        if (ay == py + 1)
            ay++;
        s.Aim = ((byte)ax, (byte)ay);
        RemoveInvisibility(c);
        F.Flight?.Invoke(FlightAnimation.Bolt(px, py, (sbyte)(byte)ax, (sbyte)(byte)ay));
        bool rebound = false;
        s.CotabBoltHit(ref rebound, 0, 3, c.HpMax, s.Aim.X, s.Aim.Y);
        s.CotabBolt(false, 3, c.HpMax, 10);
        if (node is not { Length: > 3 })
            Diag("(b) degenerate: handler 0x58 with a nil record reads 0000:0003; nothing done");
        else if (node[3] > 0xFD)
            node[3]--;
        else
            RemoveEffect(c, 0x58, node);
        FightRules.EndActions(F.Record(c));
    }

    /// <summary>
    /// <c>tpov_00c2:5d24</c> (0x5A, acid) and <c>:5f04</c> (0x80, fire), the cone breaths: DS:7760 = 0 (acid only); in
    /// the first round (DS:75A7 = 0) the record's byte 3 = 3; with byte 3 not 0: DS:6FAF = the element, the pick (spell
    /// 0x3D; done to DS:7760); picked: the cone (<c>:17cf</c>) from the breather's square to the aim (length, width).
    /// Acid: any listed target not on the side the breather fights (<c>tpov_00ed:2564</c>) sets DS:7760 = 0. Picked and
    /// a target listed: the text (row 10, pause), the flight (cell 0x12, 1 frame, 30 ms) to the first target, each
    /// target saves (type 3) and takes the breather's max HP (+0x78), halved when saved; byte 3 − 1; the actions end.
    /// </summary>
    private void CotabConeBreath(EclCharacter c, byte[]? node, byte element, int length, int width, bool enemiesOnly, string key)
    {
        byte id = enemiesOnly ? (byte)0x5A : (byte)0x80;
        if (node is not { Length: > 3 })
        {
            Diag($"(b) degenerate: handler 0x{id:X2} with a nil record reads 0000:0003; nothing done");
            return;
        }
        if (CotabSpecialFight(id) is not var (f, s))
            return;
        if (F.RoundCounter == 0)
            node[3] = 3;
        if (node[3] == 0)
            return;
        F.DamageFlags = element;
        // the breather's square (tpov_0121:0c32 / 0c5a) is read before the pick; only the cone uses it
        var map = Geometry as CombatMap;
        var origin = map is not null && map.OnMap(c) ? map.Position(c) : ((int X, int Y)?)null;
        bool done = Cok ? BreathPick(f, s, 0x3D) : CotabSpecialPick(f, s, 0x3D);
        if (done)
        {
            if (origin is not { } o0)
            {
                Diag($"(b) a host without that part (play wires it): Curse's breath 0x{id:X2} needs the combat map; skipped");
                return;
            }
            s.CotabCone(length, width, o0);
        }
        if (enemiesOnly)
        {
            byte side = FightSearch.EnemySide(c);
            foreach (var t in s.Targets)
                if (t is null || t[Hostile] != side)
                    done = false;
        }
        if (!done || s.Targets.Count == 0)
            return;
        if (Cok)
            CokD4Trace?.Invoke("line", c, [key, 10, true]);
        CotabLine(c, key, 10, true);
        if (Cok)
            KrynnFaceTarget(f, s, c); // CoK tpov_00ba:5227
        CotabFly(c, s.Targets[0], (fx, fy, tx, ty) => FlightAnimation.Ray(FlightAnimation.SpellBlock, fx, fy, tx, ty));
        foreach (var t in s.Targets.ToList())
        {
            if (t is null)
                continue;
            if (Cok)
            {
                BreathDamage(t, c.HpMax, D4Save(t, 3, 0)); // CoK tpov_00ba:5227: the byte +0x62
                continue;
            }
            bool saved = SavingThrow(t, 3, 0);
            NonWeaponDamage(t, c.HpMax, 2, saved);
        }
        node[3]--;
        if (Cok)
            D4End(c);
        else
            FightRules.EndActions(F.Record(c));
    }

    /// <summary>
    /// <c>tpov_00c2:61b1</c> (0x84), the thrown lightning, while the round counter (DS:75A7) is below 4: "throws
    /// lightning" (row 10, pause), the pick (spell 0x33), the thrower's invisibility goes, the flight (cell 0x13, 4
    /// frames, 50 ms) to the aim, Curse's bolt hit on the aim (save type 4, 16d6, the count to DS:6FB2) and the bolt
    /// (length 10, no bonus, save type 4, another 16d6); the actions end. The aim is the pick's, not moved.
    /// </summary>
    private void CotabThrownLightning(EclCharacter c)
    {
        if (F.RoundCounter >= 4)
            return;
        if (CotabSpecialFight(0x84) is not var (f, s))
            return;
        var map = Geometry as CombatMap;
        if (!CotabArenaNil && (map is null || !map.OnMap(c)))
        {
            Diag("(b) a host without that part (play wires it): Curse's thrown lightning needs the combat map; skipped");
            return;
        }
        CotabLine(c, EffectTexts.CotabThrowsLightning, 10, true);
        CotabSpecialPick(f, s, 0x33);
        RemoveInvisibility(c);
        if (CotabArenaNil)
            return; // outside a fight the flight reads the nil arena: stopped there (fixed)
        var (px, py) = map!.Position(c);
        F.Flight?.Invoke(FlightAnimation.Bolt(px, py, (sbyte)(byte)s.Aim.X, (sbyte)(byte)s.Aim.Y));
        bool rebound = false;
        s.CotabBoltHit(ref rebound, 0, 4, DamageDiceRoll(16, 6), s.Aim.X, s.Aim.Y);
        s.CotabBolt(false, 4, DamageDiceRoll(16, 6), 10);
        FightRules.EndActions(F.Record(c));
    }

    /// <summary>
    /// <c>tpov_00c2:62a4</c> (0x7E), the paralysing gaze: the combat record's other creature cleared, the pick (spell
    /// 0x24), DS:6FBD = the other creature. With one: "gazes" (row 10, no pause), the gaze's flight (cell 0x12, 4
    /// frames, 45 ms); it saves (type 1); failed: Hold 0x34 for 60 minutes (param 0xFF, no removal call;
    /// <c>tpov_00e3:13f0</c>, no immunity test) and "is paralyzed" on it (row 10, no pause). Spell 0x24's entry is not
    /// offensive, so the program's aim takes the gazer itself and the gaze never lands: an original bug, fixed (decided
    /// s111): the pick uses spell 0x41, as the stoning gaze does; <see cref="FightSpells.CotabAsProgram"/> keeps 0x24.
    /// </summary>
    private void CotabParalysingGaze(EclCharacter c)
    {
        if (CotabSpecialFight(0x7E) is not var (f, s))
            return;
        var rec = F.Record(c);
        rec.Other = null;
        CotabSpecialPick(f, s, s.CotabAsProgram ? 0x24 : 0x41); // original bug, fixed: 0x24 aims at the gazer
        var o = rec.Other;
        Cells.Other = o;
        if (o is null)
            return;
        CotabLine(c, EffectTexts.CotabGazes, 10, false);
        CotabFly(c, o, FlightAnimation.Gaze);
        if (SavingThrow(o, 1, 0))
            return;
        AddEffect(o, 0x34, 0x3C, 0xFF, false);
        CotabLine(o, EffectTexts.CotabIsParalyzed, 10, false);
    }

    /// <summary>
    /// <c>tpov_008d:42f2</c> (0x57), the rays. The combat record's other creature cleared; the search (<c>:41c1</c>(1):
    /// <c>:3e44</c> range 0xFF, not relaxed, a new target; its sight walk <c>tpov_011c:03f1</c> only sets the cast's
    /// done byte, which the cast overwrites). Up to four rounds, each: the other creature (+0x0A) and its distance
    /// (<c>tpov_00ed:2708</c>, a byte); one round used; with an other creature the first that applies, each once:
    /// <list type="bullet">
    /// <item>distance ≤ 2: "fires a disintegrate ray" (row 10, pause), the flight (cell 0x12, 1 frame, 30 ms), a save
    /// (type 3), failed: "is disintegrated", gone (status 8; <c>tpov_00e3:0014</c>);</item>
    /// <item>≤ 3: the stone ray (cell 0x17), save type 1, failed: stone (7);</item>
    /// <item>≤ 4: the death ray (cell 0x12), save type 0, failed: dead (6);</item>
    /// <item>≤ 5: "wounds you" (cell 0x12), 2d8 (count to DS:6FB2) + 1 non-weapon damage, no save;</item>
    /// <item>else the casts through <c>tpov_00c2:12e1</c>(spell, ai 1, announce 1) by the current character: spell 0x54,
    /// then 0x37, then 0x15.</item>
    /// </list>
    /// After a ray (not a cast) the search again (<c>:41c1</c>(0): the target kept while it is an enemy in play that may
    /// be chosen). The rounds end early when the combat record holds no other creature.
    /// </summary>
    private void CotabRays(EclCharacter c)
    {
        if (CotabSpecialFight(0x57) is not var (fight, s))
            return;
        if (CotabArenaNil)
        {
            // outside a fight the search (:41c1 → :3e44) reads the nil arena: stopped there (fixed), the other creature
            // cleared before it; with no other creature the rounds end, so the camp casts are never reached
            F.Record(c).Other = null;
            return;
        }
        if (Geometry is null || fight is not { } f)
        {
            Diag("(b) a host without that part (play wires it): handler 0x57 needs the combat map (the search and the distance); skipped");
            return;
        }
        var rec = F.Record(c);
        rec.Other = null;
        MonsterAi.AcquireTarget(f, c, 0xFF, false, true);
        byte flags = 0;
        int rounds = 4;
        do
        {
            var o = rec.Other;
            rounds--;
            if (o is null)
                continue;
            byte dist = (byte)Geometry.Distance(c, o);
            if (dist <= 2 && (flags & 1) == 0)
            {
                flags |= 1;
                CotabRay(f, c, o, EffectTexts.CotabDisintegrateRay, FlightAnimation.SpellBlock, 3, 8, EffectTexts.CotabDisintegrated);
            }
            else if (dist <= 3 && (flags & 2) == 0)
            {
                flags |= 2;
                CotabRay(f, c, o, EffectTexts.CotabStoneRay, FlightAnimation.AcidBlock, 1, 7, EffectTexts.CotabRayStoned);
            }
            else if (dist <= 4 && (flags & 4) == 0)
            {
                flags |= 4;
                CotabRay(f, c, o, EffectTexts.CotabDeathRay, FlightAnimation.SpellBlock, 0, 6, EffectTexts.CotabRayKilled);
            }
            else if (dist <= 5 && (flags & 8) == 0)
            {
                flags |= 8;
                CotabLine(c, EffectTexts.CotabWoundsYou, 10, true);
                CotabFly(c, o, (fx, fy, tx, ty) => FlightAnimation.Ray(FlightAnimation.SpellBlock, fx, fy, tx, ty));
                NonWeaponDamage(o, (byte)(DamageDiceRoll(2, 8) + 1), 0, false);
                MonsterAi.AcquireTarget(f, c, 0xFF, false, false);
            }
            else if ((flags & 0x10) == 0)
            {
                CotabRayCast(s, 0x54);
                flags |= 0x10;
            }
            else if ((flags & 0x20) == 0)
            {
                CotabRayCast(s, 0x37);
                flags |= 0x20;
            }
            else if ((flags & 0x40) == 0)
            {
                CotabRayCast(s, 0x15);
                flags |= 0x40;
            }
        }
        while (rounds != 0 && rec.Other is not null);
    }

    /// <summary>One of 0x57's three save-or-else rays (<c>tpov_008d:4159</c> draws its flight), then the search again.</summary>
    private void CotabRay(Fight f, EclCharacter c, EclCharacter o, string fires, int block, int saveType, byte status, string fate)
    {
        CotabLine(c, fires, 10, true);
        CotabFly(c, o, (fx, fy, tx, ty) => FlightAnimation.Ray(block, fx, fy, tx, ty));
        if (!SavingThrow(o, saveType, 0))
            CotabDies(o, status, fate);
        MonsterAi.AcquireTarget(f, c, 0xFF, false, false);
    }

    /// <summary>
    /// <c>tpov_00c2:12e1</c>(spell, ai 1, announce 1, var done) from 0x57 by the current character. In a fight the AI
    /// picks (<see cref="FightSpells.CastNow"/> with <see cref="FightSpells.PickAuto"/>). Outside a fight the cast's camp
    /// branch (<see cref="CampCast.RunFor"/>): the three spells 0x54, 0x37 and 0x15 are combat only (target mode 0), so
    /// the two lines and the yes/no (<see cref="CampHooks"/>; Y removes the current character's memorised copy), the
    /// miscast test, no cast. Outside a fight 0x57 no longer reaches it (the search reads the nil arena first,
    /// <see cref="CotabArenaNil"/>); the camp branch was matched under emulation with a map given (s112).
    /// </summary>
    private void CotabRayCast(FightSpells s, int spell)
    {
        if (Current is not { } cur)
            return;
        if (!InCombat)
        {
            bool done = false;
            CampCast.RunFor(s, cur, List(), spell, announce: true, CampHooks ?? new CampCast.Hooks(), ref done);
            return;
        }
        if (_attached is not { } f)
            return;
        s.CastNow(f, cur, spell, () => s.PickAuto(f, cur, spell));
    }
}
