using GoldBox.Characters;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// The character manager's SotSB format (<see cref="SotsbCharacterCodec"/>) and its Curse → SotSB transfer
/// (<see cref="Transfers.CotabToSotsb"/>, SotSB's own import <c>tpov_00f8:13c3</c>; docs/re/sotsb-start-menu.md §3).
/// </summary>
public class SotsbCharacterTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_SOTSB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class SotsbDataFactAttribute : FactAttribute
    {
        public SotsbDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_SOTSB_DIR";
        }
    }

    [Fact]
    public void Decode_then_encode_gives_the_record_back()
    {
        var rng = new Random(156);
        var codec = new SotsbCharacterCodec();
        for (int n = 0; n < 200; n++)
        {
            var r = new byte[SotsbCharacterCodec.RecordSize];
            rng.NextBytes(r);
            r[0] = (byte)rng.Next(0, 16);
            r[0x6C] = (byte)rng.Next(0, 17); // a class code the codec names
            var items = Enumerable.Range(0, rng.Next(0, 3)).Select(_ =>
            {
                var it = new byte[SotsbCharacterCodec.ItemSize];
                rng.NextBytes(it);
                if (it[0x2E] == 0x49)
                    it[0x2E] = 0; // a scroll bundle would take the next items as its pieces (SotsbPodCharacterRulesTests)
                return it;
            }).ToList();
            r[0x160] = (byte)items.Count;
            var effects = Enumerable.Range(0, rng.Next(0, 3)).Select(_ =>
            {
                var e = new byte[9];
                rng.NextBytes(e);
                return e;
            }).ToList();
            var native = new NativeCharacter(r, items, effects);
            var back = codec.Encode(codec.Decode(native));
            Assert.Equal(r, back.Record);
            Assert.Equal(items.Count, back.Items.Count);
            for (int i = 0; i < items.Count; i++)
                Assert.Equal(items[i], back.Items[i]);
            for (int i = 0; i < effects.Count; i++)
                Assert.Equal(effects[i], back.Effects[i]);
        }
    }

    private static string? Golden()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "dosbox-v1.3", "curse-add");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    /// <summary>
    /// DOSBox-X s156 (lane W): two of Curse's shipped characters (MATHEW, a human paladin; TRAVIS, a dwarf
    /// fighter/thief) as <c>.GUY</c> files in SotSB's save folder, Add > Curse, then Remove (the roster writer
    /// <c>tpov_00f8:0da0</c>): the <c>.WHO</c> / <c>.SFX</c> files the program wrote equal the import with the effects
    /// and the two load recalculations, but for the pointer fields (the program's memory addresses).
    /// </summary>
    [SotsbDataFact]
    public void Curse_characters_added_in_dosbox_match_the_transfer()
    {
        var golden = Golden();
        Assert.NotNull(golden);
        var dir = new SotsbGameDirectory(Dir()!);
        var ds = SotsbProgram.Open(dir)!.Program.Ds.ToArray();
        var recalc = SotsbProgram.RecalcFor(dir)!;
        // the pointers (the program's memory addresses) and 0x155, the icon slot the join tpov_00f8:2676 gives
        int[] pointers = [.. Enumerable.Range(0xFB, 4), .. Enumerable.Range(0x161, 0x38), .. Enumerable.Range(0x19D, 8), 0x155];
        foreach (var name in (string[])["MATHEW", "TRAVIS"])
        {
            var guy = File.ReadAllBytes(Path.Combine(golden!, name + ".GUY"));
            var who = File.ReadAllBytes(Path.Combine(golden!, name + ".WHO"));
            var got = SotsbCurseTransfer.Convert(guy, ds, recalc);
            var at = Enumerable.Range(0, who.Length).Where(i => !pointers.Contains(i) && who[i] != got.Record[i]).ToList();
            Assert.True(at.Count == 0, $"{name}: {string.Join(",", at.Select(i => $"{i:X}:{who[i]:X2}/{got.Record[i]:X2}"))}");
            var sfx = Path.Combine(golden!, name + ".SFX");
            var effects = File.Exists(sfx) ? File.ReadAllBytes(sfx).Chunk(9).ToList() : [];
            Assert.Equal(effects.Count, got.Effects.Count);
            for (int i = 0; i < effects.Count; i++)
                Assert.Equal(effects[i][..5], got.Effects[i][..5]);
        }
    }

    [SotsbDataFact]
    public void A_curse_ranger_moves_as_sotsbs_add_takes_it()
    {
        var dir = new SotsbGameDirectory(Dir()!);
        var ds = SotsbProgram.Open(dir)!.Program.Ds.ToArray();
        var guy = CotabCharacterCodec.Template();
        "RANGER"u8.ToArray().CopyTo(guy, 1);
        guy[0] = 6;
        guy[0x74] = 7; // human
        guy[0x75] = 4; // ranger
        guy[0x109 + 4] = 5;
        for (int a = 0; a < 6; a++)
            guy[0x10 + 2 * a] = guy[0x11 + 2 * a] = 16;
        guy[0xFB] = 100; // copper: not copied
        var curse = new CotabCharacterCodec().Decode(new NativeCharacter(guy, [], []));
        var result = Transfers.Apply(curse, SotsbCharacterCodec.FormatId, new TransferContext { SotsbDs = ds });
        var after = result.Character;
        Assert.Equal(SotsbCharacterCodec.FormatId, after.Native!.Format);
        var want = SotsbCurseImport.Import(guy, ds);
        Assert.Equal(want, after.Native.Record);
        Assert.Equal("RANGER", after.Name);
        Assert.Equal(5, after.Classes.Single().Level);
        Assert.Contains(after.Effects, e => e.Id == 0x69);
        Assert.Equal(0, after.Money.Values.Sum());
        Assert.NotEmpty(result.Changes);
    }
}
