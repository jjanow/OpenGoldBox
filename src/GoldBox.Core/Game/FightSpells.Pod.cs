using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Pools of Darkness v1.10's spells (docs/re/pod-spells.md): the spell unit tpov_00bb of its GAME.OVR. The castable test
// tpov_00bb:0000, the casting level tpov_00ec:2d90, range :0d5b, duration :0e1d, the class level tpov_0102:1276 with
// its old-class test tpov_0102:0c12 / :0ba1, the dice tpov_00e2:1374 and the routine table DS:AB3E + 4·id built by
// tpov_00bb:6dfb. Its spell table is DS:651A + 16·id, ids 1..126; the casting class byte (field 0) is Curse's
// numbering again: 0 cleric, 1 druid, 2 magic-user, 3 item power. The record is PoD's 510 bytes
// (CreatureLayout.Pod): levels 0x151 + class, old levels 0x158 + class (cleric, druid, fighter, paladin, ranger,
// magic-user, thief), race 0xAD (5 = human), level at the class change 0x139.
public sealed partial class FightSpells
{
    /// <summary>PoD's spells (set by the PoD kit and the PoD camp): the PoD castable test, casting level, range,
    /// duration and routine table.</summary>
    public bool Pod { get => _pod || Dqk; init => _pod = value; }

    private readonly bool _pod;

    /// <summary>PoD's last spell id (the builder tpov_00bb:6dfb and the lists loop 1..0x7E).</summary>
    public const int PodLastId = 0x7E;

    /// <summary>PoD's record offsets of the class levels and the old ones (index = class 0..6).</summary>
    public const int PodLevels = 0x151, PodLevelsOld = 0x158;

    /// <summary>PoD: the readied body armour pointer (record 0x1AB + 4·2: 0x1B3 / 0x1B5) the magic-user test reads.</summary>
    public const int PodBodyArmour = 0x1B3;

    /// <summary>
    /// PoD tpov_0102:0c12(creature): 1 when the level at the class change (record 0x139) is below
    /// <c>tpov_0102:0ba1</c>'s level (unsigned bytes), else 0. <c>:0ba1</c>: for a human (race 0xAD = 5) the first
    /// non-zero level of 0x151..0x156 (0x157, the thief's, when all six are 0), for another race 0.
    /// </summary>
    public static int PodSecondClassActive(EclCharacter c)
    {
        byte level = 0;
        if (c.Pools.IsHuman)
        {
            int i = 0;
            while (i < 6 && c.Pools[PodLevels + i] == 0)
                i++;
            level = c.Pools[PodLevels + i];
        }
        return c.Pools[0x139] < level ? 1 : 0;
    }

    /// <summary>
    /// PoD tpov_0102:1276(class, creature): the level of class <paramref name="k"/> (record 0x151 + k), or the old one
    /// (0x158 + k) when it is higher (unsigned) and <see cref="PodSecondClassActive"/> holds.
    /// </summary>
    public static byte PodClassLevel(EclCharacter c, int k)
    {
        if (ReferenceEquals(c.Layout, CreatureLayout.Dqk))
            return c[CreatureField.Levels + k]; // Dark Queen 0x0BE14: the present class alone
        byte now = c.Pools[PodLevels + k];
        byte old = PodSecondClassActive(c) != 0 ? c.Pools[PodLevelsOld + k] : (byte)0;
        return now <= old ? old : now;
    }

    /// <summary>
    /// PoD tpov_00bb:0000(creature, id, scroll): whether <paramref name="c"/> may cast spell <paramref name="spell"/>
    /// (AND 0x7F) by its casting class DS:651A + 16·id; abilities and levels unsigned (L = <see cref="PodClassLevel"/>).
    /// <list type="bullet">
    /// <item>0 (cleric): Wisdom (0x15) above 8 and (L(cleric) ≠ 0 or L(paladin) ≥ 9).</item>
    /// <item>1 (druid): Wisdom above 8 and L(ranger) ≥ 7.</item>
    /// <item>2 (magic-user): Intelligence (0x13) above 8, then yes when L(magic-user) ≠ 0 and not (a human, race 0xAD
    /// = 5, with body armour readied, 0x1B3 / 0x1B5, in a fight, DS:880C = 5); yes when L(ranger) above 8; from a scroll
    /// (<paramref name="scroll"/>) yes when L(thief) above 10.</item>
    /// <item>3 (item power) and any other: no.</item>
    /// </list>
    /// </summary>
    public static bool PodCanCast(byte castClass, EclCharacter c, bool scroll, bool inFight)
    {
        if (c.PoolsRecord.IsDqk)
            return DqkCamp.CanCast(castClass, c, scroll, inFight);
        byte wis = c.Pools[0x15], intel = c.Pools[0x13];
        switch (castClass)
        {
            case 0:
                return wis >= 9 && (PodClassLevel(c, 0) != 0 || PodClassLevel(c, 3) >= 9);
            case 1:
                return wis >= 9 && PodClassLevel(c, 4) >= 7;
            case 2:
            {
                if (intel <= 8)
                    return false;
                bool yes = false;
                if (PodClassLevel(c, 5) != 0 &&
                    (!c.Pools.IsHuman || (c.Pools.Word(PodBodyArmour) == 0 && c.Pools.Word(PodBodyArmour + 2) == 0) || !inFight))
                    yes = true;
                if (PodClassLevel(c, 4) > 8)
                    yes = true;
                if (scroll && PodClassLevel(c, 6) > 10)
                    yes = true;
                return yes;
            }
            default:
                return false;
        }
    }

