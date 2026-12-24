using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10's monster AI, the unit <c>tpov_0062</c> (Curse's <c>tpov_005a</c>, SotSB's <c>tpov_0090</c>;
/// docs/re/pod-combat-ai.md sections 12-20), ported routine by routine on PoD's 510-byte record (raw offsets) and PoD's
/// 0x16-byte combat record (raw offsets through <see cref="PodCombatRecord"/>). Every call out of the unit goes through
/// <see cref="Calls"/>. Confirmed by <c>tools/scripts/pod_ai_oracle.py</c> (PodAiProgramTests). The routines: the turn
/// <c>:000f</c> (<see cref="Turn"/>), the heal <c>:024f</c>, the constant <c>:02d5</c>, the cast choice <c>:02e8</c> /
/// <c>:03ed</c> (PoD <c>tpov_0062:03ed</c>) / <c>:0471</c> / <c>:04e4</c>, the step test <c>:05e2</c> (<see cref="MonsterAi.CanStepPod"/>), the step
/// <c>:07e7</c>, move / attack <c>:0c1a</c>, finish <c>:105f</c>, keys <c>:10d1</c>, morale <c>:11e7</c>, the weapon worth
/// <c>:135f</c>, readying <c>:14e5</c>, the unit's empty initialiser <c>:1b2a</c> (PoD <c>tpov_0062:1b2a</c>, nothing to port).
/// </summary>
public sealed partial class PodAi
{
    /// <summary>PoD record offsets read here (docs/re/pod-records.md).</summary>
    public const int Int = 0x13, Spells = 0x1E, MaxHp = 0xB2, Class = 0xAE, Npc = 0x147, Alignment = 0x167,
        NaturalDice = 0x16A, NaturalSides = 0x16C, NaturalBonus = 0x16E, ClassMask = 0x17B, Hands = 0x1DF,
        Status = 0x1ED, InPlay = 0x1EE, Side = 0x1EF, Auto = 0x1F0, Hp = 0x1FC;

    /// <summary>PoD combat record raw offsets (<see cref="PodCombatRecord"/>): the spell begun +0, cast allowed +1,
    /// initiative +3, movement +5, guarding +6, facing +8, forced to flee +0x0F, +0x10 (compared with DS:C592 by the
    /// heal), fleeing +0x13, the step row +0x14.</summary>
    public const int RawSpell = 0, RawMayCast = 1, RawInitiative = 3, RawMovement = 5, RawGuard = 6, RawFacing = 8,
        RawForced = 0x0F, RawHealCount = 0x10, RawFleeing = 0x13, RawStepRow = 0x14;

    /// <summary>The last memorised spell byte the cast choice reads: record +0x1E + k, k = 0..0x8C (<c>tpov_0062:02e8</c>
    /// begins at 1: <see cref="SpellOrderAsProgram"/>).</summary>
    public const int SpellSlots = 0x8C;

    /// <summary>Pools' own spell list, without the first memorised byte (docs/re/original-bugs.md); for the oracle tests.
    /// Dark Queen's 0x2F817 reads it.</summary>
    internal bool SpellOrderAsProgram { get; init; }

    public PodAi(Fight fight, PodAiCalls calls, IReadOnlyList<byte> steps, SpellTable spells)
    {
        Fight = fight;
        Calls = calls;
        Steps = steps;
        SpellRows = spells;
    }

    public Fight Fight { get; }
    public PodAiCalls Calls { get; }

    /// <summary>The AI's step rows DS:08E8 (5 bytes a row).</summary>
    public IReadOnlyList<byte> Steps { get; }

    /// <summary>The spell table DS:651A (bytes 0x0B "when cast" and 0x0D the AI's priority read here).</summary>
    public SpellTable SpellRows { get; }

    // ---- DS cells ----

    /// <summary>DS:AEDA, quick magic (key '2').</summary>
    public bool QuickMagic { get => Fight.State.QuickMagic; set => Fight.State.QuickMagic = value; }

    /// <summary>DS:A7E1, the morale cell the trigger 0x11 sees.</summary>
    public byte Morale { get => Fight.State.Morale; set => Fight.State.Morale = value; }

