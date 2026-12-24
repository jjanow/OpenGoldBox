using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10: the DS:AB3E spell routines past the plain resolution (docs/re/pod-spells.md section 5),
// s176 lane E2. Each PoD routine whose body is its Curse partner's (tpov_00c2, the ledger's pairing) on PoD's record
// layout runs Curse's port; the others have their own PoD port here. Every routine listed is pinned by
// tools/scripts/pod_spell_routines_oracle.py (PodSpellRoutineTests).
public sealed partial class FightSpells
{
    /// <summary>PoD tpov_00e2:186e(flag, creature), the stat recalculation (lane R's port): the PoD host wires it; the
    /// routines that call it (Reduce, Enlarge, ...) call this seam with the flag.</summary>
    public Action<int, EclCharacter>? PodRecalc { get => Effects.PodRecalculate; set => Effects.PodRecalculate = value; }

    /// <summary>PoD tpov_00e2:212c(creature, amount, flag), the heal (lane R's port): true when the creature was
    /// healed. The PoD host wires it; without it Curse's heal stands in (<see cref="EffectHandlers.RestoreHitPoints"/>).</summary>
    public Func<EclCharacter, int, byte, bool>? PodHeal { get; set; }

    /// <summary>The recalculation seam with a diagnostic when the host has not wired it.</summary>
    private void PodRecalcCall(int flag, EclCharacter c)
    {
        if (PodRecalc is { } r)
            r(flag, c);
        else
            Diag($"(b) a host without that part (play wires it): PoD's recalculation tpov_00e2:186e({flag}) not wired; skipped");
    }

    private bool PodHealCall(EclCharacter t, int amount, byte flag) =>
        PodHeal is { } h ? h(t, amount, flag) : Effects.RestoreHitPoints(t, amount, flag != 0);

    /// <summary>PoD routine (tpov_00bb offset) → its Curse partner (tpov_00c2 offset) whose port runs it unchanged
    /// (confirmed by the routine oracle).</summary>
    public static readonly Dictionary<ushort, ushort> PodAsCurse = new()
    {
        [0x270E] = 0x2681, // PoD tpov_00bb:270e 28 = Curse tpov_00c2:2681
        [0x2E8F] = 0x2FC4, // PoD tpov_00bb:2e8f 37 = Curse tpov_00c2:2fc4
        [0x2F48] = 0x30F9, // PoD tpov_00bb:2f48 40 = Curse tpov_00c2:30f9
        [0x3B7B] = 0x3F2C, // PoD tpov_00bb:3b7b 57 = Curse tpov_00c2:3f2c
        [0x3E7D] = 0x41DA, // PoD tpov_00bb:3e7d 67, 107 Neutralize Poison = Curse tpov_00c2:41da
        [0x412A] = 0x4479, // PoD tpov_00bb:412a 73 Dispel Evil = Curse tpov_00c2:4479
    };

    /// <summary>PoD routines with their own port in this file.</summary>
    public static readonly HashSet<ushort> PodOwn =
    [
        0x5C8B, 0x617E, 0x582B, 0x58E3, 0x5A2D, 0x5BC7, 0x5382, 0x54D9, 0x55C0, 0x560D, 0x57B2, 0x50F8, 0x5142, 0x51D1, 0x5272, 0x52B8, 0x219D, 0x2581, 0x2F08, 0x451E, 0x4693, 0x3012, 0x3336, 0x2D20, 0x3AD0, 0x3D5E, 0x4CDE, 0x4DF8, 0x4B22, 0x442A, 0x448F, 0x47DF, 0x4BCE, 0x3F73, 0x3FFA, 0x495E, 0x41D1, 0x429B, 0x4365, 0x1DD6, 0x3BBC, 0x3CED, 0x40A2, 0x4E3D, 0x2625, 0x2B20, 0x3C06, 0x3A62, 0x3C8B, 0x1D6C, 0x1D9F, 0x1F4F, 0x203F, 0x223D, 0x236D, 0x24AC,
    ];