    /// <inheritdoc cref="PodCanCast(byte, EclCharacter, bool, bool)"/>
    public bool PodCanCast(int spell, EclCharacter c, bool scroll, bool inFight) =>
        PodCanCast(Table[spell & 0x7F].CastClass, c, scroll, inFight);

    /// <summary>
    /// PoD tpov_00ec:2d90(cap, spell) on the current character DS:9CEE (L = <see cref="PodClassLevel"/>): L(cleric) = 0,
    /// L(magic-user) = 0 and L(ranger) under 8 → 6. Else by casting class (signed bytes): 0 → the larger of L(cleric)
    /// and L(paladin); 1 → L(ranger) − 7, below 0 → 0; 2 → the larger of L(magic-user) and L(ranger) − 8; 3 → 12;
    /// another class leaves the local unset (no id 1..126 has one): 0. With an item in use (DS:AE61) any class but 3 →
    /// 6. Then with <paramref name="cap"/> a level above 31 (signed) → 31.
    /// </summary>
    public static byte PodCasterLevel(EclCharacter? cur, byte castClass, bool usingItem, bool cap = false)
    {
        sbyte lvl = 0;
        if (cur is null)
            lvl = 0;
        else if (PodClassLevel(cur, 0) == 0 && PodClassLevel(cur, 5) == 0 && PodClassLevel(cur, 4) < 8)
            lvl = 6;
        else
        {
            sbyte L(int k) => (sbyte)PodClassLevel(cur, k);
            switch (castClass)
            {
                case 0:
                    lvl = Math.Max(L(0), L(3));
                    break;
                case 1:
                    lvl = (sbyte)(L(4) - 7);
                    if (lvl < 0)
                        lvl = 0;
                    break;
                case 2:
                    lvl = Math.Max(L(5), (sbyte)(L(4) - 8));
                    break;
                case 3:
                    lvl = 12;
                    break;
            }
        }
        if (usingItem && castClass != 3)
            lvl = 6;
        if (cap && lvl > 0x1F)
            lvl = 0x1F;
        return (byte)lvl;
    }

    /// <summary>
    /// PoD tpov_00bb:0d5b(spell): range in squares. No item: fixed (+2) + per level (+3) × casting level (cap 0; a
    /// byte: Curse's, no ÷ 4 as SotSB's); with an item (DS:AE61) per level × 6 + fixed. Spell 0x7D (Power Word Kill):
    /// that ÷ 4. Then 0 with an area byte (+6) ≠ 0 → 1, and 255 (a touch spell) → 1.
    /// </summary>
    public byte PodRange(int spell)
    {
        var t = Table[spell];
        byte r = !UsingItem
            ? (byte)(t.RangeFixed + t.RangeVar * CasterLevel(spell))
            : (byte)(t.RangeVar * 6 + t.RangeFixed);
        if (PodId(spell) == 0x7D)
            r >>= 2;
        if (r == 0 && t.Area != 0)
            r = 1;
        if (r == 0xFF)
            r = 1;
        return r;
    }

    /// <summary>
    /// PoD tpov_00bb:0e1d(spell): duration in minutes. 0x1A (Slow Poison) 3780; 0x39 and 0x3D 5d4; 0x3B 1d4 × 10 + 40;
    /// 0x7A (Mind Blank) 1440; 0x79 (Otto's Irresistible Dance) 1d4 + 1; else fixed (+4) + per level (+5) × casting
    /// level (a word). SotSB's 0x28 case is gone.
    /// PoD dice tpov_00e2:1374(count, sides): count × (Random(sides) + 1), a byte (<see cref="FightRules.Dice"/>).
    /// </summary>
    public ushort PodDuration(int spell) => PodId(spell) switch
    {
        0x1A => 0xEC4,
        0x39 or 0x3D => Dice(5, 4),
        0x3B => (ushort)(Dice(1, 4) * 10 + 0x28),
        0x7A => 0x5A0,
        0x79 => (ushort)(Dice(1, 4) + 1),
        _ => (ushort)(Table[spell].DurFixed + Table[spell].DurVar * CasterLevel(spell)),
    };

