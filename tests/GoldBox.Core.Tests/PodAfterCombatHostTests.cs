using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's step after combat on the host (<see cref="PodHostScreens.AfterCombat"/>, docs/re/pod-after-combat.md section 7):
/// the program's own texts against the oracle's fixture (<c>pod_after_combat_oracle.py</c> reads them from the files),
/// and the loot menu's entries (the shell's Treasure, backlog step 18b merge step 7) driven through the player: the member keys, View, Detect (PoD tpov_00bb:121c), Take with
/// the items named by PoD tpov_00ec:0484, and Exit with treasure left (No leaves).
/// </summary>
[Collection("PodHostScreens")] // the static hooks (PodHostScreens.Chooser / ShowLoot / ItemName)
public class PodAfterCombatHostTests
{
    private static JsonElement? Texts()
    {
        if (PodFightHostingTests.Fixture(Path.Combine("pod", "program-v1.10", "after_combat.json.gz")) is not { } p)
            return null;
        using var z = new GZipStream(File.OpenRead(p), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(z);
        return doc.RootElement.TryGetProperty("texts", out var t) ? t.Clone() : null;
    }

    [PodFact]
    public void Texts_are_the_programs()
    {
        if (Texts() is not { } t)
            return;
        var x = Assert.IsType<PodHostScreens.AfterCombatTexts>(PodHostScreens.AfterCombatTextsOf(PodProgram.Open(PodData.Dir!)));
        Assert.Equal(t.GetProperty("lootWords").GetString(), x.LootWords);
        Assert.Equal(t.GetProperty("treasureLeft").GetString(), x.TreasureLeft);
        Assert.Equal(t.GetProperty("claimIt").GetString(), x.ClaimIt);
        Assert.Equal(t.GetProperty("takePrompt").GetString(), x.TakePrompt);
        Assert.Equal(t.GetProperty("takeWords").GetString(), x.TakeWords);
        Assert.Equal(t.GetProperty("listHeading").GetString(), x.ListHeading);
        Assert.Equal(t.GetProperty("listWord").GetString(), x.ListWord);
        Assert.Equal(t.GetProperty("defeat").GetString(), x.Defeat);
        Assert.Equal(t.GetProperty("pressKey").GetString(), x.PressKey);
        Assert.Equal(6, x.LootWords.Split(' ').Length);
        Assert.Equal(3, x.TakeWords.Split(' ').Length);
    }

    /// <summary>A player answering the key menus and the menus from queues (an empty key queue answers Escape).</summary>
    private sealed class ScriptPlayer : IPodPlayer
    {
        public Queue<(int Answer, bool Extended)> Keys { get; } = new();
        public Queue<ushort> Answers { get; } = new();
        public List<string> Log { get; } = [];
        public void Print(string text, bool clearFirst) => Log.Add("print " + text);
        public void PrintReturn() { }
        public void ClearText() => Log.Add("clear");
        public void Pause(int milliseconds) { }
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            Log.Add("menu " + string.Join("/", items));
            return Answers.Count > 0 ? Answers.Dequeue() : (ushort)(items.Count - 1);
        }
        public (int Answer, bool Extended) KeyMenu(string? prompt, IReadOnlyList<string> words)
        {
            Log.Add("keymenu " + string.Join("/", words));
            if (words.Count == 1)
                return (0, false); // the one-word key waits (the summary's DS:0E12, WAITKEY's DS:0E34): any key
            return Keys.Count > 0 ? Keys.Dequeue() : (0x1B, true);
        }
        public int InputNumber() => 0;
        public string InputString() => " ";
        public void WaitKey() => Log.Add("key");
        public int? PickMember(string prompt) => 0;
        public void Refused(string what) => Log.Add("refused " + what);
    }

