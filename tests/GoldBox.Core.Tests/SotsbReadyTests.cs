using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's Ready / unready <c>tpov_0100:1c0f</c> (<see cref="SotsbRecalc.Ready"/>, docs/re/sotsb-save.md §2b) against
/// the program run under emulation (<c>tools/scripts/sotsb_ready_oracle.py</c>, private fixture
/// <c>sotsb/program-v1.30/ready.json</c>): +0x34 after, the message the routine shows, the item handler's calls and the
/// slot whose item "already using" names.
/// </summary>
public class SotsbReadyTests
{
    private const int Rec = 0x1B7;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "ready.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/ready.json";
        }
    }

    [OracleFact]
    public void Ready_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(File_!));
        var failures = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var ds = new byte[0x10000];
            foreach (var t in k.GetProperty("table").EnumerateObject())
                Convert.FromHexString(t.Value.GetString()!).CopyTo(ds, SotsbRecalc.ItemTable + 16 * int.Parse(t.Name));
            var recalc = new SotsbRecalc(ds);
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), Rec);
            var eq = new byte[]?[13];
            foreach (var p in k.GetProperty("equipment").EnumerateObject())
                eq[int.Parse(p.Name)] = Convert.FromHexString(p.Value.GetString()!);
            recalc.SetEquipment(c, eq);
            var item = Convert.FromHexString(k.GetProperty("item").GetString()!);
            var got = new List<string>();
            var r = recalc.Ready(c, item, (byte)k.GetProperty("context").GetInt32(),
                (_, it, removed) => got.Add($"handler {(removed ? 0 : 1)} {ReferenceEquals(it, item)}"));
            if (r.Refusal == ReadyRefusal.SlotTaken)
                got.Add($"name {(r.InTheWay is { } w ? Array.IndexOf(eq, w) : -1)}");
            if (r.Message)
                got.Add("msg " + r.Refusal switch
                {
                    ReadyRefusal.Cursed => "cursed",
                    ReadyRefusal.WrongClass => "wrongClass",
                    ReadyRefusal.SlotTaken => "alreadyUsing",
                    ReadyRefusal.HandsFull => "handsFull",
                    _ => "?",
                });
            var want = k.GetProperty("events").EnumerateArray().Select(e => e[0].GetString() switch
            {
                "handler" => $"handler {e[1].GetInt32()} {e[2].GetBoolean()}",
                "name" => $"name {e[1].GetInt32()}",
                _ => "msg " + e[1].GetString(),
            }).ToList();
            var diffs = new List<string>();
            if (item[0x34] != k.GetProperty("readied_after").GetInt32())
                diffs.Add($"+34 {item[0x34]} want {k.GetProperty("readied_after").GetInt32()}");
            if (!got.SequenceEqual(want))
                diffs.Add($"[{string.Join(", ", got)}] want [{string.Join(", ", want)}]");
            if (diffs.Count > 0)
                failures.Add($"case {n}: {string.Join("; ", diffs)}");
        }
        Assert.True(n >= 1000, "too few cases");
        Assert.True(failures.Count == 0, $"{failures.Count} of {n} cases differ:\n" + string.Join("\n", failures.Take(15)));
    }

    /// <summary>ROB's unready of a readied magic item (tpov_007d:1e78 → tpov_0100:1c0f) runs the item handler
    /// tpov_0100:1a23 the host set (EclVm.SotsbItemHandler, s157) before the item goes, on the robbed member: the
    /// program's whole-party ROB leaves DS:7D38 as it was, so it unreadies on the current character (original bug, fixed).</summary>
    [Fact]
    public void Rob_unreadies_a_magic_item_through_the_hosts_item_handler()
    {
        var cur = new EclCharacter(null, EclCharacter.SotsbRecordSize) { Name = "B" };
        var c = new EclCharacter(null, EclCharacter.SotsbRecordSize) { Name = "A" };
        var item = new byte[0x43];
        item[0x34] = 1;    // readied
        item[0x3E] = 0x81; // a magic item: the handler runs
        c.Items.Add(item);
        var party = new EclParty();
        party.Members.Add(cur);
        party.Members.Add(c);
        party.CurrentIndex = 0; // B current, A robbed
        var rig = VmRig.Of(new EclAsm().Op(EclOpcodes.Rob, Imm8(1), Imm8(0), Imm8(100)), null,
            m => m.Party = party, GoldBox.Core.Ecl.Profiles.EclProfiles.Sotsb13);
        new SotsbRecalc(new byte[0x10000]).Attach(rig.Vm);
        var calls = new List<(EclCharacter, byte[], bool)>();
        rig.Vm.SotsbItemHandler = (m, it, removed) => calls.Add((m, it, removed));
        rig.Host.RandomValues.Enqueue(0);
        rig.Vm.Step();
        Assert.Empty(c.Items);
        Assert.Same(cur, party.Current);
        var (who, what, gone) = Assert.Single(calls);
        Assert.Same(c, who);
        Assert.Same(item, what);
        Assert.True(gone);
    }
}
