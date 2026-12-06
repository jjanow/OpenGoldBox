using GoldBox.Core.Ecl;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Core.Tests;

/// <summary>Curse's monster loader tpov_00a1:329c (<see cref="CotabNpcLoader"/>) against the shipped MON files.</summary>
public class CotabNpcLoaderTests
{
    private static byte[]? Read(string name) =>
        File.Exists(Path.Combine(CotabData.Dir!, name)) ? File.ReadAllBytes(Path.Combine(CotabData.Dir!, name)) : null;

    private static readonly int[] Pointers = [0x14D, 0x14E, 0x14F, 0x150, 0xF2, 0xF3, 0xF4, 0xF5, 0x189, 0x18A, 0x18B, 0x18C, 0x18D, 0x18E, 0x18F, 0x190];

    /// <summary>
    /// The item power <c>tpov_0064:26d3</c> (kind byte 0x80: <c>tpov_00af:1b04</c> sets DS:759C, so <c>tpov_00e3:00c7</c>
    /// goes to DS:720C) adds the item's effect +0x3D and, outside a fight, calls that id's handler. No shipped item's
    /// effect is one of the monster specials, so none runs outside a fight (docs/re/cotab-spells.md "The specials outside
    /// a fight"; the scan of s125: 390 records, eight of kind byte 0x80).
    /// </summary>
    [CotabFact]
    public void No_shipped_item_power_is_a_monster_special()
    {
        byte[] specials = [0x53, 0x56, 0x57, 0x58, 0x5A, 0x7E, 0x80, 0x83, 0x84];
        var powers = new List<(string File, int Block, byte Effect)>();
        int records = 0;
        for (int disk = 1; disk <= 6; disk++)
            foreach (string name in new[] { $"ITEM{disk}.DAX", $"MON{disk}ITM.DAX" })
            {
                if (Read(name) is not { } bytes)
                    continue;
                var dax = new DaxFile(bytes);
                foreach (var e in dax.Entries)
                {
                    var raw = dax.Decode(e);
                    Assert.Equal(0, raw.Length % 63);
                    for (int at = 0; at < raw.Length; at += 63, records++)
                        if (raw[at + 0x3E] == 0x80)
                            powers.Add((name, e.Id, raw[at + 0x3D]));
                }
            }
        Assert.Equal(390, records);
        Assert.Equal(8, powers.Count);
        Assert.Contains(("MON3ITM.DAX", 24, (byte)0x59), powers); // MOGION's
        Assert.DoesNotContain(powers, p => specials.Contains(p.Effect));
    }

    [CotabFact]
    public void Every_monster_of_every_disk_loads_as_the_raw_blocks()
    {
        int checkedCount = 0, withItems = 0, withEffects = 0;
        for (int disk = 1; disk <= 6; disk++)
        {
            var cha = DaxFile.Open(Path.Combine(CotabData.Dir!, $"MON{disk}CHA.DAX"));
            var itm = Read($"MON{disk}ITM.DAX") is { } i ? new DaxFile(i) : null;
            var spc = Read($"MON{disk}SPC.DAX") is { } s ? new DaxFile(s) : null;
            foreach (var e in cha.Entries)
            {
                var raw = cha.Decode(e);
                var c = CotabNpcLoader.Load(Read, disk, e.Id);
                Assert.NotNull(c);
                Assert.Equal(CotabNpcLoader.RecordSize, c.Record.Length);
                for (int k = 0; k < CotabNpcLoader.RecordSize; k++)
                    Assert.Equal(Pointers.Contains(k) || k >= raw.Length ? (byte)0 : raw[k], c.Record[k]);
                var items = itm?.Block(e.Id) ?? [];
                Assert.Equal((items.Length + 62) / 63, c.Items.Count);
                for (int n = 0; n < c.Items.Count; n++)
                    for (int k = 0; k < 63 && n * 63 + k < items.Length; k++)
                        Assert.Equal(k is >= 0x2A and < 0x2E ? (byte)0 : items[n * 63 + k], c.Items[n][k]);
                var fx = spc?.Block(e.Id) ?? [];
                Assert.Equal((fx.Length + 8) / 9, c.Effects.Count);
                for (int n = 0; n < c.Effects.Count; n++)
                    for (int k = 0; k < 9 && n * 9 + k < fx.Length; k++)
                        Assert.Equal(k >= 5 ? (byte)0 : fx[n * 9 + k], c.Effects[n][k]);
                checkedCount++;
                withItems += c.Items.Count > 0 ? 1 : 0;
                withEffects += c.Effects.Count > 0 ? 1 : 0;
            }
        }
        Assert.True(checkedCount > 50, $"{checkedCount} monsters");
        Assert.True(withItems > 0 && withEffects > 0, $"{withItems} with items, {withEffects} with effects");
    }

    [CotabFact]
    public void A_missing_block_gives_no_record()
    {
        var cha = DaxFile.Open(Path.Combine(CotabData.Dir!, "MON1CHA.DAX"));
        byte missing = Enumerable.Range(0, 256).Select(i => (byte)i).First(i => !cha.Contains(i));
        Assert.Null(CotabNpcLoader.Load(Read, 1, missing));
        Assert.Null(CotabNpcLoader.Load(_ => null, 1, cha.Entries[0].Id));
    }
}
