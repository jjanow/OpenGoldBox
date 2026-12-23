using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Secret of the Silver Blades v1.30's spells (docs/re/sotsb-spells.md): the spell unit tpov_0113 of its GAME.OVR. The
// castable test tpov_0113:0000, the casting level tpov_0151:2e86, range :0ee1, duration :0f97, the cast :1403 (its
// outside-a-fight path in CampCast), the target pick DS:8A8E entry 0 (:1253) and the routine table DS:8A8E + 4·id
// built by :67a1. SotSB's FightSpells run with Cotab = true (Curse's routines) and Effects.Sotsb = true; this file
// holds what SotSB changes. Its spell table is DS:449D + 16·id, ids 1..117; the casting class byte (field 0) is SotSB's
// own: 0 cleric, 1 druid, 3 magic-user, 4 item power (no class 2).
public sealed partial class FightSpells
{
    /// <summary>SotSB's spells: <see cref="EffectHandlers.Sotsb"/> (set by the SotSB kit and the SotSB camp).</summary>
    public bool Sotsb => Effects.Sotsb;

    /// <summary>The effect whose carrier cannot cast (tpov_0113:1403: <c>tpov_0151:28c8(0x44)</c> found and no item in
    /// use → no announcement, no pick, no routine, nothing lost; no message).</summary>
    public const byte SotsbNoCastEffect = 0x44;

    /// <summary>SotSB's last spell id (the slot routine and the lists loop 1..0x75).</summary>
    public const int SotsbLastId = 0x75;

    private static sbyte Lv(EclCharacter c, int off) => (sbyte)c[off];

    /// <summary>
    /// tpov_0113:0000(creature, id, scroll): whether <paramref name="c"/> may cast spell <paramref name="spell"/>
    /// (AND 0x7F), by its casting class DS:449D + 16·id; abilities unsigned (Wisdom +0x15, Intelligence +0x13), levels
    /// signed; f = <c>tpov_0164:0d6b</c> (<see cref="EclMemory.SotsbSecondClassActive"/>).
    /// <list type="bullet">
    /// <item>0 (cleric): Wisdom above 8 and a cleric level (+0x111) above 0, or f and an old cleric level (+0x118)
    /// above 0, or a paladin level (+0x114) above 8, or f and an old paladin level (+0x11B) above 8.</item>
    /// <item>1 (druid): Wisdom above 8 and a ranger level (+0x115) above 6, or f and an old ranger level (+0x11C) above 6.</item>
    /// <item>3 (magic-user): Intelligence above 8, then yes when (a magic-user level +0x116 above 0, or f and +0x11D
    /// above 0) and not (a human, race +0x6B = 6, with body armour readied, +0x16D, in a fight, DS:67E7 = 5); yes when
    /// a ranger level above 8 (or f and the old one); and from a scroll (<paramref name="scroll"/>, the scroll list
    /// <c>:08dd</c>) yes when a thief level (+0x117) above 10 (or f and +0x11E above 10).</item>
    /// <item>4 (item power) and any other: no.</item>
    /// </list>
    /// </summary>
    public static bool SotsbCanCast(byte castClass, EclCharacter c, bool scroll, bool inFight)
    {
        bool F() => EclMemory.SotsbSecondClassActive(c) != 0;
        byte wis = c[0x15], intel = c[0x13];
        switch (castClass)
        {
            case 0:
                return wis > 8 && (Lv(c, 0x111) > 0 || (F() && Lv(c, 0x118) > 0) || Lv(c, 0x114) > 8 ||
                                   (F() && Lv(c, 0x11B) > 8));
            case 1:
                return wis > 8 && (Lv(c, 0x115) > 6 || (F() && Lv(c, 0x11C) > 6));
            case 3:
            {
                if (intel <= 8)
                    return false;
                bool yes = false;
                if ((Lv(c, 0x116) > 0 || (F() && Lv(c, 0x11D) > 0)) &&
                    (c[0x6B] != 6 || (c.Word(0x16D) == 0 && c.Word(0x16F) == 0) || !inFight))
                    yes = true;
                if (Lv(c, 0x115) > 8 || (F() && Lv(c, 0x11C) > 8))
                    yes = true;
                if (scroll && (Lv(c, 0x117) > 10 || (F() && Lv(c, 0x11E) > 10)))
                    yes = true;
                return yes;
            }
            default:
                return false;
        }
    }

