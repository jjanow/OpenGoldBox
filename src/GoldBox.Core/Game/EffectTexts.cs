namespace GoldBox.Core.Game;

/// <summary>
/// The texts the program passes to the effect routine 0x2C540 (docs/re/spells-effects.md "Effect messages"): keys of
/// the program's text catalog (<c>GoldBox.Data.Por.PorTextCatalog</c>, GAME.OVR offsets of Pascal strings in the
/// routines' code), never the text itself. Every spell routine that calls the resolution 0x278DB passes its own text
/// (33 call sites in the unit at 0x27018); Bless / Curse (0x27F67) and Haste / Slow (0x2977C) take it from their two
/// wrappers. Hold Person (0x287DD), Animate Dead (0x291FF), the fear and paralysing auras (0x10794, 0x107CB, 0x108C7),
/// the charm gaze (0x10C20) and the stinking cloud's terrain check (0x2BACB, 0x2BB1A) call 0x2C540 themselves. The
/// damage-only routines pass an empty text (spells 4, 9, 15, 20, 28, 47, 64, 65): no message.
/// </summary>
public static class EffectTexts
{
    public const string Blessed = "EffectMsg.Blessed", Cursed = "EffectMsg.Cursed", Affected = "EffectMsg.Affected",
        Protected = "EffectMsg.Protected", ColdResistant = "EffectMsg.ColdResistant", Charmed = "EffectMsg.Charmed",
        Friendly = "EffectMsg.Friendly", Shielded = "EffectMsg.Shielded", Asleep = "EffectMsg.Asleep",
        Held = "EffectMsg.Held", FireResistant = "EffectMsg.FireResistant", Silenced = "EffectMsg.Silenced",
        SlowPoison = "EffectMsg.SlowPoison", SnakeCharm = "EffectMsg.SnakeCharm", Invisible = "EffectMsg.Invisible",
        Knock = "EffectMsg.Knock", Duplicated = "EffectMsg.Duplicated", Weakened = "EffectMsg.Weakened",
        Animated = "EffectMsg.Animated", Blind = "EffectMsg.Blind", Diseased = "EffectMsg.Diseased",
        Praying = "EffectMsg.Praying", BestowCurse = "EffectMsg.BestowCurse", Blinking = "EffectMsg.Blinking",
        Hasted = "EffectMsg.Hasted", Slowed = "EffectMsg.Slowed", Speedy = "EffectMsg.Speedy",
        Paralyzed = "EffectMsg.Paralyzed", InvisibleItem = "EffectMsg.InvisibleItem", Reading = "EffectMsg.Reading",
        FearParalysis = "EffectMsg.FearParalysis", FearWeakened = "EffectMsg.FearWeakened",
        AuraParalysis = "EffectMsg.AuraParalysis", CharmGaze = "EffectMsg.CharmGaze",
        Coughs = "EffectMsg.Coughs", Nausea = "EffectMsg.Nausea",
        // Spells 58 (0x29E65) and 62 (0x29FE8) heal and pass their own copy of the healed words to START 0x2B8B
        // directly (GAME.OVR 0x29E5B, 0x29FDE; read s173), not through 0x2C540.
        HealedBy58 = "EffectMsg.HealedBy58", HealedBy62 = "EffectMsg.HealedBy62";

    /// <summary>
    /// Curse's handler texts (table DS:6FC4, docs/re/cotab-spells.md section 10): keys of Curse's catalog only
    /// (<c>GoldBox.Data.Cotab.CotabTextCatalog</c>), each a Pascal string in the handler unit <c>tpov_0064</c>.
    /// </summary>
    public const string CotabSnakes = "EffectMsg.CotabSnakes", CotabStupid = "EffectMsg.CotabStupid",
        CotabLostSpell = "EffectMsg.CotabLostSpell", CotabUnaffected = "EffectMsg.CotabUnaffected",
        CotabRunsAway = "EffectMsg.CotabRunsAway", CotabConfused = "EffectMsg.CotabConfused",
        CotabBerserk = "EffectMsg.CotabBerserk", CotabEnraged = "EffectMsg.CotabEnraged",
        CotabZapped = "EffectMsg.CotabZapped", CotabDispelled = "EffectMsg.CotabDispelled",
        CotabResistsDispelEvil = "EffectMsg.CotabResistsDispelEvil", CotabSuffocates = "EffectMsg.CotabSuffocates",
        CotabGoesBerzerk = "EffectMsg.CotabGoesBerzerk", CotabParalyzed = "EffectMsg.CotabParalyzed",
        CotabEngulfs = "EffectMsg.CotabEngulfs", CotabHugs = "EffectMsg.CotabHugs";

