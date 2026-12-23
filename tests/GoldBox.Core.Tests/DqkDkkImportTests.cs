using System.Text.Json;
using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights characters in The Dark Queen of Krynn (docs/re/dqk-dkk-import.md): the import against the program's own routines
/// (<c>dqk_dkk_import_oracle.py</c>: Death Knights' shipped party and 60 made-up members), then the character manager's transfer.
/// </summary>
public sealed class DqkDkkImportTests
{
    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dqk", "program-v1.1", "dkk-import.json") is var p && File.Exists(p))
                return p;
        return null;
    }

    private sealed class ProgramFactAttribute : FactAttribute
    {
        public ProgramFactAttribute() => Skip = Fixture() is null ? "needs the private fixture tests/fixtures-private/dqk/program-v1.1/dkk-import.json" : null;
    }

    private static List<byte[]> Split(byte[] file, int size) => [.. file.Chunk(size).Where(r => r.Length == size)];

    [ProgramFact]
    public void The_import_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Fixture()!));
        byte[] Numbers(string name) => [.. doc.RootElement.GetProperty(name).EnumerateArray().Select(v => v.GetByte())];
        var all = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
        Assert.Equal(Numbers("words"), all.Select(DqkDkkImport.Word));
        Assert.Equal(Numbers("effects"), all.Select(DqkDkkImport.Effect));
        Assert.Equal(Numbers("spells"), all.Select(DqkDkkImport.Spell));
        int cases = 0, items = 0, effects = 0, casters = 0, scrolls = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            byte[] Hex(string name) => Convert.FromHexString(k.GetProperty(name).GetString()!);
            string[] List(string name) => [.. k.GetProperty(name).EnumerateArray().Select(v => v.GetString()!)];
            var c = DqkDkkImport.Import(DkkRecord.Join(Hex("gam"), Hex("wiz")), Split(Hex("jnk"), 63), Split(Hex("eff"), 9), faithful: true);
            var (ours, theirs) = (c.Record.ToArray(), Hex("record"));
            foreach (int at in DqkDkkImport.HitPointBytes) // the program caps them, we don't
            {
                Assert.True(theirs[at] <= ours[at], $"case {cases}, hit points at 0x{at:X}");
                ours[at] = theirs[at];
            }
            Assert.Equal([], Enumerable.Range(0, DqkRecord.Size).Where(o => ours[o] != theirs[o]).Select(o => $"case {cases}: 0x{o:X} {ours[o]:X2} {theirs[o]:X2}"));
            Assert.Equal(List("items"), c.Items.Select(i => Convert.ToHexStringLower(DqkRecord.TemplateToFile(i.AsSpan(PodRecord.ItemType, 17)))));
            Assert.Equal(List("effects"), c.Effects.Select(e => Convert.ToHexStringLower(e.AsSpan(0, 5))));
            cases++;
            (items, effects) = (items + c.Items.Count, effects + c.Effects.Count);
            casters += Hex("wiz").Length > 0 ? 1 : 0;
            scrolls += c.Items.Count(i => i[PodRecord.ItemType] is 0x27 or 0x28 or 0x49);
        }
        Assert.Equal(66, cases);
        Assert.True(items > 100 && effects > 100 && casters > 40 && scrolls > 50, $"{items} {effects} {casters} {scrolls}");
    }

    /// <summary>The program stops at the first item of type 0x36 it drops; fixed, every one stays behind.</summary>
    [Fact]
    public void Every_item_of_the_dropped_type_stays_behind()
    {
        byte[][] items = [.. new byte[] { 0x36, 4, 0x36 }.Select(t => { var i = new byte[63]; i[0x2E] = t; return i; })];
        byte[] Types(bool faithful) => [.. DqkDkkImport.Import(new byte[DkkRecord.Size], items, [], faithful).Items.Select(i => i[0x2E])];
        Assert.Equal([4], Types(false));
        Assert.Equal([4, 0x36], Types(true));
    }

    [Fact]
    public void Only_death_knights_goes_to_the_dark_queen()
    {
        const string dkk = "dkk-dos", dqk = "dqk-dos";
        foreach (var other in CharacterFormats.All.Select(f => f.Format).Where(f => f != dqk))
        {
            Assert.Equal(other == dkk, Transfers.Takes(dqk, other));
            Assert.Equal(other == dkk, Transfers.NoneBetween(other, dqk) is null);
            Assert.NotNull(Transfers.NoneBetween(dqk, other));
            Assert.False(Transfers.Offered(dqk, other)); // not shown until the recalculations are ported
        }
    }

    [DkkFact]
    public void The_managers_transfer_is_the_import_and_keeps_wide_hit_points()
    {
        var party = CharacterImport.Read(Path.Combine(DkkData.Dir!, "SAVGAMA.PTY"));
        Assert.Equal(6, party.Count);
        foreach (var c in party.Select(c => c with { HitPoints = c.HitPoints with { Current = 300, Max = 310 } }))
        {
            var d = Transfers.Apply(c, "dqk-dos").Character;
            Assert.Equal(("dqk-dos", c.Name, 300, 310), (d.Native!.Format, d.Name, d.HitPoints.Current, d.HitPoints.Max));
            Assert.Equal((c.Race, c.Experience), (d.Race, d.Experience));
            Assert.Equal(c.Items.Select(i => i.Type), d.Items.Select(i => i.Type));
            Assert.Equal((c.Spells?.Known ?? []).Select(s => (int)DqkDkkImport.Spell((byte)s)).Order(), (d.Spells?.Known ?? []).Order());
            var back = new DqkCharacterCodec().Encode(d);
            Assert.Equal(DqkRecord.Size, back.Record.Length);
            Assert.Equal(back.Items.Count, back.Record[0xC9]);
        }
    }
}
