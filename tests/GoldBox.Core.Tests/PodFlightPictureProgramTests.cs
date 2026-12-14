using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's flight picture DS:AEE0 (<c>root:3d50</c> / <c>:3ba2</c>, <see cref="PodCombatIcons.Compose"/>), the icon slot
/// free <c>tpov_013e:0101</c> (<see cref="PodCombatIcons.Free"/>), the flight's end clamp <c>tpov_00ec:1eb8</c>
/// (<see cref="PodFlightEnds"/>) and the burst <c>tpov_00ec:3b46</c> (<see cref="PodBurst"/>) against the program
/// (<c>tools/scripts/pod_flight_picture_oracle.py</c>, private fixture <c>flight-pictures.json</c>).
/// </summary>
public sealed class PodFlightPictureProgramTests
{
    private static JsonElement? Oracle()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "flight-pictures.json");
            if (File.Exists(p))
                return JsonDocument.Parse(File.ReadAllText(p)).RootElement;
        }
        return null;
    }

    private static IEnumerable<JsonElement> Cases(string key) =>
        Oracle() is { } o ? o.GetProperty(key).EnumerateArray() : [];

    private static byte[] Hex(JsonElement e) => e.ValueKind == JsonValueKind.Null ? [] : Convert.FromHexString(e.GetString()!);

    [PodFact]
    public void The_flight_picture_is_root_3d50s()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Cases("composes"))
        {
            n++;
            var poses = c.GetProperty("poses").EnumerateArray().Select(p => (PodMemberIcon.Picture?)new PodMemberIcon.Picture(
                Hex(p.GetProperty("data")), p.GetProperty("rows").GetInt32(), 3, (byte)p.GetProperty("seeThrough").GetInt32(),
                p.GetProperty("mask").ValueKind == JsonValueKind.Null ? null : Hex(p.GetProperty("mask")))).ToArray();
            var data = Hex(c.GetProperty("before"));
            byte[]? mask = c.GetProperty("beforeMask").ValueKind == JsonValueKind.Null ? null : Hex(c.GetProperty("beforeMask"));
            byte see = PodCombatIcons.Compose(data, mask, 576, poses);
            var o = c.GetProperty("out");
            if (!data.AsSpan().SequenceEqual(Hex(o.GetProperty("data"))))
                fails.Add($"case {n}: pixels");
            if (mask is not null && !mask.AsSpan().SequenceEqual(Hex(o.GetProperty("mask"))))
                fails.Add($"case {n}: mask");
            if (see != o.GetProperty("seeThrough").GetInt32())
                fails.Add($"case {n}: see-through {see}");
            // the scratch picture: 576 + 0x1B bytes from GetMem, freed once per mirrored item
            if (c.GetProperty("log").GetArrayLength() != 2)
                fails.Add($"case {n}: frees {c.GetProperty("log").GetArrayLength()}");
        }
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(10)));
        Assert.True(n == 0 || n == 200, $"{n}");
    }

    [PodFact]
    public void The_slot_free_is_tpov_013e_0101s()
    {
        int n = 0;
        foreach (var c in Cases("frees"))
        {
            n++;
            int slot = c.GetProperty("slot").GetInt32();
            var table = new object?[0x40];
            var have = c.GetProperty("have").EnumerateArray().Select(v => v.GetBoolean()).ToArray();
            for (int p = 0; p < 2; p++)
                table[2 * slot + p] = have[p] ? new object() : null;
            var freed = PodCombatIcons.Free(table, slot);
            var after = c.GetProperty("after").EnumerateArray().Select(v => v.GetBoolean()).ToArray();
            for (int p = 0; p < 2; p++)
                Assert.Equal(after[p], table[2 * slot + p] is not null);
            // root:36b3 frees the picture (one FreeMem each; these pictures' masks add one more)
            int pictureFrees = c.GetProperty("log").EnumerateArray().Count(e => e[1].GetInt32() == 0x1B + 576);
            Assert.Equal(pictureFrees, freed.Count);
        }
        Assert.True(n == 0 || n == 200);
    }

    [PodFact]
    public void The_flight_ends_are_kept_on_the_map_as_tpov_00ec_1eb8()
    {
        foreach (var c in Cases("clamps"))
        {
            var (x, y) = PodFlightEnds.Clamp(c.GetProperty("x").GetInt32(), c.GetProperty("y").GetInt32());
            Assert.Equal(c.GetProperty("outX").GetInt32(), x);
            Assert.Equal(c.GetProperty("outY").GetInt32(), y);
        }
    }

    private sealed class BurstLog(List<string> log) : IPodBurstHost
    {
        public void View(byte x, byte y) => log.Add($"view {x} {y} 255 8");
        public void Sound(byte sound) => log.Add($"sound {sound}");
        public void Frame(byte set, byte a, byte b, byte c) => log.Add($"frame {set} {a} {b} {c}");
        public void Draw(int column, int row, byte item) => log.Add($"draw {column} {row} {item} 1");
        public void Flush() => log.Add("flush");
    }

    [PodFact]
    public void The_burst_is_tpov_00ec_3b46s()
    {
        int n = 0, draws = 0;
        var fails = new List<string>();
        foreach (var c in Cases("bursts"))
        {
            n++;
            var log = new List<string>();
            var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
            PodBurst.Run(new BurstLog(log), rng, (byte)c.GetProperty("sound").GetInt32(), (byte)c.GetProperty("set").GetInt32(),
                (byte)c.GetProperty("rings").GetInt32(), (byte)c.GetProperty("x").GetInt32(), (byte)c.GetProperty("y").GetInt32());
            var want = c.GetProperty("log").EnumerateArray()
                .Select(e => string.Join(' ', e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetInt32().ToString())))
                .ToList();
            if (!want.SequenceEqual(log))
            {
                int i = 0;
                while (i < want.Count && i < log.Count && want[i] == log[i])
                    i++;
                fails.Add($"case {n}: at {i}: {(i < log.Count ? log[i] : "end")} != {(i < want.Count ? want[i] : "end")}");
            }
            if (rng.Seed != c.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n}: RandSeed");
            draws += log.Count(s => s.StartsWith("draw"));
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(10)));
        Assert.True(n == 0 || draws > 1000, $"draws {draws}");
    }
}