    /// <summary>Curse's monster specials and rays (<c>tpov_00c2:585e</c>–<c>:62a4</c>, <c>tpov_008d:42f2</c>; section 10), keys
    /// of Curse's catalog as <see cref="CotabSnakes"/>.</summary>
    public const string CotabGazes = "EffectMsg.CotabGazes",
        CotabReflects = "EffectMsg.CotabReflects",
        CotabStoned = "EffectMsg.CotabStoned",
        CotabBreathes = "EffectMsg.CotabBreathes",
        CotabSpitsAcid = "EffectMsg.CotabSpitsAcid",
        CotabSpitsAndMisses = "EffectMsg.CotabSpitsAndMisses",
        CotabBreathesAcid = "EffectMsg.CotabBreathesAcid",
        CotabBreathesFire = "EffectMsg.CotabBreathesFire",
        CotabBitesFire = "EffectMsg.CotabBitesFire",
        CotabThrowsLightning = "EffectMsg.CotabThrowsLightning",
        CotabIsParalyzed = "EffectMsg.CotabIsParalyzed",
        CotabDisintegrateRay = "EffectMsg.CotabDisintegrateRay",
        CotabDisintegrated = "EffectMsg.CotabDisintegrated",
        CotabStoneRay = "EffectMsg.CotabStoneRay",
        CotabRayStoned = "EffectMsg.CotabRayStoned",
        CotabDeathRay = "EffectMsg.CotabDeathRay",
        CotabRayKilled = "EffectMsg.CotabRayKilled",
        CotabWoundsYou = "EffectMsg.CotabWoundsYou";

    /// <summary>SotSB's swallow (effect 0x42, handler <c>tpov_00a4:1c26</c>): the victim's line, the swallower's line
    /// and the victim's other line; keys of SotSB's catalog, in <see cref="CotabAll"/> for the Client's wordings.</summary>
    public const string SotsbSwallowed = "EffectMsg.SotsbSwallowed", SotsbBelches = "EffectMsg.SotsbBelches",
        SotsbDigested = "EffectMsg.SotsbDigested";

    /// <summary>Curse's Fire Shield menus (<c>tpov_00c2:4c42</c>: the prompt and its words, then the give-up question)
    /// and the miscast word (<c>tpov_00c2:12e1</c>), keys of Curse's catalog as <see cref="CotabSnakes"/>.</summary>
    public const string CotabFlameType = "EffectMsg.CotabFlameType", CotabHotCold = "EffectMsg.CotabHotCold",
        CotabAbortSpell = "EffectMsg.CotabAbortSpell", CotabAbortYesNo = "EffectMsg.CotabAbortYesNo",
        CotabMiscasts = "EffectMsg.CotabMiscasts";

    /// <summary>Curse's two map spells' lines (docs/re/cotab-spells.md section 15), keys of Curse's catalog as
    /// <see cref="CotabSnakes"/>: Dimension Door's (<c>tpov_00c2:4931</c>, CS:4927) and Cloud Kill's
    /// (<c>tpov_00c2:4f95</c>, CS:4F7B), each shown under the caster's name.</summary>
    public const string CotabTeleports = "EffectMsg.CotabTeleports", CotabDeadlyCloud = "EffectMsg.CotabDeadlyCloud";

