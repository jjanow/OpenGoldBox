using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

// Spells of Pool of Radiance DOS v1.3 (docs/re/spells-effects.md "Spells"): the spell table (DS:31FA + 16·id), the
// combat cast 0x14C0F, the cast 0x27C38, the combat target pick 0x148BE, the resolution 0x278DB, duration 0x277EE,
// range 0x27741, casting level START 0x3262, the memorised-spell removal START 0x202B, and the spell routines (table
// DS:6B84 + 4·id, built at 0x2A42B). Rules cite their addresses; an open question would be marked [?] (none left).

/// <summary>One spell table entry (16 bytes at DS:31FA + 16·id; field names ours).</summary>
public readonly record struct SpellInfo(byte CastClass, byte Level, byte RangeFixed, byte RangeVar, byte DurFixed,
    byte DurVar, byte Area, byte Target, byte Save, byte SaveType, byte Effect, byte WhenCast, byte CastTime,
    byte AiPriority, byte Offensive, byte AiRadius)
{
    public static SpellInfo From(ReadOnlySpan<byte> b) => new(b[0], b[1], b[2], b[3], b[4], b[5], b[6], b[7], b[8], b[9],
        b[10], b[11], b[12], b[13], b[14], b[15]);
}

/// <summary>
/// The spell table read from the player's program: PoR 67 entries (1..56 spells, 57..67 item powers), Curse 100
/// (<see cref="Size"/>; docs/re/cotab-program-tables.md section 2).
/// </summary>
public sealed class SpellTable
{
    /// <summary>PoR's entry count; a table of another size says so in <see cref="Size"/>.</summary>
    public const int Count = 67, EntrySize = 16;
    /// <summary>DS offset of entry 0 (entry id at DS:31FA + 16·id).</summary>
    public const int DsOffset = 0x31FA;

    private readonly SpellInfo[] _e;

    /// <summary>The entries 1..<see cref="Size"/> (ids 1..<paramref name="size"/>, PoR's 67 by default).</summary>
    public int Size { get; }

    public SpellTable(IReadOnlyDictionary<int, SpellInfo> entries, int size = Count)
    {
        Size = size;
        _e = new SpellInfo[size + 1];
        foreach (var (k, v) in entries)
            if (k >= 1 && k <= size)
                _e[k] = v;
    }

    /// <summary>From the data segment bytes (entry 1 onwards: <paramref name="size"/> × 16; PoR DS:31FA + 16).</summary>
    public static SpellTable FromBytes(ReadOnlySpan<byte> entries, int size = Count)
    {
        var d = new Dictionary<int, SpellInfo>();
        for (int i = 1; i <= size && i * EntrySize <= entries.Length; i++)
            d[i] = SpellInfo.From(entries.Slice((i - 1) * EntrySize, EntrySize));
        return new SpellTable(d, size);
    }

    public SpellInfo this[int id] => id >= 0 && id <= Size ? _e[id] : default;
}

/// <summary>What 0x14C0F does with a known spell (<see cref="FightSpells.CombatCastStep"/>).</summary>
public enum CombatCastOutcome { None, CampOnly, CastNow, Begun }

/// <summary>
/// The combat map's target list (0x3045B: the list DS:6718 built around a square with a radius and an icon size, its
/// slots mapped to creatures through DS:65B9). Implemented by the combat-map code (`CombatMap`, read there with its
/// sort 0x2FB80; spells-effects.md "Open").
/// </summary>
public interface IFightTargetList
{
    /// <summary>Creatures in the list built around square (x, y) with <paramref name="radius"/> (icon size 1).</summary>
    IReadOnlyList<EclCharacter> Around(int x, int y, int radius);
    /// <summary>Creatures in the list built around a creature's square with its own icon size (0x31371).</summary>
    IReadOnlyList<EclCharacter> AroundCreature(EclCharacter c, int radius);
}

/// <summary>
/// Casting in a fight (<see cref="IFightSpells"/>), reading the spell table from the player's program. Shares the
/// effect engine <see cref="EffectHandlers"/> (saves, damage, effects) and its RNG.
/// </summary>
public sealed partial class FightSpells : IFightSpells
{
    /// <summary>Creature record offsets: memorised spells 0x17..0x2B (bit 7 = not yet memorised), cleric level 0x96,
    /// magic-user level 0x9B, hit-dice byte 0x73 (Sleep).</summary>
    public static readonly CreatureRef Memorised = CreatureField.SpellsMemorised,
        ClericLevel = CreatureField.Levels,
        MageLevel = CreatureField.Levels + 5,
        HitDice = CreatureField.LevelHighest;
    public const int MemorisedSlots = 21;

    private readonly Func<ushort, ushort> _random;
    /// <summary>The generator the spells draw from (RandSeed DS:599C).</summary>
    internal Func<ushort, ushort> Random => _random;
    private Fight? _fight;

    public FightSpells(SpellTable table, EffectHandlers effects, Func<ushort, ushort> random)
    {
        Table = table;
        Effects = effects;
        _random = random;
        Effects.CasterLevel ??= s => CasterLevel(s);
        Effects.SpellLost ??= (_, spell) => { if (Current is { } cur) RemoveSpell(cur, spell, Effects.KeepCastSpells); };
        Effects.SpellTable ??= table;
    }

    public SpellTable Table { get; }
    public EffectHandlers Effects { get; }

    /// <summary>DS:6DBF: an item is being used (casting level 6, no memorised spell removed). On SotSB the same cell is
    /// DS:8D99, which the effect handlers' casting level reads too (<see cref="EffectHandlers.SotsbCell8D99"/>).</summary>
    public bool UsingItem
    {
        get => _usingItem;
        set
        {
            _usingItem = value;
            if (Effects.Sotsb)
                Effects.SotsbCell8D99 = (byte)(value ? 1 : 0);
            if (Effects.Cok)
                Effects.CokCell711D = value; // CoK's DS:711D, read by its casting level outside the fight too
        }
    }

    private bool _usingItem;

    /// <summary>The spell target list DS:6C94 (count) / DS:6C95 + 4·(i−1); null entries are dropped targets.</summary>
    public List<EclCharacter?> Targets { get; } = [];

    /// <summary>DS:6DB9 / DS:6DBA: the aimed square (the caster's square until an aim moves it; Lightning Bolt's
    /// rebound moves it too).</summary>
    public (int X, int Y) Aim { get; set; }

    /// <summary>
    /// DS:6B84 entry 0, the procedure variable the breath of handler 88 calls for its target pick (0x148BE in a fight,
    /// <see cref="PickAuto"/>). Null = <see cref="PickAuto"/>; the handler oracle tests put a scripted pick here, as
    /// the oracle traps the procedure.
    /// </summary>
    internal Func<Fight, EclCharacter, int, bool>? TargetPick { get; set; }