    /// <summary>
    /// PoD: DS:AB3E + 4·id as tpov_00bb:6dfb builds it (tpov_00bb offsets; entry 0 the target pick :10e6 outside a
    /// fight). Ids that share an offset share the routine. Confirmed under <c>tools/scripts/pod_spell_oracle.py</c>.
    /// </summary>
    public static readonly ushort[] PodRoutines =
    [
        0x10E6, 0x1D6C, 0x1D9F, 0x1DD6, 0x1E12, 0x1E55, 0x1E8F, 0x1E8F, 0x1ECE, 0x1EFC, // 0-9
        0x1F4F, 0x1E55, 0x203F, 0x219D, 0x223D, 0x2284, 0x1E8F, 0x1E8F, 0x1E55, 0x22E9, // 10-19
        0x2317, 0x236D, 0x1E55, 0x24AC, 0x250F, 0x2548, 0x2581, 0x2625, 0x270E, 0x1E55, // 20-29
        0x275E, 0x2797, 0x27D2, 0x2833, 0x2860, 0x2B20, 0x2D20, 0x2E8F, 0x2ED5, 0x2F08, // 30-39
        0x2F48, 0x3012, 0x32C8, 0x3336, 0x3446, 0x347F, 0x3012, 0x34AD, 0x36EC, 0x24AC, // 40-49
        0x275E, 0x3A62, 0x1E8F, 0x1E8F, 0x1E8F, 0x3AA1, 0x3AD0, 0x3B7B, 0x3BBC, 0x3C06, // 50-59
        0x3C8B, 0x3CB6, 0x3CED, 0x3D5E, 0x34AD, 0x3DEF, 0x3E29, 0x3E7D, 0x3F73, 0x1E8F, // 60-69
        0x3FFA, 0x40A2, 0x40E3, 0x412A, 0x418B, 0x41D1, 0x429B, 0x1E55, 0x4365, 0x442A, // 70-79
        0x4457, 0x448F, 0x451E, 0x45EC, 0x4693, 0x47DF, 0x495E, 0x4A71, 0x4ABA, 0x3336, // 80-89
        0x4AF4, 0x2860, 0x4B22, 0x4BCE, 0x24AC, 0x4CAC, 0x4CDE, 0x4DCB, 0x4DF8, 0x4E3D, // 90-99
        0x4E8B, 0x2860, 0x4EB8, 0x50F8, 0x5142, 0x51D1, 0x2F08, 0x3E7D, 0x5272, 0x52B8, // 100-109
        0x5382, 0x54D9, 0x55C0, 0x560D, 0x57B2, 0x34AD, 0x582B, 0x58E3, 0x59AD, 0x59E7, // 110-119
        0x5A2D, 0x5BC7, 0x1E8F, 0x5C8B, 0x5EB8, 0x617E, 0x62B4,                         // 120-126
    ];

    /// <summary>PoD: the routines of DS:AB3E that are the plain resolution (tpov_00bb:0ed6 with strength, damage and
    /// element 0 and the routine's own text): ids 5, 6, 7, 8, 11, 16–19, 22, 24, 25, 29–31, 33, 38, 44, 45, 50, 52–54,
    /// 61, 69, 77, 80, 88, 90, 95, 97, 100, 118, 119, 122 (35). Confirmed under the oracle's routine cases.</summary>
    public static readonly HashSet<ushort> PodPlain =
    [
        0x1E55, // PoD tpov_00bb:1e55, the plain resolution: ids 5, 11, 18, 22, 29, 77
        0x1E8F, // PoD tpov_00bb:1e8f, the plain resolution: ids 6, 7, 16, 17, 52, 53, 54, 69, 122
        0x1ECE, // PoD tpov_00bb:1ece, the plain resolution: ids 8
        0x22E9, // PoD tpov_00bb:22e9, the plain resolution: ids 19
        0x250F, // PoD tpov_00bb:250f, the plain resolution: ids 24
        0x2548, // PoD tpov_00bb:2548, the plain resolution: ids 25
        0x275E, // PoD tpov_00bb:275e, the plain resolution: ids 30, 50
        0x2797, // PoD tpov_00bb:2797, the plain resolution: ids 31
        0x2833, // PoD tpov_00bb:2833, the plain resolution: ids 33
        0x2ED5, // PoD tpov_00bb:2ed5, the plain resolution: ids 38
        0x3446, // PoD tpov_00bb:3446, the plain resolution: ids 44
        0x347F, // PoD tpov_00bb:347f, the plain resolution: ids 45
        0x3CB6, // PoD tpov_00bb:3cb6, the plain resolution: ids 61
        0x4457, // PoD tpov_00bb:4457, the plain resolution: ids 80
        0x4ABA, // PoD tpov_00bb:4aba, the plain resolution: ids 88
        0x4AF4, // PoD tpov_00bb:4af4, the plain resolution: ids 90
        0x4CAC, // PoD tpov_00bb:4cac, the plain resolution: ids 95
        0x4DCB, // PoD tpov_00bb:4dcb, the plain resolution: ids 97
        0x4E8B, // PoD tpov_00bb:4e8b, the plain resolution: ids 100
        0x59AD, // PoD tpov_00bb:59ad, the plain resolution: ids 118
        0x59E7, // PoD tpov_00bb:59e7, the plain resolution: ids 119
    ];

