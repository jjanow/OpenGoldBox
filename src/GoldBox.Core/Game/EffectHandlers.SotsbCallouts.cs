using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The texts SotSB's handlers show, by catalogue key (<c>SotsbTextCatalog</c>): Curse's key where SotSB's string is the
/// copy Curse's key names, else SotSB's own <c>EffectMsg.Sotsb*</c>. Each is the Pascal string the routine pushes
/// (<c>mov di,imm / push cs|ds / push di</c>, read s156); a line the program builds from two strings ("is " / "gains "
/// DS:1B4D / DS:204D, then the word) is the two keys joined by <see cref="Join"/>, drawn one after the other.
/// </summary>
public static class SotsbEffectTexts
{
    /// <summary>Between the keys of a line built from several strings.</summary>
    public const char Join = '+';

    private const string Is = "EffectMsg.SotsbIs+", Gains = "EffectMsg.SotsbGains+";

    public const string Expires03 = "EffectMsg.CotabSnakes", // tpov_00a4:02e7
        Image1C = "CombatMsg.HandlerLostImage", // :0a75
        Coughing1E = "CombatMsg.HandlerCoughing", // :0b83
        Gone20 = "EffectMsg.CotabDispelled", Resists20 = "EffectMsg.CotabResistsDispelEvil", // :0c6a, :0c77
        Confused23 = "EffectMsg.CotabRunsAway", Lost23 = "EffectMsg.CotabConfused", // :0dbf, :0dc9
        Berserk23 = "EffectMsg.CotabBerserk", Nothing23 = "EffectMsg.CotabEnraged", // :0dd5, :0de2
        Dodges29 = "CombatMsg.HandlerAvoids", // :12fe
        Stone41 = "EffectMsg.SotsbTurnedToStone", Stone3A = "EffectMsg.SotsbTurnedToStone", // :1b66, :174f (same bytes)
        Gaze40 = Is + "EffectMsg.SotsbPoisoned", Dies40 = "CombatMsg.IsKilled", // DS:1B4D + DS:2A51, :1a5d
        Paralysed58 = "EffectMsg.SotsbParalyzedByPoison", // tpov_00a4:0000 (pushed by :0014)
        Held52 = "EffectMsg.SotsbTerrified", // :2a29
        Absorbs4F = Is + "EffectMsg.SotsbHealed", Slowed4F = Is + "EffectMsg.SotsbSlowed", // DS:1C4D, DS:2863
        Burns70 = "EffectMsg.CotabZapped", // :381a
        Breath43 = "EffectMsg.CotabBitesFire", Breath50 = "EffectMsg.CotabBitesFire", // :2086, :277e (same bytes)
        Berserk4D = "EffectMsg.CotabBerserk", // :2500 (same bytes as :0dd5)
        Gaze3A = "EffectMsg.CotabGazes", Mirror3A = "EffectMsg.CotabReflects", // :1739, :1742
        Gaze46 = "EffectMsg.CotabGazes", Confused46 = "EffectMsg.SotsbStaresBlankly", // :22cc, :22d5
        Spits51 = "EffectMsg.SotsbSpits", Misses51 = "EffectMsg.SotsbSpitsAndMisses", // :28a2, :28ab
        Poison16 = "CombatMsg.StatusPoisonDeath", // :0769
        Weaker2B = Is + "EffectMsg.SotsbWeakened", // DS:1B4D + :1456
        Feeble44 = "EffectMsg.SotsbMadeStupid", Forgets44 = "EffectMsg.CotabLostSpell", // :21a0, :21af
        Message71 = Gains + "EffectMsg.SotsbGiantStrength", // DS:204D + DS:32ED
        GainsItem17 = Gains + "EffectMsg.SotsbAnItem", // DS:204D + :0802
        BlastGoesOff64 = "EffectMsg.SotsbBlastGoesOff", // :3091
        BlastDelay = "EffectMsg.SotsbBlastDelay", BlastSet = "EffectMsg.SotsbBlastSet", // tpov_0113:5d4f, :5d71
        Breathes = "EffectMsg.SotsbBreathes", Cold53 = "EffectMsg.SotsbCold", Fire68 = "EffectMsg.SotsbFire"; // :61a4, :619a, :619f

    /// <summary>The spell routines' <c>tpov_0151:173f</c> / <c>:270f</c> messages (read s173, sotsb13), raised through
    /// <see cref="FightSpells.SotsbMessage"/>.</summary>
    public const string Reduced13 = "EffectMsg.SotsbReduced", // tpov_0113:22f6
        Cured36 = Is + "EffectMsg.SotsbCured", NoLongerBlind36 = Is + "EffectMsg.SotsbNoLongerBlind", // :304e
        RegainsIntellect36 = "EffectMsg.SotsbRegainsIntellect", // :304e
        Uncursed43 = Is + "EffectMsg.SotsbUncursed", ItemUncursed43 = "EffectMsg.SotsbItemUncursed", // :376b (:270f)
        Now18_63 = "EffectMsg.SotsbNow18", Younger63 = "EffectMsg.SotsbYounger", // :41c8
        Unpoisoned67 = Is + "EffectMsg.SotsbUnpoisoned", // :42df
        SticksToSnakes70 = "EffectMsg.SotsbSticksToSnakes", // :447e
        Raised75 = Is + "EffectMsg.SotsbRaised", // :4669
        NoLongerStatue113 = Is + "EffectMsg.SotsbNoLongerStatue", // :5ad5
        Diseased56 = Is + "EffectMsg.SotsbDiseased", // :3f02 (DS:1B4D + DS:2733)
        Healed36 = Is + "EffectMsg.SotsbHealed", // :304e's last line, after the heal tpov_0145:21bf (DS:1B4D + DS:1C4D)
        Unaffected67 = Is + "EffectMsg.SotsbUnaffectedWord", // :42df without effect 0x37 (DS:1B4D + CS:42D4)
        SmashesFlat70 = "EffectMsg.SotsbSmashesFlat"; // :447e, a target of +0xEE 6 or more (CS:446C, said by the target)

