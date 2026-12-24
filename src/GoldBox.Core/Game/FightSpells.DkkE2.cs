using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Lane s231-E2: Death Knights of Krynn v1.10's spell unit tpov_00a3 (docs/re/dkk-routine-ledger.md, lane E2). Its
// routine table DS:C150 + 4·id is filled by tpov_00a3:5622, ids 0..114. Where a routine is CoK's or Curse's by rule the port
// of that game runs on the Death Knights record (read by field); the others are here. The DS cells: BE6D damage flags,
// BE70 the spell, BE76 multi-target, C31C / C31D the target list, C441 / C442 the aim, C443 the cloud list.
public sealed partial class FightSpells
{
    /// <summary>The last id of DS:C150 (<c>tpov_00a3:5622</c>).</summary>
    public const int DkkLastSpell = 114;

    /// <summary>DS:C150 + 4·id by id: the routine's offset in <c>tpov_00a3</c>.</summary>
    public static readonly IReadOnlyDictionary<int, ushort> DkkRoutines = new Dictionary<int, ushort>
    {
        [0] = 0x1182, [1] = 0x1D77, [2] = 0x1DAA, [3] = 0x1DE3, [4] = 0x1E4D, [5] = 0x1F34, [6] = 0x1F52, [7] = 0x1F70,
        [8] = 0x1FF1, [9] = 0x2010, [10] = 0x2044, [11] = 0x1F34, [12] = 0x2100, [13] = 0x2208, [14] = 0x2292, [15] = 0x22CF,
        [16] = 0x1F52, [17] = 0x2326, [18] = 0x1F34, [19] = 0x258B, [20] = 0x25AA, [21] = 0x25F1, [22] = 0x1F34, [23] = 0x271C,
        [24] = 0x2763, [25] = 0x2781, [26] = 0x279F, [27] = 0x2839, [28] = 0x283F, [29] = 0x1F34, [30] = 0x2882, [31] = 0x28A1,
        [32] = 0x28CE, [33] = 0x2916, [34] = 0x2934, [35] = 0x2BC9, [36] = 0x2D1B, [37] = 0x2D20, [38] = 0x2D4E, [39] = 0x2D7D,
        [40] = 0x2D8E, [41] = 0x2E5C, [42] = 0x30E2, [43] = 0x311B, [44] = 0x3204, [45] = 0x3222, [46] = 0x2E5C, [47] = 0x3241,
        [48] = 0x347B, [49] = 0x271C, [50] = 0x2882, [51] = 0x37F8, [52] = 0x1F52, [53] = 0x3848, [54] = 0x1F52, [55] = 0x396E,
        [56] = 0x398D, [57] = 0x3AA1, [58] = 0x3AD3, [59] = 0x3B3E, [60] = 0x3BB9, [61] = 0x3C1B, [62] = 0x3C39, [63] = 0x3C77,
        [64] = 0x3241, [65] = 0x3C96, [66] = 0x3CD1, [67] = 0x3E59, [68] = 0x3F3B, [69] = 0x1F52, [70] = 0x3FAF, [71] = 0x4037,
        [72] = 0x40A6, [73] = 0x4109, [74] = 0x4160, [75] = 0x4196, [76] = 0x4248, [77] = 0x1F34, [78] = 0x42F1, [79] = 0x4391,
        [80] = 0x43A2, [81] = 0x43C0, [82] = 0x4439, [83] = 0x44E6, [84] = 0x4566, [85] = 0x468F, [86] = 0x47FA, [87] = 0x48EF,
        [88] = 0x4925, [89] = 0x311B, [90] = 0x4943, [91] = 0x2934, [92] = 0x4962, [93] = 0x4A04, [94] = 0x271C, [95] = 0x4AAA,
        [96] = 0x4AD7, [97] = 0x4B50, [98] = 0x4B7D, [99] = 0x4B9B, [100] = 0x3204, [101] = 0x1F52, [102] = 0x2781, [103] = 0x1F34,
        [104] = 0x311B, [105] = 0x1D77, [106] = 0x2044, [107] = 0x2010, [108] = 0x3241, [109] = 0x2882, [110] = 0x4BD9,
        [111] = 0x4C8A, [112] = 0x1F52, [113] = 0x4DD8, [114] = 0x4E81,
    };

    /// <summary>Invisibility to Animals, a druid spell every ranger of level 8 knows (<c>tpov_00e5:0000</c>). Its table row still has Curse's
    /// effect 0x45, but that id is the paralysing touch here (<c>tpov_0068:1857</c>, classes 2 and 3) and no effect of Death Knights hides
    /// from animals: <see cref="Resolve"/> shows the line and adds nothing (original-bugs.md; <see cref="CotabAsProgram"/> adds it).</summary>
    public const int DkkInvisibilityToAnimals = 80;

    /// <summary>Feeblemind: its table row still names Curse's effect 0x44, here a draining touch; play gives 0x3D
    /// (<see cref="EffectHandlers.DkkFeeblemindAsProgram"/>).</summary>
    public const int DkkFeeblemind = 93;

    /// <summary>A byte of the program's data segment by its DS offset, for Restoration's tables: the experience rows DS:7638, the
    /// start value DS:7A6C, the hit-dice levels DS:72A4 and the race limits DS:82D4. The kit sets it
    /// (<see cref="FightKit"/>) and so does the camp; null: spell 17 is not offered.</summary>
    public Func<int, byte>? DkkProgramByte { get; set; }

    /// <summary>Whether <paramref name="spell"/>'s routine runs here: every id of the table, Restoration only with its tables.</summary>
    public bool DkkModelled(int spell) => spell is >= 1 and <= DkkLastSpell && (spell != 17 || DkkProgramByte is not null);

