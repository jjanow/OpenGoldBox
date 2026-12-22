using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Por;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>A test that needs the Death Knights game folder (GOLDBOX_DKK_DIR).</summary>
public sealed class DkkFactAttribute : FactAttribute
{
    public static readonly string? Dir = Environment.GetEnvironmentVariable("GOLDBOX_DKK_DIR") is { Length: > 0 } d && Directory.Exists(d) ? d : null;

    public DkkFactAttribute()
    {
        if (Dir is null)
            Skip = "needs GOLDBOX_DKK_DIR";
    }
}

/// <summary>
/// Death Knights of Krynn's VM (docs/re/dkk-ecl.md): byte cells, the shipped party's areas, the encounter host's own
/// opcodes, and every shipped script run headless.
/// </summary>
public class DkkProfileTests(ITestOutputHelper output)
{
    private static readonly EclProfile D = EclProfiles.Dkk110;

    [Fact]
    public void The_game_host_plays_it()
    {
        Assert.True(GoldBox.Data.Module.GameModule.Playable(D)); // s232
        var tmp = new TempFolder();
        var root = Path.Combine(tmp.Path, "dkk");
        Directory.CreateDirectory(root);
        new GoldBox.Data.Module.ModuleManifest { FormatVersion = "0.1", Id = "dkk", Vm = D.Name }.Save(root);
        Assert.Same(D, GoldBox.Data.Module.GameModule.Open(root).VmProfile);
    }

    private sealed class StopAtFight : ICombatRunner
    {
        public List<string> Venues { get; } = [];
        public void Fight(EncounterState state) => throw new EclAwaitingInput("fight");
        public void Loot(EncounterState state, AfterCombatOutcome outcome) { }
        public void PartyDestroyed(EncounterState state) { }
        public void Shop(EncounterState state) => Venues.Add("shop");
        public void Temple(EncounterState state) => Venues.Add("temple");
        public void DkkVault(EncounterState state) => Venues.Add("vault");
    }

    /// <summary>Templates whose first byte is the id (0xFF for id 9: no item) and a two-item stock list.</summary>
    private sealed class Templates(IEncounterData? inner = null) : IEncounterData
    {
        public MonsterData? Monster(int disk, int id) => inner?.Monster(disk, id);
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
        public byte[]? DkkItemTemplate(byte id)
        {
            var t = Enumerable.Repeat((byte)0xAF, 17).ToArray();
            t[0] = id == 9 ? (byte)0xFF : id;
            return t;
        }
        public string? ProgramText(string key) => key == EncounterHost.MenuQuestionKey ? "question" : null;
        public IReadOnlyList<byte> DkkShopStock(byte set) => [set, 9, 7];
    }

    private static (EclMemory Memory, EncounterHost Host, StopAtFight Combat, EclVm Vm) Build(IEncounterData? data = null)
    {
        var memory = new EclMemory(profile: D);
        var combat = new StopAtFight();
        var host = new EncounterHost(memory, new ScriptedEclHost(), new ScriptedEncounterUi(), combat, data ?? new Templates());
        var vm = new EclVm(memory, host);
        host.CurrentBlock = () => vm.CurrentScript;
        return (memory, host, combat, vm);
    }

    [Fact]
    public void A_typed_word_is_two_byte_cells_and_a_typed_byte_one()
    {
        var m = new EclMemory(profile: D);
        m.WriteTyped(0x4B10, 0x1234, 3);
        Assert.Equal(0x34, m.Read(0x4B10));
        Assert.Equal(0x12, m.Read(0x4B11));
        Assert.Equal(0x1234, m.ReadTyped(0x4B10, 3));
        Assert.Equal(0x34, m.ReadTyped(0x4B10, 1));
        Assert.Equal(0x1234, m.ReadWordAt(0x4B10));
        m.WriteTyped(0x4B10, 0x55, 1); // the neighbour stays
        Assert.Equal(0x1255, m.ReadWordAt(0x4B10));
        Assert.Equal(0, m.ByteCellOverflows);
    }

    [Fact]
    public void A_host_store_above_a_byte_is_reported()
    {
        var (m, _, _, _) = Build();
        EncounterHost.WriteCell(m, EncounterHost.Distance, 300);
        Assert.Equal(300 & 0xFF, EncounterHost.ReadCell(m, EncounterHost.Distance));
        Assert.Equal(1, m.ByteCellOverflows);
        EncounterHost.WriteCell(m, EncounterHost.Distance, 2);
        Assert.Equal(1, m.ByteCellOverflows);
    }

