using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's own party opcode handlers (PARTYSTR, CHKPARTY, PSURPRISE, ROB, DAMAGE, SPELL; tpov_0050) and DAMAGE's hit
/// routine (tpov_007d:210d with tpov_0151:2953) run under emulation (<c>tools/scripts/sotsb_party_oracle.py</c>, private
/// fixture <c>sotsb/program-v1.30/party.json</c>, docs/re/sotsb-party.md) on made-up 439-byte parties, replayed through
/// the VM: the same writes, records, removed items, hits (member, damage), DS:67F5 and generator state.
/// </summary>
public class SotsbPartyProgramTests
{
    private const int Rec = 0x1B7;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "party.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/party.json";
        }
    }

    /// <summary>Pointer fields the oracle fills with its own addresses: items 0x161, effects 0xFB, next 0x19D.</summary>
    private static bool Pointer(int i) => i is >= 0x161 and < 0x165 or >= 0xFB and < 0xFF or >= 0x19D and < 0x1A1;

    [OracleFact]
    public void Party_handlers_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var opcodes = doc.RootElement.GetProperty("opcodes");
        var fails = new List<string>();
        var counts = new Dictionary<string, int>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            string op = c.GetProperty("op").GetString()!;
            counts[op] = counts.GetValueOrDefault(op) + 1;
            try
            {
                if (op == "APPLY")
                    CheckApply(c, fails, n);
                else
                    Check(c, op, (byte)opcodes.GetProperty(op).GetInt32(), fails, n);
            }
            catch (Exception ex)
            {
                fails.Add($"case {n} {op}: {ex.GetType().Name} {ex.Message}");
            }
        }
        Assert.True(n >= 140 && counts.Count == 7, $"only {n} cases");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    private static EclParty Party(JsonElement c, out List<List<(int Weight, int Readied)>> items)
    {
        var party = new EclParty();
        items = c.TryGetProperty("items", out var its)
            ? its.EnumerateArray().Select(a => a.EnumerateArray().Select(w => (w[0].GetInt32(), w[1].GetInt32())).ToList()).ToList()
            : [];
        var effects = c.TryGetProperty("effects", out var efs)
            ? efs.EnumerateArray().Select(a => a.EnumerateArray().Select(e => (byte)e.GetInt32()).ToList()).ToList()
            : [];
        int k = 0;
        foreach (var hex in c.GetProperty("members").EnumerateArray())
        {
            var m = new EclCharacter(Convert.FromHexString(hex.GetString()!), Rec);
            if (k < items.Count)
                foreach (var (w, readied) in items[k])
                {
                    var it = new byte[0x3F];
                    it[0x37] = (byte)w;
                    it[0x38] = (byte)(w >> 8);
                    it[0x34] = (byte)readied;
                    m.Items.Add(it);
                }
            if (k < effects.Count)
                foreach (var e in effects[k])
                    m.Effects.Add([e, 0, 0, 0, 0, 0, 0, 0, 0]);
            party.Members.Add(m);
            k++;
        }
        while (items.Count < party.Members.Count)
            items.Add([]);
        party.CurrentIndex = c.GetProperty("current").GetInt32();
        return party;
    }

    private static void Check(JsonElement c, string op, byte opcode, List<string> fails, int n)
    {
        var party = Party(c, out var items);
        var values = c.TryGetProperty("values", out var vs) ? vs.EnumerateArray().Select(v => v.GetInt32()).ToArray() : [];
        var operands = c.GetProperty("operands").EnumerateArray()
            .Select((o, i) => o[0].GetInt32() == 1 ? Mem(o[1].GetInt32()) : values[i] > 0xFF ? Imm16(values[i]) : Imm8(values[i])).ToArray();
        var rig = VmRig.Of(new EclAsm().Op(opcode, operands), null, mem => mem.Party = party, EclProfiles.Sotsb13);
        int size = c.TryGetProperty("size", out var sz) ? sz.GetInt32() : party.Members.Count;
        rig.Memory.Write(0x7F3E, (ushort)size);
        for (int a = 0x4B10; a < 0x4B14; a++)
            rig.Memory.Write((ushort)a, 0xBEEF);
        var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
        rig.Host.Rng = rng;
        var hits = new List<(int, int)>();
        rig.Vm.PartyRules.Damaged += r => hits.Add((party.Members.IndexOf(r.Target), r.Damage));
        var statusBefore = party.Members.Select(m => m[0x1A6]).ToList();
        rig.Vm.Step();

        string id = $"case {n} {op} [{string.Join(",", values)}]";
        var writes = c.GetProperty("writes").EnumerateArray().Select(w => (w[0].GetInt32(), w[1].GetInt32())).ToList();
        // CHKPARTY's race test (0x72) writes stack residue as its average (the third write): not compared.
        bool residue = op == "CHKPARTY" && (ushort)(values[0] - 0x7C00) == 0x72;
        var written = writes.Select(w => w.Item1).ToHashSet();
        for (int i = 0; i < writes.Count; i++)
        {
            var (a, v) = writes[i];
            if (residue && i == 2)
            {
                if (rig[a] != 0xBEEF)
                    fails.Add($"{id}: ${a:X4} written ({rig[a]}), the engine leaves the residue destination alone");
                continue;
            }
            if (rig[a] != v)
                fails.Add($"{id}: ${a:X4} = {rig[a]}, program {v}");
        }
        for (int a = 0x4B10; a < 0x4B14; a++)
            if (!written.Contains(a) && rig[a] != 0xBEEF)
                fails.Add($"{id}: ${a:X4} written ({rig[a]}), the program writes nothing there");
        // The program's hit routine is entered (and logged) for a status 6 / 7 creature too; it returns at once.
        var expHits = c.GetProperty("hits").EnumerateArray().Select(h => (h[0].GetInt32(), h[1].GetInt32()))
            .Where(h => h.Item1 < 0 || statusBefore[h.Item1] is not (6 or 7)).ToList();
        if (!expHits.SequenceEqual(hits))
            fails.Add($"{id}: hits {string.Join(" ", hits)}, program {string.Join(" ", expHits)}");
        if (op == "DAMAGE" && rig.Vm.LeaveArea != (c.GetProperty("killed").GetInt32() != 0))
            fails.Add($"{id}: DS:67F5 {rig.Vm.LeaveArea}, program {c.GetProperty("killed").GetInt32()}");
        if (rng.Seed != c.GetProperty("seed_after").GetUInt32())
            fails.Add($"{id}: generator {rng.Seed:X8}, program {c.GetProperty("seed_after").GetUInt32():X8}");
        int cur = c.GetProperty("current_after").GetInt32();
        if (party.CurrentIndex != cur)
            fails.Add($"{id}: current {party.CurrentIndex}, program {cur}");
        var dropped = c.GetProperty("drops").EnumerateArray().Select(d => (d[0].GetInt32(), d[1].GetInt32())).ToHashSet();
        int k = 0;
        foreach (var hex in c.GetProperty("after").EnumerateArray())
        {
            var m = party.Members[k];
            var want = items[k].Where((_, j) => !dropped.Contains((k, j))).Select(x => x.Weight).ToList();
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

    private static void CheckApply(JsonElement c, List<string> fails, int n)
    {
        var party = Party(c, out _);
        var memory = new EclMemory(profile: EclProfiles.Sotsb13) { Party = party };
        var rules = new EclPartyRules(memory, _ => 0);
        var m = party.Members[0];
        var before = (byte[])m.Record.Clone();
        int damage = c.GetProperty("damage").GetInt32();
        rules.Apply(m, damage);
        var after = Convert.FromHexString(c.GetProperty("after")[0].GetString()!);
        foreach (int i in new[] { 0x1A6, 0x1A7, 0x1B5 })
            if (after[i] != m.Record[i])
                fails.Add($"case {n} APPLY status {before[0x1A6]} hp {before[0x1B5]} damage {damage}: record 0x{i:X3} = {m.Record[i]}, program {after[i]}");
    }
}