    /// <summary>ADD EP's message (<c>tpov_0050:37f4</c>, OVR 0x43FF, read s173): the whole party's line, or the one
    /// member's two parts around the name.</summary>
    public const string XpParty = "EffectMsg.SotsbXpParty", XpMember = "EffectMsg.SotsbXpMember",
        XpMemberEnd = "EffectMsg.SotsbXpMemberEnd"; // OVR 0x43AF, 0x43DB, 0x43EC

    /// <summary>
    /// The text a SotSB spell routine (<c>FightSpells.SotsbRoutines</c>) passes to the resolution <c>tpov_0113:1046</c>,
    /// by spell id: "is " (DS:1B4D) or "gains " (DS:204D) and an effect word from the DS table (read s158 from each
    /// routine's <c>mov di,imm / push ds / push di</c>; DOSBox-X s158: Protection From Good from a scroll, "is
    /// Protected"). Only routines that push one such pair; routines with several lines (Charm Person's and Enlarge's
    /// "is Unaffected", Cure's, Mass Charm's, …) or a bare "is " keep Curse's keys. s173 (byte scan of
    /// every routine's pushes before its <c>call :1046</c>): Charm Person :20d1 and :56ff (96) pass "is " + DS:23C9,
    /// mapped; the other lines are <c>tpov_0151:173f</c> messages. SotSB's own resolution texts in CS strings: 21 :24c8 CS:24C1 + DS:2A05, 30 / 50 :28a4 DS:1B4D + CS:289A, 31
    /// :28e9 CS:28DD, 44 :3881 CS:3870, 61 :4111 DS:1B4D + CS:4107. All mapped s173 (catalogue keys added).
    /// </summary>
    public static readonly IReadOnlyDictionary<int, string> BySpell = new Dictionary<int, string>
    {
        [1] = Is + "EffectMsg.SotsbBlessed", // tpov_0113:1f14
        [2] = Is + "EffectMsg.SotsbCursed", // tpov_0113:1f47
        [5] = Is + "EffectMsg.SotsbAffected", // tpov_0113:1ff2
        [11] = Is + "EffectMsg.SotsbAffected", // tpov_0113:1ff2
        [18] = Is + "EffectMsg.SotsbAffected", // tpov_0113:1ff2
        [22] = Is + "EffectMsg.SotsbAffected", // tpov_0113:1ff2
        [29] = Is + "EffectMsg.SotsbAffected", // tpov_0113:1ff2
        [77] = Is + "EffectMsg.SotsbAffected", // tpov_0113:1ff2
        [6] = Is + "EffectMsg.SotsbProtected", // tpov_0113:202b
        [7] = Is + "EffectMsg.SotsbProtected", // tpov_0113:202b
        [16] = Is + "EffectMsg.SotsbProtected", // tpov_0113:202b
        [17] = Is + "EffectMsg.SotsbProtected", // tpov_0113:202b
        [52] = Is + "EffectMsg.SotsbProtected", // tpov_0113:202b
        [53] = Is + "EffectMsg.SotsbProtected", // tpov_0113:202b
        [54] = Is + "EffectMsg.SotsbProtected", // tpov_0113:202b
        [69] = Is + "EffectMsg.SotsbProtected", // tpov_0113:202b
        [8] = Is + "EffectMsg.SotsbResistCold", // tpov_0113:2064
        [14] = Is + "EffectMsg.SotsbFriendly", // tpov_0113:2389
        [19] = Is + "EffectMsg.SotsbShielded", // tpov_0113:243b
        [23] = Is + "EffectMsg.SotsbHeld", // tpov_0113:260a
        [49] = Is + "EffectMsg.SotsbHeld", // tpov_0113:260a
        [94] = Is + "EffectMsg.SotsbHeld", // tpov_0113:260a
        [24] = Is + "EffectMsg.SotsbResistFire", // tpov_0113:2667
        [25] = Is + "EffectMsg.SotsbSilenced", // tpov_0113:26a0
        [26] = Is + "EffectMsg.SotsbAffected", // tpov_0113:26d9
        [27] = Is + "EffectMsg.SotsbCharmed", // tpov_0113:2773
        [10] = Is + "EffectMsg.SotsbCharmed", // tpov_0113:20d1 (s173: its other line, DS:1E4D, is a :173f message, not the resolution's)
        [21] = "EffectMsg.SotsbFalls+EffectMsg.SotsbAsleep", // tpov_0113:24c8 (s173)
        [30] = Is + "EffectMsg.SotsbInvisibleWord", // tpov_0113:28a4 (s173)
        [50] = Is + "EffectMsg.SotsbInvisibleWord", // tpov_0113:28a4 (s173)
        [31] = "EffectMsg.SotsbKnockKnock", // tpov_0113:28e9 (s173)
        [44] = "EffectMsg.SotsbHasBeenCursed", // tpov_0113:3881 (s173)
        [61] = Is + "EffectMsg.SotsbParalyzedWord", // tpov_0113:4111 (s173)
        [85] = Is + "EffectMsg.SotsbProtectedWord", // tpov_0113:4bc9 Fire Shield (s173; its menus keep Curse's keys at SotSB's offsets)
        [96] = Is + "EffectMsg.SotsbCharmed", // tpov_0113:56ff (s173: its other line is a :173f message)
        [32] = Is + "EffectMsg.SotsbDuplicated", // tpov_0113:2916
        [33] = Is + "EffectMsg.SotsbWeakenedSpell", // tpov_0113:2974
        [38] = Is + "EffectMsg.SotsbBlind", // tpov_0113:3202
        [40] = Is + "EffectMsg.SotsbDiseased", // tpov_0113:324c
        [41] = Is + "EffectMsg.SotsbAffected", // tpov_0113:3337
        [46] = Is + "EffectMsg.SotsbAffected", // tpov_0113:3337
        [42] = Is + "EffectMsg.SotsbPrayer", // tpov_0113:36f6
        [45] = Is + "EffectMsg.SotsbBlinking", // tpov_0113:38ae
        [48] = Is + "EffectMsg.SotsbHastened", // tpov_0113:3b00
        [55] = Is + "EffectMsg.SotsbSlowed", // tpov_0113:3ec7
        [56] = Is + "EffectMsg.SotsbDiseased", // tpov_0113:3f02
        [57] = Is + "EffectMsg.SotsbHastened", // tpov_0113:3fa2
        [59] = Gains + "EffectMsg.SotsbGiantStrength", // tpov_0113:402f
        [62] = Is + "EffectMsg.SotsbHealed", // tpov_0113:414a
        [73] = Is + "EffectMsg.SotsbAffected", // tpov_0113:45b5
        [79] = Is + "EffectMsg.SotsbHighlighted", // tpov_0113:4805
        [80] = Is + "EffectMsg.SotsbInvisible", // tpov_0113:4831
        [81] = Is + "EffectMsg.SotsbCharmed", // tpov_0113:486a
        [82] = Is + "EffectMsg.SotsbConfused", // tpov_0113:48f9
        [88] = Is + "EffectMsg.SotsbProtected", // tpov_0113:4ee6
        [95] = Is + "EffectMsg.SotsbProtected", // tpov_0113:56c1
        [99] = Is + "EffectMsg.SotsbHealed", // tpov_0113:5852
        [112] = Is + "EffectMsg.SotsbProtected", // tpov_0113:5a7c
        [116] = Is + "EffectMsg.SotsbInvisible", // tpov_0113:6038
        [117] = Is + "EffectMsg.SotsbStunned", // tpov_0113:60ed
    };

