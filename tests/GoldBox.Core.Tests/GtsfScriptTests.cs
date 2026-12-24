using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>Gateway's script host rules on synthetic scripts (read from the program, docs/re/gtsf-scripts.md).</summary>
public class GtsfScriptTests
{
    private sealed class Runner : ICombatRunner
    {
        public List<string> Calls { get; } = [];
        public bool HasVault { get; init; }
        public void Fight(EncounterState state) => Calls.Add("fight");
        public void Loot(EncounterState state, AfterCombatOutcome outcome) => Calls.Add("loot");
        public void PartyDestroyed(EncounterState state) { }
        public void Shop(EncounterState state) => Calls.Add("shop");
        public void Temple(EncounterState state) => Calls.Add("temple");
        public bool GtsfVault(EncounterState state)
        {
            if (HasVault)
                Calls.Add("vault");
            return HasVault;
        }
    }

    private static (EclVm Vm, ScriptedEclHost Host) Vm(EclAsm asm, EclProfile? profile = null, int members = 2)
    {
        var m = new EclMemory(profile: profile ?? EclProfiles.Gtsf12);
        var host = new ScriptedEclHost();
        var vm = new EclVm(m, host);
        vm.LoadScriptBlock(asm.Op(EclOpcodes.Exit).Build(), 1, 2);
        m.Party = Party(members);
        return (vm, host);
    }

    private static EclParty Party(int members)
    {
        var p = new EclParty();
        for (int i = 0; i < members; i++)
        {
            var c = new EclCharacter(new byte[0x1A6], 0x1A6, CreatureLayout.Cotab);
            c[0x196] = 1;
            c.HpMax = c.Hp = 50;
            p.Members.Add(c);
        }
        p.CurrentIndex = 0;
        return p;
    }

    private static EclAsm Asm() => new(0x8000);

    [Theory]
    [InlineData(1, 1, 1, "vault")]
    [InlineData(0, 1, 1, "shop")]
    [InlineData(2, 0, 1, "temple")]
    [InlineData(0, 0, 0, "")]
    public void Combat_without_monsters_picks_the_venue(int vault, int shop, int temple, string want)
    {
        var (vm, inner) = Vm(Asm());
        var m = vm.Memory;
        var runner = new Runner { HasVault = true };
        var host = new EncounterHost(m, inner, new ScriptedEncounterUi(), runner);
        m.Write(0x4CFC, (ushort)vault);
        m.Write(0x7F6C, (ushort)shop);
        m.Write(0x7EE2, (ushort)temple);
        host.Combat();
        Assert.Equal(want, string.Join(",", runner.Calls.Where(c => c != "loot")));
        Assert.Equal(vault == 1 ? 0 : vault, m.Read(0x4CFC));
        Assert.Equal(want == "shop" ? 0 : shop, m.Read(0x7F6C)); // only the flag of the venue taken is cleared
        Assert.Equal(want == "temple" ? 0 : temple, m.Read(0x7EE2));
        Assert.DoesNotContain(EncounterHost.GtsfVaultMissing, host.Diagnostics);
        Assert.Equal(4, m.GameMode);
    }

    [Fact]
    public void A_runner_without_a_vault_is_reported()
    {
        var (vm, inner) = Vm(Asm());
        var host = new EncounterHost(vm.Memory, inner, new ScriptedEncounterUi(), new Runner());
        vm.Memory.Write(0x4CFC, 1);
        host.Combat();
        Assert.Contains(EncounterHost.GtsfVaultMissing, host.Diagnostics);
    }

    [Theory]
    [InlineData(0x83, 3)] // the script's own distance
    [InlineData(1, 1)]
    public void The_fight_distance_keeps_a_scripts_own(int cell, int want)
    {
        var (vm, inner) = Vm(Asm());
        var host = new EncounterHost(vm.Memory, inner, new ScriptedEncounterUi(), new Runner());
        host.State.MonstersLoaded = true;
        vm.Memory.Write(0x7EC1, (ushort)cell);
        host.Combat();
        Assert.Equal(want, vm.Memory.Read(0x7EC1));
    }

    [Fact]
    public void Call_0809_waits_and_clears_the_text_window()
    {
        var (vm, host) = Vm(Asm().Op(EclOpcodes.Call, Mem(0x0809)));
        vm.RunVector(0, 10);
        Assert.Equal(2, host.Calls.Count(c => c.Contains("HorizontalMenu") || c == "ClearTextWindow"));
    }

    [Theory]
    [InlineData(10, "Sound 10")]
    [InlineData(0x83, "Music 3")]
    public void Call_b200_plays_the_number_of_03de(int value, string want)
    {
        var (vm, host) = Vm(Asm().Op(EclOpcodes.Save, Imm8(value), Mem(0x03DE)).Op(EclOpcodes.Call, Mem(0xB200)));
        vm.RunVector(0, 10);
        Assert.Contains(want, host.Calls);
    }

    [Fact]
    public void Program_8_lets_the_script_go_on_where_curse_halts()
    {
        foreach (var (profile, ended) in new[] { (EclProfiles.Gtsf12, false), (EclProfiles.Cotab13, true) })
        {
            var (vm, _) = Vm(Asm().Op(EclOpcodes.Program, Imm8(8)).Op(EclOpcodes.Save, Imm8(5), Mem(0x7A10)), profile);
            vm.RunVector(0, 10);
            Assert.Equal((ended, ended ? 0 : 5), (vm.GameEnded, vm.Memory.Read(0x7A10)));
        }
    }

