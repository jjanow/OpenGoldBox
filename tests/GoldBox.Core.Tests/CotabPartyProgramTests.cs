using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's own party opcode handlers (PARTYSTR, CHKPARTY, PSURPRISE, ROB, DAMAGE, SPELL; tpov_003c) run under emulation
/// (<c>tools/scripts/cotab_party_oracle.py</c>, private fixture <c>program-v1.3/party.json</c>) on made-up parties,
/// replayed through the VM: the same writes, records, removed items, hits (member, damage) and generator state.
/// </summary>
public class CotabPartyProgramTests
{
    private const int Rec = 0x1A6;

    /// <summary>Pointer fields the oracle fills with its own addresses: items 0x14D, effects 0xF2, next 0x189.</summary>
    private static bool Pointer(int i) => i is >= 0x14D and < 0x151 or >= 0xF2 and < 0xF6 or >= 0x189 and < 0x18D;

    [CotabFact]
    public void Party_handlers_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(CotabData.Fixtures!, "program-v1.3", "party.json")));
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

    private static void Check(JsonElement c, string op, byte opcode, List<string> fails, int n)
    {
        var party = new EclParty();
        var items = c.GetProperty("items").EnumerateArray().Select(a => a.EnumerateArray().Select(w => w.GetInt32()).ToList()).ToList();
        int k = 0;
        foreach (var hex in c.GetProperty("members").EnumerateArray())
        {
            var m = new EclCharacter(Convert.FromHexString(hex.GetString()!), Rec) { };
            foreach (var w in items[k])
            {
                var it = new byte[0x3F];
                it[0x37] = (byte)w;
                it[0x38] = (byte)(w >> 8);
                m.Items.Add(it);
            }
            party.Members.Add(m);
            k++;
        }
        party.CurrentIndex = c.GetProperty("current").GetInt32();
        var values = c.GetProperty("values").EnumerateArray().Select(v => v.GetInt32()).ToArray();
        if (op == "CHKPARTY" && EclPartyRules.CotabViewSelectorFixed((ushort)values[0]))
            return; // the program writes nothing for a view-cell selector; the engine's fix is CotabPartyOpcodeTests'
        var operands = c.GetProperty("operands").EnumerateArray()
            .Select((o, i) => o[0].GetInt32() == 1 ? Mem(o[1].GetInt32()) : Imm8(values[i])).ToArray();
        var rig = VmRig.Of(new EclAsm().Op(opcode, operands), null, mem => mem.Party = party, EclProfiles.Cotab13);
        rig.Memory.Write(0x7F3E, (ushort)party.Members.Count);
        for (int a = 0x4B10; a < 0x4B14; a++)
            rig.Memory.Write((ushort)a, 0xBEEF);
        var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
        rig.Host.Rng = rng;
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
            var want = items[k].Where((_, j) => !dropped.Contains((k, j))).ToList();
            var have = m.Items.Select(it => it[0x37] | it[0x38] << 8).ToList();
            if (!want.SequenceEqual(have))
                fails.Add($"{id}: member {k} items {string.Join(",", have)}, program {string.Join(",", want)}");
            if (op != "DAMAGE") // the oracle logs hits without applying them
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
}
