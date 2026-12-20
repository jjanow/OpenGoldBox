using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Lane s220-E: CoK v1.2's own spell routines of the table DS:6E3A (docs/re/cok-effects.md section 3) and the CoK
// variants of Curse's spell routines and helpers (section 4, groups E1 and E2).
public sealed partial class FightSpells
{
    /// <summary>
    /// CoK's own spell routines that are empty frames in the program: <c>push bp; mov bp,sp; [sub sp,n; mov sp,bp;]
    /// pop bp; retf</c> (GAME.OVR bytes, <c>CokSpellEmptyRoutineTests</c>). The spell's cast does its common part (the
    /// flight, the memorised spell spent, the cast event) and the routine itself does nothing: in CoK these spells
    /// (CoK ids 36, 56, 72..80, 90..93, 98) have no effect of their own. Entries <c>tpov_00ba:3000</c> (ids 36, 90),
    /// <c>:3d8c</c> (56), <c>:42b1</c> (72), <c>:42b6</c> (73), <c>:42bb</c> (74), <c>:42c0</c> (75), <c>:42ca</c> (76),
    /// <c>:42d4</c> (78), <c>:42de</c> (79), <c>:42e3</c> (80), <c>:4984</c> (91), <c>:498e</c> (92), <c>:4998</c> (93),
    /// <c>:4a2c</c> (98).
    /// </summary>
    public static readonly uint[] CokEmptyRoutines =
    [
        0x00BA3000, 0x00BA3D8C, 0x00BA42B1, 0x00BA42B6, 0x00BA42BB, 0x00BA42C0, 0x00BA42CA, 0x00BA42D4, 0x00BA42DE,
        0x00BA42E3, 0x00BA4984, 0x00BA498E, 0x00BA4998, 0x00BA4A2C,
    ];

    private void CokSpellEmpty(int spell, string address) =>
        Diag($"CoK spell routine {spell} ({address}): an empty routine in the program; the spell does nothing more");

    /// <summary><c>tpov_00ba:3000</c> (CoK spells 36, 90): empty.</summary>
    private void CokSpell_00BA3000(int spell) => CokSpellEmpty(spell, "tpov_00ba:3000");

    /// <summary><c>tpov_00ba:3d8c</c> (CoK spell 56): empty.</summary>
    private void CokSpell_00BA3D8C(int spell) => CokSpellEmpty(spell, "tpov_00ba:3d8c");

    /// <summary><c>tpov_00ba:42b1</c> (CoK spell 72): empty.</summary>
    private void CokSpell_00BA42B1(int spell) => CokSpellEmpty(spell, "tpov_00ba:42b1");

    /// <summary><c>tpov_00ba:42b6</c> (CoK spell 73): empty.</summary>
    private void CokSpell_00BA42B6(int spell) => CokSpellEmpty(spell, "tpov_00ba:42b6");

    /// <summary><c>tpov_00ba:42bb</c> (CoK spell 74): empty.</summary>
    private void CokSpell_00BA42BB(int spell) => CokSpellEmpty(spell, "tpov_00ba:42bb");

    /// <summary><c>tpov_00ba:42c0</c> (CoK spell 75): empty (a 4-byte frame).</summary>
    private void CokSpell_00BA42C0(int spell) => CokSpellEmpty(spell, "tpov_00ba:42c0");

    /// <summary><c>tpov_00ba:42ca</c> (CoK spell 76): empty (a 4-byte frame).</summary>
    private void CokSpell_00BA42CA(int spell) => CokSpellEmpty(spell, "tpov_00ba:42ca");

    /// <summary><c>tpov_00ba:42d4</c> (CoK spell 78): empty (a 6-byte frame).</summary>
    private void CokSpell_00BA42D4(int spell) => CokSpellEmpty(spell, "tpov_00ba:42d4");

    /// <summary><c>tpov_00ba:42de</c> (CoK spell 79): empty.</summary>
    private void CokSpell_00BA42DE(int spell) => CokSpellEmpty(spell, "tpov_00ba:42de");

