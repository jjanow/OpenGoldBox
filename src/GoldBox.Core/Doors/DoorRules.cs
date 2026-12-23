using GoldBox.Core.Ecl;

namespace GoldBox.Core.Doors;

/// <summary>Barrier value of a face as the engine reads it (plane 3, docs/re/geo-format.md "Barriers").</summary>
public enum DoorBarrier : byte
{
    Impassable = 0,
    Passable = 1,
    /// <summary>Locked door: Bash / Pick / Knock.</summary>
    Locked = 2,
    /// <summary>Harder door: Pick never opens it, Bash needs 18/91+, Knock needs a magic-user level.</summary>
    Barred = 3,
}

/// <summary>Door-menu choice.</summary>
public enum DoorAction
{
    Bash,
    Pick,
    Knock,
}

/// <summary>
/// The fields of a party member the door routines read (creature record offsets, docs/re/character-format.md).
/// </summary>
/// <param name="Strength">0x10.</param>
/// <param name="StrengthExceptional">0x16 (1..100 with Strength 18; 100 = 18/00).</param>
/// <param name="OpenLocks">0x78, thief skill in percent.</param>
/// <param name="Status">0x10C; Pick needs 0 (okay). Bash does not read it.</param>
/// <param name="MagicUserLevel">0x9B, signed.</param>
/// <param name="ThiefLevel">0x9C, signed.</param>
/// <param name="Memorised">The spell slots (PoR 21 at 0x17, Curse 84 at 0x1E; 0 = empty, bit 7 = not yet memorised).</param>
/// <param name="OldThiefActive">Curse only (<c>tpov_0099:0275</c>): an old thief level (0x111 + 6) above 0 while the new
/// class has passed the old one (<c>tpov_00fe:13d1</c>, <see cref="EclMemory.CotabSecondClassActive"/>). Always false
/// for PoR's layout.</param>
public sealed record DoorMember(
    byte Strength,
    byte StrengthExceptional,
    byte OpenLocks,
    byte Status,
    sbyte MagicUserLevel,
    sbyte ThiefLevel,
    byte[] Memorised,
    bool OldThiefActive = false)
{
    public static readonly CreatureRef StrengthOffset = CreatureField.Abilities;
    public static readonly CreatureRef StrengthExceptionalOffset = CreatureField.StrengthExceptional;
    public static readonly CreatureRef SpellSlotsOffset = CreatureField.SpellsMemorised;
    /// <summary>PoR's slot count (the layout's <see cref="CreatureField.SpellsMemorised"/> count is used).</summary>
    public const int SpellSlots = 21;
    public static readonly CreatureRef OpenLocksOffset = CreatureField.ThiefSkills + 1;
    public static readonly CreatureRef MagicUserLevelOffset = CreatureField.Levels + 5;
    public static readonly CreatureRef ThiefLevelOffset = CreatureField.Levels + 6;
    public static readonly CreatureRef StatusOffset = CreatureField.Status;

    /// <summary>Reads the fields from a creature record, by the layout of its size (PoR's for any size no layout has).</summary>
    public static DoorMember FromRecord(ReadOnlySpan<byte> r)
    {
        var l = CreatureLayout.ForSize(r.Length) ?? CreatureLayout.Por;
        int slots = l.Slot(CreatureField.SpellsMemorised)?.Count ?? SpellSlots;
        bool oldThief = false;
        if (l.Has(CreatureField.LevelsOld) && l.Has(CreatureField.LevelAtChange))
        {
            // tpov_0099:0275(6): the current level < 1, the old level > 0 and tpov_00fe:13d1 (the first non-zero current
            // level of a human, race 7, above record 0xE6; slot 7 when the first seven are 0). SotSB's tpov_00d6:023d
            // with tpov_0164:0d6b: human is race 6, seven classes (the first non-zero of six, else the seventh), 0xEF.
            // CoK's tpov_0092:0275 with tpov_00f7:0eab: human is race 6 (rec 0x5A), eight classes, the first non-zero of
            // seven, else the eighth (0xF9 + 7); the level at the change 0xD7 (docs/re/cok-explore.md section 1).
            bool sotsb = ReferenceEquals(l, CreatureLayout.Sotsb);
            bool cok = ReferenceEquals(l, CreatureLayout.Cok); // Death Knights has no old classes: it never comes here
            int lv = l.Offset(CreatureField.Levels);
            int level = 0;
            if (r[l.Offset(CreatureField.Race)] == (sotsb || cok ? 6 : 7))
            {
                int i = 0, last = sotsb ? 6 : 7;
                while (i < last && r[lv + i] == 0)
                    i++;
                level = (sbyte)r[lv + i];
            }
            oldThief = (sbyte)r[l.Offset(CreatureField.LevelsOld + 6)] > 0
                       && level > (sbyte)r[l.Offset(CreatureField.LevelAtChange)];
        }
        return new(r[l.Offset(StrengthOffset)], r[l.Offset(StrengthExceptionalOffset)], r[l.Offset(OpenLocksOffset)],
            r[l.Offset(StatusOffset)], (sbyte)r[l.Offset(MagicUserLevelOffset)], (sbyte)r[l.Offset(ThiefLevelOffset)],
            r.Slice(l.Offset(SpellSlotsOffset), slots).ToArray(), oldThief);
    }

    /// <summary>The menu's thief test (PoR 0x16901(6); Curse <c>tpov_0099:0275(6)</c> also counts an active old class).</summary>
    public bool HasThief => ThiefLevel > 0 || OldThiefActive;

    public static DoorMember FromCharacter(EclCharacter c) => FromRecord(c.Record);

    /// <summary>
    /// First slot holding exactly spell <paramref name="spell"/> (GAME.OVR 0x16C76: slots 0..20 compared for
    /// equality, so a pending slot with bit 7 set does not count), or -1.
    /// </summary>
    public int SlotOf(byte spell) => Array.IndexOf(Memorised, spell);
}

