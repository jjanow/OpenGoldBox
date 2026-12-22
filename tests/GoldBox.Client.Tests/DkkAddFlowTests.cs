using GoldBox.Characters;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// Champions' characters in Death Knights' start menu (docs/re/dkk-cok-import.md): Add's sources and Load's, from Champions' roster,
/// its saved games (the Client's and the game folder's) and the character manager. Needs both game folders.
/// </summary>
public sealed class DkkAddFlowTests
{
    private static string? Folder(string variable) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } d && Directory.Exists(d) ? d : null;

    private sealed class BothGamesFactAttribute : FactAttribute
    {
        public BothGamesFactAttribute()
        {
            if (Folder("GOLDBOX_DKK_DIR") is null || Folder("GOLDBOX_COK_DIR") is null)
                Skip = "set GOLDBOX_DKK_DIR and GOLDBOX_COK_DIR";
        }
    }

    private sealed class Rig : IDisposable
    {
        public readonly ScriptRunner Runner = new();
        public readonly Queue<object?> Answers = new();
        public readonly List<PlayerRequest> Asked = [];
        public readonly DirectoryInfo Temp = Directory.CreateTempSubdirectory("goldbox-dkk-add-");
        public readonly PorGame Game;
        public readonly PartyMenuFlow Flow;
        public readonly DkkChampions Champions;

        public string Roster => Path.Combine(Temp.FullName, "dkk", "characters");

        public Rig(CharacterLibrary? library = null, string? cokDir = null)
        {
            var content = new DkkGameDirectory(Folder("GOLDBOX_DKK_DIR")!);
            PorGame? game = null;
            var player = new ClientPlayer(Runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            game = Game = PorGame.CokNewGame(content, PorViewArt.Load(content), new EclParty(),
                new PorPlayer(player, player, player, player, QuickFight: true), 1);
            Champions = new DkkChampions(Temp.FullName, cokDir, []);
            Flow = new PartyMenuFlow(Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(Temp.FullName, "por")), 1)
            {
                Cok = new CokMenuHooks { NewGame = _ => game, Load = _ => game, Save = (_, _) => null, RosterFolder = Roster },
                Champions = Champions,
                AddFrom = new AddRosters { Library = library },
                Resources = player.Resources,
            };
        }

        private object? Ask(PlayerRequest q)
        {
            Asked.Add(q);
            return HallAnswers.Answer(q, Answers.Count > 0 ? Answers.Dequeue() : throw new InvalidOperationException("no answer"));
        }

        /// <summary>One entry of the menu; the answers may run out while its list is still open.</summary>
        public void Run(Action entry, params object?[] answers)
        {
            foreach (var a in answers)
                Answers.Enqueue(a);
            try
            {
                entry();
            }
            catch (InvalidOperationException e) when (e.Message == "no answer")
            {
            }
        }

        public void Dispose()
        {
            Runner.Dispose();
            Temp.Delete(true);
        }
    }

    [BothGamesFact]
    public void Add_offers_champions_roster_and_the_members_of_its_saves()
    {
        using var rig = new Rig(cokDir: Folder("GOLDBOX_COK_DIR"));
        Directory.CreateDirectory(rig.Champions.RosterFolder);
        File.Copy(PorCharacterFiles.Find(Folder("GOLDBOX_COK_DIR")!, "CHRDATA3.SAV")!, Path.Combine(rig.Champions.RosterFolder, "SOLO.WHO"));
        var source = rig.Flow.DkkChampionSources(rig.Game)[0];
        Assert.Equal(ShellAdd.Krynn, source.Name);
        var rows = source.Rows();
        Assert.Equal(7, rows.Count); // the roster file, then save A's six
        Assert.Equal(rows[3].Name, rows[0].Name);
        Assert.Equal(("", "from saved game A"), (rows[0].Note, rows[3].Note));
        Assert.All(rows, r => Assert.True(r.Imported));
        bool missing = false;
        var c = rows[3].Load()!;
        Assert.Equal(DkkRecord.Size, c.Record.Length);
        DkkSaveGame.Join(rig.Game.Vm, rig.Flow.Party, c, ref missing);
        Assert.Equal(5, source.Rows().Count); // a name in the party is on neither list
    }

    [BothGamesFact]
    public void Load_asks_from_where_and_champions_party_starts_a_new_game()
    {
        using var rig = new Rig(cokDir: Folder("GOLDBOX_COK_DIR"));
        rig.Run(() => rig.Flow.DkkLoad(rig.Flow.Cok!), new ListAnswer(PickRequest.RowChosen, 1), 0);
        Assert.Equal([ShellAdd.DeathKnights, ShellAdd.Krynn], Assert.Single(rig.Asked.OfType<PickRequest>()).Rows);
        Assert.Equal(6, rig.Flow.Party.Members.Count);
        Assert.All(rig.Flow.Party.Members, m => Assert.Equal(DkkRecord.Size, m.Record.Length));
        Assert.Same(rig.Flow.Party, rig.Game.Memory.Party);
        Assert.Equal(0, rig.Game.Memory.GameMode);
    }

    /// <summary>The Client's own Champions save comes before the game folder's, with its hit points above 255; Load > Champions
    /// starts from the same files.</summary>
    [BothGamesFact]
    public void A_champions_save_of_the_client_feeds_add_and_load()
    {
        using var rig = new Rig(cokDir: Folder("GOLDBOX_COK_DIR"));
        var cok = Path.Combine(rig.Temp.FullName, "cok");
        Directory.CreateDirectory(cok);
        var path = Path.Combine(cok, PorEngineSave.FileName('A'));
        var doc = CokEngineSave.FromFolders(File.ReadAllBytes(PorCharacterFiles.Find(Folder("GOLDBOX_COK_DIR")!, "SAVGAMA.DAT")!), "SAVGAMA.DAT",
            new SaveModuleRef { Id = "cok", Version = "1.0.0" }, Folder("GOLDBOX_COK_DIR")!);
        PorEngineSave.Write(path, doc);
        var first = CharacterImport.Read(path)[0].Name;
        var party0 = doc.Party!.ToList();
        var knight = new EclCharacter([.. party0[0].Raw], CokSaveGame.RecordFileSize, CreatureLayout.Cok);
        (knight.HpMax, knight.Hp, knight.HpRolled) = (280, 270, 260);
        party0[0] = party0[0] with { Raw = knight.Record, HitPoints = SavedHitPoints.Of(knight) };
        PorEngineSave.Write(path, doc with { Party = party0 });

        var save = rig.Champions.Save('A');
        Assert.NotNull(save?.Doc);
        Assert.Equal(6, rig.Champions.SaveMembers([]).Count);
        bool missing = false;
        var party = new EclParty();
        var members = rig.Champions.Load('a', rig.Game.Vm, party, ref missing);
        Assert.Equal(6, members!.Count);
        Assert.Equal((first, 270, 280, 260), (members[0].Name, members[0].Hp, members[0].HpMax, members[0].HpRolled));
        Assert.Null(rig.Champions.Load('J', rig.Game.Vm, new EclParty(), ref missing));
    }

    [BothGamesFact]
    public void The_manager_offers_its_death_knights_and_champions_characters()
    {
        var temp = Directory.CreateTempSubdirectory("goldbox-dkk-lib-");
        try
        {
            var lib = new CharacterLibrary(temp.FullName);
            string Shipped(string variable, string name) => PorCharacterFiles.Find(Folder(variable)!, name)!;
            var champion = CharacterImport.Read(Shipped("GOLDBOX_COK_DIR", "CHRDATA3.SAV")).Single();
            lib.Put(champion with { HitPoints = champion.HitPoints with { Max = 300, Current = 290 } }, "import");
            lib.Put(CharacterImport.Read(Shipped("GOLDBOX_DKK_DIR", "CHRDATA2.GAM")).Single(), "import");
            var por = PorCharacterCodec.Template();
            (por[0], por[1]) = (1, (byte)'P');
            lib.Put(new PorCharacterCodec().Decode(new NativeCharacter(por, [], [])), "import");
            using var rig = new Rig(lib);
            var rows = rig.Flow.DkkChampionSources(rig.Game).Single(s => s.Name == ShellAdd.Manager).Rows();
            Assert.Equal([false, true], rows.Select(r => r.Imported).Order());
            var c = rows.Single(r => r.Imported).Load()!;
            Assert.Equal((champion.Name, 290, 300, DkkRecord.Size), (c.Name, c.Hp, c.HpMax, c.Record.Length));
            Assert.Equal(DkkRecord.Size, rows.Single(r => !r.Imported).Load()!.Record.Length);
        }
        finally
        {
            temp.Delete(true);
        }
    }
}