    /// <summary>
    /// <c>tpov_00cf:2c33</c>(spell) on the current character (DS:A2C2), levels signed, no second class (Death Knights keeps
    /// none): cleric 0, magic-user 0, knight below 9 and ranger below 8 → 6. Else by casting class: 0 and 2 the larger of cleric
    /// and knight (CoK's knight − 8 is gone); 1 ranger − 7, 0 below 8; 3 the larger of magic-user, moved by the robe's moon as
    /// CoK's, and ranger (CoK's − 8 is gone); 4 → 12. Then Fireball (0x2F) from a creature with effect 0x4E → 15, and with an
    /// item in use any class but 4 → 6.
    /// </summary>
    public static byte DkkCasterLevel(EclCharacter? cur, int spell, byte castClass, bool usingItem, EclMemory? memory)
    {
        sbyte lvl = 0;
        if (cur is not null)
        {
            sbyte cleric = L(cur, 0), ranger = L(cur, 4), mage = L(cur, 5), knight = L(cur, 7);
            if (cleric == 0 && mage == 0 && knight < 9 && ranger < 8)
                lvl = 6;
            else
                switch (castClass)
                {
                    case 0 or 2:
                        lvl = Math.Max(cleric, knight);
                        break;
                    case 1:
                        lvl = ranger < 8 ? (sbyte)0 : (sbyte)(ranger - 7);
                        break;
                    case 3:
                        sbyte x = mage;
                        byte robe = cur[CreatureField.Robe];
                        if (memory is not null && mage > 0 && robe != 0) // no memory (a bare test): no moon
                        {
                            ushort phase = CokMoons.Phase(memory, robe);
                            if (phase == 0)
                                x--;
                            else if (phase == 2 && mage > 5)
                                x++;
                        }
                        lvl = Math.Max(x, ranger);
                        break;
                    case 4:
                        lvl = 12;
                        break;
                }
            if (spell == 0x2F && EffectHandlers.FindEffect(cur, 0x4E) is not null)
                lvl = 15;
        }
        if (usingItem && castClass != 4)
            lvl = 6;
        return (byte)lvl;
    }

    /// <summary><c>tpov_00a3:0ef5</c>: Slow Poison 0x1A 0xEC4; 0x39 and 0x3D 5d4; 0x3B 1d4 × 10 + 40; else fixed + variable ×
    /// casting level. CoK's cases 0x28, 0x3F and 0x43 are gone (those ids are other spells).</summary>
    private ushort DkkDuration(int spell) => spell switch
    {
        0x1A => 0xEC4,
        0x39 or 0x3D => Dice(5, 4),
        0x3B => (ushort)(Dice(1, 4) * 10 + 0x28),
        _ => (ushort)(Table[spell].DurFixed + Table[spell].DurVar * CasterLevel(spell)),
    };

    /// <summary>The line a routine passes with its effect (a string of the data segment, <see cref="DkkSpellTexts"/>).</summary>
    public static string? DkkSpellText(int spell) => spell switch
    {
        1 or 105 => DkkSpellTexts.Blessed,
        2 => DkkSpellTexts.Barkskin,
        4 or 10 or 81 or 106 or 111 => EffectTexts.Charmed,
        5 or 11 or 18 or 22 or 26 or 29 or 73 or 77 or 103 => EffectTexts.Affected,
        6 or 16 or 52 or 54 or 63 or 69 or 85 or 88 or 90 or 101 or 112 => EffectTexts.Protected,
        8 => EffectTexts.ColdResistant,
        14 => EffectTexts.Friendly,
        19 => EffectTexts.Shielded,
        21 => EffectTexts.Asleep,
        23 or 49 or 94 => EffectTexts.Held,
        24 => EffectTexts.FireResistant,
        25 or 102 => EffectTexts.Silenced,
        30 or 50 or 80 or 109 => EffectTexts.Invisible,
        32 => EffectTexts.Duplicated,
        33 => EffectTexts.Weakened,
        38 or 114 => EffectTexts.Blind,
        42 => EffectTexts.Praying,
        44 or 100 => EffectTexts.Cursed,
        45 => EffectTexts.Blinking,
        48 or 57 => EffectTexts.Hasted,
        55 => EffectTexts.Slowed,
        61 => EffectTexts.Paralyzed,
        78 => EffectTexts.CotabEntangled,
        79 => EffectTexts.CotabHighlighted,
        82 => EffectTexts.CotabConfused,
        84 => EffectTexts.CotabRunsAway,
        86 => EffectTexts.CotabClumsy,
        98 => DkkSpellTexts.CoveredInFlame,
        110 => CokEffectTexts.Stunned,
        113 => DkkSpellTexts.Dances,
        _ => null,
    };

