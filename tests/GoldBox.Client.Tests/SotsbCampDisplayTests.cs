using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// SotSB's camp Display <c>tpov_00e1:158d</c> (read s173, sotsb13): every effect of a member's list named by the
/// table DS:2227 + 38·id (empty names left out; the module's <c>EffectLabel.SotsbN</c>), else the own none line
/// CS:1576, a blank entry after each member, no title.
/// </summary>
public class SotsbCampDisplayTests
{
    [Fact]
    public void Each_effect_is_named_by_sotsbs_table_and_unnamed_ones_are_left_out()
    {
        var text = new GameText(new Dictionary<string, string>
        {
            ["EffectLabel.Sotsb1"] = "Blessed",
            ["EffectLabel.Sotsb55"] = "POISONED",
            ["Msg.SotsbNoMagicalEffects"] = " <No Magical Effects>",
        });
        var a = new EclCharacter(new byte[0x1B7], 0x1B7) { Name = "ALIA" };
        var b = new EclCharacter(new byte[0x1B7], 0x1B7) { Name = "BORN" };
        EffectHandlers.AddEffect(a, 1, 10, 0, false);
        EffectHandlers.AddEffect(a, 0x40, 10, 0, false);     // no name in the table: left out
        EffectHandlers.AddEffect(a, 55, 10, 0, false);
        EffectHandlers.AddEffect(b, 0x40, 10, 0, false);     // only unnamed effects: the none line
        var party = new EclParty();
        party.Members.AddRange([a, b]);
        party.CurrentIndex = 0;
        ListRequest? shown = null;
        var memory = new EclMemory { Party = party };
        var state = new CampState();
        var spells = new CampSpells(new SpellTable(new Dictionary<int, SpellInfo>()), _ => false);
        var camp = new CampContext
        {
            Trade = new TradeContext
            {
                Dialog = new Dialog(r =>
                {
                    shown = r as ListRequest ?? throw new InvalidOperationException($"unexpected {r}");
                    return new ListAnswer(-1, 0);
                }, new TextWindow()),
                Text = text,
                Party = party,
                Pool = new uint[7],
                Treasure = [],
                Random = _ => 0,
                Memory = memory,
                Sotsb = true,
            },
            State = state,
            Spells = spells,
            Rest = new CampRest(memory, state, spells, _ => 0, (_, _) => { }, _ => false),
            Memory = memory,
        };
        CampScreens.Display(camp);
        Assert.NotNull(shown);
        Assert.Equal([" ", "ALIA", " BLESSED", " POISONED", " ", "BORN", " <NO MAGICAL EFFECTS>", " "],
            shown!.Rows.Select(r => r.ToUpperInvariant()));
        Assert.Equal([1, 5], shown.Labels.Order());
    }
}