    /// <summary>PoD: the player's target pick <c>tpov_00a1:1f46</c>(ai 0) as <see cref="FightMenu.AimSpell"/> ran it
    /// (<see cref="PodAim.Pick"/>), taken whole by the next <see cref="Pick"/> for that caster and spell (any next pick
    /// drops it; the menu drops it after its cast); null otherwise.</summary>
    internal (EclCharacter Caster, int Spell, bool Found, List<EclCharacter?> Targets, (int X, int Y) Square, byte MultiTarget,
        bool OverBudget)? PodPlayerPick { get; set; }

    /// <summary>[Test seam] Replaces the spell routine <see cref="CastNow"/> runs, as the cast oracles trap it.</summary>
    internal Action<int>? RoutineHook { get; set; }

    public event Action<EclCharacter, int, EffectEvent>? Event;

    /// <summary>
    /// SotSB's spell-routine messages (<c>tpov_0151:173f</c> / <c>:270f</c>, read s173): the creature, the spell and the
    /// text key (<see cref="SotsbEffectTexts"/>; parts joined by <see cref="SotsbEffectTexts.Join"/>). Raised with
    /// <see cref="EffectEvent.Other"/>, which shows nothing of its own.
    /// </summary>
    public event Action<EclCharacter, int, string>? SotsbMessage;

    /// <summary>A SotSB routine's message line: <see cref="EffectEvent.Other"/>, then <see cref="SotsbMessage"/>.</summary>
    private void SotsbSay(EclCharacter who, int spell, string key)
    {
        Event?.Invoke(who, spell, EffectEvent.Other);
        SotsbMessage?.Invoke(who, spell, key);
    }
    /// <summary>[Display hook] 0x27D48: the cast message (caster, spell) shown before the target pick when the spell
    /// is not cast from an item or scroll (DS:6DBF = 0).</summary>
    public Action<EclCharacter, int>? Announce { get; set; }
    /// <summary>[Display hook] The end of a cast, after its routine or after the abort (0x27F44–0x27F5C, every way out of
    /// 0x27C38): START 0x2383 clears the message rows 10–21 and, in a fight, row 23 (the spell label) is cleared.</summary>
    public Action<EclCharacter>? CastDone { get; set; }
    /// <summary>[Display hook] 0x22B58: an item with a power (DS:6DBF = 1, not a scroll) is about to be used (user, item).</summary>
    public Action<EclCharacter, byte[]>? ItemUsed { get; set; }
    public List<string> Diagnostics { get; } = [];

    private EclCharacter? Current => Effects.CurrentCharacter();
    private FightState F => _fight?.State ?? (Pod ? Effects.SharedState : _scratch);
    private readonly FightState _scratch = new();
    /// <summary>The effect engine's fight flag (Curse's castable test reads it; the Client's Cast list too).</summary>
    public bool InCombat => Effects.InCombat;

    private byte Dice(int n, int s) => FightRules.Dice(_random, (byte)n, (byte)s);
    private void Diag(string s)
    {
        if (!Diagnostics.Contains(s))
            Diagnostics.Add(s);
    }

    internal void Bind(Fight fight)
    {
        if (!ReferenceEquals(_fight, fight))
        {
            _fight = fight;
            Effects.Attach(fight);
        }
    }

    // ---- Spell lists --------------------------------------------------------------------------------------------

    /// <summary>
    /// The combat Cast's list (0x14C0F → 0x239D6 kind 0, built by 0x275B4): every memorised slot 0x17..0x2B whose byte
    /// is 1..0x7F, in slot order, duplicates kept (0x272A5 appends each, a level heading before a change of level, and
    /// stores the id AND 0x7F at DS:476A). No "when" filter (0x14C0F refuses a camp-only spell after the pick) and no
    /// cast-allowed test (the menu offers Cast only with +1 set, 0x9B21). Checked under emulation
    /// (CombatCastProgramTests, list cases).
    /// </summary>
    public IReadOnlyList<int> Castable(Fight fight, EclCharacter caster) =>
        Cotab ? CotabCastList(caster, InCombat).Select(r => r.Id).ToList() : MemorisedList(caster);

    /// <summary>0x275B4(0): the memorised list's ids (see <see cref="Castable"/>).</summary>
    public static List<int> MemorisedList(EclCharacter caster)
    {
        var ids = new List<int>();
        for (int i = 0; i < SlotCount(caster); i++)
        {
            byte s = caster[Memorised + i];
            if (s is > 0 and < 0x80)
                ids.Add(s);
        }
        return ids;
    }

    /// <summary>START 0x202B: the first memorised slot holding <paramref name="spell"/> (exact byte) is cleared, or kept
    /// pending (bit 7) for the next rest. <paramref name="keepCast"/>: the session's rest re-memorising
    /// (<see cref="EclMemory.KeepCastSpells"/>); null = the program's rule, PoD's (tpov_00ec:186d) and
    /// Death Knights' (tpov_00cf:17c4) creatures keep it with bit 7, the others' slot is emptied.</summary>
    public static void RemoveSpell(EclCharacter c, int spell, bool? keepCast) =>
        RemoveSpell(c, spell, keepCast ?? (ReferenceEquals(c.Layout, CreatureLayout.Pod) || ReferenceEquals(c.Layout, CreatureLayout.Dkk) || ReferenceEquals(c.Layout, CreatureLayout.Dqk)));

    /// <summary>START 0x202B (<paramref name="keep"/> false) or PoD's tpov_00ec:186d (true): the first memorised slot
    /// holding <paramref name="spell"/> (exact byte, so a pending one never matches) is cleared, or gets bit 7.</summary>
    public static void RemoveSpell(EclCharacter c, int spell, bool keep)
    {
        for (int i = 0; i < SlotCount(c); i++)
            if (c[Memorised + i] == (byte)spell)
            {
                c[Memorised + i] = keep ? (byte)(spell | 0x80) : (byte)0;
                return;
            }
    }

    /// <summary>The record's memorised slots: PoR 21 (START 0x202B), Curse 84 (tpov_00ed:1520 loops 0..0x53 from
    /// +0x1E, the first exact match cleared; the same rule).</summary>
    public static int SlotCount(EclCharacter c) => c.Layout?.Slot(CreatureField.SpellsMemorised)?.Count ?? MemorisedSlots;

    // ---- Levels, range, duration ------------------------------------------------------------------------------------

