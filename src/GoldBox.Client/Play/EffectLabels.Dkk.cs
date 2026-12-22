using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

public static partial class EffectLabels
{
    /// <summary>Death Knights' labels (<see cref="DkkTable"/>) while its game runs.</summary>
    public static void UseDkk(IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names) =>
        _labels = DkkTable(spells, names);

    /// <summary>
    /// Death Knights' labels by the routine each id runs (<see cref="EffectHandlers.DkkHandlers"/>, docs/re/dkk-effects.md
    /// section 1): Champions' label of the id whose routine it is, or a label of what its own routine does. Many ids mean
    /// something else than in Champions. Empty routines take the name of the spell that adds them, else <c>EFFECT nn</c>.
    /// </summary>
    public static Dictionary<byte, (string Name, EffectKind Kind, bool Resist)> DkkTable(
        IReadOnlyList<GoldBox.Data.Module.SpellEntry>? spells, IReadOnlyList<string>? names)
    {
        var cok = CokTable(null, null);
        (string, EffectKind, bool) G(string n, bool resist = false) => (n, EffectKind.Good, resist);
        (string, EffectKind, bool) B(string n) => (n, EffectKind.Bad, false);
        (string, EffectKind, bool) N(string n) => (n, EffectKind.Neutral, false);
        var t = new Dictionary<byte, (string, EffectKind, bool)>
        {
            [2] = N("STUNS"), [4] = G("SUMMONED HIT-7"), [6] = B("STUNNED"), [13] = B("REDUCED"), [21] = B("SILENCED"),
            [30] = B("COUGHING"), [31] = B("HELPLESS"), [32] = G("UNSEEN BY ANIM"), [34] = G("DISPEL EVIL"), [37] = G("BLINKING"),
            [48] = G("BARKSKIN"), [51] = B("SNAKE CHARMED"), [52] = B("HELD"), [53] = B("ASLEEP"), [57] = B("AC-4, NO SAVES"),
            [58] = G("MIND BLANK", true), [59] = G("GLOBE", true), [60] = G("IRON SKIN"), [65] = G("NO SHOCK", true),
            [66] = G("NEEDS +3 WEAP.", true), [67] = N("DRAIN 1 LEVEL"), [68] = N("DRAIN 2 LEVELS"), [70] = N("FIRE AURA"),
            [74] = N("FIRE TOUCH"), [75] = B("HURT BY COLD"), [76] = G("HEALED BY FIRE", true), [78] = N("CASTS FIREBALL"),
            [80] = G("NO CONFUSION", true), [81] = N("CHARM GAZE"), [83] = G("SHOCK,COLD 1/2", true), [84] = G("REGENERATES"),
            [87] = G("IRON GOLEM", true), [90] = N("ACID BREATH"), [92] = G("NO TERROR", true), [93] = G("BLUNT 1/2", true),
            [100] = N("DEATH BREATH"), [101] = G("FLESH GOLEM", true), [104] = N("FIRE BREATH"), [106] = N("BLINDING SMOKE"),
            [108] = B("SMOKE BLINDED"), [109] = N("HEALED TODAY"), [117] = N("UNDEAD BANE"),
        };
        for (int id = 1; id < EffectHandlers.DkkHandlers.Length; id++)
            if (EffectHandlers.DkkHandlers[id] is { Kind: DkkEffectKind.Cok or DkkEffectKind.CokInFight } h && !t.ContainsKey((byte)id)
                && cok.TryGetValue(h.Cok, out var label))
                t[(byte)id] = label;
        NameBySpell(t, spells, names);
        return t;
    }
}