    /// <summary>
    /// PoD: the text each routine passes to the resolution <c>tpov_00bb:0ed6</c> (or <c>:1ae5</c>), read s189 from the
    /// <c>mov di,imm / push cs / push di</c> before each call (the routine's own CS string, GAME.OVR 0x29D34 + the
    /// offset): PoD's words, not SotSB's (Resist Cold reads "is cold-resistant", not "is" + "resists cold"); an empty
    /// text means no message (null). 1, 2 (through <c>:1cb4</c>), 27, 40, 96, 112 and 116 join DS:4025 with a second piece (read s190);
    /// 47, 64 and 115 pass an empty text.
    /// </summary>
    public static readonly IReadOnlyDictionary<int, string?> PodSpellTexts = new Dictionary<int, string?>
    {
        [1] = "PodFx.ds:4025+PodFx.ds:4087", // :1d83 + :1d8d (call :1cb4 at :1d98)
        [2] = "PodFx.ds:4025+PodFx.ds:40ad", // :1dba + :1dc4 (call :1cb4 at :1dcf)
        [4] = null, // :1e12 (call :1e41), an empty text: no message
        [5] = "PodFx.tpov_00bb:1e49", // :1e55 (call :1e7a) "is affected"
        [6] = "PodFx.tpov_00bb:1e82", // :1e8f (call :1eb4) "is protected"
        [7] = "PodFx.tpov_00bb:1e82", // :1e8f (call :1eb4) "is protected"
        [8] = "PodFx.tpov_00bb:1ebc", // :1ece (call :1ef3) "is cold-resistant"
        [9] = null, // :1efc (call :1f2e), an empty text: no message
        [10] = "PodFx.tpov_00bb:1f44", // :1f4f (call :1ff0) "is charmed"
        [11] = "PodFx.tpov_00bb:1e49", // :1e55 (call :1e7a) "is affected"
        [14] = "PodFx.tpov_00bb:2231", // :223d (call :226b) "is friendly"
        [15] = null, // :2284 (call :22d5), an empty text: no message
        [16] = "PodFx.tpov_00bb:1e82", // :1e8f (call :1eb4) "is protected"
        [17] = "PodFx.tpov_00bb:1e82", // :1e8f (call :1eb4) "is protected"
        [18] = "PodFx.tpov_00bb:1e49", // :1e55 (call :1e7a) "is affected"
        [19] = "PodFx.tpov_00bb:22dd", // :22e9 (call :230e) "is shielded"
        [20] = null, // :2317 (call :2358), an empty text: no message
        [21] = "PodFx.tpov_00bb:2360", // :236d (call :249c) "falls asleep"
        [22] = "PodFx.tpov_00bb:1e49", // :1e55 (call :1e7a) "is affected"
        [23] = "PodFx.tpov_00bb:24a4", // :24ac (call :24f5) "is held"
        [24] = "PodFx.tpov_00bb:24fd", // :250f (call :2534) "is fire resistant"
        [25] = "PodFx.tpov_00bb:253c", // :2548 (call :256d) "is silenced"
        [26] = "PodFx.tpov_00bb:2575", // :2581 (call :2605) "is affected"
        [27] = "PodFx.ds:4025+PodFx.ds:4203", // :26f1 + :26fb (call :2706)
        [28] = null, // :270e (call :2733), an empty text: no message
        [29] = "PodFx.tpov_00bb:1e49", // :1e55 (call :1e7a) "is affected"
        [30] = "PodFx.tpov_00bb:2751", // :275e (call :2783) "is invisible"
        [31] = "PodFx.tpov_00bb:278b", // :2797 (call :27bc) "Knock-Knock"
        [32] = "PodFx.tpov_00bb:27c4", // :27d2 (call :281f) "is duplicated"
        [33] = "PodFx.tpov_00bb:2827", // :2833 (call :2858) "is weakened"
        [38] = "PodFx.tpov_00bb:2ecc", // :2ed5 (call :2efa) "is blind"
        [40] = "PodFx.ds:4025+PodFx.ds:456d", // :2f65 + :2f6f (call :2f7a)
        [42] = "PodFx.tpov_00bb:32bd", // :32c8 (call :330b) "is praying"
        [44] = "PodFx.tpov_00bb:3435", // :3446 (call :346b) "has been cursed!"
        [45] = "PodFx.tpov_00bb:3473", // :347f (call :34a4) "is blinking"
        [47] = null, // :35ab CS:34AC, an empty text: no message (call :35b6)
        [49] = "PodFx.tpov_00bb:24a4", // :24ac (call :24f5) "is held"
        [50] = "PodFx.tpov_00bb:2751", // :275e (call :2783) "is invisible"
        [52] = "PodFx.tpov_00bb:1e82", // :1e8f (call :1eb4) "is protected"
        [53] = "PodFx.tpov_00bb:1e82", // :1e8f (call :1eb4) "is protected"
        [54] = "PodFx.tpov_00bb:1e82", // :1e8f (call :1eb4) "is protected"
        [57] = "PodFx.tpov_00bb:3b71", // :3b7b (call :3bb4) "is Speedy"
        [61] = "PodFx.tpov_00bb:3ca9", // :3cb6 (call :3cdb) "is paralyzed"
        [64] = null, // same routine :34ad
        [65] = null, // :3def (call :3e20), an empty text: no message
        [66] = null, // :3e29 (call :3e59), an empty text: no message
        [68] = null, // :3f73 (call :3f99), an empty text: no message
        [69] = "PodFx.tpov_00bb:1e82", // :1e8f (call :1eb4) "is protected"
        [70] = null, // :3ffa (call :4036), an empty text: no message
        [72] = null, // :40e3 (call :4115), an empty text: no message
        [73] = "PodFx.tpov_00bb:411e", // :412a (call :4182) "is affected"
        [74] = null, // :418b (call :41bf), an empty text: no message
        [77] = "PodFx.tpov_00bb:1e49", // :1e55 (call :1e7a) "is affected"
        [79] = "PodFx.tpov_00bb:441b", // :442a (call :4442) "is highlighted"
        [80] = "PodFx.tpov_00bb:444a", // :4457 (call :447c) "is invisible"
        [81] = "PodFx.tpov_00bb:4484", // :448f (call :44a7) "is charmed"
        [86] = "PodFx.tpov_00bb:494a", // :495e (call :4a68) "is clumsy"
        [87] = null, // :4a71 (call :4aa5), an empty text: no message
        [88] = "PodFx.tpov_00bb:4aad", // :4aba (call :4adf) "is protected"
        [90] = "PodFx.tpov_00bb:4ae7", // :4af4 (call :4b19) "is toughened"
        [92] = null, // :4b22 (call :4bc5), an empty text: no message
        [93] = null, // :4bce (call :4c39), an empty text: no message
        [94] = "PodFx.tpov_00bb:24a4", // :24ac (call :24f5) "is held"
        [95] = null, // :4cac (call :4cd1), an empty text: no message
        [96] = "PodFx.ds:4025+PodFx.ds:4203", // :4d4a + :4d54 (call :4d5f)
        [97] = null, // :4dcb (call :4df0), an empty text: no message
        [100] = null, // :4e8b (call :4eb0), an empty text: no message
        [108] = "PodFx.tpov_00bb:526a", // :5272 (call :52b0) "is held"
        [112] = "PodFx.ds:4025+PodFx.tpov_00bb:55b6", // :55dd + :55e7 (call :55f2)
        [113] = null, // :560d (call :579a), an empty text: no message
        [115] = null, // same routine :34ad
        [116] = "PodFx.ds:4025+PodFx.ds:4417", // :58c7 + :58d1 (call :58dc)
        [118] = "PodFx.tpov_00bb:5999", // :59ad (call :59d2) "is covered in flame"
        [119] = "PodFx.tpov_00bb:59da", // :59e7 (call :5a0c) "is protected"
        [122] = "PodFx.tpov_00bb:1e82", // :1e8f (call :1eb4) "is protected"
    };

