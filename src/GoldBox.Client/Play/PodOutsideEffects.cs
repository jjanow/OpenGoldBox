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
                Line(g, c, t.Effect(status), false); // tpov_00e2:0000: :1b08(text, 10, 0)
                return true;
            case EffectEvent.StatusDone or EffectEvent.GoesDownDone:
                // tpov_00e2:0000 after the status steps (:0099–:00b2, read s189) and tpov_00e2:1d19 after "goes down"
                // (:1fd4–:2020): outside a fight the delay root 047f:0d1a, then :1bef's clear; :0000 then redraws the
                // party list (tpov_00ec:07c0, DS:9CEE), which the Client's explore screen draws from the records anyway
                Hold(g);
                return true;
            case EffectEvent.NonWeaponDamage:
                // tpov_00e2:1d19 (read s189): "takes n points of damage " (n = 1: CS:1C80) and the element's words by
                // DS:A7D2 (AND 0xF7: 1 fire, 2 cold, 4 electricity; else magic when A7D2 AND 8 = A7D2), the panel, then
                // :2601(creature, 0, text), which outside a fight is :1b08(text, 10, 1)
                Line(g, c, DamageText(t, fx.PodPendingDamage.Damage, fx.PodPendingDamage.Flags), true);
                return true;
            case EffectEvent.DamageDone:
                g.Player.ClearFrom(0x12); // :2020, :1bef (the line's own clear came first)
                return true;
            case EffectEvent.GoesDown:
            {
                // :1f3e–:1fcf: "Goes Down" (CS:1CD6); unless 0x1A5 AND 8 (:1f5d skips both): ", and is Dying"
                // (CS:1CE0) for status 5, "is killed" (CS:1D0F) instead for status 6, 7, 8 (the set CS:1CEF);
                // :1b08(text, DS:9D93 + 1, 0)
                string s = t[CombatMsg.SpellGoesDown];
                if ((c[0x1A5] & 8) == 0)
                {
                    if (c[FightRules.Status] == 5)
                        s += t[CombatMsg.SpellAndIsDying];
                    if (c[FightRules.Status] is 6 or 7 or 8)
                        s = t[CombatMsg.SpellIsKilled];
                }
                Line(g, c, s, false);
                return true;
            }
            case EffectEvent.Healed:
                // :296e: 0x1FC = 0xB2 → CS:294A, else CS:295A, :1b08(10, 1)
                Line(g, c, t[c[0x1FC] == c[0xB2] ? CombatMsg.FullyHealed : CombatMsg.PartiallyHealed], true);
                return true;
            default:
                return false; // the other events are not raised outside a fight (the clouds are the combat map's)
        }
    }

    /// <summary><c>tpov_00e2:1d19</c>'s damage text (s189). The program passes only the low byte of DS:A7D8 to the
    /// number's conversion (<c>:1d99</c> mov al / push ax / root 047f:0fb2), so 256 points or more read wrong: an
    /// original bug, fixed here (the whole word; docs/re/original-bugs.md).</summary>
    public static string DamageText(CombatText t, ushort n, byte flags)
    {
        string s = n != 1
            ? t[CombatMsg.Takes] + n.ToString(System.Globalization.CultureInfo.InvariantCulture) + t[CombatMsg.PointsOfDamage]
            : t[CombatMsg.TakesOnePoint];
        return s + ((flags & 0xF7) switch
        {
            1 => t[CombatMsg.FromFire],
            2 => t[CombatMsg.FromCold],
            4 => t[CombatMsg.FromElectricity],
            _ => (flags & 8) == flags ? t[CombatMsg.FromMagic] : "",
        });
    }

    /// <summary>The delay root <c>047f:0d1a</c> (global byte 0x11 × 100 ms) and <c>:1bef</c>'s clear outside a fight.</summary>
    private static void Hold(PodGame g)
    {
        g.Player.Pause(PodBottomLine.DelayMs(g.Memory.PodGlobals[0x11]));
        g.Player.ClearFrom(0x12);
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
        Hold(g); // root 047f:0d1a, then :1bef outside a fight: (1, 0x12)–(0x26, 0x16)
    }
}
