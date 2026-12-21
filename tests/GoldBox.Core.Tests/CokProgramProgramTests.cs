using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using static GoldBox.Core.Tests.Support.Opnd;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's ECL PROGRAM <c>tpov_003e:3473</c> and the camp it runs for 9, <c>tpov_003e:3403</c>, against the program on
/// made-up states (tools/scripts/cok_program_oracle.py): the operand's low byte picks the branch, 9 runs vector 2, the
/// camp, vector 3 when the camp answers non-zero, puts the current vector back and EXITs only while $4C38 is 0; any
/// other value goes to the host (0: the hall). The redraws the program makes around these (tpov_00e6:2c17,
/// tpov_0102:00ba, tpov_0096:0005, gated on $4BE6, $4C38 and DS:6E00) are presentation and are only checked to come in
/// the oracle's order here, not against the Client.
/// </summary>
public class CokProgramProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("program.json");
    private const int F = 0x4C40; // a free global word

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/program.json";
        }
    }

    [OracleFact]
    public void Program_3473_and_camp_3403_match_the_program()
    {
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        int n = 0, camps = 0, exits = 0;
        var fails = new List<string>();
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            int v = c.GetProperty("v").GetInt32(), guard = c.GetProperty("guard").GetInt32();
            int flag = c.GetProperty("flag").GetInt32(), pc = c.GetProperty("pc").GetInt32();
            var trace = c.GetProperty("trace").EnumerateArray().Select(t => t.GetString()!).ToList();
            var after = c.GetProperty("after");
            bool camp = trace.Contains("camp"), exit = trace.Contains("exit");
            var vectors = trace.Where(t => t.StartsWith("vector ")).Select(t => int.Parse(t[7..])).ToList();
            // The program's own bookkeeping: the vector word and DS:8858 put back, the camp after the setup.
            if (after.GetProperty("4B43").GetInt32() != pc || after.GetProperty("8858").GetInt32() != c.GetProperty("d8858").GetInt32())
                fails.Add($"case {n}: the oracle does not restore DS:4B43 / DS:8858");
            if (camp && (vectors.Count < 1 || vectors[0] != c.GetProperty("v2").GetInt32()
                         || (vectors.Count == 2) != (flag != 0) || (vectors.Count == 2 && vectors[1] != c.GetProperty("v3").GetInt32())))
                fails.Add($"case {n}: vectors {string.Join(",", vectors)}");

            var asm = new EclAsm(0x8000)
                .Op(EclOpcodes.Save, Imm8(1), Mem(F))
                .Op(EclOpcodes.Program, Imm16((ushort)(v | (n * 37 & 0xFF) << 8))) // a high byte the program ignores
                .Op(EclOpcodes.Save, Imm8(9), Mem(F))
                .Op(EclOpcodes.Exit)
                .Label("v2").Op(EclOpcodes.Save, Imm8(2), Mem(F + 1)).Op(EclOpcodes.Exit)
                .Label("v3").Op(EclOpcodes.Save, Imm8(3), Mem(F + 2)).Op(EclOpcodes.Exit)
                .Vector(2, "v2").Vector(3, "v3");
            var rig = VmRig.Of(asm, null, m => m.Write(0x4C38, (ushort)guard), EclProfiles.Cok12);
            if (v == 9)
                rig.Host.CampInterrupted.Enqueue(flag != 0);
            var reason = rig.Run().Reason;
            string got = $"exit {rig[F] == 1}/{reason} vector2 {rig[F + 1] == 2} vector3 {rig[F + 2] == 3} calls {string.Join(",", rig.Host.Calls)}";
            string want = $"exit {exit}/{(exit ? EclStopReason.Exit : reason)} vector2 {camp} vector3 {vectors.Count == 2} calls Program {v}";
            if (got != want)
                fails.Add($"case {n} v {v} guard {guard} flag {flag}: {got} | program {want}");
            n++;
            camps += camp ? 1 : 0;
            exits += exit ? 1 : 0;
        }
        Assert.True(n >= 300 && camps >= 50 && exits >= 30, $"{n} cases, {camps} camps, {exits} exits");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }
}