    private bool PodMoreRoutine(ushort r, int spell, EclCharacter caster)
    {
        if (PodAsCurse.TryGetValue(r, out var c))
        {
            CotabRoutineAt(c, spell, caster);
            return true;
        }
        switch (r)
        {
            case 0x1DD6: // PoD tpov_00bb:1dd6 3 Cure Light Wounds: a first target healed 1d8 (tpov_00e2:212c, flag 0), the message
                if (Targets.Count > 0)
                {
                    byte amount = Dice(1, 8);
                    if (First is { } h && PodHealCall(h, amount, 0))
                        Event?.Invoke(h, spell, EffectEvent.Healed);
                }
                return true;
            case 0x3BBC: // PoD tpov_00bb:3bbc 58 Cure Serious Wounds: 2d8 + 1
                PodHealFirst(spell, 2, 8, 1, true);
                return true;
            case 0x40A2: // PoD tpov_00bb:40a2 71 Cure Critical Wounds: 3d8 + 3
                PodHealFirst(spell, 3, 8, 3, true);
                return true;
            case 0x3CED: // PoD tpov_00bb:3ced 62 (item power): 2d4 + 2, no count test
            case 0x4E3D: // PoD tpov_00bb:4e3d 99 (item power): 2d4 + 2, no count test
                PodHealFirst(spell, 2, 4, 2, false);
                return true;
            case 0x2625: // PoD tpov_00bb:2625 27
                PodPartyBudget(spell, caster);
                return true;
            case 0x2B20: // PoD tpov_00bb:2b20 35 Strength
                PodStrength(spell);
                return true;
            case 0x3C06: // PoD tpov_00bb:3c06 59
                PodStrength21(spell);
                return true;
            case 0x3A62: // PoD tpov_00bb:3a62 51 Lightning Bolt: DS:A7D2 = 0x0C, (casting level)d6 (tpov_00e2:13bf), the bolt :3783(1, d, 7)
            {
                F.DamageFlags = 0x0C;
                byte d = PodDamageDice(CasterLevel(spell), 6);
                PodBolt(7, d, true); // PoD tpov_00bb:3783 (FightSpells.PodFight.cs)
                return true;
            }
            case 0x3C8B: // PoD tpov_00bb:3c8b 60: DS:A7D2 = 0x0C, the bolt :3783(0, 20, 3) (Curse first hit the aimed square with 1d6 + 20)
                F.DamageFlags = 0x0C;
                PodBolt(3, 0x14, false); // PoD tpov_00bb:3783
                return true;
            case 0x41D1: // PoD tpov_00bb:41d1 75 Raise Dead
                PodRaiseDead(spell);
                return true;
            case 0x429B: // PoD tpov_00bb:429b 76 Slay Living
                PodSlayLiving(spell);
                return true;
            case 0x4365: // PoD tpov_00bb:4365 78 Entangle
                PodEntangle(spell);
                return true;
            case 0x442A: // PoD tpov_00bb:442a 79 Faerie Fire: the hold loop :1ae5 with modifier 0
                PodHoldTargets(spell, 0);
                return true;
            case 0x448F: // PoD tpov_00bb:448f 81 Charm Monsters: the hold loop, then each target's 0x0B handler
                PodHoldTargets(spell, 0);
                for (int i = 0; i < Targets.Count; i++)
                    if (Targets[i] is { } t && EffectHandlers.FindEffect(t, 0x0B) is { } node)
                        Effects.CallHandler(0x0B, t, node, false);
                return true;
            case 0x47DF: // PoD tpov_00bb:47df 85 Fire Shield
                PodFireShield(spell);
                return true;
            case 0x4BCE: // PoD tpov_00bb:4bce 93 Feeblemind
                PodFeeblemind(spell, caster);
                return true;
            case 0x3F73: // PoD tpov_00bb:3f73 68 Poison
                PodPoison(spell, caster);
                return true;
            case 0x3FFA: // PoD tpov_00bb:3ffa 70 Sticks to Snakes
                PodSticksToSnakes(spell, caster);
                return true;
            case 0x495E: // PoD tpov_00bb:495e 86 Fumble
                PodFumble(spell, caster);
                return true;
            case 0x2581: // PoD tpov_00bb:2581 26 Slow Poison
                PodSlowPoison(spell, caster);
                return true;
            case 0x2F08: // PoD tpov_00bb:2f08 39, 106 Cure Disease: the cure :2c67 on DS:AD3B, its line when cured
                if (First is { } t39 && PodCureDisease(t39, spell))
                    PodSay(t39, spell, EffectEvent.Other, "ds:4025+tpov_00bb:2f02", false); // :2f3f, row 10, no pause
                return true;
            case 0x451E: // PoD tpov_00bb:451e 82 Confusion: Curse's tpov_00c2:486d inside DS:A7DC = 1 ... 0
                PodA7DC = 1;
                CotabRoutineAt(0x486D, spell, caster);
                PodA7DC = 0;
                return true;
            case 0x4693: // PoD tpov_00bb:4693 84 Fear
                PodFear(spell);
                return true;
            case 0x4B22: // PoD tpov_00bb:4b22 92 Cone of Cold
                PodConeOfCold(spell, caster);
                return true;
            case 0x2D20: // PoD tpov_00bb:2d20 36 Heal
                if (First is { } h36)
                    PodHeal36(h36, spell);
                return true;
            case 0x3AD0: // PoD tpov_00bb:3ad0 56 Harm
                if (First is { } h56)
                    PodHarm(h56, spell);
                return true;
            case 0x3D5E: // PoD tpov_00bb:3d5e 63
                PodAge(Current ?? caster, spell);
                return true;
            case 0x4CDE: // PoD tpov_00bb:4cde 96
                Pod96(spell, caster);
                return true;
            case 0x4DF8: // PoD tpov_00bb:4df8 98: as Cure Light Wounds (a count test, 1d8 through tpov_00e2:212c, the message)
                PodHealFirst(spell, 1, 8, 0, true);
                return true;
            case 0x219D: // PoD tpov_00bb:219d 13 Reduce
                if (First is { } r13 && !Effects.SavingThrow(r13, 4, 0) && EffectHandlers.FindEffect(r13, 0x0C) is not null)
                {
                    Effects.RemoveEffect(r13, 0x0C); // tpov_00e2:0104 (its own recalculation :186e(target, 0))
                    PodRecalcCall(0, r13);
                    Event?.Invoke(r13, spell, EffectEvent.SpellReduced);
                }
                return true;
            case 0x3012: // PoD tpov_00bb:3012 41, 46 Dispel Magic
                PodDispelMagic(spell);
                return true;
            case 0x3336: // PoD tpov_00bb:3336 43, 89 Remove Curse
                if (Targets.Count > 0 && First is { } r43)
                    PodRemoveCurse(r43, spell);
                return true;
            case 0x50F8: // PoD tpov_00bb:50f8 103
                Pod103(caster);
                return true;
            case 0x5142: // PoD tpov_00bb:5142 104
                if (First is { } t104)
                    Pod104(t104, spell);
                return true;
            case 0x51D1: // PoD tpov_00bb:51d1 105
                if (First is { } t105)
                    Pod105(t105, spell);
                return true;
            case 0x5272: // PoD tpov_00bb:5272 108: the hold loop :1ae5, modifier by the count 1 → −4, 2 → −2, 3 → −1, else 0
            {
                int n = Targets.Count;
                PodHoldTargets(spell, n switch { 1 => (sbyte)-4, 2 => (sbyte)-2, 3 => (sbyte)-1, _ => (sbyte)0 });
                return true;
            }
            case 0x52B8: // PoD tpov_00bb:52b8 109
                if (First is { } t109)
                    Pod109(t109, spell);
                return true;
            case 0x5382: // PoD tpov_00bb:5382 110 Death Spell
                PodDeathSpell();
                return true;
            case 0x54D9: // PoD tpov_00bb:54d9 111
                if (First is { } t111)
                    PodSaveOrStatus(t111, spell, 0x48, 6, true);
                return true;
            case 0x55C0: // PoD tpov_00bb:55c0 112: the plain resolution
                Resolve(spell, 0, false, 0, 0, caster);
                return true;
            case 0x560D: // PoD tpov_00bb:560d 113
                if (First is { } t113)
                    PodStoneToFlesh(t113, spell, caster);
                return true;
            case 0x57B2: // PoD tpov_00bb:57b2 114
                if (First is { } t114)
                    PodSaveOrStatus(t114, spell, 0x40, 7, false);
                return true;
            case 0x582B: // PoD tpov_00bb:582b 116
                PodOwnSideNotEngaged(spell, caster);
                return true;
            case 0x58E3: // PoD tpov_00bb:58e3 117
                PodA7DC = 1;
                if (First is { } t117)
                    Pod117(t117, spell);
                return true;
            case 0x5A2D: // PoD tpov_00bb:5a2d 120
                Pod120(spell);
                return true;
            case 0x5BC7: // PoD tpov_00bb:5bc7 121 Otto's Irresistible Dance
                if (First is { } t121)
                    PodDance(t121, spell, caster);
                return true;
            case 0x5C8B: // PoD tpov_00bb:5c8b 123
                Pod123(spell);
                return true;
            case 0x617E: // PoD tpov_00bb:617e 125
                Pod125();
                return true;
            case 0x1D6C: // PoD tpov_00bb:1d6c 1 Bless: the caster's side (DS:9CEE + 0x1EF)
                PodOneSide((Current ?? caster).Pools[0x1EF], caster);
                return true;
            case 0x1D9F: // PoD tpov_00bb:1d9f 2 Curse: the other side (tpov_00ec:29f3: 0x1EF = 0 → 1, else 0)
                PodOneSide((Current ?? caster).Pools[0x1EF] == 0 ? 1 : 0, caster);
                return true;
            case 0x1F4F: // PoD tpov_00bb:1f4f 10
                Pod10(spell, caster);
                return true;
            case 0x203F: // PoD tpov_00bb:203f 12 Enlarge
                PodEnlarge(spell);
                return true;
            case 0x223D: // PoD tpov_00bb:223d 14 Friends
                Resolve(spell, Dice(2, 4), true, 0, 0, caster);
                PodRecalcCall(5, Current ?? caster); // PoD tpov_00e2:186e(5, DS:9CEE)
                return true;
            case 0x236D: // PoD tpov_00bb:236d 21 Sleep
                PodSleep(spell, caster);
                return true;
            case 0x24AC: // PoD tpov_00bb:24ac 23, 49, 94 Hold Person
            {
                int n = Targets.Count;
                sbyte mod = n switch { 1 => spell == 0x17 ? (sbyte)-2 : (sbyte)-3, 2 => -1, _ => 0 };
                PodHoldTargets(spell, mod);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// PoD tpov_00bb:1cb4(text, side) (Bless, Curse): DS:A7DC = 1; a target (1-based list DS:AD3B) not on
    /// <paramref name="side"/> (0x1EF) leaves the list, and for Bless (DS:A7D5 = 1) in a fight (DS:880C = 5) also one
    /// with an enemy beside it (<c>tpov_00ec:2a6f</c>(target, 1, 0) above 0); then the plain resolution.
    /// </summary>
    private void PodOneSide(int side, EclCharacter caster)
    {
        PodA7DC = 1;
        for (int i = 0; i < Targets.Count; i++)
        {
            var t = Targets[i];
            if (t is null)
                continue; // the program reads 0x1EF through the nil pointer (low memory): rule (b), skipped
            if (t.Pools[0x1EF] != (byte)side || (Effects.Cells.Spell == 1 && InCombat && PodEnemiesNear(t, 1) > 0))
                Targets[i] = null;
        }
        Resolve(Effects.Cells.Spell, 0, false, 0, 0, caster);
    }

    /// <summary>
    /// PoD tpov_00bb:1f4f (id 10): no first target → nothing. A first target of race 6 (0xAD) without bit 2 of 0x1A4,
    /// or of size (0x131) above 1, is unaffected (the line). Else the resolution with strength casting level (cap 1) +
    /// the caster's side × 0x80, removal on; then when the target carries effect 0x0B its handler runs
    /// (<c>tpov_00e2:00bd</c>(0x0B, target, the record, 0)).
    /// </summary>
    private void Pod10(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if ((t.Pools.IsCreature && (t.Pools[0x1A4] & 2) == 0) || t.Pools[0x131] > 1)
            return;
        var cur = Current ?? caster;
        Resolve(spell, (byte)(PodLevelOf(cur, spell, true) + ((sbyte)cur.Pools[0x1EF] << 7)), true, 0, 0, caster);
        if (EffectHandlers.FindEffect(t, 0x0B) is { } node)
            Effects.CallHandler(0x0B, t, node, false);
    }

    /// <summary>
    /// PoD tpov_00bb:203f Enlarge: DS:8511 = 18, DS:8512 = 0, then by casting level (cap 0) 1 → 0, 2 → 1, 3 → 51,
    /// 4 → 76, 5 → 91, 6 → 100, 7 → 19, 8 → 20, 9 → 21, **any other → 22** (Curse: 10 and 11 only). The first target
    /// tested by <c>tpov_00e2:16e6</c> (Curse's :1728): raised and carrying neither 0x39 nor 0x3F → the message, effect
    /// 0x0C for the duration with the strength code (PoD tpov_00e2:166e: 18 → exceptional + 1, else Strength + 100;
    /// <see cref="EffectHandlers.StrengthCode"/>; the test :16e6 runs its nested PoD tpov_00e2:172f, the permanent bytes
    /// against the new ones), removal on (<c>tpov_00e2:13e5</c>), the recalculation
    /// <c>tpov_00e2:186e</c>(0, target); otherwise the "unaffected" line.
    /// </summary>
    private void PodEnlarge(int spell)
    {
        byte str = 0x12, exc = 0;
        switch (CasterLevel(spell))
        {
            case 1: exc = 0; break;
            case 2: exc = 1; break;
            case 3: exc = 0x33; break;
            case 4: exc = 0x4C; break;
            case 5: exc = 0x5B; break;
            case 6: exc = 100; break;
            case 7: str = 0x13; break;
            case 8: str = 0x14; break;
            case 9: str = 0x15; break;
            default: str = 0x16; break;
        }
        Globals.Ds4844 = str;
        Ds4845 = exc;
        if (First is not { } t)
            return;
        if ((t[CreatureField.AbilitiesPermanent] < str || (str == 0x12 && t[CreatureField.StrengthExceptionalPermanent] < exc)) &&
            EffectHandlers.FindEffect(t, 0x39) is null && EffectHandlers.FindEffect(t, 0x3F) is null)
        {
            Event?.Invoke(t, spell, EffectEvent.SpellStrengthened);
            byte code = EffectHandlers.StrengthCode(str, exc);
            EffectHandlers.AddEffect(t, 0x0C, Duration(spell), code, true);
            PodRecalcCall(0, t);
        }
        else
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
    }

    /// <summary>
    /// PoD tpov_00bb:236d Sleep: DS:A7DC = 1, the budget DS:8511 = 4d4; each target (in list order) costs by its
    /// highest level 0x138 (unsigned) 0–1 → 1, 2 → 2, 3 → 4, 4 → 6, 5 → 10 for race 6 (0xAD) else 20, above → 20
    /// (DS:8512); asleep already (0x1ED = 1), carrying 0x35 or over the budget → it leaves the list, else the budget
    /// pays. Then the plain resolution.
    /// </summary>
    private void PodSleep(int spell, EclCharacter caster)
    {
        PodA7DC = 1;
        Globals.Ds4844 = Dice(4, 4);
        for (int i = 0; i < Targets.Count; i++)
        {
            if (Targets[i] is not { } t)
                continue; // the program reads the record through a nil pointer (low memory): rule (b), skipped
            Ds4845 = t.Pools[0x138] switch
            {
                0 when Dqk => 20, // 0x55C84: the hit dice less one, unsigned
                <= 1 => 1,
                2 => 2,
                3 => 4,
                4 => 6,
                5 => t.Pools.IsCreature ? (byte)10 : (byte)20,
                _ => 20,
            };
            if (t.Pools[0x1ED] != 1 && EffectHandlers.FindEffect(t, 0x35) is null && Globals.Ds4844 >= Ds4845)
                Globals.Ds4844 -= Ds4845;
            else
                Targets[i] = null;
        }
        Resolve(spell, 0, false, 0, 0, caster);
    }

    /// <summary>
    /// PoD tpov_00bb:1ae5(text, modifier) (Curse's :1b24, SotSB's tpov_0113:1cc8): from the last target to the first
    /// (nil skipped): a further one gets the flight from the caster (display); for ids 0x4F and 0x51 the last target
    /// counts as saved with save byte 1 (Curse's lost-last-target bug, fixed as Curse's: only when the pick went over its
    /// budget, <see cref="CotabPickOverBudget"/>); any other gets a saving throw (type +9, the modifier) with the save
    /// byte +8. Race 6 (0xAD) with ids 0x17 / 0x31, or id 0x6C on a target without bit 0x40 of 0x1A4, counts as saved.
    /// Then the effect add <c>tpov_00e2:2039</c> (saved or not) of the effect +10 for the duration (drawn after the
    /// save) with the casting level (cap 1), for id 0x51 + the caster's side × 0x80 and removal on.
    /// </summary>
    internal void PodHoldTargets(int spell, sbyte mod)
    {
        int n = Targets.Count;
        var info = Table[spell];
        bool lastOver = CotabAsProgram || CotabPickOverBudget;
        CotabPickOverBudget = false;
        for (int i = n - 1; i >= 0; i--)
        {
            if (Targets[i] is not { } t)
                continue;
            if (i < n - 1)
            {
                F.Sound.BeginResident();
                F.Sound.PodEffect(Sound.PodSoundWords.Cast); // tpov_00bb:1b52 (DS:3DEE)
                if (F.Flight is { } fly && _fight?.Geometry is CombatMap hm && Current is { } hc && hm.OnMap(hc) && hm.OnMap(t))
                {
                    var (fx, fy) = hm.Position(hc);
                    var (tx, ty) = hm.Position(t);
                    fly(FlightAnimation.Spell(fx, fy, tx, ty));
                }
                F.Sound.EndResident();
            }
            bool saved;
            byte saveByte;
            if (spell is 0x4F or 0x51 && i == n - 1 && lastOver)
            {
                saved = true;
                saveByte = 1;
            }
            else
            {
                saved = Effects.SavingThrow(t, info.SaveType, mod);
                saveByte = info.Save;
            }
            if (t.Pools.IsCreature && spell is 0x17 or 0x31)
                saved = true;
            if ((t.Pools[0x1A4] & 0x40) == 0 && spell == 0x6C)
                saved = true;
            if (DqkHoldFails(t, spell))
                saved = true;
            var cur = Current;
            byte level = PodLevelOf(cur, spell, true);
            bool onRemove = false;
            if (spell == 0x51)
            {
                level = (byte)(level + ((sbyte)(cur?.Pools[0x1EF] ?? 0) << 7));
                onRemove = true;
            }
            ushort minutes = Duration(spell);
            Effects.AddEffectWithMessage(t, info.Effect, minutes, level, onRemove, saveByte, saved,
                EffectEvent.EffectGained, SpellText(spell));
        }
    }

    /// <summary>
    /// PoD tpov_00bb:3bbc / :40a2 / :3ced / :4e3d: the first target (DS:AD3B) healed n d sides + bonus through the heal
    /// <c>tpov_00e2:212c</c>(target, amount, 0) (a byte), then the message. :3bbc and :40a2 do nothing with no target
    /// (DS:AD3A = 0); :3ced and :4e3d do not test the count (the program then heals a stale DS:AD3B: rule (b), Core
    /// draws the dice and heals nobody).
    /// </summary>
    private void PodHealFirst(int spell, int n, int sides, int bonus, bool countTest)
    {
        if (countTest && Targets.Count == 0)
            return;
        byte amount = (byte)(Dice(n, sides) + bonus);
        if (First is { } h && PodHealCall(h, amount, 0))
        {
            if (!countTest)
                Effects.PodEffectMessageSound(1); // :3d31, :4e81 (the Dark Queen's 0x57417, 0x5832E); the others' line is silent
            PodHealedLine(h, spell);
        }
    }

    /// <summary>
    /// PoD tpov_00bb:2625 (id 27): the budget DS:8511 = the caster's hit points (DS:9CEE + 0x1FC); the list is rebuilt
    /// from the party (DS:9CF2 along 0x1E3): each member with bit 0x10 of 0x1A4, in play (0x1EE), without effect 0x33
    /// and whose hit points fit the budget joins it and pays them. Then the plain resolution. (Curse tested the
    /// creature type.)
    /// </summary>
    private void PodPartyBudget(int spell, EclCharacter caster)
    {
        var cur = Current ?? caster;
        Globals.Ds4844 = cur.Hp;
        Targets.Clear();
        foreach (var p in Effects.List?.Invoke() ?? [])
        {
            if ((p.Pools[0x1A4] & 0x10) == 0 || p.Pools[0x1EE] == 0 || EffectHandlers.FindEffect(p, 0x33) is not null ||
                Globals.Ds4844 < p.Hp)
                continue;
            Globals.Ds4844 -= p.Hp;
            Targets.Add(p);
        }
        Resolve(spell, 0, false, 0, 0, caster);
    }

    /// <summary>
    /// PoD tpov_00bb:2b20 Strength on the first target, by its levels (record bytes, unsigned, the current levels only):
    /// magic-user 0x156 → 1d4, then cleric 0x151 or thief 0x157 → 1d6, then fighter 0x153, paladin 0x154 or ranger
    /// 0x155 → 1d8 (each roll replacing the last). None of these: the program adds an unset byte (as Curse's; an original
    /// bug, fixed as Curse's: the creature counts as a fighter). New Strength = current (0x11) + gain (a byte); above 18
    /// a fighter / paladin / ranger gets 18 / (current exceptional 0x1C + (Str − 18) × 10, at most 100), others 18 / 0.
    /// Raised (<c>tpov_00e2:16e6</c>, the permanent bytes): effect 0x26 for the duration with gain + 100, removal on
    /// (<c>:13e5</c>), the recalculation <c>tpov_00e2:186e</c>(target, 0). Not raised: nothing.
    /// </summary>
    private void PodStrength(int spell)
    {
        if (First is not { } t)
            return;
        bool fighter = t.Pools[0x153] > 0 || t.Pools[0x154] > 0 || t.Pools[0x155] > 0
            || (Dqk && t.Pools[0x152] > 0); // the knight
        bool any = t.Pools[0x156] > 0 || t.Pools[0x151] > 0 || t.Pools[0x157] > 0 || fighter;
        byte gain = 0;
        if (t.Pools[0x156] > 0)
            gain = Dice(1, 4);
        if (t.Pools[0x151] > 0 || t.Pools[0x157] > 0)
            gain = Dice(1, 6);
        if (fighter || !any) // no class: fixed as Curse's (docs/re/original-bugs.md "PoD: Strength on a creature with no class")
        {
            gain = Dice(1, 8);
            fighter = true;
        }
        byte str = (byte)(gain + t.Pools[0x11]);
        byte exc = 0;
        if (str > 0x12)
        {
            if (fighter)
            {
                byte e = (byte)((str - 0x12) * 10 + t.Pools[0x1C]);
                exc = e > 100 ? (byte)100 : e;
            }
            str = 0x12;
        }
        if (!CotabRaises(t, str, exc))
            return;
        EffectHandlers.AddEffect(t, 0x26, Duration(spell), (byte)(gain + 100), true);
        PodRecalcCall(0, t);
    }

    /// <summary>
    /// PoD tpov_00bb:3c06 (id 59) on the first target (no count test): raised to Strength 21 (<c>tpov_00e2:16e6</c>, the
    /// code 121) → the line; then, raised or not, effect **0x71** (Curse 0x92) for 1d4 × 10 + 40 minutes with the code,
    /// removal on, and the recalculation <c>tpov_00e2:186e</c>(target, 0). Not raised, the code is an unset byte (as
    /// Curse's: 121 taken, rule (b)).
    /// </summary>
    private void PodStrength21(int spell)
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
            return;
        EffectHandlers.AddEffect(t, 0x71, minutes, code, true);
        PodRecalcCall(0, t);
    }

    /// <summary>
    /// PoD tpov_00bb:41d1 Raise Dead on the first target: status (0x1ED) 6 or 1, Constitution 0x18 above 0 and race
    /// (0xAD) not 0 (Curse: race not 2); the lock DS:A7DB = 1 around the removal of 0x37 (Curse also removed 0x20);
    /// status 0, in play, Constitution − 1, the recalculation <c>tpov_00e2:186e</c>(target, 4), 1 hit point, the line.
    /// </summary>
    private void PodRaiseDead(int spell)
    {
        if (First is not { } t)
            return;
        if (t.Pools[0x1ED] is not (6 or 1) || t.Pools[0x18] == 0 || t.Pools.IsElf)
            return;
        Effects.Cells.Lock = 1;
        Effects.RemoveEffect(t, 0x37);
        Effects.Cells.Lock = 0;
        t.Pools[0x1ED] = 0;
        t.Pools[0x1EE] = 1;
        t.Pools[0x18]--;
        PodRecalcCall(4, t);
        t.Hp = 1;
        PodSay(t, spell, EffectEvent.Revived, "tpov_00bb:41c7", true); // :427b
    }

    /// <summary>
    /// PoD tpov_00bb:429b Slay Living on the first target: DS:A7D2 = 0x40, DS:A7D8 = 0x43, class 9 on it (immunities may
    /// clear the damage: then the "unaffected" line). A failed saving throw (type 4) without bit 8 of 0x1A5 (immune to
    /// death, the immunity test's element 0x40 bit) → status 6 through <c>tpov_00e2:0000</c>
    /// (<see cref="EffectHandlers.PodInflictStatus"/>); else DS:A7D2 = 8 and 2d8 + 1 (<c>:13bf</c>, DS:A7D6 = 2) as
    /// non-weapon damage <c>tpov_00e2:1d19</c>(target, damage, 0, 0).
    /// </summary>
    private void PodSlayLiving(int spell)
    {
        if (First is not { } t)
            return;
        F.DamageFlags = 0x40;
        F.PendingDamage = 0x43;
        Effects.Trigger(9, t, F);
        if (F.PendingDamage == 0)
        {
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
            return;
        }
        if (!Effects.SavingThrow(t, 4, 0) && (t.Pools[0x1A5] & 8) == 0)
            Effects.PodInflictStatus(t, 6, EffectEvent.FallsDead, PodLine("tpov_00bb:4284")); // :42fe
        else
        {
            F.DamageFlags = 8;
            byte d = (byte)(PodDamageDice(2, 8) + 1);
            Effects.PodNonWeaponDamage(t, d, 0, false);
        }
    }

    /// <summary>
    /// PoD tpov_00bb:4365 Entangle: DS:A7DC = 1; nothing more when the global area byte DS:87F8 + 0x21 is set (outdoors
    /// presumably; the byte's name only, the test is ported). Each target (nil skipped): a saving throw (type 4), then the effect add
    /// <c>tpov_00e2:2039</c> of **0x1B** (Curse 0x88) for the duration of id 0x4E, strength 0, no removal call, save byte
    /// 1. DS:A7DC = 0 at the end.
    /// </summary>
    private void PodEntangle(int spell)
    {
        PodA7DC = 1;
        var mem = _fight?.Memory ?? PodMemory;
        if (mem is not null && mem.PodGlobals.Length > 0x21 && mem.PodGlobals[0x21] != 0)
        {
            PodA7DC = 0;
            return;
        }
        for (int i = 0; i < Targets.Count; i++)
        {
            if (Targets[i] is not { } t)
                continue;
            bool saved = Effects.SavingThrow(t, 4, 0);
            Effects.AddEffectWithMessage(t, 0x1B, Duration(0x4E), 0, false, 1, saved, EffectEvent.EffectGained, SpellText(spell));
        }
        PodA7DC = 0;
    }

    /// <summary>
    /// PoD tpov_00bb:47df Fire Shield on the caster (DS:9CEE): an AI-run caster (0x1F0) picks 1d2 − 1 (0 hot, 1 cold;
    /// Curse 1d10), a player the letter menu <c>tpov_0108:1009</c> (<see cref="CotabMenu"/>); hot: effect 0x32, cold:
    /// 0x36, each with **0x70** (Curse 0x8F) for the duration of id 0x55, strength 0, no removal call (the effect add
    /// <c>tpov_00e2:2039</c>); another answer: the yes / no <c>tpov_0108:2254</c> (yes ends, no asks again).
    /// </summary>
    private void PodFireShield(int spell)
    {
        if (Current is not { } c)
            return;
        while (true)
        {
            char k = c.Pools[0x1F0] != 0 && (!Dqk || InCombat) ? (Dice(1, 2) - 1 == 0 ? 'H' : 'C') : CotabMenu?.Invoke(c, 0) ?? 'H';
            if (k == 'H' && DqkUnderWater) // 0x57D74
            {
                DqkNothingUnderWater(spell, c);
                return;
            }
            if (k is 'H' or 'C')
            {
                Effects.AddEffectWithMessage(c, k == 'H' ? (byte)0x32 : (byte)0x36, Duration(0x55), 0, false, 0, false,
                    EffectEvent.EffectGained, SpellText(spell));
                Effects.AddEffectWithMessage(c, 0x70, Duration(0x55), 0, false, 0, false);
                return;
            }
            if ((CotabMenu?.Invoke(c, 1) ?? 'Y') == 'Y')
                return;
        }
    }

    /// <summary>
    /// PoD tpov_00bb:4bce Feeblemind on the first target (no count test): its save byte 0x136 kept, then −1 for class
    /// (0xAE) 0, +4 for 5, else +2; the plain resolution; when it carries 0x44 the handler runs (<c>tpov_00e2:00bd</c>,
    /// no record) and **every memorised slot (0x1E + 0..0x8C) with bit 0x80 is cleared** (new in PoD); the save byte put
    /// back.
    /// </summary>
    private void PodFeeblemind(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        byte kept = t.Pools[0x136];
        t.Pools[0x136] = t.Pools[0xAE] switch
        {
            0 => (byte)(kept - 1),
            5 => (byte)(kept + 4),
            _ => (byte)(kept + 2),
        };
        Resolve(spell, 0, false, 0, 0, caster);
        if (EffectHandlers.FindEffect(t, 0x44) is not null)
        {
            Effects.CallHandler(0x44, t, null, false);
            for (int i = 0; i <= 0x8C; i++)
                if ((t.Pools[0x1E + i] & 0x80) != 0)
                    t.Pools[0x1E + i] = 0;
        }
        t.Pools[0x136] = kept;
    }

    /// <summary>
    /// PoD tpov_00bb:3f73 Poison: the resolution with element 8; then DS:A7D1 = 0x40 and class 9 on the creature of the
    /// caster's combat record (0x1E7 → + 9, the last one it struck); still 0x40 → handler 0x40 on the caster with a
    /// record the program never sets (stack residue, rule (b): none here). Outside a fight the combat record is nil
    /// (the program reads low memory): Curse's fix, no class run.
    /// </summary>
    private void PodPoison(int spell, EclCharacter caster)
    {
        if (Dqk && !InCombat) // 0x57601: nothing without the caster's combat record
            return;
        Resolve(spell, 0, false, 0, 8, caster);
        var cur = Current ?? caster;
        var other = InCombat ? F.Record(cur).Other : null;
        Effects.Cells.PendingEffect = 0x40;
        if (other is not null)
            Effects.Trigger(9, other, F);
        if (Effects.Cells.PendingEffect == 0x40)
            Effects.CallHandler(0x40, cur, null, false);
    }

    /// <summary>
    /// PoD tpov_00bb:3ffa Sticks to Snakes, on DS:AD3B (no nil test; nil: nothing, rule (b)): the highest level 0x138
    /// (unsigned) below 6 → the resolution with strength the casting level <c>tpov_00ec:2d90</c>(spell, cap 1) and element
    /// 8, then, when the target carries effect 3 (<c>tpov_00ec:27c1</c>), its handler with that record
    /// (<c>tpov_00e2:00bd</c>(3, target, node, 0)); else, the target not helpless (<c>tpov_00ec:0e7a</c>), the
    /// "unaffected" line (<c>tpov_00ec:1b08</c>(CS:3FE8, 1, 10)). Curse's <c>tpov_00c2:435a</c> reads its level byte
    /// signed and shows the line to a helpless target too (read in the disassembly, s178).
    /// </summary>
    private void PodSticksToSnakes(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if (t.Pools[0x138] < 6)
        {
            Resolve(spell, PodLevelOf(Current, spell, true), false, 0, 8, caster);
            if (EffectHandlers.FindEffect(t, 3) is { } node)
                Effects.CallHandler(3, t, node, false);
        }
        else if (!FightRules.IsHelpless(t))
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
    }

    /// <summary>
    /// PoD tpov_00bb:495e Fumble on the first target (no count test): DS:A7D2 = 0x40; a saving throw (type 4): failed →
    /// effect 0x1B, saved → 0x2A, for the duration of id 0x56, strength 0 (the effect add <c>tpov_00e2:2039</c>), and
    /// when the target then carries it its handler runs (no record); then the plain resolution with removal on.
    /// </summary>
    private void PodFumble(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        F.DamageFlags = 0x40;
        byte id = Effects.SavingThrow(t, 4, 0) ? (byte)0x2A : (byte)0x1B;
        Effects.AddEffectWithMessage(t, id, Duration(0x56), 0, false, 0, false, EffectEvent.EffectGained,
            Dqk && id == 0x2A ? DqkKey(FumbleSaved) : SpellText(spell));
        if (EffectHandlers.FindEffect(t, id) is not null)
            Effects.CallHandler(id, t, null, false);
        if (!Dqk) // 0x57EAF ends here
            Resolve(spell, 0, true, 0, 0, caster);
    }

    /// <summary>
    /// PoD tpov_00bb:4b22 Cone of Cold: DS:A7DC = 1; L = the casting level (cap 0); n = (L + 1) ÷ 2, at least 1; the
    /// cone <c>tpov_00bb:1736</c>(n, 2, the aim DS:AE5C / AE5B, the caster's square) lists the targets (Curse's
    /// <see cref="CotabCone"/>; with no combat map the list is empty, as the program's outside a fight); then, unlike
    /// Curse (which stops when the cone fails), always the damage L + L d4 (<c>tpov_00e2:13bf</c>, DS:A7D6 = L),
    /// element 0x0A, and the resolution.
    /// </summary>
    private void PodConeOfCold(int spell, EclCharacter caster)
    {
        PodA7DC = 1;
        byte level = CasterLevel(spell);
        byte n = (byte)((level + 1) >> 1);
        if (n == 0)
            n = 1;
        if (_fight?.Geometry is null)
            Targets.Clear();
        else
            PodCone(n, 2); // PoD tpov_00bb:1736 (FightSpells.PodFight.cs)
        ushort d = (ushort)(level + PodDamageDice(level, 4)); // a word (PoD tpov_00bb:4ba8: L + the dice, 16 bits)
        PodResolve(spell, 0, false, d, 0x0A, caster);
    }

    /// <summary>PoD tpov_00e2:160b(creature, id): when the creature carries <paramref name="id"/>, the line and the
    /// removal of that record (tpov_00e2:0104); true then.</summary>
    private bool PodRemoveWithLine(EclCharacter c, byte id, int spell)
    {
        if (EffectHandlers.FindEffect(c, id) is not { } node)
            return false;
        PodSay(c, spell, EffectEvent.Other, "tpov_00e2:1602", true); // tpov_00e2:1648
        Effects.RemoveEffect(c, id, node);
        return true;
    }

    /// <summary>
    /// PoD tpov_00bb:2581 (id 26 Slow Poison; Curse's tpov_00c2:2519 differs) on DS:AD3B (no nil test; nil: nothing, rule
    /// (b)): status 0x1ED = 1 (dead) → the list's first entry nil, nothing else. Carrying effect 0x37 (<c>tpov_00ec:27c1</c>):
    /// hit points 0x1FC 0 → 1; status 0x1ED := 0 and in play 0x1EE := 1 (PoD's own; Curse calls handler 0x4E instead);
    /// the resolution <c>:0ed6</c> with strength 255 and removal on, then effect 0x0F for 10 minutes, param 255, removal
    /// on (<c>tpov_00e2:13e5</c>, no text).
    /// </summary>
    private void PodSlowPoison(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if (t.Pools[0x1ED] == 1)
        {
            Targets[0] = null;
            return;
        }
        if (EffectHandlers.FindEffect(t, 0x37) is null)
            return;
        if (t.Pools[0x1FC] == 0)
            t.Hp = 1;
        t.Pools[0x1ED] = 0;
        t.Pools[0x1EE] = 1;
        Resolve(spell, 0xFF, true, 0, 0, caster);
        EffectHandlers.AddEffect(t, 0x0F, 10, 0xFF, true);
    }

    /// <summary>
    /// PoD tpov_00bb:4693 (id 84 Fear; Curse's tpov_00c2:4ae2 differs): DS:A7DC = 1; the cone <c>:1736</c>(6, 3) from the
    /// current creature toward the aim; no targets → DS:A7DC = 0, done. Each target of DS:AD3A (no nil test; nil
    /// skipped, rule (b)) saves (<c>tpov_00e2:12c9</c>, type 4): saved → its line; failed → effect 0x6F (Curse 0x8E) for
    /// the duration <c>:0e1d</c>(0x54), param 0, removal on, a save negates (<c>tpov_00e2:2039</c>, the spell's text);
    /// then only when the target carries 0x6F (<c>tpov_00ec:27c1</c>; Curse writes regardless): combat record +0x0F
    /// (forced to flee) := 1, 0x1F0 := 1, control byte 0x147 at or below 0x7F → 0xB3, combat record +9 (last struck)
    /// := nil. Then DS:A7DC = 0. Pinned in a fight by the oracle (s186: pod_spell_fight_oracle.py's 84 cases,
    /// PodSpellFightTests; the cone with no creature on its main line is the known stack-residue case, not compared).
    /// </summary>
    private void PodFear(int spell)
    {
        PodA7DC = 1;
        if (_fight?.Geometry is null)
            Targets.Clear();
        else
            PodCone(6, 3); // PoD tpov_00bb:1736 (FightSpells.PodFight.cs)
        foreach (var t in Targets.ToList())
        {
            if (t is null)
                continue;
            bool saved = Effects.SavingThrow(t, 4, 0);
            if (saved)
            {
                Event?.Invoke(t, spell, EffectEvent.Unaffected);
                continue;
            }
            Effects.AddEffectWithMessage(t, 0x6F, Duration(0x54), 0, true, 1, saved, EffectEvent.EffectGained,
                SpellText(spell));
            if (EffectHandlers.FindEffect(t, 0x6F) is null)
                continue;
            if (InCombat)
                F.Record(t)[CombatRecord.Turned] = 1; // PoD +0x0F
            t.Pools[0x1F0] = 1;
            if (t.Pools[0x147] <= 0x7F)
                t.Pools[0x147] = 0xB3;
            if (InCombat)
                F.Record(t).Other = null;
        }
        PodA7DC = 0;
    }

    /// <summary>PoD tpov_00bb:2c67, the disease cure on DS:AD3B (Curse's tpov_00c2:3037): the lock DS:A7DB = 1;
    /// 0x22 removed (<c>tpov_00e2:160b</c>) → cured; 0x2B removed → cured, then 0x2C and 0x1F removed and the
    /// recalculation <c>tpov_00e2:186e</c>(target, 0); the lock 0.</summary>
    private bool PodCureDisease(EclCharacter t, int spell)
    {
        bool cured = false;
        Effects.Cells.Lock = 1;
        if (PodRemoveWithLine(t, 0x22, spell))
            cured = true;
        if (PodRemoveWithLine(t, 0x2B, spell))
        {
            cured = true;
            Effects.RemoveEffect(t, 0x2C);
            Effects.RemoveEffect(t, 0x1F);
            PodRecalcCall(0, t);
        }
        if (Dqk && DqkCureRot(t, spell))
            cured = true;
        Effects.Cells.Lock = 0;
        return cured;
    }

    /// <summary>
    /// PoD tpov_00bb:2d20 Heal (SotSB's tpov_0113:304e) on the first target (no count test): the disease cure
    /// (<c>:2c67</c>, its line); 0x21 removed with its line (<c>tpov_00e2:160b</c>); 0x44 removed → the line and the
    /// recalculations <c>tpov_00e2:186e</c>(target, 1) and (target, 2); then d = 1d4, and the heal
    /// <c>tpov_00e2:212c</c>(target, the maximum 0xB2 − hit points 0x1FC − d, 0) (0 when hit points + d pass the
    /// maximum: signed words), its line.
    /// </summary>
    private void PodHeal36(EclCharacter t, int spell)
    {
        if (Dqk)
            DqkHealDisease(t, spell); // 0x5655F
        else
            PodCureDisease(t, spell);
        if (PodRemoveWithLine(t, 0x21, spell) && Dqk)
            DqkSay(t, spell, EffectEvent.Other, BlindnessGone, true);
        if (PodRemoveWithLine(t, 0x44, spell))
        {
            if (Dqk)
                DqkSay(t, spell, EffectEvent.Other, IntellectBack, true);
            PodRecalcCall(1, t);
            PodRecalcCall(2, t);
        }
        int d = Dice(1, 4);
        d = t.Hp + d > t.HpMax ? 0 : t.HpMax - t.Hp - d;
        if (PodHealCall(t, d, 0))
            PodHealedLine(t, spell);
    }

    /// <summary>
    /// PoD tpov_00bb:3ad0 Harm (SotSB's tpov_0113:3f02) on the first target (no count test): DS:A7D2 = 8; effect 0x22
    /// added (<c>tpov_00e2:2039</c>, duration 0, no save) with its text, the line; then non-weapon damage
    /// <c>tpov_00e2:1d19</c>(target, hit points − 1d4 (a word), 0, 0).
    /// </summary>
    private void PodHarm(EclCharacter t, int spell)
    {
        F.DamageFlags = 8;
        // PoD's add passes CS:3ACF, an empty text (no message; SotSB's passed its line), then its own line :3b3b
        Effects.AddEffectWithMessage(t, 0x22, 0, 0, false, 0, false, null, null);
        PodSay(t, spell, EffectEvent.Other, "ds:4025+ds:456d", true);
        if (Dqk && t.Hp <= 4) // 0x5721C
            return;
        ushort dmg = (ushort)Math.Min(t.Hp - Dice(1, 4), 0x7FFF);
        Effects.PodNonWeaponDamage(t, dmg, 0, false);
    }

    /// <summary>PoD tpov_00bb:3d5e (id 63, SotSB's tpov_0113:41c8) on the caster: the age word 0xB0 − (1d4 + 1); below
    /// 18 (unsigned) → 18, one line, else another.</summary>
    private void PodAge(EclCharacter c, int spell)
    {
        ushort age = (ushort)(c.Pools.Word(0xB0) - (Dice(1, 4) + 1));
        bool clamped = age < 0x12; // :3d96, the word written first, then compared
        if (clamped)
            age = 0x12;
        c.Pools[0xB0] = (byte)age;
        c.Pools[0xB1] = (byte)(age >> 8);
        PodSay(c, spell, EffectEvent.Other, clamped ? "tpov_00bb:3d3a" : "tpov_00bb:3d4e", true); // :3dc3 / :3de5
    }

    /// <summary>
    /// PoD tpov_00bb:4cde (id 96, SotSB's tpov_0113:56ff): a nil first target → nothing. A target of race (0xAD, signed)
    /// below 6, or with bit 2 of 0x1A4: the resolution with strength casting level (cap 1) + the caster's side × 0x80,
    /// removal on, then its 0x0B handler when it carries one (<c>tpov_00e2:00bd</c>); else its own line DS:4025 +
    /// CS:4CD9 + DS:4203 (tpov_00ec:1b08, row 10, pause).
    /// </summary>
    private void Pod96(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if (!t.Pools.IsCreatureOrAbove || (t.Pools[0x1A4] & 2) != 0)
        {
            var cur = Current ?? caster;
            Resolve(spell, (byte)(PodLevelOf(cur, spell, true) + ((sbyte)cur.Pools[0x1EF] << 7)), true, 0, 0, caster);
            if (EffectHandlers.FindEffect(t, 0x0B) is { } node)
                Effects.CallHandler(0x0B, t, node, false);
        }
        else
            PodSay(t, spell, EffectEvent.Unaffected, "ds:4025+tpov_00bb:4cd9+ds:4203", true); // :4d9d..:4dc1, row 10, pause 1
    }

    /// <summary>
    /// PoD tpov_00bb:3012 Dispel Magic: DS:A7DC = 1, L = the casting level (cap 0); **each** target of the list (Curse:
    /// the first one each time): each effect record whose param (+3) is below 0xFF, x = param AND **0x1F** (Curse 0x0F)
    /// (DS:8512), the chance DS:8511 = 50 + 5 × (L − x) when L is higher, 50 − 2 × (x − L) when lower, else 50 (a byte);
    /// 1d100 at most the chance → the record goes (<c>tpov_00e2:0104</c>, its removal handler first); the walk keeps
    /// each record's next from before (<see cref="DispelWalk"/>). Any gone → the message. In a fight (DS:880C = 5) the
    /// clouds around the aim (<see cref="PodDispelClouds"/>) and then <c>tpov_00e2:237b</c>(1).
    /// </summary>
    private void PodDispelMagic(int spell)
    {
        PodA7DC = 1;
        byte lvl = CasterLevel(spell);
        foreach (var t in Targets.ToList())
        {
            if (t is null)
                continue; // the program reads the effect list through a nil pointer: rule (b)
            bool any = DispelWalk(t, rec =>
            {
                if (rec[3] == 0xFF)
                    return false;
                Ds4845 = (byte)(rec[3] & 0x1F);
                byte chance = lvl > Ds4845 ? (byte)((lvl - Ds4845) * 5 + 0x32)
                    : lvl < Ds4845 ? (byte)(0x32 - (Ds4845 - lvl) * 2) : (byte)0x32;
                Globals.Ds4844 = chance;
                return Dice(1, 100) <= chance;
            });
            if (any)
                Effects.PodEffectMessageSound(1); // :3154, the Dark Queen's 0x5680E
            if (any && Dqk)
                DqkSay(t, spell, EffectEvent.SpellMagicDispelled, "879e", false);
            else if (any)
                Event?.Invoke(t, spell, EffectEvent.SpellMagicDispelled);
        }
        if (InCombat)
            PodDispelClouds(lvl);
    }

    /// <summary>[Test seam] PoD Dispel Magic's cloud roll (<see cref="PodDispelCloudRoll"/>) with the program's stale
    /// DS:8512 for a cloud above the caster (the original bug it fixes).</summary>
    internal bool PodDispelCloudAsProgram { get; set; }

    /// <summary>[Test seam] PoD <c>tpov_0135:0a4d</c>(8, 3, aim y, aim x), the view redrawn on the aim after each cloud
    /// square Dispel Magic tested (x, y).</summary>
    internal Action<int, int>? PodDispelRedrawSeen { get; set; }

    /// <summary>[Test seam] Replaces PoD <c>tpov_00e2:237b</c>(1) (the dispelled clouds ended,
    /// <see cref="EffectHandlers.PodEndClouds"/>, which runs when null).</summary>
    internal Action<byte>? PodCloudsEnd { get; set; }

    /// <summary>
    /// PoD <c>tpov_00bb:3012</c>'s clouds (DS:880C = 5): DS:B16D = 0..8 walks the aim (DS:AE5B, AE5C) + direction
    /// DS:B16D (DS:3EAC / 3EB5: north first, clockwise, the aim itself last), each square a byte add. A square whose
    /// cell (<c>tpov_0135:060f</c>) is 0x1D (Stinking Cloud) or 0x1C (Cloudkill) walks the one cloud list DS:AE5D
    /// (<see cref="CombatMap.PodClouds"/>) with 4 cells (0x1D) or 9 (0x1C), each cloud's cell i at its square +0x1A /
    /// +0x1B + direction DS:53E5 + i (<see cref="CombatMap.PodCloudCells"/>, used or not, compared as signed words):
    /// a cell on the square makes the roll <c>tpov_00bb:2f81</c>(the cloud's +0x1D) (<see cref="PodDispelCloudRoll"/>),
    /// and a roll passed sets +0x1C = 0xFF (each further cell on the square rolls again). Then the view on the aim,
    /// <c>tpov_0135:0a4d</c>(8, 3, aim). After the nine squares <c>tpov_00e2:237b</c>(1)
    /// (<see cref="EffectHandlers.PodEndClouds"/>).
    /// Unlike Curse (<see cref="CotabDispelClouds"/>) no effect is removed here and a failed cloud is tested again.
    /// </summary>
    private void PodDispelClouds(byte lvl)
    {
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): PoD Dispel Magic's cloud test needs the combat map; skipped");
            return;
        }
        for (int d = 0; d <= 8; d++)
        {
            byte x = (byte)(Aim.X + CombatTables.DirDx[d]), y = (byte)(Aim.Y + CombatTables.DirDy[d]);
            int kind = map.Contents(x, y).Terrain;
            if (kind is not (CombatMap.PodStinkingCloud or CombatMap.PodCloudkill))
                continue;
            int cells = kind == CombatMap.PodStinkingCloud ? 4 : 9;
            foreach (var cl in map.PodClouds.ToList())
                for (int i = 1; i <= cells; i++)
                {
                    int dir = CombatMap.PodCloudCells[i];
                    if ((sbyte)x == (sbyte)(byte)cl.X + CombatTables.DirDx[dir] &&
                        (sbyte)y == (sbyte)(byte)cl.Y + CombatTables.DirDy[dir] && PodDispelCloudRoll(lvl, cl.PodLevel))
                        cl.PodRounds = 0xFF;
                }
            PodDispelRedrawSeen?.Invoke((byte)Aim.X, (byte)Aim.Y);
        }
        if (PodCloudsEnd is { } end)
            end(1);
        else
            Effects.PodEndClouds(1); // PoD tpov_00e2:237b(1)
    }

