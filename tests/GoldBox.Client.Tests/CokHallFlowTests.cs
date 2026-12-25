using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// Champions of Krynn's start menu in a training hall with scripted answers, on an imported module alone (no game folder:
/// its tables are <c>rules/recalc.json</c>'s): Train and its messages' time, K's page and the order gained.
/// </summary>
public sealed class CokHallFlowTests
{
    private static readonly Lazy<string> ModuleDir =
        new(() => TestImportCache.Import("cok-module", Environment.GetEnvironmentVariable("GOLDBOX_COK_DIR")!,
            importer: (g, o) => GoldBox.Data.Module.Cok.CokImporter.Import(g, o)).Dir);

    private sealed class Rig : IDisposable
    {
        public readonly ScriptRunner Runner = new();
        public readonly Queue<object?> Answers = new();
        public readonly List<PlayerRequest> Asked = [];
        public readonly List<List<string>> Pages = [];
        public readonly DirectoryInfo Temp = Directory.CreateTempSubdirectory("goldbox-cok-hall-");
        public readonly PorGame Game;
        public readonly PartyMenuFlow Flow;
        public string? Word;
        public bool Keep;

        public readonly PorViewArt Art;
        public readonly ClientArt ScreenArt;

        /// <param name="live">Questions go to the runner (a screen answers them), not to the scripted answers.</param>
        /// <param name="library">The character manager's library, or null: no manager source.</param>
        /// <param name="characterImport">The module's <c>features.characterImport</c>.</param>
        public Rig(bool live = false, GoldBox.Characters.CharacterLibrary? library = null, bool characterImport = true)
        {
            var content = GameModule.OpenContent(ModuleDir.Value);
            PorGame? game = null;
            var player = new ClientPlayer(Runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            player.SaveFolder = Temp.FullName;
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            var party = new EclParty();
            int size = CreatureLayout.Cok.RecordSize;
            party.Members.Add(new EclCharacter(new byte[size], size, CreatureLayout.Cok) { Name = "STURM" });
            var r = party.Members[0].Record;
            r[0x5C] = 1;                              // a Knight of the Crown
            r[0x100] = 3;                             // knight level 3 (0xF9 + 7)
            r[0x5B] = 7;
            for (int k = 0; k < 6; k++)
                r[0x10 + 2 * k] = r[0x11 + 2 * k] = 18;
            r[0x62] = r[0x197] = 20;
            BitConverter.GetBytes(900000).CopyTo(r, 0x116);
            party.CurrentIndex = 0;
            game = Game = PorGame.CokNewGame(content, Art = PorViewArt.Load(content), party, who, 1);
            ScreenArt = new ClientArt(content, Art, new ScreenPalette(), PorArtChoice.Dos);
            game.Memory.Write(CokStartMenu.HallCell, 127); // as ECL1's halls store it
            var tables = CokModule.ModuleTables(content);
            Assert.NotNull(tables);
            Flow = new PartyMenuFlow(live ? Runner.Ask : Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(Temp.FullName, "por")), 1)
            {
                Cok = new CokMenuHooks
                {
                    NewGame = _ => throw new InvalidOperationException("no new game in the hall"),
                    Load = _ => throw new InvalidOperationException("no load"),
                    Save = (_, _) => null,
                    RosterFolder = Path.Combine(Temp.FullName, "characters"),
                    Texts = content.ModuleTexts()!,
                    Program = () => tables,
                    Hall = game,
                },
                AddFrom = new AddRosters { Library = library },
                CharacterImport = characterImport,
                ProgramWord = () => Word,
                KeepTrainingExperience = () => Keep,
                SaveSlots = () => ['A'],
                Resources = player.Resources,
            };
        }

        private object? Ask(PlayerRequest q)
        {
            Asked.Add(q);
            if (Flow.Hall.Page is { } page)
                Pages.Add([.. page.Select(l => l.Item3)]);
            if (q is IconRequest icon)
                return icon.Hotkeys == "P12SE" ? 4 : 0; // Exit, then "is this icon ok": yes
            object? a = Answers.Count > 0 ? Answers.Dequeue() : throw new InvalidOperationException("no answer");
            if (a is string text && q is PickRequest pick)
                a = new ListAnswer(PickRequest.RowChosen, Enumerable.Range(0, pick.Rows.Count).First(i => pick.Rows[i].Trim().Equals(text, StringComparison.OrdinalIgnoreCase)));
            return HallAnswers.Answer(q, a);
        }