/// <summary>The three door-menu flags DS:6DDE (Bash), DS:6DDF (Pick), DS:6DE0 (Knock).</summary>
public sealed class DoorMenuFlags
{
    public bool Bash { get; set; } = true;
    public bool Pick { get; set; } = true;
    public bool Knock { get; set; } = true;

    /// <summary>All three set to 1: after every completed step (0x16E74) and at start-up (0xE915).</summary>
    public void Reset() => Bash = Pick = Knock = true;
}

/// <summary>
/// The rules that differ between the games' door menus and steps (PoR GAME.OVR 0x17438 and its routines; Curse
/// <c>tpov_0099:0b80</c> and its routines, docs/re/cotab-ecl.md §7 "Doors").
/// </summary>
/// <param name="BashLockedAbove18">Barrier 2: Strength 19–25 rolls (Curse <c>:02f3</c>: 19–20 1d8 &lt; 8, 21 1d10 &lt; 10,
/// 22–23 1d12 &lt; 12, 24 1d20 &lt; 20, 25 always). PoR's program has no roll above 18, so a giant's strength never opens an
/// easy door: an original bug, fixed with Curse's rolls (docs/re/original-bugs.md; <see cref="PorAsProgram"/>).</param>
/// <param name="KnockBarredBySpell">Barrier 3 lists Knock when a member has spell 31 memorised (Curse); PoR: a
/// magic-user level.</param>
/// <param name="SealWhenOnlyExit">With only Exit left the party's face becomes barrier 0 (PoR 0x166CB); Curse's
/// <c>:003c</c> is empty.</param>
/// <param name="BumpOnRefusal">A refused step or failed try plays the bump (PoR DS:2622); Curse plays none.</param>
/// <param name="MoveDelayMs">The move's CRT Delay after the step sound (Curse <c>:0813</c> Delay(50); PoR none).</param>
/// <param name="Menu">A locked or barred face (2, 3) opens the Bash / Pick / Knock menu. False: it refuses as a wall does.</param>
public sealed record DoorRuleSet(bool BashLockedAbove18, bool KnockBarredBySpell, bool SealWhenOnlyExit,
    bool BumpOnRefusal, int MoveDelayMs, bool Menu = true)
{
    public static readonly DoorRuleSet Por = new(true, false, true, true, 0);
    /// <summary>[Test seam] PoR's door rules as the program has them.</summary>
    public static readonly DoorRuleSet PorAsProgram = Por with { BashLockedAbove18 = false };
    public static readonly DoorRuleSet Cotab = new(true, true, false, false, 50);
    /// <summary>Death Knights of Krynn (<c>tpov_0054:06ec</c>): only a face of passage 1 lets the party through; no menu.</summary>
    public static readonly DoorRuleSet Dkk = Cotab with { Menu = false };
}