    /// <summary>
    /// START 0x3262: the current character's casting level: class 0 → cleric level 0x96, 1 → magic-user level 0x9B,
    /// 2 → 12; while an item is used (DS:6DBF) any class but 2 gives 6. Another class byte leaves it unset (stack
    /// residue, rule (b), 0 here): v1.3's table holds only classes 0, 1 and 2 (ids 0..67; read s173).
    /// </summary>
    public byte CasterLevel(int spell)
    {
        var cur = Current;
        if (Pod)
            return PodLevelOf(cur, spell, false);
        if (Sotsb)
            return SotsbCasterLevel(cur, Table[spell].CastClass, UsingItem);
        if (Dkk) // tpov_00cf:2c33
            return DkkCasterLevel(cur, spell, Table[spell].CastClass, UsingItem, _fight?.Memory ?? Effects.Session);
        if (Cok) // tpov_00e6:29fe (the moons, the knight; Curse's would read PoR's level bytes)
            return CokCasterLevel(cur, Table[spell].CastClass, UsingItem, _fight?.Memory ?? Effects.Session);
        if (Cotab)
            return CotabCasterLevel(cur, Table[spell].CastClass, UsingItem);
        byte lvl = Table[spell].CastClass switch
        {
            0 => cur?[ClericLevel] ?? 0,
            1 => cur?[MageLevel] ?? 0,
            2 => 12,
            _ => 0,
        };
        if (UsingItem && Table[spell].CastClass != 2)
            lvl = 6;
        return lvl;
    }

    /// <summary>
    /// 0x27741: range in squares: fixed + per-level × casting level (byte), or with an item per-level × 6 + fixed; 0 with
    /// an area byte ≠ 0 → 1; 255 (an attack-roll spell) → 1.
    /// </summary>
    public byte Range(int spell)
    {
        if (Pod)
            return PodRange(spell);
        if (Sotsb)
            return SotsbRange(spell);
        var t = Table[spell];
        byte r = !UsingItem ? (byte)(t.RangeFixed + t.RangeVar * CasterLevel(spell)) : (byte)(t.RangeVar * 6 + t.RangeFixed);
        if (r == 0 && t.Area != 0)
            r = 1;
        if (r == 0xFF)
            r = 1;
        return r;
    }

    /// <summary>
    /// 0x277EE: duration in minutes. Spell 40: 1d6 × 10; 57 and 61: 5d4; 59: 1d4 × 10 + 40; 63: in a fight 2d10 × 10,
    /// else (1d10 + 10) × 10; 67: 1440; else fixed + per-level × casting level (16-bit).
    /// </summary>
    public ushort Duration(int spell) =>
        Pod ? PodDuration(spell) : Sotsb ? SotsbDuration(spell) : Dkk ? DkkDuration(spell) : Cok ? CokDuration(spell) : PorDuration(spell);

    /// <summary>CoK's <c>tpov_00ba:0f78</c>: PoR's cases plus spell 26 → 3780 minutes (0xEC4, as SotSB's). Oracle:
    /// tools/scripts/cok_s1_oracle.py (CokS1OracleTests.Duration_matches_the_program).</summary>
    private ushort CokDuration(int spell) => spell == 0x1A ? (ushort)0xEC4 : PorDuration(spell);

    private ushort PorDuration(int spell) => spell switch
    {
        0x28 => (ushort)(Dice(1, 6) * 10),
        0x39 or 0x3D => Dice(5, 4),
        0x3B => (ushort)(Dice(1, 4) * 10 + 0x28),
        0x3F => InCombat ? (ushort)(Dice(2, 10) * 10) : (ushort)((Dice(1, 10) + 10) * 10),
        0x43 => 0x5A0,
        _ => (ushort)(Table[spell].DurFixed + Table[spell].DurVar * CasterLevel(spell)),
    };

    // ---- Seam members for the menu and the AI -------------------------------------------------------------------

    /// <summary>Table byte 11 ("when") ≠ 0: castable in a fight (0x14C0F refuses 0).</summary>
    public bool UsableInCombat(int spell) => Table[spell].WhenCast != 0;

    /// <summary>Casting delay in initiative steps: table byte 12 div 3 (0x14C0F).</summary>
    public int CastingTime(int spell) => Table[spell].CastTime / 3;

    /// <summary>Table bytes 13–15 the AI reads (0xAEAB): priority, needs targets, area.</summary>
    public (byte Priority, byte Targeted, byte Area) AiInfo(int spell) =>
        (Table[spell].AiPriority, Table[spell].Offensive, Table[spell].AiRadius);

    /// <summary>Table bytes 8 and 9 (save, save type) for Curse's AI area test (<c>tpov_005a:02af</c>).</summary>
    public (byte Save, byte SaveType) AiSaveInfo(int spell) => (Table[spell].Save, Table[spell].SaveType);

    /// <summary>0x27741 with <paramref name="caster"/> as the current character (casting level START 0x3262).</summary>
    public int Range(Fight fight, EclCharacter caster, int spell)
    {
        Bind(fight);
        var saved = fight.State.Current;
        fight.State.Current = caster;
        try
        {
            return Range(spell);
        }
        finally
        {
            fight.State.Current = saved;
        }
    }

    // CastAuto (0x14C0F with ai = 1), the AI's aim 0x14611, the cure test 0x143F3 and the item use 0x22AC4 are in
    // FightSpells.Ai.cs.

    // ---- Casting in a fight -------------------------------------------------------------------------------------

    /// <summary>
    /// The menu's and AI's cast (0x14C0F) at a creature target or a square: a spell the table does not allow in a
    /// fight (+11 = 0) is refused. Casting time ÷ 3 = 0: cast at once (<see cref="CastNow"/>) and the actions end
    /// (START 0x31D7). Otherwise the caster begins casting: combat record +0 = spell, initiative − delay (at least 1);
    /// the cast happens when its turn comes again (<see cref="ContinueCasting"/>). Returns true when cast or begun.
    /// </summary>
    public bool Cast(Fight fight, EclCharacter caster, int spell, EclCharacter? target, (int X, int Y)? square) =>
        Begin(fight, caster, spell, () => Pick(fight, caster, spell, target is null ? [] : [target], square));

    /// <summary>
    /// [Seam addition] As <see cref="Cast"/> with every pick of a several-target spell (area modes 1–7 take up to
    /// (area AND 3) + 1 creatures, 0x148BE).
    /// </summary>
    public bool CastOn(Fight fight, EclCharacter caster, int spell, IReadOnlyList<EclCharacter> targets) =>
        Begin(fight, caster, spell, () => Pick(fight, caster, spell, targets, null));