    /// <summary>
    /// PoD <c>tpov_00bb:2f81</c>(cloud level), nested in <c>:3012</c> (L its casting level): DS:8511 = 50 + 5 × (L −
    /// level) when L is higher, 50 when equal, a byte; when the cloud is higher the program computes 50 − 2 × (DS:8512 −
    /// L) from DS:8512, the last effect param (AND 0x1F) the target walk tested (or older), not the cloud's level: an
    /// original bug, fixed (the cloud's level, as Curse's <c>tpov_00c2:3126</c>; <see cref="PodDispelCloudAsProgram"/>
    /// keeps the program's read; docs/re/original-bugs.md). Then 1d100 (<c>tpov_00e2:1374</c>) at most DS:8511.
    /// </summary>
    private bool PodDispelCloudRoll(byte lvl, byte level)
    {
        byte chance = level < lvl ? (byte)((lvl - level) * 5 + 0x32)
            : lvl < level ? (byte)(0x32 - ((PodDispelCloudAsProgram ? Ds4845 : level) - lvl) * 2) : (byte)0x32;
        Globals.Ds4844 = chance;
        return Dice(1, 100) <= chance;
    }

    /// <summary>
    /// PoD tpov_00bb:3336 Remove Curse on DS:AD3B: 0x2B removed with its line (<c>tpov_00e2:160b</c>) → the message,
    /// done. Else the first item (list 0x1A7, link +0x2A) with its cursed byte +0x36 set: unreadied (+0x34 = 0); when
    /// its power +0x3E is above 0x7F, DS:AE80 = 1 and the item handler (DS:A9E2, PoD tpov_007c's id 0x7F with the item)
    /// runs removed, then the recalculation <c>tpov_00e2:186e</c>(target, k) for k = 0..5; the message. (Curse removed
    /// 0x24 first.) The item path is read (s215): the walk stops at the first cursed item, and tpov_00e2:00bd(1, item,
    /// target, +0x3E) with DS:AE80 set calls [DS:A9E2]; the oracle's cases carry no items.
    /// </summary>
    private void PodRemoveCurse(EclCharacter t, int spell)
    {
        if (PodRemoveWithLine(t, 0x2B, spell))
        {
            Effects.PodEffectMessageSound(1); // :336a, the Dark Queen's 0x56AAF
            Event?.Invoke(t, spell, EffectEvent.SpellCurseLifted);
            return;
        }
        var item = t.Items.FirstOrDefault(i => i.Length > 0x3E && i[0x36] != 0);
        if (item is null)
            return;
        item[0x34] = 0;
        if (item[0x3E] > 0x7F)
        {
            if (Effects.PodEngine is not null)
                Effects.PodRun(0x7F, t, item, true);
            for (int a = 0; a <= 5; a++)
                PodRecalcCall(a, t);
        }
        Effects.PodEffectMessageSound(1); // :342c, the Dark Queen's 0x56AAF
        Event?.Invoke(t, spell, EffectEvent.SpellItemUncursed);
    }

