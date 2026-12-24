using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

public sealed partial class EffectHandlers
{
    /// <summary>The effect of Feeblemind in this game: 0x44, Death Knights' 0x3D; -1 in the games without it (Pool of Radiance,
    /// Champions, whose 0x44 is another effect).</summary>
    private int FeeblemindEffect => _dkk ? DkkFeeblemindEffect : !_cok && (Cotab || Sotsb || PodRolls) ? 0x44 : -1;

    /// <summary>Death Knights' own Feeblemind 0x3D, the id its FIX, Heal, Mind Blank and class 15 look for.</summary>
    internal const byte DkkFeeblemindEffect = 0x3D;

    /// <summary>[Test seam] Death Knights' Feeblemind as the program has it: spell 93 puts 0x44 on, there a two-level drain by touch,
    /// and 0x3D has an empty handler. In play it is Curse's (user, s236; docs/re/original-bugs.md).</summary>
    internal bool DkkFeeblemindAsProgram { get; set; }

    /// <summary>The current Intelligence and Wisdom rebuilt from the permanent ones and the items (the games' own recalculation,
    /// abilities 1 and 2, which their Heal runs). A record of a game without Feeblemind is left alone.</summary>
    public static void RestoreMind(EclCharacter c)
    {
        for (byte ability = 1; ability <= 2; ability++)
        {
            if (c.Layout == CreatureLayout.Cotab)
                CotabAbilities.Recalculate(ability, c);
            else if (c.Layout == CreatureLayout.Sotsb)
                SotsbAbilities.Recalculate(ability, c);
            else if (c.Layout == CreatureLayout.Dkk)
                CokAbilities.Recalculate(ability, c);
            else if (c.Layout == CreatureLayout.Pod || c.Layout == CreatureLayout.Dqk)
                Mind.Value.Abilities(c, ability);
        }
    }

    /// <summary>The game's class pass (spell slots, saves, THAC0), run on copies by <see cref="MindReturns"/>: Curse's
    /// <c>tpov_00fe:03c6</c>, Silver Blades' <c>tpov_0164:0366</c>. Pools' comes from <see cref="PodRecalcs"/>,
    /// Death Knights' is <see cref="DkkClassRecalc"/>. Null (a host
    /// without the program's tables): the slots wait for the next class pass.</summary>
    public Action<EclCharacter>? ClassPass { get; set; }

    /// <summary>
    /// The end of a feeblemind, however it went: <see cref="RestoreMind"/>, then the spell slots, and the spells known by them,
    /// that a class pass took while Intelligence and Wisdom were down (a level drained or gained, a load; s236). The game's own
    /// class pass runs on two copies, with the values before and after: what differs is what the mind decides, and only that is
    /// taken over, where the member holds the lower value. The rest of the pass (items unreadied, saves, THAC0) never reaches
    /// the member.
    /// </summary>
    private void MindReturns(EclCharacter c)
    {
        var (slots, slotCount, known, knownCount) = c.Layout == CreatureLayout.Cotab ? (0x12D, 15, 0x79, 100)
            : c.Layout == CreatureLayout.Sotsb ? (0x132, 0x1C, 0x71, 0x75)
            : c.Layout == CreatureLayout.Pod ? (0x17D, 0x1B, 0xB3, 0x7E)
            : c.Layout == CreatureLayout.Dkk && DkkRecord.HasCaster(c.Record) // four lists of eight levels
                ? (CreatureLayout.Dkk.Offset(CreatureField.ClericSlots), 0x20, CreatureLayout.Dkk.Offset(CreatureField.SpellsKnown) + 1, FightSpells.DkkLastSpell)
            : c.Layout == CreatureLayout.Dqk ? (0x167, 0x24, 0x157, 0x10) // the spells known are bits, 16 bytes of them
            : (0, 0, 0, 0);
        var pass = PodRolls ? podRecalcs is { } r ? r.Class : PodSeams.ClassRecalc : _dkk ? DkkClassRecalc : ClassPass;
        if (slotCount == 0 || pass is null)
        {
            RestoreMind(c);
            return;
        }
        var before = Passed(c, pass);
        RestoreMind(c);
        var after = Passed(c, pass);
        void TakeOver(int first, int count)
        {
            for (int i = first; i < first + count; i++)
                if (after[i] > before[i] && c[i] == before[i])
                    c[i] = after[i];
        }
        TakeOver(slots, slotCount);
        if (c.Layout == CreatureLayout.Dqk)
            for (int i = known; i < known + knownCount; i++)
                c[i] |= (byte)(after[i] & ~before[i]);
        else
            TakeOver(known, knownCount);
    }

    /// <summary>A copy of the member after the class pass.</summary>
    private static EclCharacter Passed(EclCharacter c, Action<EclCharacter> pass)
    {
        var copy = new EclCharacter(c.Record, c.Record.Length, c.Layout);
        copy.Items.AddRange(c.Items.Select(i => (byte[])i.Clone()));
        copy.Effects.AddRange(c.Effects.Select(e => (byte[])e.Clone()));
        pass(copy);
        return copy;
    }

    /// <summary>Abilities 1 and 2 read no table of the program.</summary>
    private static readonly Lazy<PodRecalc> Mind = new(() => new PodRecalc(new byte[0x10000]));

    /// <summary>
    /// A loaded member whose feeblemind was dispelled before s235, or by the original game: both values are what Feeblemind
    /// leaves (3, Curse 7), the effect is gone, and a permanent one is higher. Then <see cref="RestoreMind"/>.
    /// </summary>
    public static bool RestoreLostMind(EclCharacter c)
    {
        if (c.Layout is not { } layout || layout != CreatureLayout.Cotab && layout != CreatureLayout.Sotsb && layout != CreatureLayout.Pod && layout != CreatureLayout.Dqk)
            return false;
        byte left = layout == CreatureLayout.Cotab ? (byte)7 : (byte)3;
        if (c[CreatureField.Abilities + 1] != left || c[CreatureField.Abilities + 2] != left || FindEffect(c, 0x44) is not null
            || c[CreatureField.AbilitiesPermanent + 1] <= left && c[CreatureField.AbilitiesPermanent + 2] <= left)
            return false;
        RestoreMind(c);
        return true;
    }
}
