using GoldBox.Characters;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Client.Tests.Support;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Shell.Rules1992;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;
using GoldBox.Data.Module.Gtsf;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>Gateway to the Savage Frontier in the shell (<see cref="GtsfModule"/>): title, ending, big pictures, venues, saves, characters.</summary>
public sealed class GtsfModuleTests
{
    private static readonly Lazy<string> ModuleDir =
        new(() => TestImportCache.Import("gtsf-module", GtsfData.Open().Root, importer: (g, o) => GtsfImporter.Import(g, o)).Dir);

    private static readonly Lazy<string> FirstModuleDir =
        new(() => TestImportCache.Import("gtsf-module-100", GtsfData.Dir10!, importer: (g, o) => GtsfImporter.Import(g, o)).Dir);

    private const ushort ShopFlag = 0x7F6C, TempleFlag = 0x7EE2, VaultFlag = 0x4CFC;

    /// <summary>A new game on the imported module with the game's own six characters.</summary>
    private sealed class Rig : IDisposable
    {
        public readonly ScriptRunner Runner = new();
        public readonly DirectoryInfo Temp = Directory.CreateTempSubdirectory("goldbox-gtsf-client-");
        public readonly GameModule Content;
        public readonly ClientPlayer Player;
        public PorGame Game;
        public int Halls;

        public Rig(bool firstRelease = false)
        {
            Content = GameModule.OpenContent(firstRelease ? FirstModuleDir.Value : ModuleDir.Value);
            Player = TestRig.Player(Runner, () => Game!.Memory);
            Player.Resources = ClientResources.Load(Content);
            Player.Game = () => Game;
            Player.CotabHall = () => Halls++;
            Player.GtsfTexts = Content.ModuleTexts();
            Player.Saves = new SaveBook(new ClientSettings(), Temp.FullName);
            Player.SaveFolder = Temp.FullName;
            var tables = CotabProgram.FromContent(Content)!;
            Game = PorGame.CotabNewGame(Content, PorViewArt.Load(Content), new EclParty(),
                new PorPlayer(Player, Player, Player, Player, ConfigureVm: vm => CotabVmHooks.Attach(vm, tables), QuickFight: true, Qol: Player.Qol), 1, CotabStartState.StartUp);
            GtsfModule.OfferShippedCharacters(firstRelease ? GtsfData.Dir10! : GtsfData.Dir, Roster);
            var party = new EclParty();
            bool missing = false;
            foreach (var (stem, _) in CotabRosterFiles.List(Roster))
            {
                var f = CotabRosterFiles.Read(Roster, stem)!.Value;
                CotabSaveGame.Join(party, CotabSaveGame.LoadChar(Game.Vm, f.Record, f.Items, f.Effects, ref missing));
            }
            Game.SetCotabParty(party);
        }

        public string Roster => Path.Combine(Temp.FullName, "gtsf", "characters");

        public List<PlayerRequest> Do(Action work, Func<PlayerRequest, object?> answer)
        {
            var asked = new List<PlayerRequest>();
            Runner.Start(work);
            while (Runner.Pending is { } r)
            {
                asked.Add(r);
                if (asked.Count > 60)
                    throw new InvalidOperationException("does not leave: " + string.Join("; ", asked.TakeLast(3)));
                Runner.Answer(answer(r));
            }
            if (Runner.Fault is { } fault)
                throw new InvalidOperationException("fault", fault);
            return asked;
        }

        public void Dispose()
        {
            Runner.Dispose();
            Temp.Delete(true);
        }
    }

    private static object? Leave(PlayerRequest r) => r switch
    {
        ChoiceRequest c => c.Items.ToList().IndexOf("EXIT") is var k and >= 0 ? k : c.CancelIndex ?? 0,
        ListRequest => new ListAnswer(-1, 0),
        _ => null,
    };