    /// <summary>
    /// PoD tpov_00bb:50f8 (id 103): the caster's combat record (0x1E7) + 9, the creature it last struck, := the first
    /// target; then the handler of id 0x65 (the table entry DS:A97A) on the caster with no record. Outside a fight the
    /// combat record is nil (the program writes low memory: rule (b), Core only runs the handler).
    /// </summary>
    private void Pod103(EclCharacter caster)
    {
        var cur = Current ?? caster;
        if (InCombat)
            F.Record(cur).Other = First;
        Effects.CallHandler(0x65, cur, null, false);
    }

    /// <summary>
    /// PoD tpov_00bb:5142 (id 104) on the first target: DS:A7D2 = 0x48, DS:A7D8 = 0xFF, class 9 on it; without bit 8 of
    /// 0x1A5 (immune to death) and with the damage still set → status 8 through <c>tpov_00e2:0000</c>
    /// (<see cref="EffectHandlers.PodInflictStatus"/>); else the "unaffected" line. No saving throw.
    /// </summary>
    private void Pod104(EclCharacter t, int spell)
    {
        F.DamageFlags = 0x48;
        F.PendingDamage = 0xFF;
        Effects.Trigger(9, t, F);
        if ((t.Pools[0x1A5] & 8) == 0 && F.PendingDamage != 0)
            Effects.PodInflictStatus(t, 8, EffectEvent.FallsDead, PodLine("tpov_00bb:5127")); // :5190
        else
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
    }