    /// <summary>PoD: whether Core runs the routine of <paramref name="spell"/> (DS:AB3E + 4·id).</summary>
    public static bool PodModelled(int spell) => spell is >= 1 and <= PodLastId &&
        (PodPlain.Contains(PodRoutines[spell]) || PodResolveRoutines.Contains(PodRoutines[spell]) ||
         PodAsCurse.ContainsKey(PodRoutines[spell]) || PodOwn.Contains(PodRoutines[spell]) || PodLate.Contains(PodRoutines[spell]) ||
         PodMapRoutines.Contains(PodRoutines[spell])); // FightSpells.Pod2860.cs

    /// <summary>PoD: the routines that run the resolution tpov_00bb:0ed6 with their own damage or strength
    /// (<see cref="PodResolveRoutine"/>): ids 4, 9, 15, 20, 32, 42, 65, 66, 72, 74, 87; 73 (Dispel Evil, an effect add first).</summary>
    public static readonly HashSet<ushort> PodResolveRoutines =
    [
        0x1E12, // PoD tpov_00bb:1e12, 4 Cause Light Wounds
        0x1EFC, // PoD tpov_00bb:1efc, 9 Burning Hands
        0x2284, // PoD tpov_00bb:2284, 15 Magic Missile
        0x2317, // PoD tpov_00bb:2317, 20 Shocking Grasp
        0x3DEF, // PoD tpov_00bb:3def, 65 (item power)
        0x3E29, // PoD tpov_00bb:3e29, 66 Cause Serious Wounds
        0x40E3, // PoD tpov_00bb:40e3, 72 Cause Critical Wounds
        0x418B, // PoD tpov_00bb:418b, 74 Flame Strike
        0x4A71, // PoD tpov_00bb:4a71, 87 Ice Storm
        0x32C8, // PoD tpov_00bb:32c8, 42 Prayer
        0x27D2, // PoD tpov_00bb:27d2, 32 Mirror Image
        0x412A, // PoD tpov_00bb:412a, 73 Dispel Evil
    ];

    /// <summary>PoD DS:A7DC: the spell has several targets (PoR's DS:6820, <see cref="EffectCells.MultiTarget"/>):
    /// set to 1 by the one-side routine tpov_00bb:1cb4 (Bless, Curse), Flame Strike, Ice Storm and the other area
    /// routines before their resolution; read by the effect handler <c>tpov_007c:0903</c> (lane F's port).</summary>
    public byte PodA7DC { get => Effects.Cells.MultiTarget; set => Effects.Cells.MultiTarget = value; }

    /// <summary>PoD tpov_00e2:13bf(count, sides) (the dice with a count): DS:A7D6 = count (<see cref="FightState.DamageDice"/>), then the dice
    /// <c>:1374</c>(count, sides), zero-extended.</summary>
    private byte PodDamageDice(int count, int sides)
    {
        F.DamageDice = (byte)count;
        return Dice(count, sides);
    }

