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
public static class EffectLabels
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
    /// Curse's labels (QoL CHECK s140). Curse keeps PoR's numbers for PoR's spells, but not for everything: 3 is Sticks to
    /// Snakes, 35 Confusion, 0x32 the hot Fire Shield (PoR's rot; docs/re/cotab-spells.md, Cure Disease), 0x39 the
    /// engulf special, and its monster abilities above 53 are numbered anew (68 Feeblemind, 69 Invisibility to Animals,
    /// PoR's paralysing hits). So only what is read is named: an id one of Curse's spells adds (its spell table +0x0A)
    /// keeps PoR's label when it is below 54 and not 3, 35 or 0x32 (the same spell in both), else takes that spell's
    /// name (upper case, cut to 14; offensive spells bad, the rest good); the racial resistances 97 and 107 are PoR's
    /// (cotab-character-format.md "Effect ids"); the Fire Shield's 0x32 (hot), 0x36 (cold) and 0x8F. Every other id
    /// shows as <c>EFFECT nn</c> until Curse's handler table (DS:6FC4) is read <c>[?]</c>.
    /// </summary>
    public static Dictionary<byte, (string Name, EffectKind Kind, bool Resist)> CotabTable(
        IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names)
    {
        var t = new Dictionary<byte, (string, EffectKind, bool)>
        {
            [97] = Table[97],
            [107] = Table[107],
            [0x32] = ("FIRE SHIELD", EffectKind.Good, true),
            [0x36] = ("FIRE SHIELD", EffectKind.Good, true),
            [0x8F] = ("FIRE SHIELD", EffectKind.Good, false),
        };
        foreach (var s in spells ?? [])
        {
            if (s.Effect is <= 0 or > 255 || t.ContainsKey((byte)s.Effect))
                continue;
            byte id = (byte)s.Effect;
            if (id < 54 && id is not 3 and not 35 && Table.TryGetValue(id, out var por))
                t[id] = por;
            else if (names is not null && s.Id >= 1 && s.Id <= names.Count && names[s.Id - 1] is { Length: > 0 } n)
            {
                string label = n.ToUpperInvariant();
                t[id] = (label.Length > 14 ? label[..14] : label, s.Offensive != 0 ? EffectKind.Bad : EffectKind.Good, false);
            }
        }
        return t;
    }

    /// <summary>The label (at most 14 characters) and kind of an effect id; unknown ids: <c>EFFECT nn</c>, neutral.</summary>
    public static (string Name, EffectKind Kind) Of(byte id) =>
        _labels.TryGetValue(id, out var e) ? (e.Name, e.Kind) : ($"EFFECT {id}", EffectKind.Neutral);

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

    /// <summary>Levels lost to energy drain (0x74; 255, as every monster record holds, counts as none).</summary>
    public static int Drained(EclCharacter c) => c[DrainLevels] is var d && d != 255 ? d : 0;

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
        string.Join('/', Enumerable.Range(0, 8).Select(k => (sbyte)c[Levels + k]).Where(l => l > 0));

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
            if (LevelStats.RaceLimitStops(c, cls))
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
            if (GoldBox.Characters.CotabTraining.AtRaceLimit(r, cls, l))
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
            if (GoldBox.Characters.CotabTraining.AtRaceLimit(r, shown, l))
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
            if (LevelStats.RaceLimitStops(copy, cls))
                return l;
        }
        return null;
    }
}