    /// <summary>SotSB's line for <paramref name="spell"/> (<see cref="BySpell"/>), else Curse's / PoR's
    /// (<see cref="EffectTexts.ForSpell"/>).</summary>
    public static string? ForSpell(int spell) => BySpell.TryGetValue(spell, out var k) ? k : EffectTexts.ForSpell(spell);

    /// <summary>Every key the lines above use, each part once (the Client loads these from the module's texts).</summary>
    public static readonly IReadOnlyList<string> All = typeof(SotsbEffectTexts)
        .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
        .Where(f => f.IsLiteral && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!)
        .Concat(BySpell.Values)
        .SelectMany(k => k.Split(Join))
        .Distinct().ToArray();
}

// SotSB's effect handlers that call out (saving throws, effect adds and removals, statuses, messages, the distance,
// the recalculation), read s156 (docs/re/sotsb-party.md section 6) and matched under emulation with every call-out trapped
// (sotsb_handler_oracle.py "more" cases, SotsbEffectHandlerTests): each goes through SotsbCalls.
public sealed partial class EffectHandlers
{
    /// <summary>The ids <see cref="SotsbCalloutHandler"/> ports.</summary>
    internal static readonly byte[] SotsbCalloutHandlers =
        [0x03, 0x1C, 0x1E, 0x20, 0x23, 0x29, 0x38, 0x40, 0x41, 0x4B, 0x4F, 0x52, 0x56, 0x58, 0x69, 0x6C, 0x70, 0x43, 0x4D, 0x6B, 0x3A, 0x46, 0x51, 0x50,
         0x0F, 0x16, 0x22, 0x2B, 0x2C, 0x3E, 0x44, 0x61, 0x6E, 0x6F, 0x71, 0x78];

    /// <summary>The ids whose routine runs whether removed or not (no first test of the flag).</summary>
    private static readonly byte[] SotsbCalloutAlways = [0x03, 0x38, 0x4F, 0x4D, 0x6B, 0x6E, 0x6F, 0x78];

