using System.Security.Cryptography;
using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Picture loading against the program: <c>tools/scripts/por_picture_oracle.py</c> runs v1.3's picture block read
/// (START 0x4751, decode 0x48E5, see-through mask 0x4640, the old picture's release 0x6BD5) over every picture block of
/// the game copy, the 8X8D tile-block loader (GAME.OVR 0x32270) and the wall-set loader (0x2F6FF) in EGA, the DAX read
/// served from the game copy (private fixture <c>program-v1.3/picture_load.json</c>: header numbers and hashes of the
/// decoded planes and mask). Here the same bytes are built from GoldBox.Data's decoder (<see cref="DaxPicture"/>), the
/// tiles <see cref="PorViewArt"/> puts in its symbol blocks and its wall buffer: plane d of a pixel is bit d of its
/// EGA index, and with the mask flag a pixel of the see-through colour sets its mask bit and is 0 in the planes.
/// </summary>
public class PictureLoadProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "por", "program-v1.3", "picture_load.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/por/program-v1.3/picture_load.json";
            else if (!PorData.Present)
                Skip = PorData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(FixturePath!)).RootElement);

    private static string Hash(byte[] b) => Convert.ToHexStringLower(SHA1.HashData(b))[..16];

    /// <summary>The program's EGA record body for items of <paramref name="w8"/> × 8 by <paramref name="h"/> indices.</summary>
    private static (byte[] Data, byte[]? Mask) Planes(IReadOnlyList<byte[]> items, int w8, int h, int colour, bool mask)
    {
        int groups = items.Count * h * w8;
        var data = new byte[groups * 4];
        var m = mask ? new byte[groups] : null;
        int g = 0;
        foreach (var px in items)
            for (int p = 0; p < h * w8; p++, g++)
            {
                byte mb = 0;
                for (int i = 0; i < 8; i++)
                {
                    int v = px[p * 8 + i], bit = 0x80 >> i;
                    if (v == colour)
                        mb |= (byte)bit;
                    for (int d = 0; d < 4; d++)
                        if ((v & 1 << d) != 0)
                            data[g * 4 + d] |= (byte)bit;
                }
                if (m is not null)
                {
                    m[g] = mb;
                    for (int d = 0; d < 4; d++)
                        data[g * 4 + d] &= (byte)~mb;
                }
            }
        return (data, m);
    }

    private static void CheckBody(JsonElement pic, IReadOnlyList<byte[]> items, int w8, int h, int colour, bool mask, string where)
    {
        Assert.True(pic.GetProperty("n").GetInt32() == items.Count, $"{where}: items");
        Assert.True(pic.GetProperty("h").GetInt32() == h && pic.GetProperty("w").GetInt32() == w8, $"{where}: size");
        Assert.True(pic.GetProperty("size").GetInt32() == h * w8 * 4, $"{where}: item bytes");
        var (data, m) = Planes(items, w8, h, colour, mask);
        Assert.True(pic.GetProperty("data").GetString() == Hash(data), $"{where}: planes differ");
        Assert.True(pic.TryGetProperty("mask", out var pm) == mask, $"{where}: mask allocated");
        if (m is not null)
            Assert.True(pm.GetString() == Hash(m), $"{where}: mask differs");
    }

    private static bool Fatal(JsonElement log) =>
        log.EnumerateArray().Any(e => e[0].GetString() == "fatal");

    private static List<byte[]> TileItems(byte[] tiles) =>
        [.. Enumerable.Range(0, tiles.Length / 64).Select(i => tiles.AsSpan(i * 64, 64).ToArray())];

    [OracleFact]
    public void Every_picture_block_decodes_as_the_program_decodes_it()
    {
        var dir = PorData.Open();
        var files = new Dictionary<string, DaxFile>();
        int n = 0, missing = 0;
        foreach (var r in Root.Value.GetProperty("blocks").EnumerateArray())
        {
            string file = r.GetProperty("file").GetString()!;
            int id = r.GetProperty("block").GetInt32(), colour = r.GetProperty("colour").GetInt32();
            bool flag = r.GetProperty("flag").GetInt32() != 0;
            if (!files.TryGetValue(file, out var dax))
                files[file] = dax = DaxFile.Open(dir.Find(file + ".DAX")!);
            string where = $"{file} {id} colour {colour} flag {flag}";
            var block = dax.Block(id);
            var pic = r.GetProperty("pic");
            if (block is null)
            {
                Assert.True(pic.ValueKind == JsonValueKind.Null, $"{where}: the program kept a picture");
                missing++;
                continue;
            }
            var p = DaxPicture.Decode(block);
            Assert.True(pic.GetProperty("x").GetInt32() == p.X && pic.GetProperty("y").GetInt32() == p.Y, $"{where}: x / y");
            Assert.True(pic.GetProperty("cga").GetString() == Convert.ToHexStringLower(p.Cga), $"{where}: CGA map");
            CheckBody(pic, p.Items, p.Width / 8, p.Height, colour, flag, where);
            n++;
        }
        Assert.True(n > 1700 && missing > 10, $"{n} reads, {missing} missing");
    }

    [OracleFact]
    public void The_tile_block_loader_fills_the_symbol_blocks_PorViewArt_fills()
    {
        var dir = PorData.Open();
        int n = 0, fatal = 0, refused = 0;
        foreach (var r in Root.Value.GetProperty("tiles").EnumerateArray())
        {
            int disk = r.GetProperty("disk").GetInt32(), id = r.GetProperty("block").GetInt32(), sym = r.GetProperty("symbol").GetInt32();
            string where = $"8X8D{disk} {id} into {sym}";
            var pics = r.GetProperty("pics").EnumerateArray().ToList();
            if (sym >= SymbolSet.Blocks)
            {
                // the set test at the unit's CS:0000 (0..4): nothing read; the engine has five blocks only
                Assert.True(r.GetProperty("log").GetArrayLength() == 0 && pics.All(p => p.ValueKind == JsonValueKind.Null), where);
                refused++;
                continue;
            }
            byte[] tiles;
            try
            {
                tiles = PorViewArt.Tiles(dir, $"8X8D{disk}", id, PorArtChoice.Dos, null);
            }
            catch (FormatException)
            {
                Assert.True(Fatal(r.GetProperty("log")) && pics[sym].ValueKind == JsonValueKind.Null, $"{where}: not fatal");
                fatal++;
                continue;
            }
            Assert.False(Fatal(r.GetProperty("log")), where);
            CheckBody(pics[sym], TileItems(tiles), 1, 8, IndexedFrame.MaskColour, true, where);
            n++;
        }
        Assert.True(n > 40 && fatal >= 8 && refused >= 24, $"{n} loads, {fatal} fatal, {refused} refused");
    }

    [OracleFact]
    public void The_wall_set_loader_fills_the_slots_PorViewArt_fills()
    {
        var dir = PorData.Open();
        int n = 0, fatal = 0, refused = 0;
        foreach (var d in Root.Value.GetProperty("walls").EnumerateArray())
        {
            int disk = d.GetProperty("disk").GetInt32();
            var art = PorViewArt.Load(dir);
            art.WallCache.Zero(); // the oracle's memory starts zeroed
            foreach (var c in d.GetProperty("calls").EnumerateArray())
            {
                int slot = c.GetProperty("slot").GetInt32(), set = c.GetProperty("set").GetInt32();
                string where = $"WALLDEF{disk} {set} into slot {slot}";
                var log = c.GetProperty("log");
                if (slot is < 1 or > WallBuffer.Slots)
                {
                    Assert.True(log.GetArrayLength() == 0, $"{where}: not refused");
                    refused++;
                }
                else
                {
                    int diags = art.Diagnostics.Count;
                    bool threw = false;
                    try
                    {
                        art.LoadWallSet(disk, slot, set);
                    }
                    catch (FormatException)
                    {
                        threw = true; // a record that does not fit from this slot
                    }
                    bool engineFatal = threw || art.Diagnostics.Count > diags; // missing record: logged, slot kept
                    Assert.True(Fatal(log) == engineFatal, $"{where}: fatal {Fatal(log)}, engine {engineFatal}");
                    if (engineFatal)
                        fatal++;
                    else
                        n++;
                }
                Assert.True(c.GetProperty("walls").GetString() == Hash(art.Walls.Data.ToArray()), $"{where}: wall buffer differs");
                CheckCache(c.GetProperty("cells"), art.WallCache, where);
                var pics = c.GetProperty("pics").EnumerateArray().ToList();
                for (int s = 1; s <= WallBuffer.Slots; s++)
                {
                    var tiles = new List<byte[]>();
                    for (int i = 0; i < art.Symbols.Capacity(s) && art.Symbols.Tile(art.Symbols.Bases[s] + i) is { Length: > 0 } t; i++)
                        tiles.Add(t.ToArray());
                    if (tiles.Count == 0)
                        Assert.True(pics[s].ValueKind == JsonValueKind.Null, $"{where}: symbol block {s} filled in the program only");
                    else
                        CheckBody(pics[s], tiles, 1, 8, IndexedFrame.MaskColour, true, $"{where}, symbol block {s}");
                }
            }
        }
        Assert.True(n > 90 && fatal >= 8 && refused >= 16, $"{n} loads, {fatal} fatal, {refused} refused");
    }

    /// <summary>The cells DS:6AAE..6ABD (slots 0..3: set word, slot word) the program left against <see cref="WallSetCache"/>.</summary>
    private static void CheckCache(JsonElement cells, WallSetCache cache, string where)
    {
        var w = cells.EnumerateArray().Select(x => x.GetInt32()).ToArray();
        for (int s = 1; s <= WallBuffer.Slots; s++)
            Assert.True(w[2 * s] == cache.Set(s) && w[2 * s + 1] == cache.Slot(s),
                $"{where}: slot {s} cache {w[2 * s]:X4}/{w[2 * s + 1]:X4} in the program, {cache.Set(s):X4}/{cache.Slot(s):X4} here");
    }

    private static readonly string? CachePath = FindCache();

    private static string? FindCache()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "por", "program-v1.3", "wall_cache.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class CacheFactAttribute : FactAttribute
    {
        public CacheFactAttribute()
        {
            if (CachePath is null)
                Skip = "needs the private fixture tests/fixtures-private/por/program-v1.3/wall_cache.json";
            else if (!PorData.Present)
                Skip = PorData.SkipReason;
        }
    }

    /// <summary>
    /// The wall-set cache against the program (<c>tools/scripts/por_wallcache_oracle.py</c>, fixture
    /// <c>wall_cache.json</c>): 0x2F6FF on 250 random (slot, set) calls per disk, its cells DS:6AAE..6ABD after each
    /// against <see cref="PorViewArt.WallCache"/> after the same <see cref="PorViewArt.LoadWallSet"/>, and the save's
    /// $4AFA–$4AFF (the copy 0x1FE70) as <see cref="WallSetCache.WriteTo"/> writes them. A multi-block set leaves its
    /// later slots 0xFFFF (the Client wrote the slot number into every slot it had loaded before s64).
    /// </summary>
    [CacheFact]
    public void The_wall_set_cache_follows_the_loader_0x2F6FF()
    {
        var dir = PorData.Open();
        var root = JsonDocument.Parse(File.ReadAllText(CachePath!)).RootElement;
        int n = 0, ffff = 0;
        foreach (var d in root.GetProperty("walls").EnumerateArray())
        {
            int disk = d.GetProperty("disk").GetInt32();
            var art = PorViewArt.Load(dir);
            art.WallCache.Zero();
            foreach (var c in d.GetProperty("calls").EnumerateArray())
            {
                int slot = c.GetProperty("slot").GetInt32(), set = c.GetProperty("set").GetInt32();
                string where = $"WALLDEF{disk} call {n}: {set} into slot {slot}";
                if (slot is >= 1 and <= WallBuffer.Slots)
                {
                    int diags = art.Diagnostics.Count;
                    bool threw = false;
                    try
                    {
                        art.LoadWallSet(disk, slot, set);
                    }
                    catch (FormatException)
                    {
                        threw = true;
                    }
                    Assert.True(c.GetProperty("fatal").GetBoolean() == (threw || art.Diagnostics.Count > diags), $"{where}: fatal differs");
                }
                var cells = c.GetProperty("cells");
                CheckCache(cells, art.WallCache, where);
                var w = cells.EnumerateArray().Select(x => x.GetInt32()).ToArray();
                var m = new GoldBox.Core.Ecl.EclMemory();
                art.WallCache.WriteTo(m);
                for (int k = 0; k < WallBuffer.Slots; k++)
                    Assert.True(m.Read((ushort)(0x4AFA + k)) == w[2 * k + 2] && m.Read((ushort)(0x4AFD + k)) == w[2 * k + 3], $"{where}: save cell {k}");
                if (w[2..].Contains(0xFFFF))
                    ffff++;
                n++;
            }
        }
        Assert.True(n >= 2000 && ffff > 100, $"{n} calls, {ffff} with a 0xFFFF slot");
    }

    /// <summary>The start-up's cache (0xE926–0xE963) and LOADPIECES 255 (handler 0x19BA): both words 0xFFFF.</summary>
    [Fact]
    public void The_wall_set_cache_starts_as_the_program_and_255_sets_0xFFFF()
    {
        var cache = new WallSetCache();
        var m = new GoldBox.Core.Ecl.EclMemory();
        cache.WriteTo(m);
        Assert.Equal([0, 0xFFFF, 0xFFFF, 1, 0xFFFF, 0xFFFF], Enumerable.Range(0x4AFA, 6).Select(a => (int)m.Read((ushort)a)));
        cache.Loaded(2, 21, 2);
        cache.Emptied(1);
        cache.Loaded(3, 10, 1);
        cache.WriteTo(m);
        Assert.Equal([0xFFFF, 21, 0, 0xFFFF, 2, 3], Enumerable.Range(0x4AFA, 6).Select(a => (int)m.Read((ushort)a)));
    }
}
