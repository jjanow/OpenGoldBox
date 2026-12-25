using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's import of a SotSB character, PoD <c>tpov_006e:10ba</c> (DS:AE83 = 0), against the program itself: the private
/// fixture <c>pod/program-v1.10/sotsb_import.json.gz</c> (<c>tools/scripts/pod_sotsb_import_oracle.py</c>) holds
/// made-up <c>.WHO</c> / <c>.STF</c> / <c>.SFX</c> files, the record and lists at the entry and return of each
/// recalculation the routine calls (PoD <c>tpov_00e2:186e</c>, <c>tpov_00ec:0ebf</c>, <c>tpov_0102:02f5</c>), and the
/// result. The port runs with those steps replayed: its state must equal the program's at each step's entry and at
/// the end (the list pointers 0x1A7 / 0x143 and the nodes' next pointers are the program's heap addresses: not compared).
/// </summary>
public class PodSotsbImportTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "sotsb_import.json.gz");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/sotsb_import.json.gz";
        }
    }

    private static byte[]? Hex(JsonElement e) => e.ValueKind == JsonValueKind.Null ? null : Convert.FromHexString(e.GetString()!);

    private static string Diff(JsonElement want, PodImportedCharacter got, bool compareEffects = true)
    {
        var rec = Convert.FromHexString(want.GetProperty("record").GetString()!);
        var r = (byte[])got.Record.Clone();
        foreach (int p in (int[])[0x1A7, 0x143])
            for (int k = 0; k < 4; k++)
                rec[p + k] = r[p + k] = 0;
        var at = Enumerable.Range(0, rec.Length).Where(i => rec[i] != r[i]).ToList();
        if (at.Count > 0)
            return "record " + string.Join(",", at.Take(10).Select(i => $"{i:X}:{rec[i]:X2}/{r[i]:X2}"));
        string? List(string name, List<byte[]> mine, int next)
        {
            var want_ = want.GetProperty(name).EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            if (want_.Count != mine.Count)
                return $"{name}: {want_.Count} / {mine.Count}";
            for (int i = 0; i < mine.Count; i++)
                for (int k = 0; k < mine[i].Length; k++)
                    if ((k < next || k >= next + 4) && want_[i][k] != mine[i][k])
                        return $"{name}[{i}] byte {k:X}: {want_[i][k]:X2}/{mine[i][k]:X2}";
            return null;
        }
        return List("items", got.Items, 0x2A) ?? (compareEffects ? List("effects", got.Effects, 5) : null) ?? "";
    }

    private static void Set(JsonElement s, PodImportedCharacter c)
    {
        Convert.FromHexString(s.GetProperty("record").GetString()!).CopyTo(c.Record, 0);
        c.Items.Clear();
        c.Items.AddRange(s.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)));
        c.Effects.Clear();
        c.Effects.AddRange(s.GetProperty("effects").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)));
    }

    [OracleFact]
    public void Pod_import_tpov_006e_10ba_matches_the_program() => Check(File_!, saved: false);

    /// <summary>The loader's save-game branch (PoD <c>tpov_006e:10ba</c>, DS:AE83 = 1): 300 made-up <c>.SAV</c> /
    /// <c>.THG</c> / <c>.EFX</c> sets (<c>member_load.json.gz</c>, the oracle's <c>--saved</c>).</summary>
    [OracleFact]
    public void Pod_member_load_tpov_006e_10ba_matches_the_program() =>
        Check(Path.Combine(Path.GetDirectoryName(File_!)!, "member_load.json.gz"), saved: true);

    private static void Check(string file, bool saved)
    {
        using var gz = new GZipStream(File.OpenRead(file), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        var fails = new List<string>();
        int n = 0, run = 0, secondRecount = 0, bundles = 0, fixedCases = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            if (k.TryGetProperty("fault", out _))
                continue; // a recalculation faulted on a record no game makes
            run++;
            var calls = k.GetProperty("calls").EnumerateArray().ToList();
            // the effect list is not empty when the .sfx is read: the program's stale-tail bug (see the port)
            var sfxBytes = Hex(k.GetProperty("sfx")) ?? [];
            var sfxEffects = Enumerable.Range(0, sfxBytes.Length / 9).Select(i =>
            {
                var e = sfxBytes.AsSpan(i * 9, 9).ToArray();
                Array.Clear(e, 5, 4);
                return Convert.ToHexString(e).ToLowerInvariant();
            }).ToList();
            var lastRecount = calls.LastOrDefault(x => x.TryGetProperty("mode", out var m) && m.GetInt32() == 4);
            bool staleTail = !saved && sfxEffects.Count > 0
                && lastRecount.GetProperty("after").GetProperty("effects").GetArrayLength() > 0;
            int step = 0;
            bool pastRead = false;
            string? fail = null;
            void Replay(PodImportedCharacter c, string name, int? mode)
            {
                if (fail is not null)
                    return;
                if (step >= calls.Count)
                {
                    fail = $"extra call {name}";
                    return;
                }
                var call = calls[step++];
                if (call.GetProperty("call").GetString() != name
                    || (mode is not null && call.GetProperty("mode").GetInt32() != mode))
                {
                    fail = $"call {step}: {name} {mode}, the program {call.GetProperty("call").GetString()}";
                    return;
                }
                var before = call.GetProperty("before");
                if (name == "stats" && staleTail)
                {
                    // the original bug the port fixes: the program lost the file's effects; the port has them after
                    // the recount's. Compared so, then the effects drop out of the comparison for this case.
                    var want = before.GetProperty("effects").EnumerateArray().Select(x => x.GetString()!)
                        .Concat(sfxEffects).ToList();
                    var mine = c.Effects.Select(Convert.ToHexString).Select(x => x.ToLowerInvariant()).ToList();
                    if (!want.SequenceEqual(mine))
                        fail = $"stale-tail case: effects {string.Join(" ", mine)}";
                    fixedCases++;
                }
                if (name == "stats")
                    pastRead = true;
                var d = Diff(before, c, compareEffects: !(staleTail && pastRead));
                if (d.Length > 0)
                    fail ??= $"before call {step} ({name}): {d}";
                Set(call.GetProperty("after"), c);
            }
            var recalcs = new PodSotsbRecalcs
            {
                Abilities = (c, m) => Replay(c, "abilities", m),
                Stats = c => Replay(c, "stats", null),
                ClassStats = c => Replay(c, "classStats", null),
            };
            var stf = Hex(k.GetProperty("stf"));
            int size = saved ? 0x3F : 0x43;
            if (stf is not null && Enumerable.Range(0, stf.Length / size).Any(i => stf[i * size + 0x2E] == (saved ? 0 : 0x49)))
                bundles++;
            var got = saved
                ? PodSotsbImport.LoadSaved(Hex(k.GetProperty("who")), stf, Hex(k.GetProperty("sfx")), recalcs)
                : PodSotsbImport.Import(Hex(k.GetProperty("who")), stf, Hex(k.GetProperty("sfx")), recalcs, dropBundles: true);
            if (calls.Count(c => c.TryGetProperty("mode", out var m) && m.GetInt32() == 4) == 2)
                secondRecount++;
            if (fail is null && step != calls.Count)
                fail = $"{step} of {calls.Count} calls made";
            if (fail is null)
            {
                var d = Diff(k.GetProperty("result"), got, compareEffects: !staleTail);
                if (d.Length > 0)
                    fail = "result: " + d;
            }
            if (fail is not null)
                fails.Add($"case {n}: {fail}");
        }
        if (saved)
        {
            Assert.True(run == 300 && bundles > 50, $"{run} of {n} run, {bundles} with a type-0 item");
            Assert.True(fails.Count == 0, $"{fails.Count} of {run} cases differ:\n" + string.Join("\n", fails.Take(8)));
            return;
        }
        Assert.True(run > 500 && secondRecount > 100 && bundles > 100 && fixedCases > 50,
            $"{run} of {n} run, {secondRecount} second recounts, {bundles} with bundles, {fixedCases} stale-tail cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {run} cases differ:\n" + string.Join("\n", fails.Take(8)));
    }

    private static string? Golden()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", "sotsb-add");
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    /// <summary>
    /// DOSBox-X s176 (lane I): Silver Blades' MATHEW (a paladin, with a made-up <c>.STF</c> of four items and a bundle
    /// holding one more) and TRAVIS in <c>C:\SECRET\SAVE\</c>, PoD's start menu Add > SECRET, both added, Save Current
    /// Game to slot B: the <c>CHRDATB1</c> / <c>CHRDATB2</c> files the program wrote equal the port of PoD
    /// <c>tpov_006e:10ba</c> with the recalculations replayed from the oracle run on the same files
    /// (<c>sotsb_add.json</c>), but for the far pointers (0x143, 0x1A7–0x1DE, 0x1E3–0x1EA; items' +0x2A).
    /// </summary>
    public sealed class GoldenFactAttribute : FactAttribute
    {
        public GoldenFactAttribute()
        {
            if (Golden() is null)
                Skip = "needs the private fixture pod/dosbox-v1.10/sotsb-add";
        }
    }

    [GoldenFact]
    public void Pod_import_tpov_006e_10ba_matches_pods_add_in_dosbox()
    {
        var dir = Golden()!;
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "sotsb_add.json")));
        int member = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            member++;
            var calls = new Queue<JsonElement>(k.GetProperty("calls").EnumerateArray());
            void Next(PodImportedCharacter c) => Set(calls.Dequeue().GetProperty("after"), c);
            var got = PodSotsbImport.Import(Hex(k.GetProperty("who")), Hex(k.GetProperty("stf")), Hex(k.GetProperty("sfx")),
                new PodSotsbRecalcs { Abilities = (c, _) => Next(c), Stats = Next, ClassStats = Next }, dropBundles: true);
            Assert.Empty(calls);
            var stem = Path.Combine(dir, $"CHRDATB{member}");
            var rec = File.ReadAllBytes(stem + ".SAV");
            int[] pointers = [.. Enumerable.Range(0x143, 4), .. Enumerable.Range(0x1A7, 0x38), .. Enumerable.Range(0x1E3, 8)];
            var at = Enumerable.Range(0, rec.Length).Where(i => !pointers.Contains(i) && rec[i] != got.Record[i]).ToList();
            Assert.True(at.Count == 0, $"member {member}: {string.Join(",", at.Select(i => $"{i:X}:{rec[i]:X2}/{got.Record[i]:X2}"))}");
            var thg = File.Exists(stem + ".THG") ? File.ReadAllBytes(stem + ".THG").Chunk(0x3F).ToList() : [];
            Assert.Equal(thg.Count, got.Items.Count);
            for (int i = 0; i < thg.Count; i++)
                Assert.Equal([.. thg[i][..0x2A], .. thg[i][0x2E..]], (byte[])[.. got.Items[i][..0x2A], .. got.Items[i][0x2E..]]);
            var efx = File.Exists(stem + ".EFX") ? File.ReadAllBytes(stem + ".EFX").Chunk(9).ToList() : [];
            Assert.Equal(efx.Count, got.Effects.Count);
            for (int i = 0; i < efx.Count; i++)
                Assert.Equal(efx[i][..5], got.Effects[i][..5]);
        }
        Assert.Equal(2, member);
    }

    [Fact]
    public void Pod_import_tpov_006e_10ba_drops_bundles_and_lets_a_type_0_item_be_overwritten()
    {
        var who = new byte[PodSotsbImport.SotsbSize];
        who[0x6B] = 6; // human
        who[0x118 + 2] = 9;
        var items = new List<byte[]>();
        byte[] Item(byte type, byte tag) { var b = new byte[0x43]; b[0x2E] = type; b[0] = tag; return b; }
        var bundle = Item(0x49, 1);
        bundle[0x39] = 2;
        items.AddRange([bundle, Item(5, 2), Item(5, 3), Item(0, 4), Item(0x2D, 5), Item(0x3A, 6), Item(0, 7)]);
        var c = PodSotsbImport.Import(who, [.. items.SelectMany(x => x)], new byte[20], dropBundles: true);
        Assert.Equal(5, c.Record[0xAD]);
        Assert.Equal(9, c.Record[0x139]);
        Assert.Equal([5, 6, 7], c.Items.Select(x => (int)x[0]));
        Assert.Equal(2, c.Items[0][0x32]);
        Assert.Equal(0x59, c.Items[1][0x3D]);
        Assert.Equal(2, c.Effects.Count);
    }

    /// <summary>Players' report POD-B6: the program loses a bundle's scrolls; the port brings them singly.</summary>
    [Fact]
    public void A_bundles_scrolls_come_along_singly()
    {
        byte[] Item(byte type, byte tag, byte spell = 0)
        {
            var b = new byte[0x43];
            (b[0x2E], b[0], b[0x3C], b[0x2A], b[0x2F]) = (type, tag, spell, 0x77, 102);
            return b;
        }
        var bundle = Item(0x49, 1);
        bundle[0x39] = 3;
        var stf = new[] { Item(5, 2), bundle, Item(0x27, 3, 9), Item(0x28, 4, 10), Item(0x27, 5, 11), Item(5, 6) }.SelectMany(x => x).ToArray();
        var c = PodSotsbImport.Import(new byte[PodSotsbImport.SotsbSize], stf, null);
        Assert.Equal([2, 3, 4, 5, 6], c.Items.Select(x => (int)x[0]));
        Assert.Equal([0, 9, 10, 11, 0], c.Items.Select(x => (int)x[0x3C]));
        Assert.All(c.Items, x => Assert.True(x.Length == PodSotsbImport.ItemSize && x[0x2A] == 0));
        // a file cut off inside the bundle brings the whole scrolls it holds
        Assert.Equal([2, 3], PodSotsbImport.Import(new byte[PodSotsbImport.SotsbSize], stf[..(3 * 0x43 + 20)], null).Items.Select(x => (int)x[0]));
    }
}