    /// <inheritdoc cref="SotsbCanCast(byte, EclCharacter, bool, bool)"/>
    public bool SotsbCanCast(int spell, EclCharacter c, bool scroll, bool inFight) =>
        SotsbCanCast(Table[spell & 0x7F].CastClass, c, scroll, inFight);

    /// <summary>
    /// tpov_0151:2e86(spell) on the current character DS:7D38, signed bytes; f = <c>tpov_0164:0d6b</c>. No cleric level
    /// (+0x111 = 0), no magic-user level (+0x116 = 0) and a ranger level (+0x115) under 8 → 6. Else by casting class: 0 →
    /// the larger of cleric + old cleric × f and paladin (+0x114) + old paladin × f (no − 8: Curse's has one); 1 → ranger
    /// + old ranger × f − 7, below 1 → 0; 3 → the larger of magic-user + old × f and ranger + old ranger × f − 8; 4 → 12;
    /// another class: the program's local is unset (rule (b) stack residue; no id 1..117 has one): 0. With an item in use
    /// (DS:8D99) any class but 4 → 6. (<see cref="EffectHandlers"/>' <c>SotsbCastingLevel</c> is the same routine for the
    /// effect handlers.)
    /// </summary>
    public static byte SotsbCasterLevel(EclCharacter? cur, byte castClass, bool usingItem)
    {
        sbyte lvl = 0;
        if (cur is null)
            lvl = 0;
        else if (cur[0x111] == 0 && cur[0x116] == 0 && Lv(cur, 0x115) < 8)
            lvl = 6;
        else
        {
            int f = EclMemory.SotsbSecondClassActive(cur);
            sbyte L(int now, int old) => (sbyte)(Lv(cur, now) + Lv(cur, old) * f);
            switch (castClass)
            {
                case 0:
                    lvl = Math.Max(L(0x111, 0x118), L(0x114, 0x11B));
                    break;
                case 1:
                    lvl = (sbyte)(L(0x115, 0x11C) - 7);
                    if (lvl < 1)
                        lvl = 0;
                    break;
                case 3:
                    lvl = Math.Max(L(0x116, 0x11D), (sbyte)(L(0x115, 0x11C) - 8));
                    break;
                case 4:
                    lvl = 12;
                    break;
            }
        }
        if (usingItem && castClass != 4)
            lvl = 6;
        return (byte)lvl;
    }

    /// <summary>
    /// tpov_0113:0ee1(spell): range in squares. No item: fixed (+2) + per level (+3) × casting level ÷ 4 (the product
    /// a word, divided signed; the sum a byte); with an item (DS:8D99) per level ÷ 4 × 6 + fixed. Then 0 with an area
    /// byte (+6) ≠ 0 → 1, and 255 (a touch spell) → 1. Curse's (PoR's) has no ÷ 4.
    /// </summary>
    public byte SotsbRange(int spell)
    {
        var t = Table[spell];
        byte r = !UsingItem
            ? (byte)(t.RangeFixed + (short)(t.RangeVar * CasterLevel(spell)) / 4)
            : (byte)(t.RangeVar / 4 * 6 + t.RangeFixed);
        if (r == 0 && t.Area != 0)
            r = 1;
        if (r == 0xFF)
            r = 1;
        return r;
    }

    /// <summary>
    /// tpov_0113:0f97(spell): duration in minutes. 0x1A (Slow Poison) 3780; 0x28 1d6 × 10; 0x39 and 0x3D 5d4 (its low
    /// byte); 0x3B 1d4 × 10 + 40; else fixed (+4) + per level (+5) × casting level (a word). The dice are
    /// <c>tpov_0145:11c6</c>(sides, count). Curse's 0x3F and 0x43 cases are gone.
    /// </summary>
    public ushort SotsbDuration(int spell) => spell switch
    {
        0x1A => 0xEC4,
        0x28 => (ushort)(Dice(1, 6) * 10),
        0x39 or 0x3D => Dice(5, 4),
        0x3B => (ushort)(Dice(1, 4) * 10 + 0x28),
        _ => (ushort)(Table[spell].DurFixed + Table[spell].DurVar * CasterLevel(spell)),
    };