    /// <summary>
    /// [Seam addition] The turn of a creature that began casting (combat record +0 &gt; 0): the menu (0x9B21) and the AI
    /// cast the spell now (0x27C38) and the actions end. False when there was no spell being cast.
    /// </summary>
    public bool ContinueCasting(Fight fight, EclCharacter caster, int spell, IReadOnlyList<EclCharacter> targets, (int X, int Y)? square)
    {
        Bind(fight);
        var rec = fight.Record(caster);
        if (spell == 0)
            return false;
        CastNow(fight, caster, spell, () => Pick(fight, caster, spell, targets, square));
        FightRules.EndActions(rec);
        return true;
    }

    private bool Begin(Fight fight, EclCharacter caster, int spell, Func<bool> pick)
    {
        Bind(fight);
        var rec = fight.Record(caster);
        switch (CombatCastStep(this, rec, spell, out sbyte initiative))
        {
            case CombatCastOutcome.CastNow:
                CastNow(fight, caster, spell, pick);
                FightRules.EndActions(rec); // START 0x31D7: done = its result, always 1, picked or not
                return true;
            case CombatCastOutcome.Begun:
                Event?.Invoke(caster, spell, EffectEvent.BeginsCasting);
                // The turn ends with the actions not over: the creature is picked again this round (an AI cast too,
                // DOSBox fight_casts q29 → q30: the charmed cleric's Bless).
                fight.Postpone(caster, initiative);
                return true;
            default:
                // CampOnly: the program shows its camp-only message for ai = 1 too; the AI never gets here (0xB105 →
                // 0xAEAB: every camp-only spell has AI priority 0, below the lowest pass).
                return false;
        }
    }

    /// <summary>
    /// 0x14C0F(spell, ai, var done) once the spell is known (the menu's list pick, or the AI's): spell 0 → nothing
    /// (done 0). Table byte 11 ("when", DS:3205 + 16·spell) = 0 → <see cref="CombatCastOutcome.CampOnly"/> (the
    /// camp-only message, START 0x2233; done 0). Delay = byte 12 (DS:3206) div 3; 0 → <see cref="CombatCastOutcome.CastNow"/>:
    /// the caller runs 0x27C38(spell, ai, 1, var done) and START 0x31D7 (actions end, done := 1). Else
    /// <see cref="CombatCastOutcome.Begun"/>: done := 1, the begins-casting message (START 0x228C, colour 10, pause),
    /// +0 := spell (set here) and <paramref name="initiative"/> := +3 − delay when +3 (signed) &gt; delay, else 1, for
    /// the caller to store. With ai = 0 the program redraws after the pick and before any of this (START 0x3728, the
    /// map 0x319D2(caster, 3, 1), START 0x1583(caster)): the Client's. Ids above 67 read past the table in the program;
    /// the table here gives them 0 (camp only; not reached: the list never holds one; the program's AI might draw a pending
    /// 0x80 + id byte, which Core's AI never picks: spells-effects.md "Combat cast").
    /// Checked under emulation for ids 0..67 (CombatCastProgramTests).
    /// </summary>
    public static CombatCastOutcome CombatCastStep(IFightSpells spells, CombatRecord rec, int spell, out sbyte initiative)
    {
        initiative = rec.InitiativeValue;
        if (spell <= 0)
            return CombatCastOutcome.None;
        if (!spells.UsableInCombat(spell))
            return CombatCastOutcome.CampOnly;
        int delay = spells.CastingTime(spell);
        if (delay == 0)
            return CombatCastOutcome.CastNow;
        rec[CombatRecord.SpellCast] = (byte)spell;
        initiative = rec.InitiativeValue > delay ? (sbyte)(rec.InitiativeValue - delay) : (sbyte)1;
        return CombatCastOutcome.Begun;
    }

    /// <summary>
    /// 0x27C38 in a fight, after the target pick: not picked → the spell is aborted and lost (the AI path; the menu
    /// asks first). Picked → the caster's invisibility goes (0x2BEBC), the memorised copy is removed from the current
    /// character (START 0x202B; not while an item is used), DS:681B = spell, the spell routine runs, then DS:681B and
    /// DS:6820 = 0. Returns true when the routine ran.
    /// </summary>
    public bool CastNow(Fight fight, EclCharacter caster, int spell, Func<bool> pick)
    {
        Bind(fight);
        var saved = fight.State.Current;
        fight.State.Current = caster;
        try
        {
            // Curse (tpov_00c2:12e1): a carrier of effect 0x4A miscasts on 1d2 = 1 before the cast message: no pick,
            // no routine, the memorised copy kept.
            // SotSB (tpov_0113:1403): a carrier of effect 0x44 casts nothing, with no message, nothing lost.
            if (Sotsb && !Pod ? SotsbCannotCast(caster) : Cotab && !Pod && !Dkk && CotabMiscasts(caster, spell)) // PoD tpov_00bb:121c: no effect test
            {
                CastDone?.Invoke(caster);
                return false;
            }
            if (!UsingItem && !Gtsf)
                Announce?.Invoke(caster, spell);
            if (!pick())
            {
                if (_gtsfAuto) // tpov_00d3:1356: the computer's spell with nobody to aim at is not cast and not lost
                    return false;
                Event?.Invoke(caster, spell, EffectEvent.SpellAborted);
                if (!UsingItem)
                    RemoveSpell(caster, spell, Effects.KeepCastSpells);
                CastDone?.Invoke(caster); // 0x27F41 → 0x27F44: the way out is the same as after a routine
                return false;
            }
            if (!UsingItem && Gtsf)
                Announce?.Invoke(caster, spell); // tpov_00d3:1356: after the pick
            // 0x27D9C–0x27E00 (in a fight): the caster faces the aimed square DS:6DB9/6DBA, the first direction whose
            // cone holds it (0x300CD), set through 0x31232 (+9 = d); its own square gives 0.
            // PoD tpov_00bb:121c (:135a): spell 0x7C skips this whole block (the facing, the sound and the flight); its
            // routine :5eb8 draws its own bursts and leaves the facing as it was (cast_fight.json, s187).
            if (InCombat && fight.Map is { } map && map.OnMap(caster) && !(Pod && spell == 0x7C))
            {
                var (cx, cy) = map.Position(caster);
                var (ax, ay) = Aim;
                if (!Gtsf || (cx, cy) != (ax, ay)) // Gateway: aimed at its own square it keeps its facing
                    fight.Record(caster)[CombatRecord.Facing] = fight.DqkFacing(caster, map.DirectionToward(cx, cy, ax, ay));
                fight.State.Posed?.Invoke(caster); // 0x27E00: frame 1, so the cell is redrawn in the action pose
                // 0x27E05–0x27E56: the cast's flight to the aim, resident; Fireball (47) and Lightning Bolt (51) have
                // their own cue (docs/re/sound.md section 2.4).
                var cue = spell switch { 0x57 when Gtsf => Sound.SoundCue.Fireball, 47 => Sound.SoundCue.Fireball, 51 => Sound.SoundCue.LightningBolt, _ => Sound.SoundCue.Cast };
                // 0x27E37–0x27E4D: the moving icon (cell 0x12 = COMSPR 5, built by 0x257E at 0x27DA9) from the caster's
                // square to the aimed one, 4 frames, 30 ms. Aimed at its own square the icon draws nothing and the
                // bracket closes before the driver's first tick: no cast tune (DOSBox-X s43).
                var flight = Pod ? FlightAnimation.PodCast(PodId(spell), cx, cy, ax, ay, fight.Record(caster)[CombatRecord.Facing])
                    : FlightAnimation.Spell(cx, cy, ax, ay);
                if (Pod)
                {
                    // PoD tpov_00bb:1407–:144c: the sound by spell (DS:3E00 / DS:3DFA / DS:3DEE; DigPak, no resident
                    // bracket), then the flight (its own pictures, FlightAnimation.PodCast); the burst spells'
                    // tpov_00ec:3b46 (:1451–:14cb), which starts with DS:3E00 and draws Random per cell
                    fight.State.Sound.PodEffect(Sound.PodSoundWords.CastFor(spell));
                    fight.State.Flight?.Invoke(flight);
                    PodCastBurst(spell, (sbyte)(byte)ax, (sbyte)(byte)ay);
                }
                else if (flight.DrawsNothing)
                    fight.State.Sound.EmptyResident(cue);
                else
                {
                    fight.State.Sound.BeginResident();
                    fight.State.Sound.Cue(cue);
                    fight.State.Flight?.Invoke(flight);
                    fight.State.Sound.EndResident();
                }
            }
            Effects.RemoveInvisibility(caster);
            if (!UsingItem)
                RemoveSpell(caster, spell, Effects.KeepCastSpells);
            Event?.Invoke(caster, spell, EffectEvent.SpellCast);
            Effects.Cells.Spell = (byte)spell;
            // Curse: the flight's dead frame is what the cone's range word reads (CotabConeResidue)
            _cotabCastFlight = Cotab && InCombat && fight.Map is { } fm && fm.OnMap(caster) && !(Pod && spell == 0x7C); // PoD 0x7C: no flight
            try
            {
                if (RoutineHook is { } hook)
                    hook(spell);
                else
                    Routine(spell, caster);
            }
            finally
            {
                _cotabCastFlight = false;
            }
            Effects.Cells.Spell = 0;
            Effects.Cells.MultiTarget = 0;
            CastDone?.Invoke(caster);
            return true;
        }
        finally
        {
            fight.State.Current = saved;
        }
    }