    /// <summary>DS:AED9, the enemy side's hit points in percent.</summary>
    public byte HostileHp { get => Fight.State.HostileHpPercent; set => Fight.State.HostileHpPercent = value; }

    /// <summary>Ours: the last <see cref="MoveAttack"/> did nothing but ready (its first pass took the readying branch);
    /// <see cref="Turn"/> uses it to break the original's readying loop.</summary>
    public bool ReadiedOnly { get; private set; }

    /// <summary>DS:AEEE, set while the move / attack has a target in reach (Curse's DS:75FE).</summary>
    public byte Attacking { get => Fight.State.CotabAttacking; set => Fight.State.CotabAttacking = value; }

    /// <summary>DS:C592, the heal's limit on the combat record's +0x10: LOADMON's count of records with byte 0x13A
    /// (<see cref="Fight.PodC592"/>).</summary>
    public byte HealLimit { get => Fight.PodC592; set => Fight.PodC592 = value; }

    /// <summary>DS:7FFA / 7FFB / 7FFC: the last step's direction, the blocked count and a byte the move / attack
    /// clears (not read in this unit).</summary>
    public byte LastDir { get; set; } = 8;
    public byte Blocked { get; set; }
    public byte Cell7FFC { get; set; }

    /// <summary>DS:AEF0: the step's "seen" byte (attacking, the square in view or a party-side creature).</summary>
    public byte StepSeen { get; set; }

    /// <summary>DS:A9F5, the party's facing (a fleeing creature runs from it).</summary>
    public byte PartyFacing { get => Fight.Memory.Position.Facing; set => Fight.Memory.Position.Facing = value; }

    // ---- helpers ----

    private byte Cb(EclCharacter c, int raw) => Fight.Record(c)[PodCombatRecord.ToModel(raw)];
    private void SetCb(EclCharacter c, int raw, byte v) => Fight.Record(c)[PodCombatRecord.ToModel(raw)] = v;
    private EclCharacter? Target(EclCharacter c) => Fight.Record(c).Other;
    private byte D(byte sides) => FightRules.Dice(Fight.Random, 1, sides);
    private byte Row(byte[] item, int k) => Fight.Items[item[0x2E], k];

    /// <summary>PoD <c>tpov_00ec:2cf6</c>(creature): the creature's actions end: combat +3 (initiative), +0 (spell),
    /// +6 (guarding), +5 (movement) = 0; true.</summary>
    public bool EndActions(EclCharacter c)
    {
        SetCb(c, RawInitiative, 0);
        SetCb(c, RawSpell, 0);
        SetCb(c, RawGuard, 0);
        SetCb(c, RawMovement, 0);
        return true;
    }

    /// <summary>PoD <c>tpov_00ec:2d45</c>(creature): the actions end; a creature not forced to flee (+0x0F) guards
    /// (+6 = 1) with the guard's line.</summary>
    public bool Guard(EclCharacter c)
    {
        bool r = EndActions(c);
        if (Cb(c, RawForced) == 0)
        {
            SetCb(c, RawGuard, 1);
            Calls.Line(PodAiText.Guard);
        }
        return r;
    }

    // ---- tpov_0062:000f the turn ----

