using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's spell questions and handler texts in the Client: Fire Shield's two letter menus (tpov_00c2:4c42) on the
/// menu line, the handler message line (tpov_00ed:1788, <see cref="EffectEvent.HandlerLine"/>) outside a fight, and
/// Curse's texts read by key from a module.
/// </summary>
public class CotabSpellMenuTests
{
    [Theory]
    [InlineData(0, 0, 'H')]
    [InlineData(0, 1, 'C')]
    [InlineData(0, 2, '\0')] // Cancel: no letter, the second menu follows
    [InlineData(1, 0, 'Y')]
    [InlineData(1, 1, 'N')]
    public void Fire_shield_menus_answer_the_programs_letters(int question, int picked, char letter)
    {
        var asked = new List<(string Prompt, string Words, int Cancel)>();
        char got = CotabSpellMenus.FireShield(question, new CombatText(), (p, w, cancel) =>
        {
            asked.Add((p, string.Join(" ", w), cancel));
            return picked;
        });
        Assert.Equal(letter, got);
        var a = Assert.Single(asked);
        Assert.Equal(question == 0 ? ("SHIELD:", "HOT COLD", 2) : ("GIVE UP THE SPELL?", "YES NO", 1), a);
    }

    [Fact]
    public void A_curse_module_supplies_its_own_texts_by_key()
    {
        var t = new CombatText(new Dictionary<string, string> { [EffectTexts.CotabHotCold] = "Hot Cold" });
        Assert.Equal("HOT COLD", t.Effect(EffectTexts.CotabHotCold, amiga: false));
        Assert.Equal("FUMBLES THE SPELL", t.Effect(EffectTexts.CotabMiscasts, amiga: false)); // our words otherwise
        Assert.All(EffectTexts.CotabAll, k => Assert.NotEqual(k, new CombatText().Effect(k, amiga: false)));
    }

    [Fact]
    public void A_handler_line_shows_outside_a_fight()
    {
        // Dispel Evil 0x91 against a creature without +0x14B bit 0: "resists dispel evil" (row 10, pause)
        var window = new TextWindow();
        var log = new List<string>();
        string Row(int r) => new(Enumerable.Range(TextWindow.Left, TextWindow.Right - TextWindow.Left + 1)
            .Select(c => window.Cell(r, c).Char is var ch && ch == (char)0 ? ' ' : ch).ToArray());
        var shown = new OutsideEffectMessages(window, q => { log.Add(q.GetType().Name + " " + Row(19).Trim()); return null; },
            () => 2, new CombatText(), () => false);
        var fx = new EffectHandlers(_ => 0) { Cotab = true };
        var carrier = new EclCharacter(null, 0x1A6) { Name = "Ann" };
        var hit = new EclCharacter(null, 0x1A6) { Name = "Orc" };
        carrier.Effects.Add([0x91, 0, 0, 0, 0, 0, 0, 0, 0]);
        var f = new FightState();
        f.Record(carrier).Other = hit;
        bool handled = false;
        fx.Event += (c, e) => handled |= shown.Show(c, e, fx);
        fx.Trigger(2, carrier, f);
        Assert.True(handled);
        // the text from row 19 under the name, then the pause flag's pause
        Assert.Contains(nameof(DelayRequest) + " WITHSTANDS THE DISPEL", log);
    }
}