    /// <summary>
    /// PoD: the DS:AB3E routines that call the resolution <c>tpov_00bb:0ed6</c> with their own damage or strength
    /// (L0 = <c>tpov_00ec:2d90</c>(spell, cap 0), L1 = the same with cap 1; dice through <see cref="PodDamageDice"/>):
    /// <list type="bullet">
    /// <item>:1e12 (4 Cause Light Wounds) 1d8, element 8; :3def (65) 2d4 + 2, element 8; :3e29 (66 Cause Serious
    /// Wounds) 2d8 + 1, element 8; :40e3 (72 Cause Critical Wounds) 3d8 + 3, element 8.</item>
    /// <item>:418b (74 Flame Strike) DS:A7DC = 1, 6d8, element 9; :4a71 (87 Ice Storm) DS:A7DC = 1, 3d10, element 8
    /// (Curse's 10).</item>
    /// <item>:1efc (9 Burning Hands) damage L0, element 9.</item>
    /// <item>:2284 (15 Magic Missile) n = (L0 + 1) as a byte; (n ÷ 2) d4 + n ÷ 2, element 8.</item>
    /// <item>:2317 (20 Shocking Grasp) L0 + 1d8, element 0x0C.</item>
    /// <item>:32c8 (42 Prayer) strength L1 + 0x80 × the caster's side byte 0x1EF (a byte), no damage.</item>
    /// <item>:27d2 (32 Mirror Image) strength (1d4 shl 5) OR L1 (Curse: shl 4, uncapped), no damage.</item>
    /// <item>:412a (73 Dispel Evil) effect 4 on the current member first (tpov_00e2:2039, duration :0e1d(0x49), no
    /// text), then the plain resolution (Curse's tpov_00c2:4479, same code).</item>
    /// </list>
    /// </summary>
    private bool PodResolveRoutine(ushort r, int spell, EclCharacter caster)
    {
        byte L(bool cap) => PodLevelOf(Current, spell, cap);
        switch (r)
        {
            case 0x1E12: // PoD tpov_00bb:1e12 4 Cause Light Wounds
                Resolve(spell, 0, false, PodDamageDice(1, 8), 8, caster);
                return true;
            case 0x3DEF: // PoD tpov_00bb:3def 65 (item power)
                Resolve(spell, 0, false, (byte)(PodDamageDice(2, 4) + 2), 8, caster);
                return true;
            case 0x3E29: // PoD tpov_00bb:3e29 66 Cause Serious Wounds
                Resolve(spell, 0, false, (byte)(PodDamageDice(2, 8) + 1), 8, caster);
                return true;
            case 0x40E3: // PoD tpov_00bb:40e3 72 Cause Critical Wounds
                Resolve(spell, 0, false, (byte)(PodDamageDice(3, 8) + 3), 8, caster);
                return true;
            case 0x418B: // PoD tpov_00bb:418b 74 Flame Strike
                PodA7DC = 1;
                Resolve(spell, 0, false, PodDamageDice(6, 8), 9, caster);
                return true;
            case 0x4A71: // PoD tpov_00bb:4a71 87 Ice Storm
                PodA7DC = 1;
                Resolve(spell, 0, false, PodDamageDice(3, 10), 8, caster);
                return true;
            case 0x1EFC: // PoD tpov_00bb:1efc 9 Burning Hands
                Resolve(spell, 0, false, L(false), 9, caster);
                return true;
            case 0x2284: // PoD tpov_00bb:2284 15 Magic Missile
            {
                byte n = (byte)(L(false) + 1);
                int half = n >> 1;
                Resolve(spell, 0, false, (byte)(PodDamageDice(half, 4) + half), 8, caster);
                return true;
            }
            case 0x2317: // PoD tpov_00bb:2317 20 Shocking Grasp
            {
                byte lv = L(false);
                Resolve(spell, 0, false, (byte)(lv + PodDamageDice(1, 8)), 0x0C, caster);
                return true;
            }
            case 0x32C8: // PoD tpov_00bb:32c8 42 Prayer
                Resolve(spell, (byte)(L(true) + (sbyte)(Current ?? caster).Pools[0x1EF] * 0x80), false, 0, 0, caster);
                return true;
            case 0x412A: // PoD tpov_00bb:412a 73 Dispel Evil
                // PoD tpov_00bb:412a: effect 4 on the current member DS:9CEE (tpov_00e2:2039: duration :0e1d(0x49),
                // param 0, no removal call, no save, the empty text CS:411D), then the plain resolution (CS:411E).
                Effects.AddEffectWithMessage(Current ?? caster, 4, Duration(0x49), 0, false, 0, false);
                Resolve(spell, 0, false, 0, 0, caster);
                return true;
            case 0x27D2: // PoD tpov_00bb:27d2 32 Mirror Image
            {
                byte images = Dice(1, 4);
                Resolve(spell, (byte)((images << 5) | L(true)), false, 0, 0, caster);
                return true;
            }
        }
        return false;
    }

    /// <summary>PoD: the routine of <paramref name="spell"/> (DS:AB3E + 4·id, DS:A7D5 = the spell); the targets in
    /// <see cref="Targets"/> (DS:AD3A / DS:AD3B + 4·k).</summary>
    private void PodRoutine(int spell, EclCharacter caster)
    {
        if (Dqk) // FightSpells.Dqk.cs
        {
            if (!DqkRoutine(spell, caster))
                PodRoutineAt(PodRoutines[PodId(spell)], spell, caster);
            if (InCombat)
                DqkBlasts(); // 0x5C495
            return;
        }
        int own = PodId(spell);
        PodRoutineAt(own is >= 0 and <= PodLastId ? PodRoutines[own] : (ushort)0, spell, caster);
    }

    private void PodRoutineAt(ushort r, int spell, EclCharacter caster)
    {
        if (PodPlain.Contains(r))
        {
            Resolve(spell, 0, false, 0, 0, caster);
            return;
        }
        if (PodResolveRoutine(r, spell, caster))
            return;
        if (PodMapRoutine(r, spell, caster)) // PoD tpov_00bb:2860, :35bd, :45ec, :5eb8, :62b4 (FightSpells.Pod2860.cs)
            return;
        if (PodMoreRoutine(r, spell, caster) || PodLateRoutine(r, spell, caster)) // PoD tpov_00bb:4eb8 (FightSpells.PodWiring.cs)
            return;
        Diag($"PoD spell routine {spell} (tpov_00bb:{r:x4}): not ported yet");
    }

