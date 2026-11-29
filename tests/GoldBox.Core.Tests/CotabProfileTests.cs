using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Por;
using Xunit.Abstractions;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Curse of the Azure Bonds VM profile <c>ecl-cotab-1.3</c> (docs/re/cotab-ecl.md, module-format.md §5.1): its
/// data, the decoder under it, and (with <c>GOLDBOX_COTAB_DIR</c>) every Curse script block.
/// </summary>
public class CotabProfileTests(ITestOutputHelper output)
{
    private static EclProfile C => EclProfiles.Cotab13;

    [Fact]
    public void Registry_has_the_cotab_profile_by_name()
    {
        Assert.Same(C, EclProfiles.Get("ecl-cotab-1.3"));
        Assert.Same(C, EclProfiles.ForVm("ecl-cotab-1.3"));
        Assert.Equal("ecl-cotab-1.3", C.Name);
        Assert.Contains("ecl-cotab-1.3", EclProfiles.Names);
        Assert.Same(EclProfiles.Por13, EclProfiles.Default);
    }

    [Fact]
    public void Layout_and_regions_are_sotsbs_and_the_script_is_saved()
    {
        Assert.Equal(0x8000, C.ScriptBase);
        Assert.Equal(2, C.ScriptPrefix);
        Assert.Equal(0x1E00, C.ScriptAreaSize);
        Assert.Equal(5, C.VectorCount);
        Assert.Equal(4, C.InitVector);
        Assert.Equal(22, C.FirstCodeOffset);
        Assert.Equal(EclProfiles.Sotsb13.Regions.Select(r => (r.Name, r.Start, r.End, r.CellBits)),
            C.Regions.Select(r => (r.Name, r.Start, r.End, r.CellBits)));
        Assert.All(C.Regions, r => Assert.True(r.Saved)); // the save holds the script bytes (13,149 bytes)
        Assert.True(C.ScriptBytesSaved);
        Assert.Equal(EclOperandWidthRule.FromAddressRegion, C.OperandWidth);
        Assert.Equal(EclUnmappedRead.StackResidue, C.UnmappedRead);
        Assert.Equal(EclReturnOnEmptyStack.Exits, C.ReturnOnEmptyStack);
        Assert.Equal(EclCharacterView.Cotab7C00Redirection, C.CharacterView);
        Assert.Equal(EclHandlerSet.Cotab, C.Handlers);
        Assert.Equal(0x1A6, C.RecordSize); // 422
        Assert.Equal((ushort)0x7F12, C.DiskCell);
        Assert.True(C.Cells.InitSetsViewFlag);
        Assert.Equal([0x4BE7, 0x4BE8], C.Cells.WallFlags.Select(x => (int)x));
        Assert.Equal((ushort)0x02CB, C.Cells.SurpriseResult);
    }

    [Fact]
    public void Call_and_program_ids_are_curses()
    {
        Assert.Equal([0x2E10, 0x6803, 0x8000, 0x8001, 0xB200, 0xC018, 0xC01E], C.CallIds.Keys.Order().Select(k => (int)k));
        Assert.Equal([0, 3, 8, 9], C.ProgramIds.Keys.Order().Select(k => (int)k));
        Assert.Equal([3, 9], C.ProgramIdsThatExit.Order().Select(k => (int)k));
        Assert.Null(C.ProgramExitGuardCell);
    }

    [Fact]
    public void Banked_kinds_are_spec_resource_kinds()
    {
        Assert.Equal(EclProfiles.Por13.BankedKinds.Order(StringComparer.Ordinal), C.BankedKinds.Order(StringComparer.Ordinal));
        foreach (var k in C.BankedKinds.Concat(C.DiskCheckedKinds))
            Assert.Equal(k, ResourceKey.KindName(ResourceKey.ParseKind(k)));
    }

