using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>Pools of Darkness's pictures in the shell's window against DOSBox-X's frames (the pictures and their colours;
/// the frame, texts and menus around them are the shell's), and the flows they come in.</summary>
[Collection("PodHostScreens")]
public class PodAfterCombatScreenTests
{
    /// <summary>Pixels of the box that differ from the fixture, colours compared through the view's DAC.</summary>
    private static int Diff(PodRig r, string fixture, int x0, int y0, int w, int h, Func<byte, bool>? skip = null)
    {
        var f = r.Frame();
        var bytes = File.ReadAllBytes(PodRig.Fixture("view", fixture)!);
        var (_, _, px) = IndexedPng.Decode(bytes);
        var rgb = IndexedPng.Palette(bytes)!;
        int diff = 0;
        for (int y = y0; y < y0 + h; y++)
            for (int x = x0; x < x0 + w; x++)
            {
                int k = px[y * 320 + x];
                if (skip?.Invoke(f[x, y]) == true)
                    continue;
                if (r.Module.View!.Screen.Palette.Colour(f[x, y]) != (rgb[3 * k], rgb[3 * k + 1], rgb[3 * k + 2]))
                    diff++;
            }
        return diff;
    }

    /// <summary>The colours a picture's cycling turns (<c>tpov_0111:0000</c>): their phase is the clock's.</summary>
    private static Func<byte, bool> Cycled(PodRig r, int id)
    {
        var ranges = PodViewImport.ColourCycles((GameModule)r.Module.Content, id);
        return c => ranges.Any(g => c >= g.First && c < g.First + g.Count);
    }

    /// <summary>The gate save (trace gate_newecl's keys: the turn west twice, the step onto the gate, Yes) to the overland,
    /// script 17: the outdoor picture BIGPIC1 0xF0 with the party's marker; then the camp's picture (PIC 0x80).</summary>
    [Fact]
    public void The_overland_and_camp_pictures_equal_dosbox()
    {
        if (PodRig.Fixture("view", "overland_vga.png") is null || PodRig.Fixture("view", "camp_vga.png") is null)
            return;
        using var r = PodRig.OnSave("gate", rate: 20);
        if (r is null)
            return;
        while (!r.AtCommands)
        {
            r.Step(GameAction.Confirm);
            r.Until(() => r.AtCommands || r.Runner.Pending is ChoiceRequest or KeyRequest, "the area loop");
        }
        r.Step(GameAction.TurnLeft);
        r.Step(GameAction.TurnLeft);
        r.Step(GameAction.Forward); // onto the gate: "Are you leaving Phlan?"
        r.NextLine(null, "the gate's question");
        r.Step(GameAction.Confirm); // Yes: NEWECL 17, the overland
        r.Until(() => r.Game.Memory.GameMode == 3 && r.AtCommands, "the overland");
        Assert.Equal(0, Diff(r, "overland_vga.png", 8, 8, 304, 120, Cycled(r, 0xF0)));
        Assert.True(((GoldBox.Data.Games.IGameSession)r.Game).OnOverland);
        r.Step(GameAction.Encamp);
        r.Until(() => r.Game.Memory.GameMode == 2 && r.Line is not null, "the camp menu");
        Assert.Equal(0, Diff(r, "camp_vga.png", 24, 24, 88, 88, Cycled(r, 0x80)));
    }

    [Fact]
    public void Sashas_treasure_runs_through_the_shells_treasure_menu()
    {
        if (PodRig.Fixture("view", "sasha_portrait.png") is null)
            return;
        using var r = PodRig.OnSave("sasha", rate: 20);
        if (r is null)
            return;
        r.Step(GameAction.Forward); // onto the gate: Sasha
        r.NextLine(null, "Sasha's question");
        Assert.Equal(0, Diff(r, "sasha_portrait.png", 24, 24, 88, 88)); // ECL PICTURE: her portrait in its own colours
        r.Step(GameAction.Confirm); // Yes
        for (int keys = 0; r.Player.PageDraws.Count == 0; keys++)
        {
            Assert.True(keys < 12, "the summary did not come");
            r.Until(() => r.Player.PageDraws.Count > 0 || r.Runner.Pending is KeyRequest or ChoiceRequest, "the story's key waits");
            if (r.Player.PageDraws.Count == 0)
                r.Step(GameAction.Confirm);
        }
        r.Until(() => r.Runner.Pending is KeyRequest or ChoiceRequest, "the summary's key");
        r.Step(GameAction.Confirm);
        r.Until(() => r.Player.ModulePicture is not null && r.Line is { Items.Count: > 2 }, "the treasure menu");
        Assert.Equal(0, Diff(r, "sasha_loot.png", 24, 24, 88, 88)); // PIC 0x81 in its own colours
        Assert.Contains(r.Line!.Items, w => w.Equals("TAKE", StringComparison.OrdinalIgnoreCase));
        r.Step(key: Microsoft.Xna.Framework.Input.Keys.T);
        r.Until(() => r.Runner.Pending is ListRequest, "the take list");
        r.Step(GameAction.Cancel);
        var loot = r.NextLine(null, "the treasure menu again");
        r.Step(GameAction.Cancel); // Exit: treasure left
        Assert.Equal(2, r.NextLine(loot, "the treasure-left question").Items.Count);
    }

    /// <summary>The bowyer's Buy list: the shell's list page of the stock, the eleven rows of set 3.</summary>
    [Fact]
    public void The_shop_buy_list_is_the_shells_list_of_the_stock()
    {
        using var r = PodRig.OnSave("shop");
        if (r is null)
            return;
        r.Step(GameAction.Forward); // onto the bowyer's door
        var question = r.NextLine(null, "the bowyer's question");
        r.Step(GameAction.Confirm); // Yes
        r.NextLine(question, "the shop menu");
        r.Step(GameAction.Confirm); // Buy
        r.Until(() => r.Runner.Pending is ListRequest, "the Buy list");
        Assert.Equal(11, ((ListRequest)r.Runner.Pending!).Rows.Count);
    }
}
