using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The handler texts of CoK's own effect handlers (group D1, docs/re/cok-effects.md section 2): keys of no catalog yet
/// (each a Pascal string of unit <c>tpov_0065</c> at the CS offset named); the Client has its own words for them.
/// </summary>
public static class CokEffectTexts
{
    public const string GoesMad = "EffectMsg.CokGoesMad", // CS:04B8 (handler 13)
        NewForm = "EffectMsg.CokNewForm", // CS:0BB4 (handler 32)
        Immolates = "EffectMsg.CokImmolates", // CS:15C3 (handler 48)
        Explodes = "EffectMsg.CokExplodes", // CS:18A4 (handler 60)
        Stunned = "EffectMsg.CokStunned", // CS:18AE (handler 60)
        Zapped = "EffectMsg.CokZapped"; // CS:1C47 (handler 66)

    /// <summary>Every key of this group.</summary>
    public static readonly IReadOnlyList<string> All = [GoesMad, NewForm, Immolates, Explodes, Stunned, Zapped];
}

// CoK's own effect handlers of group D1 (table DS:6B94, ids below 70; docs/re/cok-effects.md sections 2 and 4), read
// from the cok12 decompilation (s220 lane D1). The calls out, CoK -> Curse -> here: tpov_00db:1285 AddEffect,
// :01e9 RemoveEffect, :1db7 NonWeaponDamage, :113a SavingThrow, :1216 Dice, :1261 DamageDiceRoll, :00eb InflictStatus,
// :22b7 the entry into the fight (CokEnterFight), :2375 RunCokDeathThroes; tpov_00e6:2888 the distance, :2964
// EndActions, :1883 the message line (CotabLine), :14b5 / :1412 CokRecalc.StrDamage / StrHit, :12f8
// SotsbRecalc.DexMissile; tpov_0111:08d8 the area search (CombatMap.Search); tpov_0124:093e a debug print (nothing).
public sealed partial class EffectHandlers
{
    /// <summary>The readied weapon's item record (CoK record +0x147, a far pointer; the item's byte 0x32 is its plus).
    /// <c>FightKit</c> sets it from <see cref="CokRecalc.Equipment"/>; unset, no weapon.</summary>
    public Func<EclCharacter, byte[]?>? CokWeapon { get; set; }

    /// <summary>[Test seam] Replaces the area search <c>tpov_0111:08d8</c>(x, y, range 1, cone 0xFF, icon size) around a
    /// creature (the creature first). Unset: the fight's combat map (<see cref="CombatMap.Search"/>).</summary>
    internal Func<EclCharacter, IReadOnlyList<EclCharacter>>? CokAround { get; set; }

    /// <summary>
    /// Group D1's hook in <see cref="CokDispatch"/>: null when the id's routine is not one of this file's; true when it
    /// was settled here.
    /// </summary>
    private bool? CokD1(byte id, EclCharacter c, byte[]? node, bool removed)
    {
        switch (CokHandlers[id - 1].Routine)
        {
            case 0x00653881: // ids 5, 19, 24, 92: an empty routine (RETF 0Ah)
                return true;
            case 0x00650208:
                CokWeaponBlow(c);
                return true;
            case 0x006504C2:
                CokGoesMad(c, node);
                return true;
            case 0x00650BC9:
                CokNewForm(c);
                return true;
            case 0x006515CD:
                CokImmolates(c);
                return true;
            case 0x006517EA:
                if (removed)
                    CokFormEnds(c);
                return true;
            case 0x006518B9:
                if (removed)
                    CokExplodes(c);
                return true;
            case 0x00651C54:
                CokZaps(c);
                return true;
            case 0x00651F97:
                CokDeathThroes(c);
                return true;
            default:
                return null;
        }
    }

    /// <summary>
    /// <c>tpov_0065:0208</c> (id 7), the blow of a weapon-wielding creature: the plus of the readied weapon (item byte
    /// 0x32), the distance to the combat record's other creature (record +0x183, its +0x0A); THAC0 0x18C := base 0x59;
    /// next to it (distance below 2) the damage cell DS:6B30 := plus + 1d6 + Strength damage + 2 and THAC0 + Strength
    /// to-hit, else plus + 1d4 + 1 and THAC0 + the Dexterity missile adjustment. The program reads Strength's damage
    /// bonus before the die.
    /// </summary>
    private void CokWeaponBlow(EclCharacter c)
    {
        // No weapon: the program adds a stack byte it never set (original bug, docs/re/original-bugs.md); 0 here.
        byte plus = CokWeapon?.Invoke(c) is { Length: > 0x32 } w ? w[0x32] : (byte)0;
        var other = F.Record(c).Other;
        int distance;
        if (other is null || Geometry is null)
        {
            // [?] a nil other creature: the program measures to a nil record (garbage); taken as far here
            Diag("[?] CoK handler 7 (tpov_0065:0208) without an other creature or geometry: the far branch");
            distance = 0xFF;
        }
        else
            distance = (byte)Geometry.Distance(c, other);
        c[CreatureField.Thac0] = c[CreatureField.Thac0Base];
        if (distance < 2)
        {
            sbyte str = CokRecalc.StrDamage(c);
            byte die = DamageDiceRoll(1, 6);
            F.PendingDamage = (byte)(plus + die + str + 2);
            c[CreatureField.Thac0] = (byte)(c[CreatureField.Thac0] + CokRecalc.StrHit(c));
        }
        else
        {
            byte die = DamageDiceRoll(1, 4);
            F.PendingDamage = (byte)(plus + die + 1);
            c[CreatureField.Thac0] = (byte)(c[CreatureField.Thac0] + SotsbRecalc.DexMissile(c[0x17]));
        }
    }

