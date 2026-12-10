using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab.Dosbox;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>A theory that needs the Curse files and the golden traces (tests/fixtures-private/cotab/dosbox-v1.3).</summary>
public sealed class CotabTraceTheoryAttribute : TheoryAttribute
{
    public CotabTraceTheoryAttribute()
    {
        if (!CotabData.Present || CotabTraces.Fixtures is null)
            Skip = CotabData.SkipReason;
    }
}

internal static class CotabTraces
{
    public static string? Fixtures { get; } =
        CotabData.Fixtures is { } f && Directory.Exists(Path.Combine(f, "dosbox-v1.3")) ? Path.Combine(f, "dosbox-v1.3") : null;
}

/// <summary>
/// The Curse v1.3 golden traces (DOSBox-X, ECLTRACE.COM: docs/re/dosbox-trace-method.md "Curse of the Azure Bonds"):
/// the headless VM with <c>ecl-cotab-1.3</c> follows each one instruction for instruction (PC, opcode, flags, script
/// id, disk byte), with every roll searched.
/// </summary>
public class CotabTraceCompareTests(ITestOutputHelper output)
{
    [CotabTraceTheory]
    [InlineData("start_load", 0)]      // new game: script 1 from disk 2, two "press Return" menus
    [InlineData("start_walk", 0)]      // refused step, camp (vector 2), turn, step onto the inn
    [InlineData("shop", 0)]            // general store: TREASURE + COMBAT hand the shop to the host
    [InlineData("refused_edge", 1)]    // vector 1 rolls RANDOM 100
    [InlineData("disk_change", 0)]     // $7F12 = 1, NEWECL 80: overland script on disk 1
    [InlineData("dungeon", 2)]         // script 16 on disk 3: two steps, camp
    [InlineData("mapless_18", 0)]
    [InlineData("mapless_33", 1)]
    [InlineData("mapless_35", 1)]      // tavern, back to 32 by NEWECL; the map is not in memory after this Load
    [InlineData("mapless_48", 0)]      // LOADCHAR, FINDITEM, DESTROY ITEMS, then disk 1 / script 80
    [InlineData("combat", 0)]          // CLRMON, LOADMON, COMBAT (host), the step and vector 1 after the fight
    [InlineData("encmenu", 1)]         // ENCMENU in 3D: Advance, Advance, Combat at distance 0 (s151)
    [InlineData("encmenu_overland", 0)] // ENCMENU on the overland at the Load (s151)
    [InlineData("camp_newecl", 0)]     // interrupted rest: vector 3's NEWECL, followed at the next key (s151)
    public void Trace_matches(string name, int rolls)
    {
        var s = CotabGoldenTraces.Find(name)!;
        var program = GoldBox.Characters.CotabProgram.Open(CotabData.Dir!);
        var r = new CotabTraceReplay(CotabTraces.Fixtures!, new PorGameDirectory(CotabData.Dir!))
        {
            ConfigureVm = vm => GoldBox.Characters.CotabVmHooks.Attach(vm, program, faithful: true),
        }.Compare(s);
        output.WriteLine(r.ToString());
        Assert.True(r.Outcome == CaptureOutcome.Match, r.ToString());
        Assert.Equal(r.TraceTotal, r.TraceMatched);
        Assert.True(r.TraceTotal > 0);
        Assert.Equal(rolls, r.Rolls.Count);
    }

    [Fact]
    public void Trace_lines_carry_script_and_disk_when_present()
    {
        Assert.Equal(new E9TraceLine(0x823E, 0x20, 0x31, 3, 1), E9TraceLine.Parse("Bochs port E9h: E 823E 20 31 03 01"));
        Assert.Equal(new E9TraceLine(0x9A5E, 0x09, 0x2A), E9TraceLine.Parse("E 9A5E 09 2A"));
        Assert.Null(E9TraceLine.Parse("Logging: opened logfile"));
        Assert.Equal("E 823E 20 31 03 01", new E9TraceLine(0x823E, 0x20, 0x31, 3, 1).ToString());
    }

    [Fact]
    public void A_new_game_load_starts_script_1_from_the_disk()
    {
        // Area loop OVR 0x40A2–0x4109: $4BF2 = 0 (the shipped save A) starts script 1, read from ECL<disk>; the saved
        // script bytes are not used.
        var block = new byte[] { 0x88, 0x13, 1, 1, 0x14, 0x80, 1, 1, 0x14, 0x80, 1, 1, 0x14, 0x80, 1, 1, 0x14, 0x80, 1, 1, 0x14, 0x80, 0x00 };
        var m = new EclMemory(profile: EclProfiles.Cotab13) { Disk = 2 };
        m.ScriptArea.Fill(0x1F); // stale bytes that would hang if run
        var host = new ScriptedEclHost();
        var vm = new EclVm(m, host) { Scripts = new Blocks(2, 1, block) };
        var r = vm.RunLoadedGame();
        Assert.Equal(EclStopReason.Exit, r.Reason);
        Assert.Equal(1, vm.CurrentScript);
        Assert.Equal(1, m.Read(0x4BF2)); // written after vector 4 (no NEWECL)
    }

    private sealed class Blocks(int disk, int id, byte[] block) : IEclScriptSource
    {
        public byte[]? LoadBlock(int d, int script) => d == disk && script == id ? block : null;
    }
}
