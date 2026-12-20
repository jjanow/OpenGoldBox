using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's usability bits (docs/re/cok-records.md section 5): DS:38EA from START.EXE, eight classes with the knight, and the
/// ITEMS mask byte 13 they label (<c>GOLDBOX_COK_DIR</c>; skipped without).
/// </summary>
public sealed class CokItemClassBitsTests
{
    private static readonly string[] Names = ["Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Mage", "Thief", "Knight"];

    private static byte[] Read(string name) => File.ReadAllBytes(Directory.EnumerateFiles(CokData.Dir!)
        .Single(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase)));

    [CokFact]
    public void The_eight_classes_have_the_program_bits()
    {
        var doc = CokItemClassBits.Read(Read("START.EXE"));
        Assert.NotNull(doc);
        Assert.Equal([0x02, 0x20, 0x08, 0x40, 0x80, 0x01, 0x04, 0x10], doc.Classes.Select(c => c.Bit));
        Assert.Equal(Names, doc.Classes.Select(c => c.Name));
        Assert.Equal(Enumerable.Range(0, 8), doc.Classes.Select(c => c.Class));
        Assert.Empty(doc.Unowned);
        Assert.Equal(("START.EXE", 0x38EA, 0x0F5A), (doc.Source.Container, doc.Source.Bits, doc.Source.Names));
    }

    // Byte 13 of an ITEMS type (2-byte header, 16 bytes a type): type 0x27, the one the ready check tests the robe on
    // (tpov_00a8:1f9d), is the mage's only; 0x43, the kender's (tpov_00a8:1fdb), is everyone's but the mage's; 0x2F is
    // everyone's.
    [CokFact]
    public void Known_item_types_decode_with_the_bits()
    {
        var doc = CokItemClassBits.Read(Read("START.EXE"))!;
        int Bit(string name) => doc.Classes.Single(c => c.Name == name).Bit;
        var items = Read("ITEMS");
        int Mask(int type) => items[2 + 16 * type + 13];
        Assert.Equal(Bit("Mage"), Mask(0x27));
        Assert.Equal(0xFF & ~Bit("Mage"), Mask(0x43));
        Assert.Equal(doc.Classes.Aggregate(0, (m, c) => m | c.Bit), Mask(0x2F));
    }

    [Fact]
    public void A_non_cok_program_is_refused() => Assert.Null(CokItemClassBits.Read(new byte[64]));
}