    /// <summary>The routine of <paramref name="spell"/> (<c>lcall [DS:C150 + 4·id]</c> in <c>tpov_00a3:1298</c>).</summary>
    private void DkkRoutine(int spell, EclCharacter caster)
    {
        if (!DkkRoutines.TryGetValue(spell, out ushort r))
        {
            Diag($"Death Knights spell {spell}: outside the routine table DS:C150 (ids 0..{DkkLastSpell}); nothing done");
            return;
        }
        switch (r)
        {
            case 0x1182: // the camp pick, as a routine
                CampCast.PickFor(this, spell, caster, Effects.List(), Effects.CampHooks?.PickMember);
                return;
            case 0x1D77: // Bless
                DkkOneSide(caster);
                return;
            case 0x1DAA or 0x1F34 or 0x1F52 or 0x1FF1 or 0x258B or 0x2763 or 0x2781 or 0x2882 or 0x28A1 or 0x2916 or 0x2D4E
                or 0x3204 or 0x3222 or 0x3C1B or 0x3C77 or 0x43A2 or 0x4925 or 0x4943 or 0x4AAA or 0x4B50 or 0x4B7D:
                Resolve(spell, 0, false, 0, 0, caster); // the resolution :0f88 with the routine's own line
                return;
            case 0x1DE3:
                CokCureLight(spell, caster);
                return;
            case 0x1E4D:
                DkkCharmMammal(spell, caster);
                return;
            case 0x1F70:
                DkkResurrection(spell);
                return;
            case 0x2010: // Burning Hands: the casting level, element 9
                Resolve(spell, 0, false, CasterLevel(spell), 9, caster);
                return;
            case 0x2044:
                DkkCharmPerson(spell, caster);
                return;
            case 0x2100:
                DkkEnlarge(spell);
                return;
            case 0x2208:
                CotabReduce(spell);
                return;
            case 0x2292:
                CotabFriends(spell, caster);
                return;
            case 0x22CF:
                CotabMagicMissile(spell, caster);
                return;
            case 0x2326:
                DkkRestoration(spell);
                return;
            case 0x25AA: // Shocking Grasp: the casting level + 1d8, element 0x0C
            {
                byte level = CasterLevel(spell);
                F.DamageDice = 1;
                Resolve(spell, 0, false, (byte)(level + Dice(1, 8)), 0x0C, caster);
                return;
            }
            case 0x25F1:
                Sleep(spell, caster);
                return;
            case 0x271C:
                CotabHoldPerson(spell);
                return;
            case 0x279F:
                CokSlowPoison(spell, caster);
                return;
            case 0x2839 or 0x2D1B or 0x2D7D: // 27, 36 and 39 (whose helper :2d6c only answers 0): empty in the program
                Diag($"Death Knights spell {spell} (tpov_00a3:{r:x4}): an empty routine in the program; the spell does nothing more");
                return;
            case 0x283F: // Spiritual Hammer: the resolution with removal on, then handler 0x17
                Resolve(spell, 0, true, 0, 0, caster);
                if (First is { } hammer)
                    Effects.CallHandler(0x17, hammer, null, false);
                return;
            case 0x28CE:
                CotabMirrorImage(spell, caster);
                return;
            case 0x2934:
                DkkCloud(spell, Current ?? caster);
                return;
            case 0x2BC9:
                DkkStrength(spell);
                return;
            case 0x2D20: // Cure Blindness
                if (First is { } blind && RemoveWithMessage(blind, 0x21))
                    Event?.Invoke(blind, spell, EffectEvent.SpellBlindnessCured);
                return;
            case 0x2D8E:
                DkkHarm();
                return;
            case 0x2E5C:
                DkkDispelMagic(spell);
                return;
            case 0x30E2: // Prayer: the casting level + the current character's hostile byte × 16
                Resolve(spell, (byte)(CasterLevel(spell) + ((sbyte)(Current?[FightRules.Hostile] ?? 0) << 4)), false, 0, 0, caster);
                return;
            case 0x311B: // Remove Curse, the effect 0x2B
                CokRemoveCurse(spell);
                return;
            case 0x3241: // Fireball 47, the item's 64, Delayed Blast Fireball 108
                CotabFireball(spell, caster);
                return;
            case 0x347B: // Haste: the caster's side; a Slow is cancelled instead
                OneSideRate(spell, 0x2A, caster[FightRules.Hostile], caster);
                return;
            case 0x396E: // Slow: the other side; a Haste is cancelled instead
                OneSideRate(spell, 0x27, caster[FightRules.Hostile] == 0 ? (byte)1 : (byte)0, caster);
                return;
            case 0x37F8: // Lightning Bolt: (casting level)d6, the count kept (:1233)
            {
                byte level = CasterLevel(spell);
                F.DamageDice = level;
                CokBoltSpell(0x0C, level, true, 7, false);
                return;
            }
            case 0x3848:
                DkkHeal(spell);
                return;
            case 0x398D:
                DkkDeathSpell();
                return;
            case 0x3AA1: // 57: a Slow ends, else the resolution
                if (!(First is { } slow && RemoveWithMessage(slow, 0x2A)))
                    Resolve(spell, 0, false, 0, 0, caster);
                return;
            case 0x3AD3:
                CokCureSerious(spell, caster);
                return;
            case 0x3B3E:
                CokStrength21(spell);
                return;
            case 0x3BB9: // Disintegrate
                DkkSaveOrStatus(spell, 6, EffectTexts.CotabDisintegrated);
                return;
            case 0x40A6: // Flesh to Stone
                DkkSaveOrStatus(spell, 7, EffectTexts.CotabRayStoned);
                return;
            case 0x3C39 or 0x4B9B: // 62, 99: 2d4 + 2, no count test
                if (First is not null)
                    CotabHealFirst(spell, Dice(2, 4) + 2);
                return;
            case 0x3C96:
                CotabDamage(spell, caster, 2, 4, 2, 8);
                return;
            case 0x3CD1:
                DkkStoneToFlesh(spell, caster);
                return;
            case 0x3E59:
                CotabNeutralizePoison(spell);
                return;
            case 0x3F3B:
                CotabPoison(spell, caster);
                return;
            case 0x3FAF:
                CotabSticksToSnakes(spell, caster);
                return;
            case 0x4037: // Cure Critical: Mishakal's 1d8 first (drawn without a target too), then 3d8 + 3
            {
                byte extra = CokMishakal(caster) ? Dice(1, 8) : (byte)0;
                if (Targets.Count != 0)
                    CotabHealFirst(spell, extra + Dice(3, 8) + 3);
                return;
            }
            case 0x4109: // Dispel Evil: effect 4 on the caster, then the resolution
                CotabDispelEvil(spell, caster);
                return;
            case 0x4160: // Flame Strike
                CotabDamage(spell, caster, 6, 8, 0, 9);
                return;
            case 0x4196:
                DkkRaiseDead(spell);
                return;
            case 0x4248:
                DkkSlayLiving(spell);
                return;
            case 0x42F1:
                DkkEntangle(spell);
                return;
            case 0x4391:
                CotabHoldTargets(spell, 0);
                return;
            case 0x43C0:
                CotabCharmMonsters(spell);
                return;
            case 0x4439:
                CotabConfusion(spell);
                return;
            case 0x44E6:
                CokDimensionDoor(spell, caster);
                return;
            case 0x4566:
                DkkFear(spell);
                return;
            case 0x468F:
                CotabFireShield(spell);
                return;
            case 0x47FA:
                CotabFumble(spell, caster);
                return;
            case 0x48EF: // Ice Storm: 3d10, element 8
                CotabDamage(spell, caster, 3, 10, 0, 8);
                return;
            case 0x4962:
                DkkConeOfCold(spell, caster);
                return;
            case 0x4A04:
                CotabFeeblemind(spell, caster);
                return;
            case 0x4AD7:
                DkkYounger(spell);
                return;
            case 0x4BD9:
                DkkPowerWordStun(spell);
                return;
            case 0x4C8A:
                DkkMassCharm(spell);
                return;
            case 0x4DD8:
                DkkDance(spell, caster);
                return;
            case 0x4E81:
                DkkPowerWordBlind(spell);
                return;
        }
        Diag($"Death Knights spell routine {spell} (tpov_00a3:{r:x4}): no routine");
    }

    // ---- The routines ------------------------------------------------------------------------------------------------

