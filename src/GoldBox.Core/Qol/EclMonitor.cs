using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Qol;

/// <summary>One line of the monitor's listing: the instruction's address, its text, and whether the PC is on it.</summary>
public sealed record EclMonitorLine(ushort Address, string Text, bool AtPc);

/// <summary>
/// The live ECL monitor's reading of the VM (phase 6 lane J, docs/debug-tools.md; after GBC's ECL_Monitor, no
/// original has one): the listing around the PC, disassembled from the live script area with the engine's decoder
/// (<see cref="EclDecoder"/>, the rules of <c>tools/scripts/ecl.py</c>), and the cells watched. Read-only: it never
/// writes the VM, never logs a diagnostic, and installs no trace.
/// </summary>
public sealed class EclMonitor
{
    private byte[]? _block;
    private EclAnalysis? _analysis;
    private int[] _starts = [];

    /// <summary>
    /// The script area as a DAX block (the 2-byte prefix the decoder expects in front, <see cref="EclProfile.ScriptPrefix"/>),
    /// with the flow analysis' instruction starts; read again whenever the area's bytes change (a new script, a script
    /// writing into itself).
    /// </summary>
    private void Refresh(EclVm vm)
    {
        var area = vm.Memory.ScriptArea;
        int prefix = vm.Profile.ScriptPrefix;
        if (_block is { } b && b.Length == prefix + area.Length && area.SequenceEqual(b.AsSpan(prefix)))
            return;
        _block = new byte[prefix + area.Length];
        area.CopyTo(_block.AsSpan(prefix));
        try
        {
            _analysis = new EclAnalysis(_block, vm.Profile);
            _starts = [.. _analysis.Instructions.Keys.Order()];
        }
        catch (Exception e) when (e is EclDecodeException or IndexOutOfRangeException or ArgumentException)
        {
            _analysis = null;
            _starts = [];
        }
    }

    /// <summary>The address the listing centres on: the instruction executing now, else the PC.</summary>
    public static ushort Focus(EclVm vm) => vm.InstructionPc ?? vm.Pc;

    /// <summary>
    /// Up to <paramref name="before"/> instructions before <paramref name="at"/> (the flow analysis' starts, so the
    /// lines before are real instruction starts where the analysis reached them) and up to <paramref name="after"/>
    /// from it, decoded one after the other from the live bytes. The line at <see cref="Focus"/> is marked.
    /// </summary>
    public IReadOnlyList<EclMonitorLine> Listing(EclVm vm, ushort at, int before, int after)
    {
        Refresh(vm);
        var p = vm.Profile;
        var block = _block!;
        ushort focus = Focus(vm);
        int start = p.AddressToOffset(at);
        var lines = new List<EclMonitorLine>();
        int i = Array.BinarySearch(_starts, start);
        if (i < 0)
            i = ~i;
        for (int k = Math.Max(0, i - before); k < i; k++)
        {
            int off = _starts[k];
            var ins = Decode(block, off, p);
            if (ins is null || off + ins.Size > start)
                continue; // an overlapping start (an IF-skip into the middle of the next instruction)
            lines.Add(new EclMonitorLine(p.OffsetToAddress(off), Format(ins), p.OffsetToAddress(off) == focus));
        }
        int o = start;
        for (int n = 0; n < after && o >= p.ScriptPrefix && o < block.Length; n++)
        {
            var ins = Decode(block, o, p);
            ushort a = p.OffsetToAddress(o);
            if (ins is null)
            {
                lines.Add(new EclMonitorLine(a, "DB $" + block[o].ToString("X2", CultureInfo.InvariantCulture) + " ; does not decode", a == focus));
                o++;
                continue;
            }
            lines.Add(new EclMonitorLine(a, Format(ins), a == focus));
            o += ins.Size;
        }
        return lines;
    }

