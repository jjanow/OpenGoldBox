using GoldBox.Client.Play;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// The Client's PoD item words (<see cref="PodModule.Resources"/>: the imported module's text keys) equal the program's
/// word table that the name routine tpov_00ec:0484 reads (<see cref="PodItemNames.Word"/> on DS:333F), so the Client's
/// names (<c>ItemNames.Compose(pod)</c>) are the oracle-checked <see cref="PodItemNames"/> on the same words.
/// </summary>
public class PodItemWordsTests
{
    [Fact]
    public void The_module_item_words_equal_the_program_word_table()
    {
        if (!PodData.Present)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var r = PodModule.Resources(GameModule.OpenContent(dir));
        var recalc = PodProgram.RecalcFor(PodData.Dir!)!;
        Assert.True(r.PodItemNames);
        var diff = new List<string>();
        // Words 1..127 match; 128 and up read past the words into other data (strings, tables) in the program, which
        // the module keeps empty; no shipped item names one (ITEM0's templates go up to word 125, the monsters' items to 124,
        // the random scroll uses 0x66 / 0x27 / 0x28; s215).
        for (int w = 1; w <= 127; w++)
            if (PodItemNames.Word(recalc.D, w) != r.ItemWord(w))
                diff.Add($"{w}: [{PodItemNames.Word(recalc.D, w)}] vs [{r.ItemWord(w)}]");
        Assert.True(diff.Count == 0, string.Join("\n", diff));
    }
}