        public void Run(params object?[] answers)
        {
            foreach (var a in answers)
                Answers.Enqueue(a);
            try
            {
                Flow.Run();
            }
            catch (InvalidOperationException e) when (e.Message == "no answer")
            {
                // the scripted answers ran out: the menu asked again
            }
        }

        public void Dispose()
        {
            Runner.Dispose();
            Temp.Delete(true);
        }
    }

    /// <summary>NEW NAME (ours, ALL-Q8) on Krynn's roster.</summary>
    [CokHostWiringTests.CokDataFact]
    public void A_member_gets_a_new_name_but_not_one_in_the_roster()
    {
        using var rig = new Rig();
        var folder = Directory.CreateDirectory(Path.Combine(rig.Temp.FullName, "characters")).FullName;
        File.WriteAllText(Path.Combine(folder, "TANIS.WHO"), "someone else");
        rig.Run(HallEntry.Rename, "tanis", HallEntry.Rename, "Huma");
        Assert.Equal("HUMA", rig.Game.Memory.Party!.Members[0].Name);
        Assert.Contains(rig.Asked.OfType<PartyMenuRequest>(), m => m.Notice == "THE ROSTER HAS SOMEONE OF THAT NAME.");
        rig.Game.Memory.Party.Members[0][CreatureField.Npc] = 0x80; // one of the story's people keeps its name
        int before = rig.Asked.Count;
        rig.Run();
        Assert.DoesNotContain(rig.Asked.Skip(before).OfType<PartyMenuRequest>().First().Items, i => i.Item == HallEntry.Rename);
    }

    [CokHostWiringTests.CokDataFact]
    public void Train_on_a_module_alone_raises_the_level_and_its_message_stands()
    {
        using var rig = new Rig();
        var c = rig.Game.Memory.Party!.Members[0];
        rig.Run(HallEntry.Train, 0, 0, null, null);
        Assert.Equal(4, c.Record[0x100]);
        var pause = Assert.Single(rig.Asked.OfType<DelayRequest>());
        Assert.True(pause.Duration >= ShellTiming.ShellNote);
        Assert.Contains(rig.Pages, p => p.Any(l => l.Contains("KNIGHT", StringComparison.Ordinal)));
    }

    /// <summary>The experience above one level (docs/re/original-bugs.md): No and a refusal cost nothing; the option keeps
    /// it on Yes too, and one visit still gives no second level; the next visit does. Without the option Yes cuts it.</summary>
    [CokHostWiringTests.CokDataFact]
    public void Training_cuts_the_experience_only_on_yes_and_the_option_keeps_it()
    {
        foreach (bool keep in new[] { false, true })
        {
            using var rig = new Rig { Keep = keep };
            var c = rig.Game.Memory.Party!.Members[0];
            BitConverter.GetBytes(900000).CopyTo(c.Record, 0x116);
            int level = c.Record[0x100];
            rig.Run(HallEntry.Train, 0, 1); // No
            Assert.Equal(900000, BitConverter.ToInt32(c.Record, 0x116));
            Assert.Equal(level, c.Record[0x100]);
            rig.Run(HallEntry.Train, 0, 0, null, null, HallEntry.Train, 0, null, null);
            Assert.Equal(level + 1, c.Record[0x100]);
            Assert.Equal(keep, BitConverter.ToInt32(c.Record, 0x116) == 900000);
            rig.Run(HallEntry.Train, 0, 0, null, null);
            Assert.Equal(keep ? level + 2 : level + 1, c.Record[0x100]);
        }
    }

    /// <summary>J with the debug word as the second start word (tpov_00a4:01b4, DS:7140): Train is offered outside a hall
    /// and lifts a member without the experience; without the word J does nothing (s233).</summary>
    [CokHostWiringTests.CokDataFact]
    public void J_with_the_debug_word_trains_anywhere()
    {
        foreach (var word in new[] { "X Helm", "Helm" })
        {
            using var rig = new Rig { Word = word };
            var c = rig.Game.Memory.Party!.Members[0];
            rig.Game.Memory.Write(CokStartMenu.HallCell, 0);
            BitConverter.GetBytes(0).CopyTo(c.Record, 0x116);
            if (word != "X Helm")
            {
                rig.Run('J');
                Assert.All(rig.Asked.OfType<PartyMenuRequest>(), m => Assert.DoesNotContain(m.Items, i => i.Item == HallEntry.Train));
                continue;
            }
            rig.Run('J', HallEntry.Train, 0, 0, null, null);
            Assert.Equal(4, c.Record[0x100]);
            Assert.True(BitConverter.ToInt32(c.Record, 0x116) > 0); // raised to what the level needs
        }
    }