    /// <summary>PoD tpov_00bb:51d1 (id 105, Resurrection) on the first target: status 6, Constitution 0x18 above 0 and
    /// race (0xAD, signed) above 0 → 0x37 removed (no lock), status 0, in play, hit points = the maximum 0xB2, the line
    /// (no Constitution loss, no recalculation).</summary>
    private void Pod105(EclCharacter t, int spell)
    {
        if (t.Pools[0x1ED] != 6 || t.Pools[0x18] == 0 || t.Pools.IsElfOrBelow)
            return;
        Effects.RemoveEffect(t, 0x37);
        t.Pools[0x1ED] = 0;
        t.Pools[0x1EE] = 1;
        t.Hp = t.HpMax;
        PodSay(t, spell, EffectEvent.Revived, "ds:4025+tpov_00bb:51c5", true); // :5261
    }

    /// <summary>
    /// PoD tpov_00bb:52b8 (id 109) on the first target: with a ranger level (<c>tpov_0102:1276</c>(target, 4)) above 0,
    /// effect 0x77 for 0 minutes with strength the casting level of id 0x6D (cap 0); else effect 0x14 for the duration of
    /// 0x6D with strength the ranger level (0). Both through the effect add <c>tpov_00e2:2039</c> with no save.
    /// </summary>
    private void Pod109(EclCharacter t, int spell)
    {
        byte ranger = PodClassLevel(t, 4);
        if (ranger > 0)
            Effects.AddEffectWithMessage(t, 0x77, 0, CasterLevel(0x6D), false, 0, false, EffectEvent.EffectGained, SpellText(spell));
        else
            Effects.AddEffectWithMessage(t, 0x14, Duration(0x6D), ranger, false, 0, false, EffectEvent.EffectGained, SpellText(spell));
    }