    /// <summary>
    /// PoD <c>tpov_0062:000f</c>, the AI's turn: no target → the search (range 0xFF, relaxed); the keys; the view and the
    /// message rows; out of play → the actions end; the opening dice on the step row (+0x14: a row of 1..4 kept unless
    /// 1d4 = 1, else 1d8, an 8 giving 1d2 + 4, else 1d4); morale when no key ended it; a fleeing creature not forced to
    /// flee says so. Then the first of: <c>:02d5</c> (always no), a spell begun earlier (+0, <c>tpov_00bb:121c</c>), the
    /// heal <c>:024f</c>, a spell (<see cref="CastChoice"/>); else readying against the target (<see cref="Ready"/>),
    /// the keys, and while not done: with initiative above 0 (signed), in play and a target found, move / attack;
    /// otherwise finish. PoD has no item use and no turning here (SotSB's <c>tpov_0090:000f</c>, Curse's
    /// <c>tpov_005a:004b</c>).
    /// </summary>
    public void Turn(EclCharacter c)
    {
        if (Target(c) is null)
            Calls.Search(c, 0xFF, true, false, false);
        if (Fight.DqkIsRooted(c))
        {
            EndActions(c); // 0x2DE10
            return;
        }
        bool done = Keys(c);
        Calls.View();
        Calls.Clear();
        if (c.Pools[InPlay] == 0)
            done = EndActions(c);
        byte row = Cb(c, RawStepRow);
        if (row == 0 || row > 4 || D(4) == 1)
            row = D(8) == 8 ? (byte)(D(2) + 4) : D(4);
        SetCb(c, RawStepRow, row);
        if (!done)
            done = CheckMorale(c);
        if (Cb(c, RawFleeing) != 0 && Cb(c, RawForced) == 0)
            Calls.Say(c, PodAiText.Panic);
        if (done)
            return;
        if (NeverActs(c))
            EndActions(c);
        else if (Cb(c, RawSpell) > 0)
        {
            Calls.CastBegun(c, Cb(c, RawSpell));
            EndActions(c);
        }
        else if (Heal(c))
            EndActions(c);
        else if (!CastChoice(c))
        {
            Ready(c, Target(c));
            done = Keys(c);
            int readyings = 0;
            for (int guard = 0; !done; guard++)
            {
                if (guard > 200) // not the program's: a seam that never ends the turn (as in MonsterAi)
                {
                    Fight.Diagnostics.Add($"PoD AI loop for {c.Name} did not end; actions ended");
                    Finish(c);
                    return;
                }
                // Dark Queen's (0x2DE10) looks for a target first and asks for a turn left after it, so the roll and the target are made either way
                bool found = Fight.Dqk && Calls.Search(c, 0xFF, true, false, false);
                done = (sbyte)Cb(c, RawInitiative) > 0 && c.Pools[InPlay] != 0 && (Fight.Dqk ? found : Calls.Search(c, 0xFF, true, false, false))
                    ? MoveAttack(c) : Finish(c);
                // Original bug (docs/re/original-bugs.md, "PoD AI readying loop"): 0c1a's readying branch (a non-thrown
                // ranged weapon, an enemy adjacent) answers "not done" with nothing else done, so this loop calls it
                // again; when the readying kept the ranged weapon (cursed, a class that can't swap, a range-2 weapon
                // counted as melee) the program loops forever. Two such calls in a row: the actions end instead.
                readyings = !done && ReadiedOnly ? readyings + 1 : 0;
                if (readyings >= 2)
                    done = Finish(c);
            }
        }
    }

    /// <summary>PoD <c>tpov_0062:02d5</c>(creature): always false (a stub where Curse's item use stood).</summary>
    public static bool NeverActs(EclCharacter c) => false;

    // ---- tpov_0062:024f the heal ----

    /// <summary>
    /// PoD <c>tpov_0062:024f</c> (Curse <c>tpov_005a:024b</c>): not fleeing (+0x13), the combat byte +0x10 below DS:C592,
    /// a cleric level (class 0) above 0 or a paladin level (class 3) above 2 (<c>tpov_0102:1276</c>, the paladin's asked
    /// only without the cleric's), and someone to heal (<c>tpov_00a1:1329</c>, its byte argument 0x0D) → the heal
    /// <c>tpov_00a1:10d8</c>, true.
    /// </summary>
    public bool Heal(EclCharacter c)
    {
        if (Cb(c, RawFleeing) != 0)
            return false;
        byte b = 0x0D;
        if (Cb(c, RawHealCount) >= HealLimit)
            return false;
        if (Calls.ClassLevel(c, 0) == 0 && Calls.ClassLevel(c, 3) <= 2)
            return false;
        if (!Calls.HealTarget(c, ref b))
            return false;
        Calls.Heal(c);
        return true;
    }

    // ---- tpov_0062:02e8 / :03ed / :0471 / :04e4 the cast ----

