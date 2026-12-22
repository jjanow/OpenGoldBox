using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// The PARTY TOOLS page on a running Champions of Krynn game (docs/party-tools.md section 6d), on an imported module and
/// its shipped party: CoK's rows and routines, the party list drawn again after a tool, the race hack through a Save and
/// a Load.
/// </summary>
public sealed class CokPartyToolsScreenTests
{
    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private sealed class Rig : IDisposable
    {
        public readonly ScriptRunner Runner = new();
        public readonly DirectoryInfo Temp = Directory.CreateTempSubdirectory("goldbox-cok-tools-");
        public readonly ClientPlayer Player;
        public readonly RaceHackStore Races = new();
        public readonly PorGame Game;
        public readonly PartyToolsScreen Screen;
        public readonly PartyToolsContext Context;
        private readonly ActionInput _input = new(InputBindings.Defaults());

        public Rig(string? save = null)
        {
            var module = TestImportCache.Import("cok-module", Environment.GetEnvironmentVariable("GOLDBOX_COK_DIR")!,
                importer: (g, o) => GoldBox.Data.Module.Cok.CokImporter.Import(g, o)).Dir;
            var content = GameModule.OpenContent(module);
            PorGame? game = null;
            Player = new ClientPlayer(Runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            Player.Saves = new SaveBook(new ClientSettings(), Temp.FullName);
            Player.SaveFolder = Temp.FullName;
            Races.Register(Player.Qol);
            game = Game = PorGame.LoadCokSave(content, PorViewArt.Load(content), save ?? Path.Combine(module, "saves", "a.json"),
                new PorPlayer(Player, Player, Player, Player, QuickFight: true, Qol: Player.Qol), 1);
            Player.ReleaseRosterNames();
            var s = new ClientSettings
            {
                ToolLevelUp = true, ToolFixStats = true, ToolEncampFix = true, ToolFixDrain = true, ToolClassConversion = true,
                ToolInventoryCopy = true, ToolRaceHack = true,
            };
            Context = PartyToolsContext.For(Player, s, Races);
            Screen = new PartyToolsScreen(new TextFont(new byte[177 * 8]), new Host(), Context);
        }

        public List<EclCharacter> Members => Game.Memory.Party!.Members;

        public void Press(GameAction a)
        {
            _input.Update(default, default, default, TimeSpan.Zero, _ => null);
            _input.Inject(a);
            Screen.Update(_input);
        }

        /// <summary>Chooses the row that starts with <paramref name="label"/>.</summary>
        public void Choose(string label)
        {
            label = label.Length > 13 && Members.Any(m => m.Name.Equals(label, StringComparison.OrdinalIgnoreCase)) ? label[..13] : label;
            for (int k = 0; k < 40 && !Screen.SelectedLabel.StartsWith(label, StringComparison.Ordinal); k++)
                Press(GameAction.MenuDown);
            Assert.StartsWith(label, Screen.SelectedLabel);
            Press(GameAction.Confirm);
        }

        public void Dispose()
        {
            Runner.Dispose();
            Temp.Delete(true);
        }
    }

    [CokHostWiringTests.CokDataFact]
    public void The_page_lists_coks_tools_and_none_of_curses_or_pors_tables_are_wired()
    {
        using var rig = new Rig();
        var x = rig.Context;
        Assert.True(x is { Cok: true, Cotab: false, Sotsb: false, Pod: false });
        Assert.NotNull(x.CokHall);
        Assert.NotNull(x.CokRecalcs);
        Assert.True(x is { Training: null, CotabHall: null, Spells: null, CotabExperienceRows: null });
        Assert.Equal(["LEVEL UP", "FIX STATS (THE PARTY)", "ENCAMP-FIX (THE PARTY)", "RACE HACK (THE PARTY)",
            "INVENTORY COPY", "BACK"], rig.Screen.RowLabels); // no FIX DRAIN and no CLASS CONVERSION
        var before = rig.Members.Select(m => m.Record.ToArray()).ToList();
        int diagnostics = rig.Game.Vm.Diagnostics.Count;
        rig.Choose("FIX STATS");
        rig.Choose("ENCAMP-FIX");
        Assert.Equal("0 HP HEALED.", rig.Screen.Note);
        for (int i = 0; i < before.Count; i++)
            Assert.Equal(before[i], rig.Members[i].Record);
        Assert.Equal(diagnostics, rig.Game.Vm.Diagnostics.Count);
    }

    [CokHostWiringTests.CokDataFact]
    public void Encamp_fix_draws_the_party_list_again_and_keeps_a_pick_lit()
    {
        using var rig = new Rig();
        var c = rig.Members[0];
        c.Hp = 1;
        rig.Player.ReleaseRosterNamesLit(rig.Members[1]);
        Assert.Equal(1, rig.Player.RosterAsDrawn(c).Hp);
        rig.Choose("ENCAMP-FIX");
        Assert.Equal(c.HpMax, c.Hp);
        Assert.Equal(c.HpMax, rig.Player.RosterAsDrawn(c).Hp);
        Assert.True(rig.Player.RosterLitOverride(out var lit));
        Assert.Same(rig.Members[1], lit);
    }

    [CokHostWiringTests.CokDataFact]
    public void The_hall_leaves_the_frames_list_as_the_members_are_now()
    {
        using var rig = new Rig();
        var c = rig.Members[0];
        int hp = c.Hp;
        rig.Player.CokHall = () => c.Hp = hp + 5; // trained
        rig.Player.Program(0);
        Assert.Equal(hp + 5, rig.Player.RosterAsDrawn(c).Hp);
    }

    [CokHostWiringTests.CokDataFact]
    public void The_shop_keeps_the_scripts_picture_without_a_view()
    {
        VisitShop(0);
        VisitShop(1);
    }

    /// <summary>With $4C38 set (the outpost, script 17) our view is not drawn over the picture (the program blanks the box; the script draws its picture again next); also after a shop
    /// with a view.</summary>
    [CokHostWiringTests.CokDataTheory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void The_scripts_picture_stays_with_4C38_set(ushort guard, bool stays)
    {
        using var rig = new Rig();
        var memory = rig.Game.Memory;
        memory.Write(memory.Profile.Cells.ViewFlag, 1);
        memory.Write(GoldBox.Core.Explore.SotsbPictures.GuardCell, guard);
        memory.InterfaceState = 4;
        rig.Player.ShowPicture(58, null);
        rig.Game.Loop.Redrawn += rig.Player.ViewDrawn;
        rig.Player.DrawInterface();
        Assert.Equal(stays, rig.Player.ViewPicture is not null);
        rig.Player.ShowPicture(58, null);
        rig.Runner.Start(() => rig.Player.Shop(rig.Game.Encounter.State));
        var menu = Assert.IsType<ChoiceRequest>(Wait(rig.Runner));
        rig.Runner.Answer(menu.Items.Count - 1); // EXIT
        Wait(rig.Runner);
        Assert.Null(rig.Runner.Fault);
        Assert.Equal(stays, rig.Player.ViewPicture is not null);
    }

    private static void VisitShop(int view)
    {
        using var rig = new Rig();
        var memory = rig.Game.Memory;
        memory.Write(memory.Profile.Cells.ViewFlag, (ushort)view);
        rig.Player.ShowPicture(58, null);
        Assert.NotNull(rig.Player.ViewPicture);
        var c = rig.Members[0];
        c.Hp = 5;
        rig.Player.ReleaseRosterNames();
        rig.Runner.Start(() => rig.Player.Shop(rig.Game.Encounter.State));
        var menu = Assert.IsType<ChoiceRequest>(Wait(rig.Runner));
        Assert.Equal(view == 0, GoldBox.Core.Game.EncounterHost.VenueKeepsPicture(memory));
        Assert.NotNull(rig.Player.ViewPicture); // armed during the menu
        c.Hp = 6;
        rig.Runner.Answer(menu.Items.Count - 1); // EXIT
        Wait(rig.Runner);
        Assert.Null(rig.Runner.Fault);
        Assert.Equal(view == 0, rig.Player.ViewPicture is not null);
        if (view == 0)
            Assert.Equal(6, rig.Player.RosterAsDrawn(c).Hp);
    }

    /// <summary>tpov_0096:0005: CURSOR block 1 over the overland map, its colour 13 (none in the shipped picture) left showing the map.</summary>
    [CokHostWiringTests.CokDataFact]
    public void The_overland_marker_is_the_cursor_picture_over_the_map()
    {
        using var rig = new Rig();
        var pictures = new ViewPictures(rig.Game.Content);
        var map = new IndexedFrame(320, 200);
        Assert.True(pictures.DrawBig(map, 8, 8, CokOverland.MapPicture, 1));
        var marked = new IndexedFrame(320, 200);
        pictures.DrawBig(marked, 8, 8, CokOverland.MapPicture, 1);
        Assert.True(pictures.DrawOverlandMarker(marked, 16, 32));
        var px = rig.Game.Content.Picture("CURSOR", 1)![0].Items[0];
        int changed = 0;
        for (int y = 0; y < 200; y++)
            for (int x = 0; x < 320; x++)
            {
                bool inside = x is >= 16 and < 24 && y is >= 32 and < 40;
                byte p = inside ? px[(y - 32) * 8 + x - 16] : CokOverland.MarkerTransparent;
                Assert.Equal(p == CokOverland.MarkerTransparent ? map[x, y] : p, marked[x, y]);
                if (marked[x, y] != map[x, y])
                    changed++;
            }
        Assert.InRange(changed, 1, 64);
    }

    /// <summary>A click on the overland map steps toward it from the marker, along the longer axis; outside the map or on the party, nothing.</summary>
    [CokHostWiringTests.CokDataFact]
    public void A_click_on_the_overland_map_travels_toward_it()
    {
        using var rig = new Rig();
        var m = rig.Game.Memory;
        m.StoreRaw(CokOverland.CellX, 5);
        m.StoreRaw(CokOverland.CellY, 5);
        m.BigPictureShown = new BigPictureDraw(CokOverland.MapPicture, 1);
        Assert.Equal(GameAction.TurnRight, OverlandUi.Click(rig.Game, 200, 60));
        Assert.Equal(GameAction.TurnLeft, OverlandUi.Click(rig.Game, 10, 60));
        Assert.Equal(GameAction.Forward, OverlandUi.Click(rig.Game, 52, 10));
        Assert.Equal(GameAction.TurnAround, OverlandUi.Click(rig.Game, 52, 120));
        Assert.Null(OverlandUi.Click(rig.Game, 52, 52)); // the party's own cell
        Assert.Null(OverlandUi.Click(rig.Game, 52, 130)); // under the map
    }

    /// <summary>A question that fills row 24 goes to the text window, so YES NO stay on the screen; a short one stays the prompt.</summary>
    [Fact]
    public void A_question_as_wide_as_the_menu_row_goes_into_the_text_window()
    {
        ChoiceRequest? asked = null;
        var text = new TextWindow();
        var d = new Dialog(r => { asked = (ChoiceRequest)r; return 0; }, text);
        Assert.True(d.YesNo(new string('A', 38) + "?"));
        Assert.Null(asked!.MenuPrompt);
        Assert.False(text.IsEmpty);
        text.Clear();
        Assert.True(d.YesNo(new string('A', 37) + "?"));
        Assert.Equal(38, asked!.MenuPrompt!.Length);
        Assert.True(text.IsEmpty);
    }

    private static PlayerRequest? Wait(ScriptRunner r)
    {
        for (int i = 0; i < 1000 && r.Busy && r.Pending is null; i++)
            Thread.Sleep(5);
        return r.Pending;
    }

    [CokHostWiringTests.CokDataFact]
    public void Level_up_asks_a_different_spell_for_each_mage_level()
    {
        using var rig = new Rig();
        var c = rig.Members.First(m => m.Record[0xFE] > 0);
        int level = c.Record[0xFE];
        int xp = rig.Context.CokHall!.Need(CokTraining.ExperienceRow(c.Record, 5)!.Value, level + 2);
        BitConverter.GetBytes(xp).CopyTo(c.Record, 0x116);
        var known = Enumerable.Range(1, 0x6B).Where(id => c.Record[0x62 + id] != 0).ToList();
        rig.Choose("LEVEL UP");
        rig.Choose(c.Name.ToUpperInvariant());
        Assert.Equal(level + 2, c.Record[0xFE]);
        var first = rig.Screen.RowLabels;
        Assert.DoesNotContain(first, r => r.EndsWith(" SPELL", StringComparison.Ordinal)); // each has CoK's name
        rig.Press(GameAction.Cancel);                       // no way out of the list
        Assert.Equal(first, rig.Screen.RowLabels);
        rig.Press(GameAction.MenuDown);
        string picked = rig.Screen.SelectedLabel;
        rig.Press(GameAction.Confirm);
        Assert.Contains(first[0], rig.Screen.RowLabels);    // still to be had
        Assert.DoesNotContain(picked, rig.Screen.RowLabels);
        rig.Press(GameAction.Confirm);
        int[] ids = [int.Parse(picked[..3]), int.Parse(first[0][..3])];
        var now = Enumerable.Range(1, 0x6B).Where(id => c.Record[0x62 + id] != 0).Except(known).ToList();
        Assert.All(ids, id => Assert.Contains(id, now));
        Assert.Equal("LEVEL UP", rig.Screen.SelectedLabel); // back on the first page
    }

    [CokHostWiringTests.CokDataFact]
    public void The_race_hack_lasts_through_a_save_and_a_load()
    {
        using var rig = new Rig();
        byte[] races = [.. rig.Members.Select(m => m.Record[0x5A])];
        Assert.Contains(races, r => r < 6);
        var records = rig.Members.Select(m => m.Record.ToArray()).ToList();
        rig.Choose("RACE HACK");
        Assert.All(rig.Members, m => Assert.Equal(6, m.Record[0x5A]));
        Assert.Null(rig.Player.SaveKrynn('B', rig.Game, "camp"));
        string file = Path.Combine(rig.Temp.FullName, "b.json");
        Assert.Contains("raceHack", File.ReadAllText(file));

        using var again = new Rig(file);
        Assert.All(again.Members, m => Assert.Equal(6, m.Record[0x5A]));
        Assert.Contains("RESTORE RACES", again.Screen.RowLabels);
        again.Choose("RESTORE RACES");
        Assert.Equal(races, again.Members.Select(m => m.Record[0x5A]));
        rig.Choose("RESTORE RACES"); // the recalculations leave nothing of the hack behind (multi-class members too)
        for (int i = 0; i < records.Count; i++)
            Assert.Equal(records[i], rig.Members[i].Record);
        Assert.DoesNotContain("RESTORE RACES", again.Screen.RowLabels);
    }

    [CokHostWiringTests.CokDataFact]
    public void Inventory_copy_and_the_watch_run_coks_recalculation()
    {
        using var rig = new Rig();
        var from = rig.Members.First(m => m.Items.Count > 0);
        var to = rig.Members.First(m => m != from);
        int had = to.Items.Count, n = Math.Min(16 - had, from.Items.Count);
        rig.Choose("INVENTORY COPY");
        rig.Choose(from.Name.ToUpperInvariant());
        rig.Choose(to.Name.ToUpperInvariant());
        Assert.Equal(had + n, to.Items.Count);
        Assert.Equal(to.Items.Count, to.Record[0x142]); // tpov_00e6:0d20 counted them

        var arrows = new byte[0x3F];
        (arrows[0x2E], arrows[0x37], arrows[0x39], arrows[0x35]) = (0x1E, 1, 4, 6);
        var watch = new PartyWatch();
        var s = new ClientSettings { AutoIdentify = true, AutoAmmoAmount = 20 };
        var recalc = rig.Game.Kit!.Recalculate;
        watch.Tick(rig.Game.Memory.Party, false, s, recalc);
        from.Items.Add(arrows);
        recalc!(from);
        int weight = from.Word(0x17D);
        watch.Tick(rig.Game.Memory.Party, false, s, recalc);
        Assert.Equal((20, 0), (arrows[0x39], arrows[0x35]));
        Assert.Equal(weight + 16, from.Word(0x17D));
    }
}
