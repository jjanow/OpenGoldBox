using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>
/// The SAVES options (docs/saves-qol.md): slot files, the qol section, backups with notes, autosave rotation and
/// triggers, the save page, Save anywhere. The game tests skip without GOLDBOX_POR_DIR.
/// </summary>
public class SavesQolTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_POR_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    private static EngineSaveDocument Blank(byte hour = 0)
    {
        var bytes = new byte[PorSaveGame.Size];
        bytes[PorSaveGame.Off4900 + 2 * (0x49C9 - 0x4900)] = hour; // $49C9: the hour
        bytes[PorSaveGame.Off4900 + 2 * (0x49C5 - 0x4900)] = 20;   // $49C5: map 20
        bytes[PorSaveGame.Off4900 + 2 * (0x49F2 - 0x4900)] = 20;   // $49F2: script 20
        bytes[PorSaveGame.OffLocationType] = 1;
        return PorEngineSave.FromOriginal(bytes, readFile: null, new SaveModuleRef { Id = "test" });
    }

    /// <summary>A module's area 20 as the importer writes it (the save list's names come from the module only).</summary>
    private static AreaDocument? Areas(int id) => id == 20 ? new AreaDocument { Id = 20, Name = "SLUMS" } : null;

    private static void InTemp(Action<string> test)
    {
        var tmp = Directory.CreateTempSubdirectory("goldbox-saves-");
        try
        {
            test(tmp.FullName);
        }
        finally
        {
            tmp.Delete(recursive: true);
        }
    }

    [Fact]
    public void Slots_keep_the_originals_files_and_put_the_others_in_subfolders()
    {
        var book = new SaveBook(new ClientSettings(), "/s");
        Assert.Equal(Path.Combine("/s", "a.json"), book.WritePath('A'));
        Assert.Equal(Path.Combine("/s", "j.json"), book.WritePath('j'));
        Assert.Equal(Path.Combine("/s", "more", "k.json"), book.WritePath('K'));
        Assert.Equal(Path.Combine("/s", "auto", "auto-3.json"), book.WritePath('3'));
        Assert.Equal('C', SaveBook.BuildLetter('C'));
        Assert.Equal('A', SaveBook.BuildLetter('K'));
        Assert.Equal('A', SaveBook.BuildLetter('1'));
        Assert.Equal(Enumerable.Range('A', 26).Select(i => (char)i), book.SaveSlots()); // K–Z standard since s207
    }

    [Fact]
    public void An_extra_slots_save_has_no_slot_letter_so_an_export_must_name_one()
    {
        var save = SaveBook.Finish(Blank(), 'K');
        Assert.Null(save.Por!.Slot);
        Assert.Throws<FormatException>(() => PorEngineSave.ToOriginalFiles(save));
        var files = PorEngineSave.ToOriginalFiles(save, 'C');
        Assert.Equal("SAVGAMC.DAT", files[0].Name);
        Assert.Equal("A", SaveBook.Finish(Blank(), 'A').Por!.Slot ?? "A");
    }

    [Fact]
    public void The_qol_section_names_the_kind_and_any_slot_beyond_A_to_J()
    {
        var settings = new ClientSettings();
        var book = new SaveBook(settings, "/s");
        var qol = new QolSaveSections();
        book.Register(qol);
        book.Writing = ('A', "camp");
        Assert.Equal("camp", (string?)qol.Attach(Blank()).Qol![SaveBook.QolKey]!["kind"]); // standard since s207
        Assert.Null(qol.Attach(Blank()).Qol![SaveBook.QolKey]!["slot"]);
        book.Writing = ('K', "camp");
        var section = qol.Attach(Blank()).Qol![SaveBook.QolKey]!;
        Assert.Equal("camp", (string?)section["kind"]);
        Assert.Equal("K", (string?)section["slot"]);
        book.Writing = ('B', "anywhere");
        Assert.Null(qol.Attach(Blank()).Qol![SaveBook.QolKey]!["slot"]);
    }

    [Fact]
    public void An_overwrite_keeps_numbered_backups_with_notes_and_restores_one()
    {
        InTemp(folder =>
        {
            var settings = new ClientSettings();
            var book = new SaveBook(settings, folder) { ModuleArea = Areas };
            book.Write('B', Blank(hour: 1));
            book.PendingNote = "BEFORE THE KEEP";
            book.Write('B', Blank(hour: 2));
            book.Write('B', Blank(hour: 3)); // no note
            var backups = book.Backups('B');
            Assert.Equal([2, 1], backups.Select(b => b.Number));
            Assert.Null(backups[0].Note);
            Assert.Equal("BEFORE THE KEEP", backups[1].Note);
            Assert.Equal("0.00.00 01:00", backups[1].Time);
            Assert.Equal("SLUMS", backups[1].Area);
            Assert.Equal("0.00.00 03:00", book.Entry('B')!.Time);

            book.Restore(backups[1]);
            Assert.Equal("0.00.00 01:00", book.Entry('B')!.Time);
            var after = book.Backups('B');
            Assert.Equal([3, 2, 1], after.Select(b => b.Number)); // the replaced save became backup 3
            Assert.Equal("0.00.00 03:00", after[0].Time);
            Assert.StartsWith("BEFORE RESTORE", after[0].Note);

        });
    }

    /// <summary>The s207 pruning rule: a slot keeps its newest <see cref="SaveBook.BackupsKept"/> backups without a note;
    /// older ones without a note go when a new backup is made; a backup with a note is always kept.</summary>
    [Fact]
    public void Old_backups_without_a_note_are_pruned_to_the_newest_ten()
    {
        InTemp(folder =>
        {
            var book = new SaveBook(new ClientSettings(), folder) { ModuleArea = Areas };
            book.Write('B', Blank(hour: 0));
            book.PendingNote = "KEEP ME";
            book.Write('B', Blank(hour: 1));                       // backup 1, with a note
            book.Write('C', Blank(hour: 0));
            book.Write('C', Blank(hour: 1));                       // C's backup 1
            for (int h = 2; h <= 14; h++)
                book.Write('B', Blank(hour: (byte)h));                    // backups 2..14
            var numbers = book.Backups('B').Select(b => b.Number).ToList();
            Assert.Equal([.. Enumerable.Range(5, SaveBook.BackupsKept).Reverse(), 1], numbers);
            Assert.Equal("KEEP ME", book.Backups('B')[^1].Note);
            Assert.Single(book.Backups('C'));                       // other slots untouched
        });
    }

    [Fact]
    public void Autosaves_rotate_over_the_oldest_file()
    {
        InTemp(folder =>
        {
            var book = new SaveBook(new ClientSettings { Autosaves = 3 }, folder);
            var seen = new List<char>();
            for (int i = 0; i < 5; i++)
            {
                char slot = book.NextAutosave();
                seen.Add(slot);
                book.Write(slot, Blank((byte)i));
                File.SetLastWriteTimeUtc(book.WritePath(slot), new DateTime(2026, 1, 1, 0, i, 0, DateTimeKind.Utc));
            }
            Assert.Equal(['1', '2', '3', '1', '2'], seen);
            Assert.Equal(['2', '1', '3'], book.Autosaves().Select(e => e.Slot));
            Assert.Empty(Directory.EnumerateFiles(folder)); // nothing beside the original slots' files
        });
    }

    [Fact]
    public void The_load_page_lists_every_save_and_its_backups_page_restores()
    {
        InTemp(folder =>
        {
            var settings = new ClientSettings { Autosaves = 3 };
            var book = new SaveBook(settings, folder) { ModuleArea = Areas };
            book.Write('A', Blank(1));
            book.Write('A', Blank(2));
            book.Write('M', Blank(5));
            book.Write('1', Blank(7));
            var asked = new List<PlayerRequest>();
            var answers = new Queue<object?>();
            object? Ask(PlayerRequest r)
            {
                asked.Add(r);
                return answers.Dequeue();
            }

            answers.Enqueue(new ListAnswer(0, 3)); // LOAD on the autosave (row 3: A, M, heading, @1)
            Assert.Equal('1', SavePages.PickLoad(book, Ask));
            var page = Assert.IsType<ListRequest>(asked[0]);
            Assert.Equal(["LOAD", "BACKUPS", "EXIT"], page.Actions);
            Assert.Equal(4, page.Rows.Count);
            Assert.StartsWith("A  SLUMS", page.Rows[0]);
            Assert.StartsWith("M  SLUMS", page.Rows[1]);
            Assert.Equal("AUTOSAVES", page.Rows[2]);
            Assert.Contains(2, page.Labels);
            Assert.StartsWith("1  SLUMS", page.Rows[3]);

            asked.Clear();
            answers.Enqueue(new ListAnswer(1, 0)); // BACKUPS of A
            answers.Enqueue(new ListAnswer(0, 0)); // RESTORE backup 1
            answers.Enqueue(new ListAnswer(2, 0)); // EXIT
            Assert.Null(SavePages.PickLoad(book, Ask));
            Assert.Equal("BACKUPS OF A", Assert.IsType<ListRequest>(asked[1]).Lines[0].Text);
            Assert.Equal("0.00.00 01:00", book.Entry('A')!.Time);
        });
    }

    [Fact]
    public void The_save_page_shows_every_slot_and_asks_a_note_over_a_save()
    {
        InTemp(folder =>
        {
            var settings = new ClientSettings();
            var book = new SaveBook(settings, folder) { ModuleArea = Areas };
            book.Write('C', Blank(1));
            var asked = new List<PlayerRequest>();
            var answers = new Queue<object?>([new ListAnswer(0, 2), "  OLD ONE "]);
            Assert.Equal('C', SavePages.PickSave(book, r =>
            {
                asked.Add(r);
                return answers.Dequeue();
            }));
            var page = Assert.IsType<ListRequest>(asked[0]);
            Assert.Equal(26, page.Rows.Count); // A–Z (standard since s207)
            Assert.Equal("A  EMPTY", page.Rows[0]);
            Assert.StartsWith("C  SLUMS", page.Rows[2]);
            Assert.Equal(SavePages.NotePrompt, Assert.IsType<TextRequest>(asked[1]).Prompt);
            Assert.Equal("OLD ONE", book.PendingNote);

            // an empty slot: no note asked
            answers = new Queue<object?>([new ListAnswer(0, 0)]);
            asked.Clear();
            Assert.Equal('A', SavePages.PickSave(book, r =>
            {
                asked.Add(r);
                return answers.Dequeue();
            }));
            Assert.Single(asked);
        });
    }

    [Fact]
    public void Area_names_come_from_the_module_only()
    {
        var areas = new Dictionary<int, AreaDocument>
        {
            [20] = new() { Id = 20, Name = "SLUMS" },
            [24] = new() { Id = 24, Name = "TEMPLE OF BANE", MapNames = new() { [31] = "WEALTHY AREA" } },
            [26] = new()
            {
                Id = 26, Name = "WILDERNESS LAIR",
                Overland = new AreaOverland { Column = 13, Name = "CENTRAL WILDERNESS" },
            },
            [1] = new() { Id = 1, Name = "My own town with a long name" },
        };
        AreaDocument? Area(int id) => areas.GetValueOrDefault(id);
        Assert.Equal("SLUMS", SaveBook.AreaName(1, 20, 20, Area));
        Assert.Equal("TEMPLE OF BANE", SaveBook.AreaName(1, 24, 24, Area));
        Assert.Equal("WEALTHY AREA", SaveBook.AreaName(1, 31, 24, Area));
        Assert.Equal("WILDERNESS LAIR", SaveBook.AreaName(1, 26, 26, Area));      // the lair
        Assert.Equal("CENTRAL WILDERNESS", SaveBook.AreaName(3, 26, 26, Area));   // the overland: $49C5 is stale
        Assert.Equal("MY OWN TOWN WITH A ", SaveBook.AreaName(1, 1, 1, Area));     // upper case, cut to the column
        Assert.Equal("AREA 99", SaveBook.AreaName(1, 99, 99, Area));
        Assert.Equal("AREA 16", SaveBook.AreaName(1, 16, 16, _ => new AreaDocument { Id = 16, Name = "Script 16" })); // no name yet
        // a module without names (or no module): AREA n, on the overland too
        Assert.Equal("AREA 20", SaveBook.AreaName(1, 20, 20, null));
        Assert.Equal("AREA 26", SaveBook.AreaName(3, 26, 26, _ => new AreaDocument { Id = 26 }));
    }

    /// <summary>
    /// A freshly imported module names every place as the Client's own table did before s78 (map name by $49C5; on the
    /// overland, location types 2–4 of scripts 25–27, the wilderness by view mode). The table itself moved to the
    /// importer unchanged (<see cref="PorAreaNames.Maps"/>), so the old rule is written out here against it.
    /// </summary>
    [PorFact]
    public void A_fresh_module_names_every_place_as_the_old_table_did()
    {
        var dos = Dir()!;
        var module = GameModule.Open(GoldBox.Core.Tests.Support.TestImportCache.ClientModule(dos));
        static string Old(int type, int map, int block) => type switch
        {
            2 => "WEST WILDERNESS",
            3 => "CENTRAL WILDERNESS",
            4 => "EAST WILDERNESS",
            _ => PorAreaNames.Maps.TryGetValue(map, out var m) ? m : $"AREA {block}",
        };
        int checkedPlaces = 0;
        foreach (var block in Enumerable.Range(0, 30))
        {
            if (module.AreaDocument(block) is not { } area)
                continue;
            foreach (var map in area.Maps)
            {
                Assert.Equal(Old(1, map, block), SaveBook.AreaName(1, map, block, module.AreaDocument));
                checkedPlaces++;
            }
            if (PorOverland.ViewMode(block) is { } mode)
            {
                Assert.Equal(Old(mode, 0, block), SaveBook.AreaName(mode, 0, block, module.AreaDocument));
                checkedPlaces++;
            }
        }
        Assert.Equal(41, checkedPlaces);
    }

    // ---- in the game ------------------------------------------------------------------------------------------------

    private sealed class NoHost : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private sealed record Rig(ExploreScreen Screen, PorGame Game, ScriptRunner Runner, ActionInput Input, ClientPlayer Player);

    private static Rig Start(ClientSettings settings, string saveDir, string? save = null)
    {
        var dir = new PorGameDirectory(Dir()!);
        var art = PorViewArt.Load(dir);
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(dir), Game = () => game, TypesText = false };
        player.Saves = new SaveBook(settings, saveDir)
        {
            OriginalSlot = l => ClientOptions.ResolveSave(l.ToString(), saveDir, null),
        };
        player.Saves.Register(player.Qol);
        player.Autosaves = new Autosave(settings);
        player.FightStarting = player.Autosaves.FightStarting;
        game = PorGame.FromSave(dir, art, save ?? dir.Find("SAVGAMA.DAT")!, new PorPlayer(player, player, player, player, Qol: player.Qol), 7);
        player.SaveFolder = saveDir;
        var input = new ActionInput(InputBindings.Defaults());
        return new Rig(new ExploreScreen(game, player, runner, new NoHost()), game, runner, input, player);
    }

    private static void Press(Rig r, GameAction a)
    {
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
        r.Input.Inject(a);
        r.Screen.Update(r.Input);
    }

    private static void Key(Rig r, Keys k)
    {
        r.Input.Update(new KeyboardState(k), default, default, TimeSpan.Zero, _ => null);
        r.Screen.Update(r.Input);
        r.Input.Update(default, default, default, TimeSpan.Zero, _ => null);
    }

    private static EngineSaveDocument Read(string path) =>
        System.Text.Json.JsonSerializer.Deserialize<EngineSaveDocument>(File.ReadAllText(path), ModuleSchemas.Strict)!;

    [PorFact]
    public void A_camp_save_into_slot_K_on_the_save_page_loads_back()
    {
        InTemp(folder =>
        {
            var settings = new ClientSettings();
            var r = Start(settings, folder);
            Press(r, GameAction.Encamp);
            Key(r, Keys.S);
            var page = Assert.IsType<ListRequest>(r.Runner.Pending);
            Assert.Equal(26, page.Rows.Count);
            for (int i = 0; i < 10; i++)
                Press(r, GameAction.MenuDown);              // to K
            Press(r, GameAction.Confirm);                   // SAVE
            Key(r, Keys.N);                                 // quit? no
            Press(r, GameAction.Cancel);
            var names = r.Game.Memory.Party!.Members.Select(m => m.Name).ToList();
            r.Runner.Dispose();
            var file = Path.Combine(folder, "more", "k.json");
            var doc = Read(file);
            Assert.Null(doc.Por!.Slot);
            Assert.Equal(2, doc.Por.InterfaceState);
            Assert.Equal("camp", (string?)doc.Qol![SaveBook.QolKey]!["kind"]);
            Assert.Equal("K", (string?)doc.Qol[SaveBook.QolKey]!["slot"]);
            var back = Start(settings, folder, file);
            Assert.Equal(names, back.Game.Memory.Party!.Members.Select(m => m.Name));
            back.Runner.Dispose();
        });
    }

    [PorFact]
    public void An_autosave_snapshot_is_the_camp_saves_bytes_and_leaves_memory_alone()
    {
        InTemp(folder =>
        {
            var r = Start(new ClientSettings(), folder);
            var m = r.Game.Memory;
            m.GameSpeed = 6; // the save copies DS:49E2 into $49FC
            var before = (m.Cells4900.ToArray(), m.Cells6B00.ToArray(), m.Disk, m.PreviousDisk, m.MenuAnimates);
            var snap = r.Player.SaveSnapshot('1')!.Value;
            Assert.Equal(before.Item1, m.Cells4900.ToArray());
            Assert.Equal(before.Item2, m.Cells6B00.ToArray());
            Assert.Equal((before.Disk, before.PreviousDisk, before.MenuAnimates), (m.Disk, m.PreviousDisk, m.MenuAnimates));
            Assert.Null(r.Player.SaveGame('A'));
            var camp = PorEngineSave.ToOriginalFiles(Read(Path.Combine(folder, "a.json")))[0].Bytes;
            Assert.Equal(camp, snap.Bytes);
            Assert.Equal(r.Game.Memory.Party!.Members.Select(c => c.Record), snap.Party.Members.Select(c => c.Record));
            r.Runner.Dispose();
        });
    }

    [PorFact]
    public void Autosave_writes_on_an_area_change_and_before_a_fight()
    {
        InTemp(folder =>
        {
            var settings = new ClientSettings { Autosaves = 3 };
            var r = Start(settings, folder);
            var auto = r.Player.Autosaves!;
            auto.Prompt(r.Player, r.Game);                 // the first prompt of a loaded game: nothing written
            Assert.False(Directory.Exists(Path.Combine(folder, "auto")));
            auto.FightStarting();                          // a fight: the prompt's snapshot
            auto.FightStarting();                          // once per command
            var fight = Read(Path.Combine(folder, "auto", "auto-1.json"));
            Assert.Equal("auto-fight", (string?)fight.Qol![SaveBook.QolKey]!["kind"]);
            Assert.Single(Directory.EnumerateFiles(Path.Combine(folder, "auto")));
            int script = r.Game.Vm.CurrentScript;
            r.Game.Vm.SetCurrentScript(script + 1, r.Game.Memory.Disk); // another area at the next prompt
            auto.Prompt(r.Player, r.Game);
            var area = Read(Path.Combine(folder, "auto", "auto-2.json"));
            Assert.Equal("auto-area", (string?)area.Qol![SaveBook.QolKey]!["kind"]);
            Assert.Null(area.Por!.Slot);
            // $49F2 as the command read leaves it (the new block), so its Load takes the new area as current (0x4070)
            Assert.Equal(script + 1, PorEngineSave.ToSaveGame(area).CurrentBlock);
            Assert.Equal(script, r.Game.Memory.Read(0x49F2)); // the game's own cell untouched
            settings.Autosaves = 0;
            r.Game.Vm.SetCurrentScript(script, r.Game.Memory.Disk);
            auto.Prompt(r.Player, r.Game);
            auto.FightStarting();
            Assert.Equal(2, Directory.EnumerateFiles(Path.Combine(folder, "auto")).Count()); // off: nothing more
            r.Runner.Dispose();
        });
    }

    /// <summary>SAVE is standard (merge step 12): a settings file from before, with the old option's key, still loads.</summary>
    [Fact]
    public void An_old_settings_file_with_save_anywhere_loads()
    {
        var settings = ClientSettings.FromJson("{\"SaveAnywhere\": true, \"Autosaves\": 3}");
        Assert.Equal(3, settings.Autosaves);
        Assert.DoesNotContain("SaveAnywhere", settings.ToJson());
    }

    [PorFact]
    public void Save_saves_from_the_adventure_menu_as_the_camp_does()
    {
        InTemp(folder =>
        {
            var settings = new ClientSettings();
            var r = Start(settings, folder);
            Key(r, Keys.F5);                                // the adventure menu's SAVE, standard
            Assert.IsType<ListRequest>(r.Runner.Pending);   // the save list page (standard since s207)
            for (int i = 0; i < 3; i++)
                Press(r, GameAction.MenuDown);              // to D
            Press(r, GameAction.Confirm);                   // SAVE (D is empty: no note asked)
            Assert.Null(r.Runner.Pending);                 // back at the command line, no quit question
            r.Runner.Dispose();
            var doc = Read(Path.Combine(folder, "d.json"));
            Assert.Equal(2, doc.Por!.InterfaceState);
            Assert.Equal("anywhere", (string?)doc.Qol![SaveBook.QolKey]!["kind"]);
            var back = Start(settings, folder, Path.Combine(folder, "d.json"));
            Assert.Equal(r.Game.Memory.Position.X, back.Game.Memory.Position.X);
            Assert.Equal(r.Game.Memory.Position.Y, back.Game.Memory.Position.Y);
            back.Runner.Dispose();
        });
    }

    /// <summary>
    /// Save anywhere and the area-change autosave at the first prompt of a new area (save A: the slums' east gate, a
    /// step east into New Phlan, block 0): the saves hold $49F2 = 0 as a camp Save there would (its E is a command
    /// read), so they load into block 0, not the slums (seen in the Client before the fix: the Load took block 20).
    /// </summary>
    [PorFact]
    public void A_save_at_the_first_prompt_of_a_new_area_loads_into_that_area()
    {
        InTemp(folder =>
        {
            var settings = new ClientSettings { Autosaves = 3 };
            var r = Start(settings, folder);
            Assert.Equal(20, r.Game.Vm.CurrentScript);
            Key(r, Keys.Down);                              // face east
            Key(r, Keys.Up);                                // off the slums into block 0
            for (int guard = 0; r.Runner.Pending is not null && guard < 2000; guard++)
            {
                if (r.Runner.Pending is not DelayRequest)
                    Key(r, Keys.Space);
                Thread.Sleep(2);
                Key(r, Keys.None);
            }
            Assert.Equal(0, r.Game.Vm.CurrentScript);
            Assert.Equal(20, r.Game.Memory.Read(0x49F2)); // the command read that follows writes it
            Key(r, Keys.F5);
            Assert.IsType<ListRequest>(r.Runner.Pending); // the save page (AUTOSAVE on)
            for (int i = 0; i < 3; i++)
                Press(r, GameAction.MenuDown);
            Press(r, GameAction.Confirm);                   // SAVE into D
            Assert.Null(r.Runner.Pending);
            var auto =Read(Path.Combine(folder, "auto", "auto-1.json"));
            Assert.Equal(0, PorEngineSave.ToSaveGame(auto).CurrentBlock);
            r.Runner.Dispose();
            var file = Path.Combine(folder, "d.json");
            Assert.Equal(0, PorEngineSave.ToSaveGame(Read(file)).CurrentBlock);
            var back = Start(settings, folder, file);
            Assert.Equal(0, back.Game.Vm.CurrentScript);
            back.Runner.Dispose();
        });
    }
}