    /// <summary><c>tpov_00a3:1cc6</c> for the caster's side (1, 105): a target of the other side, or in any fight one with an
    /// enemy beside it (CoK: for ids 1 and 0x69 only), leaves the list; then the resolution.</summary>
    private void DkkOneSide(EclCharacter caster)
    {
        Effects.Cells.MultiTarget = 1;
        for (int i = 0; i < Targets.Count; i++)
            if (Targets[i] is { } t && (t[FightRules.Hostile] != caster[FightRules.Hostile] || (InCombat && EnemiesBeside(t) > 0)))
                Targets[i] = null;
        Resolve(Effects.Cells.Spell, 0, false, 0, 0, caster);
    }

    /// <summary>The charm's parameter: the casting level + the caster's signed hostile byte × 0x80, a byte.</summary>
    private byte DkkCharmLevel(int spell, EclCharacter? who) =>
        (byte)(CasterLevel(spell) + ((sbyte)(who?[FightRules.Hostile] ?? 0) << 7));

    /// <summary>The charm: the resolution with removal on, then handler 0x0B when the target took the effect.</summary>
    private void DkkCharm(int spell, EclCharacter t, EclCharacter caster)
    {
        Resolve(spell, DkkCharmLevel(spell, caster), true, 0, 0, caster);
        if (EffectHandlers.FindEffect(t, 0x0B) is { } n)
            Effects.CallHandler(0x0B, t, n, false);
    }

    /// <summary><c>tpov_00a3:1e4d</c> (4, Charm Person or Mammal): the race byte below 7 (signed) or type flag 0x10.</summary>
    private void DkkCharmMammal(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if ((sbyte)t[CreatureField.Race] < 7 || (t[CreatureField.CreatureTypeFlags] & 0x10) != 0)
            DkkCharm(spell, t, caster);
        else
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
    }

    /// <summary>A person the charms take: no monster (race 7) without type flag 2, and size 1.</summary>
    private static bool DkkPerson(EclCharacter t) =>
        (t[CreatureField.Race] != 7 || (t[CreatureField.CreatureTypeFlags] & 2) != 0) && t[CreatureField.Size] <= 1;

    /// <summary><c>tpov_00a3:2044</c> (10, 106, Charm Person).</summary>
    private void DkkCharmPerson(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if (DkkPerson(t))
            DkkCharm(spell, t, caster);
        else
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
    }

    /// <summary><c>tpov_00a3:1f70</c> (7, Resurrection): dead (6), Constitution not 0 and race above 1 (no elf): the poison
    /// 0x37 goes, alive and in play with all hit points, no Constitution lost.</summary>
    private void DkkResurrection(int spell)
    {
        if (First is not { } t || t[CreatureField.Status] != 6 || t[CreatureField.AbilitiesPermanent + 4] == 0
            || (sbyte)t[CreatureField.Race] <= 1)
            return;
        Effects.RemoveEffect(t, 0x37);
        t[CreatureField.Status] = 0;
        t[CreatureField.InPlay] = 1;
        t.Hp = t.HpMax;
        Event?.Invoke(t, spell, EffectEvent.Revived);
    }

    /// <summary><c>tpov_00a3:4196</c> (75, Raise Dead): status 6 or 1, Constitution not 0, race not 0 or 1: Constitution − 1,
    /// 1 hit point.</summary>
    private void DkkRaiseDead(int spell)
    {
        if (First is not { } t || t[CreatureField.Status] is not (6 or 1) || t[CreatureField.AbilitiesPermanent + 4] == 0
            || t[CreatureField.Race] is 0 or 1)
            return;
        Effects.Cells.Lock = 1;
        Effects.RemoveEffect(t, 0x37);
        Effects.Cells.Lock = 0;
        t[CreatureField.Status] = 0;
        t[CreatureField.InPlay] = 1;
        t[CreatureField.AbilitiesPermanent + 4]--;
        Effects.CotabRecalculate(4, t);
        t.Hp = 1;
        Event?.Invoke(t, spell, EffectEvent.Revived);
    }

    /// <summary><c>tpov_00a3:2100</c> (12, Enlarge): as Curse's with every casting level but 1..9 giving Strength 22.</summary>
    private void DkkEnlarge(int spell)
    {
        (byte str, byte exc) = CasterLevel(spell) switch
        {
            1 => ((byte)0x12, (byte)0),
            2 => ((byte)0x12, (byte)1),
            3 => ((byte)0x12, (byte)0x33),
            4 => ((byte)0x12, (byte)0x4C),
            5 => ((byte)0x12, (byte)0x5B),
            6 => ((byte)0x12, (byte)100),
            7 => ((byte)0x13, (byte)0),
            8 => ((byte)0x14, (byte)0),
            9 => ((byte)0x15, (byte)0),
            _ => ((byte)0x16, (byte)0),
        };
        if (First is not { } t)
            return;
        if (!CotabRaises(t, str, exc))
        {
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
            return;
        }
        Event?.Invoke(t, spell, EffectEvent.SpellStrengthened);
        EffectHandlers.AddEffect(t, 0x0C, Duration(spell), EffectHandlers.StrengthCode(str, exc), true);
        Effects.CotabRecalculate(0, t);
    }

    /// <summary><c>tpov_00a3:2bc9</c> (35, Strength): magic-user 1d4; cleric or thief 1d6; fighter, ranger, knight or paladin
    /// 1d8 (each drawn, the last kept); only the warriors go past 18, by 10 a point up to 18/100. A creature with no
    /// class adds an unset byte in the program: rolled as a warrior (fixed as Curse's, docs/re/original-bugs.md).</summary>
    private void DkkStrength(int spell)
    {
        if (First is not { } t)
            return;
        byte gain = 0;
        bool rolled = false, warrior = L(t, 2) > 0 || L(t, 3) > 0 || L(t, 4) > 0 || L(t, 7) > 0;
        if (L(t, 5) > 0)
        {
            gain = Dice(1, 4);
            rolled = true;
        }
        if (L(t, 0) > 0 || L(t, 6) > 0)
        {
            gain = Dice(1, 6);
            rolled = true;
        }
        if (!rolled && !warrior)
            warrior = true;
        if (warrior)
            gain = Dice(1, 8);
        byte str = (byte)(t[CreatureField.Abilities] + gain), exc = 0;
        if (str > 0x12)
        {
            if (warrior)
                exc = (byte)Math.Min(t[CreatureField.StrengthExceptional] + (str - 0x12) * 10, 100);
            str = 0x12;
        }
        if (!CotabRaises(t, str, exc))
            return;
        EffectHandlers.AddEffect(t, 0x26, Duration(spell), (byte)(gain + 100), true);
        Effects.CotabRecalculate(0, t);
    }