    /// <summary>
    /// <c>tpov_00db:22b7</c>(creature, hit points, text), CoK's entry into the fight (Curse's <c>tpov_00e3:24c7</c>): the
    /// creature put back on its square (<c>tpov_0116:10f3</c>(c, x, y, 1); outside a fight always taken;
    /// <see cref="PutBackOnSquare"/>); refused → false. Else status 0, in play 1, HP := <paramref name="hp"/>, its icon
    /// drawn in a fight (presentation), the effect message (<c>tpov_00e6:228c</c>(c, 1, text)) and the sides counted
    /// (<c>tpov_00e6:268a</c>); true.
    /// </summary>
    private bool CokEnterFight(EclCharacter c, byte hp, string key)
    {
        if (!PutBackOnSquare(c))
            return false;
        c[Status] = 0;
        c[InPlay] = 1;
        c[Hp] = hp;
        CotabEffectMessage(c, key);
        FightRules.CountTeams(List?.Invoke() ?? [], F);
        return true;
    }

    /// <summary>
    /// <c>tpov_0065:04c2</c> (id 13), on any call: a creature not well (status ≠ 0) gets status 0 and in play 1, then
    /// enters the fight with 20 HP, "goes mad!" (CS:04B8); when it does: effects 0x20, 0x30, 0x39 (permanent, param
    /// 0xFF) and 0x3A (6 minutes, param 0xFF, removal runs its handler), this effect (0x0D, the node given) removed, and
    /// the memorised spells (58 bytes from +0x1E) cleared. The status and in-play bytes stay set when the square is
    /// refused (as the program does).
    /// </summary>
    private void CokGoesMad(EclCharacter c, byte[]? node)
    {
        if (c[Status] == 0)
            return;
        c[Status] = 0;
        c[InPlay] = 1;
        if (!CokEnterFight(c, 20, CokEffectTexts.GoesMad))
            return;
        AddEffect(c, 0x20, 0, 0xFF, false);
        AddEffect(c, 0x30, 0, 0xFF, false);
        AddEffect(c, 0x39, 0, 0xFF, false);
        AddEffect(c, 0x3A, 6, 0xFF, true);
        RemoveEffect(c, 0x0D, node);
        Array.Clear(c.Record, 0x1E, 0x3A);
    }

    /// <summary>
    /// <c>tpov_0065:0bc9</c> (id 32), on any call: as <see cref="CokGoesMad"/>'s opening ("Arises in a new form",
    /// CS:0BB4, 20 HP); when it enters: effects 0x3B (permanent), 0x3C (3 minutes) and 0x42 (permanent), all param 0xFF,
    /// then effects 0x20, 4, 0x30, 0x39 and 0x3A removed (the first of each id).
    /// </summary>
    private void CokNewForm(EclCharacter c)
    {
        if (c[Status] == 0)
            return;
        c[Status] = 0;
        c[InPlay] = 1;
        if (!CokEnterFight(c, 20, CokEffectTexts.NewForm))
            return;
        AddEffect(c, 0x3B, 0, 0xFF, false);
        AddEffect(c, 0x3C, 3, 0xFF, false);
        AddEffect(c, 0x42, 0, 0xFF, false);
        foreach (byte id in (ReadOnlySpan<byte>)[0x20, 0x04, 0x30, 0x39, 0x3A])
            RemoveEffect(c, id);
    }

    /// <summary>
    /// <c>tpov_0065:17ea</c> (id 58), on removal only: effects 0x3B (permanent) and 0x3C (3 minutes, removal runs its
    /// handler), param 0xFF; then effects 4, 0x20, 0x30 and 0x39 removed.
    /// </summary>
    private void CokFormEnds(EclCharacter c)
    {
        AddEffect(c, 0x3B, 0, 0xFF, false);
        AddEffect(c, 0x3C, 3, 0xFF, true);
        foreach (byte id in (ReadOnlySpan<byte>)[0x04, 0x20, 0x30, 0x39])
            RemoveEffect(c, id);
    }