    // ---- Target pick (0x148BE) --------------------------------------------------------------------------------------

    /// <summary>
    /// 0x148BE with the aim (0x14611) already made by the caller: DS:6820 = 0, list cleared. Area mode = area AND 0x0F:
    /// 0 → the caster. 0x0F → the creature aimed at (combat record +0x0A of the caster); without one, the list around
    /// the aimed square with radius 0 (DS:6820 = 1). 8–0x0E → the list around the aimed square (or the creature's) with
    /// radius mode AND 7 (DS:6820 = 1). 1–7 → up to (area AND 3) + 1 picks, a creature already in the list is not
    /// taken twice. False (not picked) when the list stays empty or the aim failed.
    /// </summary>
    public bool Pick(Fight fight, EclCharacter caster, int spell, IReadOnlyList<EclCharacter> aimed, (int X, int Y)? square)
    {
        var handed = PodPlayerPick;
        PodPlayerPick = null;
        if (handed is { } pp && ReferenceEquals(pp.Caster, caster) && pp.Spell == spell)
        {
            // PoD: the spell unit's pick DS:AB3E entry 0 is tpov_00a1:1f46 itself; the player's run of it
            // (FightMenu.PodAimSpell) is handed over whole: its list, square and DS:A7DC
            Targets.Clear();
            Targets.AddRange(pp.Targets);
            Aim = pp.Square;
            Effects.Cells.MultiTarget = pp.MultiTarget;
            CotabPickOverBudget = pp.OverBudget;
            return pp.Found;
        }
        // DS:6DB9/6DBA: the caster's square (0x148E2), then the square of the last aim made (0x14874).
        Targets.Clear();
        Effects.Cells.MultiTarget = 0;
        if (fight.Map is { } fm && fm.OnMap(caster))
            Aim = fm.Position(caster);
        if (square is { } aimSq)
            Aim = aimSq;
        else if (aimed.Count > 0 && fight.Map is { } am && (Dkk || am.OnMap(aimed[^1]))) // DKoK tpov_0089:1ff7: a body's slot square too (Stone to Flesh)
            Aim = am.Position(aimed[^1]);
        int mode = Table[spell].Area & 0x0F;
        if (mode == 0)
        {
            Targets.Add(caster);
            return true;
        }
        if (mode == 0x0F)
        {
            if (aimed.Count > 0)
            {
                fight.Record(caster).Other = aimed[0];
                Targets.Add(aimed[0]);
                return true;
            }
            if (square is not { } sq)
                return false;
            Targets.AddRange(Around(fight, sq, 0));
            Effects.Cells.MultiTarget = 1;
            return true;
        }
        if (mode is >= 8 and <= 0x0E)
        {
            (int X, int Y)? centre = square;
            if (centre is null && aimed.Count > 0 && fight.Map is { } map)
                centre = map.Position(aimed[0]);
            if (centre is not { } c)
                return false;
            Targets.AddRange(Around(fight, c, mode & 7));
            Effects.Cells.MultiTarget = 1;
            return true;
        }
        if (Cotab && mode == CotabBudgetMode)
        {
            // Curse's budget pick (tpov_008d:2231 mode 5): the creatures aimed are the list, picked even when empty
            Targets.AddRange(aimed);
            return true;
        }
        int picks = (Table[spell].Area & 3) + 1;
        foreach (var a in aimed)
        {
            if (picks == 0)
                break;
            if (!Targets.Contains(a))
                Targets.Add(a);
            picks--;
        }
        return Targets.Count > 0;
    }

    private IReadOnlyList<EclCharacter> Around(Fight fight, (int X, int Y) sq, int radius)
    {
        if (fight.Geometry is IFightTargetList tl)
            return tl.Around(sq.X, sq.Y, radius);
        if (fight.Map is { } map)
        {
            Diag("area target list (0x3045B) not available (tests: FightKit's CombatMap gives it): creatures within the map distance taken instead");
            return fight.List.Where(c => map.OnMap(c) &&
                map.Distance(sq.X, sq.Y, map.Position(c).X, map.Position(c).Y) <= radius).ToList();
        }
        Diag("area spells without a combat map (tests): no targets");
        return [];
    }