    private int DkkWord(int at) => DkkProgramByte!(at) | DkkProgramByte!(at + 1) << 8;
    private int DkkLong(int at) => DkkWord(at) | DkkWord(at + 2) << 16;

    /// <summary>The Death Knights record bytes Restoration reads outside the layout: the experience before a drain
    /// and "may train".</summary>
    private const int DkkDrainExperience = 0x66, DkkMayTrain = 0xC6;

    /// <summary>
    /// <c>tpov_00a3:2326</c> (17, Restoration): of the classes below their old level (+0x4D) the one whose next level needs the
    /// least experience (the later of equals) gains a level; hit points: (the maximum before the drain − the maximum) div the
    /// levels lost, the Constitution's share of it not counted as rolled while the class still rolls dice (DS:72A4). With
    /// one level lost the experience goes back to what it was (+0x66) when that is more, else it is the level's threshold.
    /// "May train" (+0xC6) is set again whatever happened.
    /// </summary>
    private void DkkRestoration(int spell)
    {
        if (First is not { } t)
            return;
        if (DkkProgramByte is not { } ds)
        {
            Diag("(b) a host without that part (play wires it): Death Knights' Restoration needs the experience rows (FightSpells.DkkProgramByte); skipped");
            return;
        }
        KrynnRecord r = t.Record;
        int classes = 0, lost = 0, best = -1, need = DkkLong(0x7A6C);
        for (int k = 0; k < 8; k++)
            if (Old(t, k) > 0)
                classes++;
        for (int k = 0; k < 8; k++)
        {
            if (L(t, k) >= Old(t, k))
                continue;
            lost += Old(t, k) - L(t, k);
            if (CokTraining.ExperienceRow(r, k) is not { } row)
                continue;
            int n = DkkLong(0x7638 + row * FightKit.DkkExperienceStride + 4 * (L(t, k) + 1));
            if (n <= need)
                (need, best) = (n, k);
        }
        if (best >= 0)
        {
            if (t.HpMax < t.HpMaxBeforeDrain)
            {
                int g = (t.HpMaxBeforeDrain - t.HpMax) / lost;
                int share = L(t, best) + 1 < ds(0x72A4 + best) && classes > 0 ? DkkConBonus(t, best) / classes : 0;
                t.Hp += g;
                t.HpRolled = Math.Max(0, t.HpRolled + g - share);
                t.HpMax += g;
            }
            t[CreatureField.Levels + best]++;
            if (Effects.DkkClassRecalc is { } recalc)
                recalc(t);
            else
                Diag("(b) a host without that part (play wires it): Death Knights' class recalculation tpov_00e5:050b not wired; the level restored without it");
            int before = (int)(t.Word(DkkDrainExperience) | (uint)t.Word(DkkDrainExperience + 2) << 16);
            t.SetDWord(CreatureField.Experience, (uint)(lost == 1 && (int)t.DWord(CreatureField.Experience) < before ? before : need));
            Event?.Invoke(t, spell, EffectEvent.SpellLevelRestored);
        }
        t[DkkMayTrain] = DkkCanTrain(t) ? (byte)1 : (byte)0;
    }

    /// <summary><c>tpov_00cf:3c02</c>(class, record): the hit-point bonus of Constitution (the current byte +0x19).</summary>
    private static int DkkConBonus(EclCharacter t, int cls) => t[CreatureField.Abilities + 4] switch
    {
        3 => -2,
        >= 4 and <= 6 => -1,
        15 => 1,
        16 => 2,
        >= 17 => cls is 2 or 3 or 4 or 7 ? Math.Min((int)t[CreatureField.Abilities + 4], 19) - 14 : 2, // above 19 the program returns an unset byte: 19's, as DkkTemple
        _ => 0, // 7..14; below 3 an unset byte too (rule (b))
    };

    /// <summary><c>tpov_00cf:38c7</c>: a class from level 1 to 17 with the experience of its next level, below its race's limit
    /// DS:82D4 (the human's with <see cref="RaceLimitCheat"/>, ours).</summary>
    private bool DkkCanTrain(EclCharacter t)
    {
        for (int k = 0; k < 8; k++)
        {
            int level = L(t, k);
            if (level is <= 0 or >= 0x12 || CokTraining.ExperienceRow(t.Record, k) is not { } row)
                continue;
            int n = DkkLong(0x7638 + row * FightKit.DkkExperienceStride + 4 * (level + 1));
            if (n > 0 && (int)t.DWord(CreatureField.Experience) >= n
                && level < DkkProgramByte!(0x82D4 + (RaceLimitCheat.Ignored ? 6 : (sbyte)t[CreatureField.Race]) * 8 + k))
                return true;
        }
        return false;
    }

    /// <summary>
    /// <c>tpov_00a3:2934</c>, the clouds of 34 (Stinking Cloud, 4 squares of type 0x1D) and 91 (Cloudkill, 9 of 0x1C): Pools of
    /// Darkness's cloud (<see cref="PodCloud"/>), its level and rounds the casting level; then each creature under it once goes
    /// through the terrain check <c>tpov_00c5:0c65</c>(moved).
    /// </summary>
    private void DkkCloud(int spell, EclCharacter cur)
    {
        if (_fight?.Geometry is not CombatMap map)
        {
            Diag("(b) a host without that part (play wires it): Death Knights' cloud tpov_00a3:2934 needs the combat map; skipped");
            return;
        }
        Effects.Cells.MultiTarget = 1;
        int count = spell == 0x22 ? 4 : 9;
        byte type = (byte)(spell == 0x22 ? CombatMap.PodStinkingCloud : CombatMap.PodCloudkill), level = CasterLevel(spell);
        var cloud = new CotabCloud
        {
            Caster = cur, X = (sbyte)(byte)Aim.X, Y = (sbyte)(byte)Aim.Y, PodLevel = level, PodRounds = level, PodTerrain = type,
        };
        var under = new List<int>();
        for (int i = 1; i <= count; i++)
        {
            int dir = CombatMap.PodCloudCells[i];
            int x = cloud.X + CombatTables.DirDx[dir], y = cloud.Y + CombatTables.DirDy[dir];
            if (!CombatArena.InArena(x, y))
                continue;
            int slot = map.Contents(x, y).Slot;
            if (slot > 0 && !under.Contains(slot))
                under.Add(slot);
            byte ground = map.GroundPod(x, y);
            cloud.Under[i] = ground;
            cloud.Used[i] = ground > 0 && map.Tables.Cost(ground) < 0xFF;
            if (cloud.Used[i])
            {
                cloud.Shown[i] = map.Arena[x, y];
                map.Arena[x, y] = type;
            }
        }
        map.PodClouds.Insert(0, cloud);
        foreach (int slot in under)
            if (map.SlotCreature(slot) is { } c)
            {
                if (CotabCloudTerrain is { } hook)
                    hook(c);
                else
                    Effects.TerrainCotab(c, true);
            }
    }