    [Fact]
    public void Opcode_table_has_64_dispatched_opcodes()
    {
        var t = C.Opcodes;
        Assert.Same(EclOpcodes.Cotab, t);
        // Dispatcher OVR 0x3CAB: 0x00–0x40 without 1F.
        for (int i = 0; i < 256; i++)
            Assert.Equal(i <= 0x40 && i != 0x1F, t.IsHandled((byte)i));
        Assert.Equal(("PROTECT", 1, 1), (t.Name(EclOpcodes.Protect), t.Get(EclOpcodes.Protect)!.FixedCount, t.SkipCount(EclOpcodes.Protect)));
        Assert.Equal(2, t.SkipCount(EclOpcodes.Undefined1F));
        Assert.Equal(["amount", "unit"], t.Get(EclOpcodes.Clock)!.Operands);
        Assert.Equal(("DUMP", 0), (t.Name(0x3E), t.Get(0x3E)!.FixedCount));
        Assert.Equal(("FINDSPECIAL", 1), (t.Name(0x3F), t.Get(0x3F)!.FixedCount));
        Assert.Equal(("DESTROYITEMS", 1), (t.Name(0x40), t.Get(0x40)!.FixedCount));
        Assert.Null(t.Get(EclOpcodes.AddEp));
        Assert.Equal(0, t.SkipCount(EclOpcodes.AddEp));
        // IF-skip OVR 0xA0AA: SotSB's chain without 0x41; mis-skips as SotSB's.
        Assert.Equal(3, t.SkipCount(EclOpcodes.SetupMon));
        Assert.Equal([0x15, 0x25, 0x26, 0x2B, 0x34, 0x36], t.MisSkips.Select(b => (int)b));
        for (int i = 0; i < 256; i++)
            if (i != 0x41)
                Assert.Equal(EclOpcodes.Sotsb.SkipCount((byte)i), t.SkipCount((byte)i));
        for (int i = 0; i < 256; i++)
            if (t.Get((byte)i) is { } row)
                Assert.Equal(t.SkipCount((byte)i), row.SkipCount);
        // Every other row keeps PoR's operands.
        for (int i = 0; i <= 0x3D; i++)
        {
            byte op = (byte)i;
            if (op is EclOpcodes.Clock or EclOpcodes.Protect or EclOpcodes.Undefined1F)
                continue;
            Assert.Equal(EclOpcodes.Por13.Get(op)!.Operands, t.Get(op)!.Operands);
            Assert.Equal(EclOpcodes.Por13.Get(op)!.Variadic, t.Get(op)!.Variadic);
        }
    }

    [Fact]
    public void A_module_naming_it_is_refused_when_opened()
    {
        var tmp = new TempFolder();
        var root = Path.Combine(tmp.Path, "cotab");
        Directory.CreateDirectory(root);
        new ModuleManifest { FormatVersion = "0.1", Id = "cotab", Vm = "ecl-cotab-1.3" }.Save(root);
        var e = Assert.Throws<EclProfileNotRunnableException>(() => GoldBox.Data.Module.Por.PorModule.Open(root));
        Assert.Same(C, e.Profile);
    }

    [Fact]
    public void Decoder_uses_the_profiles_table()
    {
        var b = new EclAsm(0x8000)
            .Vector(4, "init")
            .Label("init")
            .Op(EclOpcodes.Clock, Imm8(30), Imm8(1))
            .Op(EclOpcodes.Protect, Imm8(0))          // a real 1-operand row in Curse
            .Op(EclOpcodes.Compare, Mem(0x4B20), Imm8(0))
            .Op(EclOpcodes.IfNe)
            .Op(EclOpcodes.SetupMon, Imm8(1), Imm8(0), Imm8(2))
            .Op(EclOpcodes.DestroyItems, Imm8(5))
            .Op(EclOpcodes.Exit)
            .Build();
        var an = new EclAnalysis(b, C);
        Assert.Empty(an.Errors);
        Assert.Empty(an.Unhandled);
        Assert.Empty(an.Hazards);
        Assert.Equal(7, an.Instructions.Count);
        var clock = EclDecoder.DecodeInstruction(b, C.FirstCodeOffset, C);
        Assert.Equal((5, 3), (clock.Size, clock.SkipSize));
        // An ADD EP (SotSB's 0x41) is no opcode here.
        var b2 = new EclAsm(0x8000).Op(EclOpcodes.AddEp, Imm8(1), Imm16(5)).Build();
        Assert.NotEmpty(new EclAnalysis(b2, C).Unhandled);
    }

    /// <summary>The Curse blocks (the same 25 in v1.2 and v1.3: ECL1–6.DAX are byte-identical).</summary>
    private static readonly int[] BlockIds =
        [1, 2, 3, 4, 16, 17, 18, 21, 32, 33, 34, 35, 37, 48, 49, 50, 51, 53, 64, 66, 67, 69, 80, 81, 82];

