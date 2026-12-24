namespace GoldBox.Client.Play;

public static partial class EffectLabels
{
    /// <summary>The labels of the running game: the Pools family's module picks its own table.</summary>
    public static void Use(Dictionary<byte, (string Name, EffectKind Kind, bool Resist)> table) => _labels = table;

    /// <summary>
    /// The Dark Queen's labels, 1 to 215 (docs/re/dqk-effects.md, docs/re/dqk-routine-ledger.md): Pools' label where the routine is
    /// Pools' (1 to 127), else what her own does. Every id a shipped monster, item, spell or handler gives has one. 128, 144 and 157 have
    /// no routine and nothing gives them. The words are ours.
    /// </summary>
    public static Dictionary<byte, (string Name, EffectKind Kind, bool Resist)> DqkTable()
    {
        (string, EffectKind, bool) G(string n, bool resist = false) => (n, EffectKind.Good, resist);
        (string, EffectKind, bool) B(string n) => (n, EffectKind.Bad, false);
        (string, EffectKind, bool) N(string n) => (n, EffectKind.Neutral, false);
        var t = PodTable(null, null);
        foreach (var (id, label) in new Dictionary<byte, (string, EffectKind, bool)>
        {
            // 1 to 127: Pools' numbers; those her routine changes or Pools' table leaves to the spells' names
            [5] = G("SEES MAGIC"), [7] = N("NO EFFECT"), [12] = G("ENLARGED"), [13] = G("BARKSKIN"), [14] = G("FRIENDS"),
            [16] = G("READS MAGIC"), [19] = G("FINDS TRAPS"), [24] = G("SEES INVISIBLE"), [38] = G("STRENGTH"),
            [48] = N("NO EFFECT"), // Pools' attack - 4 against its carrier is gone
            [55] = B("POISONED"), [59] = G("MIRROR"), [72] = G("REFLECTS GAZE"),
            [74] = G("DOUBLE ATTACKS"), // the attack rate x 2; nothing in Pools
            [87] = N("NO EFFECT"), [106] = B("STUNNED"), [109] = N("NO EFFECT"), [114] = N("PARALYZE GAZE"),
            [118] = B("DANCING"),       // spell 121; AC - 4
            // 129 to 148: Death Knights' under new numbers
            [129] = N("STUNS"), [130] = B("STUNNED"), [131] = G("BOW AND BLADE"), [132] = N("PARALYZE HIT"), [133] = N("FIRE AURA"),
            [134] = B("HURT BY COLD"), [135] = G("HEALED BY FIRE", true), [136] = B("BERSERK"), [137] = N("STENCH"),
            [138] = G("NO CONFUSION", true), [139] = N("POISON ATTACK"), [140] = N("LAID ON HANDS"), [141] = G("NO SLEEP/CHARM", true),
            [142] = G("NO PARALYSIS", true), [143] = G("NO POISON", true), [145] = G("+3 MAN GIANTS"), [146] = N("NO EFFECT"),
            [147] = N("UNDEAD BANE"), [148] = B("ATTACK -2"),
            // 149 to 215: her own
            [149] = N("UNDER WATER"),   // no missiles, blunt and piercing weapons do little
            [150] = G("FREE ACTION", true),
            [151] = N("BREATH/BOLTS"),  // the aurak's turn (ours runs it)
            [152] = N("RISES IN RAGE"), [160] = N("RISES AGAIN"),
            [153] = N("STICKS WEAPONS"), [187] = N("TAKES WEAPONS"),
            [154] = N("BLAST AT DEATH"), [188] = N("ICE AT DEATH"), [189] = N("METEORS, DEATH"), [156] = N("ACID AT DEATH"),
            [155] = N("PARALYZE HIT"),
            [158] = G("NO HOLD", true), [159] = N("NO EFFECT"), [164] = N("NO EFFECT"),
            [161] = N("BURNS NEARBY"), [162] = G("RAGE, HIT +2"), [163] = N("RAGE ENDS"),
            [165] = G("UNHARMABLE", true), [166] = N("WILL EXPLODE"), [167] = N("ZAPS A FOE"),
            [168] = B("HURT BY FIRE"), [169] = G("+WEAPONS 1/2", true), [170] = N("ROTTING TOUCH"), [171] = N("TERRIFIES"),
            [172] = B("ROT, CHA LOSS"), [215] = B("ROT, NO HEAL"),
            [173] = G("SHOCK HEALS", true), [174] = G("FIRE/COLD 1/2", true), [175] = G("DAMAGE 1/2", true),
            [176] = N("ENGULFS"), [177] = B("SUFFOCATING"), [178] = B("CAN'T MOVE"), [179] = N("CRUSHING"), [208] = N("CONSTRICTS"),
            [180] = N("DEATH BREATH"), [181] = G("REGENERATES"),
            [182] = N("GAS AT DEATH"), [183] = G("NO GAS BLAST", true), [184] = N("INFECTS"), [185] = B("DEADLY DISEASE"),
            [194] = N("NO GAS LEFT"),
            [186] = N("EATS ARMOR"), [190] = G("BACKSTABS"), [191] = N("STRONGER RAGE"),
            [192] = B("HURT BY COLD"), [193] = G("NO WEAPONS", true),
            [195] = N("STONE BREATHER"), [203] = N("STONE BREATH"), [196] = B("GREEN FIRE"), [201] = N("GREEN FIRE HIT"),
            [197] = G("NEEDS +WEAPON", true), [198] = N("DISINTEG. RAY"), [199] = N("POISON BLADE"),
            [200] = G("DRAGONLANCE"), [214] = G("DRAGONLANCE"),
            [202] = N("COLD/HOLD BRTH"), [204] = N("CLOUD BREATH"), [205] = G("FIRE -1/5", true),
            [206] = N("VENOM, HIT -1"), [207] = B("VENOM, HIT -1"), [209] = N("PARALYZE RAY"),
            [210] = N("NO FREE BLOWS"), [211] = N("PARALYZE HIT"), [212] = N("ACID SPLASH"), [213] = B("CAN'T TURN"),
        })
            t[id] = label;
        return t;
    }
}