    [Fact]
    public void Treasure_adds_to_the_pool_and_makes_the_template_items()
    {
        var (_, host, _, _) = Build();
        host.Treasure([1000, 2, 3, 5, 9, 6]);
        host.Treasure([500, 0, 0]);
        Assert.Equal([0u, 0, 0, 0, 1500, 2, 3], host.State.Money);
        Assert.Equal([6, 5], host.State.TreasureItems.Select(i => (int)i[0x2E])); // 9 makes none; the last is the head
        Assert.All(host.State.TreasureItems, i => Assert.Equal(0xAF, i[0x35]));
    }

    [Fact]
    public void Shop_replaces_the_items_keeps_the_money_and_clears_the_low_bits()
    {
        var (_, host, combat, _) = Build();
        host.Treasure([10, 0, 0, 5]);
        host.Shop(4);
        Assert.Equal(["shop"], combat.Venues);
        Assert.Equal(10u, host.State.Money[DkkEclMonsters.Steel]);
        Assert.Equal([7, 4], host.State.TreasureItems.Select(i => (int)i[0x2E]));
        Assert.All(host.State.TreasureItems, i => Assert.Equal(0xA8, i[0x35]));
    }

    [Fact]
    public void Combat_without_monsters_opens_the_flagged_venue_vault_first()
    {
        var (m, host, combat, _) = Build();
        m.WriteByteAt(0x4D00, 1);
        m.WriteByteAt(0x7F6C, 1);
        m.WriteByteAt(0x7EE2, 1);
        host.Combat();
        host.Combat();
        host.Combat();
        Assert.Equal(["vault", "shop", "temple"], combat.Venues);
        Assert.Equal(0, m.ReadByteAt(0x4D00) + m.ReadByteAt(0x7F6C) + m.ReadByteAt(0x7EE2));
    }

    [Fact]
    public void Hmenuwin_prints_the_question_and_keeps_the_text()
    {
        var log = new ScriptedEclHost();
        var host = new EncounterHost(new EclMemory(profile: D), log, new ScriptedEncounterUi(), new StopAtFight(), new Templates());
        var trace = new ListTraceSink();
        var vm = new EclVm(host.Memory, host) { Trace = trace };
        // vectors, then 31 dst=[$4B10] count=1, one text choice (0x80, packed length 1)
        var block = new byte[64];
        byte[] code = [0x31, 0x01, 0x10, 0x4B, 0x00, 0x01, 0x80, 0x01, 0x00];
        code.CopyTo(block, 2 + 0x20);
        vm.LoadScriptBlock(block, 1, 1);
        vm.RunFrom(0x8020, 1);
        var calls = Assert.Single(trace.Steps).HostCalls.Select(c => c.Name).ToList();
        Assert.Equal(["MenuQuestion", "HorizontalMenu"], calls);
        Assert.Empty(host.Diagnostics);
    }

    // ---- The shipped game ------------------------------------------------------------------------------------------

    private static readonly (int Offset, ushort Start, int Count)[] Areas = [(0x001, 0x4B00, 0x400), (0x401, 0x7C00, 0x400), (0x801, 0x7A00, 0x200)];

    private static void ApplyShippedSave(EclMemory memory)
    {
        var save = File.ReadAllBytes(Path.Combine(DkkFactAttribute.Dir!, "SAVGAMA.PTY"));
        foreach (var (offset, start, count) in Areas)
            for (int i = 0; i < count; i++)
                Assert.True(memory.WriteByteAt((ushort)(start + i), save[offset + i]));
        var party = new EclParty();
        for (int k = 1; k <= 6; k++)
        {
            var record = new byte[DkkEclMonsters.RecordSize];
            File.ReadAllBytes(Path.Combine(DkkFactAttribute.Dir!, $"CHRDATA{k}.GAM")).AsSpan(0, DkkEclMonsters.MainSize).CopyTo(record);
            var wiz = Path.Combine(DkkFactAttribute.Dir!, $"CHRDATA{k}.WIZ");
            if (File.Exists(wiz))
                File.ReadAllBytes(wiz).AsSpan(0, DkkEclMonsters.CasterSize).CopyTo(record.AsSpan(DkkEclMonsters.MainSize));
            party.Members.Add(new EclCharacter(record, record.Length, CreatureLayout.Dkk));
        }
        party.CurrentIndex = 0;
        memory.Party = party;
    }