    // ---- Resolution (0x278DB) -----------------------------------------------------------------------------------

    /// <summary>Called at each <see cref="Resolve"/> with its arguments (spell, strength, removal, damage, element):
    /// an observer for the oracle tests; nothing in play sets it.</summary>
    public Action<int, byte, bool, byte, byte>? ResolveObserver { get; set; }

    /// <summary>
    /// 0x278DB: element mask DS:6819 = <paramref name="element"/> (0 when there is no damage); nothing without targets.
    /// Effect strength = <paramref name="strength"/> or, when 0, the casting level. For each target still in the list:
    /// a save (type +9, modifier 0) when the table's save byte (+8) is set; for a spell with fixed range 255 the target's
    /// stats are recalculated, its class 0x0B effects run and the caster's attack roll (0x2BBA1) against its AC byte
    /// 0x111 must hit, else damage is 0 (for this and every later target) and it counts as saved; damage &gt; 0 is dealt
    /// as non-weapon damage (reduction = save byte); with an effect id (+10) the effect is added (0x2C540) for the
    /// spell's duration, the save byte deciding whether a save negates. Then DS:6819 = 0.
    /// Draws per target: the save 1d20, the attack 1d20, the duration dice (spells 40, 57, 59, 61, 63).
    /// </summary>
    public void Resolve(int spell, byte strength, bool onRemove, byte damage, byte element, EclCharacter caster)
    {
        ResolveObserver?.Invoke(spell, strength, onRemove, damage, element);
        if (Pod)
        {
            PodResolve(spell, strength, onRemove, damage, element, caster);
            return;
        }
        var info = Table[spell];
        F.DamageFlags = damage == 0 ? (byte)0 : element;
        if (Targets.Count == 0)
            return;
        byte level = strength == 0 ? CasterLevel(spell) : strength;
        foreach (var t in Targets.ToList())
        {
            if (t is null)
                continue;
            bool saved = info.Save != 0 && Effects.SavingThrow(t, info.SaveType, 0);
            if (Table[Effects.Cells.Spell].RangeFixed == 0xFF && Sotsb)
            {
                if (!SotsbTouch(t, caster))
                {
                    damage = 0;
                    saved = true;
                }
            }
            else if (Table[Effects.Cells.Spell].RangeFixed == 0xFF)
            {
                // PoR's class 0x0B dispatcher 0x2B1E4 recalculates the target itself; Curse's tpov_00c2:0f7f calls the
                // recalculation tpov_00ed:0c20 before its class 0x0B (tpov_00e3:0414 does not)
                if (_fight is { Program: FightProgram.Cotab } rf)
                    rf.Recalculate?.Invoke(t);
                Effects.Trigger(FightRules.TriggerDefenderAc, t, F);
                // Curse's cast rolls with its own roll tpov_00e3:1245 (tpov_00c2:0f7f), the modifier cells $7F70 / $7F71
                if (_fight is { Program: FightProgram.Cotab } cf ? !cf.AttackRollCotab(caster, t, t[FightRules.Ac])
                    : !FightRules.AttackRoll(caster, t, t[FightRules.Ac], F, _fight?.Memory ?? new EclMemory(), _random, Effects))
                {
                    damage = 0;
                    saved = true;
                }
            }
            if (damage > 0)
                Effects.NonWeaponDamage(t, damage, info.Save, saved);
            if (Dkk && spell == DkkInvisibilityToAnimals && !CotabAsProgram)
                Effects.EmitLine(t, EffectEvent.EffectGained, SpellText(spell)); // original bug, fixed: no paralysing touch
            else if (info.Effect > 0)
                Effects.AddEffectWithMessage(t, Dkk && spell == DkkFeeblemind && !Effects.DkkFeeblemindAsProgram
                    ? EffectHandlers.DkkFeeblemindEffect : info.Effect, Duration(spell), level, onRemove, info.Save, saved,
                    EffectEvent.EffectGained, SpellText(spell));
        }
        F.DamageFlags = 0;
    }

    /// <summary>0x27F67: Bless / Curse on one side: DS:6820 = 1; targets not on <paramref name="side"/> leave the list,
    /// and for Bless (spell 1; on CoK also 105, tpov_00ba:1e34 calling tpov_00e6:26e2) in a fight also those with an
    /// enemy beside them (START 0x2FD3 radius 1); then
    /// <see cref="Resolve"/> with nothing extra.</summary>
    private void CastOneSide(int side, EclCharacter caster)
    {
        Effects.Cells.MultiTarget = 1;
        for (int i = 0; i < Targets.Count; i++)
        {
            var t = Targets[i];
            if (t is null)
                continue;
            if (t[FightRules.Hostile] != (byte)side ||
                ((Effects.Cells.Spell is 1 || (Cok && Effects.Cells.Spell == 0x69)) && InCombat && EnemiesBeside(t) > 0))
                Targets[i] = null;
        }
        Resolve(Effects.Cells.Spell, 0, false, 0, 0, caster);
    }

    /// <summary>START 0x2FD3 with radius 1: creatures of the other side (START 0x2F57) in the creature's target list.</summary>
    private int EnemiesBeside(EclCharacter c)
    {
        byte other = c[FightRules.Hostile] == 0 ? (byte)1 : (byte)0;
        if (_fight?.Geometry is IFightTargetList tl)
            return tl.AroundCreature(c, 1).Count(x => x[FightRules.Hostile] == other);
        Diag("Bless's enemy-beside test (START 0x2FD3) without the combat map's target list (tests): 0");
        return 0;
    }

    private EclCharacter? First => Targets.Count > 0 ? Targets[0] : null;

    // ---- Spell routines (DS:6B84 + 4·id) ----------------------------------------------------------------------------

    /// <summary>Spell ids with a routine modelled here.</summary>
    public static readonly int[] Modelled =
    [
        1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31,
        32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60,
        61, 62, 63, 64, 65, 66, 67,
    ];

    /// <summary>The routine of a spell; the targets are in <see cref="Targets"/>, DS:681B = spell. Curse's
    /// (<see cref="Cotab"/>) go through its own routine table (<see cref="CotabRoutine"/>).</summary>
    public void Routine(int spell, EclCharacter caster)
    {
        if (Pod)
            PodRoutine(spell, caster);
        else if (Sotsb)
            SotsbRoutine(spell, caster);
        else if (Dkk)
            DkkRoutine(spell, caster); // DS:C150 (FightSpells.DkkE2.cs)
        else if (Cok)
            CokRoutine(spell, caster);
        else if (Cotab)
            CotabRoutine(spell, caster);
        else
            PorRoutine(spell, caster);
    }

