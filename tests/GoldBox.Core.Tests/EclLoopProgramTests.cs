using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The ECL VM's top against the program itself: the private fixture <c>program-v1.3/ecl_loop.json.gz</c>
/// (<c>tools/scripts/por_ecl_oracle.py</c>). (1) The dispatcher 0x3C73 for every opcode 0..255 with the handlers
/// trapped: <see cref="EclOpcodes.Por13"/> must have a row exactly for the opcodes with a handler, opcodes sharing a
/// handler must share their operand shape, and with no handler the PC stays (<see cref="UnhandledOpcodeMode.Hang"/>).
/// (2) CHKPARTY's helper 0x211D (the VM writer run): the four writes of <see cref="EclOpcodes.ChkParty"/>'s case
/// (min, max, average zero-extended, "any" sign-extended) through <see cref="EclMemory.Write"/>. (3) The run loop 0x3EB7
/// over every vector of every shipped script and made-up byte runs, with the program's control-flow, compare,
/// arithmetic, RANDOM, SAVE, table and EXIT handlers run and the rest stopping the run: <see cref="EclVm.RunFrom"/> one
/// pass at a time must fetch the same PC and opcode with the same previous opcode (DS:6F7E), stop at the same place
/// (EXIT's stop flag, DS:49FF as <see cref="EclVm.ExternalStop"/>), and leave the same VM zones, script area, flags,
/// record, position, disk byte and RandSeed.
/// </summary>
public class EclLoopProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "ecl_loop.json.gz") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/ecl_loop.json.gz";
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() =>
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        return JsonDocument.Parse(gz);
    });

    private static int I(JsonElement k, string name) => k.GetProperty(name).GetInt32();
    private static int[] Ints(JsonElement k, string name) => k.GetProperty(name).EnumerateArray().Select(v => v.GetInt32()).ToArray();

    [OracleFact]
    public void Dispatcher_maps_the_opcodes_as_the_program()
    {
        var fails = new List<string>();
        var groups = new Dictionary<int, List<byte>>();
        foreach (var c in Doc.Value.RootElement.GetProperty("dispatch").EnumerateArray())
        {
            byte op = (byte)I(c, "op");
            var h = c.GetProperty("handler");
            bool handled = h.ValueKind != JsonValueKind.Null;
            if (handled != EclOpcodes.Por13.IsHandled(op))
                fails.Add($"op {op:X2}: program {(handled ? "has" : "has no")} handler");
            if (handled)
                (groups.TryGetValue(h.GetInt32(), out var g) ? g : groups[h.GetInt32()] = []).Add(op);
            if (I(c, "pc") != 0x9A00)
                fails.Add($"op {op:X2}: the dispatcher moved the PC");
        }
        foreach (var (h, ops) in groups)
        {
            var shapes = ops.Select(o => EclOpcodes.Get(o)!).Select(i => (i.FixedCount, i.Variadic)).Distinct().ToList();
            if (shapes.Count != 1)
                fails.Add($"handler {h:X4} ({string.Join(",", ops.Select(o => o.ToString("X2")))}): operand shapes differ");
        }
        Assert.Equal(61, groups.Values.Sum(g => g.Count));
        Assert.Equal(49, groups.Count);
        // An opcode with no handler: the program's dispatcher returns with the PC on the byte, the VM (Hang) the same.
        var m = new EclMemory(new EclVmPolicy { UnhandledOpcode = UnhandledOpcodeMode.Hang });
        var vm = new EclVm(m, new ScriptedEclHost());
        m.ScriptArea[0x20] = 0x3E;
        vm.RunFrom(0x9920, 1);
        Assert.Equal(0x9920, vm.Pc);
        Assert.True(fails.Count == 0, string.Join("\n", fails));
    }

    private static EclMemory Memory(JsonElement k, out EclCharacter rec, EclVmPolicy? policy = null)
    {
        var m = new EclMemory(policy);
        var z = k.GetProperty("zones");
        Fill(m.Cells4900, z.GetProperty("4900"));
        Fill(m.Cells6B00, z.GetProperty("6B00"));
        Fill(m.Cells9700, z.GetProperty("9700"));
        rec = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!));
        m.Party = new EclParty();
        m.Party.Members.Add(rec);
        m.Party.SetCurrent(rec);
        m.Disk = (byte)I(k, "disk");
        var pos = Ints(k, "pos");
        (m.Position.X, m.Position.Y, m.Position.Facing) = ((byte)pos[0], (byte)pos[1], (byte)pos[2]);
        return m;
    }

    private static void Fill(Span<ushort> cells, JsonElement sparse)
    {
        cells.Clear();
        foreach (var p in sparse.EnumerateArray())
            cells[p[0].GetInt32()] = (ushort)p[1].GetInt32();
    }

    private static void Compare(List<string> fails, string where, EclMemory m, EclCharacter rec, JsonElement k)
    {
        var a = k.GetProperty("after");
        foreach (var (name, cells) in new[] { ("4900", m.Cells4900.ToArray()), ("6B00", m.Cells6B00.ToArray()), ("9700", m.Cells9700.ToArray()) })
        {
            var want = new ushort[cells.Length];
            Fill(want, a.GetProperty(name));
            for (int i = 0; i < cells.Length; i++)
                if (cells[i] != want[i])
                {
                    fails.Add($"{where}: ${(name == "4900" ? 0x4900 : name == "6B00" ? 0x6B00 : 0x9700) + i:X4} = {cells[i]} vs {want[i]}");
                    break;
                }
        }
        if (!rec.Record.AsSpan(0, 0x11D).SequenceEqual(Convert.FromHexString(k.GetProperty("recordAfter").GetString()!)))
            fails.Add($"{where}: record");
        var pos = Ints(k, "posAfter");
        if ((m.Position.X, m.Position.Y, m.Position.Facing) != (pos[0], pos[1], pos[2]))
            fails.Add($"{where}: position {(m.Position.X, m.Position.Y, m.Position.Facing)} vs {string.Join(",", pos)}");
        if (m.Disk != I(k, "diskAfter"))
            fails.Add($"{where}: disk {m.Disk} vs {I(k, "diskAfter")}");
    }

    [OracleFact]
    public void Chkparty_helper_writes_as_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Doc.Value.RootElement.GetProperty("chkparty").EnumerateArray())
        {
            var m = Memory(k, out var rec);
            var d = Ints(k, "dsts");
            var v = Ints(k, "values");
            // EclVm's CHKPARTY case: the four results written in order (0x211D: three bytes zero-extended, the fourth
            // sign-extended).
            var r = new EclPartyCheck((ushort)v[0], (ushort)v[1], (ushort)v[2], (ushort)(short)(sbyte)v[3]);
            m.Write((ushort)d[0], r.Min);
            m.Write((ushort)d[1], r.Max);
            m.Write((ushort)d[2], r.Average);
            m.Write((ushort)d[3], r.Any);
            Compare(fails, $"chk {n} [{string.Join(",", d.Select(x => x.ToString("X4")))}]", m, rec, k);
            n++;
        }
        Assert.Equal(400, n);
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(30)));
    }

    [OracleFact]
    public void Run_loop_matches_the_program()
    {
        var root = Doc.Value.RootElement;
        var real = root.GetProperty("real").EnumerateArray().Select(e => e.GetInt32()).ToHashSet();
        var handler = new Dictionary<int, int>();
        foreach (var c in root.GetProperty("dispatch").EnumerateArray())
            if (c.GetProperty("handler").ValueKind == JsonValueKind.Number)
                handler[I(c, "op")] = c.GetProperty("handler").GetInt32();
        var blocks = root.GetProperty("blocks");
        var fails = new List<string>();
        int n = 0, passes = 0, exits = 0, hosts = 0, kills = 0;
        foreach (var k in root.GetProperty("runs").EnumerateArray())
        {
            string where = $"run {n} {k.GetProperty("script").GetString()} v{I(k, "vector")}";
            var m = Memory(k, out var rec, new EclVmPolicy { UnhandledOpcode = UnhandledOpcodeMode.Hang });
            byte[] block = k.GetProperty("script").GetString() == "made-up"
                ? [0x88, 0x13, .. Convert.FromHexString(k.GetProperty("code").GetString()!)]
                : Convert.FromHexString(blocks.GetProperty(k.GetProperty("script").GetString()!).GetString()!);
            m.LoadScriptBlock(block);
            var host = new ScriptedEclHost { Rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32()) };
            var vm = new EclVm(m, host) { Opcode = (byte)I(k, "prevOp") };
            var f = Ints(k, "flags");
            for (int i = 0; i < 6; i++)
                vm.Flags[i] = f[i] != 0;
            if (k.TryGetProperty("deadBefore", out var db) && db.GetInt32() != 0)
                vm.ExternalStop = true;
            ushort pc = (ushort)I(k, "pc");
            int pass = 0;
            bool stopped = false;
            foreach (var entry in k.GetProperty("log").EnumerateArray())
            {
                if (entry[0].ValueKind == JsonValueKind.String)
                {
                    string tag = entry[0].GetString()!;
                    if (tag == "kill")
                    {
                        // DS:49FF set before this pass: the loop ends without a fetch
                        vm.ExternalStop = true;
                        if (vm.RunFrom(pc, 1).Reason != EclStopReason.ExternalStop)
                            fails.Add($"{where}: no stop on DS:49FF");
                        kills++;
                    }
                    else if (tag == "host")
                    {
                        byte op = m.ScriptArea[pc - 0x9900];
                        if (!handler.TryGetValue(op, out var h) || h != entry[1].GetInt32())
                            fails.Add($"{where}: host handler {entry[1]} at {pc:X4}");
                        hosts++;
                    }
                    stopped = true;
                    break;
                }
                int wpc = entry[0].GetInt32(), wop = entry[1].GetInt32(), wprev = entry[2].GetInt32();
                byte cop = m.ScriptArea[pc - 0x9900];
                if (pc != wpc || cop != wop || vm.Opcode != wprev)
                {
                    fails.Add($"{where} pass {pass}: pc/op/prev {pc:X4} {cop:X2} {vm.Opcode:X2} vs {wpc:X4} {wop:X2} {wprev:X2}");
                    stopped = true;
                    break;
                }
                if (handler.TryGetValue(cop, out var hh) && !real.Contains(hh))
                    continue; // the next log entry is the trapped handler
                var r = vm.RunFrom(pc, 1);
                pass++;
                passes++;
                pc = vm.Pc;
                if (r.Reason is not EclStopReason.Budget)
                {
                    if (r.Reason is not (EclStopReason.Exit or EclStopReason.NewScript))
                        fails.Add($"{where} pass {pass}: Core stopped ({r.Reason} {r.Message})");
                    exits++;
                    stopped = true;
                    break;
                }
            }
            if (!stopped && k.GetProperty("log").GetArrayLength() > 0 && vm.ExternalStop)
                kills++;
            if (I(k, "pcAfter") != pc)
                fails.Add($"{where}: PC after {pc:X4} vs {I(k, "pcAfter"):X4}");
            var fa = Ints(k, "flagsAfter");
            for (int i = 0; i < 6; i++)
                if (vm.Flags[i] != (fa[i] != 0))
                {
                    fails.Add($"{where}: flag {i}");
                    break;
                }
            Compare(fails, where, m, rec, k);
            var want = block.AsSpan(2).ToArray();
            foreach (var p in k.GetProperty("scriptDiff").EnumerateArray())
                want[p[0].GetInt32()] = (byte)p[1].GetInt32();
            for (int i = 0; i < want.Length && i < m.ScriptArea.Length; i++)
                if (m.ScriptArea[i] != want[i])
                {
                    fails.Add($"{where}: script byte ${0x9900 + i:X4}");
                    break;
                }
            if (host.Rng!.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{where}: RandSeed");
            n++;
        }
        Assert.True(n >= 600 && passes > 5000 && exits > 100 && hosts > 200 && kills > 50, $"{n} runs, {passes} passes, {exits} exits, {hosts} host stops, {kills} kills");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(40)));
    }
}
