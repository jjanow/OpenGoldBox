using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Pools of Darkness VM profile <c>ecl-pod-1.10</c> (docs/re/survey-pod.md section 3): its data, the decoder under
/// it, and (with <c>GOLDBOX_POD_DIR</c>) every PoD script block.
/// </summary>
public class PodProfileTests
{
    private static EclProfile P => EclProfiles.Pod110;

    [Fact]
    public void Registry_has_the_pod_profile_by_name()
    {
        Assert.Same(P, EclProfiles.Get("ecl-pod-1.10"));
        Assert.Equal(EclHandlerSet.Pod, P.Handlers);
        Assert.Same(P, new EclMemory(profile: P).Profile); // the headless VM runs it
        Assert.False(GoldBox.Data.Module.GameModule.Playable(P)); // the game host does not play it yet
    }

    [Fact]
    public void Layout_is_the_redesigned_memory()
    {
        Assert.Equal(0x8000, P.ScriptBase);
        Assert.Equal(0x9DFF, P.ScriptEnd);
        Assert.Equal(["globals", "record", "script"], P.Regions.Select(r => r.Name));
        Assert.Equal([1024, 1024, 7680], P.Regions.Select(r => r.Cells));
        Assert.Equal([true, false, false], P.Regions.Select(r => r.Saved));
        Assert.Equal(EclOperandWidthRule.FromOperandType, P.OperandWidth);
        Assert.Equal(EclUnmappedRead.Zero, P.UnmappedRead);
        Assert.Equal(EclCharacterView.PodRecordWindow, P.CharacterView);
        Assert.Equal(0x1FE, P.RecordSize);
        Assert.Null(P.DiskCell);
    }

    [Fact]
    public void Opcode_table_and_if_skip_are_the_programs()
    {
        var t = P.Opcodes;
        // Dispatcher OVR 0x28CB: 0x00–0x41 all handled, 0x1F included; nothing above.
        Assert.All(Enumerable.Range(0, 0x42), op => Assert.True(t.IsHandled((byte)op), $"{op:X2}"));
        Assert.All(Enumerable.Range(0x42, 256 - 0x42), op => Assert.False(t.IsHandled((byte)op)));
        int[] counts =
        [
            0, 1, 1, 2, 3, 3, 3, 3, 2, 2, 1, 3, 4, 0, 1, 2, 2, 1, 1, 0, 4, 3, 0, 0, 0, 0, 0, 0, 0, 0, 6, 1, // 00–1F
            1, 2, 0, 0, 0, 2, 2, 4, 3, 0, 3, 2, 1, 1, 5, 3, 3, 2, 1, 0, 2, 3, 2, 2, 1, 1, 0, 3, 1, 0, 0, 1, // 20–3F
            1, 2,                                                                                          // 40–41
        ];
        Assert.Equal(counts, Enumerable.Range(0, 0x42).Select(op => t.Get((byte)op)!.FixedCount));
        // IF-skip OVR 0x7A4F: the survey's column; the mis-skips are the variadic rows, CLOCK and ADDNPC.
        Assert.Equal([0x15, 0x25, 0x26, 0x27, 0x2B, 0x31, 0x34, 0x36], t.MisSkips.Select(b => (int)b));
        Assert.Equal(4, t.SkipCount(EclOpcodes.SetupMon));
        Assert.Equal(1, t.SkipCount(EclOpcodes.Undefined1F));
        Assert.Equal(EclVariadic.Treasure, t.Get(EclOpcodes.Treasure)!.Variadic);
        Assert.Equal(3, t.Get(EclOpcodes.Treasure)!.CountOperandIndex);
        Assert.Contains((byte)0x23, P.EndsRun);
    }

    [PodFact]
    public void Every_pod_block_decodes_as_the_survey_counted()
    {
        var dir = PodData.Open();
        int blocks = 0, insns = 0;
        foreach (var (disk, file) in dir.EclFiles())
        {
            Assert.Equal(1, disk); // one ECL1.DAX holds every script
            foreach (var e in file.Entries)
            {
                var b = file.Decode(e);
                Assert.Equal(0x1388, b[0] | (b[1] << 8));
                var an = new EclAnalysis(b, P);
                Assert.Empty(an.Errors);
                Assert.Empty(an.Overlaps);
                Assert.Empty(an.Unhandled);
                Assert.Empty(an.Hazards);
                var vec = EclDecoder.Vectors(b, P);
                Assert.All(vec, x => Assert.InRange(x.Operand.Word!.Value, P.ScriptBase, P.ScriptEnd));
                Assert.Equal((ushort)0x8014, vec[P.InitVector].Operand.Word);
                blocks++;
                insns += an.Instructions.Count;
            }
        }
        Assert.Equal(56, blocks);
        Assert.Equal(33721, insns); // survey-pod.md section 3.4, decoder check
    }
}
