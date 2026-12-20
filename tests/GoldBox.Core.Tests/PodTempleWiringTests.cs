using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// Lane W3 (s176): the temple's seams wired (docs/re/pod-explore.md section 6a). PoD tpov_004c:02fd Raise Dead runs the
/// routine PoD tpov_00bb:41d1 through DS:AC6A with DS:AD3B = the member; PoD tpov_004c:04b0 Remove Curse calls PoD
/// tpov_00bb:3336; the recalculation PoD tpov_00e2:186e is PodRecalc.Abilities.
/// </summary>
public class PodTempleWiringTests
{
    private static (PodGame G, PodStartFlowTests.FlowPlayer P) Game()
    {
        var p = new PodStartFlowTests.FlowPlayer();
        var g = new PodGame(GameModule.OpenContent(PodGameTests.Module()), p, 1);
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        g.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
        return (g, p);
    }

    [PodFact]
    public void Temple_raise_dead_revives_a_dead_member_with_one_hit_point_and_a_constitution_point_less()
    {
        var (g, p) = Game();
        Assert.NotNull(g.Kit);
        var who = g.Memory.Party!.Current!;
        who.Record[0x1ED] = 6; // dead
        who.Record[0x1EE] = 0;
        who.Record[0x1FC] = 0;
        byte con = who.Record[0x18];
        Assert.True(con > 0 && who.Record[0xAD] != 0);
        foreach (ushort a in new ushort[] { 0, 7, 0, 11, 3 }) // Heal; Raise Dead (row 7) and its word; the list again: Exit; Exit
            p.Answers.Enqueue(a);
        PodHostScreens.Temple(g, PodProgram.Open(PodData.Dir!));
        Assert.Equal(0, who.Record[0x1ED]);
        Assert.Equal(1, who.Record[0x1EE]);
        Assert.Equal(1, who.Record[0x1FC]);
        Assert.Equal(con - 1, who.Record[0x18]);
    }

    /// <summary>s211 lane E: tpov_004c:0000's question on a member who needs no cure: the member and DS:25F2 printed,
    /// then the yes / no line with DS:2577 as its prompt (No lit).</summary>
    [PodFact]
    public void Temple_cure_blindness_on_a_member_not_blind_asks_with_pods_lines()
    {
        var (g, p) = Game();
        var who = g.Memory.Party!.Current!;
        foreach (ushort a in new ushort[] { 0, 0, 0, 1, 11, 3 }) // Heal; Cure Blindness (row 0) and its word; No; Exit; Exit
            p.Answers.Enqueue(a);
        PodHostScreens.Temple(g, PodProgram.Open(PodData.Dir!));
        Assert.Contains("print " + who.Name + " is not blind.", p.Log);
        Assert.Contains("cast cure anyway? ", p.Prompts);
    }

    [PodFact]
    public void Temple_remove_curse_unreadies_the_cursed_item()
    {
        var (g, p) = Game();
        var who = g.Memory.Party!.Current!;
        Assert.NotEmpty(who.Items);
        var item = who.Items[0];
        item[0x36] = 1; // cursed
        item[0x34] = 1; // readied
        item[0x3E] = 0;
        foreach (ushort a in new ushort[] { 0, 8, 0, 11, 3 }) // Heal; Remove Curse (row 8) and its word; the list again: Exit; Exit
            p.Answers.Enqueue(a);
        PodHostScreens.Temple(g, PodProgram.Open(PodData.Dir!));
        Assert.Equal(0, item[0x34]);
    }

    [PodFact]
    public void View_cure_removes_the_paladins_own_disease_and_spends_a_cure()
    {
        var (g, p) = Game();
        var who = g.Memory.Party!.Current!;
        who.Record[0xAE] = 3; // a paladin
        who.Record[0x1ED] = 0;
        who.Record[PodPaladin.CuresLeft] = 1;
        who.Effects.RemoveAll(e => e[0] == PodPaladin.CuredThisWeek);
        EffectHandlers.AddEffect(who, 0x22, 0, 0, false); // a disease
        var entries = PodTownScreens.ViewEntries(who, g.Memory.GameMode);
        p.Answers.Enqueue((ushort)entries.ToList().IndexOf(PodTownScreens.ViewCure));
        p.Answers.Enqueue((ushort)(entries.Count - 2)); // Exit (Cure is gone with no cures left)
        PodHostScreens.View(g, PodProgram.Open(PodData.Dir!));
        Assert.DoesNotContain(who.Effects, e => e[0] == 0x22);
        Assert.Equal(0, who.Record[PodPaladin.CuresLeft]);
        Assert.Contains(who.Effects, e => e[0] == PodPaladin.CuredThisWeek);
        Assert.Contains(p.Log, l => l == "print " + who.Name + " is cured");
    }