    /// <summary><c>tpov_00a3:2d8e</c> (40, Harm): flags 8, damage HP − 1d4, no save. The damage cell is a byte: above 255 it
    /// deals 255 (docs/re/wide-hp.md section 3 point 2). Original bug, fixed (docs/re/original-bugs.md "Death Knights: Harm
    /// kills a creature with 1 to 3 hit points"): below 0 the byte wraps to 253 or more and the creature dies.</summary>
    private void DkkHarm()
    {
        if (First is not { } t)
            return;
        F.DamageFlags = 8;
        int damage = t.Hp - Dice(1, 4);
        Effects.NonWeaponDamage(t, CotabAsProgram ? (byte)damage : (byte)Math.Clamp(damage, 0, 255), 0, false);
    }

    /// <summary>
    /// <c>tpov_00a3:2e5c</c> (41, 46, Dispel Magic): each effect of a target (parameter 0xFF never) goes on 1d100 at most
    /// 50 + 5 a level above it or − 2 a level below, its level the parameter's low 4 bits. Original bug, fixed
    /// (docs/re/original-bugs.md "Death Knights: Dispel Magic only touches its first target"): the program walks the first target
    /// once for every entry of the list; here each target is walked. Then the clouds round the aim as Pools of Darkness's
    /// (<see cref="PodDispelClouds"/>).
    /// </summary>
    private void DkkDispelMagic(int spell)
    {
        Effects.Cells.MultiTarget = 1;
        byte lvl = CasterLevel(spell);
        for (int i = 0; i < Targets.Count; i++)
        {
            if ((CotabAsProgram ? First : Targets[i]) is not { } t)
                continue;
            bool any = DispelWalk(t, rec =>
            {
                if (rec[3] == 0xFF)
                    return false;
                Globals.Ds4845 = (byte)(rec[3] & 0x0F);
                Globals.Ds4844 = CotabDispelChance(lvl, Globals.Ds4845);
                return Dice(1, 100) <= Globals.Ds4844;
            });
            if (any)
                Event?.Invoke(t, spell, EffectEvent.SpellMagicDispelled);
        }
        if (InCombat)
            PodDispelClouds(lvl);
    }

    /// <summary><c>tpov_00a3:3848</c> (53, Heal): blindness 0x21 and feeblemind 0x3D go (then Intelligence and Wisdom again);
    /// all hit points but 1d4 back.</summary>
    private void DkkHeal(int spell)
    {
        if (First is not { } t)
            return;
        if (RemoveWithMessage(t, 0x21))
            Event?.Invoke(t, spell, EffectEvent.SpellBlindnessCured);
        if (RemoveWithMessage(t, 0x3D))
        {
            Effects.EffectMessage(t, DkkSpellTexts.RegainsIntellect);
            Effects.CotabRecalculate(1, t);
            Effects.CotabRecalculate(2, t);
        }
        int d = Math.Max(0, t.HpMax - t.Hp - Dice(1, 4));
        if (Effects.RestoreHitPoints(t, d, false))
            Event?.Invoke(t, spell, EffectEvent.Healed);
    }

    /// <summary><c>tpov_00a3:398d</c> (56, Death Spell): (4d20 × 2) levels' worth, by the highest level; type byte 8 is immune.</summary>
    private void DkkDeathSpell()
    {
        Effects.Cells.MultiTarget = 1;
        F.DamageFlags = 0x40;
        Globals.Ds4844 = (byte)(Dice(4, 20) << 1);
        for (int i = 0; i < Targets.Count; i++)
        {
            if (Targets[i] is not { } t)
                continue;
            byte cost = (sbyte)t[CreatureField.LevelHighest] switch
            {
                0 => 1,
                1 => 2,
                2 or 3 => 8,
                4 or 5 => 16,
                6 => t.HpMax < 0x34 ? (byte)16 : (byte)20,
                7 or 8 => 20,
                _ => 0xA2,
            };
            Globals.Ds4845 = cost;
            if ((t[CreatureField.TypeByte] & 8) == 0 && cost <= Globals.Ds4844)
            {
                Effects.InflictStatus(t, 6, EffectEvent.FallsDead);
                Globals.Ds4844 -= cost;
            }
            else
                Targets[i] = null;
        }
    }

    /// <summary><c>tpov_00a3:3bb9</c> (60, Disintegrate, status 6) and <c>:40a6</c> (72, Flesh to Stone, status 7): 0xFF damage of
    /// flags 0x40 through trigger class 9 (a resistance clears it), then a save of type 4.</summary>
    private void DkkSaveOrStatus(int spell, byte status, string text)
    {
        if (First is not { } t)
            return;
        F.DamageFlags = 0x40;
        F.PendingDamage = 0xFF;
        Effects.Trigger(9, t, F);
        if (F.PendingDamage != 0 && !Effects.SavingThrow(t, 4, 0))
            Effects.DkkDies(t, status, text);
        else
            Event?.Invoke(t, spell, EffectEvent.Unaffected); // the program says nothing here
    }

    /// <summary><c>tpov_00a3:3cd1</c> (66, Stone to Flesh): a stoned creature (7) is alive with 1 hit point, in a fight put back on
    /// its square with the ground under the body; then the resolution.</summary>
    private void DkkStoneToFlesh(int spell, EclCharacter caster)
    {
        if (First is { } t && t[CreatureField.Status] == 7)
        {
            t[CreatureField.Status] = 0;
            t[CreatureField.InPlay] = 1;
            t.Hp = 1;
            Event?.Invoke(t, spell, EffectEvent.Revived);
            if (InCombat && _fight?.Geometry is CombatMap map)
            {
                int i = map.Bodies.FindIndex(b => b is not null && ReferenceEquals(b.Creature, t));
                if (i >= 0)
                {
                    var b = map.Bodies[i]!;
                    if (CombatArena.InArena(b.X, b.Y))
                        map.Arena[b.X, b.Y] = b.Terrain;
                    map.Bodies.RemoveAt(i);
                }
                var (x, y) = map.Position(t);
                map.TryPlace(t, x, y, true, F);
            }
        }
        Resolve(spell, 0, false, 0, 0, caster);
    }