/// <summary>Result of one Bash / Pick / Knock choice.</summary>
/// <param name="Opened">The door opened: both faces become passable and the party steps through.</param>
/// <param name="Member">0-based party index of the member who opened it, or -1.</param>
/// <param name="Draws">Random draws made (each roll is one Random call).</param>
/// <param name="KnockSlot">Spell slot cleared by Knock, or -1.</param>
public readonly record struct DoorAttempt(bool Opened, int Member, int Draws, int KnockSlot = -1);

/// <summary>
/// The door menu's Bash / Pick / Knock routines of PoR DOS v1.3 (GAME.OVR 0x1695F, 0x16BAA, 0x16D13; menu
/// 0x17443–0x1771B), as docs/re/geo-format.md "Door menu" describes them. Pure functions of the party, the barrier
/// and the generator, so they replay a DOSBox capture from its RandSeed.
/// </summary>
public static class DoorRules
{
    /// <summary>Spell id of Knock (GAME.OVR 0x16D13 / 0x174DF pass 0x1F).</summary>
    public const byte KnockSpell = 31;

    /// <summary>The game's dice routine (0x2BCCD) with count 1: Random(sides) + 1, one draw.</summary>
    private static int Roll(TurboPascalRandom rng, ushort sides) => rng.Next(sides) + 1;

    /// <summary>Which choices the menu offers (Exit is always there).</summary>
    public static IReadOnlyList<DoorAction> MenuChoices(DoorBarrier barrier, IReadOnlyList<DoorMember> party,
        DoorMenuFlags flags, DoorRuleSet? rules = null)
    {
        rules ??= DoorRuleSet.Por;
        var list = new List<DoorAction>(3);
        if (flags.Bash)
            list.Add(DoorAction.Bash);
        if (flags.Pick && party.Any(m => m.HasThief))
            list.Add(DoorAction.Pick);
        if (flags.Knock && (barrier == DoorBarrier.Barred && !rules.KnockBarredBySpell
                ? party.Any(m => m.MagicUserLevel > 0)
                : party.Any(m => m.SlotOf(KnockSpell) >= 0)))
            list.Add(DoorAction.Knock);
        return list;
    }

    /// <summary>
    /// Bash (0x1695F): members in party order until one succeeds. In PoR's program only a Strength of 3..18 rolls at a
    /// locked door (<see cref="DoorRuleSet.BashLockedAbove18"/>);
    /// status is not checked. Barrier 3: a member below 18/91 clears <see cref="DoorMenuFlags.Bash"/>, and the loop
    /// still goes on to the next member. Any barrier other than 3 uses the barrier-2 table.
    /// </summary>
    public static DoorAttempt Bash(DoorBarrier barrier, IReadOnlyList<DoorMember> party, TurboPascalRandom rng,
        DoorMenuFlags flags, DoorRuleSet? rules = null)
    {
        bool above18 = (rules ?? DoorRuleSet.Por).BashLockedAbove18;
        long start = rng.Draws;
        for (int i = 0; i < party.Count; i++)
        {
            bool ok = barrier == DoorBarrier.Barred
                ? BashBarred(party[i], rng, flags)
                : BashLocked(party[i], rng, above18);
            if (ok)
                return new DoorAttempt(true, i, (int)(rng.Draws - start));
        }
        return new DoorAttempt(false, -1, (int)(rng.Draws - start));
    }