    private void PorRoutine(int spell, EclCharacter caster)
    {
        switch (spell)
        {
            case 1: // 0x28027 Bless: the caster's side
                CastOneSide(caster[FightRules.Hostile], caster);
                return;
            case 2: // 0x28058 Curse: the other side (START 0x2F57)
                CastOneSide(caster[FightRules.Hostile] == 0 ? 1 : 0, caster);
                return;
            case 3: // 0x28083 Cure Light Wounds: first target healed 1d8 (0x2C647, no bypass); message
                if (Targets.Count > 0 && First is { } h && Effects.RestoreHitPoints(h, Dice(1, 8), false))
                    Event?.Invoke(h, spell, EffectEvent.Healed);
                return;
            case 4: // 0x280BF Cause Light Wounds: 1d8 (count to DS:681C), element 8
                F.DamageDice = 1;
                Resolve(spell, 0, false, Dice(1, 8), 8, caster);
                return;
            case 5 or 11 or 18 or 22 or 29: // 0x28101: plain resolution
            case 6 or 7 or 16 or 17 or 52 or 53 or 54: // 0x2813B
            case 8: // 0x2817A
            case 19: // 0x284B1
            case 24 or 25: // 0x28801, 0x2883A
            case 30 or 50: // 0x28A2E
            case 31: // 0x28A67
            case 33: // 0x28AE4
                Resolve(spell, 0, false, 0, 0, caster);
                return;
            case 9: // 0x281A8 Burning Hands: damage = casting level, element 9
                Resolve(spell, 0, false, CasterLevel(spell), 9, caster);
                return;
            case 10: // 0x281F5 Charm Person
                CharmPerson(spell, caster);
                return;
            case 12: // 0x282BD Enlarge
                Enlarge(spell);
                return;
            case 13: // 0x28386 Reduce: first target fails a save vs. 4 and loses an Enlarge (0x2BF6B) → message
                if (Targets.Count > 0 && First is { } r && !Effects.SavingThrow(r, 4, 0) && RemoveWithMessage(r, 0x0C))
                    Event?.Invoke(r, spell, EffectEvent.SpellReduced);
                return;
            case 14: // 0x283F0 Friends: first target's Charisma + 2d4 (at most 25); effect strength = the old value
            {
                // With no target the program still draws the 2d4 on the stale DS:6C95; Core draws and affects nobody (s53)
                byte add = Dice(2, 4);
                if (First is not { } t14)
                    return;
                byte old = t14[EffectHandlers.Cha];
                t14[EffectHandlers.Cha] = (byte)(t14[EffectHandlers.Cha] + add);
                if (t14[EffectHandlers.Cha] > 0x19)
                    t14[EffectHandlers.Cha] = 0x19;
                Resolve(spell, old, true, 0, 0, caster);
                return;
            }
            case 15: // 0x28451 Magic Missile: (level ÷ 2) d4 (count to DS:681C) + level ÷ 2, element 8
            {
                byte lvl = CasterLevel(spell);
                F.DamageDice = (byte)(lvl >> 1);
                byte d = (byte)(Dice(lvl >> 1, 4) + (lvl >> 1));
                Resolve(spell, 0, false, d, 8, caster);
                return;
            }
            case 20: // 0x284DF Shocking Grasp: casting level + 1d8 (count to DS:681C), element 0x0C (attack roll: range 255)
            {
                byte lvl = CasterLevel(spell);
                F.DamageDice = 1;
                byte d = (byte)(lvl + Dice(1, 8));
                Resolve(spell, 0, false, d, 0x0C, caster);
                return;
            }
            case 21: // 0x28533 Sleep
                Sleep(spell, caster);
                return;
            case 23 or 49: // 0x28670 Hold Person
                HoldPerson(spell);
                return;
            case 26: // 0x28873 Slow Poison
                SlowPoison(spell, caster);
                return;
            case 27: // 0x28927 Snake Charm
                SnakeCharm(spell, caster);
                return;
            case 28: // 0x289DB Spiritual Hammer: resolution with removal on, then handler 0x17 on the first target
                Resolve(spell, 0, true, 0, 0, caster);
                if (First is { } t28)
                    Effects.CallHandler(0x17, t28, null, false);
                return;
            case 32: // 0x28AA2 Mirror Image: strength 1d4 (images)
                Resolve(spell, Dice(1, 4), false, 0, 0, caster);
                return;
        }
        if (MoreRoutine(spell, caster))
            return;
        Diag($"spell routine {spell} not modelled: past the table's ids 1..67 (never cast in v1.3)");
    }

    /// <summary>0x2BF6B: the first record of the effect leaves (with a message) when the creature has one.</summary>
    internal bool RemoveWithMessage(EclCharacter c, byte id)
    {
        if (EffectHandlers.FindEffect(c, id) is not { } n)
            return false;
        Event?.Invoke(c, 0, EffectEvent.SpellEffectRemoved);
        Effects.RemoveEffect(c, id, n);
        return true;
    }

    /// <summary>
    /// 0x281F5: a first target of type (0x9F) above 1 or size (0x6C) above 1 is unaffected (message). Else resolution
    /// with strength = casting level + the caster's hostile byte (signed) × 128 (byte), removal on; then, when the
    /// target has a charm (0x0B), its handler runs on it (not removed).
    /// </summary>
    private void CharmPerson(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if (t[EffectHandlers.CreatureType] > 1 || t[EffectHandlers.Size] > 1)
        {
            Event?.Invoke(t, spell, EffectEvent.Unaffected);
            return;
        }
        if (Gtsf && EffectHandlers.FindEffect(t, 0x0B) is not null)
            GtsfTakeOff(t, 0x0B); // tpov_00d3:205a: an older charm goes first
        byte strength = (byte)(CasterLevel(spell) + ((sbyte)caster[FightRules.Hostile] << 7));
        Resolve(spell, strength, true, 0, 0, caster);
        if (EffectHandlers.FindEffect(t, 0x0B) is { } n)
            Effects.CallHandler(0x0B, t, n, false);
    }

