using System.Globalization;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's VM memory (<see cref="EclMemory"/>'s PoD model, docs/re/pod-ecl.md section 1) against the program's reader
/// <c>tpov_0055:0929</c> and writer <c>tpov_0055:0766</c> run under unicorn (tools/scripts/pod_vm_memory_oracle.py; private
/// fixture tests/fixtures-private/pod/program-v1.10/vm_memory.json): every case's read value, or a write's changed
/// bytes of the global area, record and script, the program bytes after it, and the routines it called, in order.
/// </summary>
public class PodVmMemoryOracleTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "vm_memory.json");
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
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/vm_memory.json";
        }
    }

    private static readonly string[] ProgKeys = ["A9F2", "A9F3", "A9F4", "A9F5", "A9F6", "A9F7", "A9F8", "880C", "880D", "C589"];

    private static int GetProg(EclMemory m, string k) => k switch
    {
        "A9F2" => m.PodA9F2,
        "A9F3" => m.Position.X,
        "A9F4" => m.Position.Y,
        "A9F5" => m.Position.Facing,
        "A9F6" => m.Position.WallAhead,
        "A9F7" => m.Position.EventByte,
        "A9F8" => m.PodWallSet,
        "880C" => m.GameMode,
        "880D" => m.PreviousGameMode,
        "C589" => m.PodMoved,
        _ => throw new ArgumentException(k),
    };

    private static void SetProg(EclMemory m, string k, int v)
    {
        switch (k)
        {
            case "A9F2": m.PodA9F2 = (byte)v; break;
            case "A9F3": m.Position.X = (byte)v; break;
            case "A9F4": m.Position.Y = (byte)v; break;
            case "A9F5": m.Position.Facing = (byte)v; break;
            case "A9F6": m.Position.WallAhead = (byte)v; break;
            case "A9F7": m.Position.EventByte = (byte)v; break;
            case "A9F8": m.PodWallSet = (ushort)v; break;
            case "880C": m.GameMode = (byte)v; break;
            case "880D": m.PreviousGameMode = (byte)v; break;
            case "C589": m.PodMoved = (byte)v; break;
            default: throw new ArgumentException(k);
        }
    }

    private static (EclMemory Memory, List<string> Calls) Setup(JsonElement baseState, JsonElement c)
    {
        var m = new EclMemory(profile: EclProfiles.Pod110);
        Convert.FromHexString(baseState.GetProperty("global").GetString()!).CopyTo(m.PodGlobals);
        Convert.FromHexString(baseState.GetProperty("script").GetString()!).CopyTo(m.ScriptArea);
        var party = new EclParty();
        party.Members.Add(new EclCharacter(Convert.FromHexString(baseState.GetProperty("record").GetString()!), 0x1FE));
        party.Members.Add(new EclCharacter(null, 0x1FE));
        party.Members.Add(new EclCharacter(null, 0x1FE));
        party.CurrentIndex = 0;
        m.Party = party;
        foreach (var k in ProgKeys)
            SetProg(m, k, baseState.GetProperty("prog").GetProperty(k).GetInt32());
        if (c.TryGetProperty("state", out var st))
            foreach (var p in st.EnumerateObject())
            {
                if (p.Name.StartsWith('g'))
                    m.PodGlobals[int.Parse(p.Name[1..], NumberStyles.HexNumber)] = (byte)p.Value.GetInt32();
                else
                    SetProg(m, p.Name, p.Value.GetInt32());
            }
        if (c.TryGetProperty("effects", out var fx))
        {
            int i = 0;
            foreach (var e in fx.EnumerateArray())
            {
                if (e.GetInt32() != 0)
                    party.Members[i].Effects.Add([5, 0, 0, 0, 0, 0, 0, 0, 0]);
                i++;
            }
        }
        var calls = new List<string>();
        m.PodRoutine += (name, args) => calls.Add(string.Join(",", [name, .. args.Select(a => a.ToString(CultureInfo.InvariantCulture))]));
        return (m, calls);
    }

    private static Dictionary<string, (int, int)> Diff(byte[] before, ReadOnlySpan<byte> after)
    {
        var d = new Dictionary<string, (int, int)>();
        for (int i = 0; i < before.Length; i++)
            if (before[i] != after[i])
                d[i.ToString("x", CultureInfo.InvariantCulture)] = (before[i], after[i]);
        return d;
    }

    private static Dictionary<string, (int, int)> Expected(JsonElement e) =>
        e.EnumerateObject().ToDictionary(p => p.Name, p => (p.Value[0].GetInt32(), p.Value[1].GetInt32()));

    [OracleFact]
    public void Every_reader_and_writer_case_matches_the_program()
    {
        var root = JsonDocument.Parse(File.ReadAllText(FixturePath!)).RootElement;
        var baseState = root.GetProperty("base");
        var failures = new List<string>();
        int n = 0;
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (m, calls) = Setup(baseState, c);
            ushort addr = (ushort)c.GetProperty("addr").GetInt32();
            byte type = (byte)c.GetProperty("type").GetInt32();
            string id = $"{c.GetProperty("op").GetString()} ${addr:X4} type {type:X2}";
            if (c.GetProperty("op").GetString() == "read")
            {
                int v = m.ReadTyped(addr, type);
                if (v != c.GetProperty("value").GetInt32())
                    failures.Add($"{id}: {v}, program {c.GetProperty("value").GetInt32()}");
            }
            else
            {
                var g0 = m.PodGlobals.ToArray();
                var r0 = m.Party!.Members[0].Record.ToArray();
                var s0 = m.ScriptArea.ToArray();
                m.WriteTyped(addr, (ushort)c.GetProperty("value").GetInt32(), type);
                foreach (var (name, before, after) in new[]
                         {
                             ("global", g0, m.PodGlobals.ToArray()), ("record", r0, m.Party.Members[0].Record),
                             ("script", s0, m.ScriptArea.ToArray()),
                         })
                {
                    var got = Diff(before, after);
                    var want = Expected(c.GetProperty(name));
                    // Wide HP (docs/re/wide-hp.md): a word above 255 written to current HP is kept whole (the record byte
                    // holds 255); the program keeps its low byte. The rest of the case is compared as recorded.
                    if (name == "record" && c.GetProperty("value").GetInt32() is var hpWord and > 0xFF
                        && want.TryGetValue("1fc", out var hpCell) && m.Party.Members[0].HasWideHp)
                    {
                        if (m.Party.Members[0].Hp != hpWord)
                            failures.Add($"{id} = {hpWord}: wide HP {m.Party.Members[0].Hp}");
                        want["1fc"] = (hpCell.Item1, 0xFF);
                    }
                    if (got.Count != want.Count || got.Any(kv => !want.TryGetValue(kv.Key, out var w) || w != kv.Value))
                        failures.Add($"{id} = {c.GetProperty("value").GetInt32()}: {name} " +
                                     $"[{string.Join(" ", got.Select(kv => $"{kv.Key}:{kv.Value}"))}] program " +
                                     $"[{string.Join(" ", want.Select(kv => $"{kv.Key}:{kv.Value}"))}]");
                }
                foreach (var k in ProgKeys)
                    if (GetProg(m, k) != c.GetProperty("prog").GetProperty(k).GetInt32())
                        failures.Add($"{id}: DS:{k} {GetProg(m, k)}, program {c.GetProperty("prog").GetProperty(k).GetInt32()}");
            }
            var wantCalls = c.GetProperty("calls").EnumerateArray()
                .Select(a => string.Join(",", a.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Number
                    ? x.GetInt32().ToString(CultureInfo.InvariantCulture) : x.GetString())))
                .ToList();
            if (!wantCalls.SequenceEqual(calls))
                failures.Add($"{id}: calls [{string.Join("; ", calls)}], program [{string.Join("; ", wantCalls)}]");
        }
        Assert.Equal(1250, n);
        Assert.True(failures.Count == 0, $"{failures.Count} mismatches:\n" + string.Join("\n", failures.Take(30)));
    }
}