    /// <summary>The global area the touch roll reads its modifiers from (PoD DS:87F8, <see cref="EclMemory.PodGlobals"/>):
    /// outside a fight; in a fight the fight's own memory.</summary>
    public EclMemory? PodMemory { get; set; }

    /// <summary>
    /// The game's Random (PoD's one RandSeed DS:7DD8) that the bursts <c>tpov_00ec:3b46</c> draw from (θ per cell, the
    /// item): set by the play host, so the draws come in the program's order before the routine's dice. Null (the
    /// oracles, which stub the burst): no burst is drawn and no Random taken, only its sound DS:3E00.
    /// </summary>
    public TurboPascalRandom? PodRandom { get; set; }

    /// <summary>
    /// PoD <c>tpov_00ec:3b46</c>(rings, set, DS:3E00) on (<paramref name="x"/>, <paramref name="y"/>)
    /// (<see cref="PodBurst.Run"/>): the sound, the Random draws, then the picture to <see cref="FightState.Burst"/>.
    /// </summary>
    private void PodBurstAt(byte rings, byte set, int x, int y, int sound = Sound.PodSoundWords.Burst)
    {
        if (PodRandom is not { } random)
        {
            F.Sound.PodEffect(sound);
            return;
        }
        var host = new PodBurstRecorder(s => F.Sound.PodEffect(s));
        PodBurst.Run(host, random, (byte)sound, set, rings, (byte)x, (byte)y);
        F.Burst?.Invoke(host.Picture);
    }

    /// <summary>
    /// PoD <c>tpov_00bb:1451</c>–<c>:14cb</c> (read s211): the cast's burst after the flight, by spell: 0x22 (1, 0x19);
    /// 0x5B (1, 0x1A); 0x40, 0x2F, 0x73 (3, 0x17) when the global byte 0x21 ([DS:87F8]) is set and the spell is not
    /// 0x40, else (2, 0x17); 0x57 (2, 0x18); every one with the sound DS:3E00, on the aim DS:AE5B / AE5C.
    /// </summary>
    private void PodCastBurst(int spell, int x, int y)
    {
        (byte Rings, byte Set)? b = Dqk ? DqkCastBurst(spell) : PodId(spell) switch
        {
            0x22 => (1, 0x19),
            0x5B => (1, 0x1A),
            0x40 or 0x2F or 0x73 => ((PodMemory ?? _fight?.Memory) is { } mem && mem.PodGlobals.Length > 0x21
                && mem.PodGlobals[0x21] != 0 && PodId(spell) != 0x40 ? (byte)3 : (byte)2, 0x17),
            0x57 => (2, 0x18),
            _ => null,
        };
        if (b is { } burst)
            PodBurstAt(burst.Rings, burst.Set, x, y, Dqk && spell == 0x33 ? Sound.PodSoundWords.BoltCast : Sound.PodSoundWords.Burst);
    }

    /// <summary>The fight state the PoD routines write (DS:A7DE the touch roll, DS:A7D6 the dice count; tests).</summary>
    internal FightState PodState => F;

    /// <summary>PoD DS:A7E9: a hit on a natural 17 or more (set by the touch roll and the weapon roll tpov_00e2:112c,
    /// kept only on a hit); read by effect 0x73's handler tpov_007c:2e7e.</summary>
    public bool PodTouchHigh { get; set; }

    /// <summary>
    /// PoD tpov_00bb:0ed6(text, element, damage, on removal, strength, spell), the resolution: DS:A7D2 = element (0 when
    /// there is no damage); nothing without targets (DS:AD3A). Effect strength = <paramref name="strength"/> or, when 0,
    /// the casting level <c>tpov_00ec:2d90</c>(spell, cap 1) (capped at 31: <see cref="PodCasterLevel"/>). For each
    /// target of the list (a nil entry skipped): a saving throw <c>tpov_00e2:12c9</c>(target, type +9, 0) when the save
    /// byte (+8) is set; for a spell of DS:A7D5 whose fixed range is 255 the target's stat recalculation
    /// <c>tpov_00ec:0ebf</c>, its class 0x0B effects and the touch roll <c>tpov_00e2:11c2</c> (<see cref="PodTouch"/>):
    /// a miss makes the damage 0 (for this and every later target) and counts as saved; damage above 0 →
    /// <c>tpov_00e2:1d19</c>(target, damage, save byte, saved) (<see cref="EffectHandlers.PodNonWeaponDamage"/>); an effect
    /// byte (+10) above 0 → the effect add
    /// PoD tpov_00e2:2039 (Curse's effect add, <see cref="EffectHandlers.AddEffectWithMessage"/>
    /// with <see cref="EffectHandlers.Cotab"/>) for the duration <c>:0e1d</c> (drawn per target). Then DS:A7D2 = 0.
    /// </summary>
    private void PodResolve(int spell, byte strength, bool onRemove, ushort damage, byte element, EclCharacter caster) // damage: the program's word
    {
        var info = Table[spell];
        F.DamageFlags = damage == 0 ? (byte)0 : element;
        if (Targets.Count == 0)
            return;
        byte level = strength == 0 ? PodLevelOf(Current, spell, true) : strength;
        foreach (var t in Targets.ToList())
        {
            if (t is null)
                continue;
            bool saved = info.Save != 0 && (DqkNoSave(t) || Effects.SavingThrow(t, info.SaveType, 0));
            if (Table[Effects.Cells.Spell].RangeFixed == 0xFF && !PodTouch(t, caster))
            {
                damage = 0;
                saved = true;
            }
            if (damage > 0)
                Effects.PodNonWeaponDamage(t, damage, info.Save, saved);
            if (info.Effect > 0)
                Effects.AddEffectWithMessage(t, info.Effect, Duration(spell), level, onRemove, info.Save, saved,
                    EffectEvent.EffectGained, SpellText(spell));
        }
        F.DamageFlags = 0;
        DqkBlasts(); // 0x5B3D9 ends with it
    }

