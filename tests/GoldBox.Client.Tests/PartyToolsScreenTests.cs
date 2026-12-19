using GoldBox.Characters;
using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// The lanes E and H options (docs/party-tools.md): the OPTIONS rows, the PARTY TOOLS screen worked by keys / pad and
/// the mouse, the party watch (auto-identify, auto-ammo, Quick off), the item details page and the character editor in
/// the character manager.
/// </summary>
public class PartyToolsScreenTests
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

    private static void Click(IScreen s, ActionInput input, int row, int col = 5)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        if (s.MapClick(new ScreenClick(col * 8 + 4, row * 8 + 4, false)) is { } a)
            input.Inject(a);
        s.Update(input);
    }

    private static byte[] Item(byte type, byte count = 0, byte hidden = 0)
    {
        var it = new byte[63];
        it[0x2E] = type;
        it[0x39] = count;
        it[0x35] = hidden;
        return it;
    }

    [Fact]
    public void The_cheats_are_off_and_sort_items_on_by_default_and_their_help_fits()
    {
        var s = new ClientSettings();
        var sort = SettingToggle.SortItems(s, () => { });
        Assert.Equal("SORT ITEMS: ON", sort.Row); // a preference, on by default (s207); ITEM DETAILS is standard (no row)
        var all = new[] { sort, SettingToggle.AutoIdentify(s, () => { }),
            SettingToggle.AutoAmmo(s, () => { }), SettingToggle.QuickOff(s, () => { }) }.Concat(SettingToggle.PartyTools(s, () => { })).ToList();
        Assert.All(all.Skip(1), t => Assert.Equal(0, t.Index));
        Assert.All(all, t => Assert.All(t.Help, h => Assert.True(h.Length <= 37, h)));
        Assert.All(all, t => Assert.True(t.Row.Length <= 35, t.Row));
        Assert.False(s.AnyPartyTool);
        all[2].Step(true);
        Assert.Equal(20, s.AutoAmmoAmount);
        all[^1].Step(true);
        Assert.True(s.ToolInventoryCopy && s.AnyPartyTool);
        var round = ClientSettings.FromJson(s.ToJson());
        Assert.True(round.ToolInventoryCopy);
        Assert.Equal(20, round.AutoAmmoAmount);
    }

    [Fact]
    public void Keys_pad_and_mouse_work_the_party_tools()
    {
        var a = new EclCharacter { Name = "ALDO" };
        var b = new EclCharacter { Name = "BRIN" };
        a.Items.AddRange([Item(1), Item(2)]);
        b[0x2E] = 2; // elf
        var party = new EclParty();
        party.Members.AddRange([a, b]);
        var s = new ClientSettings { ToolRaceHack = true, ToolInventoryCopy = true };
        var races = new RaceHackStore();
        var host = new Host();
        var screen = new PartyToolsScreen(new TextFont(new byte[177 * 8]), host,
            new PartyToolsContext { Party = () => party, Settings = s, Races = races });
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);
        screen.Draw(f, input);
        Assert.Equal(["RACE HACK (THE PARTY)", "INVENTORY COPY", "BACK"], screen.RowLabels);

        // Keyboard / pad: race hack on the first row.
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(7, b[0x2E]);
        Assert.Contains("RESTORE RACES", screen.RowLabels);
        var saved = races.Write();
        var loaded = new RaceHackStore();
        loaded.Read(saved);
        Assert.Equal([("BRIN", (byte)2)], loaded.Members);

        // Mouse: INVENTORY COPY (row 5), ALDO (row 3), then BRIN (row 3 of the next page).
        Click(screen, input, 5);
        Click(screen, input, 3);
        Click(screen, input, 3);
        Assert.Equal(2, b.Items.Count);
        Assert.Contains("2 ITEMS COPIED", screen.Note);

        // Restore races by keys: down to RESTORE RACES (row 2).
        Press(screen, input, GameAction.MenuDown);
        Assert.Equal("RESTORE RACES", screen.SelectedLabel);
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(2, b[0x2E]);
        Assert.False(races.Any);
        Press(screen, input, GameAction.Cancel);
        Assert.Equal(1, host.Pops);
        screen.Draw(f, input);
    }

    [Fact]
    public void The_watch_identifies_a_changed_pack_tops_up_ammo_and_turns_quick_off_after_a_fight()
    {
        var c = new EclCharacter { Name = "ALDO" };
        c.Items.Add(Item(0x49, 3, hidden: 4));
        c[0x10F] = 1;
        var party = new EclParty();
        party.Members.Add(c);
        var watch = new PartyWatch();
        var off = new ClientSettings();
        watch.Tick(party, true, off);
        watch.Tick(party, false, off);
        Assert.Equal(1, c[0x10F]);                                  // all off: nothing
        Assert.Equal(3, c.Items[0][0x39]);

        var on = new ClientSettings { AutoIdentify = true, AutoAmmoAmount = 50, QuickOffAfterFight = true };
        watch.Tick(party, true, on);                                // in a fight: no top-up
        Assert.Equal(3, c.Items[0][0x39]);
        Assert.Equal(4, c.Items[0][0x35]);                          // first sight: the count is only noted
        c.Items.Add(Item(5, hidden: 6));
        watch.Tick(party, false, on);                               // the fight ended, the pack changed
        Assert.Equal(1, watch.QuickCleared);
        Assert.Equal(0, c[0x10F]);
        Assert.Equal(2, watch.Identified);
        Assert.Equal(50, c.Items[0][0x39]);
        Assert.Equal(50 * (c.Items[0][0x37] | c.Items[0][0x38] << 8), c.Word(0x102));
    }

    [Fact]
    public void The_details_page_shows_the_records_numbers()
    {
        var it = Item(9, 11, hidden: 2);
        it[0x32] = 0xFE; // −2
        it[0x3D] = 22;
        var table = new byte[16 * 128];
        table[16 * 9 + 2] = 1;
        table[16 * 9 + 3] = 3;
        var lines = PartyQol.DetailLines(it, new BaseItemTable(table));
        Assert.Contains(lines, l => l.StartsWith("TYPE 9", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("PLUS -2", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("NOT IDENTIFIED (HIDE MASK 2)", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("COUNT 11", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("USE: UNLIMITED", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.StartsWith("DAMAGE L 1D3+0", StringComparison.Ordinal));
        var page = PartyQol.DetailsPage(new EclCharacter(), it, "11 DARTS", new BaseItemTable(table));
        Assert.All(page.Rows, r => Assert.True(r.Length <= 37));
    }

    private static CharacterDocument Hero()
    {
        var r = PorCharacterCodec.Template();
        r[0] = 4;
        "ALDO"u8.CopyTo(r.AsSpan(1));
        r[0x2F] = 2;
        r[0x98] = 3;
        r[0x2E] = 7;
        r[0x10] = 16;
        r[0x32] = r[0x11B] = 20;
        return new PorCharacterCodec().Decode(new NativeCharacter(r, [Item(9, 5)], []));
    }

    [Fact]
    public void Keys_pad_and_mouse_edit_a_library_character()
    {
        var dir = GoldBox.Core.Tests.Support.TestTemp.Create("test-", "D");
        var lib = new CharacterLibrary(Path.Combine(dir, "lib"));
        var c = lib.Put(Hero(), "import");
        var host = new Host();
        var screen = new CharactersScreen(new TextFont(new byte[177 * 8]), host, lib, Path.Combine(dir, "roster"), Path.Combine(dir, "saves"), null);
        var input = new ActionInput(InputBindings.Defaults());
        var f = new IndexedFrame(320, 200);
        Press(screen, input, GameAction.Confirm);                  // open ALDO
        while (screen.SelectedLabel != "EDIT")
            Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.Confirm);
        Assert.StartsWith("STR", screen.SelectedLabel);
        Press(screen, input, GameAction.MenuRight);                // keys / pad: STR 16 → 17
        Press(screen, input, GameAction.MenuRight);
        Press(screen, input, GameAction.MenuLeft);
        Assert.Equal("STR     17", screen.SelectedLabel);
        screen.Draw(f, input);
        Click(screen, input, 3, col: 36);                          // mouse: the + mark of row 3 (STR) → 18
        Assert.Equal("STR     18", screen.SelectedLabel);
        Click(screen, input, 3, col: 33);                          // − → 17
        Assert.Equal("STR     17", screen.SelectedLabel);
        while (!screen.SelectedLabel.StartsWith("ITEMS", StringComparison.Ordinal))
            Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.Confirm);                  // the items list
        Press(screen, input, GameAction.Confirm);                  // the darts
        Assert.StartsWith("PLUS", screen.SelectedLabel);
        Press(screen, input, GameAction.MenuRight);
        Press(screen, input, GameAction.Cancel);                   // back to the list
        Press(screen, input, GameAction.Cancel);                   // back to the editor
        while (!screen.SelectedLabel.StartsWith("SAVE", StringComparison.Ordinal))
            Press(screen, input, GameAction.MenuDown);
        Assert.Equal("SAVE (6 CHANGES)", screen.SelectedLabel);
        Press(screen, input, GameAction.Confirm);
        var stored = lib.Get(c.Id)!;
        Assert.True(stored.Edited);
        Assert.Equal(17, stored.Abilities.Str);
        Assert.Equal(1, stored.Items[0].Plus);
        Assert.Equal("edit", stored.History[^1].Event);
        screen.Draw(f, input);
    }
}
