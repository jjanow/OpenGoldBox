using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Champions of Krynn v1.2's effect dispatcher <c>tpov_00db:057c(creature, class)</c> (a variant of Curse's
/// <c>tpov_00e3:0414</c>): each class runs its effect ids in order through the per-id trigger <c>tpov_00db:0352</c>
/// (Curse's <c>tpov_00e3:027a</c>, <see cref="TriggerEffect"/>), which calls the handler <c>tpov_00db:01a8</c> into
/// CoK's table (<see cref="CokDispatch"/>). Classes 6 and 9 first run CoK's magic resistance <c>tpov_00db:04f3</c>.
/// Oracle: tools/scripts/cok_effects_oracle.py (docs/re/cok-explore.md section 2).
/// </summary>
public sealed partial class EffectHandlers
{
    /// <summary>
    /// <c>tpov_00db:057c</c>'s lists, read from the routine (ids hex): class 0 and every class past 24 run nothing, 22 and
    /// 23 nothing either; 24 (0x18, the fight begun) runs 0x52 only. Classes 12 (the save roll) and 16 (the attack roll)
    /// are the ones the explore rolls run (<see cref="CokExploreRolls"/>).
    /// </summary>
    public static readonly IReadOnlyDictionary<int, byte[]> CokClasses = new Dictionary<int, byte[]>
    {
        [1] = [0x25, 0x19],
        [2] = [0x58, 0x57, 0x56, 0x51, 0x45, 0x40, 0x41],
        [3] = [0x45, 0x40, 0x41, 0x51, 0x56, 0x57],
        [4] = [0x07, 0x1D, 0x4B, 0x69, 0x72, 0x73, 0x75],
        [5] = [0x3B, 0x1C, 0x29, 0x64, 0x67, 0x5D, 0x65, 0x70],
        [6] = [0x47, 0x3B, 0x3D, 0x0A, 0x14, 0x66, 0x11, 0x1C, 0x62, 0x49, 0x3F],
        [7] = [0x33, 0x34, 0x35, 0x1F, 0x03, 0x1B],
        [8] = [0x52, 0x59, 0x38],
        [9] = [0x47, 0x74, 0x5C, 0x3B, 0x5F, 0x60, 0x61, 0x62, 0x63, 0x12, 0x3F],
        [10] = [0x07, 0x76, 0x77, 0x39, 0x01, 0x02, 0x21, 0x24, 0x31, 0x1A, 0x4B],
        [11] = [0x21, 0x11, 0x08, 0x09, 0x2D, 0x2E, 0x1E],
        [12] = [0x5E, 0x08, 0x09, 0x0A, 0x11, 0x14, 0x21, 0x24, 0x2D, 0x2E, 0x31, 0x3D, 0x63, 0x32, 0x36],
        [13] = [0x44, 0x43, 0x0D, 0x20, 0x46],
        [14] = [0x06, 0x55, 0x54, 0x53, 0x4E, 0x4A, 0x04, 0x5A, 0x68],
        [15] = [0x4F, 0x4C, 0x48, 0x42, 0x30, 0x15, 0x1E, 0x0B, 0x4D],
        [16] = [0x19, 0x25, 0x2F, 0x59],
        [17] = [0x01, 0x02, 0x0B],
        [18] = [0x27, 0x2A],
        [19] = [0x17, 0x38, 0x0B],
        [20] = [0x32, 0x36],
        [21] = [0x23],
        [24] = [0x52],
    };

    /// <summary>The classes that run <see cref="CokMagicResistance"/> before their list.</summary>
    public static readonly IReadOnlySet<int> CokResistClasses = new HashSet<int> { 6, 9 };

    /// <summary>CoK's item-in-use byte DS:711D (set through <see cref="FightSpells.UsingItem"/>): its casting level
    /// <c>tpov_00e6:29fe</c> gives 6 while it is set.</summary>
    public bool CokCell711D { get; set; }

    /// <summary>[Test seam] DKoK's class 9 without effect 0x3A, as the program: its list <c>tpov_00c5:055b</c> leaves Mind
    /// Blank (spell 112, handler <c>tpov_0068:1063</c>) out, so the spell does nothing there. PoD's class 9 has its Mind Blank
    /// (0x7B, <c>tpov_007c:3240</c>, the same handler); in play DKoK's has it too.</summary>
    internal bool DkkMindBlankAsProgram { get; set; }

    /// <summary><c>tpov_00db:057c(creature, class)</c>: <see cref="Trigger"/>'s CoK branch.</summary>
    private void CokTrigger(int trigger, EclCharacter c)
    {
        // the creature variable (EffectHandlers.CokS4.cs): each id reads it again, a handler may change it
        var outer = _cokVar;
        _cokVar = c;
        try
        {
            if (CokResistClasses.Contains(trigger))
                CokMagicResistance(_cokVar);
            if ((Dkk ? DkkClasses : CokClasses).TryGetValue(trigger, out var ids))
                foreach (var id in ids)
                    TriggerEffect(_cokVar, id);
            if (Dkk && trigger == 9 && !DkkMindBlankAsProgram)
                TriggerEffect(_cokVar, 0x3A); // Mind Blank, missing from the program's list (docs/re/original-bugs.md)
            _cokVarOut = _cokVar;
        }
        finally
        {
            _cokVar = outer;
        }
    }

    /// <summary>
    /// <c>tpov_00db:04f3(creature)</c>: SotSB's <c>tpov_0145:01e1</c> on CoK's record. With record 0x187 (signed) not 0,
    /// an effect pending (DS:6B2F) and no damage (DS:6B30) or element bit 3 (DS:6B31): the casting level of the spell
    /// DS:6B33 (<c>tpov_00e6:29fe</c>, <see cref="CasterLevel"/>), then 1d100 at most 0x187 + (11 − level) × 5, a byte
    /// sum compared unsigned, → damage 0 and, unless the effect is 0x5B or 0x52, the effect 0.
    /// </summary>
    private void CokMagicResistance(EclCharacter c)
    {
        sbyte mr = (sbyte)c[CreatureField.MagicResistance];
        if (mr == 0 || (Cells.PendingEffect == 0 && !(Dkk && (F.DamageFlags & 8) != 0)) || // DKoK tpov_00c5:0471: magic damage too
             !(F.PendingDamage == 0 || (F.DamageFlags & 8) != 0))
            return;
        byte level;
        if (CasterLevel is { } cl) // a fight's or camp's spells (FightSpells.CasterLevel, its CoK branch)
            level = cl(Cells.Spell);
        else if (SpellTable is { } table) // an engine with no spells attached (the explore engine): the same routine
            level = Dkk // tpov_00cf:2c33
                ? FightSpells.DkkCasterLevel(CurrentCharacter(), Cells.Spell, table[Cells.Spell].CastClass, CokCell711D, Session)
                : FightSpells.CokCasterLevel(CurrentCharacter(), table[Cells.Spell].CastClass, CokCell711D, Session);
        else
        {
            Diag("CoK magic resistance without the spell table for the casting level tpov_00e6:29fe: level 0");
            level = 0;
        }
        byte roll = Dice(1, 100);
        if (roll > (byte)(mr + (11 - level) * 5))
            return;
        F.PendingDamage = 0;
        if (Cells.PendingEffect is not (0x5B or 0x52))
            Cells.PendingEffect = 0;
    }
}