    /// <summary>
    /// PoD <c>tpov_0062:02e8</c>: the memorised spells (record +0x1E + k, k = 0..0x8C) that are not 0, below 0x80 and
    /// castable in a fight (table byte 0x0B ≠ 0), sorted by the AI's priority (table byte 0x0D) high to low; a spell
    /// goes before the first one of no higher priority, so of equal ones the later read comes first. 0 ends.
    /// Original bug, mended: Pools' program begins at k = 1, so the computer never casts a spell in the first byte;
    /// Dark Queen's 0x2F817 begins at 0 (her 137 bytes; the view gives 0 past them).
    /// </summary>
    public byte[] SpellOrder(EclCharacter c)
    {
        var list = new byte[SpellSlots + 2]; // every byte filled, and the 0 that ends the list
        for (int k = SpellOrderAsProgram ? 1 : 0; k <= SpellSlots; k++)
        {
            byte s = c.Pools[Spells + k];
            if (s == 0 || s >= 0x80 || SpellRows[s].WhenCast == 0)
                continue;
            int i = 0;
            while (true)
            {
                if (list[i] == 0)
                {
                    list[i] = s;
                    break;
                }
                if (SpellRows[list[i]].AiPriority > SpellRows[s].AiPriority)
                {
                    i++;
                    continue;
                }
                do
                {
                    (list[i], s) = (s, list[i]);
                    i++;
                } while (s != 0 && i < list.Length);
                break;
            }
        }
        return list;
    }

    /// <summary>
    /// PoD <c>tpov_0062:0471</c> with <c>:03ed</c>: down <see cref="SpellOrder"/>, skipping an entry equal to the one
    /// before, the first spell whose worth round the creature itself (<c>tpov_00a1:41ef</c>) is above 0; 0 for none.
    /// </summary>
    public byte ChooseSpell(EclCharacter c)
    {
        var list = SpellOrder(c);
        byte cur = 0;
        int i = 0;
        bool ok = false;
        do
        {
            while (true) // PoD tpov_0062:03ed: the next entry not equal to the current one
            {
                if (list[i] == 0)
                {
                    cur = 0;
                    break;
                }
                if (list[i] == cur)
                {
                    i++;
                    continue;
                }
                cur = list[i];
                break;
            }
            if (cur != 0)
                ok = Calls.AreaWorth(c, cur) > 0;
        } while (!ok && cur != 0);
        return cur;
    }

    /// <summary>
    /// PoD <c>tpov_0062:04e4</c>, the AI's cast (SotSB <c>tpov_0090:0544</c> rewritten): nothing unless not fleeing
    /// (+0x13), the global byte 1 is 0, cast allowed (+1) and an NPC (+0x147 ≥ 0x7F) or quick magic (DS:AEDA). Then the
    /// spell (<see cref="ChooseSpell"/>), the ranger, paladin and fighter levels (classes 4, 3, 2: L); with a spell,
    /// 1d100 above 4 × L (a byte) and 1d5 not above the spell's priority (byte 0x0D) → the cast <c>tpov_00a1:24cd</c>;
    /// its result byte is the answer.
    /// </summary>
    public bool CastChoice(EclCharacter c)
    {
        if (Cb(c, RawFleeing) != 0 || Calls.Global(1) != 0 || Cb(c, RawMayCast) == 0 || (c.Pools[Npc] < 0x7F && !QuickMagic))
            return false;
        byte spell = ChooseSpell(c);
        byte l4 = Calls.ClassLevel(c, 4), l3 = Calls.ClassLevel(c, 3), l2 = Calls.ClassLevel(c, 2);
        byte limit = (byte)((byte)(l4 + l3 + l2 + (Fight.Dqk ? Calls.ClassLevel(c, 1) : 0)) * 4); // Dark Queen: the knight too
        byte result = 0;
        if (spell != 0 && D(100) > limit && SpellRows[spell].AiPriority >= D(5))
            result = Calls.CastAi(c, spell);
        return result != 0;
    }

    // ---- tpov_0062:105f finish, :10d1 keys ----

    /// <summary>PoD <c>tpov_0062:105f</c> (PoR's 0xBB0F): the message rows cleared; helpless, a ranged weapon or
    /// initiative 0 → the actions end; else the guard.</summary>
    public bool Finish(EclCharacter c)
    {
        Calls.Clear();
        if (Calls.Helpless(c) || Calls.Ranged(c) || Cb(c, RawInitiative) == 0)
            return EndActions(c);
        return Guard(c);
    }