    private static EclInstruction? Decode(byte[] block, int off, EclProfile p)
    {
        try
        {
            return EclDecoder.DecodeInstruction(block, off, p);
        }
        catch (Exception e) when (e is EclDecodeException or IndexOutOfRangeException or ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    /// <summary>The previous instruction start before <paramref name="at"/> (scrolling up), or <paramref name="at"/>.</summary>
    public ushort Previous(EclVm vm, ushort at)
    {
        Refresh(vm);
        int start = vm.Profile.AddressToOffset(at);
        int i = Array.BinarySearch(_starts, start);
        if (i < 0)
            i = ~i;
        return i > 0 ? vm.Profile.OffsetToAddress(_starts[i - 1]) : at;
    }

    /// <summary>The instruction after the one at <paramref name="at"/> (scrolling down), or <paramref name="at"/>.</summary>
    public ushort Next(EclVm vm, ushort at)
    {
        Refresh(vm);
        int off = vm.Profile.AddressToOffset(at);
        if (off < vm.Profile.ScriptPrefix || off >= _block!.Length)
            return at;
        var ins = Decode(_block, off, vm.Profile);
        int next = off + (ins?.Size ?? 1);
        return next < _block.Length ? vm.Profile.OffsetToAddress(next) : at;
    }

    /// <summary>An operand as <c>ecl.py</c>'s <c>fmt_operand</c> writes it.</summary>
    public static string FormatOperand(EclInstruction ins, int i)
    {
        var o = ins.Operands[i];
        if (ins.Role(i) == "target")
            return o.Type == 0 ? $"#{o.Lo} ;target undefined (type 0)" : "L" + Hex4(o.Word ?? 0);
        return o.Type switch
        {
            0 => "#" + o.Lo.ToString(CultureInfo.InvariantCulture),
            2 => "#$" + Hex4(o.Word ?? 0) + ".w",
            1 => "[$" + Hex4(o.Word ?? 0) + "]",
            3 => "[$" + Hex4(o.Word ?? 0) + "].w",
            0x80 => "\"" + (o.Text ?? "").Replace("\"", "\\\"", StringComparison.Ordinal) + "\"",
            0x81 => "str[$" + Hex4(o.Word ?? 0) + "]",
            _ => "?" + o.Type.ToString("X2", CultureInfo.InvariantCulture) + ":" + o.Lo.ToString(CultureInfo.InvariantCulture),
        };
    }

    /// <summary>An instruction as <c>ecl.py</c>'s <c>fmt_insn</c> writes it (no hex, no analysis notes but the handler's).</summary>
    public static string Format(EclInstruction ins)
    {
        var ops = string.Join(", ", Enumerable.Range(0, ins.Operands.Count).Select(i => FormatOperand(ins, i)));
        var txt = ops.Length > 0 ? ins.Mnemonic.PadRight(10) + " " + ops : ins.Mnemonic;
        return ins.Handled ? txt : txt + "    ; no handler in the program";
    }

    private static string Hex4(ushort v) => v.ToString("X4", CultureInfo.InvariantCulture);

    /// <summary>
    /// A watched cell's value as the monitor shows it, without side effects: a cell area's stored value
    /// (<see cref="EclMemory.Cell"/>, no character-view redirection), or for the special addresses with a defined read
    /// (<see cref="EclMemory.SpecialReads"/>: the position cells) the read itself. Null for any other address.
    /// </summary>
    public static ushort? Watch(EclMemory m, ushort address) =>
        m.Profile.Name == EclProfiles.Pod110Name && PodPosition.Contains(address) ? m.Read(address) : m.Cell(address) ?? (EclMemory.SpecialReads.Contains(address) ? m.Read(address) : null);

    /// <summary>PoD's position cells (the reader's special cells <c>tpov_0055:0929</c>): x $0034, y $0035, facing $0011, the wall
    /// ahead $0032, the event byte $002D.</summary>
    private static readonly ushort[] PodPosition = [0x0034, 0x0035, 0x0011, 0x0032, 0x002D];

    /// <summary>The cells watched by default: the position ($C04B–$C04F), the step's cells ($6DC9 cancel, $6DCA search,
    /// $6DD5 edge), the square before the step and the previous script ($49F0–$49F2), no area map ($49FB), 3D view ($49E6).</summary>
    public static readonly ushort[] DefaultWatch =
        [0xC04B, 0xC04C, 0xC04D, 0xC04E, 0xC04F, 0x6DC9, 0x6DCA, 0x6DD5, 0x49F0, 0x49F1, 0x49F2, 0x49FB, 0x49E6];

    /// <summary>
    /// The default for a game's profile: PoR's <see cref="DefaultWatch"/>; on the later games (whose cells sit
    /// elsewhere, so PoR's list showed <c>----</c> there) the position and the profile's own cells: the map-loaded
    /// clear (SotSB $7EC9), the script ($4BF2), the map ($4BC5) and the 3D view ($4BE6) (<see cref="EclCells"/>).
    /// </summary>
    public static IReadOnlyList<ushort> DefaultWatchFor(EclProfile? p) =>
        p is null || p.Name == EclProfiles.Por13Name || p.Cells.OldScriptId == 0x49F2
            ? DefaultWatch
            : p.Name == EclProfiles.Pod110Name
            ? [.. PodPosition, p.Cells.MapLoadedClear, p.Cells.OldScriptId, p.Cells.MapId, p.Cells.ViewFlag]
            : [0xC04B, 0xC04C, 0xC04D, 0xC04E, 0xC04F, p.Cells.MapLoadedClear, p.Cells.OldScriptId, p.Cells.MapId, p.Cells.ViewFlag];
}