    /// <summary>Lines of Curse's and CoK's high spells (GAME.OVR, Curse / CoK): Fear (84) 0x32A7A / 0x320DB, Fumble (86) 0x32D97 /
    /// 0x323F8, Curse's Entangle (78) 0x32663 and Faerie Fire (79) 0x3271D.</summary>
    public const string CotabTerror = "EffectMsg.CotabTerror", CotabClumsy = "EffectMsg.CotabClumsy",
        CotabEntangled = "EffectMsg.CotabEntangled", CotabHighlighted = "EffectMsg.CotabHighlighted";

    /// <summary>PoD's Gate (126, <c>tpov_00bb:62b4</c>): "gates in" (CS:6293, through <c>tpov_00e2:21fc</c>'s effect
    /// message) and the caster's line "summons is not answered" (CS:629C), keys of PoD's catalog.</summary>
    public const string PodGatesIn = "EffectMsg.PodGatesIn", PodNotAnswered = "EffectMsg.PodNotAnswered";

    /// <summary>Curse's own keys (<see cref="CotabSnakes"/> …, <see cref="CotabFlameType"/> …).</summary>
    public static readonly IReadOnlyList<string> CotabAll =
    [
        CotabSnakes, CotabStupid, CotabLostSpell, CotabUnaffected, CotabRunsAway, CotabConfused, CotabBerserk,
        CotabEnraged, CotabZapped, CotabDispelled, CotabResistsDispelEvil, CotabSuffocates, CotabGoesBerzerk,
        CotabParalyzed, CotabEngulfs, CotabHugs, CotabFlameType, CotabHotCold, CotabAbortSpell, CotabAbortYesNo,
        CotabMiscasts, CotabTeleports, CotabDeadlyCloud, CotabTerror, CotabClumsy, CotabEntangled, CotabHighlighted, CotabGazes, CotabReflects, CotabStoned, CotabBreathes,
        CotabSpitsAcid, CotabSpitsAndMisses, CotabBreathesAcid, CotabBreathesFire, CotabBitesFire, CotabThrowsLightning,
        CotabIsParalyzed, CotabDisintegrateRay, CotabDisintegrated, CotabStoneRay, CotabRayStoned, CotabDeathRay,
        CotabRayKilled, CotabWoundsYou, SotsbSwallowed, SotsbBelches, SotsbDigested, PodGatesIn, PodNotAnswered,
    ];

    /// <summary>Every key (the catalog must hold each one).</summary>
    public static readonly IReadOnlyList<string> All =
    [
        Blessed, Cursed, Affected, Protected, ColdResistant, Charmed, Friendly, Shielded, Asleep, Held, FireResistant,
        Silenced, SlowPoison, SnakeCharm, Invisible, Knock, Duplicated, Weakened, Animated, Blind, Diseased, Praying,
        BestowCurse, Blinking, Hasted, Slowed, Speedy, Paralyzed, InvisibleItem, Reading, FearParalysis, FearWeakened,
        AuraParalysis, CharmGaze, Coughs, Nausea, HealedBy58, HealedBy62,
    ];