    private bool SotsbCalloutHandler(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        if (!SotsbCalloutHandlers.Contains(id))
            return false;
        if (removed && !SotsbCalloutAlways.Contains(id))
            return true;
        var x = SotsbCalls;
        switch (id)
        {
            case 0x03: // tpov_00a4:02ff: the param counts down by the attacks 0x1AD + 0x1AE, else the record goes; the
                       // message; the combat record's clear (tpov_0151:2dec)
            {
                if (node is not { Length: > 3 })
                {
                    Diag("(b) degenerate: SotSB handler 0x03 with a nil record reads 0000:0003; nothing done");
                    return true;
                }
                byte n = (byte)(c[0x1AD] + c[0x1AE]);
                if (n < node[3])
                    node[3] = (byte)(node[3] - n);
                else
                    x.Remove(c, 3, null);
                x.Message(c, SotsbEffectTexts.Expires03, true);
                x.ClearMessage();
                SotsbClearCombat(c);
                return true;
            }
            case 0x1C: // tpov_00a4:0a83 (mirror images, param high nibble): 1d(images + 1) above 1, and no spell or a
                       // single-target one whose table byte +0x0E is set: nothing of it, a line, one image less
            {
                if (node is not { Length: > 3 })
                {
                    Diag("(b) degenerate: SotSB handler 0x1C with a nil record reads 0000:0003; nothing done");
                    return true;
                }
                byte d = Dice(1, (node[3] >> 4) + 1);
                if (d > 1 && (Cells.Spell == 0 || (Cells.MultiTarget == 0 && SotsbSpellByte(Cells.Spell, 0x0E) != 0)))
                {
                    Nullify(0);
                    x.Line(c, SotsbEffectTexts.Image1C, 10, true);
                    byte left = (byte)((node[3] >> 4) - 1);
                    if (left == 0)
                        x.Remove(c, 0x1C, null);
                    else
                        node[3] = (byte)((node[3] & 0x0F) | (left << 4));
                }
                return true;
            }
            case 0x1E: // tpov_00a4:0b8f: a line while item use is allowed (+2); +2 and +1 := 0; the recalculation; rear
                       // AC below 0x35 → 0x32 else − 2, AC := rear AC; the current character's panel redrawn
            {
                var r = F.Record(c);
                if (r[CombatRecord.ItemUseAllowed] != 0)
                    x.Line(c, SotsbEffectTexts.Coughing1E, 10, true);
                r[CombatRecord.ItemUseAllowed] = 0;
                r[CombatRecord.CastAllowed] = 0;
                x.Recalculate(c);
                c[CreatureField.AcRear] = c[CreatureField.AcRear] < 0x35 ? (byte)0x32 : (byte)(c[CreatureField.AcRear] - 2);
                c[CreatureField.Ac] = c[CreatureField.AcRear];
                if (ReferenceEquals(c, Current))
                    x.Redisplay(c);
                return true;
            }
            case 0x20: // tpov_00a4:0c8b: the other creature's 0x15D bit 0 and a failed save (type 4): it is gone (status
                       // 8) and the carrier loses 4 and 0x20; otherwise a line on the other creature
            {
                if (SotsbOther(c) is not { } o)
                    return true;
                if ((o[SotsbTypeFlags] & 1) != 0 && !x.Save(o, 4, 0))
                {
                    x.Status(o, 8, SotsbEffectTexts.Gone20);
                    x.Remove(c, 4, null);
                    x.Remove(c, 0x20, null);
                    return true;
                }
                x.Line(o, SotsbEffectTexts.Resists20, 10, true);
                return true;
            }
            case 0x23: // tpov_00a4:0ded Confusion (Curse's 0x23 by its branches)
                SotsbConfusion(c);
                return true;
            case 0x29: // tpov_00a4:13e5: the current character's missile or weapon of plus 0 → the dodge :1308(100)
            {
                if (Current is { } a && MissileOf(a) is { } w && w[CombatRules.ItemPlus] == 0)
                    SotsbDodge(c, 100);
                return true;
            }
            case 0x38: // tpov_00a4:16bc: invisibility 0x19 (1 minute, param 0x0C); removed in a fight: it goes
                if (!removed)
                    x.Add(c, 0x19, 1, 0x0C, false);
                else if (InCombat)
                    x.Remove(c, 0x19, null);
                return true;
            case 0x40: // tpov_00a4:1b49 → :1a67(0)
                SotsbGaze(c, 0);
                return true;
            case 0x56: // tpov_00a4:2b56 → :1a67(−2)
                SotsbGaze(c, 0xFE);
                return true;
            case 0x41: // tpov_00a4:1b79: the other creature fails a save (type 1): stone (status 7)
                if (SotsbOther(c) is { } o41 && !x.Save(o41, 1, 0))
                    x.Status(o41, 7, SotsbEffectTexts.Stone41);
                return true;
            case 0x4B: // tpov_00a4:2497: against an other creature with 0x15E bit 0: damage 6d6 (DS:87D9 := 6) + the
                       // Strength bonus (tpov_0151:1339), attack + 1
                if (SotsbOther(c) is { } o4b && (o4b[SotsbTypeFlags2] & 1) != 0)
                {
                    sbyte bonus = SotsbRecalc.StrDamage(c);
                    F.DamageDice = 6;
                    F.PendingDamage = (byte)(x.Roll(6, 6) + bonus);
                    F.AttackRoll++;
                }
                return true;
            case 0x4F: // tpov_00a4:2689, removed or not: element bits 0 and 3 → healed by the damage (at most 0x70), a
                       // line; else bit 2 → effect 0x2A for 3 minutes and a line; nothing of it either way
                if ((F.DamageFlags & 1) == 0 || (F.DamageFlags & 8) == 0)
                {
                    if ((F.DamageFlags & 4) != 0)
                    {
                        x.Add(c, 0x2A, 3, 0xFF, false);
                        x.Line(c, SotsbEffectTexts.Slowed4F, 10, true);
                    }
                }
                else
                {
                    x.Line(c, SotsbEffectTexts.Absorbs4F, 10, true);
                    c[CreatureField.Hp] = (byte)(c[CreatureField.Hp] + F.PendingDamage);
                    if (c[CreatureField.HpMax] < c[CreatureField.Hp])
                        c[CreatureField.Hp] = c[CreatureField.HpMax];
                }
                Nullify(0);
                return true;
            case 0x52: // tpov_00a4:2a36: every creature of the other side without 0x5C and 0x6F and of highest level
                       // below 5 is held (0x6F, permanent, param 0xFF, save negates but none made); held: auto, a
                       // member gets 0xB3, its combat record's other creature cleared and +0x10 := 1
                foreach (var p in List())
                {
                    if (p[CreatureField.Hostile] == c[CreatureField.Hostile] || FindEffect(p, 0x5C) is not null ||
                        FindEffect(p, 0x6F) is not null || (sbyte)p[CreatureField.LevelHighest] >= 5)
                        continue;
                    x.AddWithMessage(p, 0x6F, 0, 0xFF, true, false, true, SotsbEffectTexts.Held52);
                    if (FindEffect(p, 0x6F) is not null)
                    {
                        p[CreatureField.AutoCombat] = 1;
                        if (p[CreatureField.Npc] < 0x80)
                            p[CreatureField.Npc] = AnimatedMember;
                        var r = F.Record(p);
                        r.Other = null;
                        r[CombatRecord.Turned] = 1;
                    }
                }
                return true;
            case 0x58: // tpov_00a4:2b73 → :0014(0): the other creature's save (type 0) against paralysis 0x34 (10
                       // minutes, param 0x0C), the save negating
            {
                if (SotsbOther(c) is not { } o)
                    return true;
                bool saved = x.Save(o, 0, 0);
                x.AddWithMessage(o, 0x34, 10, 0x0C, false, saved, true, SotsbEffectTexts.Paralysed58);
                return true;
            }
            case 0x69: // tpov_00a4:35b2: the other creature within a square with 0x15D bit 3: damage + level 0x115
                if (SotsbOther(c) is { } o69 && x.Distance(o69, c) < 2 && (o69[SotsbTypeFlags] & 8) != 0)
                    F.PendingDamage = (byte)(F.PendingDamage + c[0x115]);
                return true;
            case 0x43: // tpov_00a4:2094: with DS:8DC7 (the attack number of the round) from 1 to the base attacks 0x121:
                       // element 0x21, and the other creature within a square: a line, the missile, its save (type 3)
                       // against 8 points, halved when saved
            {
                if (Cells8DC7Out(c))
                    return true;
                F.DamageFlags = 0x21;
                if (SotsbOther(c) is not { } o || x.Distance(o, c) >= 2)
                    return true;
                x.Line(c, SotsbEffectTexts.Breath43, 10, true);
                x.Missile(c, o, 0x1E);
                bool saved = x.Save(o, 3, 0);
                x.Damage(o, 8, 2, saved);
                return true;
            }
            case 0x4D: // tpov_00a4:250d berserk: auto, 0xB3 (0xB2 for a creature above 0x7F other than 0xB3); in a fight
                       // it turns on the nearest foe (its side the foe's flipped) with a line. Removed: 0xB3 → 0 and
                       // auto 0; side 0
            case 0x6B: // tpov_00a4:3637 (as 0x4D, in and out of a fight, no line, +1 kept). Removed (:3725): 0xB3 → 0,
                       // side := the record's param
                if (removed)
                {
                    if (c[CreatureField.Npc] == AnimatedMember)
                    {
                        c[CreatureField.Npc] = 0;
                        if (id == 0x4D)
                            c[CreatureField.AutoCombat] = 0;
                    }
                    if (id == 0x4D)
                        c[CreatureField.Hostile] = 0;
                    else if (node is { Length: > 3 })
                        c[CreatureField.Hostile] = node[3];
                    else
                        Diag("(b) degenerate: SotSB handler 0x6B removed with a nil record reads 0000:0003; nothing done");
                    return true;
                }
                c[CreatureField.AutoCombat] = 1;
                c[CreatureField.Npc] = c[CreatureField.Npc] < 0x80 || c[CreatureField.Npc] == AnimatedMember
                    ? AnimatedMember : (byte)0xB2;
                if (id == 0x4D && !InCombat)
                    return true;
                {
                    var r = F.Record(c);
                    r.Other = null;
                    var foe = x.NearestFoe(c);
                    r.Other = foe;
                    if (id == 0x4D)
                        r[CombatRecord.CastAllowed] = 0;
                    if (foe is null)
                        Diag("(b) degenerate: SotSB berserk with no foe reads 0000:01A8; nothing done");
                    else
                        c[CreatureField.Hostile] = (byte)(foe[CreatureField.Hostile] ^ 1);
                    if (id == 0x4D)
                        x.Line(c, SotsbEffectTexts.Berserk4D, 10, true);
                }
                return true;
            case 0x3A: // tpov_00a4:1762 (a stoning gaze): the pick (spell 0x3D, found in DS:90AA), kept only on the
                       // other side; a line and the missile; the carrier with 0x3B and the target with 0x48 (a mirror):
                       // it comes back on the carrier; the one looked at fails a save (type 1): stone (status 7)
            {
                bool found = x.Pick(c, 0x3D, out var t);
                if (t is null)
                {
                    Diag("(b) degenerate: SotSB handler 0x3A with no target reads 0000:01A8; nothing done");
                    return true;
                }
                if ((c[CreatureField.Hostile] == 0 ? 1 : 0) != t[CreatureField.Hostile])
                    found = false;
                if (!found)
                    return true;
                Cells.Other = t;
                x.Line(c, SotsbEffectTexts.Gaze3A, 10, false);
                x.Missile(c, t, 0x2D);
                if (FindEffect(c, 0x3B) is not null && FindEffect(t, 0x48) is not null)
                {
                    x.Line(t, SotsbEffectTexts.Mirror3A, 0x0C, false);
                    x.Missile(t, c, 0x2D);
                    Cells.Other = c;
                }
                if (!x.Save(Cells.Other, 1, 0))
                    x.Status(Cells.Other, 7, SotsbEffectTexts.Stone3A);
                return true;
            }
            case 0x46: // tpov_00a4:22e4 (a confusing gaze): the pick (spell 0x44); a target within a square: a line, the
                       // missile, and on a failed save (type 4) Confusion 0x23 for 1d10 + 2 minutes (param its side)
            {
                bool found = x.Pick(c, 0x44, out var t);
                Cells.Other = t;
                if (!found)
                    return true;
                if (t is null)
                {
                    Diag("(b) degenerate: SotSB handler 0x46 picked no target; nothing done");
                    return true;
                }
                if (x.Distance(t, c) >= 2)
                    return true;
                x.Line(c, SotsbEffectTexts.Gaze46, 10, false);
                x.Missile(c, t, 0x2D);
                if (!x.Save(t, 4, 0))
                {
                    byte minutes = (byte)(Dice(1, 10) + 2);
                    x.AddWithMessage(t, 0x23, minutes, c[CreatureField.Hostile], true, false, true, SotsbEffectTexts.Confused46);
                }
                return true;
            }
            case 0x51: // tpov_00a4:28bc (spitting): element 0x10; the pick (spell 0x3D); the chance 10 % in the first round
                       // (DS:8DC7 = 0), else (11 − distance) × 10 within 11 squares; a hit: 4d8 (DS:87D9 := 4), save
                       // (type 3) halves; else a line of the miss
            {
                F.DamageFlags = 0x10;
                byte chance = 0;
                bool found = x.Pick(c, 0x3D, out var t);
                Cells.Other = t;
                if (t is null)
                {
                    Diag("(b) degenerate: SotSB handler 0x51 with no target reads the distance of 0000:0000; nothing done");
                    return true;
                }
                byte d = (byte)x.Distance(t, c);
                if (d < 0x0C)
                    chance = F.RoundCounter == 0 ? (byte)10 : (byte)((11 - d) * 10);
                if (chance == 0)
                    return true;
                if (found && Dice(1, 100) <= chance)
                {
                    x.Line(c, SotsbEffectTexts.Spits51, 10, true);
                    x.Missile(c, t, 0x1E);
                    F.DamageDice = 4;
                    byte damage = x.Roll(4, 8);
                    bool saved = x.Save(t, 3, 0);
                    x.Damage(t, damage, 2, saved);
                    return true;
                }
                x.Line(c, SotsbEffectTexts.Misses51, 10, true);
                return true;
            }
            case 0x50: // tpov_00a4:278c (a breath): element 0x21; the pick (spell 0x44); turned towards the target
                       // (combat record +9, tpov_0151:38c8 / tpov_018b:0ab9), a line, the missile, its save (type 3)
                       // against 7 points, halved when saved
            {
                F.DamageFlags = 0x21;
                bool found = x.Pick(c, 0x44, out var t);
                Cells.Other = t;
                if (!found)
                    return true;
                if (t is null)
                {
                    Diag("(b) degenerate: SotSB handler 0x50 picked no target; nothing done");
                    return true;
                }
                byte dir = (byte)x.Direction(c, t);
                F.Record(c)[9] = dir;
                x.Face(c, dir);
                x.Line(c, SotsbEffectTexts.Breath50, 10, true);
                x.Missile(c, t, 0x1E);
                bool saved = x.Save(t, 3, 0);
                x.Damage(t, 7, 2, saved);
                return true;
            }
            case 0x0F: // tpov_00a4:05d5: re-added as 0x1A for 10 minutes (lock permitting, tpov_00a4:00a0); then above 1
                       // HP: 1 point of damage (element 0), outside a fight the panel
                if (SotsbAddIfNoLock(c, 10, Param(node), 0x1A) && c[CreatureField.Hp] > 1)
                {
                    F.DamageFlags = 0;
                    x.Damage(c, 1, 0, false);
                    if (!InCombat)
                        x.Panel(c, ReferenceEquals(c, Current));
                }
                return true;
            case 0x16: // tpov_00a4:077a (PoR's 22): poisoned (0x37) → dies (status 6) and 0x37 goes; then 0x0F goes
                       // under the lock
                if (FindEffect(c, 0x37) is not null)
                {
                    x.Status(c, 6, SotsbEffectTexts.Poison16);
                    x.Remove(c, 0x37, null);
                }
                Cells.Lock = 1;
                x.Remove(c, 0x0F, null);
                Cells.Lock = 0;
                return true;
            case 0x22: // tpov_00a4:0d82: the handlers 0x2B and 0x2C with this record
                x.CallHandler(0x2B, c, node, false);
                x.CallHandler(0x2C, c, node, false);
                return true;
            case 0x2B: // tpov_00a4:145f: re-added for 60 minutes; Strength below 4 → effect 0x1F, else a line and
                       // Strength − 1
                if (SotsbAddIfNoLock(c, 0x3C, Param(node), 0x2B))
                {
                    if (c[0x11] < 4)
                        x.Add(c, 0x1F, 0, 0xFF, false);
                    else
                    {
                        x.Line(c, SotsbEffectTexts.Weaker2B, 10, true);
                        c[0x11] = (byte)(c[0x11] - 1);
                    }
                }
                return true;
            case 0x2C: // tpov_00a4:14f4: re-added for 10 minutes; below 2 HP effect 0x1F, else 1 point (as 0x0F)
                if (SotsbAddIfNoLock(c, 10, Param(node), 0x2C))
                {
                    if (c[CreatureField.Hp] < 2)
                        x.Add(c, 0x1F, 0, 0xFF, false);
                    else
                    {
                        F.DamageFlags = 0;
                        x.Damage(c, 1, 0, false);
                        if (!InCombat)
                            x.Panel(c, ReferenceEquals(c, Current));
                    }
                }
                return true;
            case 0x3E: // tpov_00a4:19d7: re-added for 60 minutes; 1 HP healed (below the maximum only) with its line
                if (SotsbAddIfNoLock(c, 0x3C, Param(node), 0x3E) && x.Heal(c, 1, true))
                    x.Healed(c);
                return true;
            case 0x44: // tpov_00a4:21bc (feeblemind): Intelligence and Wisdom 3, a line; in a fight casting not allowed
                       // and a spell being cast lost with a line
            {
                c[0x13] = 3;
                c[0x15] = 3;
                x.Line(c, SotsbEffectTexts.Feeble44, 10, true);
                if (!InCombat)
                    return true;
                var r = F.Record(c);
                r[CombatRecord.CastAllowed] = 0;
                if (r[CombatRecord.SpellCast] != 0)
                {
                    x.Line(c, SotsbEffectTexts.Forgets44, 0x0C, true);
                    x.LoseSpell(c, r[CombatRecord.SpellCast]);
                    r[CombatRecord.SpellCast] = 0;
                }
                return true;
            }
            case 0x61: // tpov_00a4:2fc4 (Curse's 0x61): save types 4 and 2: save + 1..5 by Constitution
            {
                if (Cells.SaveType is not (4 or 2))
                    return true;
                byte con = c[CreatureField.Abilities + 4];
                int b = con switch { >= 4 and <= 6 => 1, >= 7 and <= 10 => 2, >= 11 and <= 13 => 3, >= 14 and <= 17 => 4,
                    >= 18 and <= 20 => 5, _ => -1 };
                if (b < 0)
                {
                    Diag($"(b) stack residue: SotSB handler 0x61: Constitution {con} adds stack residue; nothing added");
                    return true;
                }
                Cells.SaveRoll = (byte)(Cells.SaveRoll + b);
                return true;
            }
            case 0x6E: // tpov_00a4:3784, on removal: the paladin's cures 0x6D := (level 0x114 + old level 0x11B × second
                       // class − 1) div 5 + 1 (signed, toward 0)
                if (removed)
                {
                    int f = EclMemory.SotsbSecondClassActive(c);
                    int v = (sbyte)c[0x114] + (sbyte)c[0x11B] * f - 1;
                    c[CreatureField.CureDiseaseUses] = (byte)((sbyte)(v / 5) + 1);
                }
                return true;
            case 0x6F: // tpov_00a4:37d5, on removal (the hold of 0x52 / 0x23): 0xB3 → 0 and auto 0; combat record +0x10 := 0
                if (removed)
                {
                    if (c[CreatureField.Npc] == AnimatedMember)
                    {
                        c[CreatureField.Npc] = 0;
                        c[CreatureField.AutoCombat] = 0;
                    }
                    F.Record(c)[CombatRecord.Turned] = 0;
                }
                return true;
            case 0x71: // tpov_00a4:38bd: a line
                x.Line(c, SotsbEffectTexts.Message71, 10, true);
                return true;
            case 0x78: // tpov_00a4:3908, the item-effect routine (DS:89C6, which tpov_0145:0423 calls instead while
                       // DS:8DB8 is set; it clears DS:8DB8): the item's effect +0x3D added (permanent, param 0xFF, its
                       // removal running the handler), or on removal taken off
                if (node is not { Length: > 0x3D })
                {
                    Diag("(b) degenerate: SotSB item-effect routine without an item record; nothing done");
                    return true;
                }
                if (!removed)
                    x.Add(c, node[0x3D], 0, 0xFF, true);
                else
                    x.Remove(c, node[0x3D], null);
                return true;
            case 0x6C: // tpov_00a4:3757: invisibility 0x19 (255 minutes, param 0xFF)
                x.Add(c, 0x19, 0xFF, 0xFF, false);
                return true;
            case 0x70: // tpov_00a4:3826 (fire shield): the current character within a square takes twice the damage,
                       // element 8, with a line (the cells put back after)
            {
                if (Current is not { } a || x.Distance(c, a) >= 2)
                    return true;
                byte keep = F.PendingDamage;
                F.PendingDamage = (byte)(F.PendingDamage << 1);
                if (F.PendingDamage != 0)
                {
                    byte mask = F.DamageFlags;
                    F.DamageFlags = 8;
                    x.Line(a, SotsbEffectTexts.Burns70, 10, true);
                    x.Damage(a, F.PendingDamage, 0, false);
                    F.PendingDamage = keep;
                    F.DamageFlags = mask;
                }
                return true;
            }
        }
        return false;
    }

