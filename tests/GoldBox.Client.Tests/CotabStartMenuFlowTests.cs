using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's start menu <c>tpov_00a7:01cc</c> in the Client (<see cref="PartyMenuFlow.Cotab"/>) with scripted answers:
/// Add from the Curse roster, Save, Load back into the menu, Remove to the roster, Exit's second question. Needs
/// GOLDBOX_COTAB_DIR.
/// </summary>
public class CotabStartMenuFlowTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_COTAB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class CotabDataFactAttribute : FactAttribute
    {
        public CotabDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    /// <summary>A Curse-data fact that also needs a private fixture folder (tests/fixtures-private/&lt;path&gt;).</summary>
    public sealed class CotabFixtureFactAttribute : FactAttribute
    {
        public CotabFixtureFactAttribute(params string[] path)
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
            else if (Fixtures(path) is null)
                Skip = "needs the private fixture folder tests/fixtures-private/" + string.Join('/', path);
        }
    }

    private sealed class Rig : IDisposable
    {
        public required PartyMenuFlow Flow { get; init; }
        public required DirectoryInfo Temp { get; init; }
        public required ScriptRunner Runner { get; init; }
        public required Func<EclParty, PorGame> MakeGame { get; init; }
        public Queue<object?> Answers { get; } = new();
        public List<PlayerRequest> Asked { get; } = [];
        public bool Quit { get; set; }
        public required ClientPlayer Player { get; init; }
        public required CotabGameDirectory Content { get; init; }
        public required PorViewArt Art { get; init; }
        public PorGame? Game { get; set; }
        public string Roster => Path.Combine(Temp.FullName, "characters");
        public string Saves => Temp.FullName;

        public void Dispose()
        {
            Runner.Dispose();
            Temp.Delete(true);
        }
    }

    /// <summary>The lists asked, without ADD FROM WHERE.</summary>
    private static IEnumerable<PickRequest> Picks(Rig r) => r.Asked.OfType<PickRequest>().Where(p => p.Title != ShellAdd.Question);

    /// <summary>The menu's entries as shown on the last menu request.</summary>
    private static List<string> Shown(Rig r) => [.. r.Asked.OfType<PartyMenuRequest>().Last().Items.Select(i => i.Name)];

    private static Rig Start(bool screens = false, Func<string, AddRosters>? addFrom = null, bool keep = false)
    {
        var content = new CotabGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        var temp = Directory.CreateTempSubdirectory("goldbox-cotab-menu-");
        var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
        player.SaveFolder = temp.FullName;
        var who = new PorPlayer(player, player, player, player, QuickFight: true,
            ConfigureVm: vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(Dir()!)));
        Rig? rig = null;
        object? Ask(PlayerRequest q)
        {
            rig!.Asked.Add(q);
            if (screens)
                return runner.Ask(q); // answered by the screens, on the runner's script thread
            var a = rig.Answers.Count > 0 ? rig.Answers.Dequeue() : throw new InvalidOperationException("no answer for " + q.GetType().Name);
            return HallAnswers.Answer(q, a);
        }
        // An engine save the menu wrote, else the program's own file (SaveA: SAVGAMA.DAT with its members' files).
        string SavePath(char l) => Path.Combine(temp.FullName, GoldBox.Data.Module.Por.PorEngineSave.FileName(l)) is var json && File.Exists(json)
            ? json : Path.Combine(temp.FullName, $"SAVGAM{l}.DAT");
        var texts = new PartyMenuTexts(null, player.Resources);
        var flow = new PartyMenuFlow(Ask, texts, null, null, new PorRoster(Path.Combine(temp.FullName, "por")), 1)
        {
            AddFrom = addFrom?.Invoke(temp.FullName),
            KeepTrainingExperience = () => keep,
            Cotab = new CotabMenuHooks
            {
                NewGame = (party, st) => game = PorGame.CotabNewGame(content, art, party, who, 1, st),
                Load = l => rig!.Game = game = PorGame.LoadCotabSave(content, art, SavePath(l), who, 1),
                Save = (l, g) => player.SaveCotab(l, g, "menu"),
                RosterFolder = Path.Combine(temp.FullName, "characters"),
                Texts = new Dictionary<string, string>(),
                Program = GoldBox.Characters.CotabProgram.Open(Dir()!),
            },
            SaveSlots = () => [.. "ABCDEFGHIJ".Where(l => File.Exists(SavePath(l)))],
            SaveGame = (l, party, g) => player.SaveCotab(l, g!, "menu"),
            Quit = () => rig!.Quit = true,
            Resources = player.Resources,
        };
        rig = new Rig { Player = player, Flow = flow, Temp = temp, Runner = runner, Content = content, Art = art, MakeGame = party => game = PorGame.CotabNewGame(content, art, party, who, 1, CotabStartState.StartUp) };
        return rig;
    }

    /// <summary>Two of the shipped save's members as roster files (<c>NAME.GUY</c>), as Remove writes them.</summary>
    private static void Roster(Rig r, params int[] members)
    {
        var sg = new CotabSaveGame(File.ReadAllBytes(Path.Combine(Dir()!, "SAVGAMA.DAT")));
        foreach (int k in members)
        {
            var rec = File.ReadAllBytes(Path.Combine(Dir()!, sg.PartyFileStems[k] + ".SAV"));
            CotabRosterFiles.Write(r.Roster, new EclCharacter(rec, CotabSaveGame.RecordFileSize));
        }
    }

    [CotabDataFact]
    public void An_empty_menu_offers_four_entries_and_exit_quits_without_a_second_question()
    {
        using var r = Start();
        r.Answers.Enqueue(HallEntry.Exit); // Exit (Create, Add, Load, Exit)
        r.Answers.Enqueue(0); // yes
        r.Flow.Run();
        Assert.True(r.Quit);
        Assert.Equal(["CREATE CHARACTER", "ADD CHARACTER", "LOAD SAVED GAME", "EXIT"], Shown(r));
        Assert.Single(r.Asked.OfType<ChoiceRequest>());
    }

    [CotabDataFact]
    public void Add_from_the_roster_then_save_then_exit_needs_no_second_question()
    {
        using var r = Start();
        Roster(r, 0, 1);
        // Add (index 1), source Curse (0), pick row 0, pick row 1, then the list's Exit; Save (the slot menu: C);
        // then Exit, yes: saved since, so no second question.
        r.Answers.Enqueue(HallEntry.Add);
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 1));
        r.Answers.Enqueue(new ListAnswer(1, 0));
        // With a current member: Create Drop Modify View Add Remove Save Begin Exit.
        r.Answers.Enqueue(HallEntry.Save); // Save
        r.Answers.Enqueue(2); // slot C (the camp's slot words A..J)
        r.Answers.Enqueue(HallEntry.Exit); // Exit
        r.Answers.Enqueue(0); // yes
        r.Flow.Run();
        Assert.True(r.Quit);
        Assert.Equal(2, r.Flow.Party.Members.Count);
        Assert.Equal(["CREATE CHARACTER", "ADD CHARACTER", "REMOVE CHARACTER", "MODIFY CHARACTER", "NEW NAME FOR CHARACTER", "VIEW CHARACTER", "DELETE CHARACTER", "SAVE CURRENT GAME", "BEGIN ADVENTURING", "EXIT"], Shown(r));
        Assert.True(File.Exists(Path.Combine(r.Saves, GoldBox.Data.Module.Por.PorEngineSave.FileName('C'))));
        // Exit asked once: Save's slot menu and Exit's question are the only choices.
        Assert.Equal(2, r.Asked.OfType<ChoiceRequest>().Count()); // the save slot, Exit
    }

    /// <summary>tests/fixtures-private/&lt;name&gt;, or null.</summary>
    private static string? Fixtures(params string[] name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", .. name]);
            if (Directory.Exists(p))
                return p;
        }
        return null;
    }

    private static void CopyInto(string from, string to, Func<string, bool>? which = null)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.EnumerateFiles(from).Where(f => which?.Invoke(Path.GetFileName(f)) ?? true))
            File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
    }

    /// <summary>Add's Pool source over the files of the DOSBox-X run (fixtures-private/cotab/por-import: the list
    /// showed the four .CHA names, then the two saved-game members with their letter, not the NPC file).</summary>
    [CotabFixtureFact("cotab", "por-import", "por")]
    public void Add_from_pool_lists_cha_then_sav_files_and_converts_the_pick()
    {
        var por = Fixtures("cotab", "por-import", "por")!;
        using var r = Start();
        CopyInto(por, r.Roster);
        r.Answers.Enqueue(HallEntry.Add); // Add
        r.Answers.Enqueue(1); // Pool (DS:759E = 1)
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // BAKSHI
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 5)); // the second saved-game member
        r.Answers.Enqueue(new ListAnswer(1, 0)); // the list's Exit
        r.Answers.Enqueue(HallEntry.Exit); // Exit
        r.Answers.Enqueue(0); // yes
        r.Answers.Enqueue(0); // unsaved: yes again
        r.Flow.Run();
        var first = Picks(r).First();
        Assert.Equal(6, first.Rows.Count);
        Assert.Equal("* BAKSHI", Picks(r).Last().Rows[0].TrimEnd()); // joined: marked
        Assert.Equal(["BAKSHI", "PHINEAS", "RHIANNON", "THRENDER GRONE"], first.Rows.Take(4).Select(x => x.TrimEnd()));
        Assert.EndsWith("FROM SAVED GAME B", first.Rows[4]);
        Assert.Equal(16 + "from saved game B".Length, first.Rows[4].Length);
        Assert.Equal(2, r.Flow.Party.Members.Count);
        var bakshi = r.Flow.Party.Members[0];
        Assert.Equal("BAKSHI", bakshi.Name);
        Assert.Equal(300, bakshi.Record[0x103] | bakshi.Record[0x104] << 8); // the conversion's platinum
        Assert.Equal(0, bakshi.Record[0x143]); // the join's icon slots
        Assert.Equal(1, r.Flow.Party.Members[1].Record[0x143]);
        Assert.Empty(bakshi.Items); // PoR's items are not imported
    }

    /// <summary>ADD FROM WHERE with the other rosters (s204): POOL lists the Client's own PoR roster too, MANAGER the
    /// library's Curse and PoR characters; PoR's go through Curse's import, and all stay where they were.</summary>
    [CotabFixtureFact("cotab", "por-import", "por")]
    public void Add_takes_the_clients_por_roster_and_the_managers_characters()
    {
        var por = Fixtures("cotab", "por-import", "por")!;
        GoldBox.Characters.NativeCharacter Pool(string stem) => GoldBox.Characters.PorCharacterFiles.Read(Path.Combine(por, stem + ".CHA"));
        string porSaves = "", library = "";
        using var r = Start(addFrom: temp =>
        {
            porSaves = Path.Combine(temp, "por-saves");
            library = Path.Combine(temp, "library");
            GoldBox.Characters.PorCharacterFiles.WriteEngineRoster(Path.Combine(porSaves, "characters"), Pool("BAKSHI"));
            var lib = new GoldBox.Characters.CharacterLibrary(library);
            lib.Put(new GoldBox.Characters.PorCharacterCodec().Decode(Pool("PHINEAS")), "import");
            var sg = new CotabSaveGame(File.ReadAllBytes(Path.Combine(Dir()!, "SAVGAMA.DAT")));
            lib.Put(new GoldBox.Characters.CotabCharacterCodec().Decode(
                GoldBox.Characters.CotabCharacterFiles.Read(Path.Combine(Dir()!, sg.PartyFileStems[0] + ".SAV"))), "import");
            return new AddRosters { PorSaves = porSaves, Library = lib };
        });
        r.Answers.Enqueue(HallEntry.Add);
        r.Answers.Enqueue(1); // Pool
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(1, 0));
        r.Answers.Enqueue(HallEntry.Add);
        r.Answers.Enqueue(3); // Manager
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(0, 1));
        r.Answers.Enqueue(new ListAnswer(1, 0));
        r.Answers.Enqueue(HallEntry.Exit);
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(0);
        r.Flow.Run();
        var from = r.Asked.OfType<PickRequest>().First();
        Assert.Equal("ADD FROM WHERE?", from.Title);
        Assert.Equal(["CURSE OF THE AZURE BONDS", "POOL OF RADIANCE", "HILLSFAR", "CHARACTER MANAGER"], from.Rows);
        var lists = Picks(r).ToList();
        Assert.Equal(["BAKSHI"], lists[0].Rows);
        Assert.Equal(2, lists[2].Rows.Count);
        Assert.Single(lists[2].Rows, x => x.StartsWith("PHINEAS", StringComparison.Ordinal) && x.EndsWith("FROM POOL", StringComparison.Ordinal));
        Assert.Equal(3, r.Flow.Party.Members.Count);
        Assert.All(r.Flow.Party.Members, m => Assert.Equal(CotabSaveGame.RecordFileSize, m.Record.Length));
        var bakshi = r.Flow.Party.Members[0];
        Assert.Equal(300, bakshi.Record[0x103] | bakshi.Record[0x104] << 8); // Curse's import's platinum
        Assert.Equal(2, new GoldBox.Characters.CharacterLibrary(library).List().Count());
        Assert.Equal(["BAKSHI"], new PorRoster(Path.Combine(porSaves, "characters")).Entries(null));
    }

    /// <summary>Add's Hillsfar source: the folder's 188-byte .HIL files by name; a pick is LoadChar's mode 2.</summary>
    [CotabFixtureFact("hillsfar", "run1", "in")]
    public void Add_from_hillsfar_lists_hil_files_and_adds_the_pick()
    {
        var hil = Fixtures("hillsfar", "run1", "in")!;
        using var r = Start();
        CopyInto(hil, r.Roster);
        int files = Directory.EnumerateFiles(hil).Count(f => f.EndsWith(".HIL", StringComparison.OrdinalIgnoreCase) && new FileInfo(f).Length == 188);
        Assert.True(files > 0);
        r.Answers.Enqueue(HallEntry.Add); // Add
        r.Answers.Enqueue(2); // Hillsfar (DS:759E = 2)
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(1, 0));
        // The program's merge leaves the hall flag $7EA8 = 0xFF (tpov_00a1:1f35; DOSBox-X s122: Train on the start
        // menu). Fixed (original-bugs.md): the flag is 0 again after the add, the menu has no Train and no H, so
        // Exit is the ninth entry.
        r.Answers.Enqueue(HallEntry.Exit); // Exit
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(0);
        r.Flow.Run();
        Assert.Equal(10, Shown(r).Count);
        Assert.Equal(["CREATE CHARACTER", "ADD CHARACTER", "REMOVE CHARACTER", "MODIFY CHARACTER", "NEW NAME FOR CHARACTER", "VIEW CHARACTER", "DELETE CHARACTER", "SAVE CURRENT GAME", "BEGIN ADVENTURING", "EXIT"], Shown(r));
        var first = Picks(r).First();
        Assert.Equal(files, first.Rows.Count);
        Assert.Single(r.Flow.Party.Members);
        Assert.Equal(first.Rows[0].TrimEnd(), r.Flow.Party.Members[0].Name);
        // the second list shows the pick marked
        Assert.StartsWith("* ", Picks(r).Last().Rows[0]);
    }

    /// <summary>
    /// Add from Hillsfar when a <c>.CHA</c> holds the Hillsfar character's stored name but the file named like the
    /// <c>.HIL</c> is not there: the open root:5eb7 names the file it wants, the <c>.HIL</c>'s stem with <c>.cha</c>
    /// (DOSBox-X s125, BAKSHI.HIL with the record under OTHER.CHA: "Couldn't find BAKSHI.cha. Check install." for
    /// ever). The Client says it once over the list and adds nobody (original-bugs.md).
    /// </summary>
    [CotabFixtureFact("hillsfar", "run1", "in")]
    public void Add_from_hillsfar_names_the_missing_merge_file_once_and_adds_nobody()
    {
        var hil = Fixtures("hillsfar", "run1", "in")!;
        using var r = Start();
        Directory.CreateDirectory(r.Roster);
        File.Copy(Path.Combine(hil, "BAKSHI.HIL"), Path.Combine(r.Roster, "BAKSHI.HIL"));
        File.Copy(Path.Combine(hil, "BAKSHI.CHA"), Path.Combine(r.Roster, "OTHER.CHA"));
        r.Answers.Enqueue(HallEntry.Add); // Add
        r.Answers.Enqueue(2); // Hillsfar
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(null); // the message's time
        r.Answers.Enqueue(new ListAnswer(1, 0)); // the list again: its Exit
        r.Answers.Enqueue(HallEntry.Exit); // Exit (the empty menu's fourth entry)
        r.Answers.Enqueue(0);
        r.Flow.Run();
        Assert.Empty(r.Flow.Party.Members);
        Assert.Equal(2, Picks(r).Count());
        string told = Assert.Single(r.Asked.OfType<DelayRequest>()).BottomLine!.Value.Text;
        Assert.Contains("BAKSHI.CHA", told, StringComparison.Ordinal);
        Assert.DoesNotContain(".HIL", told, StringComparison.OrdinalIgnoreCase);
        Assert.True(told.Length <= 40);
    }

    [CotabDataFact]
    public void An_unsaved_party_asks_again_and_no_saves_and_stays()
    {
        using var r = Start();
        Roster(r, 0);
        r.Answers.Enqueue(HallEntry.Add); // Add
        r.Answers.Enqueue(0); // Curse
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(1, 0)); // the list's Exit
        r.Answers.Enqueue(HallEntry.Exit); // Exit
        r.Answers.Enqueue(0); // quit: yes
        r.Answers.Enqueue(1); // quit unsaved: no → the save
        r.Answers.Enqueue(0); // slot A
        r.Answers.Enqueue(HallEntry.Exit); // Exit again
        r.Answers.Enqueue(0); // yes: saved, so it quits
        r.Flow.Run();
        Assert.True(r.Quit);
        Assert.True(File.Exists(Path.Combine(r.Saves, GoldBox.Data.Module.Por.PorEngineSave.FileName('A'))));
    }

    /// <summary>NEW NAME (ours, ALL-Q8): the saved game has the new name, one made before keeps the old, and so does the roster's file.</summary>
    [CotabDataFact]
    public void A_renamed_member_is_saved_under_the_new_name()
    {
        using var r = Start();
        Roster(r, 0, 1);
        r.Answers.Enqueue(HallEntry.Add);
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(1, 0));
        r.Answers.Enqueue(HallEntry.Save);
        r.Answers.Enqueue(1); // a save made before
        r.Answers.Enqueue(HallEntry.Rename);
        r.Answers.Enqueue("Sir Test");
        r.Answers.Enqueue(HallEntry.Save);
        r.Answers.Enqueue(2);
        r.Answers.Enqueue(HallEntry.Exit);
        r.Answers.Enqueue(0);
        string folder = r.Flow.Cotab!.RosterFolder;
        var files = Directory.GetFiles(folder).Order().ToList();
        r.Flow.Run();
        Assert.Equal("SIR TEST", Assert.Single(r.Flow.Party.Members).Name);
        Assert.DoesNotContain("SIR TEST", File.ReadAllText(Path.Combine(r.Saves, GoldBox.Data.Module.Por.PorEngineSave.FileName('B'))));
        Assert.Contains("SIR TEST", File.ReadAllText(Path.Combine(r.Saves, GoldBox.Data.Module.Por.PorEngineSave.FileName('C'))));
        Assert.Equal(files, Directory.GetFiles(folder).Order());
    }

    /// <summary>
    /// The save writer's disk-space test (<c>tpov_00a1:3f5e</c> step 2): 0x3208 for a new slot plus 0x1A6 a member,
    /// 0x3F an item, 9 an effect; refused below that unless more than 0xFFFF bytes are free, and nothing is written.
    /// </summary>
    [CotabDataFact]
    public void A_save_with_no_room_on_the_disk_is_refused_and_writes_nothing()
    {
        using var r = Start();
        Roster(r, 0, 1);
        r.Answers.Enqueue(HallEntry.Add);
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 1));
        r.Answers.Enqueue(new ListAnswer(1, 0));
        r.Answers.Enqueue(HallEntry.Save); // Save
        r.Answers.Enqueue(2); // slot C: no room
        r.Answers.Enqueue(HallEntry.Save); // Save again with room
        r.Answers.Enqueue(2);
        r.Answers.Enqueue(HallEntry.Exit); // Exit
        r.Answers.Enqueue(0);
        bool first = true;
        var party = r.Flow.Party;
        r.Player.DiskFree = _ =>
        {
            ushort need = CotabSaveGame.RoomNeeded(party, false);
            Assert.Equal(0x3208 + party.Members.Sum(m => 0x1A6 + 0x3F * m.Items.Count + 9 * m.Effects.Count), need);
            if (first)
            {
                first = false;
                Assert.Empty(Directory.GetFiles(r.Temp.FullName, "*.json"));
                return need - 1;
            }
            return need;
        };
        r.Flow.Run();
        Assert.True(r.Quit);
        Assert.False(first);
        Assert.Single(Directory.GetFiles(r.Temp.FullName, "*.json"));
        Assert.Contains(r.Asked.OfType<PartyMenuRequest>(), m => m.Notice is { } n && n.Contains("ROOM", StringComparison.OrdinalIgnoreCase));
        Assert.True(CotabSaveGame.HasRoom(0x10000, 0xFFFF));
        Assert.True(CotabSaveGame.HasRoom(0x3208, 0x3208));
        Assert.False(CotabSaveGame.HasRoom(0x3207, 0x3208));
        Assert.False(CotabSaveGame.HasRoom(-1, 0));
    }

    [CotabDataFact]
    public void A_menu_save_loads_back_into_the_menu_with_its_party()
    {
        using var r = Start();
        Roster(r, 0, 2);
        r.Answers.Enqueue(HallEntry.Add); // Add
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 1));
        r.Answers.Enqueue(new ListAnswer(1, 0));
        r.Answers.Enqueue(HallEntry.Save); // Save
        r.Answers.Enqueue(1); // slot B
        // Remove both, each written back to the roster (same name: overwrite? yes)
        r.Answers.Enqueue(HallEntry.Remove);
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(HallEntry.Remove);
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(HallEntry.Load); // Load (Create Add Load Exit)
        r.Answers.Enqueue(0); // the only slot: B
        r.Answers.Enqueue(HallEntry.Exit); // Exit (the loaded party is up again)
        r.Answers.Enqueue(0); // yes
        r.Answers.Enqueue(0); // quit unsaved: yes
        r.Flow.Run();
        Assert.True(r.Quit);
        Assert.Equal(2, r.Flow.Party.Members.Count);
        Assert.Equal(2, CotabRosterFiles.List(r.Roster).Count);
    }

    [CotabDataFact]
    public void Create_writes_the_rolled_character_to_the_roster_as_the_core_makes_it()
    {
        using var r = Start();
        r.Answers.Enqueue(HallEntry.Create); // Create
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 5)); // human
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 1)); // female
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // the human's first class
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // the first alignment
        r.Answers.Enqueue(0); // roll again: yes
        r.Answers.Enqueue(1); // roll again: no
        r.Answers.Enqueue("tester");
        // the icon editor tpov_00a7:3ec6 (Parts tint-1 tint-2 Size Exit): Parts, Head, Next, Keep, Exit, Exit, then yes
        foreach (int a in new[] { 0, 0, 0, 2, 2, 4, 0 })
            r.Answers.Enqueue(a);
        r.Answers.Enqueue(0); // save TESTER: yes
        r.Answers.Enqueue(HallEntry.Exit); // Exit
        r.Answers.Enqueue(0); // yes
        r.Flow.Run();
        Assert.True(r.Quit);
        Assert.Equal(3, r.Asked.OfType<SheetRequest>().Count()); // two rolls, SAVE TESTER?
        Assert.Equal(7, r.Asked.OfType<IconRequest>().Count());
        var files = CotabRosterFiles.Read(r.Roster, "TESTER");
        Assert.NotNull(files);
        var ds = GoldBox.Characters.CotabProgram.Open(Dir()!);
        var rng = new TurboPascalRandom(1);
        var cc = new GoldBox.Characters.CotabCharacterCreation(ds, rng.Next, GoldBox.Characters.CotabTraining.Fixes.Fixed);
        cc.PickRace(7);
        cc.PickGender(1);
        cc.PickClass(cc.ClassChoices()[0]);
        cc.PickAlignment(cc.AlignmentChoices()[0]);
        cc.Roll();
        cc.Roll();
        cc.Keep("TESTER");
        Assert.Equal(1, files.Value.Record[0x141]); // the head the editor stepped to and kept
        cc.Record[0x141] = 1;
        Assert.Equal(cc.Record, files.Value.Record);
        Assert.True(cc.Record[0x109] > 1, "the training raised the level from the XP");
    }

    /// <summary>
    /// DOSBox-X s122 (Create twice, then Add): the list menu <c>tpov_0104:0e9f</c> shows each list's label every time (a
    /// list that fits takes the shared top to 0), with the words Select and Exit, and Select takes the lit row; the
    /// save question is in colour 13; Add's source question is a page of its own, and its list is the paged page.
    /// </summary>
    [CotabDataFact]
    public void Creates_lists_keep_their_label_and_select_word_and_add_asks_on_a_page()
    {
        using var r = Start();
        Roster(r, 0);
        r.Flow.Highlight.ListPaged(5); // a top some earlier list left
        r.Answers.Enqueue(HallEntry.Create); // Create
        r.Answers.Enqueue(new ListAnswer(0, 5)); // Select on human
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(1, 0)); // Exit on the alignment list: no character
        r.Answers.Enqueue(HallEntry.Add); // Add
        r.Answers.Enqueue(0); // Curse
        r.Answers.Enqueue(new ListAnswer(1, 0)); // the list's Exit
        r.Answers.Enqueue(HallEntry.Exit); // Exit
        r.Answers.Enqueue(0); // yes
        r.Flow.Run();
        Assert.True(r.Quit);
        var picks = Picks(r).ToList();
        Assert.Equal(5, picks.Count);
        foreach (var p in picks.Take(4))
        {
            Assert.Equal(2, p.Actions.Count);
            Assert.Equal(1, p.CancelAction);
            Assert.StartsWith("S", p.Actions[0], StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(0, r.Flow.Highlight.ListTop);
        Assert.Equal(3, r.Asked.OfType<PickRequest>().Single(p => p.Title == ShellAdd.Question).Rows.Count);
        var add = picks[4];
        Assert.NotNull(add.List?.Paging);
        Assert.Equal(CharacterPages.RosterRows, add.List!.Paging!.Rows);
        Assert.Equal(["ADD", "EXIT"], add.Actions);
    }

    /// <summary>
    /// Curse's hall in a running game (PROGRAM 0 on the overlay; DOSBox-X s173, Tilverton's hall, save H of
    /// <c>tests/fixtures-private/cotab/hall-train</c>): after Y, "Congratulations..." stays on the start menu's screen
    /// over the "will become" page (row 4 and row 24 drawn); the overlay had popped at the pause and shown the area's
    /// view with no line.
    /// </summary>
    [CotabDataFact]
    public void The_halls_congratulations_stay_on_the_page_over_the_running_game()
    {
        using var r = Start(screens: true);
        var ds = GoldBox.Characters.CotabProgram.Open(Dir()!);
        var rng = new TurboPascalRandom(7);
        var cc = new GoldBox.Characters.CotabCharacterCreation(ds, rng.Next, GoldBox.Characters.CotabTraining.Fixes.Fixed);
        cc.PickRace(7);
        cc.PickGender(0);
        cc.PickClass(2); // fighter
        cc.PickAlignment(cc.AlignmentChoices()[0]);
        cc.Roll();
        cc.Keep("TRAINEE");
        var c = new EclCharacter(cc.Record, GoldBox.Characters.CotabCharacterCreation.RecordSize);
        BitConverter.GetBytes((int)GoldBox.Characters.CotabTraining.XpFor(ds, 2, c.Record[0x10B] + 1)).CopyTo(c.Record, 0x127);
        BitConverter.GetBytes((ushort)300).CopyTo(c.Record, 0x103);
        var party = new EclParty();
        party.Members.Add(c);
        party.CurrentIndex = 0;
        var hall = r.MakeGame(party);
        hall.Memory.Write(CotabStartMenu.HallCell, 0xFF);
        var host = new Screens();
        var art = new ClientArt(r.Content, r.Art, new GoldBox.Client.ScreenPalette(), PorArtChoice.Dos);
        host.Push(new GoldBox.Client.Screens.ExploreScreen(hall, r.Player, r.Runner, host)
        {
            PartyPages = () => new GoldBox.Client.Screens.PartyMenuScreen(r.Flow, r.Runner, host, r.Art.Font, r.Player.Resources, art, _ => null!)
                { Overlay = true },
        });
        r.Player.CotabHall = () =>
        {
            r.Flow.Cotab!.Hall = hall;
            r.Flow.Run();
        };
        r.Runner.Start(() => r.Player.Program(0));
        var input = new GoldBox.Client.Input.ActionInput(GoldBox.Client.Input.InputBindings.Defaults());
        void Pass(Microsoft.Xna.Framework.Input.Keys? k = null)
        {
            input.Update(k is { } key ? new Microsoft.Xna.Framework.Input.KeyboardState(key) : default, default, default, TimeSpan.Zero, _ => null);
            host.Top.Update(input);
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
        }
        bool Drawn(int row)
        {
            var f = new GoldBox.Core.Explore.IndexedFrame(320, 200);
            host.Top.Draw(f, input);
            for (int y = row * 8; y < row * 8 + 8; y++)
                for (int x = 8; x < 200; x++)
                    if (f[x, y] != 0)
                        return true;
            return false;
        }
        Pass();
        Assert.IsType<PartyMenuRequest>(r.Runner.Pending);
        Pass(Microsoft.Xna.Framework.Input.Keys.T);
        Assert.IsType<ChoiceRequest>(r.Runner.Pending); // Do you wish to train?
        Pass(Microsoft.Xna.Framework.Input.Keys.Y);
        // the script thread sets the line, then asks for the pause
        Assert.True(SpinWait.SpinUntil(() => r.Runner.Pending is DelayRequest && r.Flow.Hall.Message is not null, 2000));
        Pass();
        Assert.IsType<GoldBox.Client.Screens.PartyMenuScreen>(host.Top);
        Assert.NotNull(r.Flow.Hall.Message); // Hall.Congratulations
        Assert.True(Drawn(4));  // the name and "will become:"
        Assert.True(Drawn(24)); // "Congratulations..."
    }

    [CotabDataFact]
    public void Train_in_the_hall_raises_the_class_and_pays_the_fee()
    {
        using var r = Start();
        var ds = GoldBox.Characters.CotabProgram.Open(Dir()!);
        var rng = new TurboPascalRandom(7);
        var cc = new GoldBox.Characters.CotabCharacterCreation(ds, rng.Next, GoldBox.Characters.CotabTraining.Fixes.Fixed);
        cc.PickRace(7);
        cc.PickGender(0);
        cc.PickClass(2); // fighter
        cc.PickAlignment(cc.AlignmentChoices()[0]);
        cc.Roll();
        cc.Keep("TRAINEE");
        var c = new EclCharacter(cc.Record, GoldBox.Characters.CotabCharacterCreation.RecordSize);
        int level = c.Record[0x10B];
        long next = GoldBox.Characters.CotabTraining.XpFor(ds, 2, level + 1);
        BitConverter.GetBytes((int)next).CopyTo(c.Record, 0x127);
        BitConverter.GetBytes((ushort)300).CopyTo(c.Record, 0x103); // 300 platinum = 1500 gold
        var party = new EclParty();
        party.Members.Add(c);
        party.CurrentIndex = 0;
        var g = r.MakeGame(party);
        g.Memory.Write(CotabStartMenu.HallCell, 0xFF);
        r.Flow.Cotab!.Hall = g;
        r.Answers.Enqueue(HallEntry.Train); // Train (Create, Drop, Modify, Train, …)
        r.Answers.Enqueue(0); // train: yes
        r.Answers.Enqueue(null); // the message's pause
        // the answers run out at the menu after Train
        Assert.Throws<InvalidOperationException>(() => r.Flow.Run());
        Assert.Contains("TRAIN CHARACTER", Shown(r));
        Assert.Equal(level + 1, c.Record[0x10B]);
        Assert.Equal(1500 - GoldBox.Characters.CotabTraining.Fee, GoldBox.Characters.CotabTraining.Gold(c.Record, ds));
        Assert.Equal(2, r.Asked.OfType<PartyMenuRequest>().Count());
    }

    /// <summary>Curse's hall: No costs nothing; Yes cuts the experience above one level, or with the player option keeps it;
    /// no second level in the visit, the next one gives it (docs/re/original-bugs.md).</summary>
    [CotabDataFact]
    public void Training_in_the_hall_cuts_on_yes_only_or_keeps_the_experience()
    {
        foreach (bool keep in new[] { false, true })
        {
            using var r = Start(keep: keep);
            var ds = GoldBox.Characters.CotabProgram.Open(Dir()!);
            var cc = new GoldBox.Characters.CotabCharacterCreation(ds, new TurboPascalRandom(7).Next, GoldBox.Characters.CotabTraining.Fixes.Fixed);
            cc.PickRace(7);
            cc.PickGender(0);
            cc.PickClass(2); // fighter
            cc.PickAlignment(cc.AlignmentChoices()[0]);
            cc.Roll();
            cc.Keep("TRAINEE");
            var c = new EclCharacter(cc.Record, GoldBox.Characters.CotabCharacterCreation.RecordSize);
            int level = c.Record[0x10B], xp = (int)GoldBox.Characters.CotabTraining.XpFor(ds, 2, level + 4);
            BitConverter.GetBytes(xp).CopyTo(c.Record, 0x127);
            BitConverter.GetBytes((ushort)2000).CopyTo(c.Record, 0x103);
            var party = new EclParty();
            party.Members.Add(c);
            party.CurrentIndex = 0;
            var g = r.MakeGame(party);
            g.Memory.Write(CotabStartMenu.HallCell, 0xFF);
            r.Flow.Cotab!.Hall = g;
            void Visit(params object?[] answers)
            {
                r.Answers.Clear();
                foreach (var a in answers)
                    r.Answers.Enqueue(a);
                Assert.Throws<InvalidOperationException>(() => r.Flow.Run()); // the answers run out at the menu
            }
            int Xp() => BitConverter.ToInt32(c.Record, 0x127);
            Visit(HallEntry.Train, 1); // No
            Assert.Equal((level, xp), (c.Record[0x10B], Xp()));
            Visit(HallEntry.Train, 0, null, HallEntry.Train, null); // Yes; then refused
            Assert.Equal((level + 1, keep), (c.Record[0x10B], Xp() == xp));
            Visit(HallEntry.Train, 0, null);
            Assert.Equal((keep ? level + 2 : level + 1, keep), (c.Record[0x10B], Xp() == xp));
        }
    }

    [CotabDataFact]
    public void H_in_the_hall_lists_the_classes_a_human_qualifies_for_and_changes_the_class()
    {
        using var r = Start();
        var ds = GoldBox.Characters.CotabProgram.Open(Dir()!);
        var rng = new TurboPascalRandom(7);
        var cc = new GoldBox.Characters.CotabCharacterCreation(ds, rng.Next, GoldBox.Characters.CotabTraining.Fixes.Fixed);
        cc.PickRace(7);
        cc.PickGender(0);
        cc.PickClass(2); // fighter
        cc.PickAlignment(cc.AlignmentChoices()[0]);
        cc.Roll();
        cc.Keep("CHANGER");
        var c = new EclCharacter(cc.Record, GoldBox.Characters.CotabCharacterCreation.RecordSize);
        for (int a = 0; a < 6; a++)
            c.Record[0x10 + 2 * a] = c.Record[0x11 + 2 * a] = 18;
        int level = c.Record[0x10B];
        var choices = GoldBox.Characters.CotabClassChange.Choices(c.Record, ds);
        // an item the new class can't use, with a power of its own: both go (original-bugs.md, "An item's power after a class change")
        var item = new byte[0x3F];
        item[0x2E] = (byte)Enumerable.Range(1, 0x40).First(t => ds.Item(t, 13) != 0 && (ds.Item(t, 13) & ds.At(GoldBox.Characters.CotabProgram.ClassItemMask + choices[0])) == 0);
        (item[0x34], item[0x3D], item[0x3E]) = (1, 0x2B, 0x80);
        c.Items.Add(item);
        c.Effects.Add([0x2B, 0, 0, 0, 0, 0, 0, 0, 0]);
        Assert.NotEmpty(choices);
        Assert.DoesNotContain(2, choices);
        var party = new EclParty();
        party.Members.Add(c);
        party.CurrentIndex = 0;
        var g = r.MakeGame(party);
        g.Memory.Write(CotabStartMenu.HallCell, 0xFF);
        r.Flow.Cotab!.Hall = g;
        r.Answers.Enqueue(HallEntry.ChangeClass); // H (Create, Drop, Modify, Train, Human change, …)
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(null); // the message's pause
        // the answers run out at the menu after the change
        Assert.Throws<InvalidOperationException>(() => r.Flow.Run());
        Assert.Equal(choices.Count, Picks(r).Single().Rows.Count);
        Assert.Equal(choices[0], c.Record[0x75]);
        Assert.Equal((0, false), (item[0x34], c.HasEffect(0x2B)));
        Assert.Equal(0, c.Record[0x10B]);
        Assert.Equal(level, c.Record[0x113]);
        Assert.Equal(1, c.Record[0x109 + choices[0]]);
        // H is offered once: the old class hides it
        Assert.False(CotabStartMenu.HumanChangeOffered(c));
        Assert.Equal(2, r.Asked.OfType<PartyMenuRequest>().Count());
    }

    [CotabDataFact]
    public void Modify_steps_a_value_renames_and_keeps_as_the_core_does()
    {
        using var r = Start();
        var ds = GoldBox.Characters.CotabProgram.Open(Dir()!);
        var cc = new GoldBox.Characters.CotabCharacterCreation(ds, new TurboPascalRandom(11).Next, GoldBox.Characters.CotabTraining.Fixes.Fixed);
        cc.PickRace(7);
        cc.PickGender(0);
        cc.PickClass(5); // magic-user
        cc.PickAlignment(cc.AlignmentChoices()[0]);
        cc.Roll();
        cc.Keep("MAGE");
        var c = new EclCharacter(cc.Record, GoldBox.Characters.CotabCharacterCreation.RecordSize);
        var want = (byte[])cc.Record.Clone();
        var m = new GoldBox.Characters.CotabModify(want, ds);
        m.Key(GoldBox.Characters.CotabModify.KeyEnd, true); // Int
        m.Key(GoldBox.Characters.CotabModify.KeyRight, true);
        m.Key(GoldBox.Characters.CotabModify.KeyHome, true); // Str
        m.Key(GoldBox.Characters.CotabModify.KeyHome, true); // the name
        m.SetName("WIZARD");
        m.Key(GoldBox.Characters.CotabModify.KeyEnter, false);
        m.Key('K', false);
        var party = new EclParty();
        party.Members.Add(c);
        party.CurrentIndex = 0;
        var g = r.MakeGame(party);
        r.Flow.Cotab!.Hall = g;
        r.Answers.Enqueue(HallEntry.Modify); // Modify
        r.Answers.Enqueue(ModifyKey.Down);
        r.Answers.Enqueue(ModifyKey.Right);
        r.Answers.Enqueue(ModifyKey.Up);
        r.Answers.Enqueue(ModifyKey.Up);
        r.Answers.Enqueue(new GoldBox.Core.Shell.ShellModifyAnswer(ModifyKey.Other, Rename: true));
        r.Answers.Enqueue("wizard");
        r.Answers.Enqueue(ModifyKey.Keep);
        Assert.Throws<InvalidOperationException>(() => r.Flow.Run());
        Assert.Equal(want, c.Record);
        Assert.Equal("WIZARD", c.Name);
    }

    /// <summary>The training hall's View, Items, Ready runs Curse's item handler <c>tpov_00af:1b04</c> (the Ready
    /// <c>tpov_00af:1ed6</c> every venue reaches through the Items page <c>tpov_005a:1673</c>), not PoR's 0x2AEEA: MOGION's
    /// item (kind 0x80, +0x3D = 0x59) adds effect 0x59 when readied and removes it when taken off, as in the camp.</summary>
    [CotabDataFact]
    public void The_halls_ready_runs_curses_item_handler()
    {
        using var r = Start();
        var party = new EclParty();
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab) { Name = "A" };
        party.Members.Add(c);
        party.CurrentIndex = 0;
        var g = r.MakeGame(party);
        g.Memory.Write(CotabStartMenu.HallCell, 0xFF);
        r.Flow.Cotab!.Hall = g;
        r.Flow.Party = party;
        var t = r.Flow.ViewTrade();
        Assert.NotNull(t.CotabItemRules);
        Assert.Same(g.Kit!.Spells, t.CotabItemRules!.Value.Spells);
        Assert.NotNull(t.ShowMemorised); // View's S
        var item = new byte[63];
        item[0x2E] = 3;
        item[ItemCommands.Kind] = 0x80;
        item[0x3D] = 0x59;
        t.ItemHandler!(c, item, false);
        Assert.NotNull(EffectHandlers.FindEffect(c, 0x59));
        t.ItemHandler!(c, item, true);
        Assert.Null(EffectHandlers.FindEffect(c, 0x59));
    }

    /// <summary>The start menu (no hall) makes its game for View too, so the same handler runs there.</summary>
    [CotabDataFact]
    public void The_start_menus_ready_runs_curses_item_handler()
    {
        using var r = Start();
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab) { Name = "A" };
        r.Flow.Party.Members.Add(c);
        r.Flow.Party.CurrentIndex = 0;
        var t = r.Flow.ViewTrade();
        Assert.NotNull(t.CotabItemRules);
        Assert.NotNull(t.ShowMemorised);
    }

    /// <summary>The camp's spell table: the program's when there is one; Curse without one (a module) the kit's DS:37DC, so
    /// the camp's Cast exists there; PoR without one: none.</summary>
    [Fact]
    public void The_camps_cast_on_a_curse_module_uses_the_kits_table()
    {
        var program = SpellTable.FromBytes(new byte[100 * 16], 100);
        var kit = SpellTable.FromBytes(new byte[100 * 16], 100);
        Assert.Same(program, ClientPlayer.CampSpellTable(program, true, kit));
        Assert.Same(kit, ClientPlayer.CampSpellTable(null, true, kit));
        Assert.Null(ClientPlayer.CampSpellTable(null, false, kit));
        Assert.Same(program, ClientPlayer.CampSpellTable(program, false, null));
    }

    /// <summary>The shipped save A as the rig's slot A (its members' files are read from the game folder).</summary>
    private static string SaveA(Rig r)
    {
        foreach (var f in Directory.EnumerateFiles(Dir()!, "CHRDATA*"))
            File.Copy(f, Path.Combine(r.Saves, Path.GetFileName(f)));
        string path = Path.Combine(r.Saves, "SAVGAMA.DAT");
        File.Copy(Path.Combine(Dir()!, "SAVGAMA.DAT"), path);
        return path;
    }

    /// <summary>
    /// The hall's menu (PROGRAM 0) with every member removed offers Load; Begin after it ends the running script
    /// (the program returns into the hall's script over the loaded script area: original-bugs.md) and hands the loaded
    /// game on with DS:4FD3 of the menu's entry (docs/re/cotab-start-menu.md section 7).
    /// </summary>
    [CotabDataFact]
    public void The_halls_load_then_begin_drops_the_running_script_for_the_loaded_game()
    {
        using var r = Start();
        SaveA(r);
        var hall = r.MakeGame(new EclParty());
        hall.Memory.GameMode = 4;
        hall.Memory.Write(CotabStartMenu.HallCell, 0xFF);
        r.Flow.Cotab!.Hall = hall;
        r.Answers.Enqueue(HallEntry.Load); // Load (Create, Add, Load, Exit: nobody to train)
        r.Answers.Enqueue(0); // slot A
        r.Answers.Enqueue(HallEntry.Begin); // Begin (Create, Drop, Modify, View, Add, Remove, Save, Begin, Exit)
        var begin = Assert.Throws<HallBeginLoadedException>(() => r.Flow.Run());
        Assert.Equal(["CREATE CHARACTER", "ADD CHARACTER", "LOAD SAVED GAME", "EXIT"], [.. r.Asked.OfType<PartyMenuRequest>().First().Items.Select(i => i.Name)]);
        Assert.Equal("BEGIN ADVENTURING", Shown(r)[8]);
        Assert.NotSame(hall, begin.Game);
        Assert.Same(r.Game, begin.Game);
        Assert.Equal(4, begin.Mode);
        Assert.Equal('A', begin.Slot);
        Assert.True(begin.Game.CotabLoaded);
        Assert.NotEmpty(begin.Game.Memory.Party!.Members);
        Assert.Equal(-1, hall.Vm.CurrentScript);       // nothing ran on the old game
        Assert.Equal(EclStopReason.Exit, begin.Game.EntryRun.Reason);
        Assert.Equal(0, begin.Game.EntryRun.Steps);    // nor on the new one yet: its Begin is the screen's
    }

    /// <summary>A Begin in the hall without a Load goes back to the running script as before (DS:4FD3 back, $7EA8 = 0).</summary>
    [CotabDataFact]
    public void The_halls_begin_without_a_load_returns_to_the_running_script()
    {
        using var r = Start();
        Roster(r, 0);
        var hall = r.MakeGame(new EclParty());
        hall.Memory.GameMode = 4;
        hall.Memory.Write(CotabStartMenu.HallCell, 0xFF);
        r.Flow.Cotab!.Hall = hall;
        r.Answers.Enqueue(HallEntry.Add);
        r.Answers.Enqueue(0);
        r.Answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0));
        r.Answers.Enqueue(new ListAnswer(1, 0));
        Assert.Throws<InvalidOperationException>(() => r.Flow.Run()); // the answers run out at the menu with the member
        Assert.Contains("BEGIN ADVENTURING", Shown(r));
        Assert.Contains("TRAIN CHARACTER", Shown(r));
        hall.Memory.GameMode = 4; // the menu's DS:4FD3 = 0 was left by the run cut short
        r.Answers.Enqueue(HallEntry.Begin);
        r.Flow.Run();
        Assert.Equal(4, hall.Memory.GameMode);
        Assert.Equal(0, hall.Memory.Read(CotabStartMenu.HallCell));
    }

    /// <summary>
    /// The line input root:53f6 (Create's name, the new file name): the prompt, each typed character from the
    /// prompt's length + 1 in colour 15, and no cursor (the routine and its key read root:6812 draw none; DOSBox-X
    /// s122 shows none). The cell after the typed text stays black.
    /// </summary>
    [CotabDataFact]
    public void The_name_prompt_shows_the_typed_text_and_the_cursor()
    {
        using var r = Start(screens: true);
        var host = new Screens();
        var art = new ClientArt(r.Content, r.Art, new GoldBox.Client.ScreenPalette(), PorArtChoice.Dos);
        var screen = new GoldBox.Client.Screens.PartyMenuScreen(r.Flow, r.Runner, host, r.Art.Font, r.Player.Resources, art, _ => null!);
        host.Push(screen);
        const string prompt = "CHARACTER NAME:";
        object? typed = null;
        r.Runner.Start(() => typed = r.Runner.Ask(new TextRequest(prompt, false, 15)));
        var input = new GoldBox.Client.Input.ActionInput(GoldBox.Client.Input.InputBindings.Defaults());
        void Pass(Microsoft.Xna.Framework.Input.Keys? k = null)
        {
            input.Update(k is { } key ? new Microsoft.Xna.Framework.Input.KeyboardState(key) : default, default, default, TimeSpan.Zero, _ => null);
            screen.Update(input);
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
        }
        bool Blank(int col)
        {
            var f = new GoldBox.Core.Explore.IndexedFrame(320, 200);
            screen.Draw(f, input);
            for (int y = 192; y < 200; y++)
                for (int x = col * 8; x < col * 8 + 8; x++)
                    if (f[x, y] != 0)
                        return false;
            return true;
        }
        Pass();
        Assert.IsType<TextRequest>(r.Runner.Pending);
        Assert.False(Blank(prompt.Length + 1)); // the cursor
        Assert.True(Blank(prompt.Length + 2));
        Pass(Microsoft.Xna.Framework.Input.Keys.A);
        Pass(Microsoft.Xna.Framework.Input.Keys.B);
        Assert.False(Blank(prompt.Length + 1));
        Assert.False(Blank(prompt.Length + 2));
        Assert.False(Blank(prompt.Length + 3)); // the cursor after the text
        Assert.True(Blank(prompt.Length + 4));
        // Return ends the line; the runner's work is over then and the screen hands over (the test host's Quit throws).
        Assert.Throws<InvalidOperationException>(() => Pass(Microsoft.Xna.Framework.Input.Keys.Enter));
        Assert.Equal("AB", typed);
    }

    private sealed class Screens : GoldBox.Client.Screens.IScreenHost
    {
        public List<GoldBox.Client.Screens.IScreen> Stack { get; } = [];
        public GoldBox.Client.Screens.IScreen Top => Stack[^1];
        public void Push(GoldBox.Client.Screens.IScreen screen) => Stack.Add(screen);
        public void Pop() => Stack.RemoveAt(Stack.Count - 1);
        public void Quit() => throw new InvalidOperationException("quit");
        public void SaveBindings() { }
    }

    /// <summary>
    /// The same through the screens and the script thread: PROGRAM 0 runs the hall's menu on the overlay over the
    /// running game's screen; Load A and Begin end that thread where it stands (what follows PROGRAM 0 never runs), and
    /// the loaded game takes the screen with its own entry on a new thread: the save's position and party, script 1
    /// (save A's $4BF2 = 0), the running game's memory left as it was.
    /// </summary>
    [CotabDataFact]
    public void The_halls_load_then_begin_hands_the_screen_to_the_loaded_game()
    {
        using var r = Start(screens: true);
        string path = SaveA(r);
        var hall = r.MakeGame(new EclParty());
        hall.Memory.Write(CotabStartMenu.HallCell, 0xFF);
        (hall.Memory.Position.X, hall.Memory.Position.Y, hall.Memory.Position.Facing) = (3, 4, 6); // not the save's square
        var (x, y, facing) = (hall.Memory.Position.X, hall.Memory.Position.Y, hall.Memory.Position.Facing);
        var host = new Screens();
        var art = new ClientArt(r.Content, r.Art, new GoldBox.Client.ScreenPalette(), PorArtChoice.Dos);
        GoldBox.Client.Screens.ExploreScreen? next = null;
        Exception? beginFault = null;
        var explore = new GoldBox.Client.Screens.ExploreScreen(hall, r.Player, r.Runner, host)
        {
            PartyPages = () => new GoldBox.Client.Screens.PartyMenuScreen(r.Flow, r.Runner, host, r.Art.Font, r.Player.Resources, art, _ => null!)
                { Overlay = true },
            HallBegin = b => (beginFault = b.Begin(r.Runner)) is null
                ? next = new GoldBox.Client.Screens.ExploreScreen(b.Game, r.Player, r.Runner, host) : null,
        };
        host.Push(explore);
        r.Player.CotabHall = () =>
        {
            r.Flow.Cotab!.Hall = hall;
            r.Flow.Run();
        };
        bool wentOn = false;
        r.Runner.Start(() =>
        {
            r.Player.Program(0); // the PROGRAM command's handler
            wentOn = true;       // the script's next command
        });
        var input = new GoldBox.Client.Input.ActionInput(GoldBox.Client.Input.InputBindings.Defaults());
        void Pass(Microsoft.Xna.Framework.Input.Keys? k = null)
        {
            input.Update(k is { } key ? new Microsoft.Xna.Framework.Input.KeyboardState(key) : default, default, default, TimeSpan.Zero, _ => null);
            host.Top.Update(input);
            input.Update(default, default, default, TimeSpan.Zero, _ => null);
        }
        Pass();
        Assert.IsType<GoldBox.Client.Screens.PartyMenuScreen>(host.Top);
        var menu = Assert.IsType<PartyMenuRequest>(r.Runner.Pending);
        Assert.Equal(["CREATE CHARACTER", "ADD CHARACTER", "LOAD SAVED GAME", "EXIT"], [.. menu.Items.Select(i => i.Name)]);
        Pass(Microsoft.Xna.Framework.Input.Keys.L);
        Assert.IsNotType<PartyMenuRequest>(r.Runner.Pending);
        Pass(Microsoft.Xna.Framework.Input.Keys.A);
        menu = Assert.IsType<PartyMenuRequest>(r.Runner.Pending);
        Assert.Contains("BEGIN ADVENTURING", menu.Items.Select(i => i.Name));
        var loaded = r.Game!;
        Assert.NotSame(hall, loaded);
        Pass(Microsoft.Xna.Framework.Input.Keys.B);
        for (int i = 0; i < 4 && next is null; i++)
            Pass();
        Assert.Null(beginFault);
        Assert.NotNull(next);
        Assert.Same(next, host.Top);
        Assert.Single(host.Stack);
        Assert.Same(loaded, next!.Game);
        Assert.False(wentOn);
        Assert.Null(r.Runner.Fault);
        // the loaded game: the save's place and party, its own script entered
        var reference = PorGame.LoadCotabSave(r.Content, PorViewArt.Load(r.Content), path,
            new PorPlayer(r.Player, r.Player, r.Player, r.Player, QuickFight: true), 1);
        // (the facing is the entry's: save A's vector 4 turns the party)
        Assert.Equal((reference.Memory.Position.X, reference.Memory.Position.Y), (loaded.Memory.Position.X, loaded.Memory.Position.Y));
        Assert.NotEqual((x, y), (loaded.Memory.Position.X, loaded.Memory.Position.Y));
        Assert.Equal([.. reference.Memory.Party!.Members.Select(m => m.Name)], [.. loaded.Memory.Party!.Members.Select(m => m.Name)]);
        Assert.NotEmpty(loaded.Memory.Party.Members);
        Assert.Equal(1, loaded.Vm.CurrentScript);
        Assert.Equal(0, loaded.Memory.Read(CotabStartMenu.HallCell));
        Assert.Equal(4, loaded.Memory.GameMode);
        // the running game: no script entered, its memory as the hall left it
        Assert.Equal(-1, hall.Vm.CurrentScript);
        Assert.Equal((x, y, facing), (hall.Memory.Position.X, hall.Memory.Position.Y, hall.Memory.Position.Facing));
        Assert.Equal(0xFF, hall.Memory.Read(CotabStartMenu.HallCell));
        // the screen goes on with the loaded game: its entry's first question is answered on the new screen
        if (r.Runner.Pending is { } first)
        {
            // the answer is taken on the script's thread: each pass gives it a moment (400 passes in a row were over before it ran)
            for (int i = 0; i < 2000 && ReferenceEquals(r.Runner.Pending, first); i++)
            {
                Thread.Sleep(5);
                input.Update(new Microsoft.Xna.Framework.Input.KeyboardState(i % 2 == 0 ? [Microsoft.Xna.Framework.Input.Keys.Enter] : []), default, default,
                    TimeSpan.FromMilliseconds(50), _ => null);
                host.Top.Update(input);
            }
            Assert.NotSame(first, r.Runner.Pending);
            Assert.Null(r.Runner.Fault);
            Assert.False(wentOn);
        }
    }
}
