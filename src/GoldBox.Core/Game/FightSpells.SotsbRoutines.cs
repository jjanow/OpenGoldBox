using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// SotSB's own spell routines and the unit helpers that differ from Curse's (docs/re/sotsb-spells.md sections 6–7), each
// confirmed by sotsb_cast_oracle.py's routine cases (SotsbSpellProgramTests.Routines_match_the_programs_DS_8A8E).
public sealed partial class FightSpells
{
    /// <summary>
    /// tpov_0113:1cc8(text, modifier), SotSB's hold loop (Curse's <c>tpov_00c2:1b24</c>): from the last target to the
    /// first (nil slots skipped), a further target gets the cast's flight (display); for ids 0x4F and 0x51 the last
    /// target counts as saved with the save byte 1 (Curse's lost-last-target bug, fixed the same way: only when the pick
    /// went over the budget, <see cref="CotabPickOverBudget"/>), any other a saving throw of type +9 with the modifier
    /// and the save byte +8. Hold Person (0x17, 0x31) on race +0x6B 0 or 7 counts as saved (Curse: type / size). A saved
    /// target gets nothing (Curse adds with the saved flag); else the table's effect for the duration (drawn first) at
    /// the casting level, removal on only for 0x51.
    /// </summary>
    private void SotsbHoldTargets(int spell, sbyte mod)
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
                F.Sound.Cue(Sound.SoundCue.Cast);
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
            if (t[0x6B] is 0 or 7 && spell is 0x17 or 0x31)
                saved = true;
            if (saved)
                continue;
            ushort minutes = Duration(spell);
            Effects.AddEffectWithMessage(t, info.Effect, minutes, CasterLevel(spell), spell == 0x51, saveByte, false,
                EffectEvent.EffectGained, SpellText(spell));
        }
    }

    /// <summary>The area memory the touch roll reads its side modifier from outside a fight ($7F70 / $7F71, [DS:67CA] +
    /// 0x6E0 / + 0x6E2); in a fight the fight's own memory.</summary>
    public EclMemory? SotsbMemory { get; set; }

    /// <summary>
    /// The resolution <c>tpov_0113:1046</c>'s touch branch (a spell whose range byte is 255, DS:87D8): the target's stat
    /// recalculation <c>tpov_0151:2141</c> (<see cref="EffectHandlers.Recalculate"/>), its class 0x0B effects, then
    /// SotSB's attack roll <c>tpov_0145:103a</c>(target AC +0x1AB, target, DS:7D38): every Invisibility (0x19) leaves
    /// the caster (<c>tpov_0145:13b1</c>); DS:87DF = 1d20, 1 or less a miss, 20 → 100; the caster's class 10 and the
    /// target's class 0x10 effects (which may change the roll); the side modifier [DS:67CA] + 0x6E2 for a caster of side
    /// (+0x1A8) 0, else + 0x6E0 (signed byte; $7F71 / $7F70); the roll shown (<c>tpov_019a:0939</c>, display); a hit when
    /// the roll is not negative and the AC is at most roll + the caster's +0x1AA + modifier. The same roll as
    /// <see cref="Fight.AttackRollCotab"/>.
    /// </summary>
    private bool SotsbTouch(EclCharacter t, EclCharacter caster)
    {
        var c = Current ?? caster;
        if (Effects.Recalculate is { } recalc)
            recalc(t);
        else
            Diag("(b) a host without that part (play wires it): the touch roll's recalculation tpov_0151:2141 not wired; the recalculation skipped, the roll goes on");
        Effects.Trigger(FightRules.TriggerDefenderAc, t, F);
        FightRules.RemoveInvisibility(c, Effects);
        var st = F;
        st.AttackRoll = (sbyte)Dice(1, 20);
        if (st.AttackRoll <= 1)
            return false;
        if (st.AttackRoll == 20)
            st.AttackRoll = 100;
        Effects.Trigger(FightRules.TriggerAttackRollAttacker, c, st);
        Effects.Trigger(FightRules.TriggerAttackRollDefender, t, st);
        var mem = _fight?.Memory ?? SotsbMemory;
        // the attacker's side's byte; a party-side attacker also the LEVEL's term (Shell.Rules1992.DifficultyToHit)
        int mod = Shell.Rules1992.DifficultyToHit.Modifier(c[FightRules.Hostile] == 0,
            (byte)(mem?.Cell(Fight.CotabPartyThac0Cell) ?? 0), (byte)(mem?.Cell(Fight.CotabMonsterThac0Cell) ?? 0), st.Difficulty);
        return st.AttackRoll >= 0 && st.AttackRoll + c[FightRules.Thac0] + mod >= t[FightRules.Ac];
    }

    /// <summary>SotSB's own routines Core runs (tpov_0113 offsets; <see cref="SotsbOwnRoutine"/>).</summary>
    private static readonly HashSet<ushort> SotsbOwn = [0x323B, 0x304E, 0x376B, 0x42DF, 0x4669, 0x26D9, 0x2E2C, 0x402F,
        0x41C8, 0x5815, 0x5AD5, 0x5D90, 0x2475, 0x38E8, 0x4805, 0x486A];

    /// <summary>SotSB's own routine at <paramref name="r"/>; false when it is not one of <see cref="SotsbOwn"/>. The
    /// target is DS:8C67 (the list's first). The messages (<c>tpov_0151:173f</c> / <c>:270f</c>, read s173) are raised as
    /// <see cref="EffectEvent.Other"/> with their text (<see cref="SotsbMessage"/>).</summary>
    private bool SotsbOwnRoutine(ushort r, int spell, EclCharacter caster)
    {
        if (!SotsbOwn.Contains(r))
            return false;
        var t = First;
        switch (r)
        {
            case 0x323B: // 39 Cure Disease
                SotsbCureDisease();
                break;
            case 0x304E: // 36 Heal, 90 Barkskin (the same routine)
                if (t is not null)
                    SotsbHeal(t, spell);
                break;
            case 0x376B: // 43, 89 Remove Curse
                if (t is not null)
                    SotsbRemoveCurse(t, spell);
                break;
            case 0x42DF: // 67 Neutralize Poison
                if (t is not null)
                    SotsbNeutralizePoison(t, spell);
                break;
            case 0x4669: // 75 Raise Dead
                if (t is not null)
                    SotsbRaiseDead(t, spell);
                break;
            case 0x26D9: // 26
                if (t is not null)
                    SotsbSlowPoison(t, spell, caster);
                break;
            case 0x2E2C: // 35 Strength
                if (t is not null)
                    SotsbStrength(t, spell);
                break;
            case 0x402F: // 59
                if (t is not null)
                    SotsbStrength21(t, spell);
                break;
            case 0x41C8: // 63
                SotsbAge(Current ?? caster, spell);
                break;
            case 0x5815: // 98
                if (Targets.Count != 0)
                {
                    byte d = Dice(1, 8);
                    if (t is not null && Effects.RestoreHitPoints(t, d, false))
                        Event?.Invoke(t, spell, EffectEvent.Healed); // tpov_0151:2a75
                }
                break;
            case 0x5D90: // 115 Delayed Blast Fireball
                SotsbDelayedBlast(caster);
                break;
            case 0x5AD5: // 113
                if (t is not null)
                    SotsbRaiseStone(t, spell, caster);
                break;
            case 0x2475: // 20: DS:87D5 = 0x0C; casting level + 1d8 (tpov_0145:1211(8, 1)), element 0x0C, the resolution
                         // (a touch spell: its roll in the resolution)
            {
                F.DamageFlags = 0x0C;
                byte lvl = CasterLevel(spell);
                Resolve(spell, 0, false, (byte)(lvl + SotsbDamageDice(1, 8)), 0x0C, caster);
                break;
            }
            case 0x38E8: // 47, 64 Fireball
                SotsbFireball(spell, caster);
                break;
            case 0x4805: // 79: the hold loop tpov_0113:1cc8 with modifier 0 (text DS:1B4D + DS:2CB1)
                SotsbHoldTargets(spell, 0);
                break;
            case 0x486A: // 81: the hold loop (modifier 0, text DS:1B4D + DS:23C9), then each target's first 0x0B record
                         // runs its handler (tpov_0151:28c8, tpov_0145:0423(0, record, target, 0x0B))
                SotsbHoldTargets(spell, 0);
                foreach (var tg in Targets.ToList())
                    if (tg is not null && EffectHandlers.FindEffect(tg, 0x0B) is { } rec)
                        Effects.CallHandler(0x0B, tg, rec, false);
                break;
        }
        return true;
    }

    /// <summary>
    /// <c>tpov_0113:38e8</c> (47, 64 Fireball): Curse's <c>tpov_00c2:3782</c> (its dice cell DS:87D9 set by
    /// <c>tpov_0145:1211</c>): DS:87DD = 1; dice = 1d3 × 2 + 1 for 0x40, else the casting level; when $4BE6
    /// ([DS:67C6] + 0x1CC) is 0 the targets become the area search <c>tpov_0186:08d1</c> radius 2 around the aim; the
    /// redraw; (dice)d6 (<c>tpov_0145:1211</c>), element 9, the resolution.
    /// </summary>
    private void SotsbFireball(int spell, EclCharacter caster)
    {
        Effects.Cells.MultiTarget = 1;
        byte dice = spell == 0x40 ? (byte)(Dice(1, 3) * 2 + 1) : CasterLevel(spell);
        if (_fight is { } f && f.Memory.Read(CotabFireballRangeCell) == 0)
        {
            Targets.Clear();
            Targets.AddRange(Around(f, Aim, 2));
        }
        byte d = SotsbDamageDice(dice, 6);
        Resolve(spell, 0, false, d, 9, caster);
    }

    /// <summary><c>tpov_0145:16c0</c>(which, c): SotSB's ability recalculation.</summary>
    private void SotsbAbility(int which, EclCharacter c) =>
        SotsbAbilities.Recalculate(which, c, Effects.SotsbClassLevels, Effects);

    /// <summary><c>tpov_0145:1457</c>(id, c): the first record of the id leaves (<c>tpov_0145:00a6</c>); true when there
    /// was one.</summary>
    private bool SotsbRemoveFirst(EclCharacter c, byte id)
    {
        if (EffectHandlers.FindEffect(c, id) is not { } node)
            return false;
        Effects.RemoveEffect(c, id, node);
        return true;
    }

    /// <summary>
    /// <c>tpov_0113:2fbd</c> (39 Cure Disease, and the first step of Heal): under the effect lock DS:87DC, the first
    /// target loses its first record of each of DS:1B3E..1B41 = 0x1F, 0x22, 0x2B, 0x2C (all four tried); any gone →
    /// its Strength recalculated (<c>tpov_0145:16c0(0)</c>). True when any went. (Curse's <c>:30dc</c> removes 0x22,
    /// 0x2B with 0x2C / 0x1F, and no recalculation.)
    /// </summary>
    private bool SotsbCureDisease()
    {
        if (First is not { } t)
            return false;
        Effects.Cells.Lock = 1;
        bool any = false;
        foreach (byte id in (byte[])[0x1F, 0x22, 0x2B, 0x2C])
            any |= SotsbRemoveFirst(t, id);
        if (any)
            SotsbAbility(0, t);
        Effects.Cells.Lock = 0;
        return any;
    }

    /// <summary>
    /// <c>tpov_0113:304e</c> (36 Heal; 90 Barkskin shares it): Cure Disease (<c>:2fbd</c>), then the first 0x21
    /// (blindness) leaves, then the first 0x44 leaves with Intelligence and Wisdom recalculated (<c>16c0(1)</c>,
    /// <c>(2)</c>); then d = 1d4: when max HP (+0x70) &lt; HP (+0x1B5) + d, d = 0, else max − HP − d (a byte), and the
    /// heal <c>tpov_0145:21bf</c>(0, d) (so Heal leaves the target 1d4 short of its maximum).
    /// </summary>
    private void SotsbHeal(EclCharacter t, int spell)
    {
        if (SotsbCureDisease())
            SotsbSay(t, spell, SotsbEffectTexts.Cured36);
        if (SotsbRemoveFirst(t, 0x21))
            SotsbSay(t, spell, SotsbEffectTexts.NoLongerBlind36);
        if (SotsbRemoveFirst(t, 0x44))
        {
            SotsbSay(t, spell, SotsbEffectTexts.RegainsIntellect36);
            SotsbAbility(1, t);
            SotsbAbility(2, t);
        }
        byte d = Dice(1, 4);
        int max = t[CreatureField.HpMax], hp = t[CreatureField.Hp];
        d = max < hp + d ? (byte)0 : (byte)(max - hp - d);
        if (Effects.RestoreHitPoints(t, d, false))
            SotsbSay(t, spell, SotsbEffectTexts.Healed36); // tpov_0151:173f(0, 10, DS:1B4D + DS:1C4D), not the Healed event's words
    }

    /// <summary>
    /// <c>tpov_0113:376b</c> (43, 89 Remove Curse) on the first target: its first 0x24 (Bestow Curse) leaves and the
    /// message shows; else its items are walked until the first with the cursed byte +0x36 ≠ 0: it is unreadied
    /// (+0x34 := 0) and, with a kind +0x3E above 0x7F, DS:8DB8 = 1 and its item routine runs for the removal
    /// (<c>tpov_0145:0423</c>, the item-effect routine <see cref="SotsbItemCalls.ItemEffect"/>), then the six
    /// abilities are recalculated (<c>16c0(0..5)</c>); found → the message. The cursed byte stays (the curse ends
    /// with the item unreadied).
    /// </summary>
    private void SotsbRemoveCurse(EclCharacter t, int spell)
    {
        if (SotsbRemoveFirst(t, 0x24))
        {
            SotsbSay(t, spell, SotsbEffectTexts.Uncursed43);
            return;
        }
        foreach (var it in t.Items)
        {
            if (it.Length <= 0x3E || it[0x36] == 0)
                continue;
            it[0x34] = 0;
            if (it[0x3E] > 0x7F)
            {
                new SotsbItemCalls(Effects).ItemEffect(t, it, true);
                for (int k = 0; k <= 5; k++)
                    SotsbAbility(k, t);
            }
            SotsbSay(t, spell, SotsbEffectTexts.ItemUncursed43);
            return;
        }
    }

    /// <summary>
    /// <c>tpov_0113:42df</c> (67 Neutralize Poison) on the first target: status 1 → DS:8C67 := nil, nothing else. A
    /// target with 0x37 (poisoned): HP 0 → 1; the first 0x37, 0x16 and 0x0F leave (<c>tpov_0145:00a6</c>(nil, id)),
    /// the message, in play +0x1A7 := 1 and status +0x1A6 := 0. Without 0x37: the "not poisoned" message.
    /// </summary>
    private void SotsbNeutralizePoison(EclCharacter t, int spell)
    {
        if (t[CreatureField.Status] == 1)
        {
            Targets[0] = null;
            return;
        }
        if (EffectHandlers.FindEffect(t, 0x37) is null)
        {
            SotsbSay(t, spell, SotsbEffectTexts.Unaffected67); // tpov_0113:43b1: tpov_0151:173f(1, 10, DS:1B4D + CS:42D4)
            return;
        }
        if (t[CreatureField.Hp] == 0)
            t[CreatureField.Hp] = 1;
        Effects.RemoveEffect(t, 0x37);
        Effects.RemoveEffect(t, 0x16);
        Effects.RemoveEffect(t, 0x0F);
        SotsbSay(t, spell, SotsbEffectTexts.Unpoisoned67);
        t[CreatureField.InPlay] = 1;
        t[CreatureField.Status] = 0;
    }

    /// <summary>
    /// <c>tpov_0113:4669</c> (75 Raise Dead) on the first target: status 6 or 1, a permanent Constitution (+0x18) ≠ 0
    /// and race +0x6B ≠ 1 → the first 0x37 leaves, status 0, in play 1, permanent Constitution − 1 and recalculated
    /// (<c>16c0(4)</c>), HP 1, the message. Otherwise nothing.
    /// </summary>
    private void SotsbRaiseDead(EclCharacter t, int spell)
    {
        if (t[CreatureField.Status] is not (6 or 1) || t[0x18] == 0 || t[CreatureField.Race] == 1)
            return;
        Effects.RemoveEffect(t, 0x37);
        t[CreatureField.Status] = 0;
        t[CreatureField.InPlay] = 1;
        t[0x18] = (byte)(t[0x18] - 1);
        SotsbAbility(4, t);
        t[CreatureField.Hp] = 1;
        SotsbSay(t, spell, SotsbEffectTexts.Raised75);
    }

    /// <summary>
    /// <c>tpov_0113:26d9</c> (26) on the first target: only with an effect 0x37 (<c>tpov_0151:28c8</c>): HP (+0x1B5) 0
    /// → 1, status +0x1A6 := 0, in play +0x1A7 := 1, the resolution with strength 255 and removal on, then effect 0x0F
    /// for 10 minutes, param 255, removal on (<c>tpov_0145:1235</c>). PoR's 0x28873 also skips an animated target and
    /// calls handler 0x4E; SotSB does neither.
    /// </summary>
    private void SotsbSlowPoison(EclCharacter t, int spell, EclCharacter caster)
    {
        if (EffectHandlers.FindEffect(t, 0x37) is null)
            return;
        if (t[0x1B5] == 0)
            t[0x1B5] = 1;
        t[0x1A6] = 0;
        t[0x1A7] = 1;
        Resolve(spell, 0xFF, true, 0, 0, caster);
        EffectHandlers.AddEffect(t, 0x0F, 10, 0xFF, true);
    }

    /// <summary><c>tpov_0145:1514</c>(var code, exceptional, Strength, c): raised when the permanent Strength (+0x10)
    /// is below <paramref name="str"/>, or <paramref name="str"/> is 18 and the permanent exceptional (+0x1D) below
    /// <paramref name="exc"/>; then the code (<c>tpov_0145:149a</c> = <see cref="EffectHandlers.StrengthCode"/>).</summary>
    private static bool SotsbRaises(EclCharacter t, byte str, byte exc) =>
        t[0x10] < str || (str == 0x12 && t[0x1D] < exc);

    /// <summary>
    /// <c>tpov_0113:2e2c</c> (35 Strength) on the first target, levels signed, "has" = the level (+0x111 + k) above 0
    /// or the old one (+0x118 + k) above the level at the change (+0xEF): a magic-user (k 5) gains 1d4, then a cleric
    /// (0) or thief (6) 1d6, then a fighter (2) 1d8, each roll replacing the last. None of these: the program adds an
    /// unset byte (stack residue); <b>original bug, fixed</b> as Curse's (s108): 1d8 as a fighter
    /// (docs/re/original-bugs.md "SotSB: Strength on a creature with no class"). The new Strength = current
    /// Strength (+0x11) + gain (a byte); above 18 a fighter or ranger (k 4; no paladin, Curse has one) gets 18 /
    /// (current exceptional +0x1C + (Str − 18) × 10, at most 100), anyone else 18 / 0. Raised
    /// (<see cref="SotsbRaises"/>): effect 0x26 for the duration with param gain + 100, removal on, then Strength
    /// recalculated (<c>tpov_0145:16c0(0)</c>).
    /// </summary>
    private void SotsbStrength(EclCharacter t, int spell)
    {
        sbyte at = (sbyte)t[0xEF];
        bool Has(int k) => (sbyte)t[0x111 + k] > 0 || at < (sbyte)t[0x118 + k];
        byte gain = 0;
        bool rolled = false;
        if (Has(5))
        {
            gain = Dice(1, 4);
            rolled = true;
        }
        if (Has(0) || Has(6))
        {
            gain = Dice(1, 6);
            rolled = true;
        }
        if (Has(2))
        {
            gain = Dice(1, 8);
            rolled = true;
        }
        if (!rolled)
            gain = Dice(1, 8); // original bug, fixed: the program's gain is an unset byte; as a fighter
        byte str = (byte)(t[0x11] + gain);
        byte exc = 0;
        if (str > 0x12)
        {
            if (!Has(2) && !Has(4))
                str = 0x12;
            else
            {
                exc = (byte)(t[0x1C] + (str - 0x12) * 10);
                if (exc > 100)
                    exc = 100;
                str = 0x12;
            }
        }
        if (!SotsbRaises(t, str, exc))
            return;
        EffectHandlers.AddEffect(t, 0x26, Duration(spell), (byte)(gain + 100), true);
        SotsbAbility(0, t);
    }

    /// <summary>
    /// <c>tpov_0113:402f</c> (59) on the first target: raised to Strength 21 (<see cref="SotsbRaises"/>, the code 121)
    /// → the message; then, raised or not, effect <b>0x71</b> (Curse's twin <c>tpov_00c2:3fb7</c>: 0x92) for 1d4 × 10
    /// + 40 minutes with the code, removal on, and Strength recalculated (<c>16c0(0)</c>). Not raised (permanent
    /// Strength 21 or more), the code is an unset byte (rule (b) stack residue); Core gives 121.
    /// </summary>
    private void SotsbStrength21(EclCharacter t, int spell)
    {
        byte code = EffectHandlers.StrengthCode(0x15, 0);
        if (SotsbRaises(t, 0x15, 0))
            Event?.Invoke(t, spell, EffectEvent.SpellStrengthened);
        else
            Diag("(b) stack residue: spell 59 on Strength 21 or more: the program's effect code is an unset byte; 121 taken");
        ushort minutes = (ushort)(Dice(1, 4) * 10 + 0x28);
        EffectHandlers.AddEffect(t, 0x71, minutes, code, true);
        SotsbAbility(0, t);
    }

    /// <summary>
    /// <c>tpov_0113:41c8</c> (63) on the caster (DS:7D38, not the target): the word +0x6E (age) loses 1d4 + 1; below 18
    /// (unsigned, so an age under the loss wraps and stays) it becomes 18 with the line CS:41A4, else the line CS:41B8
    /// (read s173; <see cref="SotsbMessage"/>).
    /// </summary>
    private void SotsbAge(EclCharacter c, int spell)
    {
        ushort age = (ushort)(c.Word(0x6E) - (Dice(1, 4) + 1));
        bool floor = age < 0x12;
        if (floor)
            age = 0x12;
        c.SetWord(0x6E, age);
        SotsbSay(c, spell, floor ? SotsbEffectTexts.Now18_63 : SotsbEffectTexts.Younger63);
    }

    /// <summary>
    /// <c>tpov_0113:5ad5</c> (113) on the first target. Status +0x1A6 = 7: status 0, in play +0x1A7 := 1, HP +0x1B5 := 1,
    /// the message; in a fight (DS:67E7 = 5) its body entry (DS:868E + 7·k, k from 1, count DS:86CD) puts its terrain
    /// back on its square and leaves the list (the later entries move down), and the creature goes back on the map at
    /// its square (<c>tpov_018b:10fa</c>, moving; then drawn). Another status: in the mode DS:67E7 = 2 a yes/no
    /// (<c>:673d</c>) whose 'y' shows "Unaffected" (display only). Then the resolution with nothing extra.
    /// A creature with status 7 and no body entry in a fight: the program's search runs past the list (rule (b)
    /// degenerate); Core leaves the map alone.
    /// </summary>
    private void SotsbRaiseStone(EclCharacter t, int spell, EclCharacter caster)
    {
        if (t[0x1A6] == 7)
        {
            t[0x1A6] = 0;
            t[0x1A7] = 1;
            t[0x1B5] = 1;
            SotsbSay(t, spell, SotsbEffectTexts.NoLongerStatue113);
            if (InCombat && _fight?.Geometry is CombatMap map)
            {
                int i = map.Bodies.FindIndex(b => b is not null && ReferenceEquals(b.Creature, t));
                if (i < 0)
                    Diag("(b) degenerate: spell 113: no body entry for the creature (the program reads past the list); nothing done");
                else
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
}