    /// <summary>Handler 0x43's first test: the round counter DS:8DC7 (cleared by the fight start tpov_0097:1564, + 1 by
    /// the end of round tpov_0089:0f61) is 0 or above the base attacks 0x121.</summary>
    private bool Cells8DC7Out(EclCharacter c) => F.RoundCounter == 0 || F.RoundCounter > c[0x121];

    /// <summary><c>tpov_00a4:00a0(minutes, param, id, creature)</c>: the record added with "removal runs the handler"
    /// unless the lock DS:87DC is set; true when added.</summary>
    private bool SotsbAddIfNoLock(EclCharacter c, ushort minutes, byte param, byte id)
    {
        if (Cells.Lock != 0)
            return false;
        SotsbCalls.Add(c, id, minutes, param, true);
        return true;
    }

    private byte Param(byte[]? node)
    {
        if (node is { Length: > 3 })
            return node[3];
        Diag("(b) degenerate: SotSB handler with a nil record reads 0000:0003; nothing done");
        return 0;
    }

    /// <summary><c>tpov_0151:2dec</c>: the combat record's +3, +0, +7, +6 := 0.</summary>
    private void SotsbClearCombat(EclCharacter c)
    {
        var r = F.Record(c);
        r[CombatRecord.Initiative] = 0;
        r[CombatRecord.SpellCast] = 0;
        r[7] = 0;
        r[6] = 0;
    }

