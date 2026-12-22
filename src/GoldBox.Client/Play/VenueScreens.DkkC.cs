using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

/// <summary>Death Knights of Krynn's FIX in the camp (docs/re/dkk-camp.md section 3).</summary>
public static partial class VenueScreens
{
    /// <summary>
    /// Death Knights' FIX (<c>tpov_0057:2fd4</c>, <see cref="DkkCampFix"/>) for the shell's FIX: its quiet rests run as the camp's
    /// Rest does, its effect calls are the temple's, each cure names the member. Null without the game's Random or effect engine.
    /// </summary>
    public static FixRules? DkkFixRules(CampContext c)
    {
        if (c.DkkRandom is not { } random || c.Effects is not { } fx)
            return null;
        var temple = new CokTempleScreen(c.Trade, fx, [], "");
        DkkCampFix Make(Action<EclCharacter, string> say) => new(c.Rest, random)
        {
            RemoveEffect = temple.RemoveEffect,
            CurseRoutine = temple.RemoveCurse,
            HealHp = (m, n) => fx.RestoreHitPoints(m, n, false),
            ClassLevels = fx.CotabClassLevels,
            Redraw = () => c.Trade.RosterDrawn(),
            Message = (m, text) => say(m, c.Text[text switch
            {
                DkkCampFix.Said.Healed => Msg.SotsbFixHealed,
                DkkCampFix.Said.Flesh => Msg.SotsbFixFlesh,
                DkkCampFix.Said.Detoxified => Msg.SotsbFixDetoxified,
                DkkCampFix.Said.Raised => Msg.SotsbFixRaised,
                DkkCampFix.Said.CurseRelieved => Msg.SotsbFixCurse,
                _ => Msg.SotsbFixSight,
            }].ToUpperInvariant()),
        };
        return new FixRules
        {
            Missing = () => Make((_, _) => { }).Missing(),
            Allowed = () => Make((_, _) => { }).Allowed, // the no-magic cell
            Run = say => Make(say).Run(new CampScreens.RestUi(c)),
        };
    }
}
