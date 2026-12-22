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
        public readonly Stack<IScreen> Pushed = new();
        public void Push(IScreen screen) => Pushed.Push(screen);
        public void Pop()
        {
            if (!Pushed.TryPop(out _))
                Pops++;
        }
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
        return GoldBox.Core.Tests.Support.TestTemp.Create("test-", "D");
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

    /// <summary>The labels of the open page's rows (Down through them once, back to the first).</summary>
    private static List<string> Labels(CharactersScreen s, ActionInput input)
    {
        var seen = new List<string>();
        while (!seen.Contains(s.SelectedLabel) && seen.Count < 40)
        {
            seen.Add(s.SelectedLabel);
            Press(s, input, GameAction.MenuDown);
        }
        return seen;
    }

    [Fact]
    public void A_dos_character_moves_to_the_Amiga_and_back_by_the_transfer_rows()
    {
        var dir = TempDir();
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        lib.Put(Hero("ALDO"), "import");
        byte[] pairs = [0x19, 0x2A, 0x3B, 0x76, 0x85, 0xEF];
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), new Host(), lib, Path.Combine(dir, "roster"),
            Path.Combine(dir, "saves"), null) { Context = new TransferContext { AmigaIconPairs = pairs } };
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);

        Press(screen, input, GameAction.Confirm);                 // ALDO
        var dosRows = Labels(screen, input);
        Assert.Contains("TRANSFER TO COTAB-DOS", dosRows);
        Assert.Contains("TRANSFER TO POR-AMIGA", dosRows);
        Assert.DoesNotContain("TRANSFER TO POR-DOS", dosRows);
        Select(screen, input, "TRANSFER TO POR-AMIGA");
        Press(screen, input, GameAction.Confirm);                 // the preview
        screen.Draw(f, input);
        Select(screen, input, "APPLY");
        Press(screen, input, GameAction.Confirm);
        var moved = lib.List().Single();
        Assert.Equal(PorAmigaCharacterCodec.FormatId, moved.Native!.Format);
        Assert.Equal(pairs, moved.Native.Record[0xC3..0xC9]);     // DOS's default colours as the Amiga's pens

        var amigaRows = Labels(screen, input);                    // the page again, now an Amiga character
        Assert.Contains("TRANSFER TO POR-DOS", amigaRows);
        Assert.DoesNotContain("TRANSFER TO COTAB-DOS", amigaRows);
        Assert.DoesNotContain("ADD TO THE PARTY MENU ROSTER", amigaRows);
        screen.Draw(f, input);
    }

    [Fact]
    public void Keys_and_mouse_export_to_the_dos_files_confirm_a_replace_and_take_a_game_folder_in()
    {
        var dir = TempDir();
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        var aldo = lib.Put(Hero("ALDO"), "import");
        var host = new Host();
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), host, lib, Path.Combine(dir, "roster"), Path.Combine(dir, "saves"), null)
        {
            GameFolders = new Dictionary<string, string> { [PorCharacterCodec.FormatId] = dir },
        };
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);

        // keyboard / pad: ALDO, EXPORT TO GAME FILES, POOL OF RADIANCE (DOS), PARTY MENU ROSTER (NAME.CHA)
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "EXPORT TO GAME FILES");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal("POOL OF RADIANCE (DOS)", screen.SelectedLabel);
        Press(screen, input, GameAction.Confirm);
        screen.Draw(f, input);                                      // no PoR program: "RULES NOT CHECKED" shown
        Assert.Equal("PARTY MENU ROSTER (NAME.CHA)", screen.SelectedLabel);
        Press(screen, input, GameAction.Confirm);
        var picker = Assert.IsType<FolderPickerScreen>(host.Pushed.Peek());
        Assert.Equal(dir, picker.Browser.Current);                  // starts in the game's folder
        Press(picker, input, GameAction.MenuDown);                  // NEW FOLDER (no DEFAULT row here)
        Press(picker, input, GameAction.Confirm);
        var outDir = Path.Combine(dir, "characters");
        Assert.Equal(outDir, picker.Browser.Current);
        Press(picker, input, GameAction.Confirm);                   // USE THIS FOLDER (the first row)
        Assert.Empty(host.Pushed);
        Assert.True(File.Exists(Path.Combine(outDir, "ALDO.CHA")));
        Assert.StartsWith("EXPORTED", screen.CurrentTitle);

        // the tool's export of the same character: the same bytes
        var tool = Path.Combine(dir, "tool");
        Assert.Equal(0, new CharacterCli(TextWriter.Null, TextWriter.Null).Run(["--library", lib.Folder, "export", aldo.Id, tool, "--roster"]));
        Assert.Equal(File.ReadAllBytes(Path.Combine(tool, "ALDO.CHA")), File.ReadAllBytes(Path.Combine(outDir, "ALDO.CHA")));

        // again, by mouse: the files are there, so the question; NO leaves them, YES replaces them
        Press(screen, input, GameAction.Cancel);                    // the character's page
        Select(screen, input, "EXPORT TO GAME FILES");
        Press(screen, input, GameAction.Confirm);
        Click(screen, input, 5);                                    // title on 1, a text line on 3, POR on 5
        screen.Draw(f, input);
        Assert.Equal("PARTY MENU ROSTER (NAME.CHA)", screen.SelectedLabel);
        Press(screen, input, GameAction.Confirm);
        picker = Assert.IsType<FolderPickerScreen>(host.Pushed.Peek());
        Assert.Equal(outDir, picker.Browser.Current);               // the last folder used
        Click(picker, input, 4);                                    // USE THIS FOLDER
        Assert.Equal("REPLACE THEM?", screen.CurrentTitle);
        File.WriteAllBytes(Path.Combine(outDir, "ALDO.CHA"), [1, 2, 3]);
        Select(screen, input, "NO");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(outDir, "ALDO.CHA")));
        Press(screen, input, GameAction.Confirm);                   // PARTY MENU ROSTER again
        Click(host.Pushed.Peek(), input, 4);
        Assert.Equal("YES, REPLACE THEM", screen.SelectedLabel);
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(File.ReadAllBytes(Path.Combine(tool, "ALDO.CHA")), File.ReadAllBytes(Path.Combine(outDir, "ALDO.CHA")));

        // a Curse export of a PoR character goes to the transfer first
        Press(screen, input, GameAction.Cancel);
        Select(screen, input, "EXPORT TO GAME FILES");
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "CURSE");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal("TRANSFER TO COTAB-DOS", screen.SelectedLabel);

        Assert.Equal("ALDO\r\n", File.ReadAllText(Path.Combine(outDir, "CHARLIST.TXT"))); // listed once, after two exports

        // a save game member: the members of the folder's save game, ALDO written under CHRDATA2's name
        var save = Path.Combine(dir, "save");
        Directory.CreateDirectory(save);
        var savgam = new byte[GoldBox.Data.Por.PorSaveGame.Size];
        savgam[GoldBox.Data.Por.PorSaveGame.OffPartySize] = 2;
        foreach (var (i, stem) in new[] { (0, "CHRDATA1"), (1, "CHRDATA2") })
        {
            savgam[GoldBox.Data.Por.PorSaveGame.OffNames + 41 * i] = 8;
            System.Text.Encoding.ASCII.GetBytes(stem).CopyTo(savgam, GoldBox.Data.Por.PorSaveGame.OffNames + 41 * i + 1);
        }
        File.WriteAllBytes(Path.Combine(save, "SAVGAMA.DAT"), savgam);
        CharacterExport.Write(CharacterExport.Plan(Hero("BRIN"), PorCharacterCodec.FormatId, ExportKind.Save, save, "CHRDATA2"), false);
        for (int i = 0; i < 4 && screen.CurrentTitle != "ALDO"; i++)
            Press(screen, input, GameAction.Cancel);              // the character's page
        Select(screen, input, "EXPORT TO GAME FILES");
        Press(screen, input, GameAction.Confirm);
        Press(screen, input, GameAction.Confirm);                   // POOL OF RADIANCE (DOS)
        Select(screen, input, "SAVE GAME MEMBER");
        Press(screen, input, GameAction.Confirm);
        picker = Assert.IsType<FolderPickerScreen>(host.Pushed.Peek());
        Press(picker, input, GameAction.MenuLeft);                  // from characters/ to its parent
        for (int i = 0; i < 10 && picker.SelectedLabel != "SAVE/"; i++)
            Press(picker, input, GameAction.MenuDown);
        Press(picker, input, GameAction.MenuRight);
        Press(picker, input, GameAction.Confirm);                   // USE THIS FOLDER
        Assert.StartsWith("SAVE MEMBER", screen.CurrentTitle);
        Assert.Equal("A: CHRDATA1 (NO FILE)", screen.SelectedLabel);
        screen.Draw(f, input);
        Click(screen, input, 7);                                    // title 1, two lines on 3-4, rows from 6: CHRDATA2 on 7
        Assert.Equal("REPLACE THEM?", screen.CurrentTitle);
        Press(screen, input, GameAction.Confirm);                   // YES
        Assert.Equal(File.ReadAllBytes(Path.Combine(outDir, "ALDO.CHA")), File.ReadAllBytes(Path.Combine(save, "CHRDATA2.SAV")));
        Assert.False(File.Exists(Path.Combine(save, "CHARLIST.TXT")));

        // take in a DOS game folder: another character and a copy of the export, read through the picker
        var game = Path.Combine(dir, "game");
        Directory.CreateDirectory(game);
        CharacterExport.Write(CharacterExport.Plan(Hero("BRIN"), PorCharacterCodec.FormatId, ExportKind.Roster, game), false);
        File.Copy(Path.Combine(outDir, "ALDO.CHA"), Path.Combine(game, "ALDO.CHA"));
        File.Copy(Path.Combine(game, "BRIN.CHA"), Path.Combine(game, "BRIN2.CHA"));   // twice in the folder: not "already there"
        File.WriteAllText(Path.Combine(game, "README.TXT"), "not a character");
        for (int i = 0; i < 6 && screen.CurrentTitle != "CHARACTER MANAGER"; i++)
            Press(screen, input, GameAction.Cancel);
        Select(screen, input, "TAKE IN A GAME FOLDER");
        Press(screen, input, GameAction.Confirm);
        picker = Assert.IsType<FolderPickerScreen>(host.Pushed.Peek());
        Assert.Equal(save, picker.Browser.Current);                 // the last folder used
        Press(picker, input, GameAction.MenuLeft);                  // the parent
        for (int i = 0; i < 10 && picker.SelectedLabel != "GAME/"; i++)
            Press(picker, input, GameAction.MenuDown);
        Press(picker, input, GameAction.MenuRight);                 // open it
        Assert.Equal(game, picker.Browser.Current);
        Press(picker, input, GameAction.Confirm);                   // USE THIS FOLDER
        Assert.Empty(host.Pushed);
        Assert.Equal(["ALDO", "BRIN"], lib.List().Select(c => c.Name).Order());
        Assert.Equal(0, host.Pops);
        Assert.Equal("1 TAKEN IN, 1 ALREADY THERE.", screen.Note);
    }

    /// <summary>Curse's program and the Hillsfar fixtures (GOLDBOX_COTAB_DIR, tests/fixtures-private/hillsfar).</summary>
    private static (string Cotab, string Fixtures)? HillsfarRig()
    {
        var cot = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR");
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "hillsfar");
            if (Directory.Exists(p))
                return string.IsNullOrEmpty(cot) || !Directory.Exists(cot) ? null : (cot, p);
        }
        return null;
    }

    public sealed class HillsfarFactAttribute : FactAttribute
    {
        public HillsfarFactAttribute()
        {
            if (HillsfarRig() is null)
                Skip = "needs GOLDBOX_COTAB_DIR and tests/fixtures-private/hillsfar";
        }
    }

    [HillsfarFact]
    public void Keys_and_mouse_take_in_hillsfar_characters_from_a_game_folder()
    {
        var (cot, fix) = HillsfarRig()!.Value;
        var dir = TempDir();
        var game = Path.Combine(dir, "game");
        Directory.CreateDirectory(game);
        foreach (var n in new[] { "PHINEAS.HIL", "PHINEAS.GUY", "PHINEAS.SWG", "DWARFF.HIL" })
            File.Copy(Path.Combine(fix, "run2", "in", n), Path.Combine(game, n));
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        lib.Put(Hero("ALDO"), "import");
        var host = new Host();
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), host, lib, Path.Combine(dir, "roster"), game, null)
        {
            Context = new TransferContext { Cotab = CotabProgram.Open(cot) },
        };
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);

        // the mouse picks Dwarfie, keys / pad do the rest: a new character
        Select(screen, input, "TAKE IN A GAME FOLDER");
        Press(screen, input, GameAction.Confirm);
        var picker = Assert.IsType<FolderPickerScreen>(host.Pushed.Peek());
        Assert.Equal(game, picker.Browser.Current);
        Press(picker, input, GameAction.Confirm);                   // USE THIS FOLDER: PHINEAS.GUY taken in, then the list
        Assert.Equal("HILLSFAR CHARACTERS", screen.CurrentTitle);
        screen.Draw(f, input);
        Click(screen, input, 6);                                    // title 1, two lines on 3-4, rows from 6: Dwarfie
        Assert.Equal("DWARFIE", screen.CurrentTitle);
        Assert.Equal("AS CURSE DOES IT", screen.SelectedLabel);
        Press(screen, input, GameAction.Confirm);
        Assert.Equal("HILLSFAR: DWARFIE", screen.CurrentTitle);
        Select(screen, input, "APPLY");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal("CHARACTER MANAGER", screen.CurrentTitle);
        var dwarf = Assert.Single(lib.List(), c => c.Name == "Dwarfie");
        Assert.Equal(CotabCharacterCodec.FormatId, dwarf.Native!.Format);
        Assert.Contains(dwarf.Classes, c => c.Class == "fighter" && c.Level == 9);

        // PHINEAS merged into the library's PoR character ALDO
        Select(screen, input, "TAKE IN A GAME FOLDER");
        Press(screen, input, GameAction.Confirm);
        Press(Assert.IsType<FolderPickerScreen>(host.Pushed.Peek()), input, GameAction.Confirm);
        Select(screen, input, "PHINEAS");
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "INTO ALDO");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal("HILLSFAR: ALDO", screen.CurrentTitle);      // the merge keeps the character's own name
        Select(screen, input, "APPLY");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(CotabCharacterCodec.FormatId, Assert.Single(lib.List(), c => c.Name == "ALDO").Native!.Format);
        Assert.Equal(0, host.Pops);
    }

    /// <summary>Without Curse's program the Hillsfar import is refused with a message.</summary>
    [Fact]
    public void Hillsfar_without_curse_is_refused_with_a_message()
    {
        var dir = TempDir();
        var h = new byte[188];
        "HEROINE"u8.CopyTo(h.AsSpan(4));
        File.WriteAllBytes(Path.Combine(dir, "HEROINE.HIL"), h);
        var host = new Host();
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), host, new CharacterLibrary(Path.Combine(dir, "lib")),
            Path.Combine(dir, "roster"), dir, null);
        var input = new ActionInput(InputBindings.Defaults());
        Select(screen, input, "TAKE IN A GAME FOLDER");
        Press(screen, input, GameAction.Confirm);
        Press(Assert.IsType<FolderPickerScreen>(host.Pushed.Peek()), input, GameAction.Confirm);
        Assert.Equal("HILLSFAR CHARACTERS", screen.CurrentTitle);
        Press(screen, input, GameAction.Confirm);                   // HEROINE
        Press(screen, input, GameAction.Confirm);                   // AS CURSE DOES IT
        Assert.Equal("HILLSFAR", screen.CurrentTitle);
        Assert.Equal("BACK", screen.SelectedLabel);
        Press(screen, input, GameAction.Cancel);
        Assert.Equal("HEROINE", screen.CurrentTitle);
    }

    /// <summary>Down (keys / d-pad) until the selected row starts with <paramref name="label"/>.</summary>
    private static CharacterDocument Krynn(string name)
    {
        var r = CokCharacterCodec.Template();
        r[0] = (byte)name.Length;
        System.Text.Encoding.ASCII.GetBytes(name).CopyTo(r, 1);
        (r[0x5A], r[0x5B], r[0x5D], r[0x5E], r[0xF9], r[0xFE]) = (0, 11, 4, 1, 2, 2);   // Silvanesti cleric / magic-user
        r[0x62] = r[0x197] = 20;
        return new CokCharacterCodec().Decode(new NativeCharacter(r, [], []));
    }

    /// <summary>A Death Knights character's export page asks for the game's rules check once and shows its verdict.</summary>
    [Theory]
    [InlineData(true, "LEGAL UNDER DKK RULES.")]
    [InlineData(false, "RULES NOT CHECKED: DEATH KNIGHTS OF")]
    public void A_death_knights_character_is_checked_before_the_export(bool present, string line)
    {
        var dir = TempDir();
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        var record = new byte[DkkCharacterCodec.RecordSize];
        (record[0], record[1]) = (1, (byte)'D');
        lib.Put(new DkkCharacterCodec().Decode(new NativeCharacter(record, [], [])), "import");
        int asked = 0;
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), new Host(), lib, Path.Combine(dir, "roster"),
            Path.Combine(dir, "saves"), null)
        {
            DkkCheck = () => { asked++; return present ? new Legal("dkk") : null; },
        };
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "EXPORT TO GAME FILES");
        Press(screen, input, GameAction.Confirm);
        for (int n = 0; n < 2; n++)
        {
            Select(screen, input, "DEATH KNIGHTS OF KRYNN");
            Press(screen, input, GameAction.Confirm);
            Assert.Contains(screen.CurrentLines, l => l.StartsWith(line, StringComparison.Ordinal));
            Press(screen, input, GameAction.Cancel);
        }
        Assert.Equal(1, asked);
    }

    /// <summary>A Champions of Krynn character: the one transfer row, to Death Knights, and a plain message for the other games, its roster file
    /// written, its deity and robe shown and edited.</summary>
    [Fact]
    public void A_champions_character_is_exported_and_edited_and_goes_to_death_knights_only()
    {
        var dir = TempDir();
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        lib.Put(Krynn("GOLDMOON"), "import");
        var roster = Path.Combine(dir, "cok");
        Directory.CreateDirectory(roster);
        var host = new Host();
        int asked = 0;
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), host, lib, Path.Combine(dir, "roster"),
            Path.Combine(dir, "saves"), null)
        {
            GameFolders = new Dictionary<string, string> { ["cok-dos"] = roster },
            CokCheck = () => { asked++; return null; },
        };
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);
        Assert.Contains("SILV ELF", screen.SelectedLabel);
        Press(screen, input, GameAction.Confirm);
        screen.Draw(f, input);
        var rows = Labels(screen, input);
        Assert.DoesNotContain(rows, r => r == "ADD TO THE PARTY MENU ROSTER" || r == "CHECK THE RULES");
        Assert.Equal(["TRANSFER TO DKK-DOS"], rows.Where(r => r.StartsWith("TRANSFER", StringComparison.Ordinal)));

        Select(screen, input, "EXPORT TO GAME FILES");
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "CURSE OF THE AZURE BONDS");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(["BACK"], Labels(screen, input));
        Press(screen, input, GameAction.Cancel);
        Select(screen, input, "CHAMPIONS OF KRYNN");
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "ROSTER (NAME.WHO)");
        Press(screen, input, GameAction.Confirm);
        Press(Assert.IsType<FolderPickerScreen>(host.Pushed.Peek()), input, GameAction.Confirm);   // USE THIS FOLDER
        Assert.Equal(CokCharacterCodec.RecordSize, new FileInfo(Path.Combine(roster, "GOLDMOON.WHO")).Length);
        Assert.Equal(1, asked);
        Press(screen, input, GameAction.Cancel);

        Select(screen, input, "EDIT");
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "DEITY   MISHAKAL");
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "DEITY   SIRRION");
        Select(screen, input, "ROBE    WHITE");
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "SAVE (2 CHANGES)");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(new KrynnInfo { Deity = "sirrion", Robe = "red" }, lib.List().Single().Krynn);
    }

    /// <summary>The other games' rosters and saves are taken in with the main ones.</summary>
    [Fact]
    public void The_other_games_rosters_are_taken_in()
    {
        var dir = TempDir();
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        var saves = Path.Combine(dir, "saves");
        var cok = Path.Combine(saves, "cok");
        CharacterExport.Write(CharacterExport.Plan(Krynn("LAURANA"), "cok-dos", ExportKind.Roster, Path.Combine(cok, "characters")), false);
        var native = new CokCharacterCodec().Encode(Krynn("GILTHANAS"));
        GoldBox.Data.Module.ModuleJson.Write(Path.Combine(cok, "one.json"), new GoldBox.Data.Module.SavedCharacter { Raw = native.Record });
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), new Host(), lib, Path.Combine(saves, "characters"), saves, null)
            { GameSaves = [saves, cok] };
        var input = new ActionInput(InputBindings.Defaults());
        Select(screen, input, "TAKE IN THE PARTY MENU ROSTER");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(["LAURANA"], lib.List().Select(c => c.Name));
        Select(screen, input, "TAKE IN THE CLIENT SAVES");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(["GILTHANAS", "LAURANA"], lib.List().Select(c => c.Name).Order());
    }

    /// <summary>A Pools of Darkness (510-byte records, SAVGAMx.PTY) or Silver Blades (439, SAVGAMx.DAT) save with one member.</summary>
    private static void EngineSave(string file, bool pod, string name, int hp = 20)
    {
        var raw = new byte[pod ? 510 : 439];
        raw[0] = (byte)name.Length;
        System.Text.Encoding.ASCII.GetBytes(name).CopyTo(raw, 1);
        var module = new GoldBox.Data.Module.SaveModuleRef { Id = "test", Version = "1" };
        var save = pod
            ? GoldBox.Data.Module.Pod.PodEngineSave.FromOriginal(new byte[GoldBox.Data.Module.Pod.PodSaveGame.Size], null, module, 'A')
            : GoldBox.Data.Module.Sotsb.SotsbEngineSave.FromOriginal(new byte[GoldBox.Data.Module.Sotsb.SotsbSaveGame.Size], null, module);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        GoldBox.Data.Module.ModuleJson.Write(file, save with
        {
            Party = [new GoldBox.Data.Module.SavedCharacter
            {
                Raw = raw,
                HitPoints = hp > 255 ? new GoldBox.Data.Module.SavedHitPoints { Current = 20, Max = hp, Rolled = 20 } : null,
            }],
        });
    }

    /// <summary>EXPORT A SAVE GAME: the game, the save, the folder, the question before a replace; keys / pad and mouse.</summary>
    [Fact]
    public void Keys_and_mouse_export_a_whole_save_and_ask_before_a_replace()
    {
        var dir = TempDir();
        var saves = Path.Combine(dir, "saves");
        var pods = Path.Combine(saves, "pod");
        var game = Path.Combine(dir, "darkness");
        var blades = Path.Combine(dir, "blades");
        Directory.CreateDirectory(game);
        Directory.CreateDirectory(blades);
        var host = new Host();
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), host, new CharacterLibrary(Path.Combine(dir, "lib")),
            Path.Combine(saves, "characters"), saves, null)
        {
            GameSaves = [saves, pods, Path.Combine(saves, "sotsb")],
            GameFolders = new Dictionary<string, string> { ["pod-dos"] = game, ["sotsb-dos"] = blades },
        };
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);
        Select(screen, input, "EXPORT A SAVE GAME");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal("NO SAVE GAMES YET.", screen.Note);

        EngineSave(Path.Combine(pods, "b.json"), true, "BINKY", 300);
        EngineSave(Path.Combine(pods, "more", "m.json"), true, "PAINE");
        EngineSave(Path.Combine(pods, "auto", "auto-2.json"), true, "GUY");
        File.WriteAllText(Path.Combine(pods, "c.json"), "not a save");
        // one game with saves: its saves at once
        Press(screen, input, GameAction.Confirm);
        screen.Draw(f, input);
        Assert.Equal(["B      BINKY", "M      PAINE", "AUTO 2 GUY", "BACK"], Labels(screen, input).Select(l => l.Length == 36 ? l[..25].TrimEnd() : l));
        Press(screen, input, GameAction.Confirm);
        Press(Assert.IsType<FolderPickerScreen>(host.Pushed.Peek()), input, GameAction.Confirm);   // USE THIS FOLDER, the game's
        Assert.Equal(["CHRDATB1.SAV", "SAVGAMB.PTY"], Directory.GetFiles(game).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal("SAVE GAME EXPORTED", screen.CurrentTitle);
        Assert.Contains(Labels(screen, input), l => l == "BINKY: MAX HP 300 WRITTEN AS 255");
        screen.Draw(f, input);
        Press(screen, input, GameAction.Confirm);
        Assert.Equal("CHARACTER MANAGER", screen.CurrentTitle);

        // two games: which one; by mouse, the slot M takes the first free letter
        EngineSave(Path.Combine(saves, "sotsb", "a.json"), false, "VALA");
        Select(screen, input, "EXPORT A SAVE GAME");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(["POOLS OF DARKNESS", "SECRET OF THE SILVER BLADES", "BACK"], Labels(screen, input));
        Click(screen, input, 5);                                    // a text line on 3, the games from 5
        Click(screen, input, 7);                                    // two text lines, B on 6, M on 7
        Click(host.Pushed.Peek(), input, 4);
        Assert.True(File.Exists(Path.Combine(game, "SAVGAMA.PTY")));
        Assert.Equal((byte)'P', File.ReadAllBytes(Path.Combine(game, "CHRDATA1.SAV"))[1]);
        Press(screen, input, GameAction.Cancel);

        // B again: the question. NO leaves everything, the other letter writes beside it, YES replaces and removes
        File.WriteAllBytes(Path.Combine(game, "SAVGAMB.PTY"), [1]);
        File.WriteAllBytes(Path.Combine(game, "CHRDATB1.THG"), new byte[63]);
        void Again()
        {
            for (int i = 0; i < 6 && screen.CurrentTitle != "CHARACTER MANAGER"; i++)
                Press(screen, input, GameAction.Cancel);
            Select(screen, input, "EXPORT A SAVE GAME");
            Press(screen, input, GameAction.Confirm);
            Press(screen, input, GameAction.Confirm);
            Press(screen, input, GameAction.Confirm);
            Press(host.Pushed.Peek(), input, GameAction.Confirm);
            Assert.Equal("REPLACE THEM?", screen.CurrentTitle);
            screen.Draw(f, input);
        }
        Again();
        Assert.Equal(["YES, REPLACE THEM", "WRITE IT AS SAVE C INSTEAD", "NAME THE FILES", "NO"], Labels(screen, input));
        Select(screen, input, "NAME THE FILES");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(["SAVGAMB.PTY REPLACED", "CHRDATB1.SAV REPLACED", "CHRDATB1.THG REMOVED", "BACK"], Labels(screen, input));
        Press(screen, input, GameAction.Cancel);
        Select(screen, input, "NO");
        Press(screen, input, GameAction.Confirm);
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(game, "SAVGAMB.PTY")));
        Again();
        Select(screen, input, "WRITE IT AS SAVE C");
        Press(screen, input, GameAction.Confirm);
        Assert.True(File.Exists(Path.Combine(game, "CHRDATC1.SAV")));
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(game, "SAVGAMB.PTY")));
        Again();
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(GoldBox.Data.Module.Pod.PodSaveGame.Size, new FileInfo(Path.Combine(game, "SAVGAMB.PTY")).Length);
        Assert.False(File.Exists(Path.Combine(game, "CHRDATB1.THG")));

        // Silver Blades' save starts in its own folder, not in the last one used
        Press(screen, input, GameAction.Cancel);
        Select(screen, input, "EXPORT A SAVE GAME");
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "SECRET");
        Press(screen, input, GameAction.Confirm);
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(blades, Assert.IsType<FolderPickerScreen>(host.Pushed.Peek()).Browser.Current);
        Press(host.Pushed.Peek(), input, GameAction.Confirm);
        Assert.True(File.Exists(Path.Combine(blades, "SAVGAMA.DAT")));
        Assert.Equal(0, host.Pops);
    }

    private sealed class Legal(string rules) : IRulesCheck
    {
        public string Rules => rules;
        public List<RuleIssue> Check(CharacterDocument c) => [];
    }

    /// <summary>Silver Blades and Pools of Darkness characters have CHECK THE RULES, their check asked for once.</summary>
    [Fact]
    public void Silver_blades_and_pools_of_darkness_characters_are_checked()
    {
        var dir = TempDir();
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        foreach (var (codec, size, name) in new (ICharacterCodec, int, string)[]
            { (new SotsbCharacterCodec(), 439, "AVA"), (new PodCharacterCodec(), 510, "BEL") })
        {
            var r = new byte[size];
            r[0] = 3;
            System.Text.Encoding.ASCII.GetBytes(name).CopyTo(r, 1);
            lib.Put(codec.Decode(new NativeCharacter(r, [], [])), "import");
        }
        int asked = 0;
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), new Host(), lib, Path.Combine(dir, "roster"), Path.Combine(dir, "saves"), null)
        {
            SotsbCheck = () => { asked++; return new Legal("sotsb"); },
            PodCheck = () => { asked++; return new Legal("pod"); },
        };
        var input = new ActionInput(InputBindings.Defaults());
        foreach (var (name, title) in new[] { ("AVA", "SOTSB RULES: AVA"), ("BEL", "POD RULES: BEL") })
        {
            Select(screen, input, name);
            Press(screen, input, GameAction.Confirm);
            Select(screen, input, "CHECK THE RULES");
            Press(screen, input, GameAction.Confirm);
            Assert.Equal(title, screen.CurrentTitle);
            Press(screen, input, GameAction.Cancel);
            Press(screen, input, GameAction.Cancel);
        }
        Assert.Equal(2, asked);
    }

    private static void Select(CharactersScreen s, ActionInput input, string label)
    {
        for (int i = 0; i < 30 && !s.SelectedLabel.StartsWith(label, StringComparison.Ordinal); i++)
            Press(s, input, GameAction.MenuDown);
        Assert.StartsWith(label, s.SelectedLabel);
    }

    /// <summary>Past PoR's 56 spells the editor's list has the running game's names for that game's own characters only.</summary>
    [Theory]
    [InlineData(SotsbCharacterCodec.FormatId, "NAME 58")]
    [InlineData(PodCharacterCodec.FormatId, "SPELL")]
    public void The_editor_names_later_spells_for_the_running_games_characters(string running, string shown)
    {
        var dir = TempDir();
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        lib.Put(new SotsbCharacterCodec().Decode(new NativeCharacter(SotsbCharacterCodec.Template(), [], [])) with { Name = "ALDO" }, "import");
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), new Host(), lib, Path.Combine(dir, "roster"), Path.Combine(dir, "saves"), null)
        {
            SpellName = id => $"name {id}",
            NamesFormat = running,
        };
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "EDIT");
        Press(screen, input, GameAction.Confirm);
        Select(screen, input, "SPELLS");
        Press(screen, input, GameAction.Confirm);
        string Row(string number)
        {
            for (int i = 0; i < 80 && !screen.SelectedLabel.StartsWith(number, StringComparison.Ordinal); i++)
                Press(screen, input, GameAction.MenuDown);
            return screen.SelectedLabel;
        }
        Assert.StartsWith(" 56 NAME 56 ", Row(" 56 "));
        Assert.StartsWith(" 58 " + shown + " ", Row(" 58 "));
    }
}