    /// <summary>A byte of the spell's table entry (DS:449D + 16·spell + <paramref name="at"/>), 0 without the table.</summary>
    private byte SotsbSpellByte(byte spell, int at) =>
        SotsbSpellTable is { } t && 16 * spell + at < t.Length ? t[16 * spell + at] : (byte)0;

    /// <summary>
    /// <c>tpov_00a4:0ded</c>, Confusion: 1d100: 1–10 the record goes, the creature wanders (combat record +0x10, auto,
    /// a member 0xB3, its other creature cleared) and is held (0x6F, 10 minutes); 11–60 the message and the combat
    /// record's clear; 61–80 berserk (0x4D for 1 minute, param its side) and that handler at once; 81–100 a message.
    /// Then a save (type 4, − 2) ends it.
    /// </summary>
    private void SotsbConfusion(EclCharacter c)
    {
        var x = SotsbCalls;
        byte r = Dice(1, 100);
        if (r is >= 1 and <= 10)
        {
            x.Remove(c, 0x23, null);
            var rec = F.Record(c);
            rec[CombatRecord.Turned] = 1;
            c[CreatureField.AutoCombat] = 1;
            if (c[CreatureField.Npc] < 0x80)
                c[CreatureField.Npc] = AnimatedMember;
            rec.Other = null;
            x.AddWithMessage(c, 0x6F, 0x0A, 0, true, false, true, SotsbEffectTexts.Confused23);
        }
        else if (r is >= 11 and <= 60)
        {
            x.Message(c, SotsbEffectTexts.Lost23, true);
            x.ClearMessage();
            SotsbClearCombat(c);
        }
        else if (r is >= 61 and <= 80)
        {
            x.AddWithMessage(c, 0x4D, 1, c[CreatureField.Hostile], true, false, true, SotsbEffectTexts.Berserk23);
            x.CallHandler(0x4D, c, null, false);
        }
        else if (r is >= 81 and <= 100)
        {
            x.Message(c, SotsbEffectTexts.Nothing23, true);
            x.ClearMessage();
        }
        if (x.Save(c, 4, -2))
            x.Remove(c, 0x23, null);
    }

