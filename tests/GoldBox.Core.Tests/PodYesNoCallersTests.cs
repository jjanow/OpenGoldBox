using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// s186 lane C: every PoD yes / no on the program's question <c>tpov_0108:2254</c>(text, lit) (all 31 call sites found
/// by a byte search of the image: DS:AAE5 := lit + 1, Escape asks again), with each caller's lit word: DS:5362 (0, Yes)
/// or DS:5363 (1, No).
/// </summary>
[Collection("PodHostScreens")] // PodHostScreens.AttachItems sets the static program hooks
public class PodYesNoCallersTests
{
    private static (PodGame G, PodStartMenuWiringTests.KeyPlayer P) Game()
    {
        var p = new PodStartMenuWiringTests.KeyPlayer();
        var g = new PodGame(GameModule.OpenContent(PodGameTests.Module()), p, 1);
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        g.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
        PodHostScreens.AttachItems(g.Hooks, PodProgram.Open(PodData.Dir!));
        return (g, p);
    }

    /// <summary>YESNO (PoD tpov_0040:1698): tpov_0108:2254(DS:278C, DS:5362): Yes lit, Escape asks again.</summary>
    [PodFact]
    public void Ecl_yes_no_has_yes_lit_and_escape_asks_again()
    {
        var (g, p) = Game();
        p.KeyAnswers.Enqueue((0x1B, true));
        p.KeyAnswers.Enqueue((1, false));
        Assert.False(new PodGameHost(g).YesNo());
        Assert.Equal([1, 1], p.Lits);
    }

    /// <summary>The camp's Save (PoD tpov_006b:2987): the save, then "Quit to DOS " with No lit; No stays in the camp,
    /// Yes ends the game and the menu.</summary>
    [PodFact]
    public void Camp_save_asks_quit_with_no_lit()
    {
        var (g, p) = Game();
        p.KeyAnswers.Enqueue((PodCampMenu.Save, false));
        p.KeyAnswers.Enqueue((0x1B, true)); // the question again
        p.KeyAnswers.Enqueue((1, false));   // No
        p.KeyAnswers.Enqueue((PodCampMenu.Save, false));
        p.KeyAnswers.Enqueue((0, false));   // Yes
        int saves = 0;
        Assert.False(PodHostScreens.Camp(g, _ => saves++));
        Assert.Equal(2, saves);
        Assert.Equal([2, 2, 2], p.Lits);
        Assert.True(g.Vm.GameEnded);
        Assert.Empty(p.KeyAnswers);
    }

    /// <summary>A combat-only spell cast in camp (PoD tpov_00bb:129b): "Lose it? " on tpov_0108:2254 with Yes lit.</summary>
    [PodFact]
    public void Camp_cast_lose_it_has_yes_lit()
    {
        var (g, p) = Game();
        p.KeyAnswers.Enqueue((0x1B, true));
        p.KeyAnswers.Enqueue((0, false));
        Assert.True(PodHostScreens.CampHooks(g).CombatOnly!(0x0B, false));
        Assert.Equal([1, 1], p.Lits);
    }
}

/// <summary>s186 lane C: PoD's save and load menus (tpov_006e:2989 / :203e, <see cref="PodSaveMenus"/>).</summary>
[Collection("PodHostScreens")]
public class PodSaveMenusTests
{
    private static (PodGame G, PodStartMenuWiringTests.KeyPlayer P) Game()
    {
        var p = new PodStartMenuWiringTests.KeyPlayer();
        var g = new PodGame(GameModule.OpenContent(PodGameTests.Module()), p, 1);
        return (g, p);
    }

    [PodFact]
    public void Save_offers_a_to_j_and_escape_ends_it()
    {
        var (g, p) = Game();
        p.KeyAnswers.Enqueue((0x48, true)); // another extended key: asked again
        p.KeyAnswers.Enqueue((3, false));
        Assert.Equal('D', PodSaveMenus.SaveSlot(g));
        Assert.Contains("keymenu A/B/C/D/E/F/G/H/I/J", p.Log);
        p.KeyAnswers.Enqueue((0x1B, true));
        Assert.Null(PodSaveMenus.SaveSlot(g));
    }

    [PodFact]
    public void Load_lists_only_the_slots_with_a_save()
    {
        var (g, p) = Game();
        p.KeyAnswers.Enqueue((0, false)); // Pools
        p.KeyAnswers.Enqueue((1, false)); // the second slot shown: C
        Assert.Equal((PodSaveMenus.Pools, 'C'), PodSaveMenus.LoadSlot(g, (s, c) => s == PodSaveMenus.Pools && c is 'A' or 'C'));
        Assert.Contains("keymenu A/C", p.Log);
    }

    [PodFact]
    public void Load_ends_on_exit_escape_or_no_save()
    {
        var (g, p) = Game();
        p.KeyAnswers.Enqueue((2, false)); // Exit
        Assert.Null(PodSaveMenus.LoadSlot(g, (_, _) => true));
        p.KeyAnswers.Enqueue((1, false)); // Secret: no saves there
        Assert.Null(PodSaveMenus.LoadSlot(g, (s, _) => s == PodSaveMenus.Pools));
        p.KeyAnswers.Enqueue((0, false));
        p.KeyAnswers.Enqueue((0x1B, true)); // Escape at the slots
        Assert.Null(PodSaveMenus.LoadSlot(g, (_, _) => true));
        Assert.Empty(p.KeyAnswers);
    }
}