    /// <summary>
    /// PoD <c>tpov_0062:10d1</c>: with a key (an extended key read as its second byte, so 0x32 / 0x2D are also Alt-M /
    /// Alt-X, as <see cref="MonsterAi.CheckKeystroke"/> says): 0x32 toggles quick magic with its line; space puts every creature
    /// with +0x147 below 0x80 and status (+0x1ED) not 1 back under the player (+0x1F0 = 0), and when that includes this
    /// creature its initiative becomes 20 (0x14) and the answer true; 0x2D calls the gods (<c>tpov_00a1:3d7e</c>).
    /// The keyboard is emptied either way.
    /// </summary>
    public bool Keys(EclCharacter c)
    {
        bool r = false;
        byte key = Calls.ReadKey();
        if (key == 0x32)
        {
            QuickMagic = !QuickMagic;
            Calls.Line(QuickMagic ? PodAiText.MagicOn : PodAiText.MagicOff);
        }
        else if (key == 0x20)
        {
            foreach (var m in Fight.List)
                if (m.Pools[Npc] < 0x80 && m.Pools[Status] != 1)
                    m.Pools[Auto] = 0;
            if (c.Pools[Auto] == 0)
            {
                SetCb(c, RawInitiative, 0x14);
                r = true;
            }
        }
        else if (key == 0x2D)
            Calls.Gods();
        Calls.FlushKeys();
        return r;
    }

    // ---- tpov_0062:11e7 morale ----

    /// <summary>
    /// PoD <c>tpov_0062:11e7</c> (SotSB <c>tpov_0090:12ac</c>): fleeing (+0x13) = 0. Forced to flee (+0x0F) → fleeing 1
    /// and the line, false. Only an NPC (+0x147 above 0x7F) goes on: DS:A7E1 = 2 × (+0x147 AND 0x7F) (a byte, no cap),
    /// trigger 0x11; steady (false) when it is not 0 and not below 100 − HP × 100 / max HP (16 bits, the quotient
    /// unsigned). Else DS:A7E1 = the enemy side's HP % (DS:AED9), trigger 0x11; steady when it is not 0, not below
    /// 100 − the global byte 0x1A and the creature is hostile (+0x1EF). Else the fastest enemy (<c>tpov_00a1:29d4</c>)
    /// against its own movement / 2 (<c>tpov_00ec:12e6</c>): not faster → fleeing 1, false; faster and Int (+0x13)
    /// above 5 → it surrenders (<c>tpov_00e2:149c</c>) and its actions end (true).
    /// </summary>
    public bool CheckMorale(EclCharacter c)
    {
        SetCb(c, RawFleeing, 0);
        if (Cb(c, RawForced) != 0)
        {
            SetCb(c, RawFleeing, 1);
            Calls.Say(c, PodAiText.Forced);
            return false;
        }
        if (c.Pools[Npc] <= 0x7F)
            return false;
        Morale = (byte)((c.Pools[Npc] & 0x7F) << 1);
        Calls.Trigger(c, 0x11);
        // HP × 100 as 16 bits, sign-extended (cwd) and divided unsigned: below 0x8000 for byte hit points, so the int
        // product is the same there; wide HP (docs/re/wide-hp.md) keeps the int. Max HP 0 is a divide error in the
        // program (rule (b)): 0 here.
        int q = c.HpMax == 0 ? 0 : c.Hp * 100 / c.HpMax;
        if (!(Morale < 100 - q || Morale == 0))
            return false;
        Morale = HostileHp;
        Calls.Trigger(c, 0x11);
        if (!(Morale < 100 - Calls.Global(0x1A) || Morale == 0 || c.Pools[Side] == 0))
            return false;
        byte fast = Calls.FastestEnemy(c);
        int own = Calls.Movement(c) >> 1;
        if (fast <= own)
        {
            SetCb(c, RawFleeing, 1);
            return false;
        }
        if (c.Pools[Int] > 5)
        {
            Calls.Surrender(c);
            return EndActions(c);
        }
        return false;
    }
}