    [DkkFact]
    public void The_shipped_areas_go_in_and_out_unchanged()
    {
        var memory = new EclMemory(profile: D);
        ApplyShippedSave(memory);
        var save = File.ReadAllBytes(Path.Combine(DkkFactAttribute.Dir!, "SAVGAMA.PTY"));
        foreach (var (offset, start, count) in Areas)
            Assert.Equal(save.AsSpan(offset, count).ToArray(),
                Enumerable.Range(start, count).Select(a => memory.ReadByteAt((ushort)a)).ToArray());
        Assert.Equal(6, memory.ReadByteAt(0x7F3E)); // the party's size
        Assert.Equal(0, memory.ByteCellOverflows);
    }

    private static IEnumerable<(int Disk, EclAnalysis Analysis, int Block)> Blocks(PorGameDirectory dir)
    {
        foreach (var (disk, file) in dir.EclFiles())
            foreach (var e in file.Entries)
                yield return (disk, new EclAnalysis(file.Decode(e), D), e.Id);
    }

    [DkkFact]
    public void Every_vector_of_the_25_blocks_runs_headless()
    {
        var dir = new PorGameDirectory(DkkFactAttribute.Dir!);
        int blocks = 0, runs = 0, monsters = 0;
        var bad = new List<string>();
        var reasons = new SortedDictionary<string, int>();
        foreach (var (disk, _, block) in Blocks(dir))
        {
            blocks++;
            for (int v = 0; v < D.VectorCount; v++)
            {
                var (memory, host, _, vm) = Build(new Templates(new PorEncounterData(dir)));
                ApplyShippedSave(memory);
                memory.Disk = (byte)disk;
                vm.Scripts = new SotsbVmTests.AnyDisk(dir);
                try
                {
                    vm.LoadScript(block, disk);
                    var r = vm.RunVector(v, 5000);
                    var reason = r.ToString()!.Split(',')[0];
                    reasons[reason] = reasons.GetValueOrDefault(reason) + 1;
                }
                catch (Exception e) when (e is not EclAwaitingInput)
                {
                    bad.Add($"block {block} vector {v}: {e.GetType().Name}: {e.Message}");
                }
                runs++;
                monsters += host.State.Monsters.Count;
                if (memory.ByteCellOverflows > 0)
                    bad.Add($"block {block} vector {v}: {memory.ByteCellOverflows} words in byte cells");
                bad.AddRange(host.State.Monsters.Where(m => m.Record.Length != D.RecordSize).Select(m => $"block {block}: a {m.Record.Length}-byte monster"));
            }
        }
        output.WriteLine($"{blocks} blocks, {runs} runs, {monsters} monsters; " + string.Join("; ", reasons.Select(r => $"{r.Key} {r.Value}")));
        Assert.Empty(bad);
        Assert.Equal(25, blocks);
        Assert.True(monsters > 0, "no vector reached LOADMON");
    }

    /// <summary>Each instruction the static walk finds, run once from its own address: every shipped opcode and operand has a case.</summary>
    [DkkFact]
    public void Every_shipped_instruction_runs_from_its_address()
    {
        var dir = new PorGameDirectory(DkkFactAttribute.Dir!);
        var bad = new List<string>();
        var seen = new SortedSet<byte>();
        int runs = 0;
        foreach (var (disk, analysis, block) in Blocks(dir))
        {
            var (memory, _, _, vm) = Build(new Templates(new PorEncounterData(dir)));
            vm.Scripts = new SotsbVmTests.AnyDisk(dir);
            foreach (var ins in analysis.Instructions.Values.OrderBy(i => i.Offset))
            {
                ApplyShippedSave(memory);
                memory.Disk = (byte)disk;
                vm.LoadScript(block, disk);
                try
                {
                    vm.RunFrom(ins.Address, 1);
                }
                catch (Exception e) when (e is not EclAwaitingInput)
                {
                    bad.Add($"block {block} ${ins.Address:X4} op {ins.Op:X2}: {e.GetType().Name}: {e.Message}");
                }
                seen.Add(ins.Op);
                runs++;
            }
            if (memory.ByteCellOverflows > 0)
                bad.Add($"block {block}: {memory.ByteCellOverflows} words in byte cells");
        }
        output.WriteLine($"{runs} instructions, opcodes {string.Join(' ', seen.Select(o => o.ToString("X2")))}");
        Assert.Empty(bad.Take(20));
    }
}
