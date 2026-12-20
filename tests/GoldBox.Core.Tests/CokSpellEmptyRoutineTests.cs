using System.IO;
using System.Linq;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>CoK's own spell routines (tpov_00ba, lane s220-E) are empty frames in the program: 55 89 E5 (push bp; mov
/// bp,sp), optionally 83 EC n / 81 EC nn (sub sp) and 89 EC (mov sp,bp), then 5D CB (pop bp; retf).</summary>
public class CokSpellEmptyRoutineTests
{
    [CokFact]
    public void Empty_routines_are_empty_frames_in_GAME_OVR()
    {
        var dir = CokData.Dir!;
        var file = Directory.EnumerateFiles(dir).FirstOrDefault(f => Path.GetFileName(f).Equals("GAME.OVR", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(file);
        var bytes = File.ReadAllBytes(file!);

        foreach (var r in FightSpells.CokEmptyRoutines)
        {
            int off = 0x2DC0B + (int)(r & 0xFFFF);
            string name = r.ToString("x8");
            Assert.True(off + 10 < bytes.Length, $"routine {name} offset out of range");
            Assert.True(bytes[off] == 0x55 && bytes[off + 1] == 0x89 && bytes[off + 2] == 0xE5, $"routine {name}: expected push bp; mov bp,sp at {off:x}");
            int p = off + 3;
            if (bytes[p] == 0x83 && bytes[p + 1] == 0xEC)
            {
                p += 3;
                Assert.True(bytes[p] == 0x89 && bytes[p + 1] == 0xEC, $"routine {name}: expected mov sp,bp after sub sp,imm8 at {p:x}");
                p += 2;
            }
            else if (bytes[p] == 0x81 && bytes[p + 1] == 0xEC)
            {
                p += 4;
                Assert.True(bytes[p] == 0x89 && bytes[p + 1] == 0xEC, $"routine {name}: expected mov sp,bp after sub sp,imm16 at {p:x}");
                p += 2;
            }
            Assert.True(bytes[p] == 0x5D && bytes[p + 1] == 0xCB, $"routine {name}: expected pop bp; retf at {p:x}");
        }
    }

    [Fact]
    public void Own_table_entries_are_the_empty_routines()
    {
        var own = FightSpells.CokRoutines
            .Where(e => e.Kind == CokEffectKind.Own)
            .Select(e => e.Routine)
            .Distinct()
            .OrderBy(x => x)
            .ToArray();

        var empty = FightSpells.CokEmptyRoutines.OrderBy(x => x).ToArray();
        Assert.Equal(empty, own);
    }
}