    /// <summary>
    /// PoD tpov_00bb:5382 110 Death Spell (SotSB's tpov_0113:58e5): DS:A7DC = 1, DS:A7D2 = 0x40, the budget DS:8511 =
    /// 4d20 × 2 (a byte). Each target in list order (no nil test): the cost DS:8512 by its highest level 0x138: 0 → 1,
    /// 1 → 2, 2–3 → 8, 4–5 → 16, 6 → 16 when its maximum hit points 0xB2 are at most 51, else 20, 7–8 → 20, above →
    /// 0xA2; DS:A7D8 = 100 and class 9 on it; without bit 8 of 0x1A5, with the damage still set and the cost within the
    /// budget → the budget pays and status 6 (<c>tpov_00e2:0000</c>); otherwise it leaves the list.
    /// </summary>
    private void PodDeathSpell()
    {
        PodA7DC = 1;
        F.DamageFlags = 0x40;
        Globals.Ds4844 = (byte)(Dice(4, 20) << 1);
        for (int i = 0; i < Targets.Count; i++)
        {
            if (Targets[i] is not { } t)
                continue; // the program reads the record through a nil pointer: rule (b)
            Ds4845 = t.Pools[0x138] switch
            {
                0 => 1,
                1 => 2,
                2 or 3 => 8,
                4 or 5 => 0x10,
                6 => t.Pools[0xB2] <= 0x33 ? (byte)0x10 : (byte)0x14,
                7 or 8 => 0x14,
                _ => 0xA2,
            };
            F.PendingDamage = 0x64;
            Effects.Trigger(9, t, F);
            if ((t.Pools[0x1A5] & 8) == 0 && F.PendingDamage != 0 && Globals.Ds4844 >= Ds4845)
            {
                Globals.Ds4844 -= Ds4845;
                Effects.PodInflictStatus(t, 6, EffectEvent.FallsDead, PodLine("tpov_00bb:5377")); // :5488
            }
            else
                Targets[i] = null;
        }
    }