    /// <summary><c>tpov_00ba:42e3</c> (CoK spell 80): empty.</summary>
    private void CokSpell_00BA42E3(int spell) => CokSpellEmpty(spell, "tpov_00ba:42e3");

    /// <summary><c>tpov_00ba:4984</c> (CoK spell 91): empty (a 0x18-byte frame).</summary>
    private void CokSpell_00BA4984(int spell) => CokSpellEmpty(spell, "tpov_00ba:4984");

    /// <summary><c>tpov_00ba:498e</c> (CoK spell 92): empty (a 6-byte frame).</summary>
    private void CokSpell_00BA498E(int spell) => CokSpellEmpty(spell, "tpov_00ba:498e");

    /// <summary><c>tpov_00ba:4998</c> (CoK spell 93): empty (a 0x0A-byte frame).</summary>
    private void CokSpell_00BA4998(int spell) => CokSpellEmpty(spell, "tpov_00ba:4998");

    /// <summary><c>tpov_00ba:4a2c</c> (CoK spell 98): empty (a 0x0A-byte frame).</summary>
    private void CokSpell_00BA4A2C(int spell) => CokSpellEmpty(spell, "tpov_00ba:4a2c");

    // ---- CoK variants of Curse's spell routines (section 3 rows marked variant) -------------------------------------

    /// <summary>CoK's deity byte +0x5D of the caster (DS:6096) is Mishakal (4): the healer's bonus of ids 3, 58, 66.</summary>
    private static bool CokMishakal(EclCharacter caster) => caster.Record.Length > 0x5D && caster[0x5D] == 4;

    /// <summary>
    /// The CoK variants ported here (lane s220-E, read against Curse's partner with the Ghidra pair diff); true when
    /// <paramref name="e"/> was one of them. The others run Curse's routine (<see cref="CokRoutine"/>), the
    /// differences listed in docs/plan/lanes/s220-E.md.
    /// </summary>
    private bool CokVariant(int spell, CokDispatchEntry e, EclCharacter caster)
    {
        switch (e.Routine)
        {
            case 0x00BA1F57: // id 3 Cure Light Wounds (Curse tpov_00c2:1dbc)
                CokCureLight(spell, caster);
                return true;
            case 0x00BA3DDC: // id 58 (Curse tpov_00c2:3f6d)
                CokCureSerious(spell, caster);
                return true;
            case 0x00BA4026: // id 66 Cause Serious Wounds (Curse tpov_00c2:4185)
                CotabDamage(spell, caster, 2, 8, CokMishakal(caster) ? 3 : 1, 8);
                return true;
            case 0x00BA26EB: // id 26 Slow Poison (Curse tpov_00c2:2519)
                CokSlowPoison(spell, caster);
                return true;
            case 0x00BA3D04: // id 51 Lightning Bolt (Curse tpov_00c2:3cd9)
                CokBoltSpell(0x0C, CasterLevel(spell), true, 7, false);
                return true;
            case 0x00BA3ED8: // id 60 (Curse tpov_00c2:403c)
                CokBoltSpell(4, 1, false, 3, true);
                return true;
            case 0x00BA3E53: // id 59 Strength 21 (Curse tpov_00c2:3fb7)
                CokStrength21(spell);
                return true;
            case 0x00BA279A: // id 27 Snake Charm (Curse tpov_00c2:25cd)
                CokSnakeCharm(spell, caster);
                return true;
            case 0x00BA320F: // ids 41, 46 Dispel Magic (Curse tpov_00c2:31e4; CoK's cloud part in CotabDispelClouds)
                CotabDispelMagic(spell);
                return true;
            case 0x00BA42A7: // id 71 (Curse tpov_00c2:4777)
                CokSpellEmpty(spell, "tpov_00ba:42a7");
                return true;
        }
        return false;
    }

