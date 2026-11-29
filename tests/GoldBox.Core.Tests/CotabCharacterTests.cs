using System.Text.Json;
using GoldBox.Characters;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse of the Azure Bonds characters: the 422-byte codec, the program's PoR import (matched against what CotAB v1.3
/// wrote in DOSBox-X, tests/fixtures-private/cotab, s74 lane C) and the rules check.
/// </summary>
public class CotabCharacterTests
{
    private static readonly CotabCharacterCodec Codec = new();

    /// <summary>The far pointers the program writes as they were in memory (cotab-character-format.md).</summary>
    private static bool Stale(int i) =>
        i is >= 0xF2 and < 0xF6 or >= 0x14D and < 0x151 or >= 0x151 and < 0x185 or >= 0x189 and < 0x18D or >= 0x18D and < 0x191;

    [Fact]
    public void RandomRecordsRoundTrip()
    {
        var rng = new Random(3);
        for (int seed = 0; seed < 200; seed++)
        {
            var r = new byte[CotabCharacterCodec.RecordSize];
            rng.NextBytes(r);
            r[0x14C] = 1;
            var item = new byte[63];
            rng.NextBytes(item);
            var fx = new byte[9];
            rng.NextBytes(fx);
            var n = new NativeCharacter(r, [item], [fx]);
            var doc = Codec.Decode(n);
            var back = Codec.Encode(CharacterLibrary.FromJson(CharacterLibrary.ToJson(doc)));
            Assert.Equal(r, back.Record);
            Assert.Equal(item, back.Items[0]);
            Assert.Equal(fx, back.Effects[0]);
        }
    }

    [CotabFact]
    public void ShippedCharactersRoundTripAndAreLegal()
    {
        var check = new CotabRulesCheck(CotabProgram.Open(CotabData.Dir!));
        var party = CotabCharacterFiles.ReadSaveGameParty(Path.Combine(FindSave(), "SAVGAMA.DAT"));
        Assert.Equal(6, party.Count);
        foreach (var n in party)
        {
            var doc = Codec.Decode(n);
            Assert.Equal(n.Record, Codec.Encode(doc).Record);
            var errors = check.Check(doc).Where(i => i.Severity == "error").ToList();
            Assert.True(errors.Count == 0, $"{doc.Name}: {string.Join("; ", errors)}");
        }
    }

    private static string FindSave()
    {
        var dir = CotabData.Dir!;
        return PorCharacterFiles.Find(dir, "SAVGAMA.DAT") is not null ? dir : Path.Combine(dir, "SAVE");
    }

    /// <summary>A Curse save whose member has items (.SWG) and effects (.FX), written by the program: every file
    /// round-trips through the codec; the save game lists its six members.</summary>
    [CotabFact]
    public void SaveWithItemsRoundTrips()
    {
        var dir = Path.Combine(CotabData.Fixtures!, "swg");
        var party = CotabCharacterFiles.ReadSaveGameParty(Path.Combine(dir, "SAVGAMD.DAT"));
        Assert.Equal(6, party.Count);
        var m = party[0];
        Assert.Equal(4, m.Items.Count);
        Assert.NotEmpty(m.Effects);
        var doc = Codec.Decode(m);
        Assert.Equal(4, doc.Items.Count);
        Assert.Equal(2, doc.Items.Count(i => i.Readied));
        var back = Codec.Encode(CharacterLibrary.FromJson(CharacterLibrary.ToJson(doc)));
        Assert.Equal(m.Record, back.Record);
        Assert.Equal(m.Items.SelectMany(x => x), back.Items.SelectMany(x => x));
        Assert.Equal(m.Effects.SelectMany(x => x), back.Effects.SelectMany(x => x));
        var outDir = Path.Combine(CharacterManagerTests.TempDir(), "out");
        CotabCharacterFiles.Write(back, outDir, "CHRDATD1");
        foreach (var ext in new[] { "SAV", "SWG", "FX" })
            Assert.Equal(File.ReadAllBytes(Path.Combine(dir, "CHRDATD1." + ext)), File.ReadAllBytes(Path.Combine(outDir, "CHRDATD1." + ext)));
    }

    /// <summary>The highest levels Curse's experience table reaches (cotab-por-import.md "CotAB legality").</summary>
    [CotabFact]
    public void MaxLevelsFromTheExperienceTable()
    {
        var check = new CotabRulesCheck(CotabProgram.Open(CotabData.Dir!));
        Assert.Equal(10, check.MaxLevel(0));
        Assert.Equal(12, check.MaxLevel(2));
        Assert.Equal(11, check.MaxLevel(3));
        Assert.Equal(11, check.MaxLevel(4));
        Assert.Equal(11, check.MaxLevel(5));
        Assert.Equal(12, check.MaxLevel(6));
        Assert.Equal(1, check.MaxLevel(1));     // druid: none
        Assert.Equal(1, check.MaxLevel(7));     // monk: none
    }