    /// <summary>
    /// PoD tpov_00bb:54d9 (111; DS:A7D2 = 0x48, status 6, the items lost) and :57b2 (114; 0x40, status 7) on the first
    /// target (no count test): DS:A7D8 = 0xFF, class 9 on it; still damage → a saving throw (type 4): failed → the status
    /// through <c>tpov_00e2:0000</c>, and for 111 every item leaves its list (<c>tpov_00ec:18ef</c>(target, item) on the
    /// head until none, tpov_00bb:5545..556c, no other step and no recalculation; read s215, the oracle's creatures
    /// carry no items); saved (111) or no damage → the line.
    /// </summary>
    private void PodSaveOrStatus(EclCharacter t, int spell, byte element, byte status, bool items)
    {
        F.DamageFlags = element;
        F.PendingDamage = 0xFF;
        Effects.Trigger(9, t, F);
        if (F.PendingDamage == 0)
        {
            if (items)
                Event?.Invoke(t, spell, EffectEvent.Unaffected);
            return;
        }
        if (Effects.SavingThrow(t, 4, 0))
        {
            if (items)
                Event?.Invoke(t, spell, EffectEvent.Unaffected);
            return;
        }
        // 111: tpov_00bb:5536 its CS:54BD; 114: :580e DS:4025 + :5818 CS:57A2 (load, then concatenation)
        Effects.PodInflictStatus(t, status, EffectEvent.FallsDead,
            PodLine(items ? "tpov_00bb:54bd" : "ds:4025+tpov_00bb:57a2"));
        if (items)
            while (t.Items.Count > 0)
                t.Items.RemoveAt(0);
    }

    /// <summary>
    /// PoD tpov_00bb:560d (113, SotSB's tpov_0113:5ad5) on the first target (no count test): a statue (0x1ED = 7) → status
    /// 0, in play, 1 hit point, the line; in a fight its body (DS:A6A0 + 7·k) puts its square's terrain back and leaves
    /// the list, and the creature is placed again. Read off <c>:5675</c>..<c>:5776</c> (s215): with DS:880C = 5 the body
    /// whose creature is t (the program walks from 1 until it finds it) writes its terrain byte back into the map cell
    /// (DS:A6E0 + 0x32·y + x + 7), the later entries move down one (7 bytes each) and the count DS:A6DF drops; then
    /// <c>tpov_0135:122b</c>(1, y, x, t) at t's square (<c>tpov_0135:0ca2</c> / <c>:0cca</c>; <see cref="CombatMap.TryPlace"/>
    /// with moving set, PodCombatSquares.Place), and when it places, the arena redraw around the cursor
    /// (<c>tpov_0135:0a4d</c>(DS:AE5B, DS:AE5C, 0, 8): presentation, ours). Then, statue or not, the plain resolution.
    /// </summary>
    private void PodStoneToFlesh(EclCharacter t, int spell, EclCharacter caster)
    {
        if (t.Pools[0x1ED] == 7)
        {
            t.Pools[0x1ED] = 0;
            t.Pools[0x1EE] = 1;
            t.Hp = 1;
            PodSay(t, spell, EffectEvent.Revived, "ds:4025+tpov_00bb:55f9", false); // :5670, no pause
            if (InCombat && _fight?.Geometry is CombatMap map)
            {
                int i = map.Bodies.FindIndex(b => b is not null && ReferenceEquals(b.Creature, t));
                if (i >= 0)
                {
                    var b = map.Bodies[i]!;
                    if (CombatArena.InArena(b.X, b.Y))
                        map.Arena[b.X, b.Y] = b.Terrain;
                    map.Bodies.RemoveAt(i);
                    var (x, y) = map.Position(t);
                    map.TryPlace(t, x, y, true, F);
                }
            }
        }
        Resolve(spell, 0, false, 0, 0, caster);
    }

