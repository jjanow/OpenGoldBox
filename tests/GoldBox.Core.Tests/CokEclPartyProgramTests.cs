using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's party handlers (PARTYSTR, CHKPARTY, PSURPRISE, ROB, DAMAGE, SPELL, DESTROY ITEMS, ADD EP; tpov_003e) run under emulation
/// (<c>tools/scripts/cok_ecl_party_oracle.py</c>, private fixture program-v1.2/party.json) replayed through the VM.
/// </summary>
public class CokEclPartyProgramTests
{
    private const int Rec = 0x199;

    private static bool Pointer(int i) => i is >= 0x143 and < 0x147 or >= 0x17F and < 0x183;

    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "party.json");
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
                Skip = "needs the private fixture cok/program-v1.2/party.json";
        }
    }

    [OracleFact]
    public void Party_handlers_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var opcodes = doc.RootElement.GetProperty("opcodes");
        var fails = new List<string>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            string op = c.GetProperty("op").GetString()!;
            try
            {
                Check(c, op, (byte)opcodes.GetProperty(op).GetInt32(), fails, n);
            }
            catch (Exception ex)
            {
                fails.Add($"case {n} {op}: {ex.GetType().Name} {ex.Message}");
            }
        }
        Assert.True(n >= 100, $"only {n} cases");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    /// <summary>Script block 80 at 8869: CHKPARTY [$7D1B] is the slowest member's movement (original bug fixed: the
    /// program writes nothing for that selector, so the escape always failed).</summary>
    [Fact]
    public void The_movement_cell_selects_the_movement_byte()
    {
        var party = new EclParty();
        foreach (byte move in new byte[] { 12, 9, 15 })
        {
            var b = new byte[Rec];
            b[0x198] = move;
            party.Members.Add(new EclCharacter(b, Rec, CreatureLayout.Cok));
        }
        var rig = VmRig.Of(new EclAsm().Op(0x1E, Mem(0x7D1B), Imm16(12), Mem(0x7F79), Mem(0x7F7A), Mem(0x7F7B), Mem(0x7F7C)),
            null, mem => mem.Party = party, EclProfiles.Cok12);
        rig.Memory.Write(0x7F79, 1);
        rig.Vm.Step();
        Assert.Equal((9, 15, 12, 0), (rig[0x7F79], rig[0x7F7A], rig[0x7F7B], rig[0x7F7C]));
    }

    private static void Check(JsonElement c, string op, byte opcode, List<string> fails, int n)
    {
        var party = new EclParty();
        var original = new List<List<byte[]>>(); // each member's items before the opcode (the oracle numbers them so)
        var itemsProp = c.GetProperty("items");
        var effectsProp = c.GetProperty("effects");
        int k = 0;
        foreach (var hex in c.GetProperty("members").EnumerateArray())
        {
            var m = new EclCharacter(Convert.FromHexString(hex.GetString()!), Rec, CreatureLayout.Cok);
            original.Add(m.Items);
            var memberItems = itemsProp[k].EnumerateArray();
            foreach (var triple in memberItems)
            {
                var arr = triple.EnumerateArray().ToArray();
                int type = arr[0].GetInt32();
                int readied = arr[1].GetInt32();
                int weight = arr[2].GetInt32();
                var it = new byte[0x3F];
                it[0x2E] = (byte)type;
                it[0x34] = (byte)readied;
                it[0x37] = (byte)weight;
                it[0x38] = (byte)(weight >> 8);
                m.Items.Add(it);
            }
            var memberEffects = effectsProp[k].EnumerateArray();
            foreach (var idEl in memberEffects)
            {
                int eid = idEl.GetInt32();
                m.Effects.Add(new byte[] { (byte)eid, 0, 0, 0, 0, 0, 0, 0, 0 });
            }
            original[k] = [.. m.Items];
            party.Members.Add(m);
            k++;
        }
        party.CurrentIndex = c.GetProperty("current").GetInt32();

        var values = c.GetProperty("values").EnumerateArray().Select(v => v.GetInt32()).ToArray();
        var operands = c.GetProperty("operands").EnumerateArray()
            .Select((o, i) => o[0].GetInt32() == 1 ? Mem(o[1].GetInt32()) : Imm16(values[i]))
            .ToArray();

        var rig = VmRig.Of(new EclAsm().Op(opcode, operands), null, mem => mem.Party = party, EclProfiles.Cok12);
        rig.Memory.Write(0x7F3E, (ushort)party.Members.Count);
        for (int a = 0x4B10; a < 0x4B14; a++)
            rig.Memory.Write((ushort)a, 0xBEEF);

        var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
        rig.Host.Rng = rng;
        var answers = new Queue<int>(c.GetProperty("answers").EnumerateArray().Select(a => a.GetInt32()));
        var calls = new List<string>();
        rig.Vm.CokRules.MovementSelectorFixed = false; // the program ignores $7D1B (an original bug, fixed in play)
        rig.Vm.CokRules.ToHit = (m, t) => { calls.Add($"hit {party.Members.IndexOf(m)} {t}"); return answers.Dequeue() != 0; };
        rig.Vm.CokRules.Save = (m, type, bonus) => { calls.Add($"save {party.Members.IndexOf(m)} {bonus} {type}"); return answers.Dequeue() != 0; };
        var unreadies = new List<(int, int)>();
        rig.Vm.CokRules.Unready = (m, it) => unreadies.Add((party.Members.IndexOf(m), original[party.Members.IndexOf(m)].IndexOf(it)));
        var recalcs = new List<int>();
        rig.Vm.CokRules.Recalc = m => recalcs.Add(party.Members.IndexOf(m));

        var hits = new List<(int, int)>();
        rig.Vm.PartyRules.Damaged += r => hits.Add((party.Members.IndexOf(r.Target), r.Damage));

        rig.Vm.Step();

        string id = $"case {n} {op} [{string.Join(",", values)}]";

        var writes = c.GetProperty("writes").EnumerateArray().Select(w => (w[0].GetInt32(), w[1].GetInt32())).ToList();
        var written = writes.Select(w => w.Item1).ToHashSet();
        foreach (var (a, v) in writes)
            if (rig[a] != v)
                fails.Add($"{id}: ${a:X4} = {rig[a]}, program {v}");
        for (int a = 0x4B10; a < 0x4B14; a++)
            if (!written.Contains(a) && rig[a] != 0xBEEF)
                fails.Add($"{id}: ${a:X4} written ({rig[a]}), the program writes nothing there");

        var expHits = c.GetProperty("hits").EnumerateArray().Select(h => (h[0].GetInt32(), h[1].GetInt32())).ToList();
        if (!expHits.SequenceEqual(hits))
            fails.Add($"{id}: hits {string.Join(" ", hits)}, program {string.Join(" ", expHits)}");

        var expCalls = c.GetProperty("calls").EnumerateArray()
            .Select(arr => string.Join(" ", arr.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.String ? e.GetString()! : e.GetInt32().ToString())))
            .ToList();
        if (!expCalls.SequenceEqual(calls))
            fails.Add($"{id}: calls {string.Join("|", calls)}, program {string.Join("|", expCalls)}");

        var expUnreadies = c.GetProperty("unreadies").EnumerateArray()
            .Select(a => (a[0].GetInt32(), a[1].GetInt32()))
            .ToList();
        if (!expUnreadies.SequenceEqual(unreadies))
            fails.Add($"{id}: unreadies {string.Join(";", unreadies)}, program {string.Join(";", expUnreadies)}");

        var expRecalcs = c.GetProperty("recalcs").EnumerateArray().Select(a => a.GetInt32()).ToList();
        if (!expRecalcs.SequenceEqual(recalcs))
            fails.Add($"{id}: recalcs {string.Join(",", recalcs)}, program {string.Join(",", expRecalcs)}");

        if (rng.Seed != c.GetProperty("seed_after").GetUInt32())
            fails.Add($"{id}: generator {rng.Seed:X8}, program {c.GetProperty("seed_after").GetUInt32():X8}");
        int cur = c.GetProperty("current_after").GetInt32();
        if (party.CurrentIndex != cur)
            fails.Add($"{id}: current {party.CurrentIndex}, program {cur}");
        var dropped = c.GetProperty("drops").EnumerateArray().Select(d => (d[0].GetInt32(), d[1].GetInt32())).ToHashSet();
        k = 0;
        foreach (var hex in c.GetProperty("after").EnumerateArray())
        {
            var m = party.Members[k];
            var want = itemsProp[k].EnumerateArray().Select(t => t[2].GetInt32()).Where((_, j) => !dropped.Contains((k, j))).ToList();
            var have = m.Items.Select(it => it[0x37] | it[0x38] << 8).ToList();
            if (!want.SequenceEqual(have))
                fails.Add($"{id}: member {k} items {string.Join(",", have)}, program {string.Join(",", want)}");
            if (op != "DAMAGE")
            {
                var after = Convert.FromHexString(hex.GetString()!);
                for (int i = 0; i < Rec; i++)
                    if (!Pointer(i) && after[i] != m.Record[i])
                    {
                        fails.Add($"{id}: member {k} record 0x{i:X3} = {m.Record[i]}, program {after[i]}");
                        break;
                    }
            }
            k++;
        }
    }

    [Fact]
    public void Add_ep_with_no_levels_adds_nothing()
    {
        var party = new EclParty();
        var record = new byte[0x199];
        var m = new EclCharacter(record, 0x199, CreatureLayout.Cok);
        m.Record[0x189] = 1;
        party.Members.Add(m);
        party.CurrentIndex = 0;

        var rig = VmRig.Of(new EclAsm().Op(0x41, Imm8(0), Imm16(500)), null, mem => mem.Party = party, EclProfiles.Cok12);
        rig.Memory.Write(0x7F3E, 1);
        rig.Vm.Step();

        for (int i = 0x116; i <= 0x119; i++)
            Assert.Equal(0, m.Record[i]);
    }
}
