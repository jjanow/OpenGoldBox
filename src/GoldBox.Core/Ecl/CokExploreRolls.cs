namespace GoldBox.Core.Ecl;

/// <summary>
/// Champions of Krynn v1.2's to-hit <c>tpov_00db:0ffb</c> and saving throw <c>tpov_00db:113a</c> on the 409-byte record
/// (docs/re/cok-explore.md section 2). Both roll CoK's dice <c>tpov_00db:1216</c> (Curse's, <see cref="EclPartyRules.Dice"/>)
/// and run the effect dispatcher <c>tpov_00db:057c</c> (class 16 for the to-hit, 12 for the save) on the roll; that
/// dispatcher is CoK's own (a variant of Curse's <c>tpov_00e3:0414</c>, <see cref="Game.EffectHandlers.CokClasses"/>):
/// the <c>trigger</c> argument, else the hook the attached effect engine set (<see cref="EclPartyRules.CotabEffectTrigger"/>,
/// <see cref="Game.EffectHandlers.AttachTo"/>); with neither the roll is left as it is, with a diagnostic when the member
/// carries effects. Oracle: tools/scripts/cok_explore_oracle.py.
/// </summary>
public static class CokExploreRolls
{
    /// <summary>Record fields the two routines read (cok-records.md).</summary>
    public static readonly CreatureRef Ac = CreatureField.Ac, SaveBonus = CreatureField.SaveBonus,
        Saves = CreatureField.Saves.PastEnd, MagicUserLevel = CreatureField.Levels + 5, Robe = CreatureField.Robe;

    /// <summary>The moon phase words: region-0 variable $4CF8 + robe (area offset 0x3F0 + 2 robe, docs/re/cok-moons.md
    /// section 2); phase 0 low sanction, 2 high sanction.</summary>
    public const int MoonPhaseBase = 0x4CF8;

    /// <summary>
    /// <c>tpov_00db:0ffb</c>(t, member): 1d20 (DS:6B3B); 1 or less misses; 20 counts as 100; the class-16 effects may
    /// change it; a negative roll (as a signed byte) misses; hits when AC (rec 0x18D) &lt; roll + t (t unsigned).
    /// </summary>
    public static bool ToHit(EclPartyRules rules, EclCharacter m, int t, Func<EclCharacter, int, int, int>? trigger = null,
        Action<string>? diagnostic = null)
    {
        int roll = rules.Dice(1, 20);
        if ((sbyte)(byte)roll <= 1)
            return false;
        if (roll == 20)
            roll = 100;
        roll = (sbyte)(byte)Trigger(m, 16, roll, trigger ?? rules.CotabEffectTrigger, diagnostic);
        return roll >= 0 && m[Ac] < roll + (byte)t;
    }

    /// <summary>
    /// <c>tpov_00db:113a</c>(bonus, type, member): 1d20 (DS:6B2E); 1 fails, 20 saves. Otherwise a magic-user (rec 0xFE
    /// &gt; 0, signed) of a robe (rec 0x5E ≠ 0) takes the moon: phase 0 lowers the bonus by 1, phase 2 raises it
    /// (<c>:116d</c>). Total = (byte)(roll + save bonus rec 0x17C + bonus, both signed); the class-12 effects may change
    /// it (type in DS:6B43); saves unless total &lt; rec 0xD0 + type (type signed, so 0x80.. reads below 0xD0).
    /// </summary>
    public static bool Save(EclPartyRules rules, EclCharacter m, int type, int bonus,
        Func<EclCharacter, int, int, int>? trigger = null, Action<string>? diagnostic = null)
    {
        int roll = rules.Dice(1, 20);
        if (roll == 1)
            return false;
        if (roll == 20)
            return true;
        byte b = (byte)bonus;
        b = (byte)(b + MoonBonus(rules.Memory, m));
        int total = (byte)(roll + (sbyte)m[SaveBonus] + (sbyte)b);
        rules.LastSaveType = type; // DS:6B43, the type the class-12 effects read
        total = (byte)Trigger(m, 12, total, trigger ?? rules.CotabEffectTrigger, diagnostic);
        return total >= m[Saves + (sbyte)(byte)type];
    }

    /// <summary>The moon's part of a save (<c>tpov_00db:116d</c>), the same in and out of a fight: a magic-user (rec 0xFE
    /// &gt; 0, signed) of a robe (rec 0x5E) gets -1 at phase 0, +1 at phase 2; anyone else 0.</summary>
    public static int MoonBonus(EclMemory memory, EclCharacter m)
    {
        if ((sbyte)m[MagicUserLevel] <= 0 || m[Robe] == 0)
            return 0;
        return Game.CokMoons.SaveModifier((ushort)MoonPhase(memory, m[Robe]));
    }

    /// <summary>The phase word the save reads for a robe byte r (<c>tpov_00db:116d</c>: area word r + 0x1F8, i.e.
    /// $4CF8 + r; robes are 1-3, a larger byte reads further words of region 0 as the program does). Dark Queen keeps them as bytes
    /// of her globals, b20f + 0x1F9 + r (read by the save 0x08576).</summary>
    public static int MoonPhase(EclMemory memory, byte robe) =>
        memory.PodGlobals is { IsEmpty: false } g ? g[0x1F8 + robe] : memory.Read((ushort)(MoonPhaseBase + robe));

    private static int Trigger(EclCharacter m, int cls, int roll, Func<EclCharacter, int, int, int>? trigger,
        Action<string>? diagnostic)
    {
        if (trigger is not null)
            return trigger(m, cls, roll);
        if (m.Effects.Count > 0)
            diagnostic?.Invoke($"{m.Name}: no effect engine attached for CoK's dispatcher tpov_00db:057c (class {cls}); roll unchanged");
        return roll;
    }
}