    /// <summary>
    /// 0x282BD: Strength 18 with the exceptional part (DS:4845) by casting level (1 → 0, 2 → 1, 3 → 51, 4 → 76, 5 → 91,
    /// 6 → 100; other levels (a class-2 caster's 12, an unknown class byte's unset level) keep what DS:4845 holds: the
    /// last Enlarge's value, Sleep's last target cost or the last effect level Dispel Magic looked at, in any earlier
    /// fight or camp of the run); DS:4844 := 18 first; 0x2C046 raises the first target (message when it rose); effect 0x0C is added for the duration with
    /// the code 0x2C046 returned, removal on.
    /// </summary>
    private void Enlarge(int spell)
    {
        Globals.Ds4844 = 0x12;
        byte lvl = CasterLevel(spell);
        Ds4845 = lvl switch { 1 => 0, 2 => 1, 3 => 0x33, 4 => 0x4C, 5 => 0x5B, 6 => 0x64, _ => Ds4845 };
        if (First is not { } t)
            return;
        if (Effects.RaiseStrength(t, 0x12, Ds4845, out byte code))
            Event?.Invoke(t, spell, EffectEvent.SpellStrengthened);
        EffectHandlers.AddEffect(t, 0x0C, Duration(spell), code, true);
    }

    /// <summary>
    /// 0x28533: DS:6820 = 1; budget = 4d4. Each target costs by its hit-dice byte 0x73 (signed): ≤ 1 → 1, 2 → 2,
    /// 3 → 4, 4 → 6, 5 → 10 for race byte 0 else 20, more → 20 (negative values cost 20 too: signed tests, read s173). A target that is not
    /// animated (status 1), not already asleep (0x35) and fits in what is left is paid for; the others leave the list.
    /// Then the resolution. Draws: 4d4 first.
    /// </summary>
    private void Sleep(int spell, EclCharacter caster)
    {
        Effects.Cells.MultiTarget = 1;
        // The budget and each cost live in the program globals DS:4844 / DS:4845 (0x28549, 0x2857F–0x285CF): the last
        // cost stays in DS:4845 for a later Enlarge whose casting level is outside 1–6 (0x282BD).
        Globals.Ds4844 = Dice(4, 4);
        for (int i = 0; i < Targets.Count; i++)
        {
            var t = Targets[i];
            if (t is null)
                continue; // the program reads the slot's record through a nil pointer (low memory): rule (b), skipped
            sbyte hd = (sbyte)t[HitDice];
            Ds4845 = hd switch
            {
                >= 0 and <= 1 => 1,
                2 => 2,
                3 => 4,
                4 => 6,
                5 => t[EffectHandlers.Race] == (Cok ? 7 : 0) ? (byte)10 : (byte)20, // CoK tpov_00ba:24d8: race 7
                _ => 20,
            };
            if (t[EffectHandlers.Status] != 1 && EffectHandlers.FindEffect(t, 0x35) is null && Globals.Ds4844 >= Ds4845)
                Globals.Ds4844 -= Ds4845;
            else
                Targets[i] = null;
        }
        Resolve(spell, 0, false, 0, 0, caster);
    }

    /// <summary>
    /// 0x28670 (spells 23 and 49): save modifier by the number of targets: 1 → −2 for spell 23, else −3; 2 → −1; 3 or 4
    /// → 0 (other counts leave it unset, but both are combat-only (table byte 7 = 0) and the pick gives
    /// (area AND 3) + 1 = 3 (id 23, area 6) or 4 (id 49, area 7) targets at most: not reached, read s173). From the last target to the first: a save (type +9); a target of type
    /// above 1 or size above 1 counts as saved; the table effect is added (0x2C540) for the duration with the casting
    /// level, no removal call, the save byte deciding. Draws per target: the save.
    /// </summary>
    private void HoldPerson(int spell)
    {
        int n = Targets.Count;
        sbyte mod = n switch { 1 => spell == 0x17 ? (sbyte)-2 : (sbyte)-3, 2 => -1, 3 or 4 => 0, _ => 0 };
        var info = Table[spell];
        for (int i = n - 1; i >= 0; i--)
        {
            if (Targets[i] is not { } t)
                continue;
            if (i < n - 1)
            {
                // 0x286F5–0x2874E: a further target gets the cast's flight from the caster, resident (sound.md section 2.4).
                F.Sound.BeginResident();
                F.Sound.Cue(Sound.SoundCue.Cast);
                // 0x28703–0x28745: 0x257E(cell 0x12), the moving icon from the current character's square to the
                // target's, 4 frames, 30 ms.
                if (F.Flight is { } fly && _fight?.Geometry is CombatMap hm && Current is { } hc && hm.OnMap(hc) && hm.OnMap(t))
                {
                    var (fx, fy) = hm.Position(hc);
                    var (tx, ty) = hm.Position(t);
                    fly(FlightAnimation.Spell(fx, fy, tx, ty));
                }
                F.Sound.EndResident();
            }
            bool saved = Effects.SavingThrow(t, info.SaveType, mod);
            if (t[EffectHandlers.CreatureType] > 1 || t[EffectHandlers.Size] > 1)
                saved = true;
            Effects.AddEffectWithMessage(t, info.Effect, Duration(spell), CasterLevel(spell), false, info.Save, saved,
                EffectEvent.EffectGained, SpellText(spell)); // text 0x287DD
        }
    }

    /// <summary>
    /// 0x28873: an animated first target leaves the list and nothing happens. A poisoned one (0x37): HP 0 → 1;
    /// resolution with strength 255, removal on; handler 0x4E (removed, no record); effect 0x0F for 10 minutes, param
    /// 255, removal on.
    /// </summary>
    private void SlowPoison(int spell, EclCharacter caster)
    {
        if (First is not { } t)
            return;
        if (t[EffectHandlers.Status] == 1)
        {
            Targets[0] = null;
            return;
        }
        if (EffectHandlers.FindEffect(t, 0x37) is null)
            return;
        if (t.Hp == 0)
            t.Hp = 1;
        if (Gtsf)
            GtsfTakeOff(t, 0x0F, 0x16); // tpov_00d3:26e0
        Resolve(spell, 0xFF, true, 0, 0, caster);
        Effects.CallHandler(0x4E, t, null, true);
        EffectHandlers.AddEffect(t, 0x0F, 10, 0xFF, true);
    }

    /// <summary>
    /// 0x28927: budget DS:4844 = the current character's HP (DS:5D92); the list is rebuilt from the whole creature
    /// list: every snake (type 0x0E) whose HP fit in what is left is taken and paid for; then the resolution. The
    /// budget stays in the program global DS:4844 (read whole s52, oracle <c>por_spell_oracle.py</c>).
    /// </summary>
    private void SnakeCharm(int spell, EclCharacter caster)
    {
        Globals.Ds4844 = (Current ?? caster).Hp;
        Targets.Clear();
        foreach (var p in Effects.List())
        {
            if (p[EffectHandlers.CreatureType] == 0x0E && !(Gtsf && p[FightRules.InPlay] == 0) && Globals.Ds4844 >= p.Hp)
            {
                Globals.Ds4844 -= p.Hp;
                Targets.Add(p);
            }
        }
        Resolve(spell, 0, false, 0, 0, caster);
    }
}