    private sealed record Pair(string Por, string Cotab, int Order);

    private static List<Pair> Pairs()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(CotabData.Fixtures!, "por-import", "manifest.json")));
        return [.. doc.RootElement.GetProperty("pairs").EnumerateArray().Select(p =>
            new Pair(p.GetProperty("por").GetString()!, p.GetProperty("cotab").GetString()!, p.GetProperty("order").GetInt32()))];
    }

    /// <summary>The program's import, faithful (its two bugs kept), equals what CotAB wrote, byte for byte.</summary>
    [CotabFact]
    public void PorImportMatchesTheProgram()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        var porDir = Path.Combine(CotabData.Fixtures!, "por-import", "por");
        var outDir = Path.Combine(CotabData.Fixtures!, "por-import", "cotab");
        foreach (var p in Pairs())
        {
            var record = File.ReadAllBytes(Path.Combine(porDir, p.Por));
            var name = PorCharacterCodec.Name(record);
            // the program reads the effects of the file named after the character (PoR's roster name), not the file picked
            var spc = PorCharacterFiles.Find(porDir, CotabCharacterFiles.Stem(name) + ".SPC");
            var effects = spc is null ? [] : PorCharacterFiles.Records(spc, 9);
            var got = CotabPorImport.Convert(new NativeCharacter(record, [], effects), prog,
                CotabPorImport.Options.Faithful with { IconOrder = p.Order });
            var want = CotabCharacterFiles.Read(Path.Combine(outDir, p.Cotab + ".SAV"));
            for (int i = 0; i < CotabPorImport.Size; i++)
                if (!Stale(i))
                    Assert.True(want.Record[i] == got.Record[i], $"{p.Por} byte 0x{i:X3}: program {want.Record[i]}, ours {got.Record[i]}");
            Assert.Equal(want.Effects.Count, got.Effects.Count);
            for (int i = 0; i < got.Effects.Count; i++)
                Assert.Equal(want.Effects[i][..5], got.Effects[i][..5]);
        }
    }

    /// <summary>The manager's transfer (the bugs fixed): Str stays race-clamped, no +7 on thief skills, a saved-game
    /// member keeps its racial effects; money, items, memorised spells and non-racial effects gone; the result is legal
    /// under Curse's rules.</summary>
    [CotabFact]
    public void TransferFixesTheBugs()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        var porDir = Path.Combine(CotabData.Fixtures!, "por-import", "por");
        var check = new CotabRulesCheck(prog);
        foreach (var p in Pairs())
        {
            var native = PorCharacterFiles.Read(Path.Combine(porDir, p.Por));
            var doc = new PorCharacterCodec().Decode(native);
            var r = Transfers.Apply(doc, CotabCharacterCodec.FormatId, new TransferContext { Cotab = prog });
            var c = r.Character;
            Assert.Equal(CotabCharacterCodec.FormatId, c.Native!.Format);
            Assert.Equal(doc.Abilities.Str, c.Abilities.Original!.Str);   // no Strength slip (PoR values are in range)
            Assert.Equal(300, c.Money["platinum"]);
            Assert.Empty(c.Items);
            Assert.Empty(c.Spells!.Memorized);
            Assert.DoesNotContain(36, c.Spells.Known);
            Assert.All(c.Effects, e => Assert.Contains(e.Id, CotabPorImport.KeptEffects));
            Assert.NotEmpty(r.Changes);
            var errors = check.Check(c).Where(i => i.Severity == "error").ToList();
            Assert.True(errors.Count == 0, $"{c.Name}: {string.Join("; ", errors)}");
            if (doc.Classes.Any(x => x.Class == "thief"))
            {
                var faithful = CotabPorImport.Convert(new PorCharacterCodec().Encode(doc), prog, CotabPorImport.Options.Faithful);
                Assert.Equal(7, faithful.Record[0xEA] - c.ThiefSkills[0]);
            }
            if (p.Por == "CHRDATB4.SAV")
            {
                // the program read no effects for this member (its CHRDATB4.SPC holds effect 18): the fixture's file
                Assert.Null(PorCharacterFiles.Find(Path.Combine(CotabData.Fixtures!, "por-import", "cotab"), p.Cotab + ".FX"));
                Assert.Contains(c.Effects, e => e.Id == 18);
            }
            // export: the Curse files, read back to the same document
            var back = Codec.Decode(Codec.Encode(c), c.Id);
            Assert.Equal(c.Native.Record, back.Native!.Record);
        }
    }
}
