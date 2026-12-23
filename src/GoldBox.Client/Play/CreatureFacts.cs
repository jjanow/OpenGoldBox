using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>Whether an effect helps or harms the creature that carries it (the info panels' colours).</summary>
public enum EffectKind { Neutral, Good, Bad }

/// <summary>
/// Names for effect ids on the information panels (docs/info-panels.md). <b>Ours, not the program's:</b> the program has
/// no table of effect names (it prints a spell's message when an effect lands and nothing after). Each label says what
/// the id's handler does, from the handler tables in docs/re/spells-effects.md ("Handlers 1–72", "Handlers 73–139");
/// ids not listed show as <c>EFFECT nn</c>. Settled s80 (info-panels.md): 12 is added only by Enlarge, 38 by Strength,
/// spell 59 and the gauntlets (handler 131); 34 is what Cure Disease removes; 57 is mummy rot's second stage (handler
/// 87); 115 halves slashing and piercing weapons (ITEMS byte 7 = 0 or 1), 94 bashing and piercing ones (byte 7 AND
/// 0x81); 50 is mummy rot itself (it blocks the heal routine 0x2C647, renews itself every 10 days with 1 HP, Cure
/// Disease removes it). <see cref="IsResistance"/> marks the ids whose handler halves, cuts or
/// voids damage or keeps effects off (resistances and immunities, shown under their own heading).
/// </summary>
public static partial class EffectLabels
{
    private static readonly Dictionary<byte, (string Name, EffectKind Kind, bool Resist)> Table = new()
    {
        [1] = ("BLESSED", EffectKind.Good, false),
        [2] = ("CURSED", EffectKind.Bad, false),
        [3] = ("+2 VS UNDEAD", EffectKind.Good, false),
        [8] = ("PROT. EVIL", EffectKind.Good, false),
        [9] = ("PROT. GOOD", EffectKind.Good, false),
        [10] = ("RESIST COLD", EffectKind.Good, true),
        [11] = ("CHARMED", EffectKind.Bad, false),
        [12] = ("ENLARGED", EffectKind.Good, false),
        [14] = ("FRIENDS", EffectKind.Good, false),
        [17] = ("SHIELD", EffectKind.Good, true),
        [20] = ("RESIST FIRE", EffectKind.Good, true),
        [21] = ("SILENCED", EffectKind.Bad, false),
        [23] = ("SPIRIT. HAMMER", EffectKind.Good, false),
        [25] = ("INVISIBLE", EffectKind.Good, false),
        [28] = ("MIRROR IMAGES", EffectKind.Good, false),
        [29] = ("DAMAGE -1/4", EffectKind.Good, true),
        [30] = ("COUGHING", EffectKind.Bad, false),
        [31] = ("HELPLESS", EffectKind.Bad, false),
        [32] = ("ANIMATED", EffectKind.Neutral, false),
        [33] = ("BLIND", EffectKind.Bad, false),
        [34] = ("DISEASED", EffectKind.Bad, false),
        [35] = ("SAVE, HIT +1", EffectKind.Good, false),
        [36] = ("BESTOWED CURSE", EffectKind.Bad, false),
        [37] = ("BLINKING", EffectKind.Good, false),
        [38] = ("STRENGTH", EffectKind.Good, false),
        [39] = ("HASTED", EffectKind.Good, false),
        [40] = ("STINKING CLOUD", EffectKind.Neutral, false),
        [41] = ("MISSILE DODGE", EffectKind.Good, true),
        [42] = ("SLOWED", EffectKind.Bad, false),
        [43] = ("STR LOSS", EffectKind.Bad, false),
        [44] = ("HP LOSS", EffectKind.Bad, false),
        [45] = ("PROT. EVIL", EffectKind.Good, false),
        [46] = ("PROT. GOOD", EffectKind.Good, false),
        [49] = ("PRAYER", EffectKind.Neutral, false),
        [50] = ("ROT, NO HEAL", EffectKind.Bad, false),
        [51] = ("SNAKE CHARMED", EffectKind.Bad, false),
        [52] = ("HELD", EffectKind.Bad, false),
        [53] = ("ASLEEP", EffectKind.Bad, false),
        [55] = ("POISONED", EffectKind.Bad, false),
        [56] = ("INVISIBLE", EffectKind.Good, false),
        [57] = ("ROT, CHA LOSS", EffectKind.Bad, false),
        [58] = ("CAN'T MOVE", EffectKind.Bad, false),
        [59] = ("REGENERATES", EffectKind.Good, false),
        [61] = ("FIRE GUARD", EffectKind.Good, true),
        [62] = ("HEALING", EffectKind.Good, false),
        [64] = ("POISON ATTACK", EffectKind.Neutral, false),
        [65] = ("POISON ATTACK", EffectKind.Neutral, false),
        [66] = ("POISON ATTACK", EffectKind.Neutral, false),
        [67] = ("PARALYZE HIT", EffectKind.Neutral, false),
        [68] = ("PARALYZE HIT", EffectKind.Neutral, false),
        [69] = ("PARALYZE HIT", EffectKind.Neutral, false),
        [70] = ("POISON ATTACK", EffectKind.Neutral, false),
        [71] = ("DISPLACED", EffectKind.Good, false),
        [72] = ("BLINKS", EffectKind.Good, false),
        [73] = ("RAKES", EffectKind.Neutral, false),
        [74] = ("HOLDING", EffectKind.Neutral, false),
        [75] = ("DRAINING BLOOD", EffectKind.Neutral, false),
        [76] = ("ATTACHES", EffectKind.Neutral, false),
        [77] = ("GRABS", EffectKind.Neutral, false),
        [78] = ("REVIVES", EffectKind.Good, false),
        [81] = ("FEAR AURA", EffectKind.Neutral, false),
        [82] = ("PARALYZE AURA", EffectKind.Neutral, false),
        [83] = ("STONE GAZE", EffectKind.Neutral, false),
        [84] = ("CHARM GAZE", EffectKind.Neutral, false),
        [85] = ("DRAIN 1 LEVEL", EffectKind.Neutral, false),
        [86] = ("DRAIN 2 LEVELS", EffectKind.Neutral, false),
        [87] = ("ROTTING TOUCH", EffectKind.Neutral, false),
        [88] = ("LIGHTNING BRTH", EffectKind.Neutral, false),
        [90] = ("POISON SV +CON", EffectKind.Good, true),
        [91] = ("NO SHOCK/M.M.", EffectKind.Good, true),
        [93] = ("FIRE HALVED", EffectKind.Good, true),
        [94] = ("BLUNT/STAB 1/2", EffectKind.Good, true),
        [96] = ("NEEDS +WEAPON", EffectKind.Good, true),
        [97] = ("MAGIC SV +CON", EffectKind.Good, true),
        [98] = ("REGENERATES", EffectKind.Good, false),
        [99] = ("REVIVES", EffectKind.Good, false),
        [102] = ("REVIVES", EffectKind.Good, false),
        [104] = ("MISSILE DODGE", EffectKind.Good, true),
        [105] = ("MAGIC RES. 50", EffectKind.Good, true),
        [106] = ("MAGIC RES. 15", EffectKind.Good, true),
        [107] = ("SLEEP/CHARM 90", EffectKind.Good, true),
        [108] = ("NO SLEEP/CHARM", EffectKind.Good, true),
        [109] = ("NO PARALYSIS", EffectKind.Good, true),
        [110] = ("NO COLD", EffectKind.Good, true),
        [111] = ("NO POISON/PARA", EffectKind.Good, true),
        [112] = ("NO FIRE", EffectKind.Good, true),
        [113] = ("FIRE -1/DIE", EffectKind.Good, true),
        [114] = ("SHOCK HALVED", EffectKind.Good, true),
        [115] = ("CUT/PIERCE 1/2", EffectKind.Good, true),
        [116] = ("+WEAPONS 1/2", EffectKind.Good, true),
        [117] = ("HURT BY HOLY W", EffectKind.Bad, false),
        [118] = ("COLD HALVED", EffectKind.Good, true),
        [119] = ("NEEDS +WEAPON", EffectKind.Good, true),
        [120] = ("MISSILE DODGE", EffectKind.Good, true),
        [121] = ("ACID BREATH", EffectKind.Neutral, false),
        [123] = ("NEEDS SILVER/+", EffectKind.Good, true),
        [124] = ("SLEEP/CHARM 30", EffectKind.Good, true),
        [125] = ("NO CHARM ETC.", EffectKind.Good, true),
    };

    /// <summary>The game's labels: PoR's <see cref="Table"/>, or Curse's (<see cref="UseCotab"/>).</summary>
    private static IReadOnlyDictionary<byte, (string Name, EffectKind Kind, bool Resist)> _labels = Table;

    /// <summary>Back to PoR's labels (a PoR game).</summary>
    public static void UsePor() => _labels = Table;

    /// <summary>Curse's labels (<see cref="CotabTable"/>) while a Curse game runs.</summary>
    public static void UseCotab(IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names) =>
        _labels = CotabTable(spells, names);

    /// <summary>
    /// Curse's labels by the routine each id runs (its handler table DS:6FC4, read whole s106 and matched under emulation:
    /// docs/re/cotab-spells.md section 10 "The whole table"; labels s142). Curse does not number its effects as PoR does: where
    /// Curse runs PoR's handler of the same id (SAME or changed layout, constants or a detail) the id keeps PoR's label;
    /// where it runs PoR's routine of another id, that id's label; a new or changed routine gets a label of what it does
    /// (section 10's descriptions); an empty routine whose ability the recalculation sets (Enlarge, Friends, Strength) keeps the
    /// spell's word. Ids nothing names here take the name of the Curse spell that adds them (spell table +0x0A; upper
    /// case, cut to 14; offensive spells bad), else <c>EFFECT nn</c>, as PoR's unnamed ids.
    /// </summary>
    public static Dictionary<byte, (string Name, EffectKind Kind, bool Resist)> CotabTable(
        IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names)
    {
        (string, EffectKind, bool) Por(byte id) => Table[id];
        (string, EffectKind, bool) G(string n, bool resist = false) => (n, EffectKind.Good, resist);
        (string, EffectKind, bool) B(string n) => (n, EffectKind.Bad, false);
        (string, EffectKind, bool) N(string n) => (n, EffectKind.Neutral, false);
        var t = new Dictionary<byte, (string, EffectKind, bool)>
        {
            [0x01] = Por(1), [0x02] = Por(2),
            [0x03] = B("STICKS>SNAKES"),          // new: the snakes take the carrier's attacks and end its actions
            [0x07] = B("FAERIE FIRE"),            // new: AC + 2
            [0x08] = Por(8), [0x09] = Por(9), [0x0A] = Por(10), [0x0B] = Por(11),
            [0x0C] = G("ENLARGED"),               // empty: the recalculation applies it
            [0x0D] = B("SUFFOCATING"),            // new: dies when its count runs out
            [0x0E] = G("FRIENDS"),                // empty: the recalculation applies it
            [0x11] = Por(17),
            [0x14] = Por(20), [0x15] = Por(21), [0x17] = Por(23), [0x19] = Por(25),
            [0x1B] = B("FUMBLING"),               // PoR's routine of 31: the actions end
            [0x1C] = Por(28), [0x1D] = Por(29), [0x1E] = Por(30), [0x1F] = Por(31), [0x20] = Por(32),
            [0x21] = Por(33), [0x22] = Por(34),
            [0x23] = B("CONFUSED"),               // new
            [0x24] = Por(36), [0x25] = Por(37),
            [0x26] = G("STRENGTH"),               // empty: the recalculation applies it
            [0x27] = Por(39), [0x28] = Por(40), [0x29] = Por(41), [0x2A] = Por(42), [0x2B] = Por(43),
            [0x2C] = Por(44), [0x2D] = Por(45), [0x2E] = Por(46), [0x31] = Por(49),
            [0x32] = G("FIRE SHIELD", true),     // new: the hot shield
            [0x33] = Por(31),                     // PoR's 0xFF9A, which ends the actions (PoR's 51 by its spell)
            [0x34] = Por(52), [0x35] = Por(53),
            [0x36] = G("FIRE SHIELD", true),     // new: the cold shield
            [0x38] = Por(56),
            [0x39] = N("ENGULFS"),                // new
            [0x3A] = Por(58), [0x3B] = Por(59),
            [0x3C] = G("NEEDS +3 WEAP.", true), // PoR's 123 routine: +0 or none no damage, below +3 halved
            [0x3D] = Por(61), [0x3E] = Por(62),
            [0x3F] = G("MINOR GLOBE", true),     // new: spells below level 4 stop
            [0x40] = Por(64), [0x41] = Por(65), [0x42] = Por(66), [0x43] = Por(67),
            [0x44] = B("FEEBLEMINDED"),           // new
            [0x45] = G("INVIS. ANIMALS"),         // PoR's 68 routine (Invisibility to Animals)
            [0x46] = Por(70), [0x47] = Por(71), [0x48] = Por(72),
            [0x49] = Por(91),                     // PoR's 91 routine
            [0x4B] = G("+2 VS TYPE 3"),           // new: attack + 2, 3d12 + 4 damage against type 3
            [0x4C] = G("+3 VS TYPE 8"),           // PoR's 3 routine: attack and damage + 3 against type 8
            [0x4D] = B("BERSERK"),                // new
            [0x4E] = Por(78),
            [0x51] = G("DAMAGE 1/2", true),       // new
            [0x52] = G("FIRE/COLD SAVE", true),   // new: a save halves or voids
            [0x53] = Por(83),
            [0x54] = G("SHOCK HEALS", true),      // PoR's 86 routine changed: electricity heals
            [0x55] = G("WEAPON DMG 1", true),  // PoR's 96 routine changed: one weapon kind does 1
            [0x56] = N("ACID SPIT"), [0x57] = N("RAYS"), [0x58] = Por(88), [0x5A] = N("ACID BREATH"),
            [0x5B] = N("CLOUDKILL"),              // new: ends the caster's cloud
            [0x5D] = Por(93), [0x5E] = Por(94),
            [0x60] = N("HUGS"),                   // PoR's 76 routine
            [0x61] = Por(97), [0x62] = Por(98), [0x63] = Por(99), [0x66] = Por(102),
            [0x67] = N("FIRE +1D6"),              // new: damage + 1d6 unless fire-proof
            [0x68] = Por(104), [0x69] = Por(105), [0x6A] = Por(106), [0x6B] = Por(107), [0x6C] = Por(108),
            [0x6D] = Por(109), [0x6E] = Por(110), [0x6F] = Por(111), [0x70] = Por(112), [0x71] = Por(113),
            [0x72] = Por(114), [0x73] = Por(115), [0x74] = Por(116), [0x75] = Por(117), [0x76] = Por(118),
            [0x77] = Por(119), [0x78] = Por(120), [0x79] = Por(121),
            [0x7A] = N("PARALYZE HIT"),           // new: a failed save holds the other
            [0x7B] = N("2D8 DRAIN"),              // PoR's 85 routine changed: 2d8 damage, no save
            [0x7C] = Por(124), [0x7D] = Por(125),
            [0x7E] = N("PARALYZE GAZE"), [0x80] = N("FIRE BREATH"),
            [0x81] = G("NO MAGIC", true),         // new: effects and magic damage do not take
            [0x82] = B("SLAIN BY ARROW"),         // new: one kind of ammunition kills
            [0x83] = N("FIRE BITE"), [0x84] = N("THROWS LIGHTNG"),
            [0x85] = G("NO FEAR/FEEBLE", true),   // new
            [0x86] = G("DAMAGE BONUS"),           // new
            [0x87] = G("NO SHOCK", true),         // new
            [0x88] = B("ENTANGLED"),              // new
            [0x89] = B("BERSERK"),                // new (Confusion's)
            [0x8A] = G("INVISIBLE"),              // PoR's 137 routine changed: adds Invisibility
            [0x8B] = N("CRUSHING"),               // PoR's 75 routine changed: two 2d8 attacks on the held
            [0x8E] = B("FRIGHTENED"),             // new
            [0x8F] = G("FIRE SHIELD"),            // new: burns who hits
            [0x90] = Por(74),                     // PoR's 74 routine
            [0x91] = G("DISPEL EVIL"),            // PoR's 87 routine changed
            [0x92] = G("STRENGTH"),               // empty: the recalculation applies it
        };
        NameBySpell(t, spells, names);
        return t;
    }

    /// <summary>Ids <paramref name="t"/> leaves unnamed take the name of the spell that adds them (spell table +0x0A;
    /// upper case, cut to 14; offensive spells bad); a placeholder name (<c>spell nn</c>, a slot the game leaves
    /// unnamed) names nothing.</summary>
    private static void NameBySpell(Dictionary<byte, (string, EffectKind, bool)> t,
        IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names)
    {
        foreach (var s in spells ?? [])
        {
            if (s.Effect is <= 0 or > 255 || t.ContainsKey((byte)s.Effect))
                continue;
            if (names is not null && s.Id >= 1 && s.Id <= names.Count && names[s.Id - 1] is { Length: > 0 } n
                && !n.StartsWith("spell ", StringComparison.Ordinal))
            {
                string label = n.ToUpperInvariant();
                t[(byte)s.Effect] = (label.Length > 14 ? label[..14] : label, s.Offensive != 0 ? EffectKind.Bad : EffectKind.Good, false);
            }
        }
    }

    /// <summary>CoK's labels (<see cref="CokTable"/>) while a CoK game runs.</summary>
    public static void UseCok(IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names) =>
        _labels = CokTable(spells, names);

    /// <summary>
    /// CoK's labels by the routine each id runs (its handler table DS:6B94 + 4·id, docs/re/cok-effects.md section 2).
    /// CoK numbers its effects its own way: where an id runs Curse's routine of another id (the table's "Curse ids"
    /// column, the first listed), that id's Curse label (<see cref="CotabTable"/>); a routine new in CoK gets a label of
    /// what it does where section 2 says so. Ids neither names take the name of the CoK spell that adds them (spell table
    /// +0x0A), else <c>EFFECT nn</c>. s223: the shipped save's kender carries id 7 (a weapon blow routine, no Curse
    /// partner), which Curse's table and CoK's spell names had shown as a bad FAERIE FIRE.
    /// </summary>
    public static Dictionary<byte, (string Name, EffectKind Kind, bool Resist)> CokTable(
        IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names)
    {
        var curse = CotabTable(null, null);
        (string, EffectKind, bool) G(string n, bool resist = false) => (n, EffectKind.Good, resist);
        (string, EffectKind, bool) N(string n) => (n, EffectKind.Neutral, false);
        // CoK id -> the Curse id whose routine it runs (section 2's "Curse ids", the first listed)
        var partner = new Dictionary<byte, byte>
        {
            [1] = 1, [2] = 2, [3] = 3, [6] = 128, [8] = 8, [9] = 9, [10] = 10, [11] = 11, [12] = 12, [14] = 14,
            [15] = 15, [16] = 16, [17] = 17, [18] = 124, [20] = 20, [21] = 21, [22] = 22, [23] = 23, [25] = 25,
            [26] = 26, [27] = 27, [28] = 28, [29] = 29, [30] = 30, [31] = 27, [33] = 33, [34] = 34, [35] = 35,
            [36] = 36, [37] = 37, [38] = 12, [39] = 39, [40] = 40, [41] = 41, [42] = 42, [43] = 43, [44] = 44,
            [45] = 8, [46] = 9, [47] = 48, [49] = 49, [50] = 50, [51] = 27, [52] = 27, [53] = 27, [54] = 54,
            [55] = 55, [56] = 56, [57] = 58, [59] = 59, [61] = 61, [62] = 62, [63] = 63, [64] = 65, [65] = 66,
            [69] = 70, [73] = 73, [74] = 74, [75] = 75, [77] = 77, [78] = 86, [80] = 91, [81] = 78, [83] = 128,
            [85] = 88, [86] = 79, [87] = 80, [88] = 67, [89] = 89, [90] = 90, [91] = 93, [93] = 94, [94] = 97,
            [95] = 107, [96] = 108, [97] = 109, [98] = 110, [99] = 111, [100] = 115, [101] = 117, [102] = 118,
            [103] = 119, [104] = 128, [105] = 134, [106] = 136, [107] = 137, [108] = 138, [110] = 141, [111] = 142,
            [112] = 143, [113] = 5, [114] = 4, [115] = 18, [120] = 147,
        };
        var t = new Dictionary<byte, (string, EffectKind, bool)>();
        foreach (var (id, c) in partner)
            if (curse.TryGetValue(c, out var l))
                t[id] = l;
        // routines new in CoK, by section 2's descriptions. 7 is the kenders' weapon blow (tpov_0065:0208: next to the
        // other 1d6 + Strength, else 1d4 + 1 + Dexterity), carried for good; CoK's spell table also gives 7 as Faerie
        // Fire's effect (spell 79, offensive), which would show the kender as cursed; that spell's routine tpov_00ba:42de is empty, so nothing adds 7 but the kender's own.
        t[7] = N("WEAPON BLOW");
        t[4] = N("BLINDS/BOLTS");
        t[67] = N("DISARMS");
        t[70] = N("ACID POOL");
        t[71] = G("SPELL TURNING", true);
        t[72] = N("TERRIFIES");
        t[76] = N("GATES IN");
        t[79] = N("STENCH");
        t[82] = N("FRIGHTENS");
        t[84] = N("POISON BREATH");
        NameBySpell(t, spells, names);
        return t;
    }

    /// <summary>SotSB's labels (<see cref="SotsbTable"/>) while a SotSB game runs.</summary>
    public static void UseSotsb(IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names) =>
        _labels = SotsbTable(spells, names);

    /// <summary>
    /// SotSB's labels by the routine each id runs: its handler table DS:87E6 + 4·id (ids 1..113 and 120,
    /// docs/re/sotsb-party.md section 6), every routine read and matched under emulation (<c>EffectHandlers.Sotsb*.cs</c>).
    /// SotSB numbers its effects its own way (from about 0x3E on, and at 0x0D, an id's routine is not Curse's of that
    /// number). Where SotSB runs PoR's (or Curse's) routine of the same id, that id's label; otherwise a label of what
    /// the routine does. Empty routines (<c>EffectHandlers.SotsbEmptyHandlers</c>: Enlarge, Friends, Strength, the
    /// detections …) are not named here: they take the name of the SotSB spell that adds them (spell table +0x0A), else
    /// <c>EFFECT nn</c>. The creature-type flag bits the routines test (record 0x15D / 0x15E) are named by the creatures
    /// that carry them (MON1CHA) and the Rule Book's racial and spell text (docs/info-panels.md). Routine addresses are
    /// in unit <c>tpov_00a4</c>.
    /// </summary>
    public static Dictionary<byte, (string Name, EffectKind Kind, bool Resist)> SotsbTable(
        IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names)
    {
        (string, EffectKind, bool) Por(byte id) => Table[id];
        (string, EffectKind, bool) G(string n, bool resist = false) => (n, EffectKind.Good, resist);
        (string, EffectKind, bool) B(string n) => (n, EffectKind.Bad, false);
        (string, EffectKind, bool) N(string n) => (n, EffectKind.Neutral, false);
        var t = new Dictionary<byte, (string, EffectKind, bool)>
        {
            [0x01] = Por(1), [0x02] = Por(2),     // :02a9 / :02c1, PoR's 1 and 2
            [0x03] = B("STICKS>SNAKES"),          // :02ff: counts down by the attacks, the actions end (Curse's 3)
            [0x04] = G("SUMMONED HIT-7"),         // :0394: an attacker with 0x15D bit 0 (summoned): attack - 7 (Dispel Evil's AC 7)
            [0x06] = G("NO SHOCK", true),         // :03b7: electricity does nothing
            [0x07] = G("+1 MAN GIANTS"),          // :03d6: the gnome's, vs 0x15E bit 2 (man-sized giant class: the bugbear)
            [0x08] = Por(8), [0x09] = Por(9),     // :0413 / :0450, PoR's 8 / 9
            [0x0A] = Por(10), [0x0B] = Por(11),   // :048d resist cold; :04b8 Charm (PoR's 11)
            [0x0D] = G("SAVE+1 HIT-1"),           // :05ac (new): save + 1 unless magic, attack - 1
            [0x0F] = B("POISON 1 HP"),            // :05d5: 1 point of damage every 10 minutes
            [0x11] = Por(17),                     // :0665 Shield
            [0x12] = Por(124),                    // :069e: Charm and Sleep fail 30 in 100
            [0x14] = Por(20), [0x15] = Por(21),   // :06ca resist fire; :06f5 Silence
            [0x16] = G("SLOW POISON"),            // :077a (PoR's 22)
            [0x17] = Por(23),                     // Spiritual Hammer
            [0x19] = Por(25),                     // :0a03: unseen without Detect Invisibility (0x18)
            [0x1A] = G("+1 MAN GIANTS"),          // :0a38: the dwarf's, vs 0x15D bit 7 (no MON1CHA creature has it)
            [0x1B] = B("FUMBLING"),               // :0274: the combat record cleared, the actions end
            [0x1C] = Por(28), [0x1D] = Por(29),   // :0a83 mirror images; :0b5d damage - 1/4
            [0x1E] = Por(30),                     // :0b8f: Stinking Cloud's coughing
            [0x1F] = Por(31),                     // :0274: the combat record cleared
            [0x20] = G("DISPEL EVIL"),            // :0c8b: a creature of type 1 failing its save is gone
            [0x21] = Por(33), [0x22] = Por(34),   // :0d51 blind; :0d82 disease (0x2B and 0x2C)
            [0x23] = B("CONFUSED"),               // :0ded (Curse's 0x23)
            [0x24] = Por(36), [0x25] = Por(37),   // :0fb9 attack and save - 4; :0fd2 blink
            [0x27] = Por(39),                     // :1002 Haste
            [0x28] = Por(40),                     // :1096: the cloud of DS:8D91 ends
            [0x29] = Por(41),                     // :13e5: missiles of plus 0 dodged
            [0x2A] = Por(42), [0x2B] = Por(43), [0x2C] = Por(44), // :1429 slowed; :145f Strength loss; :14f4 HP loss
            [0x2D] = Por(45), [0x2E] = Por(46),   // :0413 / :0450 again (the auras)
            [0x2F] = G("GIANTS HIT -4"), [0x30] = G("GIANTS HIT -4"), // :159e dwarf, 0x15D bit 2; :15c3 gnome, bit 5
            [0x31] = Por(49),                     // :15e8 Prayer
            [0x32] = G("FIRE SHIELD", true),      // :163d (Curse's 50)
            [0x33] = Por(51), [0x34] = Por(52), [0x35] = Por(53), // :0274: the combat record cleared
            [0x36] = G("FIRE SHIELD", true),      // :1678 (Curse's 54)
            [0x37] = Por(55),                     // empty; 0x16 and the gazes :1a67 read it as poisoned
            [0x38] = G("INVISIBLE"),              // :16bc: invisibility for a minute
            [0x39] = G("NO SPELLS < 5", true),    // :1708
            [0x3A] = N("STONE GAZE"),             // :1762
            [0x3C] = G("NEEDS +3 WEAP.", true),   // :1930: below +3 no damage
            [0x3D] = Por(61),                     // :1974 (PoR's 61)
            [0x3E] = Por(59),                     // :19d7: 1 HP every hour
            [0x3F] = G("MINOR GLOBE", true),      // :1a2c (Curse's)
            [0x40] = Por(64),                     // :1b49 → :1a67: "is poisoned" (0x37), then killed
            [0x41] = N("STONING"),                // :1b79: the other creature failing its save is stone
            [0x42] = N("SWALLOWS"),               // :1c26
            [0x43] = N("FIRE BREATH"),            // :2094: fire, 8 points
            [0x44] = B("FEEBLEMINDED"),           // :21bc
            [0x45] = G("INVIS. ANIMALS"),         // :2284
            [0x46] = N("CONFUSE GAZE"),           // :22e4
            [0x47] = B("AC -2"), [0x4A] = G("AC +2"), // :240f / :2465
            [0x49] = G("NO ELEMENT 32", true),    // :2444: element 0x20 does nothing
            [0x4B] = N("6D6 V SUMMONED"),         // :2497: vs 0x15D bit 0
            [0x4D] = B("BERSERK"),                // :250d
            [0x4E] = G("SAVE +1"),                // :2674 (new)
            [0x4F] = G("HEALED BY FIRE", true),   // :2689: fire and magic heal, electricity slows
            [0x50] = N("FIRE BREATH"),            // :278c
            [0x51] = N("SPITS ACID"),             // :28bc
            [0x52] = N("HOLDS LOW LVL"),          // :2a36: the other side's highest level below 5 held
            [0x53] = N("COLD BREATH"),            // tpov_0113:61ae 'S'
            [0x56] = Por(64),                     // :2b56 → :1a67 (as 0x40)
            [0x58] = N("PARALYZE HIT"),           // :2b73
            [0x59] = N("NO EFFECT"),              // :2b94: 0xFF into the to-hit cell DS:87DF at the first action, rolled again before any read
            [0x5A] = G("IMMUNE BLUNT", true),     // :2be7: a weapon whose ITEMS byte 7 (weapon kind) has bit 7, the blunt ones, does no damage (the giant slug; s170)
            [0x5B] = N("CLOUDKILL"),              // :2c4e: the cloud of DS:8D95 ends
            [0x5C] = G("NO HOLD", true),          // :2eb6: 0x6F does not take
            [0x5D] = G("NO FIRE", true),          // :2ece
            [0x5E] = G("SAVE +CON", true),        // :2eef (new): save + 1..5 by Constitution
            [0x5F] = Por(107), [0x60] = Por(108), // :2f77 / :2fa5
            [0x61] = Por(97),                     // :2fc4 (Curse's 0x61)
            [0x62] = G("NO COLD", true),          // :3045
            [0x63] = Por(111),                    // :3066: 0x37 (poisoned) and 0x34 (held) do not take
            [0x64] = N("DELAYED BLAST"),          // :30b1
            [0x67] = G("NEEDS +1 WEAP.", true),   // :3553
            [0x68] = N("FIRE BREATH"),            // tpov_0113:61ae 'h'
            [0x69] = N("+LVL VS GIANTS"),         // :35b2: the ranger's, vs 0x15D bit 3 (giant class)
            [0x6A] = B("STUNNED"),                // :3619: the combat record cleared (Power Word Stun)
            [0x6B] = B("BERSERK"),                // :3637
            [0x6C] = G("INVISIBLE"),              // :3757
            [0x6E] = N("PALADIN CURES"),          // :3784: its removal sets the day's cures
            [0x6F] = Por(52),                     // :37d5: the hold of 0x52 / 0x23
            [0x70] = G("FIRE SHIELD"),            // :3826: who hits takes twice the damage
            [0x71] = G("GIANT STRENGTH"),         // :38bd: spell 59's (Strength 21), the gains-giant-strength line
            [0x78] = N("ITEM EFFECT"),            // :3908
        };
        NameBySpell(t, spells, names);
        return t;
    }

    /// <summary>Pools of Darkness's labels (<see cref="PodTable"/>) while a PoD game runs.</summary>
    public static void UsePod(IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names) =>
        _labels = PodTable(spells, names);

    /// <summary>
    /// PoD's labels by the routine each id runs (docs/re/pod-effects.md, <c>PodEffects.Handlers*.cs</c>,
    /// <c>EffectHandlers.PodSpellUnit.cs</c>, <c>PodRays</c>). PoD keeps SotSB's numbers for most ids, so those keep SotSB's
    /// label; the ids below run another routine in PoD. Ids neither names take the name of the PoD spell that adds them.
    /// </summary>
    public static Dictionary<byte, (string Name, EffectKind Kind, bool Resist)> PodTable(
        IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names)
    {
        (string, EffectKind, bool) G(string n, bool resist = false) => (n, EffectKind.Good, resist);
        (string, EffectKind, bool) B(string n) => (n, EffectKind.Bad, false);
        (string, EffectKind, bool) N(string n) => (n, EffectKind.Neutral, false);
        var t = SotsbTable(null, null); // SotSB's own labels only, no spell names
        foreach (var (id, label) in new Dictionary<byte, (string, EffectKind, bool)>
        {
            [0x28] = G("NO SPELLS < 8", true),    // :0ed5
            [0x42] = G("CUT/PIERCE 1/2", true),   // :17f2: weapon kinds 0 and 1 halved
            [0x43] = G("BLUNT 1/2", true),        // :1841: weapon kind bit 7 halved
            [0x49] = G("NO ACID", true),          // :1b81: element 0x20
            [0x4A] = N("NO EFFECT"),              // :1ba0: a local word doubled, nothing kept
            [0x4C] = G("NO DISEASE", true),       // :1c1f: 0x22 does not take
            [0x50] = G("+1/+2 WEAP 1/2", true),   // :1ec3: a weapon below +3 halved
            [0x51] = G("BELOW +4 1/2", true),     // :1f06
            [0x52] = B("SLAIN BY ARROW"),         // :1f52: item type 0x4A kills
            [0x53] = N("FIRE BREATH"),            // tpov_00bb:6874
            [0x54] = N("FIRE BREATH"),
            [0x55] = N("COLD BREATH"),
            [0x56] = N("POISON ATTACK"),          // :1fa3: save - 2
            [0x5A] = N("POISON BREATH"),          // tpov_00bb:652d
            [0x5B] = N("THROWS LIGHTNG"),         // tpov_00bb:6728
            [0x60] = N("ACID BREATH"),            // tpov_00bb:6874
            [0x63] = N("4 OR 8 ATTACKS"),         // :21cc
            [0x64] = N("FEAR AURA"),              // :2209
            [0x65] = N("DRAIN 1 LEVEL"),          // :2827
            [0x66] = N("DRAIN 2 LEVELS"),         // :284f
            [0x68] = N("4D6 FIRE HIT"),           // :2885
            [0x6C] = N("2D6 FIRE HIT"),           // :2a92
            [0x73] = N("BEHEADS"),                // :2e7e "is beheaded"
            [0x74] = G("GIANT BLOWS"),            // :2ee2: 4 + Strength bonus + a die by the weapon kind
            [0x75] = N("EYE RAYS"),               // tpov_00a1:4c33
            [0x76] = B("AC -4"),                  // :30df
            [0x77] = G("FIRE WARD", true),        // :30fe: takes 12 points of fire a count
            [0x78] = B("AFRAID"),                 // :319d: attack and damage - 2 (0x64 adds it)
            [0x79] = N("2D6 FIRE HIT"),           // :31bc
            [0x7A] = G("AC +4"),                  // :3221
            [0x7B] = G("MIND SHIELD", true),      // :3240: no charm, confusion, hold, feeblemind
            [0x7C] = N("SPELL ATTACK"),           // tpov_00bb:6b64
            [0x7D] = G("NEEDS +2 WEAP.", true),   // :326a
            [0x7E] = G("SAVES VS GAZE", true),    // :3278: element 0x10 always saved against
            [0x7F] = N("ITEM EFFECT"),            // :3294
        })
            t[id] = label;
        NameBySpell(t, spells, names);
        return t;
    }

    /// <summary>The label (at most 14 characters) and kind of an effect id; unknown ids: <c>EFFECT nn</c>, neutral.</summary>
    public static (string Name, EffectKind Kind) Of(byte id) =>
        _labels.TryGetValue(id, out var e) ? (e.Name, e.Kind) : ($"EFFECT {id}", EffectKind.Neutral);

    /// <summary>Whether <paramref name="id"/> is a resistance in the label table <paramref name="t"/> (tests).</summary>
    public static bool IsResistanceIn(IReadOnlyDictionary<byte, (string Name, EffectKind Kind, bool Resist)> t, byte id) =>
        t.TryGetValue(id, out var e) && e.Resist;

    /// <summary>The id is a resistance or immunity (its handler halves, cuts or voids damage, or keeps effects off).</summary>
    public static bool IsResistance(byte id) => _labels.TryGetValue(id, out var e) && e.Resist;

    /// <summary>
    /// The good and bad effects a creature carries, for the HUD's counts: neutral ones and resistances (the race's and a
    /// monster's lasting traits, as a dwarf's saving-throw bonuses) are not counted; the pages list them all.
    /// </summary>
    public static (int Good, int Bad) Count(EclCharacter c)
    {
        int good = 0, bad = 0;
        foreach (var e in c.Effects)
            if (e.Length > 0 && !IsResistance(e[0]))
                switch (Of(e[0]).Kind)
                {
                    case EffectKind.Good: good++; break;
                    case EffectKind.Bad: bad++; break;
                }
        return (good, bad);
    }
}

/// <summary>
/// What the info panels show of a creature: its record's bytes as they are now (docs/re/character-format.md), read
/// only. Nothing here calls a rule of the fight, a handler or the stat recalculation (they draw random numbers or write
/// the record): AC and THAC0 are the derived bytes the program last computed, saves the record's base targets.
/// </summary>
public static class CreatureFacts
{
    public static readonly CreatureRef Hp = FightRules.Hp, HpMax = FightRules.HpMax, Status = FightRules.Status,
        InPlay = FightRules.InPlay, Hostile = FightRules.Hostile, Thac0 = FightRules.Thac0, Ac = FightRules.Ac,
        AcRear = FightRules.AcRear, Movement = FightRules.Movement, Abilities = CreatureField.Abilities,
        ExceptionalStrength = CreatureField.StrengthExceptional, Race = CreatureField.Race, Class = CreatureField.Class,
        Saves = CreatureField.Saves, SaveBonus = CreatureField.SaveBonus, HitDice = CreatureField.LevelHighest,
        DrainLevels = CreatureField.DrainLevels, Npc = CreatureField.Npc, Levels = CreatureField.Levels,
        Xp = CreatureField.Experience, AttacksBase = CreatureField.BaseAttacks, DamageDice = CreatureField.Dice,
        DamageSides = CreatureField.Sides, DamageBonus = CreatureField.DamageBonus;

    /// <summary>Effect id of Hold Person and the paralysing attacks (handler 52; START 0x1713's helpless list).</summary>
    public const byte HeldEffect = 0x34;

    /// <summary>Effect id of Sleep (handler 53).</summary>
    public const byte AsleepEffect = 0x35;

    /// <summary>A 60 − x byte (AC, THAC0) as the number the player reads: "5", "-2".</summary>
    public static string SixtyMinus(byte b) => (60 - b).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A signed byte as "+n" / "-n" / "+0".</summary>
    public static string Signed(int v) => (v < 0 ? "-" : "+") + Math.Abs(v).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The save targets (paralysation/poison/death, petrification/polymorph, rod/staff/wand, breath, spell).</summary>
    public static int[] SaveTargets(EclCharacter c) => [.. Enumerable.Range(0, 5).Select(i => (int)c[Saves + i])];

    /// <summary>Not a player character (record 0x84 bit 7): a monster or an NPC.</summary>
    public static bool IsNpc(EclCharacter c) => (c[Npc] & 0x80) != 0;

    /// <summary>Levels lost to energy drain (0x74; 255, as every monster record holds, counts as none). PoD keeps each class's
    /// level before the drain instead (0x15F + class, <see cref="PodRestoration.Drained"/>).</summary>
    public static int Drained(EclCharacter c) =>
        PartyTools.IsPod(c) ? Enumerable.Range(0, 7).Sum(k => Math.Max(0, c.Record[0x15F + k] - c.Record[0x151 + k]))
        // Death Knights keeps the levels before a drain (record 0x4D, tpov_0068:14c7), in place of a count
        : c.Layout == GoldBox.Core.Ecl.CreatureLayout.Dkk ? Enumerable.Range(0, 8).Sum(k => Math.Max(0, c.Record[0x4D + k] - c.Record[0x45 + k]))
        // The Dark Queen too (record 0x9E beside 0xA5): the layout names both
        : c.Layout == GoldBox.Core.Ecl.CreatureLayout.Dqk ? Enumerable.Range(0, 7).Sum(k => Math.Max(0, c[GoldBox.Core.Ecl.CreatureField.LevelsHighest + k] - c[Levels + k]))
        : c[DrainLevels] is var d && d != 255 ? d : 0;

    /// <summary>Strength as the sheet writes it: "18(00)" with exceptional strength 100, "18(76)", or the number.</summary>
    public static string StrengthText(EclCharacter c)
    {
        int s = c[Abilities], e = c[ExceptionalStrength];
        return s == 18 && e > 0 ? $"18({(e == 100 ? 0 : e):00})" : s.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>The one-letter mark of the overview: H held, S asleep, ! another helpless effect, or a space.</summary>
    public static char Mark(EclCharacter c) =>
        c.HasEffect(HeldEffect) ? 'H' : c.HasEffect(AsleepEffect) ? 'S' : FightRules.IsHelpless(c) ? '!' : ' ';

    /// <summary>The class levels above 0 joined by "/" (as the sheet's level line), or "" for none.</summary>
    public static string LevelsText(EclCharacter c) =>
        // the layout's class count: PoR and Curse 8, SotSB 7 (0x111..0x117; the page crashed on SotSB before s160)
        string.Join('/', Enumerable.Range(0, c.Layout?.Count(CreatureField.Levels) ?? 8).Select(k => (sbyte)c[Levels + k]).Where(l => l > 0));

    public static int Experience(EclCharacter c) => c[Xp] | c[Xp + 1] << 8 | c[Xp + 2] << 16 | c[Xp + 3] << 24;
}

/// <summary>A party member's next level: the experience still needed, whether a race limit or the table's end stops it.</summary>
/// <param name="Needed">Experience still needed for the class nearest its next level (≤ 0: enough to train); null when
/// no class can rise (every one at its race limit or past the table's last level).</param>
/// <param name="Class">That class (0–7), or the first class with a level when none can rise; −1 without levels.</param>
/// <param name="Level">That class's level now.</param>
/// <param name="Limit">The race's limit for that class (START 0x3AF7 with the member's Strength), or null for none.</param>
public readonly record struct NextLevel(int? Needed, int Class, int Level, int? Limit)
{
    /// <summary>
    /// Read from the record and the program's experience table (DS:409B, <see cref="TrainingTables.Threshold"/>) and race
    /// limits (<see cref="LevelStats.RaceLimitStops"/>, tried on a copy of the record). Read only: unlike the hall's
    /// check (<see cref="TrainingHall.Check"/>, which caps the experience it finds) nothing is written.
    /// </summary>
    public static NextLevel Of(EclCharacter c, TrainingTables t)
    {
        int xp = CreatureFacts.Experience(c);
        int? best = null;
        int bestClass = -1, firstClass = -1;
        for (int cls = 0; cls < 8; cls++)
        {
            int l = (sbyte)c[CreatureFacts.Levels + cls];
            if (l <= 0)
                continue;
            if (firstClass < 0)
                firstClass = cls;
            if (RaceLimitCheat.Stops(LevelStats.RaceLimitStops(c, cls)))
                continue;
            int next = t.Threshold(cls, l + 1);
            if (next <= 0)
                continue;
            if (best is null || next - xp < best)
            {
                best = next - xp;
                bestClass = cls;
            }
        }
        int shown = bestClass >= 0 ? bestClass : firstClass;
        if (shown < 0)
            return new(null, -1, 0, null);
        int level = (sbyte)c[CreatureFacts.Levels + shown];
        return new(best, shown, level, LimitOf(c, shown));
    }

    /// <summary>
    /// Curse's next level, by the hall's own test (<see cref="GoldBox.Characters.CotabTraining.Trainable"/>,
    /// <c>tpov_00a7:4d07</c>): a held class not at its race limit (<see cref="GoldBox.Characters.CotabTraining.AtRaceLimit"/>)
    /// whose next level's experience (DS:4293, <see cref="GoldBox.Characters.CotabTraining.XpFor"/>) is above 0. The
    /// limit shown is the lowest level from the current one up at which Curse's limits stop the class. Read only.
    /// </summary>
    public static NextLevel OfCotab(EclCharacter c, GoldBox.Characters.CotabProgram ds)
    {
        var r = c.Record;
        long xp = GoldBox.Characters.CotabTraining.Xp(r);
        long? best = null;
        int bestClass = -1, firstClass = -1;
        for (int cls = 0; cls < 8; cls++)
        {
            int l = (sbyte)c[CreatureFacts.Levels + cls];
            if (l <= 0)
                continue;
            if (firstClass < 0)
                firstClass = cls;
            if (RaceLimitCheat.Stops(GoldBox.Characters.CotabTraining.AtRaceLimit(r, cls, l)))
                continue;
            long next = GoldBox.Characters.CotabTraining.XpFor(ds, cls, l + 1);
            if (next <= 0)
                continue;
            if (best is null || next - xp < best)
            {
                best = next - xp;
                bestClass = cls;
            }
        }
        int shown = bestClass >= 0 ? bestClass : firstClass;
        if (shown < 0)
            return new(null, -1, 0, null);
        int level = (sbyte)c[CreatureFacts.Levels + shown];
        int? limit = null;
        for (int l = Math.Max(1, level); l <= 20 && limit is null; l++)
            if (RaceLimitCheat.Stops(GoldBox.Characters.CotabTraining.AtRaceLimit(r, shown, l)))
                limit = l;
        return new(best is { } b ? (int)Math.Clamp(b, int.MinValue, int.MaxValue) : null, shown, level, limit);
    }

    /// <summary>
    /// SotSB's next level, by its hall's own test (<see cref="GoldBox.Core.Game.SotsbTraining.Check"/>,
    /// <c>tpov_00ef:4a8e</c>): a held class (0..6, levels 0x111) not at its race limit
    /// (<see cref="GoldBox.Core.Game.SotsbTraining.AtRaceLimit"/>, exact level tests as the program) whose next level's
    /// experience (DS:5064 + 0xBB·class, <see cref="GoldBox.Core.Game.SotsbTraining.ExperienceFor"/>) is above 0, against
    /// the record's experience 0x12C. The limit shown is the lowest level from the current one up at which SotSB's limits
    /// stop the class. Read only (the hall's experience cut is not made).
    /// </summary>
    public static NextLevel OfSotsb(EclCharacter c, GoldBox.Core.Game.SotsbTraining t)
    {
        var r = c.Record;
        long xp = r[0x12C] | r[0x12D] << 8 | r[0x12E] << 16 | r[0x12F] << 24;
        long? best = null;
        int bestClass = -1, firstClass = -1;
        for (int cls = 0; cls < 7; cls++)
        {
            int l = (sbyte)r[0x111 + cls];
            if (l <= 0)
                continue;
            if (firstClass < 0)
                firstClass = cls;
            if (RaceLimitCheat.Stops(GoldBox.Core.Game.SotsbTraining.AtRaceLimit(r, cls, (byte)l)))
                continue;
            long next = t.ExperienceFor(cls, (sbyte)(byte)(l + 1));
            if (next <= 0)
                continue;
            if (best is null || next - xp < best)
            {
                best = next - xp;
                bestClass = cls;
            }
        }
        int shown = bestClass >= 0 ? bestClass : firstClass;
        if (shown < 0)
            return new(null, -1, 0, null);
        int level = (sbyte)r[0x111 + shown];
        int? limit = null;
        for (int l = Math.Max(1, level); l <= 20 && limit is null; l++)
            if (RaceLimitCheat.Stops(GoldBox.Core.Game.SotsbTraining.AtRaceLimit(r, shown, (byte)l)))
                limit = l;
        return new(best is { } b ? (int)Math.Clamp(b, int.MinValue, int.MaxValue) : null, shown, level, limit);
    }

    /// <summary>
    /// PoD's next level, by its hall's own test (<see cref="PodTraining.Check"/>, <c>tpov_0075:4638</c>): a held class (0..6)
    /// not at its limit (<see cref="PodTraining.AtRaceLimit"/>: the demi-human limits, level 40 for all) whose next level's
    /// experience is <see cref="PodTraining.ExperienceFor"/>. The limit shown is a demi-human's; level 40 alone is none.
    /// Read only.
    /// </summary>
    public static NextLevel OfPod(EclCharacter c, PodTraining t)
    {
        var r = c.Record;
        long xp = CreatureFacts.Experience(c);
        long? best = null;
        int bestClass = -1, firstClass = -1;
        for (int cls = 0; cls < 7; cls++)
        {
            byte l = c[CreatureFacts.Levels + cls];
            if (l == 0)
                continue;
            if (firstClass < 0)
                firstClass = cls;
            if (t.Limited(r, cls, l))
                continue;
            long next = t.ExperienceFor(r, cls, (byte)(l + 1));
            if (best is null || next - xp < best)
                (best, bestClass) = (next - xp, cls);
        }
        int shown = bestClass >= 0 ? bestClass : firstClass;
        if (shown < 0)
            return new(null, -1, 0, null);
        int level = c[CreatureFacts.Levels + shown];
        int? limit = null;
        for (int l = Math.Max(1, level); l < PodTraining.TopLevel && limit is null; l++)
            if (t.Limited(r, shown, (byte)l))
                limit = l;
        return new(best is { } b ? (int)Math.Clamp(b, int.MinValue, int.MaxValue) : null, shown, level, limit);
    }

    /// <summary>
    /// Champions' and Death Knights' next level by the hall's own test (<see cref="CokTraining.NextNeed"/>). The limit shown is
    /// the race's, below the top level 18; the top level alone is none. Read only.
    /// </summary>
    public static NextLevel OfKrynn(EclCharacter c, CokTraining t)
    {
        KrynnRecord r = c.Record;
        long? best = null;
        int bestClass = -1, firstClass = -1;
        for (int cls = 0; cls < 8; cls++)
        {
            int l = (sbyte)c[CreatureFacts.Levels + cls];
            if (l <= 0)
                continue;
            if (firstClass < 0)
                firstClass = cls;
            if (t.NextNeed(r, cls, l) is { } next && (best is null || (long)next - r.Xp < best))
                (best, bestClass) = ((long)next - r.Xp, cls);
        }
        int shown = bestClass >= 0 ? bestClass : firstClass;
        if (shown < 0)
            return new(null, -1, 0, null);
        int level = (sbyte)c[CreatureFacts.Levels + shown];
        int? limit = null;
        for (int l = Math.Max(1, level); l < CokTraining.TopLevel && limit is null; l++)
            if (t.AtLimit(r, shown, l))
                limit = l;
        return new(best is { } b ? (int)Math.Clamp(b, int.MinValue, int.MaxValue) : null, shown, level, limit);
    }

    /// <summary>The lowest level from the current one up at which the race limit stops the class (on a copy), or null.</summary>
    public static int? LimitOf(EclCharacter c, int cls)
    {
        int level = (sbyte)c[CreatureFacts.Levels + cls];
        var copy = new EclCharacter((byte[])c.Record.Clone(), c.Record.Length);
        for (int l = Math.Max(1, level); l <= 20; l++)
        {
            copy[CreatureFacts.Levels + cls] = (byte)l;
            if (RaceLimitCheat.Stops(LevelStats.RaceLimitStops(copy, cls)))
                return l;
        }
        return null;
    }
}
