using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>The shell's combat line: its two rows and the Alt words on row 23.</summary>
public class CombatLineTests
{
    [Fact]
    public void The_alt_words_are_magic_all_quick_and_alt_x()
    {
        var keys = CombatScreen.AltKeys();
        Assert.Equal(["MAGIC", "ALL-QUICK", "ALT-X"], keys.Words);
        Assert.Contains(CombatChooser.AnswerAltX, keys.Answers);
    }

    /// <summary>PoD's turn menu also takes the extended 0x20 (Alt-D): MANUAL on row 23 for the mouse; and the menu's
    /// words come from the program's DS:2F8C line, split at spaces and the second row's '@'.</summary>
    [Fact]
    public void Pods_menu_offers_manual_and_reads_its_own_words()
    {
        var pod = CombatScreen.AltKeys(pod: true);
        Assert.Equal(["MAGIC", "ALL-QUICK", "ALT-X", "MANUAL"], pod.Words);
        Assert.Equal(CombatChooser.AnswerPartyManual, pod.Answers[3]);
        var words = CombatChooser.PodWords("Move Aim Use Cast Turn Guard Quick@Delay Bandage View Speed End", 12);
        Assert.NotNull(words);
        Assert.Equal("Delay", words[GoldBox.Core.Game.FightMenu.PodDelay]);
        Assert.Equal("End", words[GoldBox.Core.Game.FightMenu.PodEnd]);
        Assert.Null(CombatChooser.PodWords("Move Aim", 12));
    }

    /// <summary>The shell's combat line in two rows (PoD's DS:2F8C layout): the words up to Quick on row 23, the rest
    /// on row 24; Up / Down (tpov_0108:0d75) take the lit word to the other row, kept within the rows.</summary>
    [Fact]
    public void The_combat_line_has_two_rows_split_after_quick()
    {
        FightCommand[] e = [FightCommand.Move, FightCommand.Aim, FightCommand.Guard, FightCommand.Quick, FightCommand.Delay,
            FightCommand.View, FightCommand.Speed, FightCommand.End];
        Assert.Equal(4, CombatChooser.SecondRow(e));
        Assert.Equal(4, CombatScreen.OtherRow(0, 4, 8)); // Move -> Delay
        Assert.Equal(7, CombatScreen.OtherRow(3, 4, 8)); // Quick -> End
        Assert.Equal(1, CombatScreen.OtherRow(5, 4, 8)); // View -> Aim
        Assert.Equal(2, CombatScreen.OtherRow(6, 4, 8)); // Speed (lit 7) -> lit 3, Guard
        Assert.Equal(5, CombatScreen.OtherRow(1, 4, 6)); // Aim -> the last word when row 2 is shorter
    }
}