    /// <summary>
    /// <c>tpov_00a4:1308(chance)</c>: the current character's weapon slot set and the carrier more than a square away:
    /// on 1d100 ≤ <paramref name="chance"/> the missile is dodged: a line, damage 0, attack 0xFF, phase-1 hits − 1.
    /// </summary>
    private void SotsbDodge(EclCharacter c, byte chance)
    {
        var a = Current;
        if (a is null || Items is null || FightRules.Equipment(a, Items)[FightRules.SlotWeapon] is null)
            return;
        var x = SotsbCalls;
        if (x.Distance(c, a) <= 1)
            return;
        if (Dice(1, 100) > chance)
            return;
        x.Line(c, SotsbEffectTexts.Dodges29, 10, true);
        F.PendingDamage = 0;
        F.AttackRoll = -1;
        F.HitsMade[1]--;
    }

    /// <summary>
    /// <c>tpov_00a4:1a67(modifier)</c> (a gaze): the other creature's save (type 0; with effect 0x40 on it the modifier
    /// becomes 0 when negative, else + that record's param) against 0x37 (permanent, param 0xFF, the save negating);
    /// then with 0x37 on it, it dies (status 6).
    /// </summary>
    private void SotsbGaze(EclCharacter c, byte modifier)
    {
        var x = SotsbCalls;
        if (SotsbOther(c) is not { } o)
            return;
        if (FindEffect(o, 0x40) is { } n)
            modifier = (sbyte)modifier < 0 ? (byte)0 : (byte)(modifier + n[3]);
        bool saved = x.Save(o, 0, (sbyte)modifier);
        x.AddWithMessage(o, 0x37, 0, 0xFF, false, saved, true, SotsbEffectTexts.Gaze40);
        if (FindEffect(o, 0x37) is not null)
            x.Status(o, 6, SotsbEffectTexts.Dies40);
    }
}