    [PodFact]
    public void Loot_menu_moves_the_member_views_detects_takes_and_leaves_on_no()
    {
        if (PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return;
        var player = new ScriptPlayer();
        var g = PodFightHostingTests.FromSave("dragons", player);
        var program = PodProgram.Open(PodData.Dir!)!;
        var (name, named, texts) = (PodHostScreens.ItemName, PodHostScreens.ItemNameDetect, PodHostScreens.AfterCombatProgramTexts);
        PodHostScreens.AttachItems(new PodHooks(), program);
        var party = g.Memory.Party!;
        party.CurrentIndex = 0;
        var caster = party.Members[1];
        foreach (var m in party.Members)
            for (int k = 0; k <= 0x8C; k++)
                if (m[0x1E + k] is 5 or 0x0B or 0x4D)
                    m[0x1E + k] = 0;
        caster[0x1E] = 5; // Detect Magic memorised (the record's spell bytes +0x1E..)
        caster[0x1EE] = 1;
        var item = (byte[])party.Members.First(m => m.Items.Count > 0).Items[0].Clone();
        item[0x32] = 2; // +2: named with "* " once the party holds effect 5
        item[0x36] = 0;
        g.Vm.PodTreasureItems.Clear();
        g.Vm.PodTreasureItems.Add(item);
        Array.Clear(g.Vm.PodTreasureMoney);
        g.Vm.PodTreasureMoney[0] = 40;
        byte? viewMode = null;
        g.Hooks.View = x => viewMode = x.Memory.GameMode;
        PodHostScreens.ShowLoot = true;
        try
        {
            // loot menu (View Take Pool Share Detect Exit offered: Detect only with the caster current)
            player.Keys.Enqueue((0x50, true)); // Down: member 1 current
            player.Keys.Enqueue((0, false)); // View
            player.Keys.Enqueue((4, false)); // Detect (the 5th word offered)
            player.Keys.Enqueue((1, false)); // Take: money and items → the shell's Items / Money / Exit menu
            player.Keys.Enqueue((0, false)); //   Items
            player.Answers.Enqueue(0); //       the shell's list page: the item,
            player.Answers.Enqueue(0); //       its word Take (then the pool's items are gone, take ends)
            player.Keys.Enqueue((4, false)); // Exit (money left: View Take Pool Share Exit)
            player.Answers.Enqueue(0); // treasure left: Yes = go back
            player.Keys.Enqueue((0x1B, true)); // Escape = Exit
            player.Answers.Enqueue(1); // No = leave
            var state = PodHostScreens.AfterCombat(g, null);
            Assert.Equal(0, state.PartyGone);
            // DS:B01E..B023 are the ECL compare flags: = set, != clear after a fight not fled (s188 lane C: the script's IFEQ
            // after COMBAT read stale flags before; block 75's final fights looped)
            Assert.True(g.Vm.Flags[0]);
            Assert.False(g.Vm.Flags[1]);
        }
        finally
        {
            PodHostScreens.ShowLoot = null;
            (PodHostScreens.ItemName, PodHostScreens.ItemNameDetect, PodHostScreens.AfterCombatProgramTexts) = (name, named, texts);
        }
        Assert.Equal(1, party.CurrentIndex);
        Assert.Equal((byte)6, viewMode); // View runs with DS:880C = 6, as the step set it
        Assert.Equal(0x85, caster[0x1E]); // the spell spent, kept with bit 7 (tpov_00ec:186d)
        Assert.NotNull(EffectHandlers.FindEffect(caster, 5)); // Detect Magic's effect on the caster
        Assert.Contains(caster.Items, it => it[0] > 2 && it[1] == (byte)'*'); // taken, named with "* "
        Assert.Empty(g.Vm.PodTreasureItems);
        Assert.Equal(0u, g.Vm.PodTreasureMoney[0]); // left behind on No: lost (tpov_00ec:3e0e at tpov_004f:162f)
        Assert.False(g.Vm.PodMonstersPresent);
        Assert.Equal(8, g.Vm.PodIconSlot);
        var menus = player.Log.Where(l => l.StartsWith("keymenu ", StringComparison.Ordinal)).Where(l => l.Contains('/')).ToList(); // not the one-word key waits
        Assert.Equal(5, menus[0].Split('/').Length); // member 0 knows no detect spell: no Detect
        Assert.Equal(6, menus[1].Split('/').Length); // the caster current: Detect offered
        Assert.Contains(player.Log, l => l.StartsWith("menu ", StringComparison.Ordinal) && l.Contains('*'));
    }

    /// <summary>COMBAT after TREASURE (no fight, DS:C58A = 0): PoD <c>tpov_0040:11fd</c> runs the step after combat
    /// <c>tpov_004f:145f</c> whole (s184; before, a Money / Items / Exit stand-in). Sasha's TREASURE (three scrolls, no
    /// money; trace_treasure_take): the summary, the loot menu View / Take / Pool / Exit, Take lists the scrolls and Binky
    /// takes the first, Exit leaves on No. Binky's experience after the step equals DOSBox-X's slot B save (+100, the
    /// award <c>:051d</c>).</summary>
    [PodFact]
    public void Sasha_treasure_runs_the_step_after_combat()
    {
        if (PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "sasha", "SAVGAMA.PTY")) is null)
            return;
        var player = new ScriptPlayer();
        var g = PodFightHostingTests.FromSave("sasha", player);
        PodHostScreens.AttachTown(g.Hooks, PodProgram.Open(PodData.Dir!)!, null);
        var binky = g.Memory.Party!.Members[0];
        int items = binky.Items.Count;
        uint? exp = null;
        int? left = null;
        g.Hooks.Treasure = x =>
        {
            PodHostScreens.AfterCombat(x, null);
            exp = BitConverter.ToUInt32(binky.Record, 0x172);
            left = x.Vm.PodTreasureItems.Count;
        };
        PodHostScreens.ShowLoot = true;
        try
        {
            player.Keys.Enqueue((0, false)); // Yes to Sasha (YESNO: tpov_0108:2254's key menu, s186)
            player.Keys.Enqueue((1, false)); // Take (no money: the item list)
            player.Answers.Enqueue(0); //   the shell's list page: the first scroll,
            player.Answers.Enqueue(0); //   its word Take
            player.Answers.Enqueue(2); //   Exit (two left)
            player.Keys.Enqueue((0x1B, true)); // Escape = Exit
            player.Answers.Enqueue(1); // treasure left: No = leave
            g.Begin();
            g.Loop.Execute(GoldBox.Core.Explore.PodCommand.Forward);
        }
        finally
        {
            PodHostScreens.ShowLoot = null;
        }
        Assert.DoesNotContain("refused TREASURE", player.Log);
        Assert.Contains("keymenu View/Take/Pool/Exit", player.Log);
        Assert.DoesNotContain(player.Log, l => l.Contains("Items/Money/Exit", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(items + 1, binky.Items.Count);
        Assert.Equal(0, left); // the pool's items freed after the loot menu (tpov_004f:145f step 6)
        string? after = PodTraceReplayTests.Fixtures is { } fx ? Path.Combine(fx, "trace_treasure_take", "after", "CHRDATB1.SAV") : null;
        if (after is not null && File.Exists(after))
            Assert.Equal(BitConverter.ToUInt32(File.ReadAllBytes(after), 0x172), exp);
    }
}