    /// <summary>The creatures around <paramref name="c"/> (<c>tpov_0111:08d8</c>, range 1; the creature first), or null
    /// (with a diagnostic) when there is no combat map.</summary>
    private IReadOnlyList<EclCharacter>? CokAroundOf(EclCharacter c, byte id)
    {
        if (CokAround is { } f)
            return f(c);
        if (Map is { } m && _attached is { } fight && m.OnMap(c))
            return m.Search(fight, c, 1);
        Diag($"(b) a host without that part (play wires it): CoK handler {id}'s area search needs the combat map; skipped");
        return null;
    }

    /// <summary>
    /// <c>tpov_0065:15cd</c> (id 48), on any call: the list around the creature, "immolates" (CS:15C3, row 10, pause),
    /// then every listed creature but the first (the burning one) still in play (+0x189) takes 1d6
    /// (<c>tpov_00db:1db7</c>, no save). The list is copied before the damage.
    /// </summary>
    private void CokImmolates(EclCharacter c)
    {
        if (CokAroundOf(c, 48) is not { } around)
            return;
        var listed = around.ToList();
        CotabLine(c, CokEffectTexts.Immolates, 10, true);
        for (int i = 1; i < listed.Count; i++)
            if (listed[i][InPlay] != 0)
                NonWeaponDamage(listed[i], DamageDiceRoll(1, 6), 0, false);
    }

    /// <summary>
    /// <c>tpov_0065:18b9</c> (id 60), on removal only: the list around the creature, then the creature goes with status
    /// 8 and "explodes!" (CS:18A4, <c>tpov_00db:00eb</c>); every listed creature but the first still in play takes 3d6
    /// (no save), then a save of type 4 (modifier 0): failed, "is stunned" (CS:18AE, row 10, pause) and effect 0x6A
    /// (permanent, param 0xFF). Then the death throes run (<c>tpov_00db:2375</c>).
    /// </summary>
    private void CokExplodes(EclCharacter c)
    {
        var listed = CokAroundOf(c, 60)?.ToList();
        EffectText = CokEffectTexts.Explodes;
        try
        {
            InflictStatus(c, 8, EffectEvent.HandlerLine);
        }
        finally
        {
            EffectText = null;
        }
        if (listed is not null)
            for (int i = 1; i < listed.Count; i++)
            {
                var o = listed[i];
                if (o[InPlay] == 0)
                    continue;
                NonWeaponDamage(o, DamageDiceRoll(3, 6), 0, false);
                if (!SavingThrow(o, 4, 0))
                {
                    CotabLine(o, CokEffectTexts.Stunned, 10, true);
                    AddEffect(o, 0x6A, 0, 0xFF, false);
                }
            }
        if (_attached is { } fight)
            fight.RunCokDeathThroes();
        else
            Diag("(b) a host without that part (play wires it): CoK handler 60's death throes need the fight; skipped");
    }

    /// <summary>
    /// <c>tpov_0065:1c54</c> (id 66), on any call: the list around the creature; the first listed from the second on
    /// whose hostile byte (+0x18A) differs from the creature's gets "gets zapped!" (CS:1C47, row 10, pause) and 2d6 (no
    /// save), and the creature's actions end (<c>tpov_00e6:2964</c>). None: nothing.
    /// </summary>
    private void CokZaps(EclCharacter c)
    {
        if (CokAroundOf(c, 66) is not { } around)
            return;
        var o = around.Skip(1).FirstOrDefault(t => t[Hostile] != c[Hostile]);
        if (o is null)
            return;
        CotabLine(o, CokEffectTexts.Zapped, 10, true);
        NonWeaponDamage(o, DamageDiceRoll(2, 6), 0, false);
        FightRules.EndActions(F.Record(c));
    }

    /// <summary>
    /// <c>tpov_0065:1f97</c> (id 68), on any call: a creature out of play (+0x189 = 0) gets status 10 and a slot in the
    /// death-throes list (DS:6B95, <see cref="Fight.QueueCokDeathThroes"/>), and effect 0x44 is removed from it.
    /// </summary>
    private void CokDeathThroes(EclCharacter c)
    {
        if (c[InPlay] != 0)
            return;
        if (_attached is { } fight)
            fight.QueueCokDeathThroes(c);
        else
        {
            c[Status] = Fight.CokStatusDeathThroes;
            Diag("(b) a host without that part (play wires it): CoK handler 68's death-throes list needs the fight");
        }
        RemoveEffect(c, 0x44);
    }
}
