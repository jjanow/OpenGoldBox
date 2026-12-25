using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// Every script of Gateway, the late ones too, under its own profile: each instruction and each entry vector runs without a fault, and
/// every CALL and PROGRAM is one the program knows. No playthrough: a net under the parts nobody has walked through yet.
/// </summary>
public sealed class GtsfScriptSweepTests
{
    private static List<(int Disk, int Script, byte[] Block)> Scripts(GoldBox.Data.Games.GtsfGameDirectory game)
    {
        return [.. from disk in Enumerable.Range(1, 8)
                   from script in Enumerable.Range(0, 256)
                   let block = game.LoadBlock(disk, script)
                   where block is not null
                   select (disk, script, block)];
    }

    [GtsfFact]
    public void Every_instruction_and_every_vector_of_every_script_runs() => Sweep(GtsfData.Open());

    /// <summary>The same of v1.00, eleven of whose scripts are other ones.</summary>
    [Gtsf10Fact]
    public void Every_instruction_and_every_vector_of_v1_00_runs() => Sweep(new(GtsfData.Dir10!));

    private static void Sweep(GoldBox.Data.Games.GtsfGameDirectory game)
    {
        var p = EclProfiles.Gtsf12;
        var fails = new List<string>();
        int count = 0;
        var scripts = Scripts(game);
        foreach (var (disk, script, block) in scripts)
        {
            foreach (var i in new EclAnalysis(block, p).Instructions.Values)
            {
                count++;
                int at = p.OffsetToAddress(i.Offset);
                if (i.Op == EclOpcodes.Call && !(i.Operands[0].Word is { } id && p.CallIds.ContainsKey(id)))
                    fails.Add($"{disk}/{script} ${at:X4}: CALL {i.Operands[0].Word:X4}");
                if (i.Op == EclOpcodes.Program && !p.ProgramIds.ContainsKey(i.Operands[0].Lo))
                    fails.Add($"{disk}/{script} ${at:X4}: PROGRAM {i.Operands[0].Lo}");
                Try($"{disk}/{script} ${at:X4} {i.Op:X2}", block, script, r => r.RunAt(at, 1));
            }
            for (int v = 0; v < 5; v++)
                Try($"{disk}/{script} vector {v}", block, script, r => r.Vm.RunVector(v, 5000));
        }
        Assert.Equal(26, scripts.Count);
        Assert.True(count > 5000, $"{count} instructions");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(40)));

        void Try(string where, byte[] block, int script, Func<PatchRig, EclRunResult> run)
        {
            try
            {
                var rig = new PatchRig(p, "gtsf", script, block, repaired: false);
                var end = run(rig);
                if (end.Reason is not (EclStopReason.Exit or EclStopReason.NewScript or EclStopReason.Budget or EclStopReason.ExternalStop))
                    fails.Add($"{where}: {end.Reason} {end.Message}");
            }
            catch (Exception x)
            {
                fails.Add($"{where}: {x.GetType().Name} {x.Message}");
            }
        }
    }
}