    // Barrier 2 (0x16A78–0x16B2F). Strength outside the tables (and 18 with exceptional > 100): no roll, no success.
    private static bool BashLocked(DoorMember m, TurboPascalRandom rng, bool above18)
    {
        int s = m.Strength;
        if (above18)
        {
            // Curse tpov_0099:02f3 (barrier 2, after PoR's 3..18 table)
            switch (s)
            {
                case 19 or 20: return Roll(rng, 8) < 8;
                case 21: return Roll(rng, 10) < 10;
                case 22 or 23: return Roll(rng, 12) < 12;
                case 24: return Roll(rng, 20) < 20;
                case 25: return true;
            }
        }
        if (s is >= 3 and <= 7)
            return Roll(rng, 6) == 1;
        if (s is >= 8 and <= 15)
            return Roll(rng, 6) <= 2;
        if (s is 16 or 17)
            return Roll(rng, 6) <= 3;
        if (s != 18)
            return false;
        int e = m.StrengthExceptional;
        if (e <= 50)
            return Roll(rng, 6) <= 3;
        if (e <= 99)
            return Roll(rng, 6) <= 4;
        if (e == 100)
            return Roll(rng, 6) <= 5;
        return false;
    }

    // Barrier 3 (0x169AB–0x16A70).
    private static bool BashBarred(DoorMember m, TurboPascalRandom rng, DoorMenuFlags flags)
    {
        switch (m.Strength)
        {
            case 18:
                if (m.StrengthExceptional is >= 91 and <= 99)
                    return Roll(rng, 6) == 1;
                if (m.StrengthExceptional == 100)
                    return Roll(rng, 6) <= 2;
                flags.Bash = false;
                return false;
            case 19 or 20:
                return Roll(rng, 6) <= 3;
            case 21 or 22:
                return Roll(rng, 6) <= 4;
            case 23:
                return Roll(rng, 6) <= 5;
            case 24:
                return Roll(rng, 8) <= 7;
            case 25:
                return true;
            default:
                flags.Bash = false;
                return false;
        }
    }

    /// <summary>
    /// Pick. Barrier 2 (0x16BAA): every member in order rolls 1d100 until one succeeds (roll ≤ open locks and
    /// status 0), whatever the class; then <see cref="DoorMenuFlags.Pick"/> is cleared. Barrier 3 (0x176E0): no
    /// roll, the flag is cleared, the door stays shut.
    /// </summary>
    public static DoorAttempt Pick(DoorBarrier barrier, IReadOnlyList<DoorMember> party, TurboPascalRandom rng, DoorMenuFlags flags)
    {
        flags.Pick = false;
        if (barrier == DoorBarrier.Barred)
            return new DoorAttempt(false, -1, 0);
        long start = rng.Draws;
        for (int i = 0; i < party.Count; i++)
        {
            int r = Roll(rng, 100);
            if (r <= party[i].OpenLocks && party[i].Status == 0)
                return new DoorAttempt(true, i, (int)(rng.Draws - start));
        }
        return new DoorAttempt(false, -1, (int)(rng.Draws - start));
    }

    /// <summary>
    /// Knock (0x16D13, both barriers): the first member with spell 31 memorised loses that slot (set to 0) and the
    /// party steps through; without one nothing happens. No draw. The caller clears the slot. Unlike Bash and Pick the
    /// program sets no face (no 0x167D4 on this path, read s52), leaving the door locked in the map; the caller
    /// (<c>AreaLoop.DoorMenu</c>) sets both faces as Bash and Pick do (original bug, fixed: user, s53).
    /// </summary>
    public static DoorAttempt Knock(IReadOnlyList<DoorMember> party)
    {
        for (int i = 0; i < party.Count; i++)
        {
            int slot = party[i].SlotOf(KnockSpell);
            if (slot >= 0)
                return new DoorAttempt(true, i, 0, slot);
        }
        return new DoorAttempt(false, -1, 0);
    }
}
