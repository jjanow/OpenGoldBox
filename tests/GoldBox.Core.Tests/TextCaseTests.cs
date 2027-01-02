using GoldBox.Core.Explore;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>The clear letters' capitals (docs/clear-letters.md). The sentences are our own.</summary>
public class TextCaseTests
{
    [Theory]
    [InlineData("THE DOOR IS SHUT. YOU HEAR A VOICE! IS IT HERS?", "The door is shut. You hear a voice! Is it hers?")]
    [InlineData("AM I LATE? I'LL WAIT.", "Am I late? I'll wait.")]
    [InlineData("WAIT... THERE IS MORE.", "Wait... there is more.")]
    [InlineData("SHE PAYS 2.5 GP FOR THE 3RD MAP.", "She pays 2.5 GP for the 3rd map.")]
    public void Sentences_start_with_a_capital(string text, string want) => Assert.Equal(want, TextCase.Apply(text));

    [Theory]
    [InlineData("'WHO GOES THERE?' THE GUARD ASKS.", "'Who goes there?' the guard asks.")]
    [InlineData("HE SAYS, 'COME IN.'", "He says, 'Come in.'")]
    public void Speech_starts_anew_and_its_sentence_goes_on(string text, string want) => Assert.Equal(want, TextCase.Apply(text));

    [Theory]
    [InlineData("THE ROAD TO PHLAN IS LONG.", "The road to Phlan is long.")]
    [InlineData("PHLAN'S WALLS STAND.", "Phlan's walls stand.")]
    [InlineData("ASK LORD BANE ABOUT IT.", "Ask Lord Bane about it.")]
    [InlineData("A LORD RULES HERE.", "A lord rules here.")]
    [InlineData("THEY MET IN SOLACE.", "They met in Solace.")]
    public void Names_keep_their_capitals(string text, string want) => Assert.Equal(want, TextCase.Apply(text));

    [Fact]
    public void The_partys_names_count_too()
    {
        Assert.Equal("The wolf bites Wren Ash twice.", TextCase.Apply("THE WOLF BITES WREN ASH TWICE.", people: ["WREN ASH"]));
        Assert.Equal("The wolf bites Wren de Ash.", TextCase.Apply("THE WOLF BITES WREN DE ASH.", people: ["Wren de Ash"]));
        Assert.Equal("The wolf bites wren ash twice.", TextCase.Apply("THE WOLF BITES WREN ASH TWICE."));
    }

    [Theory]
    [InlineData("AC 5  HP 12", "AC 5  HP 12")]
    [InlineData("15,4 W 10:50", "15,4 W 10:50")]
    [InlineData("SEARCH S LOOK L SAVE F5", "Search S look L save F5")]
    [InlineData("MAP: A", "Map: A")]
    [InlineData("A B C D E F G H I J", "A B C D E F G H I J")]
    [InlineData("YOU SEE A DOOR", "You see a door")]
    [InlineData("HOME/END: WHO", "Home/End: who")]
    [InlineData("PRESS A KEY", "Press a key")]
    [InlineData("PRESS A TO GO ON", "Press A to go on")]
    [InlineData("PRESS <ENTER>/<RETURN> TO CONTINUE", "Press <Enter>/<Return> to continue")]
    [InlineData("LEFT AND/OR RIGHT", "Left and/or right")]
    public void Short_forms_and_keys_stay_capitals(string text, string want) => Assert.Equal(want, TextCase.Apply(text));

    [Theory]
    [InlineData("WRITTEN TO /home/me/Games/PoR", "Written to /home/me/Games/PoR")]
    [InlineData("FOLDER: C:\\GAMES\\POR", "Folder: C:\\GAMES\\POR")]
    [InlineData("IN .../SAVES/POR", "In .../SAVES/POR")]
    [InlineData("daYs", "Days")]
    public void A_writers_own_small_letters_stand_but_for_a_hotkeys_capital(string text, string want) => Assert.Equal(want, TextCase.Apply(text));

    [Theory]
    [InlineData("WREN OF THE ASH", "Wren of the Ash")]
    [InlineData("BOB'S SON III", "Bob's Son III")]
    [InlineData("Mac Ray", "Mac Ray")]
    public void A_listed_name_has_a_capital_on_each_word(string name, string want) => Assert.Equal(want, TextCase.Name(name));

    [Fact]
    public void A_text_goes_on_with_the_sentence_before_it_and_keeps_its_length()
    {
        Assert.Equal("and the door shuts. Dark.", TextCase.Apply("AND THE DOOR SHUTS. DARK.", midSentence: true));
        Assert.True(TextCase.EndsInsideSentence("THE DOOR IS"));
        Assert.False(TextCase.EndsInsideSentence("IT IS SHUT.'"));
        foreach (var t in new[] { "", " ", "'", "...", "A", "É", "MR. X", "D&D 3D6", "<", "//", "-" })
            Assert.Equal(t.Length, TextCase.Apply(t).Length);
    }
}
