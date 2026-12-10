// Does any Curse ECL script cue a sound (CALL $B200) and then read a DAX block before the sound ends (s151, sound.md
// §6.2 "Disk loads")? The DAX loader root:64a8 sends command 0 (tune 0: silence) before each block read, so a
// read straight after the call would cut the sound on any machine. Lists every CALL $B200 in every block with the
// instructions that can run after it (every jump) until the next CALL $B200 or an end, and flags the opcodes
// whose handlers may read blocks (Curse's own opcode names, EclOpcodes; a wide set).
// Usage: dotnet run tools/scripts/cotab_sound_before_load_scan.cs -- GOLDBOX_COTAB_DIR
// s151 result: 19 calls in 9 blocks, all the step (tune 9, 33.8 ms; $03DE never 10), each followed by CALL $2E10
// (tpov_003c:2f23's redraw: no path to root:64a8, retrore callgraph) and DELAY (root:57f9, game speed x 100 ms)
// before any read. Within 40 instructions (every jump followed; a RETURN to the caller is not) two paths reach a
// read, after the walk's loop ends (ECL3 block 16 $996B: SETUPMON / PICTURE; ECL4 block 34 $8133: PICTURE).
// No read straight after a sound: settled by rule (b) (sound.md 6.2).
#:project ../../src/GoldBox.Data/GoldBox.Data.csproj
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Games;
var dir = new CotabGameDirectory(args[0]);
var prof = EclProfiles.Cotab13;
// Opcodes whose handlers reach a block read (PoR's names; Curse keeps them): pictures, wall sets, monsters, the next
// script, the fight (its overlay loads), the shops' and the training hall's art.
var loads = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
{
    "PICTURE", "LOADPIECES", "LOADMON", "LOADFILES", "LOADCHAR", "NEWECL", "COMBAT", "SETUPMON", "SPRITEOFF",
    "TREASURE", "ENCMENU", "PARLEY", "APPROACH", "PROGRAM",
};
var ends = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "EXIT", "RETURN", "STOP", "END" };
int blocks = 0, calls = 0, risky = 0;
var after = new Dictionary<string, int>();
foreach (var (disk, file) in dir.EclFiles())
foreach (var e in file.Entries)
{
    var b = file.Decode(e);
    blocks++;
    var an = new EclAnalysis(b, prof);
    var ins = an.Instructions;
    foreach (var (off, i) in ins.OrderBy(kv => kv.Key))
    {
        if (!i.Mnemonic.Equals("CALL", StringComparison.OrdinalIgnoreCase) || i.Operands.Count == 0 ||
            i.Operands[0].Word is not { } w || (w != 0xB200 && w != 0x3201))
            continue;
        calls++;
        // The sound it picks: the last SAVE into $03DE before it (straight-line, in this block), 10 = tune 10 (DS:25C4,
        // 340 ms on the speaker), else the step's tune 9 (34 ms).
        string pick = "?";
        foreach (var (po, pi) in ins.Where(kv => kv.Key < off).OrderByDescending(kv => kv.Key).Take(6))
            if (pi.Mnemonic.Equals("SAVE", StringComparison.OrdinalIgnoreCase) && pi.Operands.Count == 2 &&
                pi.Operands[1].Word == 0x03DE)
            {
                pick = (pi.Operands[0].Word is { } v ? $"{v}" : $"{pi.Operands[0].Lo}") + (pi.Operands[0].IsMemory ? " (a variable)" : "");
                break;
            }
        // Every path from the call, breadth first: an IF runs the next instruction or skips it, GOTO / GOSUB jump
        // (GOSUB also returns past itself); a path ends at a block-reading opcode (flagged), the next CALL $B200 (it
        // restarts the sound anyway), an end or 40 steps. DELAY is followed through: at game speed 0 root:57f9 waits
        // nothing.
        var path = new List<string>();
        bool load = false;
        var seen = new HashSet<int>();
        var todo = new Queue<(int At, int Depth)>();
        todo.Enqueue((off + i.Size, 0));
        while (todo.Count > 0)
        {
            var (at, depth) = todo.Dequeue();
            if (depth >= 40 || !seen.Add(at) || !ins.TryGetValue(at, out var n))
                continue;
            string m = n.Mnemonic;
            string word = n.Operands.Count > 0 && n.Operands[0].Word is { } x ? $" {x:X4}" : "";
            path.Add($"{prof.OffsetToAddress(at):X4} {m}{word}");
            if (depth == 0)
                after[m] = after.GetValueOrDefault(m) + 1;
            if (loads.Contains(m))
            {
                load = true;
                continue;
            }
            if (m.Equals("CALL", StringComparison.OrdinalIgnoreCase) && n.Operands.Count > 0 &&
                n.Operands[0].Word is 0xB200 or 0x3201)
                continue;
            if (ends.Contains(m))
                continue;
            int next = at + n.Size;
            // Successors as EclAnalysis takes them: every jump target operand (GOTO, GOSUB, ON GOTO, ON GOSUB), the
            // next instruction unless the opcode ends the flow, an IF's skip past the next instruction.
            for (int o = 0; o < n.Operands.Count; o++)
                if (n.Role(o) == "target" && n.Operands[o].Word is { } t)
                    todo.Enqueue((prof.AddressToOffset(t), depth + 1));
            if (!m.Equals("GOTO", StringComparison.OrdinalIgnoreCase))
                todo.Enqueue((next, depth + 1));
            if (m.StartsWith("IF", StringComparison.OrdinalIgnoreCase) && ins.TryGetValue(next, out var skipped))
                todo.Enqueue((next + skipped.Size, depth + 1));
        }
        if (load)
            risky++;
        Console.WriteLine($"ECL{disk} block {e.Id} {prof.OffsetToAddress(off):X4} ({an.Reached[off]}){(load ? " LOAD" : "")} $03DE={pick}: {string.Join(" ; ", path)}");
    }
}
Console.WriteLine($"blocks {blocks}, CALL $B200 {calls}, followed by a block read {risky}");
Console.WriteLine("first instruction after: " + string.Join(", ", after.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}")));