    /// <summary>
    /// DS:8A8E + 4·id as tpov_0113:67a1 builds it (tpov_0113 offsets; entry 0 the target pick :1253 outside a fight).
    /// Ids that share an offset share the routine. 0x1F0D (ids 101..109) is an empty routine.
    /// </summary>
    public static readonly ushort[] SotsbRoutines =
    [
        0x1253, 0x1F14, 0x1F47, 0x1F7E, 0x1FBC, 0x1FF2, 0x202B, 0x202B, 0x2064, 0x209E, // 0-9
        0x20D1, 0x1FF2, 0x21AF, 0x22F6, 0x2389, 0x23DC, 0x202B, 0x202B, 0x1FF2, 0x243B, // 10-19
        0x2475, 0x24C8, 0x1FF2, 0x260A, 0x2667, 0x26A0, 0x26D9, 0x2773, 0x2857, 0x1FF2, // 20-29
        0x28A4, 0x28E9, 0x2916, 0x2974, 0x29C5, 0x2E2C, 0x304E, 0x31C5, 0x3202, 0x323B, // 30-39
        0x324C, 0x3337, 0x36F6, 0x376B, 0x3881, 0x38AE, 0x3337, 0x38E8, 0x3B00, 0x260A, // 40-49
        0x28A4, 0x3E77, 0x202B, 0x202B, 0x202B, 0x3EC7, 0x3F02, 0x3FA2, 0x3FEF, 0x402F, // 50-59
        0x40C0, 0x4111, 0x414A, 0x41C8, 0x38E8, 0x4254, 0x4290, 0x42DF, 0x43E1, 0x202B, // 60-69
        0x447E, 0x4536, 0x4579, 0x45B5, 0x462C, 0x4669, 0x4722, 0x1FF2, 0x47FB, 0x4805, // 70-79
        0x4831, 0x486A, 0x48F9, 0x49CA, 0x4A63, 0x4BC9, 0x4D7C, 0x4EB0, 0x4EE6, 0x376B, // 80-89
        0x304E, 0x4F39, 0x5499, 0x5549, 0x260A, 0x56C1, 0x56FF, 0x57E8, 0x5815, 0x5852, // 90-99
        0x58AD, 0x1F0D, 0x1F0D, 0x1F0D, 0x1F0D, 0x1F0D, 0x1F0D, 0x1F0D, 0x1F0D, 0x1F0D, // 100-109
        0x58E5, 0x5A11, 0x5A7C, 0x5AD5, 0x5CD8, 0x5D90, 0x6038, 0x60ED,                 // 110-117
    ];

    /// <summary>The empty routine of ids 101..109 (tpov_0113:1f0d: enter, leave).</summary>
    public const ushort SotsbEmptyRoutine = 0x1F0D;

