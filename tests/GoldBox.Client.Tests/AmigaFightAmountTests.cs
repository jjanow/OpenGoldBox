using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Client.Tests.Support;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using GoldBox.Data.Module.Por;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// FS-UAE s69: the fight's View → Drop asks for the amount in the Amiga's input requester (hunk 25 +0xEC6: a box at line
/// 184, 20 high, 8n + 4 wide, its pen-15 border over row 23's braid), as the camp's Drop does; the Client drew DOS's
/// row-24 question under the Amiga pages, and its coin pick left out the View page's portrait and hit points. Needs GOLDBOX_POR_DIR and GOLDBOX_POR_AMIGA_DIR; returns without them.
/// </summary>
[Collection(AmigaViewStatic.Name)]
public class AmigaFightAmountTests
{
    private static string? Env(string name) =>
        Environment.GetEnvironmentVariable(name) is { } d && Directory.Exists(d) ? d : null;

    [Fact]
    public void The_fights_drop_amount_is_the_amiga_requester_under_the_Amiga_pages()
    {
        if (TestRig.PorDir() is not { } dos || Env("GOLDBOX_POR_AMIGA_DIR") is not { } amiga)
            return;
        var module = PorModule.Open(PorModuleCache.Ensure(dos,
            Path.Combine(Path.GetTempPath(), "goldbox-tests", "client-amiga-cache"), amiga));
        var gadget = AmigaGadget.Load(module, PorArtChoice.Amiga, new ScreenPalette().Base);
        Assert.NotNull(gadget);
        var r = CombatScreenGameTests.ToFight();
        var me = r.Player.FightView.Current!;
        if (!FightItemScreens.ViewEntries(me, FightItemScreens.InFight).Contains(ViewEntry.Drop)
            || CombatSheet.MoneyKinds(me).Count == 0)
        {
            r.Runner.Dispose();
            return;
        }
        bool was = AmigaView.On;
        var wasGadget = Chrome.AmigaGadget;
        try
        {
            AmigaView.On = true;
            Chrome.AmigaGadget = gadget;
            CombatScreenGameTests.Key(r, Keys.V);
            var view = r.Player.FightView.Page!;
            Assert.NotNull(view.Portrait);                       // the rig's save has the portraits on
            CombatScreenGameTests.Key(r, Keys.D);
            // The coin pick keeps the View page's Amiga additions (FS-UAE s69: the portrait and the hit points' pen).
            var coins = r.Player.FightView.Page!;
            Assert.Equal(view.Portrait, coins.Portrait);
            Assert.Equal(view.AmigaTexts.Where(a => a.Col < 12 || a.Row < 7 || a.Row > 14), coins.AmigaTexts);
            Assert.NotEmpty(coins.AmigaTexts);
            CombatScreenGameTests.Press(r, GameAction.Confirm);
            var t = Assert.IsType<TextRequest>(r.Runner.Pending);
            var f = new IndexedFrame(320, 200);
            r.Screen.Draw(f, r.Input);
            int n = AmigaView.Case(t.Prompt).Length, x = (320 - 8 * n) / 2, w = 8 * n + 4;
            // The requester's top border: one pen across the box; inside it blank (the prompt starts a pixel lower).
            Assert.All(Enumerable.Range(x, w), xx => Assert.Equal(f[x, 184], f[xx, 184]));
            Assert.Equal(0, f[x + 1, 185]);
            // Row 24 left of the box is blank: no DOS question from column 0.
            Assert.All(Enumerable.Range(0, Math.Max(0, x)), xx => Assert.Equal(0, f[xx, 196]));
        }
        finally
        {
            AmigaView.On = was;
            Chrome.AmigaGadget = wasGadget;
            r.Runner.Dispose();
        }
    }
}