    /// <summary>
    /// The text each spell routine passes to the resolution 0x278DB (spell routine table DS:6B84 + 4·id; call site in
    /// the comment). Spells not listed pass an empty text or do not use the resolution.
    /// </summary>
    private static readonly Dictionary<int, string> BySpell = new()
    {
        [1] = Blessed,        // 0x28047 → 0x27F67 (0x28013)
        [2] = Cursed,         // 0x2807C → 0x27F67
        [5] = Affected,       // 0x28101 (0x28127), shared by 5, 11, 18, 22, 29
        [11] = Affected,
        [18] = Affected,
        [22] = Affected,
        [29] = Affected,
        [6] = Protected,      // 0x2813B (0x28161), shared by 6, 7, 16, 17, 52, 53, 54
        [7] = Protected,
        [16] = Protected,
        [17] = Protected,
        [52] = Protected,
        [53] = Protected,
        [54] = Protected,
        [8] = ColdResistant,  // 0x2817A (0x281A0)
        [10] = Charmed,       // 0x281F5 (0x2827A)
        [14] = Friendly,      // 0x283F0 (0x28449)
        [19] = Shielded,      // 0x284B1 (0x284D7)
        [21] = Asleep,        // 0x28533 (0x28661)
        [23] = Held,          // 0x28670: 0x2C540 itself (0x287DD), spells 23 and 49
        [49] = Held,
        [24] = FireResistant, // 0x28801 (0x28827)
        [25] = Silenced,      // 0x2883A (0x28860)
        [26] = SlowPoison,    // 0x28873 (0x288E6)
        [27] = SnakeCharm,    // 0x28927 (0x289D3)
        [30] = Invisible,     // 0x28A2E (0x28A54), spells 30 and 50
        [50] = Invisible,
        [31] = Knock,         // 0x28A67 (0x28A8D)
        [32] = Duplicated,    // 0x28AA2 (0x28AD1)
        [33] = Weakened,      // 0x28AE4 (0x28B0A)
        [36] = Animated,      // 0x29087: 0x2C540 itself (0x291FF)
        [38] = Blind,         // 0x29275 (0x2929B)
        [40] = Diseased,      // 0x29364 (0x2938A)
        [42] = Praying,       // 0x294EE (0x2952F)
        [44] = BestowCurse,   // 0x2961C (0x29642)
        [45] = Blinking,      // 0x29655 (0x2967B)
        [48] = Hasted,        // 0x298AA → 0x2977C (0x2984A)
        [55] = Slowed,        // 0x29C21 → 0x2977C
        [57] = Speedy,        // 0x29E1A (0x29E54)
        [61] = Paralyzed,     // 0x29FB1 (0x29FD7)
        [63] = InvisibleItem, // 0x2A042 (0x2A068)
        [67] = Reading,       // 0x2A0BA (0x2A0E0)
    };

    /// <summary>The text key a spell's routine passes to 0x2C540, or null (an empty text: no message).</summary>
    public static string? ForSpell(int spell) => BySpell.TryGetValue(spell, out var k) ? k : null;

    /// <summary>The ids above PoR's 67: the string each routine of Curse's table (DS:72BA) pushes for the resolution or the
    /// effect add, read from the routines' code (s228). CoK runs the shared ones on the same ids.</summary>
    private static readonly Dictionary<int, string> ByCotabSpell = new()
    {
        [69] = Protected,        // tpov_00c2:1e74, as 6
        [73] = Affected,         // :4479
        [77] = Affected,         // :1e3a, as 5
        [78] = CotabEntangled,   // :46bb
        [79] = CotabHighlighted, // :4777
        [80] = Invisible,        // :47a4
        [81] = Charmed,          // :47dc
        [82] = CotabConfused,    // :486d
        [84] = CotabTerror,      // :4ae2
        [85] = Protected,        // :4c42
        [86] = CotabClumsy,      // :4df6 (its slowed branch passes Slowed)
        [88] = Protected,        // :4f4e
        [90] = Animated,         // :2e19
        [94] = Held,             // :2444, as 23
        [100] = BestowCurse,     // :371b, as 44
    };

    /// <summary>CoK's 101..107 run routines of lower ids (DS:6E3A): the same lines; 104 has its own, 107 none.</summary>
    private static readonly Dictionary<int, string> ByCokSpell = new()
    {
        [101] = Protected, // tpov_00ba:203e, as 6
        [102] = Silenced,  // :26b2, as 25
        [103] = Affected,  // :2004, as 5
        [105] = Blessed,   // :1efb, as 1
        [106] = Charmed,   // :20f8, as 10
    };

    /// <summary>The line of a spell in Curse, or in CoK (<paramref name="cok"/>); null: none.</summary>
    public static string? ForCotabSpell(int spell, bool cok) =>
        ByCotabSpell.TryGetValue(spell, out var k) || (cok && ByCokSpell.TryGetValue(spell, out k)) ? k : ForSpell(spell);
}
