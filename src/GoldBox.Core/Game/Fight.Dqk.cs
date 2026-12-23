using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The Dark Queen of Krynn v1.1's fight where it leaves Pools of Darkness' (docs/re/dqk-routine-ledger.md "Combat",
/// addresses are offsets in the program file): the turn, attack and end-of-fight code runs Pools' ports (<see cref="Fight.Pod"/>
/// is set too) and comes here for the differences. The program's game byte n (B20F + n) is
/// <see cref="EclMemory.PodGlobals"/>[n - 1].
/// </summary>
public sealed partial class Fight
{
    /// <summary>Game bytes: 0x3C the fight is under water, 0x22 the arena is a dungeon.</summary>
    public const int DqkUnderWaterByte = 0x3B, DqkDungeonByte = 0x21;

    /// <summary>Effect ids the fight code itself tests or adds: 0x95 (149) the drag of the water, 0xD5 (213) a carrier that
    /// always faces east and never acts on its own, 0x96 (150) moves freely under water, 0xB2 (178) held in place, 0xBE (190)
    /// stabs from behind as a thief of high level, 0xB8 (184) its misses count as hits for the blow's effects.</summary>
    public const byte DqkWaterDrag = 0x95, DqkRooted = 0xD5, DqkFreeInWater = 0x96, DqkHeld = 0xB2, DqkStabs = 0xBE,
        DqkEmptyBlow = 0xB8;

    /// <summary>The facing of a <see cref="DqkRooted"/> creature.</summary>
    public const byte DqkRootedFacing = 2;

    /// <summary>The side mask / terrain word DS:C2E7 with this value: the five-headed dragon of the gnomes' hall (0x2D554;
    /// ECL 65 at $A8BF and $A92B, the only scripts that set it), whom nobody escapes.</summary>
    public const int DqkFiveHeads = 0x20;

    /// <summary>DS:C2E7 at the fight's start (<see cref="FightStartArea.PodSides"/>).</summary>
    public int DqkTerrain { get; internal set; }

    /// <summary>The fight is under water (game byte 0x3C).</summary>
    public bool DqkUnderWater => Dqk && Memory.PodGlobals is { Length: > DqkUnderWaterByte } g && g[DqkUnderWaterByte] != 0;

    internal bool DqkIsRooted(EclCharacter c) => Dqk && c.HasEffect(DqkRooted);

    /// <summary>
    /// The draconians that burst (0x097A8, 0x0993F, 0x09A8B): the program calls them after every creature's turn (0x2299D) and
    /// after each phase of an attack (0x26177). The lists are the effects' (<see cref="EffectHandlers.DqkWaitingBlasts"/>).
    /// </summary>
    public void DqkBursts()
    {
        if (Spells is not FightSpells s)
            return;
        s.Bind(this); // nobody may have cast yet
        s.DqkBlasts();
    }

    // ---- the end ----

    /// <summary>The effects 0x22401 takes off everyone when the fight ends, ahead of Pools' end (<see cref="EndPod"/>).</summary>
    public static readonly byte[] DqkEndedEffects = [0xB0, 0xD0];

    private void EndDqk()
    {
        foreach (var c in List)
            foreach (byte id in DqkEndedEffects)
                FightRules.RemoveFirstEffect(c, id, Effects);
    }

    // ---- weapons, movement ----

    /// <summary>
    /// 0x24C93: the readied weapon's ammunition. Pools' (<see cref="PodCombatRows.FindAmmo"/>) with a second row of flags (0x0C
    /// besides 0x0A) that shoots without; under water nothing is found.
    /// </summary>
    public bool PodFindAmmo(EclCharacter c, out byte[]? ammo)
    {
        if (!Dqk)
            return PodCombatRows.FindAmmo(c, Items, out ammo);
        ammo = null;
        return !DqkUnderWater && DqkFindAmmo(c, Items, out ammo);
    }

    /// <summary><see cref="PodFindAmmo"/> above water.</summary>
    public static bool DqkFindAmmo(EclCharacter c, BaseItemTable items, out byte[]? ammo) =>
        PodCombatRows.FindAmmo(c, items, out ammo) ||
        PodCombatRows.Readied(c, items)[FightRules.SlotWeapon] is { } w && items[w[0x2E], BaseItemTable.Flags] == 0x0C;

    /// <summary>
    /// 0x0A63F: Pools' movement (<see cref="PodRoundStart.Movement"/>), then a third of it under water for anyone without
    /// effect 0x96, and none for a carrier of 0xB2.
    /// </summary>
    public byte PodMovement(EclCharacter c)
    {
        var g = Memory.PodGlobals;
        byte m = PodRoundStart.Movement(c, g.Length > PodRoundStart.PartyMoveByte ? g[PodRoundStart.PartyMoveByte] : (byte)0, Items);
        if (!Dqk)
            return m;
        if (DqkUnderWater && !c.HasEffect(DqkFreeInWater))
            m /= 3;
        return c.HasEffect(DqkHeld) ? (byte)0 : m;
    }

    /// <summary>The thief level the stab from behind counts with (0x274EF, 0x24F3D): a carrier of effect 0xBE who is no thief
    /// stabs five times over.</summary>
    private static byte DqkThiefLevel(EclCharacter c) =>
        PodThiefLevel(c) is var level && level != 0 || !c.HasEffect(DqkStabs) ? level : (byte)20;

    /// <summary>The facing a creature is given: a <see cref="DqkRooted"/> one's never changes (0x2ACCB, 0x26636, 0x23499).</summary>
    internal byte DqkFacing(EclCharacter c, int facing) => DqkIsRooted(c) ? DqkRootedFacing : (byte)facing;

    /// <summary>The effects whose carriers make no attack on an enemy who walks away from them (0x25646); they still count as
    /// having had their turn at it.</summary>
    public static readonly byte[] DqkNoFreeAttack = [0xD2, 0x6A, 0x1F, 0x33, 0x34, 0x35, 0x37, 0x76, 0x82, 0xD5];

    /// <summary>The spells that fizzle under water (0x272A3): fire, lightning and gas.</summary>
    public static readonly byte[] DqkNotUnderWater = [0x4A, 9, 0x2F, 0x76, 0x73, 0x7C];

    // ---- the save's moon, the knights ----

    // ---- the kender's taunt ----

    /// <summary>The turn menu offers Taunt (0x22CCF): a kender, and nobody has taunted in this fight.</summary>
    public bool DqkTauntOffered(EclCharacter c) =>
        Dqk && c[CreatureField.Race] == CokKenderRace && State.SotsbLure is null;

    /// <summary>
    /// Taunt (0x06CF5): Champions' yell (<see cref="CokYellTargets"/>) with effect 0x8C. The taunter becomes the lure
    /// DS:B45B (<see cref="FightState.SotsbLure"/>), whom a taunted creature picks first. The caller ends the actions.
    /// </summary>
    public void DqkTaunt(EclCharacter kender)
    {
        State.SotsbLure = kender;
        State.DamageFlags = 0;
        if (Effects is not EffectHandlers h)
            return;
        foreach (var c in CokYellTargets(List.ToList(), kender, c => h.SavingThrow(c, 4, 0)))
        {
            h.AddEffectWithMessage(c, PodAim.DqkLureEffect, 0, 0xFF, false, 0, false, EffectEvent.EffectGained);
            CokYelled?.Invoke(c, kender);
        }
    }

    // ---- weapons stuck in statues ----

    /// <summary>
    /// 0x4B5B7, first in the step after the fight: every weapon stuck in a statue (DS:B415, here
    /// <see cref="EncounterState.CokHeldItems"/>, filled by effects 153 and 187) goes back to its owner, who is counted afresh.
    /// The program gives it through the shop's take (0x4BAE5) and loses what the carry test refuses; ours always gives it back
    /// (docs/re/original-bugs.md).
    /// </summary>
    public void DqkHandBack()
    {
        foreach (var (owner, item) in Encounter.CokHeldItems)
        {
            owner.Items.Add(item);
            Recalculate?.Invoke(owner);
        }
        Encounter.CokHeldItems.Clear();
    }
}

/// <summary>
/// The Dark Queen of Krynn's knights before the fight (0x29B32, the chance 0x29AB0): Death Knights' rule
/// (<see cref="DkkLeadership"/>) on her record. Everyone's autocombat byte is set afresh; then each fit knight of the party
/// tries each fit NPC of Intelligence 4 or more that is still on its own: 1d100 below the chance and the player leads it.
/// </summary>
public static class DqkLeadership
{
    /// <summary>The knight's class, as <see cref="PodRecalc.Level"/> counts them.</summary>
    public const byte KnightClass = 1;

    private const int Charisma = 0x83, Intelligence = 0x7B, Order = 0x19A;

    /// <summary>Returns the first knight and NPC of a success (the shell's line), or null.</summary>
    public static (EclCharacter Knight, EclCharacter Led)? Apply(IReadOnlyList<EclCharacter> list,
        Func<EclCharacter, byte> knightLevel, Func<ushort, ushort> random)
    {
        foreach (var c in list)
            c[CreatureField.AutoCombat] = (byte)(c[FightRules.Hostile] != 0 ? 1 : c[CreatureField.Npc] & 0x80);
        (EclCharacter, EclCharacter)? first = null;
        foreach (var k in list)
        {
            if (k[FightRules.Hostile] != 0 || k[CreatureField.Npc] > 0x7F || knightLevel(k) == 0 || k[FightRules.Status] != 0)
                continue;
            foreach (var n in list)
            {
                if (n[FightRules.Hostile] != 0 || n[CreatureField.Npc] <= 0x7F || n[CreatureField.AutoCombat] == 0 ||
                    n[FightRules.Status] != 0 || n.Record[Intelligence] <= 3)
                    continue;
                if (FightRules.Dice(random, 1, 100) >= Chance(k))
                    continue;
                first ??= (k, n);
                n[CreatureField.AutoCombat] = 0;
            }
        }
        return first;
    }

    /// <summary>0x29AB0: the order's 20, 40 or 80 and 5 for each point of Charisma above 13.</summary>
    public static int Chance(EclCharacter knight)
    {
        int order = knight.Record[Order] switch { 1 => 20, 2 => 40, 3 => 80, _ => 0 };
        byte cha = knight.Record[Charisma];
        return order + (cha < 14 ? 0 : (byte)((cha - 13) * 5));
    }
}
