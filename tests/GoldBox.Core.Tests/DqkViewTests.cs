using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Qol;
using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;
using GoldBox.Data.Dqk;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>Dark Queen's view, font, fight figures, the jump to an area and the automap on maps of any size (docs/re/dqk-art.md, docs/automap.md).</summary>
[Collection("PodHostScreens")]
public sealed class DqkViewTests
{
    private static PodGame Jumped(int script, int x, int y)
    {
        var dir = TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => DqkImporter.Import(g, o)).Dir;
        var g = new PodGame(GameModule.OpenContent(dir), new PodGameTests.QueuePlayer(), 1);
        PodHostScreens.Attach(g.Hooks, null);
        g.LoadOriginal(DqkData.Open().Read("SAVGAMA.QSV")!, _ => null, 'A');
        g.JumpTo(script, x, y, 0);
        g.Begin();
        return g;
    }

    [DqkFact]
    public void The_jump_loads_the_areas_map_and_the_automap_keeps_its_size()
    {
        var g = Jumped(14, 10, 30);
        var map = g.Walk.Map!;
        Assert.Equal((20, 39), (map.Width, map.Height));
        Assert.Equal(14, g.Vm.CurrentScript);
        var state = new AutomapState();
        state.Record(map, 12, 17, 2, true);
        state.SetNote(map, 19, 38, "A", "CORNER");
        var read = new AutomapState();
        read.Load(state.ToJson());
        var r = read.Map(map.Id)!;
        Assert.Equal((20, 39), (r.Width, r.Height));
        Assert.True(r.Visited(12, 17));
        Assert.Equal("CORNER", r.Note(19, 38)?.Text);
        Assert.Null(r.Note(20, 38));
        Assert.Equal(state.Map(map.Id)!.SeenCount, r.SeenCount);
    }

    [DqkFact]
    public void The_jump_on_the_overland_takes_the_lower_picture_from_row_15_on()
    {
        Assert.Equal(240, Jumped(5, 12, 8).Memory.PodGlobals[0x3D]);
        Assert.Equal(241, Jumped(5, 12, 20).Memory.PodGlobals[0x3D]);
    }

    [DqkFact]
    public void The_backdrop_follows_the_hour()
    {
        var map = Jumped(14, 10, 30).Walk.Map!;
        int day = DqkViewScreen.Backdrop(map, 12, 17, 0x80, 12), night = DqkViewScreen.Backdrop(map, 12, 17, 0x80, 22);
        Assert.Equal(day is >= 0x20 and not 0xFF ? day + 1 : day, night);
        int sky = DqkViewScreen.Backdrop(map, -1, -1, 0, 12);
        Assert.Equal(sky >= 0x20 ? sky + 1 : sky, DqkViewScreen.Backdrop(map, -1, -1, 0, 5));
        Assert.Equal(sky, DqkViewScreen.Backdrop(map, -1, -1, 0, 6));
    }

    [Fact]
    public void The_font_keeps_eight_of_the_twelve_rows()
    {
        var file = new byte[DqkFont.Size];
        for (int i = 0; i < file.Length; i++)
            file[i] = (byte)(i % DqkFont.GlyphRows + 16 * (i / DqkFont.GlyphRows % 16));
        var font = DqkFont.Shell(file)!;
        Assert.Equal([0, 1, 3, 4, 6, 8, 9, 10], font[(32 * 8)..(33 * 8)]); // the space, glyph 0 of the file
        Assert.Equal(0, font[0] >> 4); // '@', glyph 32
        Assert.Null(DqkFont.Shell(new byte[10]));
    }

    [DqkFact]
    public void The_figure_page_moves_by_one_and_by_a_row_and_exit_gives_the_old_one_back()
    {
        var c = Jumped(14, 10, 30).Memory.Party!.Members[0];
        c[CreatureField.IconBody] = 47;
        var ui = new Picks("NNPDK"); // 48, round to 0, back to 48, a row on
        ShellFigure.Run(ui, c, PodHostScreens.DqkFigures);
        Assert.Equal([47, 48, 0, 48, 6], ui.Marked);
        Assert.Equal(6, c[CreatureField.IconBody]);
        ShellFigure.Run(new Picks("NE"), c, PodHostScreens.DqkFigures);
        Assert.Equal(6, c[CreatureField.IconBody]);
    }

    /// <summary>A 20 x 20 map with one wall of type 7 on one face of square (10, 10).</summary>
    private static AreaMap OneWall(int facing)
    {
        const int size = 20, squares = size * size, at = 10 * size + 10;
        var planes = new byte[4 * squares];
        planes[facing is Facing.North or Facing.East ? at : squares + at] = (byte)(facing is Facing.North or Facing.South ? 0x70 : 7);
        return new AreaMap(planes, size, size);
    }

    [Theory]
    [InlineData(Facing.North)]
    [InlineData(Facing.East)]
    [InlineData(Facing.South)]
    [InlineData(Facing.West)]
    public void The_views_pieces_follow_the_wall_as_the_party_turns_and_steps_back(int wall)
    {
        int[] column = [10, 11, 12, 13, 14, 15, 16, 17, 18, 19], row = [20, 21, 22, 23, 24, 25, 26, 27, 28, 29];
        var map = OneWall(wall);
        int dx = Facing.DeltaX(wall), dy = Facing.DeltaY(wall);
        // Seen from its own square the wall is drawn once from each side of the row, one step back likewise, two steps back as far fronts.
        (int, int, int, int)[] Seen(int back, int facing) =>
            [.. View3D.Pieces(map, 10 - back * dx, 10 - back * dy, facing, column, row).Select(p => (p.Column, p.Row, p.Wall, p.Piece))];
        Assert.Equal([(16, 26, 7, 6), (16, 26, 7, 6)], Seen(0, wall));
        Assert.Equal([(13, 23, 7, 3), (13, 23, 7, 3)], Seen(1, wall));
        Assert.All(Seen(2, wall), p => Assert.Equal(7, p.Item3));
        Assert.Contains((10, 20, 7, 0), Seen(2, wall));
        Assert.Empty(Seen(3, wall));
        Assert.Equal([(17, 27, 7, 7)], Seen(0, Facing.Right(wall)));
        Assert.Equal([(18, 28, 7, 8)], Seen(0, Facing.Left(wall)));
        Assert.Empty(Seen(0, Facing.Back(wall)));
    }

    [DqkFact]
    public void The_view_tables_hold_the_programs_piece_places()
    {
        var module = (GameModule)GameModule.OpenContent(TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => DqkImporter.Import(g, o)).Dir);
        var d = ModuleJson.Read<ViewTablesDocument>(module.Modules.File(ViewTablesDocument.RelativePath)!)!;
        var ds = DqkProgram.Open(DqkData.Open())!.Ds.ToArray();
        for (int k = 0; k < ViewLayout.Pieces; k++)
        {
            Assert.Equal(BitConverter.ToInt16(ds, 0x9134 + 2 * k), d.Column[k]);
            Assert.Equal(BitConverter.ToInt16(ds, 0x9148 + 2 * k), d.Row[k]);
        }
        Assert.Empty(d.Start); // whole pictures, no symbol blocks
        Assert.NotNull(DqkViewScreen.Open(module));
    }

    [DqkFact]
    public void The_sheets_class_line_names_deity_robe_and_order()
    {
        var g = Jumped(14, 10, 30);
        var names = g.Content.ModuleTexts()!;
        var party = g.Memory.Party!.Members;
        string Line(EclCharacter c) => PodHostScreens.Sheet(g, null, c)!.Class;
        var cleric = party.First(c => c[CreatureField.Levels] != 0);
        cleric[CreatureField.Deity] = 2;
        Assert.StartsWith(names[CokTextCatalog.DeityKey + 2] + " ", Line(cleric));
        cleric[CreatureField.Deity] = 0;
        Assert.DoesNotContain(names[CokTextCatalog.DeityKey + 2], Line(cleric));
        var mage = party.First(c => c[CreatureField.Levels + 5] != 0);
        mage[CreatureField.Robe] = 1;
        Assert.Contains(names[CokTextCatalog.RobeKey + 1] + " Mage", Line(mage));
        var knight = party.First(c => c[CreatureField.Levels + 1] != 0);
        knight[CreatureField.KnightOrder] = 3;
        Assert.EndsWith(names[CokTextCatalog.OrderKey + 3], Line(knight));
    }

    [Fact]
    public void The_automap_draws_only_the_window_of_a_long_map()
    {
        const int cell = 8, span = 4;
        var map = new AreaMap(new byte[4 * 20 * 39], 20, 39);
        IndexedFrame Drawn((int, int) from, (int, int, int)? party)
        {
            var f = new IndexedFrame(64, 64);
            AutomapRender.DrawMap(f, 8, 8, cell, map, null, true, party, null, AutomapOverlay.None, from, span);
            return f;
        }
        // A window in the middle is full, and nothing is drawn outside it.
        var middle = Drawn((3, 20), null);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
                if (x < 8 || y < 8 || x >= 8 + cell * span || y >= 8 + cell * span)
                    Assert.Equal(0, middle[x, y]);
        Assert.Equal(AutomapRender.DarkGrey, middle[8 + cell * span - 1, 8 + cell * span - 1]);
        // At the map's corner the squares past its edge stay black.
        var corner = Drawn((18, 37), null);
        Assert.Equal(AutomapRender.DarkGrey, corner[8 + 2 * cell - 1, 8 + 2 * cell - 1]);
        Assert.Equal(0, corner[8 + 2 * cell, 8]);
        Assert.Equal(0, corner[8, 8 + 2 * cell]);
        // The party's arrow is in the window's own square, and not drawn while the party is outside.
        var here = Drawn((3, 20), (4, 22, Facing.North));
        var changed = Enumerable.Range(0, 64 * 64).Where(i => here.Pixels[i] != middle.Pixels[i]).ToList();
        Assert.NotEmpty(changed);
        Assert.All(changed, i => Assert.Equal((1, 2), ((i % 64 - 8) / cell, (i / 64 - 8) / cell)));
        Assert.Equal(middle.Pixels, Drawn((3, 20), (4, 30, Facing.North)).Pixels);
    }

    /// <summary>The free squares before a fight (0x60F08) are counted on the map's own size, not on 16 x 16.</summary>
    [DqkFact]
    public void The_free_squares_ahead_do_not_wrap_at_sixteen()
    {
        var g = Jumped(14, 10, 30);
        var map = g.Walk.Map!;
        g.Memory.PodGlobals[FightPlacement.PodDungeonByte] = 1;
        int Free(int x, int y, int f, Func<int, int> wrap)
        {
            int n = 0;
            var (dx, dy) = f switch { 0 => (0, -1), 2 => (1, 0), 4 => (0, 1), _ => (-1, 0) };
            while (n < 2 && PodExplore.Wall(map, g.Vm.CurrentScript, wrap(x + n * dx), wrap(y + n * dy), f) == 0)
                n++;
            return n;
        }
        int differ = 0;
        for (int y = 2; y < map.Height - 2; y++)
            for (int x = 2; x < map.Width - 2; x++)
                foreach (int f in (int[])[0, 2, 4, 6])
                {
                    (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing) = ((byte)x, (byte)y, (byte)f);
                    int own = Free(x, y, f, v => v);
                    Assert.True(own == PodHostScreens.FreeAhead(g), $"{x},{y},{f}");
                    if (own != Free(x, y, f, v => v >= 16 ? 0 : v))
                        differ++;
                }
        Assert.True(differ > 0, "no square where the old wrap gave another answer");
    }

    /// <summary>A script's damage (0x41810) leaves one it takes 1 to 9 below 0 unconscious, not dying.</summary>
    [DqkTheory]
    [InlineData(0, CreatureStatus.Unconscious)]
    [InlineData(1, CreatureStatus.Unconscious)]
    [InlineData(9, CreatureStatus.Unconscious)]
    [InlineData(10, CreatureStatus.Dead)]
    public void A_scripts_damage_leaves_nobody_dying(int below, CreatureStatus status)
    {
        var g = Jumped(14, 10, 30);
        var c = g.Memory.Party!.Members[0];
        IEclHost host = new PodGameHost(g);
        host.PodApplyDamage(c, c[CreatureField.Hp] + below);
        Assert.Equal((byte)status, c[CreatureField.Status]);
    }

    private sealed class Picks(string keys) : IShellUi
    {
        private int _at;
        public List<int> Marked { get; } = [];
        int? IShellUi.IconMenu(ShellIconPage page)
        {
            Marked.Add(page.Character[CreatureField.IconBody]);
            return _at < keys.Length ? page.Hotkeys.IndexOf(keys[_at++]) : null;
        }
        void IShellUi.Print(string text, bool clearFirst) { }
        void IShellUi.WaitKey() { }
        void IShellUi.Pause(int milliseconds) { }
        int? IShellUi.MenuLine(string? prompt, IReadOnlyList<string> words) => null;
        int? IShellUi.VerticalMenu(string? prompt, IReadOnlyList<string> items) => null;
        ShellListAnswer? IShellUi.ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => null;
        int? IShellUi.ChooseMember(string prompt) => null;
        long? IShellUi.Amount(string prompt, long max) => null;
        bool IShellUi.YesNo(string prompt) => false;
        string IShellUi.InputText(string prompt, int maxLength) => "";
        void IShellUi.TextPage(IReadOnlyList<string> lines) { }
    }
}