    /// <summary>
    /// <c>tpov_00ba:1f57</c> (id 3): with a target (DS:6FEA ≠ 0), a Mishakal caster first draws an extra 1d8
    /// (<c>tpov_00db:1216</c>); then 1d8; the first target (DS:6FEB) healed by the sum (<c>tpov_00db:21ea</c>, flag 0, a
    /// byte) and, healed, its message (<c>tpov_00e6:25f9</c>). Curse's :1dbc has no deity bonus.
    /// </summary>
    private void CokCureLight(int spell, EclCharacter caster)
    {
        if (Targets.Count == 0)
            return;
        byte extra = CokMishakal(caster) ? Dice(1, 8) : (byte)0;
        byte heal = (byte)(extra + Dice(1, 8));
        if (First is { } t && Effects.RestoreHitPoints(t, heal, false))
            Event?.Invoke(t, spell, EffectEvent.Healed);
    }

    /// <summary>
    /// <c>tpov_00ba:3ddc</c> (id 58): as <see cref="CokCureLight"/> with 2d8 + 1 (Curse's :3f6d) plus the Mishakal 1d8,
    /// drawn first.
    /// </summary>
    private void CokCureSerious(int spell, EclCharacter caster)
    {
        if (Targets.Count == 0)
            return;
        byte extra = CokMishakal(caster) ? Dice(1, 8) : (byte)0;
        byte heal = (byte)(extra + Dice(2, 8) + 1);
        if (First is { } t && Effects.RestoreHitPoints(t, heal, false))
            Event?.Invoke(t, spell, EffectEvent.Healed);
    }

    /// <summary>
    /// <c>tpov_00ba:26eb</c> (id 26 Slow Poison) on DS:6FEB: status 1 (+0x188) → the first target slot cleared. Else
    /// with poison 0x37 (<c>tpov_00e6:2447</c>): HP 0 → 1, then status 0 and in play 1 (CoK's addition), the resolution
    /// (strength 0xFF, removal on) and effect 0x0F for 10 with param 0xFF (<c>tpov_00db:1285</c>). Curse's :2519 runs
    /// handler 0x4E after the resolution and leaves status and in-play alone; CoK has no 0x4E call. Without a target
    /// the program reads a nil record (rule (b)): nothing.
    /// </summary>
    private void CokSlowPoison(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if (t[CreatureField.Status] == 1)
        {
            Targets[0] = null;
            return;
        }
        if (EffectHandlers.FindEffect(t, 0x37) is null)
            return;
        if (t[FightRules.Hp] == 0)
            t[FightRules.Hp] = 1;
        t[CreatureField.Status] = 0;
        t[CreatureField.InPlay] = 1;
        Resolve(spell, 0xFF, true, 0, 0, caster);
        EffectHandlers.AddEffect(t, 0x0F, 10, 0xFF, true);
    }

    /// <summary>
    /// <c>tpov_00ba:3d04</c> (id 51: (casting level)d6, element 0x0C, a 7-square bolt with the bonus) and
    /// <c>:3ed8</c> (id 60: 1d6 + 20 on the aimed square, element 4, a 3-square bolt doing 20, no bonus). CoK sets the
    /// element DS:6B31 once in the routine and leaves it set; its bolt hit <c>:39bb</c> does not touch it (Curse's
    /// :3986 sets 0x0C around each save and clears it, so Curse's id 60 hits as 0x0C, CoK's as 4).
    /// </summary>
    private void CokBoltSpell(byte element, byte count, bool bonus, int length, bool plus20)
    {
        byte d = plus20 ? (byte)(Dice(1, 6) + 0x14) : Dice(count, 6);
        F.DamageFlags = element;
        bool unused = false; // (b) stack residue: the flag the hit returns is not read
        CotabBoltHit(ref unused, 0, 4, d, Aim.X, Aim.Y);
        CotabBolt(bonus, 4, plus20 ? (byte)0x14 : d, length);
    }

