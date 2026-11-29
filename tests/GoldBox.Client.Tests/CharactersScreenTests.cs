using GoldBox.Characters;
using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Tests;

/// <summary>The character manager screen (<see cref="CharactersScreen"/>) worked by keyboard / pad actions and the mouse.</summary>
public class CharactersScreenTests
{
    private sealed class Host : IScreenHost
    {
        public int Pops;
        public void Push(IScreen screen) { }
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static void Click(IScreen s, ActionInput input, int row)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (s.MapClick(new ScreenClick(40, row * 8 + 4, false)) is { } a)
            input.Inject(a);
        s.Update(input);
    }

    private static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "goldbox-tests", $"test-{Guid.NewGuid()}");
        Directory.CreateDirectory(d);
        return d;
    }

    private static CharacterDocument Hero(string name)
    {
        var r = PorCharacterCodec.Template();
        r[0] = (byte)name.Length;
        System.Text.Encoding.ASCII.GetBytes(name).CopyTo(r, 1);
        r[0x2F] = 2;
        r[0x98] = 3;
        r[0x2E] = 7;
        r[0x32] = r[0x11B] = 20;
        return new PorCharacterCodec().Decode(new NativeCharacter(r, [], []));
    }

    [Fact]
    public void Keys_pad_and_mouse_add_a_character_to_the_party_roster_and_take_one_in()
    {
        var dir = TempDir();
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        lib.Put(Hero("ALDO"), "import");
        var roster = Path.Combine(dir, "roster");
        PorCharacterFiles.WriteEngineRoster(roster, new PorCharacterCodec().Encode(Hero("BRIN")));
        var host = new Host();
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), host, lib, roster, Path.Combine(dir, "saves"), null);
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);

        // Keyboard / pad: ALDO is the first row; open it, ADD TO THE PARTY MENU ROSTER is its first row.
        Press(screen, input, GameAction.Confirm);
        screen.Draw(f, input);
        Press(screen, input, GameAction.Confirm);
        Assert.Contains("ALDO", File.ReadAllLines(Path.Combine(roster, "charlist.txt")));
        Assert.True(File.Exists(Path.Combine(roster, "ALDO.json")));
        Press(screen, input, GameAction.Cancel);                  // back to the list

        // Mouse: TAKE IN THE PARTY MENU ROSTER is the row after ALDO (header on row 3, ALDO on 4).
        Click(screen, input, 5);
        Assert.Equal(2, lib.List().Count());                      // BRIN in; ALDO's roster copy is the same record
        Assert.Contains(lib.List(), c => c.Name == "BRIN");
        screen.Draw(f, input);

        // Delete BRIN (second row after sorting: ALDO, BRIN), then undo from the list.
        Select(screen, input, "BRIN");
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "DELETE");
        Press(screen, input, GameAction.Confirm);                 // the question
        Press(screen, input, GameAction.Confirm);                 // YES, DELETE
        Assert.DoesNotContain(lib.List(), c => c.Name == "BRIN");
        Select(screen, input, "UNDO THE DELETE");
        Press(screen, input, GameAction.Confirm);
        Assert.Contains(lib.List(), c => c.Name == "BRIN");

        // Cancel on the list leaves the screen.
        Press(screen, input, GameAction.Cancel);
        Assert.Equal(1, host.Pops);
    }

    /// <summary>Down (keys / d-pad) until the selected row starts with <paramref name="label"/>.</summary>
    private static void Select(CharactersScreen s, ActionInput input, string label)
    {
        for (int i = 0; i < 30 && !s.SelectedLabel.StartsWith(label, StringComparison.Ordinal); i++)
            Press(s, input, GameAction.MenuDown);
        Assert.StartsWith(label, s.SelectedLabel);
    }
}