    [CokHostWiringTests.CokDataFact]
    public void K_shows_the_petition_and_change_raises_the_order()
    {
        using var rig = new Rig();
        var c = rig.Game.Memory.Party!.Members[0];
        rig.Run(HallEntry.ChangeClass, 0, 0);
        Assert.Equal(2, c.Record[0x5C]);
        Assert.Equal(["STURM", "IS PETITIONING TO BECOME A", "KNIGHT OF THE SWORD", "STURM MAY BECOME A", "KNIGHT OF THE SWORD"], rig.Pages[0]);
    }

    [CokHostWiringTests.CokDataFact]
    public void The_hall_names_the_class_change_so_its_key_is_K()
    {
        using var rig = new Rig();
        rig.Run();
        var menu = Assert.Single(rig.Asked.OfType<PartyMenuRequest>());
        Assert.Contains(menu.Items, i => i.Name == "KNIGHT CHANGE CLASSES" && i.Item2 == HallEntry.ChangeClass);
        Assert.DoesNotContain(menu.Items, i => i.Name[0] == 'H');
        Assert.Contains('K', rig.Flow.Hotkeys);
        Assert.Contains('I', rig.Flow.Hotkeys);
    }

    [CokHostWiringTests.CokDataFact]
    public void The_knight_page_reads_every_line_from_the_module_at_the_programs_columns()
    {
        var texts = GameModule.OpenContent(ModuleDir.Value).ModuleTexts()!;
        // tpov_00a4:5812 for a five-letter name: column and row of the verdict, its text, then the last row's
        (byte Order, CokTraining.Knighthood Standing, int Column, string Verdict, string? Last)[] cases =
        [
            (1, CokTraining.Knighthood.TooLow, 0x13 - (5 + 0x15) / 2, "STURM IS TOO INEXPERIENCED.", null),
            (2, CokTraining.Knighthood.TooLow, 0x14 - (5 + 0x15) / 2, "STURM IS TOO INEXPERIENCED", null),
            (1, CokTraining.Knighthood.Abilities, 0x13 - (5 + 0x12) / 2, "STURM DOES NOT QUALIFY.", null),
            (2, CokTraining.Knighthood.Abilities, 0x14 - (5 + 0x12) / 2, "STURM DOES NOT QUALIFY.", null),
            (1, CokTraining.Knighthood.Qualifies, 0x13 - (5 + 0xD) / 2, "STURM MAY BECOME A", "KNIGHT OF THE SWORD"),
            (2, CokTraining.Knighthood.Qualifies, 0x13 - (5 + 0xD) / 2, "STURM MAY BECOME A", "KNIGHT OF THE ROSE"),
        ];
        foreach (var (order, standing, column, verdict, last) in cases)
        {
            var page = PartyMenuFlow.CokKnightPage("STURM", order, standing,
                k => texts["PartyMsg." + k]);
            Assert.Equal((0x11, 3, "STURM", (byte)10), page[0]);
            Assert.Equal((10, 7, order == 1 ? "KNIGHT OF THE SWORD" : "KNIGHT OF THE ROSE", (byte)10), page[2]);
            Assert.Equal((column, 9, verdict, (byte)10), page[3]);
            Assert.Equal(last, page.Count > 4 ? page[4].Item3 : null);
        }
    }

    /// <summary>tpov_00a4:5534 gives a new knight plate mail 450, a long sword 50 and a shield 60 after Create's last stat
    /// pass, so the saved word still counts the coins alone; View's panel tpov_00a8:07bb runs the pass tpov_00e6:0d20
    /// before it prints (s227; the shipped knight, same gear and 2 steel, holds 562).</summary>
    [CokHostWiringTests.CokDataFact]
    public void View_counts_a_new_knights_gear() => ViewsGear(ownPass: true);

    /// <summary>A game without the pass (a module imported before s227): the menu's program tables run it.</summary>
    [CokHostWiringTests.CokDataFact]
    public void View_counts_a_new_knights_gear_without_the_games_own_pass() => ViewsGear(ownPass: false);

