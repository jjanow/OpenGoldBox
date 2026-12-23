using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>Pool of Radiance's commissions read from the scripts' cells (POR-Q3).</summary>
public sealed class PorQuestsTests
{
    private static Func<int, int> Cells(params (int Cell, int Value)[] set) =>
        at => set.Where(s => s.Cell == at).Select(s => s.Value).FirstOrDefault();

    private static IReadOnlyList<Quest> List(string[] told, params (int, int)[] cells) => PorQuests.List(Cells(cells), told.Contains);

    private static byte[] Block(int script)
    {
        var dir = PorData.Open();
        return Enumerable.Range(1, 8).Select(d => dir.LoadBlock(d, script)).First(b => b is not null)!;
    }

    /// <summary>The clerk's own words for each offer name that commission and no other.</summary>
    [PorTheory]
    [InlineData(0xA8B6, "slums")]
    [InlineData(0xA8F7, "sokal")]
    [InlineData(0xA927, "books")]
    [InlineData(0xAB26, "kovel")]
    [InlineData(0xAB89, "nomads")]
    [InlineData(0xABCB, "kobolds")]
    [InlineData(0xAC2C, "river")]
    [InlineData(0xAC63, "lizardmen")]
    [InlineData(0xAA52, null)] // Cadorna's has a cell of its own
    [InlineData(0xAF4B, null)]
    public void The_clerks_offers_are_heard(int at, string? id)
    {
        var rig = new PatchRig(EclProfiles.Default, "por", PorQuests.CouncilScript, Block(PorQuests.CouncilScript), repaired: false);
        rig.RunAt(at, 1);
        Assert.Equal(id is null ? [] : [id], rig.Host.Calls.SelectMany(PorQuests.Heard).Distinct());
    }

    [Fact]
    public void Nothing_is_listed_before_it_was_told()
    {
        Assert.Empty(List([]));
        Assert.Empty(PorQuests.Blocks(Cells()));
        // Done before the clerk asked for it: still not told.
        Assert.Empty(List([], (0x4AB2, 254), (0x4AA9, 254), (0x4ABB, 12)));
        Assert.Equal("slums", Assert.Single(List(["slums"])).Id);
    }

    [Fact]
    public void A_commission_goes_from_open_to_done_to_paid()
    {
        var open = Assert.Single(List(["slums"], (0x4ABB, 12)));
        Assert.Equal((QuestState.Open, "12 OF 25"), (open.State, open.Count!.ToString()));
        var done = Assert.Single(List(["slums"], (0x4ABB, 254)));
        Assert.Equal((QuestState.Report, null), (done.State, done.Count));
        Assert.Contains("CLERK", done.Next);
        Assert.Equal(QuestState.Settled, Assert.Single(List([], (0x4ABB, 255))).State);
    }

    [Fact]
    public void Commissions_with_a_cell_of_their_own_need_no_memory()
    {
        Assert.Contains("CADORNA WANTS", Assert.Single(List([], (0x4A97, 254))).Next);
        Assert.Contains("TEXTILE HOUSE", Assert.Single(List([], (0x4A97, 255))).Next);
        Assert.Equal(QuestState.Report, Assert.Single(List([], (0x4A97, 255), (0x4AB8, 254))).State);
        Assert.Equal(QuestState.Settled, Assert.Single(List([], (0x4A97, 255), (0x4ABE, 254))).State);
        Assert.Contains("URSLINGEN", Assert.Single(List([], (0x4A99, 254))).Next);
        Assert.Equal("outpost", Assert.Single(List([], (0x4A98, 255), (0x4AB4, 1))).Id);
        // The pyramid's stray mark in an older save is no commission.
        Assert.Empty(List([], (0x4A9A, 255)));
        Assert.Equal(["gate", "castle"], List([], (0x4AB9, 255), (0x4A9A, 254)).Select(q => q.Id));
    }

    [Fact]
    public void Blocks_are_listed_once_begun()
    {
        (int, int)[] cells = [(0x4ABB, 255), (0x4A22, 3), (0x4A34, 64), (0x4AE4, 9), (0x4A75, 255), (0x4A45, 30), (0x4AA8, 254)];
        Assert.Equal(["THE SLUMS ", "KUTO'S WELL 3 OF 10", "THE TEXTILE HOUSE 10 OF 10", "KOVEL MANSION 21 OF 21", "THE WEALTHY AREA "],
            PorQuests.Blocks(Cells(cells)).Select(b => $"{b.Title} {b.Count}"));
    }
}
