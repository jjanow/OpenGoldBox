using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>Dark Queen in played fights: auraks take the turn of effect 151 (user, s236; docs/re/original-bugs.md), and what a
/// cloud's end says (0x09507).</summary>
[Collection("PodHostScreens")] // the static fight hook (RunFight)
public sealed class DqkAuraksAndCloudsTests
{
    private sealed record Seen(int Turns, int Breaths, int Bolts, int Hurt);

    private static Seen Watch(byte id, bool asProgram)
    {
        int turns = 0, breaths = 0, bolts = 0, hurt = 0;
        DqkFightTests.Play(DqkFightTests.Game('D', (id, 3)), f =>
        {
            var fx = (EffectHandlers)f.Effects;
            fx.DqkAuraksAsProgram = asProgram;
            int before = 0;
            int PartyHp() => f.List.Where(c => c[FightRules.Hostile] == 0).Sum(c => c.Hp);
            fx.HandlerObserver = (e, c, _, removed) =>
            {
                if (e != 151 || removed)
                    return;
                Assert.Equal(1, c[FightRules.Hostile]);
                turns++;
                before = PartyHp();
            };
            fx.Event += (c, _) =>
            {
                breaths += fx.EffectText?.EndsWith("8412", StringComparison.Ordinal) == true ? 1 : 0;
                bolts += fx.EffectText?.EndsWith("8427", StringComparison.Ordinal) == true ? 1 : 0;
                hurt += turns > 0 && PartyHp() < before ? 1 : 0;
            };
            f.State.RoundLimit = 30;
            f.Run();
        });
        return new(turns, breaths, bolts, hurt);
    }

    [DqkTheory]
    [InlineData(77)]
    [InlineData(91)]
    public void An_aurak_breathes_and_throws_bolts(byte id)
    {
        var now = Watch(id, false);
        Assert.True(now.Turns > 0 && now.Breaths + now.Bolts > 0 && now.Hurt > 0, now.ToString());
        var program = Watch(id, true); // the slip in class 14: never
        Assert.Equal((0, 0, 0), (program.Turns, program.Breaths, program.Bolts));
    }

    [DqkTheory]
    [InlineData(new byte[] { 0x1D }, new[] { EffectEvent.AirClears })]
    [InlineData(new byte[] { EffectHandlers.DqkAcid }, new[] { EffectEvent.AcidDrains })]
    [InlineData(new byte[] { CombatMap.PodBladeBarrier }, new[] { EffectEvent.BladesEnd, EffectEvent.AirClears })]
    [InlineData(new byte[] { EffectHandlers.DqkAcid, 0x1D, CombatMap.PodBladeBarrier }, new[] { EffectEvent.BladesEnd, EffectEvent.AcidDrains })]
    public void A_clouds_end_says_what_went(byte[] terrains, EffectEvent[] lines)
    {
        var said = new List<EffectEvent>();
        DqkFightTests.Play(DqkFightTests.Game('D', (1, 2)), f =>
        {
            var fx = (EffectHandlers)f.Effects;
            foreach (byte t in terrains)
                ((CombatMap)f.Geometry!).PodClouds.Add(new CotabCloud { Caster = f.List[0], X = 1, Y = 1, PodRounds = 1, PodTerrain = t });
            fx.Event += (_, e) =>
            {
                if (e is EffectEvent.AirClears or EffectEvent.BladesEnd or EffectEvent.AcidDrains)
                    said.Add(e);
            };
            f.State.RoundLimit = 2;
            f.Run();
        });
        Assert.Equal(lines, said);
    }
}