    /// <summary><c>tpov_00a3:4248</c> (76, Slay Living): Curse's with type byte 8 immune to the death (2d8 + 1 then).</summary>
    private void DkkSlayLiving(int spell)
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
        if (!Effects.SavingThrow(t, 4, 0) && (t[CreatureField.TypeByte] & 8) == 0)
        {
            Effects.InflictStatus(t, 6, EffectEvent.FallsDead);
            return;
        }
        F.DamageFlags = 8;
        F.DamageDice = 2;
        Effects.NonWeaponDamage(t, (byte)(Dice(2, 8) + 1), 0, false);
    }

    /// <summary><c>tpov_00a3:42f1</c> (78, Entangle): outdoors only ($4BE6 = 0); a save of type 4 negates effect 6.</summary>
    private void DkkEntangle(int spell)
    {
        if (_fight is { } f && f.Memory.Read(CotabOutdoorCell) != 0)
            return;
        foreach (var t in Targets.ToList())
            if (t is not null)
            {
                bool saved = Effects.SavingThrow(t, 4, 0);
                Effects.AddEffectWithMessage(t, 6, Duration(0x4E), 0, false, 1, saved, EffectEvent.EffectGained, SpellText(spell));
            }
    }

    /// <summary><c>tpov_00a3:4566</c> (84, Fear): the cone 6 long, 3 wide; a save of type 4; a creature that takes effect 0x6F runs
    /// from the fight, moved by the computer.</summary>
    private void DkkFear(int spell)
    {
        if (!CokCone(6, 3))
            return;
        foreach (var t in Targets.ToList())
        {
            if (t is null)
                continue;
            if (Effects.SavingThrow(t, 4, 0))
            {
                Event?.Invoke(t, spell, EffectEvent.Unaffected);
                continue;
            }
            Effects.AddEffectWithMessage(t, 0x6F, Duration(0x54), 0, true, 1, false, EffectEvent.EffectGained, SpellText(spell));
            if (EffectHandlers.FindEffect(t, 0x6F) is null)
                continue;
            var rec = F.Record(t);
            rec[CombatRecord.Turned] = 1;
            t[CreatureField.AutoCombat] = 1;
            if (t[CreatureField.Npc] < 0x80)
                t[CreatureField.Npc] = 0xB3;
            rec.Other = null;
        }
    }

    /// <summary><c>tpov_00a3:4962</c> (92, Cone of Cold): (level + 1) / 2 long, 2 wide, level + (level)d4 of element 10.</summary>
    private void DkkConeOfCold(int spell, EclCharacter caster)
    {
        byte level = CasterLevel(spell);
        if (!CokCone(Math.Max(1, (level + 1) >> 1), 2))
            return;
        F.DamageDice = level;
        Resolve(spell, 0, false, (byte)(level + Dice(level, 4)), 10, caster);
    }

    /// <summary><c>tpov_00a3:4ad7</c> (96): 1d4 + 1 years younger, not below 18.</summary>
    private void DkkYounger(int spell)
    {
        if ((Current ?? First) is not { } t) // the current character (DS:A2C2), not the target
            return;
        int at = t.OffsetOf(CreatureField.Age);
        int age = (short)t.Word(at) - (Dice(1, 4) + 1);
        bool least = age < 18;
        if (least)
            age = 18;
        t[at] = (byte)age;
        t[at + 1] = (byte)(age >> 8);
        Effects.EffectMessage(t, least ? DkkSpellTexts.NowEighteen : DkkSpellTexts.Younger);
    }

    /// <summary><c>tpov_00a3:4bd9</c> (110, Power Word Stun): by hit points up to 30 4d4, 60 2d4, 90 1d4 minutes; above 90 (or 0)
    /// 0 minutes. The program adds the effect with 0 minutes too, which never ends. Original bug, fixed
    /// (docs/re/original-bugs.md "Death Knights: Power Word Stun above 90 hit points"): such a creature is unaffected.</summary>
    private void DkkPowerWordStun(int spell)
    {
        if (First is not { } t)
            return;
        byte minutes = t.Hp switch
        {
            >= 1 and <= 30 => Dice(4, 4),
            >= 31 and <= 60 => Dice(2, 4),
            >= 61 and <= 90 => Dice(1, 4),
            _ => 0,
        };
        if (minutes == 0 && !CotabAsProgram)
        {
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
            return;
        }
        var info = Table[spell];
        Effects.AddEffectWithMessage(t, info.Effect, minutes, CasterLevel(spell), false, info.Save, false, EffectEvent.EffectGained,
            SpellText(spell));
    }

    /// <summary><c>tpov_00a3:4c8a</c> (111, Mass Charm): persons up to twice the casting level in levels, a save of type 4.</summary>
    private void DkkMassCharm(int spell)
    {
        Effects.Cells.MultiTarget = 1;
        byte budget = (byte)(CasterLevel(spell) << 1);
        int spent = 0;
        foreach (var t in Targets.ToList())
        {
            if (t is null)
                continue;
            if ((t[CreatureField.CreatureTypeFlags] & 2) == 0 || t[CreatureField.Size] > 1)
            {
                Event?.Invoke(t, spell, EffectEvent.Unaffected);
                continue;
            }
            byte level = t[CreatureField.LevelHighest];
            if (spent + level > budget)
                continue;
            spent += level;
            ushort minutes = Duration(spell);
            byte param = DkkCharmLevel(spell, Current);
            bool saved = Effects.SavingThrow(t, 4, 0);
            Effects.AddEffectWithMessage(t, 0x0B, minutes, param, true, 1, saved, EffectEvent.EffectGained, SpellText(spell));
            if (EffectHandlers.FindEffect(t, 0x0B) is { } node)
                Effects.CallHandler(0x0B, t, node, false);
            if (spent == budget)
                return;
        }
    }

    /// <summary><c>tpov_00a3:4dd8</c> (113, Irresistible Dance): a hit roll against the armour class, then effects 6 and 0x39.</summary>
    private void DkkDance(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if (_fight is not { } f)
        {
            Diag("(b) a host without that part (play wires it): Death Knights' dance needs the fight's hit roll; skipped");
            return;
        }
        f.Recalculate?.Invoke(t);
        Effects.Trigger(FightRules.TriggerDefenderAc, t, F);
        if (!f.AttackRollCotab(caster, t, t[FightRules.Ac]))
            return;
        byte level = CasterLevel(0x71);
        Effects.AddEffectWithMessage(t, 6, Duration(0x71), level, false, 0, false);
        Effects.AddEffectWithMessage(t, 0x39, Duration(0x71), level, false, 0, false, EffectEvent.EffectGained, SpellText(spell));
    }

    /// <summary><c>tpov_00a3:4e81</c> (114, Power Word Blind): creatures of at most 100 maximum hit points until 100 are spent;
    /// Pools of Darkness's <see cref="Pod123"/>: the first pass only counts.</summary>
    private void DkkPowerWordBlind(int spell)
    {
        Effects.Cells.MultiTarget = 1;
        Dice(1, 4); // the minutes the program draws and does not use
        int total = 0;
        foreach (var t in Targets.ToList())
        {
            if (t is null || t.HpMax > 100 || t.HpMax + total > 100)
                continue;
            total += t.HpMax;
            Effects.AddEffectWithMessage(t, 0x21, Duration(spell), 0, false, 0, false, EffectEvent.EffectGained, SpellText(spell));
        }
    }

    // ---- The hold loop and the bolt ----------------------------------------------------------------------------------

    /// <summary>
    /// <c>tpov_00a3:354a</c>(length, damage, save type, bonus), the bolt past the aimed square: Curse's
    /// (<see cref="CotabBolt"/>) with these differences: a step uses at least 2 of the length (after a rebound the distance
    /// starts again and the difference is below 0), an off-map square also ends a rebound, and the bonus rebound within 9 of
    /// the caster doubles the distance gone (Curse adds 8).
    /// </summary>
    private void DkkBolt(bool bonus, int saveType, int damage, int length)
    {
        if (_fight?.Geometry is not CombatMap map || Current is not { } cur || !map.OnMap(cur))
        {
            Diag("(b) a host without that part (play wires it): Death Knights' lightning needs the combat map; skipped");
            return;
        }
        bool rebound = false;
        int lastSlot = map.Contents(Aim.X, Aim.Y).Slot, gone = 0, dir = 1;
        var (px, py) = map.Position(cur);
        int sx = (sbyte)(byte)px, sy = (sbyte)(byte)py;
        if (sx == (sbyte)(byte)Aim.X && sy == (sbyte)(byte)Aim.Y)
            return;
        byte left = (byte)(length << 1);
        Effects.Cells.MultiTarget = 1;
        while (left != 0)
        {
            int ax = (sbyte)(byte)Aim.X, ay = (sbyte)(byte)Aim.Y;
            var line = CotabLineWalk.Start(ax, ay, ax + (ax - sx) * dir * left, ay + (ay - sy) * dir * left);
            int slot = 0, terrain = 0;
            do
            {
                int fx = line.Cx, fy = line.Cy;
                if (ax != line.Ex || ay != line.Ey)
                {
                    bool ok;
                    do
                    {
                        ok = line.Next();
                        (slot, terrain) = map.Contents(line.Cx, line.Cy);
                        if (terrain == 0 || map.Tables.Cost(terrain) == 1)
                            rebound = false;
                    }
                    while (ok && (slot == 0 || slot == lastSlot) && terrain != 0 && map.Tables.Cost(terrain) < 2 && line.Dist < left);
                }
                if (terrain == 0)
                    left = 0;
                F.Flight?.Invoke(FlightAnimation.Bolt(fx, fy, line.Cx, line.Cy));
                CotabBoltHit(ref rebound, lastSlot, saveType, damage, line.Cx, line.Cy);
                lastSlot = slot;
                if (rebound)
                {
                    Aim = ((byte)line.Cx, (byte)line.Cy);
                    var back = CotabLineWalk.Start((sbyte)(byte)line.Cx, (sbyte)(byte)line.Cy, sx, sy);
                    while (back.Next())
                    {
                    }
                    if (bonus && back.Dist < 9)
                        line.Dist <<= 1;
                    dir = -dir;
                    bonus = false;
                    lastSlot = 0;
                }
                int used = Math.Max(line.Dist - gone, 2);
                left = used < left ? (byte)(left - used) : (byte)0;
                gone = line.Dist;
            }
            while (!rebound && left != 0);
        }
        Effects.Cells.MultiTarget = 0;
    }
}

