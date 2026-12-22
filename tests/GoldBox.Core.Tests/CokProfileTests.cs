using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Champions of Krynn v1.2 VM profile <c>ecl-cok-1.2</c> (docs/re/cok-ecl.md, PLAN step 4 G2): its data, and (with
/// <c>GOLDBOX_COK_DIR</c>) every CoK script block decoded and every vector run headless. CoK is headless only until G6
/// (the record handlers read in cok-ecl.md section 7 ported): the host does not play it.
/// </summary>
public class CokProfileTests(ITestOutputHelper output)
{
    private static EclProfile K => EclProfiles.Cok12;

    [Fact]
    public void Registry_has_the_cok_profile_by_name()
    {
        Assert.Same(K, EclProfiles.Get("ecl-cok-1.2"));
        Assert.Same(K, EclProfiles.ForVm(EclProfiles.Cok12Name));
        Assert.Equal("ecl-cok-1.2", K.Name);
    }

    [Fact]
    public void Layout_is_sotsbs_with_its_own_record_and_view()
    {
        var s = EclProfiles.Sotsb13;
        Assert.Equal(0x8000, K.ScriptBase);
        Assert.Equal(2, K.ScriptPrefix);
        Assert.Equal(0x1E00, K.ScriptAreaSize);
        Assert.Equal(5, K.VectorCount);
        Assert.Equal(4, K.InitVector);
        Assert.Equal(s.Regions.Select(r => (r.Name, r.Start, r.End, r.CellBits, r.Saved)),
                     K.Regions.Select(r => (r.Name, r.Start, r.End, r.CellBits, r.Saved)));
        Assert.Equal(EclOperandWidthRule.FromAddressRegion, K.OperandWidth);
        Assert.Equal(EclUnmappedRead.StackResidue, K.UnmappedRead);
        Assert.Equal(EclReturnOnEmptyStack.Exits, K.ReturnOnEmptyStack);
        Assert.Same(EclOpcodes.Sotsb, K.Opcodes); // dispatcher OVR 0x41D9 and IF-skip OVR 0xA8B5 are SotSB's (cok-ecl.md 2.1-2.2)
        Assert.Equal(EclCharacterView.Cok7C00Redirection, K.CharacterView);
        Assert.Equal(EclHandlerSet.Cok, K.Handlers);
        Assert.Equal(0x199, K.RecordSize); // 409 bytes: SotSB 439, Curse 422
        Assert.False(K.ScriptBytesSaved);
        Assert.Equal((ushort)0x7F12, K.DiskCell);
        Assert.Equal([0x2E10, 0x6803, 0xB203, 0xC018, 0xC01E], K.CallIds.Keys.Order().Select(k => (int)k));
        Assert.Equal([0, 9], K.ProgramIds.Keys.Order().Select(k => (int)k));
        Assert.Equal([9], K.ProgramIdsThatExit.Select(k => (int)k));
        Assert.Equal((ushort)0x4C38, K.ProgramExitGuardCell);
    }

    /// <summary>DIV <c>tpov_003e:019a</c> stores v1 mod v2 in $7F3F; the vault rounds its offers with it (4934 for 4900 before s228).</summary>
    [Fact]
    public void Div_stores_the_remainder_in_7F3F()
    {
        var rig = VmRig.Of(new EclAsm(K.ScriptBase).Op(EclOpcodes.Div, Opnd.Imm8(17), Opnd.Imm8(5), Opnd.Mem(0x4C00)).Op(EclOpcodes.Exit), null, null, K);
        rig.Run();
        Assert.Equal((3, 2), (rig[0x4C00], rig[0x7F3F]));
    }

    [Fact]
    public void Memory_the_vm_and_the_host_take_it()
    {
        Assert.Same(K, new EclVm(new EclMemory(profile: K), new ScriptedEclHost()).Profile);
        Assert.True(GameModule.Playable(K)); // the game host plays it (s227)
        var tmp = new TempFolder();
        var root = Path.Combine(tmp.Path, "cok");
        Directory.CreateDirectory(root);
        new ModuleManifest { FormatVersion = "0.1", Id = "cok", Vm = K.Name }.Save(root);
        Assert.Same(K, GameModule.Open(root).VmProfile);
    }

    /// <summary>The CoK v1.2 blocks (ecl-check, s216).</summary>
    private static readonly int[] BlockIds = [16, 17, 18, 32, 33, 34, 36, 48, 49, 50, 57, 64, 66, 67, 68, 80, 81, 82, 96, 97, 98, 99];

    [CokFact]
    public void Every_cok_block_decodes_with_no_unknowns()
    {
        var dir = CokData.Open();
        int insns = 0, bytes = 0, hardBytes = 0;
        var ids = new List<int>();
        var use = new int[256];
        var calls = new SortedSet<int>();
        var programs = new SortedSet<int>();
        foreach (var (disk, file) in dir.EclFiles())
        {
            Assert.InRange(disk, 1, 3);
            foreach (var e in file.Entries)
            {
                var b = file.Decode(e);
                Assert.Equal(0x1388, b[0] | (b[1] << 8));
                Assert.InRange(b.Length - K.ScriptPrefix, 1, K.ScriptAreaSize);
                var an = new EclAnalysis(b, K);
                Assert.Empty(an.Errors);
                Assert.Empty(an.Overlaps);
                Assert.Empty(an.Unhandled);
                Assert.Empty(an.UndefinedTargets);
                Assert.Empty(an.Hazards);
                var vec = EclDecoder.Vectors(b, K);
                Assert.All(vec, x => Assert.InRange(x.Operand.Word!.Value, K.ScriptBase, K.ScriptEnd));
                foreach (var ins in an.Instructions.Values)
                {
                    use[ins.Op]++;
                    for (int i = 0; i < ins.Operands.Count; i++)
                        Assert.True(ins.Operands[i].IsKnownType, $"block {e.Id} ${ins.Address:X4} operand {i}");
                    if (ins.Op == EclOpcodes.Call)
                        calls.Add(ins.Operands[0].Word ?? ins.Operands[0].Lo);
                    if (ins.Op == EclOpcodes.Program)
                        programs.Add(ins.Operands[0].Word ?? ins.Operands[0].Lo);
                }
                var cov = an.ByteCoverage();
                bytes += cov.Hard + cov.Speculative + cov.Unreached;
                hardBytes += cov.Hard;
                insns += an.Instructions.Count;
                ids.Add(e.Id);
            }
        }
        output.WriteLine($"{ids.Count} blocks, {insns} instructions, {bytes} script bytes, {hardBytes} on hard paths; " +
                         $"CALL {string.Join(" ", calls.Select(c => $"${c:X4}"))}; PROGRAM {string.Join(" ", programs)}");
        Assert.Equal(BlockIds, ids.Order());
        Assert.Equal(13_547, insns);
        Assert.Equal(128_279, bytes);
        Assert.Equal(126_385, hardBytes);
        Assert.Equal(0, use[EclOpcodes.Protect]);
        Assert.Equal(4, use[EclOpcodes.Dump]);
        Assert.Equal(12, use[EclOpcodes.DestroyItems]);
        Assert.Equal(33, use[EclOpcodes.AddEp]);
        Assert.Equal(155, use[EclOpcodes.Call]);
        // Every CALL id the scripts use is one the program implements (0xC018 is implemented, not used).
        Assert.Equal([0x2E10, 0x6803, 0xB203, 0xC01E], calls);
        Assert.Subset(K.CallIds.Keys.Select(k => (int)k).ToHashSet(), calls.ToHashSet());
        // PROGRAM 0, 3 and 9. The handler (OVR 0x3E20) has cases for 0 and 9 only (cok-ecl.md 3.2), so 3 loads its
        // operand and does nothing, as in SotSB.
        Assert.Equal([0, 3, 9], programs);
        Assert.False(K.ProgramIds.ContainsKey(3));
    }

    /// <summary>
    /// The area loop's entry <c>tpov_003e:3c28</c> (s221 B): save A is a new game ($4BF2 = 0), so the loop starts
    /// script 0x24 (36, the trace start_intro's first block) and writes the running id back after vector 4; with
    /// DS:4B4B (the demo) script 0x39 (57) runs vector 4 only and the party is removed.
    /// </summary>
    [CokFact]
    public void Area_entry_starts_script_36_and_the_demo_script_57()
    {
        var source = new SotsbVmTests.AnyDisk(CokData.Open());
        var memory = new EclMemory(profile: K);
        var trace = new ListTraceSink();
        var vm = new EclVm(memory, new ScriptedEclHost { AnswerFallback = new Random(1) }) { Scripts = source, Trace = trace };
        ApplyShippedSave(memory, CokData.Dir!);
        Assert.Equal(0, memory.Read(0x4BF2));
        var r = vm.RunAreaEntry(5000);
        Assert.Equal("36", trace.Events.First(e => e.Kind == "restore").Fields["script"]);
        Assert.NotEqual(EclStopReason.Fault, r.Reason);

        memory = new EclMemory(profile: K);
        vm = new EclVm(memory, new ScriptedEclHost { AnswerFallback = new Random(2) }) { Scripts = source, NewGameAlternate = true };
        ApplyShippedSave(memory, CokData.Dir!);
        r = vm.RunAreaEntry(5000);
        Assert.Equal(57, vm.CurrentScript);
        Assert.True(vm.DemoEntryRan);
        Assert.Empty(memory.Party!.Members);
    }

    /// <summary>
    /// The shipped SAVGAMA.DAT, SotSB's 5,469-byte layout (survey-cok.md section 6): disk byte, the three word areas, position, mode
    /// bytes; the party from CHRDATA1-6.SAV as raw 409-byte records with their .SFX effects.
    /// </summary>
    internal static void ApplyShippedSave(EclMemory m, string dir)
    {
        var d = File.ReadAllBytes(Path.Combine(dir, "SAVGAMA.DAT"));
        Assert.Equal(5469, d.Length);
        m.Disk = d[0];
        for (int i = 0; i < 1024; i++)
            m.Cells4900[i] = BitConverter.ToUInt16(d, 1 + 2 * i);
        for (int i = 0; i < 1024; i++)
            m.Cells6B00[i] = BitConverter.ToUInt16(d, 2049 + 2 * i);
        for (int i = 0; i < 512; i++)
            m.Cells9700[i] = BitConverter.ToUInt16(d, 4097 + 2 * i);
        m.Position.X = d[5121];
        m.Position.Y = d[5122];
        m.Position.Facing = d[5123];
        m.Position.WallAhead = d[5124];
        m.Position.EventByte = d[5125];
        m.PreviousGameMode = d[5126];
        m.GameMode = d[5127];
        var party = new EclParty();
        for (int k = 0; k < d[5140]; k++)
        {
            int o = 5141 + 41 * k;
            string name = System.Text.Encoding.ASCII.GetString(d, o + 1, d[o]);
            var file = Directory.EnumerateFiles(dir).First(f => Path.GetFileName(f).Equals(name + ".SAV", StringComparison.OrdinalIgnoreCase));
            var c = new EclCharacter(File.ReadAllBytes(file), K.RecordSize);
            var sfx = Path.ChangeExtension(file, ".SFX");
            if (File.Exists(sfx))
                c.Effects.AddRange(File.ReadAllBytes(sfx).Chunk(EclCharacter.EffectRecordSize));
            party.Members.Add(c);
        }
        Assert.Equal(6, party.Members.Count);
        party.CurrentIndex = 0;
        m.Party = party;
        Assert.Equal(6, m.Read(0x7F3E)); // the party-count cell reads the attached party
    }

    /// <summary>
    /// Every vector of every block, headless from the shipped save with the scripted host (menu choice 0, random 0) and
    /// a step budget: no fault, no unhandled opcode, no PoR-only address. ADDNPC, DAMAGE, DESTROYITEMS and ADDEP run
    /// CoK's own bodies since s219 (CokEclRules), so no "(G6)" host-call diagnostic is left; a new one shows up here.
    /// </summary>
    [CokFact]
    public void Every_vector_runs_headless_without_faults()
    {
        const int Budget = 5000;
        var dir = CokData.Open();
        var source = new SotsbVmTests.AnyDisk(dir);
        var reasons = new Dictionary<EclStopReason, int>();
        int runs = 0, steps = 0;
        var faults = new List<string>();
        var budget = new List<string>();
        var leaked = new SortedSet<ushort>();
        var hostDiags = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (disk, file) in dir.EclFiles())
        {
            foreach (var e in file.Entries)
            {
                for (int v = 0; v < K.VectorCount; v++)
                {
                    var memory = new EclMemory(profile: K);
                    var trace = new ListTraceSink();
                    var vm = new EclVm(memory, new ScriptedEclHost()) { Scripts = source, Trace = trace };
                    SotsbVmTests.WatchPorAddresses(memory, leaked);
                    memory.Written += w => { if (w.Region != "char" && SotsbVmTests.PorOnly(w.Address)) leaked.Add(w.Address); };
                    ApplyShippedSave(memory, CokData.Dir!);
                    memory.Disk = (byte)disk;
                    vm.LoadScript(e.Id, disk);
                    var r = vm.RunVector(v, Budget);
                    runs++;
                    steps += r.Steps;
                    reasons[r.Reason] = reasons.GetValueOrDefault(r.Reason) + 1;
                    if (r.Reason is EclStopReason.Fault or EclStopReason.UnhandledOpcode)
                        faults.Add($"ECL{disk} block {e.Id} vector {v}: {r.Reason} {r.Message}");
                    if (r.Reason is EclStopReason.Budget)
                        budget.Add($"ECL{disk} block {e.Id} vector {v}: last PCs "
                            + string.Join(" ", trace.Steps.TakeLast(12).Select(s => $"{s.Script}:{s.Pc:X4}")));
                    leaked.UnionWith(trace.Steps.SelectMany(s => s.Reads).Select(x => x.Address).Where(SotsbVmTests.PorOnly));
                    foreach (var d in trace.Steps.SelectMany(s => s.Diagnostics).Concat(vm.Diagnostics))
                        if (d.Contains("(G6)", StringComparison.Ordinal) || d.Contains("no handlers ported", StringComparison.Ordinal))
                            hostDiags.Add(d.Split(':')[0]);
                }
            }
        }
        output.WriteLine($"runs {runs}, steps {steps}, " + string.Join(", ", reasons.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value}")));
        output.WriteLine("host-call diagnostics: " + string.Join(", ", hostDiags));
        foreach (var f in faults.Concat(budget))
            output.WriteLine(f);
        Assert.Equal(22 * 5, runs);
        Assert.Empty(faults);
        // The one budget stop is the town menu of ECL1 block 17 ($86BF): the scripted host always picks choice 0, INN,
        // which camps (PROGRAM 9) and goes back to the menu, so the loop never ends. A host artifact, not a VM fault.
        Assert.Equal(new Dictionary<EclStopReason, int> { [EclStopReason.Exit] = 104, [EclStopReason.NewScript] = 5, [EclStopReason.Budget] = 1 }, reasons);
        Assert.Single(budget, b => b.StartsWith("ECL1 block 17 vector 4:", StringComparison.Ordinal));
        Assert.Empty(leaked);
        Assert.Empty(hostDiags);
    }
}
