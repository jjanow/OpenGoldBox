using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>
/// The PoD VM (<see cref="EclHandlerSet.Pod"/>, EclVm.Pod.cs; docs/re/pod-ecl.md): handler checks on small scripts,
/// and (with <c>GOLDBOX_POD_DIR</c>) every vector of every block headless.
/// </summary>
public class PodVmTests(ITestOutputHelper output)
{
    private static EclProfile P => EclProfiles.Pod110;

    /// <summary>A one-block script source over a byte array (prefix 0x1388, five vectors).</summary>
    private sealed class OneBlock(byte[] block) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => block;
    }

    private static (EclVm Vm, ScriptedEclHost Host) Rig(params byte[] code)
    {
        // The init steps one byte and loads one operand five times from $8000: (skipped byte, type 1, $8014) × 5,
        // so every vector is $8014, where the code starts.
        // Vectors 2 and 3 (camp) point at an EXIT after the code.
        var block = new List<byte> { 0x88, 0x13 };
        int exit = 0x8014 + code.Length;
        for (int k = 0; k < 5; k++)
            block.AddRange(k is 2 or 3 ? [0x00, 0x01, (byte)exit, (byte)(exit >> 8)] : [0x00, 0x01, 0x14, 0x80]);
        block.AddRange(code);
        block.Add(0x00);
        var memory = new EclMemory(profile: P);
        var host = new ScriptedEclHost();
        var vm = new EclVm(memory, host) { Scripts = new OneBlock([.. block]) };
        vm.LoadScript(1, 1);
        return (vm, host);
    }

    [Fact]
    public void Arithmetic_writes_with_the_destination_type_and_div_keeps_the_remainder()
    {
        // ADD #300, #1 → [$0050] as a word (type 3); DIV #7, #2 → [$0060] as a byte (type 1); EXIT.
        var (vm, _) = Rig(
            0x04, 0x02, 0x2C, 0x01, 0x00, 0x01, 0x03, 0x50, 0x00,
            0x06, 0x00, 0x07, 0x00, 0x02, 0x01, 0x60, 0x00,
            0x00);
        Assert.Equal((ushort)0x8014, vm.Vectors[0]);
        var r = vm.RunVector(0);
        Assert.Equal(EclStopReason.Exit, r.Reason);
        Assert.Equal(301, vm.Memory.ReadTyped(0x0050, 2));
        Assert.Equal(3, vm.Memory.ReadTyped(0x0060, 0));
        Assert.Equal(1, vm.Memory.ReadTyped(0x0029, 0)); // global byte 0x28: the remainder
    }

    [Fact]
    public void Program_9_exits_only_while_0024_is_1()
    {
        foreach (var (guard, exits) in new[] { (0, false), (1, true) })
        {
            // PROGRAM #9; SAVE #5 → [$0070]; EXIT.
            var (vm, host) = Rig(0x38, 0x00, 0x09, 0x09, 0x00, 0x05, 0x01, 0x70, 0x00, 0x00);
            vm.Memory.WriteTyped(0x0024, (ushort)guard, 0);
            vm.RunVector(0);
            Assert.Contains("Program 9", host.Calls);
            Assert.Equal(exits ? 0 : 5, vm.Memory.ReadTyped(0x0070, 0));
        }
        Assert.Equal((ushort)0, EclProfiles.Sotsb13.ProgramExitGuardValue); // SotSB keeps "exit while $4C38 = 0"
    }

    [Fact]
    public void Cleartext_ends_the_run_and_return_on_an_empty_stack_exits()
    {
        var (vm, host) = Rig(0x23, 0x09, 0x00, 0x05, 0x01, 0x70, 0x00);
        Assert.Equal(EclStopReason.Exit, vm.RunVector(0).Reason);
        Assert.Contains("ClearTextWindow", host.Calls);
        Assert.Equal(0, vm.Memory.ReadTyped(0x0070, 0));
        (vm, _) = Rig(0x13, 0x09, 0x00, 0x05, 0x01, 0x70, 0x00);
        vm.RunVector(0);
        Assert.Equal(0, vm.Memory.ReadTyped(0x0070, 0));
    }

    /// <summary>
    /// The shipped SAVGAMA.PTY (pod-ecl.md section 4.1): the 1,024-byte global area, position, game modes, wall set; the
    /// party from the CHRDATAn.SAV records it names.
    /// </summary>
    internal static void ApplyShippedSave(EclMemory m, string dir)
    {
        var d = File.ReadAllBytes(Path.Combine(dir, "SAVGAMA.PTY"));
        Assert.Equal(1364, d.Length);
        d.AsSpan(0, 1024).CopyTo(m.PodGlobals);
        m.Position.X = d[1024];
        m.Position.Y = d[1025];
        m.Position.Facing = d[1026];
        m.Position.WallAhead = d[1027];
        m.Position.EventByte = d[1028];
        m.PreviousGameMode = d[1029];
        m.GameMode = d[1030];
        m.PodWallSet = BitConverter.ToUInt16(d, 1031);
        var party = new EclParty();
        for (int k = 0; k < d[1035]; k++)
        {
            int o = 1036 + 41 * k;
            string name = System.Text.Encoding.ASCII.GetString(d, o + 1, d[o]);
            var file = Directory.EnumerateFiles(dir).First(f => Path.GetFileName(f).Equals(name + ".SAV", StringComparison.OrdinalIgnoreCase));
            var c = new EclCharacter(File.ReadAllBytes(file), P.RecordSize);
            var efx = Path.ChangeExtension(file, ".EFX");
            if (File.Exists(efx))
                c.Effects.AddRange(File.ReadAllBytes(efx).Chunk(EclCharacter.EffectRecordSize));
            party.Members.Add(c);
        }
        party.CurrentIndex = 0;
        m.Party = party;
    }

    [Theory]
    [InlineData(1, 0)] // inside: the predecessor becomes current
    [InlineData(0, 0)] // at the head: the next member becomes head and current
    public void Dump_removes_the_current_member_as_tpov_0075_3770_with_keep_count_0(int current, int expected)
    {
        // DUMP (tpov_0040:1fe6) pushes 3770(keepCount 0, freeIcon 1): $0020 counts down; DS:7DE9 := DS:9CEE.
        var (vm, _) = Rig(0x3E, 0x00);
        var party = new EclParty();
        foreach (var n in new[] { "ANNA", "BORIS", "CARLA" })
            party.Members.Add(new EclCharacter(null, P.RecordSize) { Name = n });
        var removed = party.Members[current];
        var keep = party.Members.Where(c => c != removed).ToList();
        party.CurrentIndex = current;
        vm.Memory.Party = party;
        vm.Memory.PodGlobals[Game.PodJoin.PartySizeGlobal] = 3;
        Assert.Equal(EclStopReason.Exit, vm.RunVector(0).Reason);
        Assert.Equal(keep, party.Members);
        Assert.Same(keep[expected], party.Current);
        Assert.Same(party.Current, party.Selected);
        Assert.Equal(2, vm.Memory.ReadTyped(0x0020, 0));
    }

    [Theory]
    [InlineData(Game.PodStartKind.StartUp)]
    [InlineData(Game.PodStartKind.Reset)]
    public void Start_values_clear_the_year_carried_flag(Game.PodStartKind kind)
    {
        // DS:9CFE := 0 at tpov_0079:076c (start-up) and :0a4c (reset); the next fight end's ageing would read it.
        var (vm, _) = Rig(0x00);
        vm.Memory.PodYearCarried = true;
        Game.PodStart.Apply(vm, kind);
        Assert.False(vm.Memory.PodYearCarried);
    }

    /// <summary>A made-up monster record for LOADMON (in play, hostile, 10 HP), so its append, copies and cap run.</summary>
    private static EclCharacter Monster(byte id)
    {
        var c = new EclCharacter(null, P.RecordSize);
        c.Name = "MONSTER" + id;
        c[CreatureField.InPlay] = 1;
        c[CreatureField.Hostile] = 1;
        c[CreatureField.Hp] = 10;
        c[CreatureField.HpMax] = 10;
        return c;
    }

    [PodFact]
    public void Area_entry_starts_script_16_and_the_demo_script_4()
    {
        var dir = PodData.Open();
        var host = new ScriptedEclHost { AnswerFallback = new Random(1) };
        var memory = new EclMemory(profile: P);
        var trace = new ListTraceSink();
        var vm = new EclVm(memory, host) { Scripts = dir, Trace = trace };
        ApplyShippedSave(memory, PodData.Dir!); // $0016 = 0: a new game
        var r = vm.RunAreaEntry(5000);
        Assert.Equal("16", trace.Events.First(e => e.Kind == "restore").Fields["script"]);
        Assert.NotEqual(EclStopReason.Fault, r.Reason);
        Assert.Equal(vm.CurrentScript, memory.PodGlobals[0x15]); // $0016 holds the running script after vector 4

        host = new ScriptedEclHost { AnswerFallback = new Random(2) };
        memory = new EclMemory(profile: P);
        vm = new EclVm(memory, host) { Scripts = dir, NewGameAlternate = true };
        ApplyShippedSave(memory, PodData.Dir!);
        r = vm.RunAreaEntry(5000);
        Assert.Equal(4, vm.CurrentScript);
        Assert.True(vm.DemoEntryRan);
        Assert.Empty(memory.Party!.Members); // the demo removes the party after vector 4
        Assert.NotEqual(EclStopReason.Fault, r.Reason);
    }

    /// <summary>
    /// Every vector of every PoD v1.10 block, headless from the shipped save A's state with the scripted host (seeded
    /// answers) and a step budget: no fault, no unhandled opcode, every run ends within the budget.
    /// </summary>
    [PodFact]
    public void Every_vector_runs_headless_without_faults()
    {
        const int Budget = 5000;
        var dir = PodData.Open();
        var reasons = new Dictionary<EclStopReason, int>();
        int runs = 0, steps = 0, blocks = 0;
        var faults = new List<string>();
        var budget = new List<string>();
        var noReturn = new List<string>();
        int followed = 0;
        var diag = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var (disk, file) in dir.EclFiles())
        {
            foreach (var e in file.Entries)
            {
                blocks++;
                for (int v = 0; v < P.VectorCount; v++)
                {
                    // Varied answers (menus, numbers, randoms) so the menu loops of the towns end, as a player's would.
                    var host = new ScriptedEclHost { AnswerFallback = new Random(e.Id * 8 + v), RandomFallback = new Random(e.Id * 8 + v) };
                    host.PodMonsterFactory = id => Monster(id);
                    var memory = new EclMemory(profile: P);
                    var vm = new EclVm(memory, host) { Scripts = dir };
                    ApplyShippedSave(memory, PodData.Dir!);
                    // As the area loop enters a script: $0016 holds the previous id during vector 4 (scripts keep it as
                    // their way back), the running id after it; vectors 0–3 run after vector 4.
                    memory.PodGlobals[0x15] = (byte)(e.Id == 16 ? 1 : 16);
                    vm.LoadScript(e.Id, disk);
                    var r = vm.RunVector(4, Budget);
                    if (v != 4 && r.Reason == EclStopReason.Exit)
                    {
                        memory.PodGlobals[0x15] = (byte)e.Id;
                        r = vm.RunVector(v, Budget);
                    }
                    if (r.Reason == EclStopReason.NewScript)
                    {
                        // The area loop's switch (Curse's shape with PoD's pass rules) on the new script.
                        var f = vm.FollowScriptChanges(Budget);
                        followed++;
                        if (f.Reason is EclStopReason.Fault or EclStopReason.UnhandledOpcode or EclStopReason.Budget)
                            r = f;
                    }
                    runs++;
                    steps += r.Steps;
                    reasons[r.Reason] = reasons.GetValueOrDefault(r.Reason) + 1;
                    if (r.Reason == EclStopReason.Fault && r.Message == "no script 0 on disk 1")
                        noReturn.Add($"block {e.Id} vector {v}");
                    else if (r.Reason is EclStopReason.Fault or EclStopReason.UnhandledOpcode)
                        faults.Add($"block {e.Id} vector {v}: {r.Reason} {r.Message}");
                    if (r.Reason == EclStopReason.Budget)
                        budget.Add($"block {e.Id} vector {v} at {vm.Pc:X4}");
                    foreach (var d in vm.Diagnostics)
                        diag[d] = diag.GetValueOrDefault(d) + 1;
                }
            }
        }
        output.WriteLine($"blocks {blocks}, runs {runs}, followed switches {followed}, steps {steps}, " +
                         string.Join(", ", reasons.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value}")));
        foreach (var f in faults)
            output.WriteLine(f);
        output.WriteLine("budget (a menu loop with the seeded answers): " + string.Join("; ", budget));
        output.WriteLine("NEWECL 0 (a return-script cell left 0): " + string.Join("; ", noReturn));
        foreach (var (d, n) in diag.OrderByDescending(x => x.Value).Take(40))
            output.WriteLine($"{n}× {d}");
        Assert.Equal(56, blocks);
        Assert.Equal(56 * 5, runs);
        Assert.Empty(faults);
        // State, not VM: block 1 (the "set party variables" script, entered from no shipped script) goes back with a
        // NEWECL to the id in $00C0, which nothing set in this run; the program's loader would retry block 0 for ever.
        Assert.All(noReturn, x => Assert.StartsWith("block 1 ", x, StringComparison.Ordinal));
        Assert.Empty(budget); // every run ends by itself within the budget
    }

    /// <summary>DESTROY ITEMS tpov_0040:2066 with bit 0x80: only type-5 items with a plus go; a readied one is unreadied
    /// on its member first (tpov_00aa:1845), and each member is recounted (tpov_00ec:0ebf: weight 0x1E1); the current
    /// character comes back.</summary>
    [Fact]
    public void Destroy_items_unreadies_removes_and_recounts()
    {
        static byte[] Item(byte type, byte plus, byte readied, byte weight)
        {
            var it = new byte[EclCharacter.ItemRecordSize];
            it[0x2E] = type;
            it[0x32] = plus;
            it[0x34] = readied;
            it[0x37] = weight;
            return it;
        }
        var (vm, _) = Rig(EclOpcodes.DestroyItems, 0x00, 0x85);
        var a = new EclCharacter(null, P.RecordSize);
        var b = new EclCharacter(null, P.RecordSize);
        var plain = Item(5, 0, 0, 10);
        var magic = Item(5, 1, 1, 20);
        var other = Item(6, 2, 0, 7);
        a.Items.AddRange([plain, magic, other]);
        b.Items.Add(Item(5, 3, 0, 4));
        var party = new EclParty();
        party.Members.AddRange([a, b]);
        party.CurrentIndex = 1;
        vm.Memory.Party = party;
        var unreadied = new List<(EclCharacter, byte[])>();
        vm.PodUnready = (m, it) => unreadied.Add((m, it));
        vm.PodRecalcSource = () => new Game.PodRecalc(new byte[0x10000]);
        vm.RunVector(0);
        Assert.Equal([plain, other], a.Items);
        Assert.Empty(b.Items);
        Assert.Equal([(a, magic)], unreadied);
        Assert.Equal(17, a.Record[0x1E1] | a.Record[0x1E2] << 8); // 10 + 7, no money
        Assert.Equal(0, b.Record[0x1E1] | b.Record[0x1E2] << 8);
        Assert.Same(b, party.Current);
    }

    /// <summary>ROB tpov_0040:1556 / tpov_0055:1399: with chance 100 every light item goes, a readied one through the
    /// unready (tpov_00aa:1845) first, then the removal tpov_00ec:18ef; neither routine calls the recount tpov_00ec:0ebf
    /// (unlike DESTROY ITEMS), so the item count 0x1A6 and the weight 0x1E1 stay as they were.</summary>
    [Fact]
    public void Rob_takes_items_without_a_recount()
    {
        static byte[] Item(byte type, byte readied, byte weight)
        {
            var it = new byte[EclCharacter.ItemRecordSize];
            it[0x2E] = type;
            it[0x34] = readied;
            it[0x37] = weight;
            return it;
        }
        var (vm, _) = Rig(EclOpcodes.Rob, 0x00, 0x00, 0x00, 0x00, 0x00, 100);
        var a = new EclCharacter(null, P.RecordSize);
        var plain = Item(5, 0, 10);
        var worn = Item(6, 1, 20);
        a.Items.AddRange([plain, worn]);
        a.Record[0x1A6] = 2;
        a.Record[0x1E1] = 99;
        var party = new EclParty();
        party.Members.Add(a);
        party.CurrentIndex = 0;
        vm.Memory.Party = party;
        var unreadied = new List<(EclCharacter, byte[])>();
        vm.PodUnready = (m, it) => unreadied.Add((m, it));
        vm.PodRecalcSource = () => new Game.PodRecalc(new byte[0x10000]);
        vm.RunVector(0);
        Assert.Empty(a.Items);
        Assert.Equal([(a, worn)], unreadied);
        Assert.Equal(2, a.Record[0x1A6]);
        Assert.Equal(99, a.Record[0x1E1] | a.Record[0x1E2] << 8);
    }
}