    [CotabFact]
    public void Every_curse_block_decodes_with_no_unknowns()
    {
        var dir = new PorGameDirectory(CotabData.Dir!);
        int blocks = 0, insns = 0, bytes = 0, hardBytes = 0, porFailures = 0, sotsbDiffers = 0;
        var ids = new List<int>();
        var use = new int[256];
        var calls = new SortedSet<int>();
        var programs = new SortedSet<int>();
        foreach (var (disk, file) in dir.EclFiles())
        {
            Assert.InRange(disk, 1, 6);
            foreach (var e in file.Entries)
            {
                var b = file.Decode(e);
                Assert.Equal(0x1388, b[0] | (b[1] << 8));
                Assert.InRange(b.Length - C.ScriptPrefix, 1, C.ScriptAreaSize);
                var an = new EclAnalysis(b, C);
                Assert.Empty(an.Errors);
                Assert.Empty(an.Overlaps);
                Assert.Empty(an.Unhandled);
                Assert.Empty(an.UndefinedTargets);
                Assert.Empty(an.Hazards);
                var vec = EclDecoder.Vectors(b, C);
                Assert.All(vec, x => Assert.Equal((byte)1, x.Operand.Type));
                Assert.All(vec, x => Assert.InRange(x.Operand.Word!.Value, C.ScriptBase, C.ScriptEnd));
                Assert.Equal((ushort)0x8014, vec[C.InitVector].Operand.Word);
                foreach (var ins in an.Instructions.Values)
                {
                    use[ins.Op]++;
                    for (int i = 0; i < ins.Operands.Count; i++)
                    {
                        Assert.True(ins.Operands[i].IsKnownType, $"block {e.Id} ${ins.Address:X4} operand {i}");
                        Assert.NotEqual("?", ins.Role(i));
                    }
                    if (ins.Op == EclOpcodes.Call)
                        calls.Add(ins.Operands[0].Word ?? ins.Operands[0].Lo);
                    if (ins.Op == EclOpcodes.Program)
                        programs.Add(ins.Operands[0].Word ?? ins.Operands[0].Lo);
                }
                var cov = an.ByteCoverage();
                bytes += cov.Hard + cov.Speculative + cov.Unreached;
                hardBytes += cov.Hard;
                insns += an.Instructions.Count;
                blocks++;
                ids.Add(e.Id);
                if (new EclAnalysis(b).HardErrors.Any())
                    porFailures++;
                var sa = new EclAnalysis(b, EclProfiles.Sotsb13);
                if (sa.Unhandled.Count > 0 || sa.HardErrors.Any() || sa.Instructions.Count != an.Instructions.Count)
                    sotsbDiffers++;
            }
        }
        output.WriteLine($"{blocks} blocks, {insns} instructions, {bytes} script bytes, {hardBytes} on hard paths; " +
                         $"CALL {string.Join(" ", calls.Select(c => $"${c:X4}"))}; PROGRAM {string.Join(" ", programs)}; " +
                         "uses " + string.Join(" ", Enumerable.Range(0x3C, 5).Select(o => $"{o:X2}×{use[o]}")) + $" 34×{use[0x34]}");

        Assert.Equal(BlockIds, ids.Order());
        Assert.Equal(25, blocks);
        // goldbox-tools ecl-check --vm ecl-cotab-1.3 (s83): 14,183 instructions, 138,330 script bytes, 134,126 hard.
        Assert.Equal(14_183, insns);
        Assert.Equal(138_330, bytes);
        Assert.Equal(134_126, hardBytes);
        // Every CALL id and PROGRAM id the scripts use is one the program implements.
        Assert.Subset(C.CallIds.Keys.Select(k => (int)k).ToHashSet(), calls.ToHashSet());
        Assert.Subset(C.ProgramIds.Keys.Select(k => (int)k).ToHashSet(), programs.Select(p => p & 0xFF).ToHashSet());
        // The PoR profile cannot read them (base $9900); SotSB's table differs at PROTECT (its stub).
        Assert.Equal(blocks, porFailures);
        Assert.True(use[EclOpcodes.Protect] == 0 || sotsbDiffers > 0);
    }
}