    [Fact]
    public void Damage_with_the_dice_counts_high_bit_hits_the_current_character()
    {
        // save form, no save asked for the party: the attack form with a sure hit (t = 255) on 4 members, the third current
        var (vm, host) = Vm(Asm().Op(EclOpcodes.Damage, Imm8(3), Imm8(0x81), Imm8(1), Imm8(4), Imm8(255)), members: 4);
        vm.Memory.Party!.CurrentIndex = 2;
        vm.Memory.Write(0x7F3E, 4);
        host.RandomFallback = new Random(5);
        vm.RunVector(0, 10);
        Assert.All([0, 1, 3], i => Assert.Equal(50, vm.Memory.Party.Members[i].Hp));
        Assert.True(vm.Memory.Party.Members[2].Hp is 35 or 40 or 45, $"{vm.Memory.Party.Members[2].Hp}"); // 1d1 + 4 a hit
    }

    [Fact]
    public void The_facing_has_two_addresses_and_4be6_changes_no_mode()
    {
        var (vm, _) = Vm(Asm());
        var m = vm.Memory;
        m.GameMode = 4;
        m.Write(0x03B2, 7);
        Assert.Equal((6, 3, 3), (m.Position.Facing, m.Read(0x03B2), m.Read(0xC04D)));
        m.Write(0x4BE6, 0);
        Assert.Equal(4, m.GameMode);
    }

    [Fact]
    public void Loadfiles_loads_the_map_whatever_4be6_holds()
    {
        var (vm, host) = Vm(Asm().Op(EclOpcodes.LoadFiles, Imm8(12), Imm8(255), Imm8(1)));
        vm.Memory.Write(0x4BE6, 0);
        vm.RunVector(0, 10);
        Assert.Equal(12, vm.Memory.Read(0x4BC5));
        Assert.Contains(host.Calls, c => c.StartsWith("LoadMap 12"));
        Assert.DoesNotContain("LoadOutdoorPicture", host.Calls);
    }

    [Fact]
    public void The_profile_names_every_call_and_program_id_the_scripts_use()
    {
        var g = EclProfiles.Gtsf12;
        Assert.Equal([0x0809, 0x080C, 0x080F, 0x2E10, 0x6803, 0x8000, 0x8001, 0xB200, 0xC01A, 0xC01E], g.CallIds.Keys.Order().Select(k => (int)k));
        Assert.Equal([0, 3, 6, 8, 9, 0x11, 0x12], g.ProgramIds.Keys.Order().Select(k => (int)k));
        Assert.Contains((ushort)0xC018, EclProfiles.Cotab13.CallIds.Keys);
    }

    [GtsfFact]
    public void The_shipped_scripts_use_known_ids_only()
    {
        var g = EclProfiles.Gtsf12;
        var game = GtsfData.Open();
        var unknown = new List<string>();
        int calls = 0;
        foreach (var (id, block) in game.EclFiles().SelectMany(f => f.File.Entries.Select(e => ((int)e.Id, f.File.Block(e.Id)!))))
            foreach (var i in new EclAnalysis(block, g).Instructions.Values.Where(i => i.Op is EclOpcodes.Call or EclOpcodes.Program))
            {
                calls++;
                ushort v = i.Operands[0].Word ?? i.Operands[0].Lo;
                if (!(i.Op == EclOpcodes.Call ? g.CallIds : g.ProgramIds).ContainsKey(v))
                    unknown.Add($"{id}: {i.Op:X2} {v:X4}");
            }
        Assert.True(calls > 700, $"{calls}");
        Assert.Empty(unknown);
    }

    /// <summary>Every vector of every shipped script, headless with random answers and a step budget: no fault, no unhandled opcode.</summary>
    [GtsfFact]
    public void Every_vector_runs_headless_without_faults()
    {
        var game = GtsfData.Open();
        var source = new Blocks(game);
        var bad = new List<string>();
        int runs = 0;
        foreach (var (disk, file) in game.EclFiles())
            foreach (var e in file.Entries)
                for (int v = 0; v < 5; v++)
                {
                    var m = new EclMemory(profile: EclProfiles.Gtsf12) { Disk = (byte)disk };
                    var party = Party(6);
                    foreach (var c in party.Members)
                        c[0x109] = 3;
                    m.Party = party;
                    m.Write(0x7F3E, 6);
                    var vm = new EclVm(m, new ScriptedEclHost { AnswerFallback = new Random(v), RandomFallback = new Random(v) }) { Scripts = source };
                    vm.LoadScript(e.Id, disk);
                    var r = vm.RunVector(v, 3000);
                    runs++;
                    if (r.Reason is EclStopReason.Fault or EclStopReason.UnhandledOpcode)
                        bad.Add($"ECL{disk} block {e.Id} vector {v}: {r.Reason} {r.Message}");
                }
        Assert.Equal(26 * 5, runs);
        Assert.True(bad.Count == 0, string.Join("\n", bad));
    }

    private sealed class Blocks(GtsfGameDirectory game) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int id) => game.EclFiles().Select(f => f.File.Block((byte)id)).FirstOrDefault(b => b is not null);
    }
}