    /// <summary>
    /// PoD: the resolution's touch branch (tpov_00bb:0ed6, a spell whose fixed range is 255): the target's stat
    /// recalculation <c>tpov_00ec:0ebf</c> (<see cref="EffectHandlers.Recalculate"/>), its class 0x0B effects, then the
    /// touch roll (PoD tpov_00e2:11c2)(AC = the target's 0x1F2, target, caster DS:9CEE): every Invisibility (0x19)
    /// leaves the caster (<c>tpov_00e2:1568</c>); DS:A7DE = 1d20; 1 or less a miss (DS:A7E9 untouched); DS:A7E9 = roll
    /// above 16; 20 → 100; the caster's class 10 and the target's class 0x10 effects (which may change the roll); the
    /// modifier: for a caster on the party side (0x1EF = 0) the global byte DS:87F8 + 0x2E (signed) adjusted by the byte
    /// + 0x26 (the difficulty, VM $0027: 1: +2, 2: +1, 4: −1, 5: −2; + 0x2E is VM $002F, the party's to-hit modifier as
    /// Curse's $7F71, set only by the scripts: ECL SAVE to $002F in ECL1 blocks 35, 39, 40, 50, 53, 54, 75, values 0,
    /// −1, −6, −7, −11), for a hostile caster the byte + 0x00 (VM $0001, Curse's $7F70); a hit
    /// when the roll is not negative and the AC (unsigned) is at most roll + the caster's THAC0 0x1F1 (unsigned) +
    /// modifier. DS:A7E9 stays set only on a hit (<see cref="PodTouchHigh"/>).
    /// </summary>
    private bool PodTouch(EclCharacter t, EclCharacter caster)
    {
        var c = Current ?? caster;
        if (Effects.Recalculate is { } recalc)
            recalc(t);
        else
            Diag("(b) a host without that part (play wires it): the touch roll's recalculation tpov_00ec:0ebf not wired; the recalculation skipped, the roll goes on");
        Effects.Trigger(FightRules.TriggerDefenderAc, t, F);
        FightRules.RemoveInvisibility(c, Effects);
        var st = F;
        st.AttackRoll = (sbyte)Dice(1, 20);
        if (st.AttackRoll <= 1)
            return false;
        PodTouchHigh = st.AttackRoll > 16;
        if (st.AttackRoll == 20)
            st.AttackRoll = 100;
        Effects.Trigger(FightRules.TriggerAttackRollAttacker, c, st);
        Effects.Trigger(FightRules.TriggerAttackRollDefender, t, st);
        var mem = _fight?.Memory ?? PodMemory;
        byte g0 = 0, g26 = 0, g2E = 0;
        if (mem is not null && mem.PodGlobals.Length > 0x2E)
            (g0, g26, g2E) = (mem.PodGlobals[0], mem.PodGlobals[0x26], mem.PodGlobals[0x2E]);
        int mod;
        if (c.Pools[0x1EF] == 0)
            mod = (sbyte)(g2E + g26 switch { 1 => 2, 2 => 1, 4 => -1, 5 => -2, _ => 0 });
        else
            mod = (sbyte)g0;
        bool hit = st.AttackRoll >= 0 && t.Pools[0x1F2] <= st.AttackRoll + c.Pools[0x1F1] + mod;
        PodTouchHigh = PodTouchHigh && hit;
        return hit;
    }

    /// <summary>
    /// PoD tpov_00bb:10e6(spell, ai, var done), DS:AB3E entry 0 (ai unused) (the pick outside a fight): the list DS:AD3A / DS:AD3B is the
    /// caster (DS:9CEE) and done := 1; by the target mode (+7): 1 so; 2 the redraw <c>tpov_00ec:2ed1</c>, the remembered
    /// target DS:9CE6 (<see cref="SpellGlobals.Ds6DB5"/>) replaces the caster when it is not nil (unlike Curse and SotSB
    /// it is not defaulted to the caster), then the member pick <c>tpov_00ec:3497</c>(entry, 1, 1, prompt) from it;
    /// DS:9CE6 := the answer; nil → the list empty, done := 0; 3 the whole party (DS:9CF2 along 0x1E3, from entry 1);
    /// other modes done := 0, the list left as the caster.
    /// </summary>
    internal bool PodPick(int spell, EclCharacter caster, IReadOnlyList<EclCharacter> list,
        Func<EclCharacter?, EclCharacter?>? pick)
    {
        var g = Globals;
        Targets.Clear();
        Targets.Add(caster);
        switch (Table[spell].Target)
        {
            case 1:
                return true;
            case 2:
            {
                var from = g.Ds6DB5 ?? caster;
                g.Ds6DB5 = pick?.Invoke(from);
                Targets.Clear();
                if (g.Ds6DB5 is null)
                    return false;
                Targets.Add(g.Ds6DB5);
                return true;
            }
            case 3:
                Targets.Clear();
                Targets.AddRange(list);
                return true;
            default:
                return false;
        }
    }
}