    /// <summary>
    /// SotSB routines that are Curse's routine for the same id, instruction for instruction (operands aside: the
    /// unit's own resolution, DS cells, record offsets, the message strings; docs/re/sotsb-spells.md section 6), each run
    /// through Curse's port on SotSB's table and record layout and confirmed under the cast oracle. SotSB → Curse
    /// (tpov_00c2) offset.
    /// </summary>
    private static readonly Dictionary<ushort, ushort> SotsbAsCotab = new()
    {
        [0x1F14] = 0x1D60, [0x1F47] = 0x1D91, [0x1FBC] = 0x1DF8, [0x1FF2] = 0x1E3A, [0x202B] = 0x1E74,
        [0x2064] = 0x1EB3, [0x243B] = 0x2284, [0x2667] = 0x24A7, [0x26A0] = 0x24E0, [0x28A4] = 0x26D4,
        [0x28E9] = 0x270D, [0x2916] = 0x2748, [0x2974] = 0x27A6, [0x31C5] = 0x2FC4,
        [0x324C] = 0x30F9, [0x3881] = 0x371B, [0x38AE] = 0x3754, [0x3B00] = 0x395C, [0x3EC7] = 0x3D2E,
        [0x3FA2] = 0x3F2C, [0x4111] = 0x408B, [0x4290] = 0x4185, [0x4579] = 0x4431, [0x462C] = 0x44DA,
        [0x4831] = 0x47A4, [0x4EB0] = 0x4F0B, [0x4EE6] = 0x4F4E, [0x57E8] = 0x56FA,
        [0x1F7E] = 0x1DBC, [0x3FEF] = 0x3F6D, [0x4536] = 0x43F0, [0x2389] = 0x21DA,
        [0x260A] = 0x2444, [0x3202] = 0x300A, [0x36F6] = 0x359A, [0x414A] = 0x40C2,
        [0x4254] = 0x414A, [0x56C1] = 0x569E, [0x5852] = 0x57F1, [0x58AD] = 0x371B,
        [0x29C5] = 0x27EB, [0x4F39] = 0x4F95, // Stinking Cloud, Cloud Kill (SotSB's square types: CloudTypes)
        [0x3E77] = 0x3CD9, [0x40C0] = 0x403C, [0x49CA] = 0x4931, // 51, 60, 83 Dimension Door: matched in the fight cases
        [0x3337] = 0x31E4, // 41, 46 Dispel Magic (SotSB's square test over three lists: SotsbDispelClouds)
        [0x4BC9] = 0x4C42, // 85 Fire Shield (its letter menu through CotabMenu)
    };

    /// <summary>
    /// The SotSB routines Core runs: the empty one and those of <see cref="SotsbAsCotab"/> that Core models for Curse,
    /// (a touch spell, range byte 255, rolls SotSB's <c>tpov_0145:103a</c> in the resolution: <see cref="SotsbTouch"/>).
    /// That is every id 1..117 (<c>SotsbSpellProgramTests.The_modelled_spells_are_pinned</c>), so false means an id
    /// outside the table.
    /// </summary>
    public bool SotsbModelled(int spell)
    {
        if (spell is < 1 or > SotsbLastId)
            return false;
        ushort r = SotsbRoutines[spell];
        if (r == SotsbEmptyRoutine || SotsbOwn.Contains(r) || SotsbOwn2.Contains(r))
            return true;
        return SotsbAsCotab.TryGetValue(r, out ushort c) && CotabModelledRoutine(c);
    }

    /// <summary>The SotSB routine of <paramref name="spell"/> (DS:8A8E + 4·id); the targets in <see cref="Targets"/>
    /// (DS:8C66 / 8C67), DS:87D8 = the spell.</summary>
    private void SotsbRoutine(int spell, EclCharacter caster)
    {
        ushort r = spell is >= 0 and <= SotsbLastId ? SotsbRoutines[spell] : (ushort)0;
        if (r == SotsbEmptyRoutine)
            return;
        if (SotsbOwnRoutine(r, spell, caster) || SotsbOwnRoutine2(r, spell, caster))
            return;
        if (SotsbModelled(spell) && SotsbAsCotab.TryGetValue(r, out ushort c))
        {
            CotabRoutineAt(c, spell, caster);
            return;
        }
        Diag($"SotSB spell routine {spell} (tpov_0113:{r:x4}): no routine (every id of the table is modelled)");
    }

    /// <summary>The text a spell routine passes to the resolution: PoD's own (<see cref="PodSpellTexts"/>), SotSB's own line (<see cref="SotsbEffectTexts.ForSpell"/>,
    /// "is " + its effect word), else Curse's / PoR's by id.</summary>
    private string? SpellText(int spell) => Dqk ? DqkSpellText(spell) : Pod && PodSpellTexts.TryGetValue(PodId(spell), out var pod) ? pod
        : Sotsb ? SotsbEffectTexts.ForSpell(spell) : Dkk ? DkkSpellText(spell)
        : Cotab && !Pod ? EffectTexts.ForCotabSpell(spell, Cok) : EffectTexts.ForSpell(spell);

    /// <summary>tpov_0113:1403's refusal after the combat-only test: the caster carries effect 0x44 and no item is in
    /// use (DS:8D99 = 0): no cast and no message.</summary>
    public bool SotsbCannotCast(EclCharacter caster) =>
        !UsingItem && EffectHandlers.FindEffect(caster, SotsbNoCastEffect) is not null;
}