    /// <summary>
    /// <c>tpov_00ba:3e53</c> (id 59): Curse's :3fb7 (<see cref="CotabStrength21"/>) with effect 0x71 in place of 0x92;
    /// the rest the same (<c>tpov_00db:1592</c> raise, <c>:1285</c> add, <c>:1743(0)</c> recalculation).
    /// </summary>
    private void CokStrength21(int spell)
    {
        var t = First;
        byte code = EffectHandlers.StrengthCode(0x15, 0);
        if (t is not null)
        {
            if (CotabRaises(t, 0x15, 0))
                Event?.Invoke(t, spell, EffectEvent.SpellStrengthened);
            else
                Diag("(b) stack residue: spell 59 on Strength 21 or more: the program's effect code is an unset byte; 121 taken");
        }
        ushort minutes = (ushort)(Dice(1, 4) * 10 + 0x28);
        if (t is null)
            return; // the program adds to a stale DS:6FEB; nobody here
        EffectHandlers.AddEffect(t, 0x71, minutes, code, true);
        CotabAbilities.Recalculate(0, t);
    }

    /// <summary>
    /// <c>tpov_00ba:279a</c> (id 27 Snake Charm): the budget DS:4839 (held in <see cref="Globals"/>' Ds4844, the role
    /// PoR's and Curse's ports give it) = the current creature's HP (+0x197); the target list (DS:6FEA/6FEB) rebuilt
    /// from the creature list (DS:609A, next +0x17F): a creature is taken and paid for when it is a snake (flags +0x13F
    /// bit 0x10), in play (+0x189 ≠ 0), not already charmed (no effect 0x33, <c>tpov_00e6:2447</c>) and its HP fit in
    /// what is left; then the resolution with strength 0 (<c>tpov_00ba:1071</c>). Curse's :25cd takes type 0x0E
    /// (+0x11A) with no in-play or charmed test.
    /// </summary>
    private void CokSnakeCharm(int spell, EclCharacter caster)
    {
        CokSnakeCharmTargets(caster);
        Resolve(spell, 0, false, 0, 0, caster);
    }

    /// <summary>The selection half of <see cref="CokSnakeCharm"/> (before the resolution).</summary>
    internal void CokSnakeCharmTargets(EclCharacter caster)
    {
        Globals.Ds4844 = (Current ?? caster)[FightRules.Hp];
        Targets.Clear();
        foreach (var p in Effects.List())
        {
            if ((p[CreatureField.CreatureTypeFlags] & 0x10) != 0 && p[CreatureField.InPlay] != 0
                && EffectHandlers.FindEffect(p, 0x33) is null && p[FightRules.Hp] <= Globals.Ds4844)
            {
                Globals.Ds4844 = (byte)(Globals.Ds4844 - p[FightRules.Hp]);
                Targets.Add(p);
            }
        }
    }

    /// <summary>
    /// [Display seam] CoK Dispel Magic (<c>tpov_00ba:320f</c>, ids 41 and 46) is Curse's <c>tpov_00c2:31e4</c>
    /// (<see cref="CotabDispelMagic"/>) with two changes in the cloud part: only 0x1E squares are tested (CoK has one
    /// cloud list, DS:7111, 4 cells by DS:2091 + i, the same cells as Curse's first list), Curse's 0x1C branch (the
    /// cloudkill list and effect 0x5B) is gone; and after each 0x1E square the view is redrawn on the aim
    /// (<c>tpov_0116:096b</c>(8, 3, aim y, aim x)), which this hook reports (x, y). The target walk is Curse's on CoK's
    /// effect-list offsets (+0xE3 for +0xF2). Hand reading of the Ghidra pair (docs/plan/lanes/s220-E.md). The program
    /// redraws after every 0x1E square, cloud or not; Core reports it only when the cloud walk runs (a cloud in the list
    /// and a combat map): the redraw is display only, our view draws itself.
    /// </summary>
    internal Action<int, int>? CokDispelRedrawSeen { get; set; }
}