/// <summary>The lines only Death Knights' spells and breaths have, keys of <c>GoldBox.Data.Dkk.DkkTextCatalog</c>.</summary>
public static class DkkSpellTexts
{
    public const string BarkskinWords = "EffectMsg.DkkBarkskin", // DS:4CAF, after DS:4570
        Is = "EffectMsg.DkkIs", // DS:4570
        Barkskin = Is + "+" + BarkskinWords,
        BlessedWord = "EffectMsg.DkkBlessed", // DS:45B5, after DS:4570 (tpov_00a3:1d77)
        Blessed = Is + "+" + BlessedWord,
        RegainsIntellect = "EffectMsg.DkkRegainsIntellect", // DS:2167
        NowEighteen = "EffectMsg.DkkNowEighteen", // DS:226F
        Younger = "EffectMsg.DkkYounger", // DS:2284
        CoveredInFlame = "EffectMsg.DkkCoveredInFlame", // DS:2299
        Dances = "EffectMsg.DkkDances", // DS:22AE
        WordAcid = "EffectMsg.DkkWordAcid", // DS:22E3
        WordDeath = "EffectMsg.DkkWordDeath", // DS:22EE
        BreathesAcid = CokEffectTexts.Breathes + "+" + WordAcid,
        BreathesDeath = CokEffectTexts.Breathes + "+" + WordDeath;

    /// <summary>Every key of one string.</summary>
    public static readonly IReadOnlyList<string> All =
        [BarkskinWords, BlessedWord, Is, RegainsIntellect, NowEighteen, Younger, CoveredInFlame, Dances, WordAcid, WordDeath];
}
