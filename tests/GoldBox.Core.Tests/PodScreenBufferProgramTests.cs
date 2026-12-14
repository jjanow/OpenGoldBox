using System.Text.Json;
using GoldBox.Core.Explore;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's screen grab <c>root:28f4</c>, put <c>root:2b1b</c> and flush <c>root:2d2d</c> in VGA
/// (<see cref="PodScreenBuffer"/>) against the program (<c>tools/scripts/pod_screen_buffer_oracle.py</c>, private
/// fixture <c>screen-buffer.json</c>; the 64 KB VGA segment rebuilt from each case's xorshift seed).
/// </summary>
public sealed class PodScreenBufferProgramTests
{
    private static JsonElement? Oracle()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "screen-buffer.json");
            if (File.Exists(p))
                return JsonDocument.Parse(File.ReadAllText(p)).RootElement;
        }
        return null;
    }

    private static IEnumerable<JsonElement> Cases(string key) =>
        Oracle() is { } o ? o.GetProperty(key).EnumerateArray() : [];

    private static byte[] Vram(uint seed)
    {
        uint x = seed == 0 ? 1 : seed;
        var v = new byte[0x10000];
        for (int i = 0; i < v.Length; i++)
        {
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            v[i] = (byte)x;
        }
        return v;
    }

    private static List<(int, byte)> Changes(byte[] before, byte[] after)
    {
        var r = new List<(int, byte)>();
        for (int i = 0; i < after.Length; i++)
            if (after[i] != before[i])
                r.Add((i, after[i]));
        return r;
    }

    private static List<(int, byte)> Want(JsonElement c) =>
        c.GetProperty("out").EnumerateArray().Select(e => (e[0].GetInt32(), (byte)e[1].GetInt32())).ToList();

    [PodFact]
    public void The_grab_is_root_28f4s()
    {
        int n = 0;
        foreach (var c in Cases("grabs"))
        {
            n++;
            var v = Vram(c.GetProperty("seed").GetUInt32());
            int rows = c.GetProperty("rows").GetInt32(), groups = c.GetProperty("groups").GetInt32();
            var data = new byte[rows * groups * 8];
            PodScreenBuffer.Grab(v, c.GetProperty("column").GetInt32(), c.GetProperty("row").GetInt32(), data, rows, groups);
            Assert.Equal(c.GetProperty("out").GetString(), Convert.ToHexString(data).ToLowerInvariant());
        }
        Assert.True(n == 0 || n == 100);
    }

    [PodFact]
    public void The_put_is_root_2b1bs()
    {
        foreach (var c in Cases("puts"))
        {
            var v = Vram(c.GetProperty("seed").GetUInt32());
            var before = v.ToArray();
            int rows = c.GetProperty("rows").GetInt32(), groups = c.GetProperty("groups").GetInt32();
            PodScreenBuffer.Put(v, c.GetProperty("column").GetInt32(), c.GetProperty("row").GetInt32(),
                Convert.FromHexString(c.GetProperty("data").GetString()!), rows, groups);
            Assert.Equal(Want(c), Changes(before, v));
        }
    }

    [PodFact]
    public void The_flush_is_root_2d2ds()
    {
        int n = 0;
        foreach (var c in Cases("flushes"))
        {
            n++;
            var v = Vram(c.GetProperty("seed").GetUInt32());
            var before = v.ToArray();
            byte[] Bytes(string k) => c.GetProperty(k).EnumerateArray().Select(e => (byte)e.GetInt32()).ToArray();
            ushort[] Words(string k) => c.GetProperty(k).EnumerateArray().Select(e => (ushort)e.GetInt32()).ToArray();
            var dirty = Bytes("dirty");
            ushort[] startX = Words("startX"), from = Words("frm"), to = Words("to");
            PodScreenBuffer.Flush(v, Convert.FromHexString(c.GetProperty("buffer").GetString()!), dirty, startX, from, to);
            Assert.Equal(Want(c), Changes(before, v));
            Assert.Equal(Bytes("dirtyAfter"), dirty);
            Assert.Equal(Words("startXAfter"), startX);
            Assert.Equal(Words("fromAfter"), from);
            Assert.Equal(Words("toAfter"), to);
        }
        Assert.True(n == 0 || n == 25);
    }
}