    private static IEnumerable<(int Script, EclInstruction At, int Steps, string Venue)> Entries(GameModule module)
    {
        foreach (var file in Directory.GetFiles(Path.Combine(ModuleDir.Value, "scripts"), "*.ecl", SearchOption.AllDirectories))
        {
            int script = int.Parse(Path.GetFileNameWithoutExtension(file), System.Globalization.CultureInfo.InvariantCulture);
            var all = new EclAnalysis(module.LoadBlock(module.ScriptDisk(script)!.Value, script)!, EclProfiles.Gtsf12).Instructions.Values.OrderBy(i => i.Offset).ToList();
            for (int n = 0; n < all.Count; n++)
            {
                var i = all[n];
                string? venue = i.Op switch
                {
                    EclOpcodes.Program => i.Operands[0].Lo switch { 0 => "hall", 8 => "ending", 9 => "camp", _ => null },
                    EclOpcodes.Save when i.Operands[0] is { Type: 0, Lo: 1 } => i.Operands[1].Word switch
                    {
                        ShopFlag => "shop", TempleFlag => "temple", VaultFlag => "vault", _ => null,
                    },
                    _ => null,
                };
                if (venue is not null)
                    yield return (script, i, i.Op == EclOpcodes.Program ? 1 : all.FindIndex(n, x => x.Op == EclOpcodes.Combat) - n + 1, venue);
            }
        }
    }

    private static string Row(Rig rig, int row) =>
        new([.. Enumerable.Range(1, 38).Select(c => rig.Player.Text.Cell(row, c).Char is var ch && ch == '\0' ? ' ' : ch)]);