    [PodFact]
    public void Items_trade_moves_the_item_to_the_member_picked()
    {
        var (g, p) = Game();
        var members = g.Memory.Party!.Members;
        Assert.True(members.Count >= 2);
        var giver = members[1];
        if (giver.Items.Count == 0)
            giver.Items.Add(members[0].Items[0].ToArray());
        var item = giver.Items[0];
        item[0x34] = 0;                                // not readied (the let-go test refuses a readied item)
        int before = giver.Items.Count, theirs = members[0].Items.Count;
        var m = g.Memory;
        var entries = PodTownScreens.ItemsEntries(giver, m.GameMode, m.PodGlobals[1], m.PodGlobals[0x13], false).ToList();
        p.Answers.Enqueue(0);                          // the first item
        p.Answers.Enqueue((ushort)entries.IndexOf(2)); // Trade (FlowPlayer picks member 0)
        p.Answers.Enqueue((ushort)(before - 1));       // Exit
        PodHostScreens.ItemsPage(g, giver, PodProgram.Open(PodData.Dir!));
        Assert.Equal(before - 1, giver.Items.Count);
        Assert.DoesNotContain(item, giver.Items);
        Assert.Equal(theirs + 1, members[0].Items.Count);
        Assert.Equal(item.Take(0x2A), members[0].Items[^1].Take(0x2A));
        Assert.Same(members[0], g.LastTraded);
    }

    [PodFact]
    public void View_trade_money_moves_the_amount_to_the_member_picked()
    {
        var (g, p) = Game();
        var members = g.Memory.Party!.Members;
        Assert.True(members.Count >= 2);
        var who = g.Memory.Party.Current!;
        var to = members.First(m => m != who);
        who.SetWord(PodMoney.Coins, 100);
        to.SetWord(PodMoney.Coins, 0);
        var entries = PodTownScreens.ViewEntries(who, g.Memory.GameMode).ToList();
        p.Answers.Enqueue((ushort)entries.IndexOf(PodTownScreens.ViewTrade));
        p.Picks.Enqueue(members.IndexOf(to));
        p.Answers.Enqueue(0);                          // the shell's coin list: the platinum row
        p.Answers.Enqueue(0);                          // SELECT
        p.Numbers.Enqueue(40);
        p.Answers.Enqueue(0);                          // the list again: a row, then its Exit word (Trade ends)
        p.Answers.Enqueue(1);
        p.Answers.Enqueue((ushort)(entries.Count - 1)); // View's Exit
        PodHostScreens.View(g, PodProgram.Open(PodData.Dir!));
        Assert.Equal(60, who.Word(PodMoney.Coins));
        Assert.Equal(40, to.Word(PodMoney.Coins));
        Assert.Same(to, g.LastTraded);
        Assert.Contains(p.Log, l => l == "amount HOW MUCH PLATINUM WILL YOU TRADE? (10)"); // the shell's question (merge step 8)
    }

    [PodFact]
    public void Shop_take_lists_the_pool_and_takes_the_amount()
    {
        var (g, p) = Game();
        var who = g.Memory.Party!.Current!;
        ushort before = who.Word(PodMoney.Coins);
        var pool = g.Vm.PodTreasureMoney;
        pool[0] = 50;
        pool[1] = 0;
        pool[2] = 10;
        p.Answers.Enqueue(0);                          // the shell's coin list: "PLATINUM 50" (kind order)
        p.Answers.Enqueue(0);                          // SELECT
        p.Numbers.Enqueue(20);
        p.Answers.Enqueue(0);                          // the list again: a row, then its Exit word
        p.Answers.Enqueue(1);
        PodHostScreens.ShopEntry(g, 2, PodProgram.Open(PodData.Dir!));
        Assert.Equal(30u, pool[0]);
        Assert.Equal(before + 20, who.Word(PodMoney.Coins));
        Assert.Contains(p.Log, l => l == "menu PLATINUM 50/JEWELRY 10/Exit");
        Assert.Contains(p.Log, l => l == "amount HOW MUCH PLATINUM WILL YOU TAKE? (10)");
    }

    [PodFact]
    public void Game_wires_the_ability_recalculation_for_the_spell_routines()
    {
        var (g, _) = Game();
        Assert.NotNull(g.Effects.PodRecalculate);
    }
}