    private static void ViewsGear(bool ownPass)
    {
        using var rig = new Rig();
        Assert.NotNull(rig.Game.Vm.CokStatRecalc);
        if (!ownPass)
            rig.Game.Vm.CokStatRecalc = null;
        var c = rig.Game.Memory.Party!.Members[0];
        BitConverter.GetBytes((ushort)1).CopyTo(c.Record, 0xF3);
        var tables = rig.Flow.Cok!.Program!()!;
        tables.Recalc.Stat(c);
        var maker = new CokCharacterCreation(tables.Ds, _ => 1, tables.Recalc, tables.Training);
        maker.Character.Record[0x100] = 1;
        maker.Save();
        foreach (var it in maker.Character.Items)
            c.Items.Add(it);
        Assert.Equal(1, c.Word(0x17D));
        rig.Run(HallEntry.View);
        Assert.Equal(450 + 50 + 60 + 1, c.Word(0x17D));
    }

    [CokHostWiringTests.CokDataFact]
    public void The_sheet_has_no_portrait_window_before_any_game_is_loaded()
    {
        using var rig = new Rig();
        Assert.Null(rig.Flow.GameMemory);
        Assert.False(rig.Flow.PortraitShown); // Create's sheet: the box cut "AGE 302" to "AGE 30"
    }

    private sealed class Host : GoldBox.Client.Screens.IScreenHost
    {
        public int Pops { get; private set; }
        public void Push(GoldBox.Client.Screens.IScreen screen) { }
        public void Pop() => Pops++;
        public void Quit() { }
        public void SaveBindings() { }
    }

    /// <summary>Add with nobody to add: its note stays on the hall's page. Until s227 the page closed for the note, which was
    /// drawn under the area view.</summary>
    [CokHostWiringTests.CokDataFact]
    public void Adds_note_stays_on_the_hall_in_a_running_game()
    {
        using var rig = new Rig(live: true);
        var host = new Host();
        var screen = new GoldBox.Client.Screens.PartyMenuScreen(rig.Flow, rig.Runner, host, rig.Art.Font, rig.Flow.Resources, rig.ScreenArt, _ => null!)
            { Overlay = true };
        var input = new GoldBox.Client.Input.ActionInput(GoldBox.Client.Input.InputBindings.Defaults());
        void Pass(Microsoft.Xna.Framework.Input.Keys? k = null)
        {
            input.Update(k is { } key ? new Microsoft.Xna.Framework.Input.KeyboardState(key) : default, default, default, TimeSpan.Zero, _ => null);
            screen.Update(input);
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
        }
        rig.Runner.Start(() => rig.Flow.Run());
        Pass();
        Assert.IsType<PartyMenuRequest>(rig.Runner.Pending);
        Pass(Microsoft.Xna.Framework.Input.Keys.A);
        for (int i = 0; i < 500 && rig.Runner.Pending is not DelayRequest; i++)
            Thread.Sleep(2);
        var note = Assert.IsType<DelayRequest>(rig.Runner.Pending);
        Assert.False(string.IsNullOrWhiteSpace(note.BottomLine?.Text));
        Pass();
        Assert.Equal(0, host.Pops);
    }

    /// <summary>Players' report COK-B3: a new character is in the Add list, and again once removed from the party.</summary>
    [CokHostWiringTests.CokDataFact]
    public void A_new_character_is_in_the_Add_list_before_and_after_a_stay_in_the_party()
    {
        using var rig = new Rig();
        rig.Run(HallEntry.Create, "HUMAN", new ListAnswer(PickRequest.RowChosen, 0), "KNIGHT",
            new ListAnswer(PickRequest.RowChosen, 0), 0, 1, "Huma", 0);
        rig.Run(HallEntry.Add, new ListAnswer(PickRequest.RowChosen, 0), new ListAnswer(1, 0));
        Assert.Equal(["STURM", "HUMA"], rig.Flow.Party.Members.Select(c => c.Name));
        rig.Flow.Party.CurrentIndex = 1;
        rig.Run(HallEntry.Remove, 0, 0);
        Assert.Equal(["STURM"], rig.Flow.Party.Members.Select(c => c.Name));
        rig.Asked.Clear();
        rig.Run(HallEntry.Add, new ListAnswer(PickRequest.RowChosen, 0), new ListAnswer(1, 0));
        Assert.Contains("HUMA", rig.Asked.OfType<PickRequest>().First().Rows.Select(r => r.Trim()));
        Assert.Equal(["STURM", "HUMA"], rig.Flow.Party.Members.Select(c => c.Name));
    }

    /// <summary>Add from the character manager: the library's Champions characters only (the game takes no other game's:
    /// Add tpov_00a4:37a2 lists its own 409-byte files), loaded as a roster file is, HP above 255 whole.</summary>
    [CokHostWiringTests.CokDataFact]
    public void Add_from_the_manager_joins_a_champions_character() => AddFromManager(true);