    [GtsfFact]
    public void Its_own_lines_come_from_the_module_and_every_key_the_code_names_is_there()
    {
        using var rig = new Rig();
        var t = rig.Player.Resources.CombatTexts;
        Assert.All(GameText.GtsfOnly, m => Assert.NotNull(rig.Player.Resources.Texts.FromFiles(m)));
        Assert.All(CombatText.GtsfOnly, m => Assert.True(rig.Player.GtsfTexts!.ContainsKey("CombatMsg." + m)));
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(root.FullName, "src", "GoldBox.Client")))
            root = root.Parent!;
        string src = Path.Combine(root.FullName, "src");
        var keys = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith("GtsfTextCatalog.Overlay.cs", StringComparison.Ordinal) && !f.Contains("/obj/", StringComparison.Ordinal))
            .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "\"(Gtsf\\.[0-9a-f]{4}\\.[0-9a-f]{4})\""))
            .Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.True(keys.Count > 10);
        Assert.All(keys, k => Assert.True(t.HasEffect(k), k));
    }

    [GtsfTheory]
    [InlineData(null)]
    [InlineData("LYRA")]
    public void The_experience_award_names_the_amount(string? who)
    {
        using var rig = new Rig();
        rig.Do(() => rig.Player.ExperienceMessage(who, 1500), _ => null);
        string shown = string.Join(" ", Enumerable.Range(17, 6).Select(r => Row(rig, r)));
        Assert.Contains("1500", shown);
        Assert.Contains(who ?? "PARTY", shown, StringComparison.OrdinalIgnoreCase);
    }

    [GtsfTheory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 1, 15, 1)] // the mission done hides the items
    [InlineData(0, 1, 5, 4)]  // the heading, the ring, east and north
    [InlineData(0, 0, 8, 2)]
    public void The_camp_tells_the_missions_items(int done, int ring, int statuettes, int lines)
    {
        using var rig = new Rig();
        void Set(int cell, int v) => rig.Game.Memory.Cells4900[cell - 0x4B00] = (ushort)v;
        Set(0x4D02, done);
        Set(0x4C21, ring);
        Set(0x4C27, statuettes);
        rig.Player.Text.Clear();
        Assert.Equal(lines != 0, CampScreens.GtsfMissionItems(rig.Player.Text, rig.Player.Resources.Texts, rig.Game.Memory));
        Assert.Equal(lines, Enumerable.Range(17, 6).Count(r => Row(rig, r).Trim().Length > 0));
    }

    [GtsfFact]
    public void The_position_line_says_in_boat()
    {
        using var rig = new Rig();
        Assert.NotEqual(StatusLine1992.Activity.InBoat, rig.Game.Status(false)!.Value.Activity);
        rig.Game.Memory.Cells4900[0x4CF5 - 0x4B00] = 1;
        Assert.Equal(StatusLine1992.Activity.InBoat, rig.Game.Status(false)!.Value.Activity);
        Assert.Equal(StatusLine1992.Activity.Camping, rig.Game.Status(true)!.Value.Activity);
    }

    [GtsfFact]
    public void Every_venue_entry_of_the_scripts_opens_its_venue_and_lets_go()
    {
        var module = GameModule.OpenContent(ModuleDir.Value);
        var fails = new List<string>();
        var entries = Entries(module).ToList();
        Assert.Equal("ending 1, hall 6, shop 20, temple 9, vault 3",
            string.Join(", ", entries.GroupBy(e => e.Venue).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
        foreach (var (script, at, steps, venue) in entries)
        {
            using var rig = new Rig();
            ushort pc = (ushort)EclProfiles.Gtsf12.OffsetToAddress(at.Offset);
            string where = $"script {script} ${pc:X4} {venue}";
            try
            {
                rig.Game.Vm.LoadScript(script, module.ScriptDisk(script));
                // SAVE the flag, the price class and the stock up to COMBAT
                var asked = rig.Do(() => rig.Game.Vm.RunFrom(pc, steps), Leave);
                var line = asked.OfType<ChoiceRequest>().FirstOrDefault(c => c.Items.Contains("EXIT"))?.Items ?? [];
                bool right = venue switch
                {
                    "shop" => line.Contains("BUY") && !line.Contains("HEAL"),
                    "temple" => line.Contains("HEAL"),
                    "vault" => line.Contains("ITEMS") || line.Contains("TAKE") || line.Contains("POOL"),
                    "hall" => rig.Halls == 1,
                    _ => asked.OfType<KeyRequest>().Count() == GtsfEnding.Pages.Count,
                };
                if (!right || rig.Player.Interface is not null || rig.Player.GtsfEnd is not null)
                    fails.Add($"{where}: [{string.Join(' ', line)}] {asked.Count} asked, {rig.Player.Interface}");
            }
            catch (InvalidOperationException x)
            {
                fails.Add($"{where}: {x.Message} {x.InnerException}");
            }
        }
        Assert.True(fails.Count == 0, string.Join("\n", fails));
    }

    [Gtsf10Fact]
    public void The_four_statuettes_survive_a_reload_and_the_ending_returns_to_play()
    {
        foreach (bool first in new[] { false, true })
        {
            using var rig = new Rig(first);
            var vm = rig.Game.Vm;
            // Jump to the individual reward instructions with the same party and quest cells.
            void Scene(int area, ushort address, int steps)
            {
                rig.Do(() =>
                {
                    vm.LoadScript(area, rig.Content.ScriptDisk(area));
                    Assert.Equal(EclStopReason.Budget, vm.RunFrom(address, steps).Reason);
                }, Leave);
            }

            Scene(9, 0x91A0, 1);
            Assert.Equal(1, vm.Memory.Read(0x4C27));
            Scene(13, first ? (ushort)0x9421 : (ushort)0x9422, 1);
            Assert.Equal(3, vm.Memory.Read(0x4C27));

            // The gate directs an incomplete collection down the refusal branch.
            ushort gate = first ? (ushort)0x8AAD : (ushort)0x8AB8;
            Scene(20, gate, 2);
            Assert.Equal(gate + 11, vm.Pc);

            var roster = vm.Memory.Party!.Members.Select(m => m.Name).ToArray();
            Assert.Equal(6, roster.Length);
            var tables = CotabProgram.FromContent(rig.Content)!;
            void Reload(char slot)
            {
                Assert.Null(rig.Player.SaveGame(slot));
                var path = rig.Player.Saves!.PathOf(slot)!;
                rig.Game = PorGame.LoadCotabSave(rig.Content, PorViewArt.Load(rig.Content), path,
                    new PorPlayer(rig.Player, rig.Player, rig.Player, rig.Player,
                        ConfigureVm: v => CotabVmHooks.Attach(v, tables), QuickFight: true), 1);
                vm = rig.Game.Vm;
                Assert.Equal(roster, vm.Memory.Party!.Members.Select(m => m.Name));
            }

            Reload('a');
            Assert.Equal(3, vm.Memory.Read(0x4C27));
            Scene(17, 0x95DA, 1);
            Assert.Equal(7, vm.Memory.Read(0x4C27));
            Scene(18, 0x9234, 2);
            Assert.Equal(15, vm.Memory.Read(0x4C27));
            Assert.Equal(1, vm.Memory.Read(0x4C40));

            Reload('b');
            Assert.Equal(15, vm.Memory.Read(0x4C27));
            Assert.Equal(1, vm.Memory.Read(0x4C40));

            var pages = rig.Do(() =>
            {
                // The open gate leads to the guard encounter. Stop before the fight.
                vm.LoadScript(20, rig.Content.ScriptDisk(20));
                vm.RunFrom(gate, 3);
                Assert.Equal(first ? 0x8B06 : 0x8B11, vm.Pc);

                // Resume at the victory check after the final battle and follow both script changes.
                vm.LoadScript(27, rig.Content.ScriptDisk(27));
                vm.Memory.Disk = (byte)vm.CurrentDisk;
                vm.Memory.Write(0xC04D, 0);
                var won = vm.RunFrom(first ? (ushort)0x8A64 : (ushort)0x8A78);
                Assert.Equal(EclStopReason.NewScript, won.Reason);
                Assert.Equal(28, vm.CurrentScript);
                vm.FollowScriptChanges();
            }, Leave);
            Assert.True(pages.OfType<KeyRequest>().Count() >= GtsfEnding.Pages.Count);
            Assert.Equal(1, vm.Memory.Read(0x4D02));
            Assert.Equal(1, vm.CurrentScript);
            Assert.Equal(roster, vm.Memory.Party!.Members.Select(m => m.Name));
            Assert.False(vm.GameEnded);
            Assert.Null(rig.Player.GtsfEnd);
        }
    }

    [GtsfFact]
    public void A_save_from_the_camp_is_gateways_and_loads_again()
    {
        using var rig = new Rig();
        rig.Game.Memory.Party!.Members[0].Hp = 300;
        rig.Game.GtsfVaultFile = GtsfVault.Write([12, 0, 0, 0, 0, 0, 0], []);
        Assert.Null(rig.Player.SaveGame('B'));
        var path = rig.Player.Saves!.PathOf('b')!;
        var save = GoldBox.Data.Module.Por.PorEngineSave.Read(path);
        Assert.Equal(EclProfiles.Gtsf12Name, save.Vm);
        var again = PorGame.LoadCotabSave(rig.Content, PorViewArt.Load(rig.Content), path,
            new PorPlayer(rig.Player, rig.Player, rig.Player, rig.Player, QuickFight: true), 1);
        Assert.Equal(rig.Game.Memory.Party.Members.Select(m => m.Name), again.Memory.Party!.Members.Select(m => m.Name));
        Assert.Equal(300, again.Memory.Party.Members[0].Hp);
        Assert.Equal(12u, GtsfVault.Read(again.GtsfVaultFile).Money[0]);
        Assert.NotEqual("UNREADABLE", rig.Player.Saves.Describe('b', path).Area);
        Assert.All(CharacterImport.Read(path), c => Assert.Equal(GtsfCharacterCodec.FormatId, c.Native!.Format));
        Assert.Same(ModuleShell.Of(GameProfiles.Gtsf), ModuleShell.Of(rig.Game.Memory));
    }

    /// <summary>The shipped six are legal Gateway characters, whose files the manager reads and writes byte for byte.</summary>
    [GtsfFact]
    public void The_games_own_characters_stand_in_the_roster_and_go_through_the_manager()
    {
        using var rig = new Rig();
        Assert.Equal(6, CotabRosterFiles.List(rig.Roster).Count);
        var check = new CotabRulesCheck(CotabProgram.FromContent(rig.Content)!);
        var problems = new List<string>();
        foreach (var file in Directory.GetFiles(rig.Roster, "*.GUY"))
        {
            var c = Assert.Single(CharacterImport.Read(file));
            Assert.Equal(GtsfCharacterCodec.FormatId, c.Native!.Format);
            var back = CharacterFormats.Get(GtsfCharacterCodec.FormatId).Encode(c);
            Assert.Equal(File.ReadAllBytes(file), back.Record);
            problems.AddRange(check.Check(c).Where(i => i.Severity == "error").Select(i => $"{c.Name} {i.Field}: {i.Message}"));
            Assert.NotNull(CharacterExport.NeedsTransfer(c, CotabCharacterCodec.FormatId));
        }
        Assert.Empty(problems);
        // a second start leaves a roster alone that is there already
        File.Delete(Path.Combine(rig.Roster, "GULAIL.GUY"));
        GtsfModule.OfferShippedCharacters(GtsfData.Dir, rig.Roster);
        Assert.Equal(5, CotabRosterFiles.List(rig.Roster).Count);
    }

    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    [Fact]
    public void The_title_waits_as_the_program_and_a_first_key_skips_it()
    {
        var t = new GtsfTitle();
        t.Advance(TimeSpan.Zero, false);
        foreach (var (at, picture) in new[] { (2, 0), (3, 1), (6, 2), (15, 2), (16, 3), (35, 3), (36, 4), (500, 4) })
        {
            t.Advance(at * Second, songPlaying: at >= 3);
            Assert.Equal(picture, t.Picture);
        }
        t.Advance(501 * Second, songPlaying: false);
        Assert.True(t.Done);

        t = new GtsfTitle();
        t.Key(Second);
        Assert.True(t.Done);

        t = new GtsfTitle();
        t.Advance(TimeSpan.Zero, false);
        t.Advance(3 * Second, true);
        t.Key(4 * Second);
        Assert.Equal(2, t.Picture);
        t.Advance(36 * Second, false);
        Assert.Equal(4, t.Picture);
        t.Advance(54 * Second, false);
        Assert.True(t.Done);
    }

    private static ClientArt Art(IGameContent content) => new(content, PorViewArt.Load(content), new ScreenPalette(), PorArtChoice.Dos);

    [GtsfFact]
    public void The_title_and_the_ending_have_their_pictures_and_texts()
    {
        var content = GameModule.OpenContent(ModuleDir.Value);
        var art = Art(content);
        var texts = content.ModuleTexts()!;
        var palette = new ScreenPalette();
        var title = new GtsfTitleScreen(art.GtsfTitleBlocks(), palette.PictureRun, palette.Base, () => { }, () => false, () => { });
        Assert.False(title.Empty);
        var shown = new IndexedFrame(320, 200);
        title.Draw(shown, new ActionInput(InputBindings.Defaults()));
        Assert.Equal(new Microsoft.Xna.Framework.Color(0, 0, 113), palette.Colours[shown[2, 2]]); // the picture's own dark blue
        Assert.Equal(6, GtsfEnding.Pages.Count);
        var frames = new List<byte[]>();
        foreach (var page in GtsfEnding.Pages)
        {
            Assert.All(page.Lines, l => Assert.InRange(texts[GtsfEnding.Key(l)].TrimEnd().Length, 1, 38));
            Assert.All(page.Pictures, p => Assert.NotNull(art.Pictures.Find("BIGPIC", p.Id, GtsfEnding.Disk)));
            var f = new IndexedFrame(320, 200);
            GtsfEndView.Draw(f, new TextFont(new byte[177 * 8]), art.Pictures, page, k => texts.GetValueOrDefault(k));
            frames.Add([.. f.Pixels]);
            // the see-through colour never shows where an overlay's edge lies over the ruins
            if (page.Pictures.Count == 3)
                Assert.NotEqual(13, f[8, 8 + 30]);
        }
        Assert.Equal(6, frames.Select(f => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(f))).Distinct().Count());
    }

    /// <summary>PICTURE 120 and 121 with $4CF8 = 1 (the statuette scenes): each at its own place, the cell cleared; CLEARBOX ends them.</summary>
    [GtsfFact]
    public void Placed_pictures_lie_over_each_other_until_the_box_is_cleared()
    {
        using var rig = new Rig();
        var m = rig.Game.Memory;
        m.Disk = 3;
        m.Write(0x7EE1, 255); // no head
        foreach (byte id in new byte[] { 120, 121 })
        {
            m.Cells4900[CotabPictures.GtsfPlacedCell - 0x4B00] = 1;
            rig.Do(() => rig.Game.Encounter.Picture(id), Leave);
            Assert.Equal(0, m.Cells4900[CotabPictures.GtsfPlacedCell - 0x4B00]);
        }
        Assert.Equal([(120, 3), (121, 3)], m.BigPictureShown!.Value.Placed!.Select(p => ((int)p.Id, p.Disk)));
        var pictures = Art(rig.Content).Pictures;
        var f = new IndexedFrame(320, 200);
        Assert.True(pictures.DrawBig(f, 0, 0, 120, 3, true, true));
        var under = f.Pixels.ToArray();
        Assert.True(pictures.DrawBig(f, 0, 0, 121, 3, true, true));
        var changed = Enumerable.Range(0, under.Length).Where(i => under[i] != f.Pixels[i]).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, i => Assert.True(i % 320 is >= 96 and < 224 && i / 320 is >= 8 and < 128));
        CotabPictures.ClearBox(m);
        Assert.Null(m.BigPictureShown);
        // without the cell the picture goes into the frame as Curse's
        rig.Do(() => rig.Game.Encounter.Picture(121), Leave);
        Assert.Equal((121, null), ((int)m.BigPictureShown!.Value.Id, m.BigPictureShown.Value.Placed));
    }

    [GtsfFact]
    public void The_maze_of_fights_draws_no_view()
    {
        using var rig = new Rig();
        var m = rig.Game.Memory;
        int drawn = 0;
        Assert.True(CotabPictures.ViewRedraw(m, false, false, () => drawn++));
        m.Cells4900[CotabPictures.GtsfNoViewCell - 0x4B00] = 1;
        Assert.False(CotabPictures.ViewRedraw(m, false, false, () => drawn++));
        Assert.Equal(1, drawn);
    }

    /// <summary>The loader of every combat picture (<c>tpov_0138:0000</c>) swaps 0 and 8 in it, so the screen's palette stays.</summary>
    [GtsfFact]
    public void The_fights_pictures_trade_black_and_grey_and_the_screen_does_not()
    {
        using var rig = new Rig();
        var art = new CombatArt(rig.Content);
        Assert.True(art.KeepsEgaPalette);
        var ground = art.Ground(22, dungeon: false)!;
        Assert.True(ground.Pixels.Count(v => v == 8) > ground.Pixels.Length * 3 / 4);
        var icons = Enumerable.Range(1, 127).Select(n => art.Monster(n, false)).OfType<CombatPicture>().ToList();
        Assert.True(icons.Count > 20);
        Assert.All(icons, p => Assert.DoesNotContain((byte)8, p.Pixels));
    }

    /// <summary>The files without a disk number come first (<c>tpov_0168:0ae6</c>): the camp's and the loot's pictures on every disk.</summary>
    [GtsfFact]
    public void The_common_pictures_are_found_on_every_disk()
    {
        using var rig = new Rig();
        var pictures = Art(rig.Content).Pictures;
        for (int disk = 1; disk <= 6; disk++)
        {
            Assert.NotNull(pictures.Find("PIC", CotabPictures.CampPicture, disk));
            Assert.NotNull(pictures.Find("PIC", CotabPictures.LootPicture, disk));
        }
        Assert.NotNull(pictures.Find("PIC", 82, 6));
        Assert.Null(pictures.Find("PIC", 82, 5));
        Assert.NotNull(pictures.Find("HEAD", 1, 2) ?? pictures.Find("HEAD", 0, 2));
    }
}
