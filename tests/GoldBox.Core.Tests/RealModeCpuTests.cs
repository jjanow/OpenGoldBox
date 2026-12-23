using System.Globalization;
using GoldBox.Core.Sound;

namespace GoldBox.Core.Tests;

/// <summary>
/// <see cref="RealModeCpu"/> against an 8086 emulator, one instruction at a time: every form the four music drivers of The Dark Queen of
/// Krynn use, with random registers, operands and flags (<c>tools/scripts/ail_cpu_oracle.py</c>; no game data in the cases).
/// </summary>
public sealed class RealModeCpuTests
{
    private sealed class Ports : ISoundPorts
    {
        public readonly List<string> Writes = [];
        public void Out(int port, byte value) => Writes.Add($"{port:x}:{value:x2}");
        public byte In(int port) => (byte)(port * 7 + 1);
    }

    private static string CasesPath()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "GoldBox.Core.Tests", "Fixtures", "real-mode-cpu.txt") is var p && File.Exists(p))
                return p;
        throw new FileNotFoundException("real-mode-cpu.txt");
    }

    [Fact]
    public void Every_instruction_form_the_drivers_use_does_what_the_8086_does()
    {
        var fresh = new byte[0x20000];
        for (int i = 0; i < fresh.Length; i++)
            fresh[i] = (byte)(i * 73 + (i >> 8) * 31 + 5);
        var ports = new Ports();
        var cpu = new RealModeCpu(fresh.Length, ports);
        var wrong = new List<string>();
        int cases = 0;
        foreach (var line in File.ReadLines(CasesPath()))
        {
            var part = line.Split('|', StringSplitOptions.TrimEntries);
            if (part.Length < 6)
                continue;
            cases++;
            ushort[] Words(string s) => [.. s.Split(' ').Select(w => ushort.Parse(w, NumberStyles.HexNumber))];
            var before = Words(part[1]);
            var after = Words(part[2]);
            int defined = int.Parse(part[3], NumberStyles.HexNumber);
            fresh.CopyTo(cpu.Memory, 0);
            ports.Writes.Clear();
            for (int i = 0; i < 8; i++)
                cpu.Registers[i] = before[i];
            for (int i = 0; i < 4; i++)
                cpu.Segments[i] = before[8 + i];
            cpu.Ip = before[12];
            cpu.Flags = before[13];
            var code = Convert.FromHexString(part[0]);
            code.CopyTo(cpu.Memory, before[9] * 16 + before[12]);
            var expected = (byte[])cpu.Memory.Clone();
            foreach (var w in part[4].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var at = w.Split('=');
                expected[int.Parse(at[0], NumberStyles.HexNumber)] = byte.Parse(at[1], NumberStyles.HexNumber);
            }
            try
            {
                cpu.Step();
            }
            catch (RealModeFault e)
            {
                wrong.Add($"{part[0]}: {e.Message}");
                continue;
            }
            ushort[] now = [.. Enumerable.Range(0, 8).Select(i => cpu.Registers[i]), .. Enumerable.Range(0, 4).Select(i => cpu.Segments[i]), cpu.Ip];
            if (!now.AsSpan().SequenceEqual(after.AsSpan(0, 13)))
                wrong.Add($"{part[0]}: registers {string.Join(' ', now.Select(v => v.ToString("x")))}, not {part[2]} (from {part[1]})");
            else if (((cpu.Flags ^ after[13]) & defined) != 0)
                wrong.Add($"{part[0]}: flags {cpu.Flags:x}, not {after[13]:x} (defined {defined:x})");
            else if (!cpu.Memory.AsSpan().SequenceEqual(expected))
                wrong.Add($"{part[0]}: memory");
            else if (string.Join(' ', ports.Writes) != part[5])
                wrong.Add($"{part[0]}: ports {string.Join(' ', ports.Writes)}, not {part[5]}");
        }
        Assert.True(cases > 1500, $"{cases} cases");
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {cases}:\n" + string.Join("\n", wrong.Take(20)));
    }

    [Fact]
    public void An_unknown_instruction_or_an_endless_loop_is_a_fault()
    {
        var cpu = new RealModeCpu(0x20000, new Ports());
        cpu.Segments[RealModeCpu.SS] = 0x1000;
        cpu.Registers[RealModeCpu.SP] = 0xFFF0;
        cpu.Memory[0x100] = 0x0F;
        Assert.Throws<RealModeFault>(() => cpu.CallFar(0, 0x100, 1000));
        cpu.Memory[0x100] = 0xEB;
        cpu.Memory[0x101] = 0xFE;
        Assert.Throws<RealModeFault>(() => cpu.CallFar(0, 0x100, 1000));
    }
}
