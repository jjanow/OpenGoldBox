using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// SotSB's View → Heal / Cure (<c>tpov_0100:3dc0</c> / <c>:3eea</c>, read s156 lane Z; <see cref="SotsbPaladin"/>):
/// Curse's screens with SotSB's effects (0x6D healed today, 0x6E cured this week), its four diseases and the healthy
/// member's line under the paladin's name. Our wordings (no game files).
/// </summary>
public class SotsbPaladinViewTests
{
    private sealed record Run(TradeContext T, EclCharacter Paladin, EclCharacter Head, List<object?> Seen);

    private static Run Make(params int[] answers)
    {
        var p = new EclParty();
        var head = new EclCharacter(null, CreatureLayout.Sotsb.RecordSize, CreatureLayout.Sotsb) { Name = "Bob" };
        var paladin = new EclCharacter(null, CreatureLayout.Sotsb.RecordSize, CreatureLayout.Sotsb) { Name = "Ann" };
        paladin[CreatureField.Class] = 3;
        paladin[CreatureField.Levels + 3] = 5;
        paladin[CreatureField.CureDiseaseUses] = 2;
        head[CreatureField.HpMax] = 40;
        head[CreatureField.Hp] = 20;
        p.Members.Add(head);
        p.Members.Add(paladin);
        p.CurrentIndex = 1;
        var seen = new List<object?>();
        var queue = new Queue<int>(answers);
        var dialog = new Dialog(r =>
        {
            switch (r)
            {
                case ChoiceRequest c:
                    seen.Add(("choice", c.MenuPrompt));
                    return queue.Dequeue();
                case DelayRequest { BottomLine: { } bl }:
                    seen.Add(("row24", bl.Text));
                    return null;
                default:
                    return null;
            }
        }, new TextWindow());
        var t = new TradeContext
        {
            Dialog = dialog,
            Text = new GameText(),
            Party = p,
            Pool = new uint[7],
            Treasure = [],
            Random = _ => 0,
            Memory = new EclMemory(),
            Cotab = true,
            Sotsb = true,
        };
        return new Run(t, paladin, head, seen);
    }

    [Fact]
    public void Heal_heals_twice_the_paladin_level_and_marks_the_paladin_with_0x6D()
    {
        var r = Make(0);
        var x = new CombatText();
        Assert.Equal(SotsbAbilityResult.Healed, CharacterView.SotsbHeal(r.T, r.Paladin));
        Assert.Equal(30, r.Head[CreatureField.Hp]); // 20 + 2 × 5
        Assert.Equal(("row24", "BOB" + x[CombatMsg.ViewHealed]), ((string, string))r.Seen[1]!);
        Assert.NotNull(EffectHandlers.FindEffect(r.Paladin, FightItemScreens.SotsbHealedToday));
        Assert.False(FightItemScreens.HealShownSotsb(r.Paladin, false)); // gone from View until the effect ends
    }

    [Fact]
    public void Cure_of_a_healthy_member_names_the_paladin()
    {
        var r = Make(0, 0); // the head; Yes
        var x = new CombatText();
        Assert.Equal(SotsbAbilityResult.CuredHealthy, CharacterView.SotsbCure(r.T, r.Paladin));
        Assert.Equal(x[CombatMsg.ViewCureAnyway].TrimEnd(), ((string, string?))r.Seen[1]! is var (_, q) ? q : null);
        Assert.Equal(("row24", "ANN" + x[CombatMsg.SotsbViewCuresHealthy]), ((string, string))r.Seen[2]!);
        Assert.Equal(1, r.Paladin[CreatureField.CureDiseaseUses]);
        Assert.NotNull(EffectHandlers.FindEffect(r.Paladin, SotsbPaladin.CuredThisWeek));
    }

    [Fact]
    public void Cure_of_a_sick_member_removes_the_four_diseases_without_asking()
    {
        var r = Make(0); // the head only: no question
        EffectHandlers.AddEffect(r.Head, 0x2B, 100, 0, false);
        EffectHandlers.AddEffect(r.Head, 0x32, 100, 0, false); // Curse's fifth disease: not SotSB's
        var x = new CombatText();
        Assert.Equal(SotsbAbilityResult.Cured, CharacterView.SotsbCure(r.T, r.Paladin));
        Assert.Null(EffectHandlers.FindEffect(r.Head, 0x2B));
        Assert.NotNull(EffectHandlers.FindEffect(r.Head, 0x32));
        Assert.Equal(("row24", "BOB" + x[CombatMsg.ViewCured]), ((string, string))r.Seen[1]!);
    }

    [Fact]
    public void Cure_declined_changes_nothing()
    {
        var r = Make(0, 1); // the head; No
        Assert.Equal(SotsbAbilityResult.Declined, CharacterView.SotsbCure(r.T, r.Paladin));
        Assert.Equal(2, r.Paladin[CreatureField.CureDiseaseUses]);
        Assert.Null(EffectHandlers.FindEffect(r.Paladin, SotsbPaladin.CuredThisWeek));
    }

    [Fact]
    public void Sotsbs_missiles_pick_their_pictures_by_sotsbs_item_types()
    {
        Assert.Single(FlightAnimation.MissileSotsb(0, 0, 5, 0, 0x1E, 2).Frames); // the arrow
        Assert.Equal(4, FlightAnimation.MissileSotsb(0, 0, 5, 0, 3, 2).Frames.Count); // COMSPR 3's burst
        Assert.Equal(8, FlightAnimation.MissileSotsb(0, 0, 5, 0, 0x1C, 2).Frames[0].Block);
        Assert.Equal(7, FlightAnimation.MissileSotsb(0, 0, 5, 0, 0x55, 2).Frames[0].Block); // Curse's 0x55 is no type here
    }

    [Fact]
    public void Sotsbs_icon_load_turns_8_into_an_opaque_0()
    {
        // tpov_0195:01cf: root:3fd8 DS:19A4 -> DS:19B4 after the load, the see-through mask the load's (colour 0)
        var p = CombatArt.SotsbIcon(new CombatPicture(2, 2, [0, 8, 13, 4]));
        Assert.Equal(new byte[] { 0, 0, 13, 4 }, p.Pixels);
        Assert.Equal(new[] { true, false, false, false }, p.Clear);
        // The Amiga art (s160) in its palette run at 32: 32 + 8 becomes 32 + 0, drawn; 0 stays see-through.
        var a = CombatArt.SotsbIcon(new CombatPicture(2, 2, [0, 40, 45, 36]), 32);
        Assert.Equal(new byte[] { 0, 32, 45, 36 }, a.Pixels);
        Assert.Equal(new[] { true, false, false, false }, a.Clear);
    }
}