    /// <summary>PoD tpov_00bb:582b (116, SotSB's tpov_0113:6038): DS:A7DC = 1; a target (no nil test) of another side
    /// than the caster's (0x1EF), or in a fight one with an enemy beside it (<c>tpov_00ec:2a6f</c>), leaves the list;
    /// then the plain resolution.</summary>
    private void PodOwnSideNotEngaged(int spell, EclCharacter caster)
    {
        PodA7DC = 1;
        byte side = (Current ?? caster).Pools[0x1EF];
        for (int i = 0; i < Targets.Count; i++)
        {
            if (Targets[i] is not { } t)
                continue;
            if (t.Pools[0x1EF] != side || (InCombat && EnemiesBeside(t) > 0))
                Targets[i] = null;
        }
        Resolve(spell, 0, false, 0, 0, caster);
    }

    /// <summary>
    /// PoD tpov_00bb:58e3 (117, SotSB's tpov_0113:60ed) on the first target (no count test): DS:A7DC = 1; minutes by its
    /// hit points 0x1FC: 1–30 → 4d4, 31–60 → 2d4, 61–90 → 1d4, else 0; the effect add <c>tpov_00e2:2039</c> of the table's
    /// effect (+10) for those minutes, strength the casting level of 0x75 (cap 1), no removal call, the table's save byte
    /// (+8), not saved.
    /// </summary>
    private void Pod117(EclCharacter t, int spell)
    {
        PodA7DC = 1;
        byte hp = t.Pools[0x1FC];
        byte minutes = hp switch
        {
            >= 1 and <= 0x1E => Dice(4, 4),
            >= 0x1F and <= 0x3C => Dice(2, 4),
            >= 0x3D and <= 0x5A => Dice(1, 4),
            _ => 0,
        };
        if (Dqk && minutes == 0)
            return; // 0x58C29: nothing on one with more than 90 hit points
        var info = Table[0x75];
        byte level = PodLevelOf(Current, 0x75, true);
        Effects.AddEffectWithMessage(t, info.Effect, minutes, level, false, info.Save, false, EffectEvent.EffectGained, SpellText(spell));
    }

    /// <summary>
    /// PoD tpov_00bb:5a2d (120): DS:A7DC = 1; the budget = the casting level (cap 0) × 2 (a byte), spent 0. Targets in
    /// order until the budget is met exactly: a nil one skipped; one without bit 2 of 0x1A5, of size (0x131) above 1, or
    /// of the caster's side → the "unaffected" line; one whose highest level 0x138 would pass the budget is skipped;
    /// else it is paid for, and the effect add <c>tpov_00e2:2039</c> of 0x0B for the duration (drawn first), strength
    /// the casting level (cap 1) + the caster's side × 0x80, removal on, save byte 1, saved = a saving throw (type 4,
    /// −2); then its 0x0B handler when it carries one.
    /// </summary>
    private void Pod120(int spell)
    {
        PodA7DC = 1;
        var cur = Current;
        byte budget = (byte)(CasterLevel(spell) << 1);
        byte spent = 0;
        bool done = false;
        for (int k = 0; k < Targets.Count && !done; k++)
        {
            if (Targets[k] is not { } t)
                continue;
            if ((t.Pools[0x1A5] & 2) == 0 || t.Pools[0x131] > 1 || t.Pools[0x1EF] == (cur?.Pools[0x1EF] ?? 0))
            {
                Event?.Invoke(t, spell, EffectEvent.Unaffected);
                continue;
            }
            byte hd = t.Pools[0x138];
            if (spent + hd > budget)
                continue;
            spent += hd;
            done = spent == budget;
            ushort minutes = Duration(spell);
            byte level = (byte)(PodLevelOf(cur, spell, true) + ((sbyte)(cur?.Pools[0x1EF] ?? 0) << 7));
            bool saved = Effects.SavingThrow(t, 4, -2);
            Effects.AddEffectWithMessage(t, 0x0B, minutes, level, true, 1, saved, EffectEvent.EffectGained, SpellText(spell));
            if (EffectHandlers.FindEffect(t, 0x0B) is { } node)
                Effects.CallHandler(0x0B, t, node, false);
        }
    }

    /// <summary>
    /// PoD tpov_00bb:5bc7 (121, Otto's Irresistible Dance) on the first target (no count test): the touch
    /// (<see cref="PodTouch"/>: the recalculation <c>tpov_00ec:0ebf</c>, class 0x0B, the touch roll
    /// <c>tpov_00e2:11c2</c>(its AC 0x1F2, target, DS:9CEE)); a hit → effects 0x1B and 0x76, each for the duration of
    /// 0x79 (each drawn) with the casting level of 0x79 (cap 1), no save (the effect add <c>tpov_00e2:2039</c>).
    /// </summary>
    private void PodDance(EclCharacter t, int spell, EclCharacter caster)
    {
        if (!PodTouch(t, caster))
            return;
        byte level = PodLevelOf(Current, 0x79, true);
        Effects.AddEffectWithMessage(t, 0x1B, Duration(0x79), level, false, 0, false, EffectEvent.EffectGained, Dqk ? null : SpellText(spell));
        Effects.AddEffectWithMessage(t, 0x76, Duration(0x79), level, false, 0, false, EffectEvent.EffectGained, SpellText(spell));
    }

    /// <summary>
    /// PoD tpov_00bb:5c8b (123): DS:A7DC = 1. Two passes over the list, each from the first target while the target
    /// number is within the count and the total is at most 100 (a target's record is read without a nil test): a target
    /// whose maximum hit points 0xB2 are at most 100 and fit the total's 100 adds them. Between the passes 1d4 + 1 (× 10
    /// when the first total is below 51) is drawn and never used (the program's; kept for the random sequence). The
    /// second pass gives each fitting target effect 0x21 for the duration (drawn per target), strength 0, no save (the
    /// effect add <c>tpov_00e2:2039</c>).
    /// </summary>
    private void Pod123(int spell)
    {
        PodA7DC = 1;
        int Pass(bool add)
        {
            int total = 0;
            for (int k = 0; k < Targets.Count && total <= 100; k++)
            {
                if (Targets[k] is not { } t)
                    continue; // the program reads 0xB2 through the nil pointer (low memory): rule (b)
                byte max = t.Pools[0xB2];
                if (max > 100 || max + total > 100)
                    continue;
                total = (byte)(total + max);
                if (add)
                    Effects.AddEffectWithMessage(t, 0x21, Duration(spell), 0, false, 0, false, EffectEvent.EffectGained, SpellText(spell));
            }
            return total;
        }
        Pass(false);
        Dice(1, 4); // the unused minutes (1d4 + 1, × 10 below a total of 51)
        Pass(true);
    }

    /// <summary>
    /// PoD tpov_00bb:617e (125): DS:A7DC = 1; nothing with no target. A first target (not nil) with maximum hit points
    /// 0xB2 in 11..60: DS:A7D8 = 0xFF, class 9 on it, the damage still set → status 6 (<c>tpov_00e2:0000</c>); done.
    /// Otherwise each target (nil skipped) with maximum hit points at most 10 gets the same.
    /// </summary>
    private void Pod125()
    {
        PodA7DC = 1;
        if (Targets.Count == 0)
            return;
        void Slay(EclCharacter t)
        {
            F.PendingDamage = 0xFF;
            Effects.Trigger(9, t, F);
            if (F.PendingDamage != 0)
                Effects.PodInflictStatus(t, 6, EffectEvent.FallsDead, PodLine("tpov_00bb:6175")); // :61de / :6275
        }
        if (First is { } f && f.Pools[0xB2] is > 0x0A and <= 0x3C)
        {
            Slay(f);
            return;
        }
        for (int k = 0; k < Targets.Count; k++)
            if (Targets[k] is { } t && t.Pools[0xB2] <= 0x0A)
                Slay(t);
    }

    /// <summary>The catalogue key of a PoD spell routine's own <c>tpov_00e2:0000</c> text (its pieces by address,
    /// <see cref="PodText"/>; s188 lane T): the Client shows it instead of its own wording of the status event.</summary>
    private string PodLine(string address) => (Dqk ? DqkLine(address) : null) ?? new PodText(address).CatalogueKey;

    /// <summary>A PoD spell routine's own line <c>tpov_00ec:1b08</c>(creature, text, 10, pause) (s188 lane T): the
    /// catalogue key while the routine's event runs (<see cref="PodSay"/>); null otherwise.</summary>
    public string? PodLineText { get; private set; }

    /// <summary>The pause flag of <see cref="PodLineText"/>'s line.</summary>
    public bool PodLinePause { get; private set; }

    /// <summary>The routine's event with its own line (<see cref="PodLineText"/>, pieces by address).</summary>
    private void PodSay(EclCharacter c, int spell, EffectEvent e, string address, bool pause)
    {
        PodLineText = PodLine(address);
        PodLinePause = pause;
        try
        {
            Event?.Invoke(c, spell, e);
        }
        finally
        {
            PodLineText = null;
        }
    }
}
