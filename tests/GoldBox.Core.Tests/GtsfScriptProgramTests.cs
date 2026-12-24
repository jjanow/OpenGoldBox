using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// Gateway's script handlers against the program itself: the private fixture <c>gtsf/script-oracle.json</c>
/// (<c>tools/scripts/gtsf_script_oracle.py</c>, docs/re/gtsf-scripts.md) holds made-up parties run through <c>tpov_0040</c>'s FINDITEM,
/// DESTROYITEMS, ADDEP, LOADMON, SPELL and PROGRAM 0x12, the coin change <c>tpov_00cb:0000</c>, the compare
/// <c>tpov_0053:1b39</c> and the $7C00 view's reader and writer.
/// </summary>
public class GtsfScriptProgramTests
{
    private static readonly Lazy<List<JsonElement>> Cases = new(() =>
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "gtsf", "script-oracle.json");
            if (!File.Exists(p))
                continue;
            using var doc = JsonDocument.Parse(File.ReadAllText(p));
            return doc.RootElement.GetProperty("cases").EnumerateArray().Select(e => e.Clone()).ToList();
        }
        throw new FileNotFoundException("tests/fixtures-private/gtsf/script-oracle.json");
    });

    private static byte[] Record(JsonElement e)
    {
        var b = new byte[0x1A6];
        foreach (var p in e.EnumerateArray())
            b[p[0].GetInt32()] = (byte)p[1].GetInt32();
        return b;
    }

    private static string Changes(byte[] a, byte[] b) =>
        string.Join(" ", Enumerable.Range(0, a.Length).Where(i => a[i] != b[i]).Select(i => $"{i}:{b[i]}"));

    private static string Want(JsonElement e) => string.Join(" ", e.EnumerateArray().Select(p => $"{p[0].GetInt32()}:{p[1].GetInt32()}"));

    private static int[] Ints(JsonElement e) => [.. e.EnumerateArray().Select(x => x.GetInt32())];

    private sealed class Rig
    {
        public EclMemory Memory { get; } = new(profile: EclProfiles.Gtsf12);
        public ScriptedEclHost Host { get; } = new();
        public EclVm Vm { get; }
        public List<byte[]> Before { get; } = [];
        public List<EclCharacter> Recalculated { get; } = [];

        public Rig(JsonElement k, EclAsm asm)
        {
            Vm = new EclVm(Memory, Host) { CotabStatRecalc = Recalculated.Add };
            Vm.LoadScriptBlock(asm.Op(EclOpcodes.Exit).Build(), 1, 2);
            var party = new EclParty();
            var items = k.GetProperty("items");
            foreach (var r in k.GetProperty("records").EnumerateArray())
            {
                Before.Add(Record(r));
                var c = new EclCharacter((byte[])Before[^1].Clone(), 0x1A6, CreatureLayout.Cotab);
                foreach (var it in items[Before.Count - 1].EnumerateArray())
                {
                    var b = new byte[0x3F];
                    for (int i = 0; i < 4; i++)
                        b[0x2E + i] = (byte)it[i].GetInt32();
                    c.Items.Add(b);
                }
                party.Members.Add(c);
            }
            party.CurrentIndex = k.GetProperty("current").GetInt32();
            Memory.Party = party;
        }

        public string After() => string.Join(" | ", Before.Select((b, i) => Changes(b, Memory.Party!.Members[i].Record)));
        public int[] Flags() => [.. Vm.Flags.Select(f => f ? 1 : 0)];
        public void Run() => Assert.Equal(EclStopReason.Exit, Vm.RunVector(0, 100).Reason);
    }

    private static EclAsm Asm() => new(0x8000);

    private static string WantAfter(JsonElement k) => string.Join(" | ", k.GetProperty("after").EnumerateArray().Select(Want));

    private static void Each(string kind, Action<JsonElement> check)
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Cases.Value.Where(c => c.GetProperty("kind").GetString() == kind))
        {
            n++;
            try { check(k); }
            catch (Exception e) when (e is Xunit.Sdk.XunitException or EclVmFault) { fails.Add($"{kind} {n}: {e.Message}"); }
        }
        Assert.True(n >= 50, $"only {n} cases of {kind}");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(6)));
    }

    [GtsfFact]
    public void Finditem_and_destroyitems_match_the_program()
    {
        foreach (var (kind, op) in new[] { ("find", EclOpcodes.FindItem), ("destroy", EclOpcodes.DestroyItems) })
            Each(kind, k =>
            {
                var o = Ints(k.GetProperty("ops"));
                var rig = new Rig(k, Asm().Op(op, Imm8(o[0]), Imm8(o[1]), Imm8(o[2]), Imm8(o[3])));
                var all = rig.Memory.Party!.Members.Select(m => m.Items.ToList()).ToList();
                rig.Run();
                Assert.Equal(k.GetProperty("left").EnumerateArray().Select(l => string.Join(",", Ints(l))),
                    rig.Memory.Party.Members.Select((m, i) => string.Join(",", m.Items.Select(it => all[i].IndexOf(it)))));
                Assert.Equal(Ints(k.GetProperty("recalc")), rig.Recalculated.Select(c => rig.Memory.Party.Members.IndexOf(c)));
                if (kind == "find")
                    Assert.Equal(Ints(k.GetProperty("flags")), rig.Flags());
            });
    }

    [GtsfFact]
    public void Addep_matches_the_program() => Each("addep", k =>
    {
        var o = Ints(k.GetProperty("ops"));
        var rig = new Rig(k, Asm().Op(EclOpcodes.AddEp, Imm16(o[0]), Imm16(o[1])));
        rig.Run();
        Assert.Equal(WantAfter(k), rig.After());
    });

    [GtsfFact]
    public void Spell_matches_the_program() => Each("spell", k =>
    {
        var rig = new Rig(k, Asm().Op(EclOpcodes.Spell, Imm8(Ints(k.GetProperty("ops"))[0]), Mem(0x7A10), Mem(0x7A11)));
        rig.Run();
        Assert.Equal(Ints(k.GetProperty("stored")), new int[] { rig.Memory.Read(0x7A10), rig.Memory.Read(0x7A11) });
    });

    [GtsfFact]
    public void The_coin_change_matches_the_program()
    {
        Each("coins", k =>
        {
            foreach (var asm in new[] { Asm().Op(EclOpcodes.Call, Mem(0x080F)), Asm().Op(EclOpcodes.Program, Imm8(6)) })
            {
                var rig = new Rig(k, asm);
                rig.Run();
                Assert.Equal(WantAfter(k), rig.After());
            }
        });
    }

    [GtsfFact]
    public void Program_18_matches_the_program() => Each("heal", k =>
    {
        var rig = new Rig(k, Asm().Op(EclOpcodes.Program, Imm8(0x12)));
        rig.Run();
        Assert.Equal(WantAfter(k), rig.After());
        Assert.Equal(Ints(k.GetProperty("flags")), rig.Flags());
    });

    /// <summary>CALL $080C's flags: the program's compare of (answer, 1), here for every (first, second) pair of 0..2.</summary>
    [GtsfFact]
    public void The_yes_no_calls_flags_match_the_program() => Each("compare", k =>
    {
        var o = Ints(k.GetProperty("ops"));
        if (o[1] != 1 || o[0] > 1)
            return;
        var rig = new Rig(k, Asm().Op(EclOpcodes.Call, Mem(0x080C)));
        rig.Host.MenuChoices.Enqueue((ushort)o[0]);
        rig.Run();
        Assert.Equal(Ints(k.GetProperty("flags")), rig.Flags());
        Assert.Equal(o[0], rig.Memory.Read(0x7F79));
    });

    [GtsfFact]
    public void The_view_reads_match_the_program() => Each("viewread", k =>
    {
        var rig = new Rig(k, Asm());
        Assert.Equal(1, k.GetProperty("handled").GetInt32());
        Assert.Equal(k.GetProperty("value").GetInt32(), rig.Memory.Read((ushort)Ints(k.GetProperty("ops"))[0]));
    });

    [GtsfFact]
    public void The_view_writes_match_the_program() => Each("viewwrite", k =>
    {
        var o = Ints(k.GetProperty("ops"));
        var rig = new Rig(k, Asm());
        rig.Memory.Write((ushort)o[0], (ushort)o[1]);
        Assert.Equal(WantAfter(k), rig.After());
        Assert.Equal(k.GetProperty("armed").GetInt32() == 1, rig.Memory.Ds84D2);
    });

    [GtsfFact]
    public void Loadmon_matches_the_program() => Each("loadmon", k =>
    {
        var rig = new Rig(k, Asm().Op(EclOpcodes.Exit));
        var monster = Record(k.GetProperty("monster"));
        var host = new EncounterHost(rig.Memory, rig.Host, new ScriptedEncounterUi(), new RecordingCombatRunner())
        {
            MonsterLoader = _ => new EclCharacter((byte[])monster.Clone(), 0x1A6, CreatureLayout.Cotab),
        };
        int level = k.GetProperty("level").GetInt32();
        rig.Memory.Write(EncounterHost.GtsfDifficultyCell, (ushort)level);
        host.LoadMonster(9, 2, 1);
        Assert.Equal(2, host.State.Monsters.Count);
        for (int i = 0; i < 2; i++)
        {
            var want = Ints(k.GetProperty("after")[i]);
            var m = host.State.Monsters[i];
            Assert.Equal(want[0], m[0xF7]);
            // The program keeps the low byte; the engine keeps the whole value (docs/re/wide-hp.md).
            bool scaled = monster[0x197] == 1 && level < 5;
            int max = scaled ? monster[0x78] * (level + 2) / 4 : monster[0x78], hp = scaled ? monster[0x1A4] * (level + 2) / 4 : monster[0x1A4];
            if (max > 255 || hp > 255)
            {
                Assert.True((max == 0 || m.HpMax == max) && (hp == 0 || m.Hp == hp));
                continue;
            }
            Assert.Equal((want[1], want[2]), (m.HpMax, m.Hp));
        }
    });
}
