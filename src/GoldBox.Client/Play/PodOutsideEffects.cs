using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// PoD's handler lines outside a fight (s188 lane L): the game's own effect engine (<see cref="PodGame.Effects"/>, PoD's
/// handler unit <c>tpov_007c</c>; a fight runs its own) raises them when an effect ticks or ends while exploring, in the
/// camp or its rest (<see cref="PodGame.ExpireEffect"/>, the clock <c>tpov_00b2:02e7</c>). Every one goes through
/// <c>tpov_00ec:1b08</c>(creature, text, row, pause), whose out-of-fight branch (DS:880C ≠ 5, <c>:1b76</c>–<c>:1be6</c>,
/// read s188) ignores the row: R = 0x12 while the rest loop runs (DS:AE7D ≠ 0), else 0x11; the window (1, R)–(0x26,
/// 0x16) cleared, the name at (1, R + 1) (<c>:1c22</c>), the text from (1, R + 2) in colour 10; with the pause flag the
/// delay root <c>047f:0d1a</c> (global byte 0x11 × 100 ms, no key), then <c>:1bef</c>'s clear (outside a fight (1, 0x12)–(0x26, 0x16), <c>:1c0c</c>). The callers:
/// <c>tpov_00ec:2601</c> (the effect message) outside a fight is <c>:1b08</c>(text, 10, 1) alone (<c>:27a5</c>, no
/// picture); <c>:296e</c> (the healed amount) <c>:1b08</c>(10, 1); <c>tpov_00e2:0000</c> (a status) <c>:1b08</c>(text, 10, 0).
/// </summary>
public static class PodOutsideEffects
{
    /// <summary>Listens to <paramref name="g"/>'s outside engine; <paramref name="text"/> words the catalogue keys and events.</summary>
    public static void Attach(PodGame g, CombatText text) =>
        g.Effects.Event += (c, e) => Show(g, text, c, e, g.Effects);

    /// <summary>The event's line as <c>tpov_00ec:1b08</c> draws it outside a fight; false for an event it does not draw.</summary>
    public static bool Show(PodGame g, CombatText t, EclCharacter c, EffectEvent e, EffectHandlers fx)
    {
        if (g.Memory.GameMode == 5)
            return false; // a fight's lines are the fight's (its own engine); not expected here
        switch (e)
        {
            case EffectEvent.HandlerLine when fx.EffectText is { } line:
                Line(g, c, t.Effect(line) + (fx.EffectSuffix ?? ""), fx.EffectPause);
                return true;
            case EffectEvent.EffectGained when fx.EffectText is { Length: > 0 } said: // tpov_00e2:2039: only a non-empty text
                Line(g, c, t.Effect(said), true); // :2601 outside a fight: :1b08(text, 10, 1)
                return true;
            case EffectEvent.Collapses or EffectEvent.DeadForever or EffectEvent.FallsDead or EffectEvent.Stoned
                when fx.StatusText is { } status:
                Line(g, c, t.Effect(status), false); // tpov_00e2:0000: :1b08(text, 10, 0); its end out of a fight [?]
                return true;
            case EffectEvent.Healed:
                // :296e: 0x1FC = 0xB2 → CS:294A, else CS:295A, :1b08(10, 1)
                Line(g, c, t[c[0x1FC] == c[0xB2] ? CombatMsg.FullyHealed : CombatMsg.PartiallyHealed], true);
                return true;
            default:
                return false; // the other events' out-of-fight drawing is not read [?]
        }
    }

    /// <summary><c>tpov_00ec:1b08</c>'s out-of-fight branch.</summary>
    public static void Line(PodGame g, EclCharacter c, string text, bool pause)
    {
        var p = g.Player;
        int r = g.Rest?.Resting == true ? 0x12 : 0x11; // DS:AE7D
        p.ClearFrom(r);
        p.PrintAt(1, r + 1, c.Name, PodHostScreens.NameColour(g, c));
        p.PrintAt(1, r + 2, text, 10);
        if (!pause)
            return;
        p.Pause(PodBottomLine.DelayMs(g.Memory.PodGlobals[0x11])); // root 047f:0d1a
        p.ClearFrom(0x12);                                         // :1bef outside a fight: (1, 0x12)–(0x26, 0x16)
    }
}
