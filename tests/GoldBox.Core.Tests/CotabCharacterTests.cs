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
        CharacterExport.Write(CharacterExport.PlanNative(back, CotabCharacterCodec.FormatId, ExportKind.Save, outDir, "CHRDATD1"), false);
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

    /// <summary>Curse's load recalculation (tpov_00ed:0c20 and tpov_00fe:03c6, items included) on the members the
    /// program loaded and saved in DOSBox-X: swg/ (s74: banded mail +1, long sword +1) and items2/ (s80: weapons with
    /// arrows and bolts, shields, rings, magic armour, specials 0x81 / 6 / 0xB / 2, unusable and cursed readied items,
    /// the former thief's second skill pass, old-class spell slots). Every record and item byte equal (pointers aside).</summary>
    [CotabFact]
    public void LoadRecalculationMatchesTheProgram()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        Assert.NotNull(prog.BaseItems);
        int members = 0, items = 0;
        foreach (var set in new[] { "swg", "items2" })
        {
            var dir = Path.Combine(CotabData.Fixtures!, set);
            for (int k = 1; k <= 6; k++)
            {
                var record = File.ReadAllBytes(Path.Combine(dir, $"CHRDATA{k}.SAV.in"));
                var swg = Path.Combine(dir, $"CHRDATA{k}.SWG.in");
                var inItems = File.Exists(swg) ? PorCharacterFiles.Records(swg, 63) : [];
                var got = CotabPorImport.RecalcLoad(new NativeCharacter(record, inItems, []), prog, 7);
                got.Record[0x143] = (byte)(k - 1);
                var want = CotabCharacterFiles.Read(Path.Combine(dir, $"CHRDATD{k}.SAV"));
                for (int i = 0; i < CotabPorImport.Size; i++)
                    if (!Stale(i))
                        Assert.True(want.Record[i] == got.Record[i], $"{set} {k} byte 0x{i:X3}: program {want.Record[i]}, ours {got.Record[i]}");
                Assert.Equal(want.Items.Count, got.Items.Count);
                for (int j = 0; j < got.Items.Count; j++)
                    for (int i = 0; i < 63; i++)
                        if (i is < 0x2A or >= 0x2E)
                            Assert.True(want.Items[j][i] == got.Items[j][i], $"{set} {k} item {j} byte 0x{i:X2}: program {want.Items[j][i]}, ours {got.Items[j][i]}");
                members++;
                items += got.Items.Count;
            }
        }
        Assert.Equal(12, members);
        Assert.Equal(29, items);
    }

    /// <summary>The rules check runs the load recalculation: a readied item the class cannot use is a warning (Curse
    /// unreadies it), and so are derived bytes the load would change; the program's own saved file has neither.</summary>
    [CotabFact]
    public void RulesCheckWarnsWhatTheLoadWouldChange()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        var check = new CotabRulesCheck(prog);
        var dir = Path.Combine(CotabData.Fixtures!, "items2");
        // the thief's light crossbow and quarrels (fighter classes only); member 2's readied wand has no equipment
        // slot, so the load leaves it readied and the check says nothing
        var before = Codec.Decode(new NativeCharacter(File.ReadAllBytes(Path.Combine(dir, "CHRDATA6.SAV.in")),
            PorCharacterFiles.Records(Path.Combine(dir, "CHRDATA6.SWG.in"), 63), []));
        var issues = check.Check(before);
        Assert.Equal(["items.1", "items.2"], issues.Where(i => i.Field.StartsWith("items.", StringComparison.Ordinal)).Select(i => i.Field));
        Assert.Contains(issues, i => i.Field == "derived");
        // what the program saved for member 6 still counts the crossbow it unreadied (the stats run before the
        // unreadying), so the next load changes it again; member 3's saved file is what a load gives back
        var after6 = check.Check(Codec.Decode(CotabCharacterFiles.Read(Path.Combine(dir, "CHRDATD6.SAV"))));
        Assert.DoesNotContain(after6, i => i.Field.StartsWith("items.", StringComparison.Ordinal));
        Assert.Contains(after6, i => i.Field == "derived" && i.Message.StartsWith("hands, THAC0, attack dice ", StringComparison.Ordinal));
        var after3 = check.Check(Codec.Decode(CotabCharacterFiles.Read(Path.Combine(dir, "CHRDATD3.SAV"))));
        Assert.DoesNotContain(after3, i => i.Field.StartsWith("items.", StringComparison.Ordinal) || i.Field == "derived");
        // the manager's fixed load of member 6 passes too
        var managed = CotabPorImport.RecalcLoad(CotabCharacterFiles.Read(Path.Combine(dir, "CHRDATD6.SAV")), prog,
            CotabPorImport.LoadFixes.Fixed);
        Assert.DoesNotContain(check.Check(Codec.Decode(managed)), i => i.Field == "derived");
    }

    private static NativeCharacter Items2Input(int k)
    {
        var dir = Path.Combine(CotabData.Fixtures!, "items2");
        var swg = Path.Combine(dir, $"CHRDATA{k}.SWG.in");
        return new NativeCharacter(File.ReadAllBytes(Path.Combine(dir, $"CHRDATA{k}.SAV.in")),
            File.Exists(swg) ? PorCharacterFiles.Records(swg, 63) : [], []);
    }

    /// <summary>Original bug fixed (original-bugs.md): a special-0xB item's skill-2 bonus no longer leaks into thief
    /// skills 3-8. items2/ member 6 (thief 8, the item): the program gives +5 on every skill; fixed, skills 1 and 2
    /// keep their +5 and skills 3-8 get the plain sums (no +5, no +7).</summary>
    [CotabFact]
    public void FixedLoadKeepsTheSpecial0BBonusOnSkillsOneAndTwo()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        var m = Items2Input(6);
        var faithful = CotabPorImport.RecalcLoad(m, prog, CotabPorImport.LoadFixes.Faithful);
        var leakOnly = CotabPorImport.RecalcLoad(m, prog, CotabPorImport.LoadFixes.Faithful with { SkillBonus = true });
        Assert.Equal(faithful.Record[0xEA..0xEC], leakOnly.Record[0xEA..0xEC]);
        for (int i = 2; i < 8; i++)
            if (faithful.Record[0xEA + i] != 0)
                Assert.Equal(faithful.Record[0xEA + i] - 5 + 7, leakOnly.Record[0xEA + i]);   // residue 7 instead of 5
        var fixedLoad = CotabPorImport.RecalcLoad(m, prog, CotabPorImport.LoadFixes.Fixed);
        Assert.Equal(faithful.Record[0xEA..0xEC], fixedLoad.Record[0xEA..0xEC]);
        for (int i = 2; i < 8; i++)
            if (faithful.Record[0xEA + i] >= 5)
                Assert.Equal(faithful.Record[0xEA + i] - 5, fixedLoad.Record[0xEA + i]);
    }

    /// <summary>Original bug fixed: the stats no longer count items the same load unreadies, so loading the result
    /// again changes nothing. items2/ member 6 (light crossbow and quarrels unreadied): the program's file keeps the
    /// crossbow's hands, THAC0 and dice; fixed, they are the no-weapon values and a second load is a fixed point.</summary>
    [CotabFact]
    public void FixedLoadIsStableAfterAnUnready()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        var m = Items2Input(6);
        var faithful = CotabPorImport.RecalcLoad(m, prog, CotabPorImport.LoadFixes.Faithful);
        var again = CotabPorImport.RecalcLoad(faithful, prog, CotabPorImport.LoadFixes.Faithful);
        Assert.NotEqual(faithful.Record[0x185], again.Record[0x185]);          // the program's file is not stable
        var once = CotabPorImport.RecalcLoad(m, prog, CotabPorImport.LoadFixes.Fixed);
        var twice = CotabPorImport.RecalcLoad(once, prog, CotabPorImport.LoadFixes.Fixed);
        Assert.Equal(once.Record, twice.Record);
        Assert.Equal(once.Items.SelectMany(x => x), twice.Items.SelectMany(x => x));
        Assert.Equal(again.Record[0x185], once.Record[0x185]);
        Assert.Equal(again.Record[0x199], once.Record[0x199]);
        Assert.Equal(0, once.Items[1][0x34]);
        Assert.Equal(0, once.Items[2][0x34]);
    }

    /// <summary>Original bug fixed: the Strength fix also caps the exceptional percentage at Curse's race limit, as
    /// creation does and as the slipped import code was meant to. A half-elf male (limit 90) with PoR's 18/99 comes in
    /// as 18/90 (faithful: 18/99 and permanent Str 90); the transfer lists the cap; the rules check only warns on 99.</summary>
    [CotabFact]
    public void StrengthFixCapsTheExceptionalPercentage()
    {
        var prog = CotabProgram.Open(CotabData.Dir!);
        var por = PorCharacterFiles.Read(Path.Combine(CotabData.Fixtures!, "por-import", "por", "BAKSHI.CHA"));
        var rec = por.Record.ToArray();
        Assert.Equal(18, rec[0x10]);
        rec[0x16] = 99;
        var native = new NativeCharacter(rec, [], []);
        var faithful = CotabPorImport.Convert(native, prog, CotabPorImport.Options.Faithful);
        Assert.Equal(99, faithful.Record[0x1C]);
        Assert.Equal(99, faithful.Record[0x1D]);
        var fixedImport = CotabPorImport.Convert(native, prog);
        Assert.Equal(90, fixedImport.Record[0x1C]);
        Assert.Equal(90, fixedImport.Record[0x1D]);
        Assert.Equal(18, fixedImport.Record[0x10]);
        var doc = new PorCharacterCodec().Decode(native);
        var r = Transfers.Apply(doc, CotabCharacterCodec.FormatId, new TransferContext { Cotab = prog });
        Assert.Equal(90, r.Character.Abilities.StrExc);
        Assert.Contains(r.Changes, x => x.StartsWith("exceptional Str capped at Curse's half-elf limit 90", StringComparison.Ordinal));
        var issues = new CotabRulesCheck(prog).Check(Codec.Decode(faithful));
        Assert.Contains(issues, i => i.Field == "abilities.strExc" && i.Severity == "warning");
        Assert.DoesNotContain(issues, i => i.Field == "abilities.strExc" && i.Severity == "error");
    }
}