    /// <summary>A module that forbids other games' characters still offers the manager's own ones.</summary>
    [CokHostWiringTests.CokDataFact]
    public void Add_from_the_manager_stays_without_character_import() => AddFromManager(false);

    private static void AddFromManager(bool characterImport)
    {
        using var temp = new TempFolder();
        var lib = new GoldBox.Characters.CharacterLibrary(temp.Path);
        var dir = Environment.GetEnvironmentVariable("GOLDBOX_COK_DIR")!;
        var shipped = Directory.EnumerateFiles(dir).First(f => Path.GetFileName(f).Equals("CHRDATA3.SAV", StringComparison.OrdinalIgnoreCase));
        var mage = GoldBox.Characters.CharacterImport.Read(shipped).Single();
        lib.Put(mage with { HitPoints = mage.HitPoints with { Max = 300, Current = 290 } }, "import");
        var por = GoldBox.Characters.PorCharacterCodec.Template();
        (por[0], por[1]) = (1, (byte)'P');
        lib.Put(new GoldBox.Characters.PorCharacterCodec().Decode(new GoldBox.Characters.NativeCharacter(por, [], [])), "import");
        var npc = mage.Native!.Record.ToArray();
        (npc[1], npc[0xE7]) = ((byte)'N', 0x80);
        lib.Put(new GoldBox.Characters.CokCharacterCodec().Decode(new GoldBox.Characters.NativeCharacter(npc, [], [])), "import");
        using var rig = new Rig(library: lib, characterImport: characterImport);
        rig.Run(HallEntry.Add, 1, new ListAnswer(PickRequest.RowChosen, 0), new ListAnswer(1, 0));
        var lists = rig.Asked.OfType<PickRequest>().ToList();
        Assert.Equal([ShellAdd.Krynn, ShellAdd.Manager], lists[0].Rows);
        Assert.Equal([mage.Name.TrimEnd()], lists[1].Rows.Select(x => x.TrimEnd()));   // not the Pool of Radiance character, not the NPC
        var joined = rig.Flow.Party.Members[^1];
        Assert.Equal(2, rig.Flow.Party.Members.Count);
        Assert.Equal((mage.Name, 290, 300, mage.Items.Count), (joined.Name, joined.Hp, joined.HpMax, joined.Items.Count));
        Assert.Equal(CokSaveGame.RecordFileSize, joined.Record.Length);
        Assert.Equal(3, lib.List().Count());   // the library keeps its copy
    }

    /// <summary>The manager's rows leave NPCs out where the game's own Add list does; PoR's list tests no NPC byte.</summary>
    [Theory]
    [InlineData("por-dos", 0x84, "por-dos", true)]
    [InlineData("por-dos", 0x84, "cotab-dos", false)]
    [InlineData("cotab-dos", 0xF7, "cotab-dos", false)]
    [InlineData("cotab-dos", 0xF7, "sotsb-dos", false)]
    [InlineData("sotsb-dos", 0xFF, "sotsb-dos", false)]
    [InlineData("sotsb-dos", 0xFF, "pod-dos", false)]
    [InlineData("pod-dos", 0x147, "pod-dos", false)]
    [InlineData("cok-dos", 0xE7, "cok-dos", false)]
    public void The_manager_source_leaves_npcs_out(string format, int npcByte, string game, bool listed)
    {
        using var temp = new TempFolder();
        var lib = new GoldBox.Characters.CharacterLibrary(temp.Path);
        var codec = new GoldBox.Characters.TransferContext().Codec(format);
        foreach (var (letter, flag) in new[] { ('A', 0x7F), ('B', 0x80), ('C', 0xB2) })
        {
            var r = new byte[format switch { "por-dos" => 285, "cotab-dos" => 422, "sotsb-dos" => 439, "pod-dos" => 510, _ => 409 }];
            (r[0], r[1], r[npcByte]) = (1, (byte)letter, (byte)flag);
            lib.Put(codec.Decode(new GoldBox.Characters.NativeCharacter(r, [], [])), "import");
        }
        var rows = new AddRosters { Library = lib }.Manager(game, format, "", []).Select(c => c.Name).Order();
        Assert.Equal(listed ? ["A", "B", "C"] : ["A"], rows);
    }

    private sealed class TempFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("goldbox-cok-lib-").FullName;
        public void Dispose() => Directory.Delete(Path, true);
    }
}
