using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's shop sale, temple heal and treasure take against DOSBox-X saves (docs/re/pod-town.md section 11; the traces and
/// slot-B saves in tests/fixtures-private/pod/dosbox-v1.10, keys in its README): the engine runs the same action on the
/// trace's starting record and its result equals the record and items the game saved, byte for byte but for memory
/// pointers.
/// </summary>
public class PodTownDosboxTests
{
    private static readonly int[] Pointers = [0x143, 0x1A7, 0x1AB, 0x1AF, 0x1B3, 0x1CF, 0x1D7, 0x1E3];

    private static bool IsPointer(int i) => Pointers.Any(p => i >= p && i < p + 4) || (i >= 0x1AB && i < 0x1DF);

    private static EclCharacter Start(string dir, int member = 0)
    {
        var dump = PodTraceDump.Read(Path.Combine(PodTraceReplayTests.Fixtures!, dir, "trace.txt"));
        var c = new EclCharacter(dump.Records[member].ToArray(), 0x1FE, CreatureLayout.Pod);
        c.Items.AddRange(dump.Items[member].Select(x => x.ToArray()));
        return c;
    }

    private static void AssertSaved(string dir, EclCharacter c, int slot = 1)
    {
        var root = Path.Combine(PodTraceReplayTests.Fixtures!, dir, "after");
        var rec = File.ReadAllBytes(Path.Combine(root, $"CHRDATB{slot}.SAV"));
        var thg = File.ReadAllBytes(Path.Combine(root, $"CHRDATB{slot}.THG"));
        for (int i = 0; i < rec.Length; i++)
            if (!IsPointer(i))
                Assert.True(rec[i] == c.Record[i], $"record byte 0x{i:X3}: DOSBox {rec[i]}, engine {c.Record[i]}");
        Assert.Equal(thg.Length / PodShop.ItemSize, c.Items.Count);
        for (int k = 0; k < c.Items.Count; k++)
            for (int i = 0; i < PodShop.ItemSize; i++)
                if (i < 0x2A || i >= 0x2E)
                    Assert.True(thg[k * PodShop.ItemSize + i] == c.Items[k][i], $"item {k} byte 0x{i:X2}");
    }

    /// <summary>PoD <c>tpov_00aa:21e2</c> (trace_shop_sell): Binky (200 platinum) sells the Composite Long Bow +2 (offered
    /// 900) on the bowyer's Items page; the page's recount <c>tpov_00ec:0ebf</c> follows. Saved: platinum 1100, four items.</summary>
    [PodTraceTheory]
    [InlineData("trace_shop_sell")]
    public void Pod_sale_equals_DOSBox_byte_for_byte(string dir)
    {
        var c = Start(dir);
        var bow = c.Items[1];
        Assert.Equal(900, PodItems.SellPrice(bow));
        var pool = new uint[3];
        Assert.Equal(PodItems.LetGo.Free, PodItems.CanLetGo(bow, isScroll: false));
        PodItems.Sell(c, pool, bow, PodShop.Allowance(c));
        PodShop.Recount(c);
        Assert.Equal(1100, c.Word(PodShop.Platinum));
        Assert.Equal(0u, pool[0]);
        AssertSaved(dir, c);
    }

    /// <summary>PoD <c>tpov_004c:0199</c>(1) with the heal <c>tpov_00e2:212c</c> (trace_temple_cure): Binky at 59 of 89 HP
    /// (the test save temple_wounded) takes Cure Light Wounds in the temple's heal list. The 1d8 is the program's; the
    /// test reads it from the save (1..8) and everything else must be equal.</summary>
    [PodTraceTheory]
    [InlineData("trace_temple_cure")]
    public void Pod_temple_cure_equals_DOSBox_byte_for_byte(string dir)
    {
        var c = Start(dir);
        Assert.Equal(59, c[0x1FC]);
        var saved = File.ReadAllBytes(Path.Combine(PodTraceReplayTests.Fixtures!, dir, "after", "CHRDATB1.SAV"));
        int roll = saved[0x1FC] - c[0x1FC];
        Assert.InRange(roll, 1, 8);
        var t = new PodTemple
        {
            Dice = (sides, n) => { Assert.Equal((8, 1), (sides, n)); return roll; },
            HealHp = (m, amount) => PodTemple.HealRoutine(m, 0, amount, 6),
        };
        t.Run(PodTemple.Cure.CureLight, c);
        AssertSaved(dir, c);
    }

    /// <summary>PoD <c>tpov_004f:0e4b</c> with the copy step <c>tpov_0052:035e</c> (trace_treasure_take): after Sasha's
    /// TREASURE (three items, no money) Binky takes the first scroll on the treasure screen; the party then camps in the
    /// next area and saves to slot B. The item is the saved copy (its name field is display text).</summary>
    [PodTraceTheory]
    [InlineData("trace_treasure_take")]
    public void Pod_treasure_take_equals_DOSBox_byte_for_byte(string dir)
    {
        var c = Start(dir);
        var thg = File.ReadAllBytes(Path.Combine(PodTraceReplayTests.Fixtures!, dir, "after", "CHRDATB1.THG"));
        var scroll = thg.AsSpan(thg.Length - PodShop.ItemSize).ToArray();
        var treasure = new List<byte[]> { scroll, (byte[])scroll.Clone(), (byte[])scroll.Clone() };
        Assert.True(PodTreasureMaker.TakeItem(c, treasure, scroll));
        Assert.Equal(2, treasure.Count);
        // The award of the step after combat that COMBAT runs after TREASURE (tpov_004f:145f, s184; this test calls only
        // the take): +100 on the dword 0x172.
        uint exp = BitConverter.ToUInt32(c.Record, 0x172) + 100;
        BitConverter.GetBytes(exp).CopyTo(c.Record, 0x172);
        AssertSaved(dir, c);
    }
}
