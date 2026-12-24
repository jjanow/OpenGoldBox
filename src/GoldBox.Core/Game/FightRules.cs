using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The base item table (DS:5582, 128 entries of 16 bytes, loaded from the <c>ITEMS</c> file without its 2-byte header
/// by GAME.OVR 0xEBA0; docs/re/item-format.md "Base item table"). Index = item byte 0x2E.
/// </summary>
public sealed class BaseItemTable
{
    public const int EntrySize = 16, Count = 128;
    /// <summary>Entry bytes: slot (0), hands (1), large dice / sides / bonus (2–4), rate of fire ×2 (5), AC code (6),
    /// small dice / sides / bonus (9–11), range (12), class mask (13), flags (14).</summary>
    public const int Slot = 0, LargeDice = 2, LargeSides = 3, LargeBonus = 4, RateOfFire = 5, SmallBonus = 11, Range = 12,
        Flags = 14;

    private readonly byte[] _table;

    public BaseItemTable(byte[] table)
    {
        _table = new byte[EntrySize * Count];
        table.AsSpan(0, Math.Min(table.Length, _table.Length)).CopyTo(_table);
    }

    /// <summary>From the <c>ITEMS</c> file (2-byte header, then the table).</summary>
    public static BaseItemTable FromItemsFile(byte[] file) => new(file.AsSpan(2).ToArray());

    public byte this[int type, int field] => _table[(type & 0x7F) * EntrySize + field];

    /// <summary>The table's bytes (128 entries of 16).</summary>
    public ReadOnlySpan<byte> Raw => _table;
    public void Set(int type, int field, byte value) => _table[(type & 0x7F) * EntrySize + field] = value;

    /// <summary>The item types the equipment slots 11 (arrows) and 12 (bolts) take and Ready tests: PoR's and Curse's
    /// 0x49 / 0x1C; SotSB's 0x1E / 0x0C (<c>tpov_0151:2141</c>, <c>tpov_0100:1c0f</c>; <see cref="WithSotsbTypes"/>).</summary>
    public byte ArrowType { get; private init; } = 0x49;
    public byte BoltType { get; private init; } = 0x1C;

    /// <summary>SotSB's scroll test <c>tpov_0113:6440</c> goes by type (0x27, 0x28, 0x49: no SotSB type has base slot
    /// 11–13), CoK's <c>tpov_00ba:5728</c> too (<see cref="CokScrollTypes"/>); null = PoR's and Curse's slot test (<see cref="FightSpells.IsScroll"/>).</summary>
    public IReadOnlyList<byte>? ScrollTypes { get; private init; }

    /// <summary>SotSB's types: arrows 0x1E, bolts 0x0C, scrolls by type (sotsb-party.md section 8).</summary>
    public static readonly byte[] SotsbScrollTypes = [0x27, 0x28, 0x49];

    /// <summary>A copy of this table with SotSB's arrow, bolt and scroll types.</summary>
    public BaseItemTable WithSotsbTypes() => new(_table) { ArrowType = 0x1E, BoltType = 0x0C, ScrollTypes = SotsbScrollTypes };

    /// <summary>A copy of this table with CoK's arrow and bolt types 0x1E / 0x0C (its recalculation <c>tpov_00e6:0d20</c>
    /// puts them in the slots +0x173 / +0x177; <see cref="CokRecalc"/>) and its scroll types.</summary>
    public BaseItemTable WithCokTypes() =>
        new(_table) { ArrowType = CokRecalc.ArrowType, BoltType = CokRecalc.BoltType, ScrollTypes = CokScrollTypes };

    /// <summary>CoK's scroll types, <c>tpov_00ba:5728</c> (<see cref="CokSpellLists.IsScroll"/>): its ITEMS gives both
    /// base slot 10, so the slot test of PoR and Curse finds none.</summary>
    public static readonly byte[] CokScrollTypes = [0x27, 0x28];

    /// <summary>PoD's second bolt type 0x4A (PoD's stat recalculation <c>tpov_00ec:0ebf</c> at <c>:1024</c> / <c>:102e</c>
    /// puts types 0x0C and 0x4A in the bolts slot +0x1DB); null outside PoD (<see cref="WithPodTypes"/>).</summary>
    public byte? SecondBoltType { get; private init; }

    /// <summary>A copy of this table with PoD's types: SotSB's (<see cref="WithSotsbTypes"/>) and the second bolt type 0x4A.</summary>
    public BaseItemTable WithPodTypes() =>
        new(_table) { ArrowType = 0x1E, BoltType = 0x0C, SecondBoltType = 0x4A, ScrollTypes = SotsbScrollTypes };

    /// <summary>True for <paramref name="type"/> a bolt type of this table (<see cref="BoltType"/> or PoD's
    /// <see cref="SecondBoltType"/>).</summary>
    public bool IsBolt(byte type, byte boltType) => type == boltType || (SecondBoltType is { } b && type == b);

    /// <summary>True for a table with SotSB's types (<see cref="WithSotsbTypes"/>).</summary>
    public bool Sotsb => ReferenceEquals(ScrollTypes, SotsbScrollTypes);
}

/// <summary>
/// Effect hooks the fight calls (dispatcher GAME.OVR 0x2B1E4 runs every effect of the creature whose trigger class
/// matches; handlers DS:6828), implemented by <see cref="EffectHandlers"/>; <see cref="NoFightEffects"/> does nothing,
/// which is the program's behaviour for a creature with no effects.
/// </summary>
public interface IFightEffects
{
    /// <summary>0x2B1E4: run the effects of <paramref name="c"/> with trigger class <paramref name="trigger"/>
    /// (<see cref="FightRules"/> lists the classes the fight uses). They may change <paramref name="fight"/>'s scratch cells.</summary>
    void Trigger(int trigger, EclCharacter c, FightState fight);
    /// <summary>The removal call of an effect (0x2AF10 runs its handler with "removed" set).</summary>
    void Removed(EclCharacter c, byte[] effect);
    /// <summary>The terrain check 0x2B9D1 the end of round runs for every creature after its trigger-0x13 effects.</summary>
    void Terrain(EclCharacter c, FightState fight) { }
    /// <summary>Curse's terrain <c>tpov_00e3:0e47(flag, c)</c>: <paramref name="moved"/> = 1 after a step (the stinking
    /// cloud part runs only then), 0 at the end of round (<see cref="EffectHandlers.TerrainCotab"/>).</summary>
    void TerrainCotab(EclCharacter c, FightState fight, bool moved) { }
}

public sealed class NoFightEffects : IFightEffects
{
    public static readonly NoFightEffects Instance = new();
    public void Trigger(int trigger, EclCharacter c, FightState fight) { }
    public void Removed(EclCharacter c, byte[] effect) { }
}

/// <summary>
/// Direction and distance between creatures on the combat map: 0x14E38 and START 0x30FB, implemented by
/// <see cref="CombatMap"/> (arena and placement: <see cref="FightPlacement"/>); <see cref="GridGeometry"/> is a test
/// stand-in.
/// </summary>
public interface IFightGeometry
{
    /// <summary>0x14E38: direction 0–7 from <paramref name="from"/> towards <paramref name="to"/>.</summary>
    int DirectionToward(EclCharacter from, EclCharacter to);
    /// <summary>START 0x30FB: distance in squares between two creatures (path distance ÷ 2).</summary>
    int Distance(EclCharacter a, EclCharacter b);
}

/// <summary>
/// Rules of the fight read from the program (docs/re/combat-format.md "The fight"): start of round, attack rates,
/// movement, the attack roll, damage and what damage does, end of round, the NPC treasure share. Pure functions over
/// creature records, combat records and the RNG; dice are <c>count × (Random(sides) + 1)</c> in draw order (0x2BCCD).
/// </summary>
public static partial class FightRules
{
    /// <summary>Creature record fields the fight reads (docs/re/character-format.md; PoR offsets in the comments).
    /// The per-phase fields are indexed by the attack phase 1..2 (<c>AttacksLeft + phase</c> = PoR 0x112 + phase).</summary>
    public static readonly CreatureRef Dex = CreatureField.Abilities + 3, HpMax = CreatureField.HpMax, // 0x13, 0x32
        SweepLevel = CreatureField.SweepLevel, Size = CreatureField.Size, ThiefLevel = CreatureField.Levels + 6, // 0x6B, 0x6C, 0x9C
        BaseAttacksPrimary = CreatureField.BaseAttacks, BaseAttacksSecondary = CreatureField.BaseAttacks + 1, // 0xA1, 0xA2
        Status = CreatureField.Status, InPlay = CreatureField.InPlay, Hostile = CreatureField.Hostile, // 0x10C–0x10E
        Thac0 = CreatureField.Thac0, Ac = CreatureField.Ac, AcRear = CreatureField.AcRear, // 0x110–0x112
        AttacksLeft = CreatureField.Attacks - 1, DamageDice = CreatureField.Dice - 1, // 0x112 / 0x114 + phase
        DamageSides = CreatureField.Sides - 1, DamageBonus = CreatureField.DamageBonus - 1, // 0x116 / 0x118 + phase
        Hp = CreatureField.Hp, Movement = CreatureField.Movement, NpcShare = CreatureField.TreasureShare; // 0x11B, 0x11C, 0x85

    /// <summary>VM cells: surprise mask ($6DCB: bit 0 party, bit 1 monsters; Curse $7ECB, the same area offset, read
    /// and cleared through <see cref="EncounterHost.ReadCell"/> / <see cref="EncounterHost.WriteCell"/>), monster / party THAC0 modifiers
    /// ($6E70 / $6E71, low byte, signed), party movement modifier ($6E72).</summary>
    public const ushort SurpriseCell = 0x6DCB, MonsterThac0Cell = 0x6E70, PartyThac0Cell = 0x6E71, PartyMoveCell = 0x6E72;

    /// <summary>Curse's party movement modifier: the word [DS:4FB6] + 0x6E4, VM $7F72 (read by the movement
    /// <c>tpov_008d:0124</c>, which is otherwise <see cref="CreatureMovement"/>).</summary>
    public const ushort CotabPartyMoveCell = 0x7F72;

    /// <summary>Effect trigger classes the fight passes to 0x2B1E4 (call sites cited in the spec).</summary>
    public const int TriggerDamageAttacker = 4, TriggerDamageDefender = 5, TriggerTurnStart = 7, TriggerAttackRollAttacker = 0x0A,
        TriggerDefenderAc = 0x0B, TriggerHpZero = 0x0D, TriggerActionStart = 0x0F, TriggerAttackRollDefender = 0x10,
        TriggerRate = 0x12, TriggerRoundEnd = 0x13;

    /// <summary>Effect ids whose presence makes a creature helpless (DS:286C, START 0x1713): 0x33 Snake Charm, 0x34 Hold
    /// Person / power 61 / the paralysis handlers, 0x35 Sleep, 0x1F the stinking cloud's nausea (spell table byte 10,
    /// read s173).</summary>
    public static readonly byte[] HelplessEffects = [0x33, 0x34, 0x35, 0x1F];
    /// <summary>Invisibility (0x2BEBC removes every instance when the creature attacks).</summary>
    public const byte InvisibilityEffect = 0x19;
    /// <summary>Effects removed when a creature drops (0x2BEF4, list DS:0C14: the first instance of each).</summary>
    public static readonly byte[] DroppedEffects = [7, 11, 30, 31, 32, 51, 52, 53, 54, 58, 59, 95, 98, 137, 74, 75];

    // ---- Equipment (START 0x1758) --------------------------------------------------------------------------------

    /// <summary>Equipment slots (creature +0xCC, 13 far pointers): 0 weapon, 1 off hand, 2 body armour, …, 9/10 rings, 11 arrows, 12 bolts.</summary>
    public const int SlotWeapon = 0, SlotOffHand = 1, SlotBodyArmour = 2, SlotArrows = 11, SlotBolts = 12;

    /// <summary>
    /// The 13 equipment pointers the stat recalculation rebuilds (START 0x1758–0x18D7): for each readied item (0x34 ≠ 0)
    /// in list order, base slot 0–8 → that slot (a later item wins); base slot 9 → ring 1 when empty, else ring 2 when
    /// that is empty; then, whatever its slot, type 0x49 → arrows and type 0x1C → bolts (SotSB 0x1E / 0x0C:
    /// <see cref="BaseItemTable.ArrowType"/>).
    /// </summary>
    public static byte[]?[] Equipment(EclCharacter c, BaseItemTable items) => Equipment(c, items, items.ArrowType, items.BoltType);

    /// <summary><see cref="Equipment(EclCharacter, BaseItemTable)"/> with the game's arrow and bolt types (SotSB 0x1E /
    /// 0x0C, <see cref="SotsbRecalc.ArrowType"/>).</summary>
    public static byte[]?[] Equipment(EclCharacter c, BaseItemTable items, byte arrowType, byte boltType)
    {
        var slots = new byte[]?[13];
        foreach (var it in c.Items)
        {
            if (it[CombatRules.ItemEquipped] == 0)
                continue;
            byte s = items[it[0x2E], BaseItemTable.Slot];
            if (s <= 8)
                slots[s] = it;
            else if (s == 9)
            {
                if (slots[9] is null)
                    slots[9] = it;
                else if (slots[10] is null)
                    slots[10] = it;
            }
            if (it[0x2E] == arrowType)
                slots[SlotArrows] = it;
            if (items.IsBolt(it[0x2E], boltType)) // PoD: 0x0C or 0x4A (tpov_00ec:0ebf :1024 / :102e)
                slots[SlotBolts] = it;
        }
        return slots;
    }

    /// <summary>START 0x39A3: a weapon is readied and its base range (byte 12) is above 1.</summary>
    public static bool HasRangedWeapon(EclCharacter c, BaseItemTable items) =>
        Equipment(c, items)[SlotWeapon] is { } w && items[w[0x2E], BaseItemTable.Range] > 1;

    /// <summary>START 0x39E6: a ranged weapon whose flags have both bit 2 and bit 4 (0x14). A CoK record (its layout)
    /// also takes the weapon type 0x43 whatever its flags (<c>tpov_00e6:30bd</c>, <see cref="CokRecordRules.HasThrowableWeapon"/>), and
    /// so does Dark Queen's (0x248CE).</summary>
    public static bool HasThrowableWeapon(EclCharacter c, BaseItemTable items) =>
        IsKrynnRecord(c) || ReferenceEquals(c.Layout, CreatureLayout.Dqk)
            ? CokRecordRules.HasThrowableWeapon(Equipment(c, items)[SlotWeapon], items)
            : HasRangedWeapon(c, items) && (items[Equipment(c, items)[SlotWeapon]![0x2E], BaseItemTable.Flags] & 0x14) == 0x14;

    /// <summary>
    /// START 0x3A2B: the item a ranged attack uses up. Weapon flags bit 4 (thrown) → the weapon; then, when bit 3 is
    /// set, bit 0 → the arrows slot, and bit 7 → the bolts slot (each replaces the previous pick, even with nil). True
    /// when an item was found or the flags are exactly 0x0A.
    /// </summary>
    public static bool FindRangedAmmo(EclCharacter c, BaseItemTable items, out byte[]? ammo)
    {
        var eq = Equipment(c, items);
        ammo = null;
        byte flags = 0;
        if (eq[SlotWeapon] is { } w)
        {
            flags = items[w[0x2E], BaseItemTable.Flags];
            if ((flags & 0x10) != 0)
                ammo = w;
            if ((flags & 8) != 0)
            {
                if ((flags & 1) != 0)
                    ammo = eq[SlotArrows];
                if ((flags & 0x80) != 0)
                    ammo = eq[SlotBolts];
            }
        }
        return ammo is not null || flags == 0x0A;
    }

    // ---- Start of round (0x127FB) --------------------------------------------------------------------------------

    /// <summary>START 0x1D08: initiative adjustment by Dexterity (record 0x13): 0–2 → −4, 3–5 → Dex − 6, 16–18 → Dex − 15,
    /// 19–20 → 3, 21–23 → 4, 24–25 → 5, else 0.</summary>
    public static sbyte DexAdjust(byte dex) => dex switch
    {
        <= 2 => -4,
        <= 5 => (sbyte)(dex - 6),
        >= 16 and <= 18 => (sbyte)(dex - 15),
        19 or 20 => 3,
        >= 21 and <= 23 => 4,
        24 or 25 => 5,
        _ => 0,
    };

    /// <summary>0x1364D: whole attacks from a rate in halves: + 1 when the round counter DS:6DE3 is odd (byte add), then ÷ 2.</summary>
    public static byte AttacksFromRate(byte rateX2, byte roundCounter) =>
        (byte)((byte)(rateX2 + (roundCounter & 1)) >> 1);

    /// <summary>
    /// 0x1291E: movement for the round, in half squares. Record 0x11C, plus the low byte of VM $6E72 on the party side
    /// (hostile 0); outside 1–96 it becomes 1; × 2 into DS:681A with DS:681D = 1, the trigger-0x12 effects, and the
    /// result is DS:681A.
    /// </summary>
    public static byte CreatureMovement(EclCharacter c, ushort partyMoveModifier, FightState fight, IFightEffects effects)
    {
        byte m = c[Movement];
        if (c[Hostile] == 0)
            m = (byte)(m + partyMoveModifier);
        fight.CalculatingMovement = true;
        if (m < 1 || m > 0x60)
            m = 1;
        fight.RateX2 = (byte)(m * 2);
        effects.Trigger(TriggerRate, c, fight);
        fight.CalculatingMovement = false;
        return fight.RateX2;
    }

    /// <summary>
    /// 0x1351E: attacks left in phase 1 (record 0x113). It first sets 0x113 = the base rate 0xA1 (halves). With a ranged
    /// weapon and ammunition (START 0x3A2B) the rate is the weapon's rate of fire (base byte 5, at least 2), else 0x113;
    /// the trigger-0x12 effects; whole attacks for the round (<see cref="AttacksFromRate"/>), at most the ammunition's
    /// count (byte 0x39, at least 1). 0x113 takes that value when the creature has not attacked this round, or it is
    /// below the value 0x113 had on entry, or (attacked, not ranged and below twice that value); otherwise 0x113 keeps
    /// the base rate written first. Fixed (user, s86): once the creature has attacked this round (combat record +8 ≠ 0)
    /// 0x113 = min(attacks, the value it had on entry), so the call never adds attacks (and never takes the raw 0xA1).
    /// </summary>
    /// <remarks><paramref name="cotab"/>: Curse's <c>tpov_008d:0dd4</c>, the same routine save that it caps the attacks
    /// by the ammunition's count only when that count (+0x39) is not 0 (PoR: at least 1 always).
    /// <paramref name="asOriginal"/>: the program's rule without the fix (for the comparisons with the program).</remarks>
    public static void RecalcAttacksLeft(EclCharacter c, CombatRecord rec, BaseItemTable items, FightState fight, IFightEffects effects,
        bool cotab = false, bool asOriginal = false)
    {
        bool ranged = false;
        byte previous = c[CreatureField.Attacks];
        c[CreatureField.Attacks] = c[BaseAttacksPrimary];
        byte[]? ammo = null;
        if (HasRangedWeapon(c, items) && fight.NoMissiles?.Invoke() != true && FindRangedAmmo(c, items, out ammo))
        {
            ranged = true;
            byte rate = items[Equipment(c, items)[SlotWeapon]![0x2E], BaseItemTable.RateOfFire];
            fight.RateX2 = rate < 2 ? (byte)2 : rate;
        }
        else
            fight.RateX2 = c[CreatureField.Attacks];
        fight.CalculatingMovement = false;
        effects.Trigger(TriggerRate, c, fight);
        byte attacks = AttacksFromRate(fight.RateX2, fight.RoundCounter);
        if (ranged && ammo is not null)
        {
            byte limit = Math.Max((byte)1, ammo[0x39]);
            if (limit < attacks && (!cotab || ammo[0x39] != 0))
                attacks = limit;
        }
        bool made = rec[CombatRecord.MadeAttack] != 0;
        // Original bug, fixed for everyone (user, s86; docs/re/original-bugs.md "Attacks gained by a View / Items
        // visit"). The program: 0x113 = attacks when !made, or attacks < previous, or (attacks < 2 × previous and not
        // ranged); otherwise 0x113 keeps the raw base rate 0xA1 written above (halves read as whole attacks), so a View
        // / Items visit or a swap after an attack could give more attacks than were left (or, with 0xA1 below them,
        // fewer). Here, once the creature has attacked, 0x113 = min(attacks, previous): the visit keeps or lowers the
        // count by the weapon now in hand, never raises it. Before the first attack the program's rule is unchanged.
        if (asOriginal)
        {
            if (!made || attacks < previous || (attacks < 2 * previous && !ranged))
                c[CreatureField.Attacks] = attacks;
            return;
        }
        c[CreatureField.Attacks] = made ? Math.Min(attacks, previous) : attacks;
    }

    /// <summary>
    /// The start of a creature's round (GAME.OVR 0x127FB), run for every creature in list order before the first pick.
    /// Combat record: spell 0, cast allowed 1, item use allowed 1, attacked 0, phase 2; attacks left in phase 1
    /// (<see cref="RecalcAttacksLeft"/>); phase 2 = whole attacks from 0xA2 (after the trigger-0x12 effects); sweep
    /// budget = 0x6B. The initiative (<see cref="Initiative"/>; surprise mask $6DCB). Then the
    /// movement (<see cref="CreatureMovement"/>) into +6. One draw (the 1d6) per creature in play.
    /// </summary>
    public static void BeginRound(EclCharacter c, CombatRecord rec, FightState fight, BaseItemTable items, EclMemory memory,
        Func<ushort, ushort> random, IFightEffects effects, bool cotab = false)
    {
        rec[CombatRecord.SpellCast] = 0;
        rec[CombatRecord.CastAllowed] = 1;
        rec[CombatRecord.ItemUseAllowed] = 1;
        rec[CombatRecord.MadeAttack] = 0;
        rec[CombatRecord.AttackPhase] = 2;
        RecalcAttacksLeft(c, rec, items, fight, effects, cotab);
        fight.RateX2 = c[BaseAttacksSecondary];
        fight.CalculatingMovement = false;
        effects.Trigger(TriggerRate, c, fight);
        c[CreatureField.Attacks + 1] = AttacksFromRate(fight.RateX2, fight.RoundCounter);
        rec[CombatRecord.SweepBudget] = PartyTools.SweepBudget(c); // c[SweepLevel], or a converted paladin's level
        rec.InitiativeValue = Initiative(c, memory, random);
        rec[CombatRecord.Movement] = CreatureMovement(c, memory.Read(cotab ? CotabPartyMoveCell : PartyMoveCell), fight, effects);
    }

    /// <summary>
    /// SotSB's round start <c>tpov_00c9:0000</c> (docs/re/sotsb-party.md section 4b), Curse's steps with SotSB's own parts:
    /// cast allowed (+1) = 0 when a Stinking Cloud square (0x1D) is under the creature (the square scan
    /// <c>tpov_018b:0c80(creature, 8, …)</c>, <see cref="CombatMap.CastBlockedSotsb"/>), else 1; attacks left as Curse's <c>tpov_00c9:0df9</c> (the program itself keeps
    /// min(new, old) once the creature has attacked, PoR's fix); phase 2's attacks from 0x122; the sweep budget is the
    /// record's byte 0xE6 as it is (no converted-paladin branch); the initiative; the movement
    /// (<see cref="SotsbMovement"/>) into +6.
    /// </summary>
    public static void BeginRoundSotsb(EclCharacter c, CombatRecord rec, FightState fight, BaseItemTable items, EclMemory memory,
        Func<ushort, ushort> random, IFightEffects effects, CombatMap map) =>
        BeginRoundSotsb(c, rec, fight, items, memory, random, effects, map.CastBlockedSotsb(c));

    /// <summary><see cref="BeginRoundSotsb(EclCharacter, CombatRecord, FightState, BaseItemTable, EclMemory, Func{ushort, ushort}, IFightEffects, CombatMap)"/>
    /// with the square scan's answer given (<paramref name="castBlocked"/>: a Stinking Cloud square under the creature,
    /// <see cref="CombatMap.CastBlockedSotsb"/>).</summary>
    public static void BeginRoundSotsb(EclCharacter c, CombatRecord rec, FightState fight, BaseItemTable items, EclMemory memory,
        Func<ushort, ushort> random, IFightEffects effects, bool castBlocked)
    {
        rec[CombatRecord.SpellCast] = 0;
        rec[CombatRecord.CastAllowed] = castBlocked ? (byte)0 : (byte)1;
        rec[CombatRecord.ItemUseAllowed] = 1;
        rec[CombatRecord.MadeAttack] = 0;
        rec[CombatRecord.AttackPhase] = 2;
        RecalcAttacksLeft(c, rec, items, fight, effects, cotab: true);
        fight.RateX2 = c[BaseAttacksSecondary];
        fight.CalculatingMovement = false;
        effects.Trigger(TriggerRate, c, fight);
        c[CreatureField.Attacks + 1] = AttacksFromRate(fight.RateX2, fight.RoundCounter);
        rec[CombatRecord.SweepBudget] = c[SweepLevel];
        rec.InitiativeValue = Initiative(c, memory, random);
        rec[CombatRecord.Movement] = SotsbMovement(c, memory.Read(CotabPartyMoveCell), items);
    }

    /// <summary>SotSB's movement effects (<c>tpov_0151:25ea</c> through the effect search <c>:28c8</c>): 0x27 and
    /// 0x4A double it, 0x2A halves it. Read s173 from SotSB's spell table (byte 10): 0x27 Haste (48) and power 57,
    /// 0x2A Slow (55) and entry 131; no entry gives 0x4A (a handler's or an item's), and the rule tests only the id.</summary>
    public const byte SotsbMoveDoubled = 0x27, SotsbMoveHalved = 0x2A, SotsbMoveDoubled2 = 0x4A;

    /// <summary>
    /// SotSB's movement <c>tpov_0151:25ea</c> (its callers: the round start, <c>tpov_007d:2056</c>, <c>tpov_0090:12ac</c>,
    /// <c>tpov_00c9:0d3b</c>, <c>:2ae2</c>, <c>tpov_0100:078e</c>, <c>tpov_0151:2141</c>), in byte arithmetic: the record's
    /// movement 0x1B6 = the base 0xED; each readied item (+0x34 ≠ 0) of class 2 in the item table (byte 0, DS:7524; body
    /// armour), in list order, sets it again by its weight (word +0x37): below 0x97 the base, up to 399 → 9, more → 6,
    /// then + 3 when the item's plus (+0x32) is not 0 and the value is below 10 (<c>:01ee</c>); the encumbrance cap
    /// (<c>:0396</c> = PoR's, <see cref="StatRecalc"/>: the word 0x19B less the strength allowance <c>:13bf</c> =
    /// <see cref="Carrying.StrengthAllowance"/>); doubled for effect 0x27, halved for 0x2A, doubled for 0x4A. The
    /// result (DS:87D7) is that plus the low byte of <paramref name="partyMoveModifier"/> (VM $7F72, [DS:67CA] + 0x6E4)
    /// on the party side (hostile 0), times 2. No 1–96 clamp and no trigger-0x12 pass (Curse's and PoR's
    /// <see cref="CreatureMovement"/>).
    /// </summary>
    public static byte SotsbMovement(EclCharacter c, ushort partyMoveModifier, BaseItemTable items)
    {
        c[Movement] = c[CreatureField.MovementBase];
        foreach (var it in c.Items)
        {
            if (it[CombatRules.ItemEquipped] == 0 || items[it[0x2E], BaseItemTable.Slot] != SlotBodyArmour)
                continue;
            ushort weight = (ushort)(it[0x37] | it[0x38] << 8);
            c[Movement] = weight < 0x97 ? c[CreatureField.MovementBase] : weight <= 399 ? (byte)9 : (byte)6;
            if (it[CombatRules.ItemPlus] != 0 && c[Movement] < 10)
                c[Movement] = (byte)(c[Movement] + 3);
        }
        StatRecalc.Encumbrance(c, c.Word(CreatureField.Encumbrance));
        if (c.HasEffect(SotsbMoveDoubled))
            c[Movement] = (byte)(c[Movement] << 1);
        if (c.HasEffect(SotsbMoveHalved))
            c[Movement] = (byte)(c[Movement] >> 1);
        if (c.HasEffect(SotsbMoveDoubled2))
            c[Movement] = (byte)(c[Movement] << 1);
        byte m = c[Movement];
        if (c[Hostile] == 0)
            m = (byte)(m + (byte)partyMoveModifier);
        return (byte)(m << 1);
    }

    /// <summary>
    /// The initiative step of the round start (PoR 0x127FB, Curse <c>tpov_008d:0000</c>, SotSB <c>tpov_00c9:0000</c>: the
    /// same code on each game's record). In play: 1d6 + <see cref="DexAdjust"/> (signed byte), at least 1; − 6 when
    /// (hostile + 1) AND the low byte of the surprise mask has a bit set; outside 0–20 it becomes 0. Out of play: 0 and
    /// no draw.
    /// </summary>
    public static sbyte Initiative(EclCharacter c, EclMemory memory, Func<ushort, ushort> random)
    {
        if (c[InPlay] == 0)
            return 0;
        int adj = DexAdjust(c[Dex]);
        sbyte init = (sbyte)(byte)(Dice(random, 1, 6) + adj);
        if (init < 1)
            init = 1;
        // Curse reads the word [DS:4FB6] + 0x596 (VM $7ECB) straight from the area (tpov_008d:0000): the PoR cell's
        // offset in the game's character-view area (EncounterHost.ReadCell). SotSB's round start (tpov_00c9:0000) is the
        // same: [DS:67CA] + 0x596 = $7ECB, cleared by its loop tpov_0089:011d (sotsb-party.md section 4b).
        int mask = ((sbyte)c[Hostile] + 1) & EncounterHost.ReadCell(memory, SurpriseCell);
        if ((byte)mask != 0)
            init = (sbyte)(init - 6);
        if (init < 0 || init > 20)
            init = 0;
        return init;
    }

    /// <summary>Slots of SotSB's turn order (DS:8E2A − 4 + 4k, k = 1..0x48): the insertion search stops at 0x40, the
    /// push-down at 0x48.</summary>
    public const int SotsbOrderSlots = 0x48, SotsbOrderSearch = 0x41;

    /// <summary>
    /// SotSB's turn order <c>tpov_0089:0741</c> (docs/re/sotsb-party.md section 4b "Wiring"): the 72 slots (DS:8E2A − 4 + 4k)
    /// cleared, then each creature of the list in order is inserted by its initiative (combat record +3, signed): the
    /// search runs k = 1..0x40 and stops at the first slot whose creature has a lower initiative (an empty slot counts
    /// −1), or an equal one when 1d2 (<c>tpov_0145:11c6</c>) comes up 1; the slot's creature and those after it move
    /// down one slot up to slot 0x48 (the one pushed past it is dropped); a search that does not stop puts the creature
    /// in slot 0x41. The turns then run k = 1, 2, … up to the first empty slot (k below 0x49). Not Curse's: Curse picks
    /// each turn by weighted 1d100 draws (<see cref="CombatRules.NextCreature"/>, <c>tpov_0057:01bc</c>).
    /// </summary>
    public static List<EclCharacter> TurnOrderSotsb(IReadOnlyList<EclCharacter> list, Func<EclCharacter, sbyte> initiative,
        Func<ushort, ushort> random)
    {
        var slot = new EclCharacter?[SotsbOrderSlots + 1];
        foreach (var c in list)
        {
            sbyte v = initiative(c);
            int k = 1;
            bool searching = true;
            while (k < SotsbOrderSearch && searching)
            {
                sbyte o = slot[k] is { } s ? initiative(s) : (sbyte)-1;
                if (o < v || (o == v && Dice(random, 1, 2) == 1))
                    searching = false;
                else
                    k++;
            }
            var moved = slot[k];
            slot[k] = c;
            for (int j = k; moved is not null && j < SotsbOrderSlots;)
            {
                j++;
                (slot[j], moved) = (moved, slot[j]);
            }
        }
        var order = new List<EclCharacter>();
        for (int k = 1; k <= SotsbOrderSlots && slot[k] is { } c; k++)
            order.Add(c);
        return order;
    }

    /// <summary>The dice routine 0x2BCCD: a byte sum of <paramref name="count"/> × (Random(sides) + 1).</summary>
    public static byte Dice(Func<ushort, ushort> random, byte count, byte sides)
    {
        byte total = 0;
        for (int i = 0; i < count; i++)
            total = (byte)(total + random(sides) + 1);
        return total;
    }

    // ---- Attacks ---------------------------------------------------------------------------------------------------

    /// <summary>START 0x1713: the creature carries one of the <see cref="HelplessEffects"/> (Death Knights:
    /// <see cref="DkkHelplessEffects"/>).</summary>
    public static bool IsHelpless(EclCharacter c) =>
        (ReferenceEquals(c.Layout, CreatureLayout.Dkk) ? DkkHelplessEffects : HelplessEffects).Any(c.HasEffect);

    /// <summary>Death Knights' three (<c>tpov_00cf:0e01</c>, DS:455A): Champions' without 0x33.</summary>
    public static readonly byte[] DkkHelplessEffects = [0x1F, 0x34, 0x35];

    /// <summary>
    /// The attack roll (0x2BBA1). Removes the attacker's invisibility, every instance (0x2BEBC); 1d20 into DS:6822 (signed); a roll of 1 or
    /// less misses; 20 becomes 100; trigger 0x0A (attacker) and 0x10 (defender); then a hit when roll ≥ 0 and roll +
    /// THAC0 byte 0x110 + modifier ≥ <paramref name="defense"/>, as 16-bit signed sums. The modifier is the low byte of
    /// VM $6E71 for the party side (hostile 0), $6E70 for the other, signed. With both bytes in the 60 − x encoding
    /// this is "roll ≥ THAC0 − AC − modifier".
    /// </summary>
    public static bool AttackRoll(EclCharacter attacker, EclCharacter defender, byte defense, FightState fight, EclMemory memory,
        Func<ushort, ushort> random, IFightEffects effects)
    {
        RemoveInvisibility(attacker, effects);
        fight.AttackRoll = (sbyte)Dice(random, 1, 20);
        if (fight.AttackRoll <= 1)
            return false;
        if (fight.AttackRoll == 20)
            fight.AttackRoll = 100;
        effects.Trigger(TriggerAttackRollAttacker, attacker, fight);
        effects.Trigger(TriggerAttackRollDefender, defender, fight);
        // the modifier byte of the attacker's side; a party-side attacker also the LEVEL's term (the 1992 rule,
        // Shell.Rules1992.DifficultyToHit; VETERAN: none)
        int mod = Shell.Rules1992.DifficultyToHit.Modifier(attacker[Hostile] == 0, (byte)memory.Read(PartyThac0Cell),
            (byte)memory.Read(MonsterThac0Cell), fight.Difficulty);
        return fight.AttackRoll >= 0 && fight.AttackRoll + attacker[Thac0] + mod >= defense;
    }

    /// <summary>
    /// 0x14D6F: a backstab. The attacker has thief levels (0x9C &gt; 0, signed); its off hand is empty or holds type 0x32;
    /// its weapon slot is empty or holds type 7, 8 or 0x23–0x25; the defender has been attacked more than once this
    /// turn (+0x0F &gt; 1) and the attacker stands in the defender's facing direction (0x14E38 = defender +9).
    /// </summary>
    public static bool IsBackstab(EclCharacter attacker, EclCharacter defender, CombatRecord defRec, BaseItemTable items,
        IFightGeometry geometry)
    {
        var eq = Equipment(attacker, items);
        bool weaponOk = false;
        if ((sbyte)attacker[ThiefLevel] > 0 && (eq[SlotOffHand] is null || eq[SlotOffHand]![0x2E] == 0x32))
        {
            var w = eq[SlotWeapon];
            weaponOk = w is null || w[0x2E] is 7 or 8 or (> 0x22 and < 0x26);
        }
        return weaponOk && defRec[CombatRecord.FlankCount] > 1 &&
               geometry.DirectionToward(attacker, defender) == defRec[CombatRecord.Facing];
    }

    /// <summary>
    /// 0x14319: the range penalty on the defense byte. Distance d (START 0x30FB); band = (weapon range − 1) div 3 with a
    /// ranged weapon, else d. If d − band &gt; 0: d −= band, defense + 2; again if d − band &gt; 0: defense + 3 (byte adds).
    /// A ranged weapon with range 0 would divide 0xFFFF:0xFFFF by 3 (a divide overflow); rule (b): none is in the table.
    /// </summary>
    public static byte RangePenalty(EclCharacter attacker, EclCharacter defender, byte defense, BaseItemTable items, IFightGeometry geometry)
    {
        sbyte d = (sbyte)geometry.Distance(attacker, defender);
        sbyte band = HasRangedWeapon(attacker, items)
            ? (sbyte)((items[Equipment(attacker, items)[SlotWeapon]![0x2E], BaseItemTable.Range] - 1) / 3)
            : d;
        if (d - band > 0)
        {
            d = (sbyte)(d - band);
            defense = (byte)(defense + 2);
        }
        if (d - band > 0)
            defense = (byte)(defense + 3);
        return defense;
    }

    /// <summary>
    /// 0x1298C: damage of one hit in <paramref name="phase"/> (1 or 2): dice 0x114+phase of sides 0x116+phase (0x2BD18,
    /// count into DS:681C) plus the signed bonus 0x118+phase, kept as a byte — a negative total wraps (the program's
    /// "below 0" test is unsigned and never true). A backstab multiplies by (thief level ÷ 4 + 2), low byte. Then DS:6819
    /// = 0 and the triggers 4 (attacker) and 5 (defender).
    /// </summary>
    public static int WeaponDamage(EclCharacter attacker, EclCharacter defender, int phase, bool backstab, FightState fight,
        Func<ushort, ushort> random, IFightEffects effects)
    {
        fight.DamageDice = attacker[DamageDice + phase];
        byte roll = Dice(random, attacker[DamageDice + phase], attacker[DamageSides + phase]);
        fight.PendingDamage = (byte)(roll + (sbyte)attacker[DamageBonus + phase]);
        if (backstab)
            fight.PendingDamage = fight.DamageCell(fight.PendingDamage * (((ushort)(short)(sbyte)attacker[ThiefLevel] >> 2) + 2));
        fight.DamageFlags = 0;
        effects.Trigger(TriggerDamageAttacker, attacker, fight);
        effects.Trigger(TriggerDamageDefender, defender, fight);
        return fight.PendingDamage;
    }

    /// <summary>
    /// START 0x2DC8: <paramref name="damage"/> points to a creature. Over = damage − HP when it exceeds the HP, else
    /// remain = HP − damage. Over &gt; 9, or remain 0 on an animated creature (status 1): dead (6). Else over &gt; 0:
    /// dying (5), and in a fight (DS:49F3 = 5) combat record +0x0E = over. Else remain 0: unconscious (4). A status other
    /// than okay/animated: in play 0, HP 0, and in a fight the team count of its side − 1 and initiative 0. Else HP = remain.
    /// </summary>
    public static void InflictDamage(EclCharacter c, int damage, FightState? fight)
    {
        // Int arithmetic through the HP property (wide HP, docs/re/wide-hp.md): the program's bytes are the same below 256.
        int over = 0, remain = 0;
        if (c.Hp >= damage)
            remain = c.Hp - damage;
        else
            over = damage - c.Hp;
        if (over > 9 || (remain == 0 && c[Status] == (byte)CreatureStatus.Animated))
            c[Status] = (byte)CreatureStatus.Dead;
        else if (over > 0)
        {
            c[Status] = (byte)CreatureStatus.Dying;
            if (fight is not null)
                fight.Record(c)[CombatRecord.Dying] = (byte)over; // 1..9 here
        }
        else if (remain == 0)
            c[Status] = (byte)CreatureStatus.Unconscious;
        if (c[Status] is not ((byte)CreatureStatus.Okay or (byte)CreatureStatus.Animated))
        {
            c[InPlay] = 0;
            c.Hp = 0;
            if (fight is not null)
            {
                // The program decrements DS:6B2C[(signed) side] for any side byte (CoK tpov_00e6:24d7; Curse and PoR
                // the same shape): a side other than 0 / 1 lowers a byte beside the two counts (original-bugs.md,
                // s222); every shipped record holds 0 or 1, and the counts are left alone here.
                int side = (sbyte)c[Hostile];
                if (side is 0 or 1)
                    fight.TeamCount[side]--;
                fight.Record(c).InitiativeValue = 0;
            }
        }
        else
            c.Hp = remain;
    }

    /// <summary>START 0x31D7: the creature's actions end: initiative, spell, guarding and movement 0.</summary>
    public static void EndActions(CombatRecord rec)
    {
        rec.InitiativeValue = 0;
        rec[CombatRecord.SpellCast] = 0;
        rec[CombatRecord.Guarding] = 0;
        rec[CombatRecord.Movement] = 0;
    }

    /// <summary>
    /// The damage part of 0x12AF4 (the rest is the message): <see cref="ApplyAttackDamage"/>, then
    /// <see cref="DropDefender"/>. The map removal (0x3154B) is the caller's (<see cref="Fight.MakeAttack"/>).
    /// </summary>
    public static void ApplyAttackResult(EclCharacter defender, int damage, bool hit, FightState fight, IFightEffects effects)
    {
        ApplyAttackDamage(defender, damage, hit, fight);
        DropDefender(defender, fight, effects);
    }

    /// <summary>
    /// 0x12AF4's damage: a hit inflicts the damage; damage &gt; 0 clears the defender's cast allowed (+1) and loses a
    /// spell it was casting: START 0x202B (0x12D2C) removes the first memorised copy of that spell from the
    /// <b>current</b> character (DS:5D92, the attacker during an attack), then +0 → 0.
    /// </summary>
    public static void ApplyAttackDamage(EclCharacter defender, int damage, bool hit, FightState fight)
    {
        if (hit)
            InflictDamage(defender, damage, fight);
        var rec = fight.Record(defender);
        if (damage > 0)
        {
            rec[CombatRecord.CastAllowed] = 0;
            if (rec[CombatRecord.SpellCast] > 0)
            {
                if (fight.Current is { } cur)
                    FightSpells.RemoveSpell(cur, rec[CombatRecord.SpellCast], fight.KeepCastSpells());
                rec[CombatRecord.SpellCast] = 0;
            }
        }
    }

    /// <summary>
    /// 0x12AF4 after its down / killed words: a defender out of play loses its <see cref="DroppedEffects"/> (0x2BEF4)
    /// and runs trigger 0x0D. True when it was out of play (the routine's down branch).
    /// </summary>
    public static bool DropDefender(EclCharacter defender, FightState fight, IFightEffects effects)
    {
        if (defender[InPlay] != 0)
            return false;
        foreach (var id in DroppedEffects)
            RemoveFirstEffect(defender, id, effects);
        effects.Trigger(TriggerHpZero, defender, fight);
        return true;
    }

    /// <summary>
    /// 0x12AF4 as the attack routine calls it (0x13CBE, 0x13F2E, 0x13F92), in the program's order: the damage
    /// (<see cref="ApplyAttackDamage"/>); the display hook <see cref="FightState.AttackMessage"/> with the message's
    /// arguments (<paramref name="manner"/>, <paramref name="shown"/>, the hit) and the state it saw before the damage
    /// (the attack words, the damage pause, the down and dying / killed words); the defender's drop
    /// (<see cref="DropDefender"/>: 0x2BEF4, trigger 0x0D, whose handlers may show their own messages, e.g. handler 32's
    /// through 0xECB3); then <see cref="FightState.AttackEnd"/> (CreatureDowned's picture and pause or the pause, and
    /// START 0x2383).
    /// </summary>
    private static void ShowAttack(EclCharacter att, EclCharacter def, int manner, int damage, int shown, bool hit,
        FightState fight, IFightEffects effects)
    {
        bool wasInPlay = def[InPlay] != 0;
        bool spellLost = damage > 0 && fight.Record(def)[CombatRecord.SpellCast] > 0;
        ApplyAttackDamage(def, damage, hit, fight);
        var message = new AttackMessage(att, def, manner, shown, hit, wasInPlay, spellLost);
        fight.AttackMessage?.Invoke(message);
        bool down = DropDefender(def, fight, effects);
        fight.AttackEnd?.Invoke(message, down);
    }

    /// <summary>0x2BEBC: while the creature has an invisibility effect (0x19, START 0x2199), 0x2AF10 removes it.</summary>
    public static void RemoveInvisibility(EclCharacter c, IFightEffects effects)
    {
        while (c.Effects.Any(e => e.Length > 0 && e[0] == InvisibilityEffect))
            RemoveFirstEffect(c, InvisibilityEffect, effects);
    }

    /// <summary>0x2AF10 with no node: the first effect with this id leaves the list; its handler runs with "removed".</summary>
    public static void RemoveFirstEffect(EclCharacter c, byte id, IFightEffects effects)
    {
        int i = c.Effects.FindIndex(e => e.Length > 0 && e[0] == id);
        if (i < 0)
            return;
        var e = c.Effects[i];
        c.Effects.RemoveAt(i);
        effects.Removed(c, e);
    }

    /// <summary>What one call of the attack routine did.</summary>
    public readonly record struct AttackOutcome(bool AnyHit, bool DefenderDown, bool ActionsDone, int Hits, int Attacks);

    /// <summary>
    /// The attack routine 0x13C01 (attacker on defender). Counters DS:6823/6824 and DS:6E2D/6E2E and DS:6818 cleared;
    /// attacker +8 = 1.
    /// <list type="bullet">
    /// <item>Helpless defender (START 0x1713): the phase steps down while it has no attacks left (no lower bound); one
    /// attack is counted; the defender takes HP + 5 (byte), with the slay-helpless message; invisibility goes; both phases' attacks
    /// left = 0; actions done. No draw.</item>
    /// <item>Otherwise: with a weapon and a large defender (0x6C &gt; 0x80, or 0x6C AND 7 &gt; 1) the phase-1 damage dice
    /// become the weapon's large dice and the bonus +0x119 changes by large − small bonus. Trigger 0x0B on the defender
    /// (after its stat recalculation START 0x1758 at 0x13D84, which the effects' <see cref="EffectHandlers.Recalculate"/>
    /// runs). Defense: backstab → rear AC 0x112 − 2; else AC 0x111, or the
    /// rear AC when attacked from behind (argument, or +0x0F &gt; 1, the attacker in the defender's facing direction and
    /// +0x12 &gt; 4); then the range penalty. From the current phase (+4) down to 1, while the phase has attacks left
    /// and the defender is up: one attack (−1 left, phase stored, counted); a hit when the attack roll hits, or (after a
    /// miss) the defender is helpless; a hit counts, rolls damage and applies it, and runs trigger phase + 1 on the
    /// attacker while the defender is still in play. No hit at all: the miss message. Actions done when neither phase
    /// has attacks left; sweep budget +5 = 0; done → <see cref="EndActions"/>.</item>
    /// </list>
    /// </summary>
    public static AttackOutcome RollAttacks(EclCharacter att, EclCharacter def, bool fromBehind, FightState fight, BaseItemTable items,
        EclMemory memory, Func<ushort, ushort> random, IFightEffects effects, IFightGeometry geometry)
    {
        var aRec = fight.Record(att);
        var dRec = fight.Record(def);
        fight.HitsMade[1] = fight.HitsMade[2] = 0;
        fight.AttacksMade[1] = fight.AttacksMade[2] = 0;
        bool anyHit = false, down = false, done;
        fight.PendingDamage = 0;
        aRec[CombatRecord.MadeAttack] = 1;
        int hits = 0, attacks = 0;
        if (IsHelpless(def))
        {
            fight.Sound.Cue(Sound.SoundCue.Impact); // 0x13C54
            while (aRec[CombatRecord.AttackPhase] > 0 && att[AttacksLeft + aRec[CombatRecord.AttackPhase]] == 0)
                aRec[CombatRecord.AttackPhase]--; // the program has no lower bound here; rule (b): below 0 it would read
                                                  // past the attack counts, the Client stops at 0
            fight.AttacksMade[Math.Clamp((int)aRec[CombatRecord.AttackPhase], 0, 2)]++;
            attacks++;
            hits++;
            ShowAttack(att, def, 3, def.Hp + 5, 1, true, fight, effects);
            RemoveInvisibility(att, effects);
            att[CreatureField.Attacks] = 0;
            att[CreatureField.Attacks + 1] = 0;
            anyHit = true;
            done = true;
        }
        else
        {
            if (Equipment(att, items)[SlotWeapon] is { } w && (def[Size] > 0x80 || (def[Size] & 7) > 1))
            {
                int t = w[0x2E];
                att[CreatureField.Dice] = items[t, BaseItemTable.LargeDice];
                att[CreatureField.Sides] = items[t, BaseItemTable.LargeSides];
                att[CreatureField.DamageBonus] = (byte)((sbyte)att[CreatureField.DamageBonus] - (sbyte)items[t, BaseItemTable.SmallBonus] + (sbyte)items[t, BaseItemTable.LargeBonus]);
            }
            effects.Trigger(TriggerDefenderAc, def, fight);
            bool behind = fromBehind;
            byte defense;
            bool backstab = IsBackstab(att, def, dRec, items, geometry);
            if (backstab)
                defense = (byte)(def[AcRear] - 2);
            else
            {
                if (dRec[CombatRecord.FlankCount] > 1 && geometry.DirectionToward(att, def) == dRec[CombatRecord.Facing] &&
                    dRec[CombatRecord.FlankSpread] > 4)
                    behind = true;
                defense = def[behind ? AcRear : Ac];
            }
            defense = RangePenalty(att, def, defense, items, geometry);
            backstab = IsBackstab(att, def, dRec, items, geometry);
            for (int phase = aRec[CombatRecord.AttackPhase]; phase >= 1; phase--)
            {
                while (att[AttacksLeft + phase] > 0 && !down)
                {
                    att[AttacksLeft + phase]--;
                    aRec[CombatRecord.AttackPhase] = (byte)phase;
                    fight.AttacksMade[phase]++;
                    attacks++;
                    if (AttackRoll(att, def, defense, fight, memory, random, effects) || IsHelpless(def))
                    {
                        fight.HitsMade[phase]++;
                        fight.Sound.Cue(Sound.SoundCue.Impact); // 0x13EF1
                        hits++;
                        anyHit = true;
                        int dmg = WeaponDamage(att, def, phase, backstab, fight, random, effects);
                        ShowAttack(att, def, backstab ? 2 : behind ? 1 : 0, dmg, dmg, true, fight, effects);
                        if (def[InPlay] != 0)
                            effects.Trigger(phase + 1, att, fight);
                        if (def[InPlay] == 0)
                            down = true;
                    }
                }
            }
            if (!anyHit)
            {
                fight.Sound.Cue(Sound.SoundCue.Miss); // 0x13F6F
                ShowAttack(att, def, backstab ? 2 : behind ? 1 : 0, 0, 0, false, fight, effects);
            }
            done = att[CreatureField.Attacks] == 0 && att[CreatureField.Attacks + 1] == 0;
            aRec[CombatRecord.SweepBudget] = 0;
        }
        if (done)
            EndActions(aRec);
        return new AttackOutcome(anyHit, def[InPlay] == 0, done, hits, attacks);
    }

    /// <summary>
    /// The thrown-weapon part of MakeAttack (0x141DF–0x14280), for an attack made with <paramref name="weapon"/> (the
    /// ammunition): its count 0x39, when above 0, drops by the phase-1 attacks made (DS:6E2D, byte). At count 0 the
    /// item leaves the attacker (START 0x20A9); when the attacker has a throwable weapon (START 0x39E6) and the item's
    /// byte 0x3E is not 0x89, a copy with readied = 0 becomes the head of the treasure list (DS:6810) and DS:5D9A points
    /// to it (<see cref="EncounterState.LastThrownItem"/>).
    /// </summary>
    public static void DropSpentWeapon(EclCharacter attacker, byte[] weapon, FightState fight, EncounterState state, BaseItemTable items)
    {
        if (IsKrynnRecord(attacker))
        {
            DropSpentWeaponCok(attacker, weapon, fight, state, items);
            return;
        }
        if (weapon[0x39] > 0)
            weapon[0x39] = (byte)(weapon[0x39] - fight.AttacksMade[1]);
        if (weapon[0x39] != 0)
            return;
        if (HasThrowableWeapon(attacker, items) && weapon[0x3E] != 0x89)
        {
            var copy = (byte[])weapon.Clone();
            copy[CombatRules.ItemEquipped] = 0;
            state.TreasureItems.Insert(0, copy);
            attacker.Items.Remove(weapon);
            state.LastThrownItem = copy;
        }
        else
            attacker.Items.Remove(weapon);
    }

    /// <summary>
    /// CoK's thrown-weapon part of the attack (<c>tpov_0088:1a45</c>, after the attack body <c>:1579</c>): nothing when
    /// the attacker's readied weapon (rec 0x147) is of type 0x43 (<c>tpov_00e6:3086</c>). Else the count 0x39, when
    /// not 0, drops by the phase-1 attacks made (DS:7195); at 0 the item leaves the attacker (<c>tpov_00e6:1697</c>),
    /// and when the attacker has a throwable weapon (<c>:30bd</c>) and the item's byte 0x3D is not 0x17 a copy with
    /// readied 0x34 = 0 goes into the treasure list DS:6B28 after the last thrown item DS:60A2 when that is in the list
    /// (the walk stops there), else at its end; DS:60A2 then points to the copy. Curse (<c>tpov_008d:19db</c>) has no
    /// type-0x43 gate, refuses 0x89 at 0x3E and puts the copy at the head.
    /// </summary>
    public static void DropSpentWeaponCok(EclCharacter attacker, byte[] weapon, FightState fight, EncounterState state, BaseItemTable items)
    {
        if (Equipment(attacker, items)[SlotWeapon] is { } readied && readied[0x2E] == CokRecordRules.ThrowableType)
            return;
        if (weapon[0x39] != 0)
            weapon[0x39] = (byte)(weapon[0x39] - fight.AttacksMade[1]);
        if (weapon[0x39] != 0)
            return;
        if (!HasThrowableWeapon(attacker, items) || weapon[0x3D] == 0x17)
        {
            attacker.Items.Remove(weapon);
            return;
        }
        var copy = (byte[])weapon.Clone();
        int at = state.LastThrownItem is { } last ? state.TreasureItems.FindIndex(t => ReferenceEquals(t, last)) : -1;
        state.TreasureItems.Insert(at >= 0 ? at + 1 : state.TreasureItems.Count, copy);
        copy[CombatRules.ItemEquipped] = 0;
        attacker.Items.Remove(weapon);
        state.LastThrownItem = copy;
    }

    // ---- Teams, end of round ---------------------------------------------------------------------------------------

    /// <summary>START 0x2F7B: creatures in play per side.</summary>
    public static void CountTeams(IEnumerable<EclCharacter> list, FightState fight)
    {
        fight.TeamCount[0] = fight.TeamCount[1] = 0;
        foreach (var c in list)
            if (c[InPlay] != 0 && (sbyte)c[Hostile] is 0 or 1)
                fight.TeamCount[c[Hostile]]++;
    }

    /// <summary>
    /// 0x15074: the enemy side's hit points as a percentage in steps of 5: over hostile creatures (0x10E = 1), cur = Σ HP
    /// (0x11B) of those in play, max = Σ maximum HP (0x32) of all; when max &gt; 0, DS:6E2F = low byte of
    /// ((20 · cur, 16 bits) ÷ max) × 5.
    /// </summary>
    public static void UpdateHostileHpPercent(IEnumerable<EclCharacter> list, FightState fight)
    {
        // HP and the sums have no cap (wide HP): the program's 20 x sum is a word and wraps above 3276 hit points
        int cur = 0, max = 0;
        foreach (var c in list)
        {
            if (c[Hostile] != 1)
                continue;
            if (c[InPlay] != 0)
                cur += c.Hp;
            max += c.HpMax;
        }
        if (max > 0)
            fight.HostileHpPercent = (byte)(20 * cur / max * 5);
    }

    /// <summary>
    /// The per-creature part of the end of round (0xA087): trigger 0x13 effects and the terrain effects (0x2B9D1, spells-effects.md "Terrain"),
    /// then a dying creature (status 5) adds 1 to combat record +0x0E and is dead (6) when that exceeds 9.
    /// </summary>
    public static void EndOfRoundCreature(EclCharacter c, FightState fight, IFightEffects effects)
    {
        effects.Trigger(TriggerRoundEnd, c, fight);
        effects.Terrain(c, fight);
        if (c[Status] == (byte)CreatureStatus.Dying)
        {
            var rec = fight.Record(c);
            rec[CombatRecord.Dying]++;
            if (rec[CombatRecord.Dying] > 9)
                c[Status] = (byte)CreatureStatus.Dead;
        }
    }

    // ---- After the fight: NPC treasure share (0x6866) ------------------------------------------------------------

    /// <summary>
    /// The NPCs' share of the coins (GAME.OVR 0x6866), run after the monsters are removed. Over the list: an NPC
    /// (0x84 &gt; 0x7F) with status okay adds (0x85 AND 7) to the NPC shares and to the total; every other creature adds 1
    /// to the total (byte counters). With NPC shares &gt; 0, for each of the seven pool totals that is above 0 (signed):
    /// cut = low byte of (total ÷ shares) (signed long division, START 0xB9F6), and the pool loses cut × NPC shares,
    /// a 16-bit product sign-extended. Returns the NPCs named in the message (okay NPCs with 0x85 ≠ 0) when any coin
    /// was taken, else an empty list (no message).
    /// </summary>
    public static List<EclCharacter> NpcTreasureShare(IReadOnlyList<EclCharacter> list, uint[] pool)
    {
        if (list.Any(c => c.Layout?.Has(CreatureField.TreasureShare) == false))
            return []; // Death Knights: no NPC share, its after-fight step tpov_003b:1318 calls no such routine (CoK's tpov_0047:1618)
        byte npcShares = 0, total = 0;
        foreach (var c in list)
        {
            if (c[CombatRules.Npc] > 0x7F && c[Status] == 0)
            {
                npcShares = (byte)(npcShares + (c[NpcShare] & 7));
                total = (byte)(total + (c[NpcShare] & 7));
            }
            else
                total++;
        }
        bool took = false;
        if (npcShares > 0)
        {
            for (int i = 0; i < 7; i++)
            {
                int v = (int)pool[i];
                if (v <= 0)
                    continue;
                byte cut = (byte)(v / total);
                int taken = (short)(ushort)(cut * npcShares);
                pool[i] = (uint)(v - taken);
                took = true;
            }
        }
        if (!took)
            return [];
        return list.Where(c => c[CombatRules.Npc] > 0x7F && c[Status] == 0 && c[NpcShare] > 0).ToList();
    }
}
