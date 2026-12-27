using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// Lane W3 (s176): the start menu's remaining commands on <see cref="PodStartMenuHost"/> (docs/re/pod-explore.md section
/// 6a): H, Human Change Classes PoD tpov_0102:0e0c (lane H3's PodClassChange); Modify PoD tpov_0075:2668; the icon editor
/// PoD tpov_0075:3d36 in Create and Alter.
/// </summary>
[Collection("PodHostScreens")] // PodHostScreens.AttachItems sets the static program hooks (CastProgram / SpellNames)
public class PodStartMenuWiringTests
{
    private static (PodGame G, PodStartFlowTests.FlowPlayer P, PodStartMenuHost H) Host()
    {
        var p = new PodStartFlowTests.FlowPlayer();
        var g = new PodGame(GameModule.OpenContent(PodGameTests.Module()), p, 1);
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        g.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
        var files = new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podw3-none"), null));
        return (g, p, new PodStartMenuHost(g, files, PodProgram.Open(PodData.Dir!)));
    }

    /// <summary>The start menu's new game: the program's reset puts 3 (VETERAN) in global 0x26; the module's
    /// <c>difficulty.default</c> then stands there (s207), fixed or not. The shipped module keeps 3.</summary>
    [PodFact]
    public void A_new_game_takes_the_modules_default_level()
    {
        var (g, _, h) = Host();
        g.Memory.PodGlobals[PodDifficulty.DifficultyGlobal] = 5;
        h.NewGame();
        Assert.Equal(3, g.Memory.PodGlobals[PodDifficulty.DifficultyGlobal]);

        var podId = ModuleManifest.Load(PodGameTests.Module()).Id;
        foreach (var (allowed, word, cell) in new[] { (true, "squire", 2), (false, "champion", 5) })
        {
            var root = Path.Combine(new TempFolder().Path, "pod-level");
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, ModuleManifest.FileName),
                $"{{ \"formatVersion\": \"0.2\", \"id\": \"pod-level\", \"dependsOn\": [{{ \"id\": \"{podId}\" }}], " +
                $"\"features\": {{ \"difficulty\": {{ \"allowed\": {(allowed ? "true" : "false")}, \"default\": \"{word}\" }} }} }}");
            var p = new PodStartFlowTests.FlowPlayer();
            var content = GameModule.OpenContent(root, [Path.GetDirectoryName(PodGameTests.Module())!]);
            Assert.Equal(word, ModuleFeatures.Of(content).DefaultLevel.ToString().ToLowerInvariant());
            var lg = new PodGame(content, p, 1);
            var files = new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podw3-none"), null));
            new PodStartMenuHost(lg, files, PodProgram.Open(PodData.Dir!)).NewGame();
            Assert.Equal(cell, lg.Memory.PodGlobals[PodDifficulty.DifficultyGlobal]);
        }
    }

    /// <summary>A human fighter of level 5 with every ability 18 and status 0 (the first member made so).</summary>
    private static EclCharacter Human(PodGame g)
    {
        var c = g.Memory.Party!.Current!;
        var r = c.Record;
        r[PodClassChange.Race] = PodClassChange.Human;
        r[0x1ED] = 0;
        for (int i = 0; i < 6; i++)
        {
            r[0x10 + 2 * i] = 18;
            r[0x11 + 2 * i] = 18;
        }
        r.AsSpan(0x151, 7).Clear();
        r.AsSpan(0x158, 7).Clear();
        r[0x151 + 2] = 5; // fighter 5
        r[0xAE] = 2;
        return c;
    }

    /// <summary>The shell's hall list on PoD's player (backlog step 18b merge step 11): PoD's list window in the party
    /// menu's rectangle (9, 12)–(0x26, 0x16) with the outer frame, opened on the lit row, no prompt.</summary>
    [PodFact]
    public void The_hall_list_is_the_party_menus_window_on_the_lit_row()
    {
        var (_, p, _) = Host();
        p.Answers.Enqueue(1);
        Assert.Equal(1, ((IShellUi)p).VerticalMenu(ShellHall.Prompt, ["CREATE CHARACTER", "ADD CHARACTER", "EXIT"],
            new ShellMenuKeys { Members = true, Lit = 2 }));
        Assert.Equal("", p.Prompts.Single());
        var w = p.Windows.Single();
        Assert.Equal((9, 0xC, 0x26, 0x16, true, 2), (w.Left, w.Top, w.Right, w.Bottom, w.OuterFrame, w.Row));
    }

    [PodFact]
    public void Class_change_refuses_a_member_not_conscious()
    {
        var (g, p, h) = Host();
        var c = Human(g);
        c.Record[0x1ED] = 1;
        Assert.Equal(PodClassChange.None, h.ClassChange());
        Assert.Contains(p.Log, l => l.StartsWith("print only conscious", StringComparison.Ordinal));
    }

    [PodFact]
    public void Class_change_picks_a_new_class_and_keeps_the_old_level()
    {
        var (g, p, h) = Host();
        var c = Human(g);
        var choices = new PodClassChange(g.Recalc!.D).Choices(c.Record);
        Assert.NotEmpty(choices);
        p.Answers.Enqueue(0); // the first class offered
        byte cls = h.ClassChange();
        Assert.NotEqual(PodClassChange.None, cls);
        Assert.Equal(5, c.Record[0x158 + 2]); // the fighter's level kept as the old level
        Assert.Equal(0, c.Record[0x151 + 2]);
        Assert.Equal(1, c.Record[0x151 + cls]);
        Assert.Equal(cls, c.Record[0xAE]);
        Assert.Contains(p.Log, l => l.Contains(" is now a 1st level ", StringComparison.Ordinal));
    }

    /// <summary>Players' report POD-B5: a fighter who becomes a mage puts Shal's long sword away, and its power goes with it.</summary>
    [PodFact]
    public void Class_change_ends_the_power_of_an_item_it_puts_away()
    {
        var (g, p, h) = Host();
        var c = Human(g);
        var change = new PodClassChange(g.Recalc!.D);
        var choices = change.Choices(c.Record);
        Assert.Contains(5, choices);
        var sword = new byte[0x3F];
        sword[0x2E] = (byte)Enumerable.Range(1, 0x40).First(t => (g.Recalc!.D(PodRecalc.ItemTable + t * 16 + 13) & g.Recalc.D(g.Recalc.T.ClassItemBits + 5)) == 0
            && (g.Recalc.D(PodRecalc.ItemTable + t * 16 + 13) & g.Recalc.D(g.Recalc.T.ClassItemBits + 2)) != 0);
        (sword[0x34], sword[0x3D], sword[0x3E]) = (1, 0x73, 0x80);
        c.Items.Clear();
        c.Items.Add(sword);
        c.Effects.Add([0x73, 0, 0, 0, 0, 0, 0, 0, 0]);
        p.Answers.Enqueue((ushort)choices.ToList().IndexOf(5));
        Assert.Equal(5, h.ClassChange());
        Assert.Equal(0, sword[0x34]);
        Assert.False(c.HasEffect(0x73));
    }

    [PodFact]
    public void Class_change_exit_changes_nothing()
    {
        var (g, p, h) = Host();
        var c = Human(g);
        int n = new PodClassChange(g.Recalc!.D).Choices(c.Record).Count;
        p.Answers.Enqueue((ushort)n); // Exit
        var before = (byte[])c.Record.Clone();
        Assert.Equal(PodClassChange.None, h.ClassChange());
        Assert.Equal(before, c.Record);
    }

    /// <summary>A player that also answers the key menu, raw keys and pages.</summary>
    internal sealed class KeyPlayer : IPodPlayer
    {
        public Queue<ushort> Answers { get; } = new();
        public Queue<(int, bool)> KeyAnswers { get; } = new();
        public Queue<(byte, byte)> Keys { get; } = new();
        public List<string> Log { get; } = [];
        public int Pages { get; private set; }
        public IReadOnlyList<PodPageDraw> LastPage { get; private set; } = [];
        public List<IReadOnlyList<PodPageDraw>> AllPages { get; } = [];
        public List<(string Text, byte Ink, int Ms)> BottomLines { get; } = [];
        public void BottomLine(string text, byte ink, int milliseconds) => BottomLines.Add((text, ink, milliseconds));
        public void Print(string text, bool clearFirst) => Log.Add("print " + text);
        public void PrintReturn() { }
        public void ClearText() { }
        public void Pause(int milliseconds) { }
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical)
        {
            Log.Add("menu " + string.Join("/", items));
            return Answers.Count > 0 ? Answers.Dequeue() : (ushort)0;
        }
        public (int Answer, bool Extended) KeyMenu(string? prompt, IReadOnlyList<string> words)
        {
            Log.Add("keymenu " + string.Join("/", words));
            return KeyAnswers.Count > 0 ? KeyAnswers.Dequeue() : (0x1B, true);
        }
        public List<byte> Lits { get; } = [];
        public void SetMenuLit(byte lit) => Lits.Add(lit);
        public (byte Ascii, byte Scan) ReadKey() => Keys.Count > 0 ? Keys.Dequeue() : ((byte)0, (byte)0x50);
        public List<ShellModifyPage> Modified { get; } = [];
        ShellModifyAnswer IShellUi.ModifyPage(ShellModifyPage page)
        {
            Modified.Add(page);
            var (a, ext) = KeyMenu(null, page.Words);
            return ext ? new(a == 0x48 ? ModifyKey.Up : a == 0x50 ? ModifyKey.Down : ModifyKey.Exit) : page.Answer(a);
        }
        public void Page(IReadOnlyList<PodPageDraw> draws)
        {
            Pages++;
            LastPage = draws;
            AllPages.Add(draws);
        }
        public int InputNumber() => 0;
        public string InputString() => "TESTER";
        public void WaitKey() { }
        public int? PickMember(string prompt) => 0;
        public void Refused(string what) => Log.Add("refused " + what);
    }

    private static (PodGame G, KeyPlayer P, PodStartMenuHost H) KeyHost()
    {
        var p = new KeyPlayer();
        var g = new PodGame(GameModule.OpenContent(PodGameTests.Module()), p, 1);
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        g.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
        PodHostScreens.AttachItems(g.Hooks, PodProgram.Open(PodData.Dir!));
        var files = new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podw3-none"), null));
        return (g, p, new PodStartMenuHost(g, files, PodProgram.Open(PodData.Dir!)));
    }

    /// <summary>The adventure menu's Cast opens the camp's list, with Pools' game folder and without it (the module has the spells' names):
    /// it was refused, then "NO PROGRAM DATA".</summary>
    [PodFact]
    public void Cast_needs_no_game_folder()
    {
        var lists = new List<string>();
        foreach (bool folder in new[] { true, false })
        {
            var p = new KeyPlayer();
            var g = new PodGame(GameModule.OpenContent(PodGameTests.Module()), p, 1);
            g.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
            PodHostScreens.AttachItems(g.Hooks, folder ? PodProgram.Open(PodData.Dir!) : null);
            var caster = g.Memory.Party!.Members.First(c => c[CreatureField.Status] == 0
                && Enumerable.Range(1, 0x7F).Any(id => c.Record[c.Layout.Offset(CreatureField.SpellsMemorised) + id - 1] != 0));
            g.Memory.Party.SetCurrent(caster);
            g.MenuCommand(GoldBox.Core.Explore.AreaCommand.Cast);
            Assert.DoesNotContain(p.Log, l => l.StartsWith("refused", StringComparison.Ordinal));
            var names = g.Content.ModuleSpellNames()!;
            string list = p.Log.First(l => l.StartsWith("menu ", StringComparison.Ordinal));
            Assert.True(names.Count(n => n.Length > 0 && list.Contains(n, StringComparison.OrdinalIgnoreCase)) >= 3, list);
            lists.Add(list);
        }
        Assert.Equal(lists[0], lists[1]);
    }

    /// <summary>Train on the menu: the experience above one level is cut, or with the player option kept; then the same
    /// menu counts only what the program would have left, and the next one the whole total (original-bugs.md).</summary>
    [PodFact]
    public void Train_cuts_or_keeps_the_experience_and_gives_no_second_level_in_one_visit()
    {
        foreach (bool keep in new[] { false, true })
        {
            var (g, p, h) = KeyHost();
            g.KeepTrainingExperience = () => keep;
            var c = g.Memory.Party!.Current!;
            const int Xp = 9_000_000;
            BitConverter.GetBytes(Xp).CopyTo(c.Record, 0x172);
            int Total() => Enumerable.Range(0, c.Layout.Count(CreatureField.Levels)).Sum(i => (sbyte)c[CreatureField.Levels + i]);
            int Train(PodStartMenuHost host)
            {
                int before = Total();
                p.KeyAnswers.Clear();
                for (int i = 0; i < 4; i++)
                    p.KeyAnswers.Enqueue((0, false)); // the gate, the question, what follows
                host.Run(PodMenuEntry.Train);
                return Total() - before;
            }
            Assert.Equal(1, Train(h));
            Assert.Equal(keep, BitConverter.ToInt32(c.Record, 0x172) == Xp);
            Assert.Equal(0, Train(h));
            Assert.Single(p.BottomLines); // not enough experience
            var next = new PodStartMenuHost(g, new PodStartFiles(new PodRosterFolder(Path.Combine(Path.GetTempPath(), "goldbox-tests", "podw3-none"), null)),
                PodProgram.Open(PodData.Dir!));
            Assert.Equal(keep ? 1 : 0, Train(next));
        }
    }

    /// <summary>PoD tpov_0075:2668: Modify raises Strength one step and keeps it.</summary>
    [PodFact]
    public void Modify_raises_an_ability_and_keeps_it()
    {
        var (g, p, h) = KeyHost();
        var c = g.Memory.Party!.Current!;
        var r = c.Record;
        r[0x172] = 0x61; r[0x173] = 0xE3; r[0x174] = 0x16; r[0x175] = 0x00; // 1,500,001: Create's experience
        r[0x11] = 12; // Strength 12
        r[0x10] = 12;
        p.KeyAnswers.Enqueue((0, false)); // the gate tpov_00aa:3594: Select
        p.KeyAnswers.Enqueue((PodModify.Raise, false));
        p.KeyAnswers.Enqueue((PodModify.Keep, false));
        h.Run(PodMenuEntry.Modify);
        Assert.True(r[0x11] > 12);
        Assert.Equal(r[0x11], r[0x10]); // Keep: permanent := current
        Assert.Equal(2, p.Modified.Count);
        Assert.Contains(p.Log, l => l.StartsWith("keymenu ", StringComparison.Ordinal) && l != "keymenu Select");
    }

    /// <summary>Create on the shell's creation: the lists, a second roll, the name (a digit first is refused), the icon
    /// editor, SAVE: the character is in the roster with its name.</summary>
    [PodFact]
    public void Create_writes_the_character_to_the_roster()
    {
        var (g, p, _) = KeyHost();
        string folder = GoldBox.Core.Tests.Support.TestTemp.Track(Path.Combine(Path.GetTempPath(), "goldbox-tests", "pod-create-" + Guid.NewGuid().ToString("N")));
        try
        {
            var h = new PodStartMenuHost(g, new PodStartFiles(new PodRosterFolder(folder, null)), PodProgram.Open(PodData.Dir!));
            foreach (ushort a in new ushort[] { 0, 0, 0, 0, 0, 1 }) // the first of each list; roll again: yes, no
                p.Answers.Enqueue(a);
            p.KeyAnswers.Enqueue((4, false)); // the icon editor: EXIT
            p.Answers.Enqueue(0); // the icon is ok
            p.Answers.Enqueue(0); // SAVE TESTER?
            h.Run(PodMenuEntry.Create);
            var made = Directory.GetFiles(folder, "TESTER.*"); // the record, its items, its effects
            Assert.Contains(made, f => File.ReadAllBytes(f) is { Length: > 0x1C0 } b && b.AsSpan(1, 6).SequenceEqual("TESTER"u8));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }

    /// <summary>s186 lane S5: the quit question PoD tpov_0075:05cf, tpov_0108:2254(text, DS:5363): No lit (DS:AAE5 = 2),
    /// Escape asks again, No answers.</summary>
    [PodFact]
    public void Quit_question_has_no_lit_and_escape_asks_again()
    {
        var (_, p, h) = KeyHost();
        p.KeyAnswers.Enqueue((0x1B, true));
        p.KeyAnswers.Enqueue((1, false));
        Assert.False(h.Ask(PodHall.QuitText, yes: true));
        Assert.Equal([2, 2], p.Lits);
    }

    /// <summary>s186 lane S5: the gate PoD tpov_00aa:3594 takes the member keys (Down: the next member current, the menu
    /// again) and Escape ends it with no (nothing modified).</summary>
    [PodFact]
    public void Gate_takes_the_member_keys_and_escape()
    {
        var (g, p, h) = KeyHost();
        var party = g.Memory.Party!;
        party.Members.Add(new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod) { Name = "B" });
        party.CurrentIndex = 0;
        p.KeyAnswers.Enqueue((0x50, true)); // Down: tpov_00aa:2f7b
        p.KeyAnswers.Enqueue((0x1B, true)); // Escape
        Assert.False(h.Gate());
        Assert.Equal(1, party.CurrentIndex);
        Assert.Equal(2, p.Log.Count(l => l == "keymenu Select"));
    }

    /// <summary>Modify: Up from Strength is the hit points; Raise adds one.</summary>
    [PodFact]
    public void Modify_lights_the_hit_points()
    {
        var (g, p, h) = KeyHost();
        var r = g.Memory.Party!.Current!.Record;
        r[0x172] = 0x61; r[0x173] = 0xE3; r[0x174] = 0x16; r[0x175] = 0x00; // 1,500,001: Create's experience
        p.KeyAnswers.Enqueue((0, false)); // the gate: Select
        p.KeyAnswers.Enqueue((PodModify.KeyUp, true)); // Strength -> the hit points
        p.KeyAnswers.Enqueue((PodModify.Raise, false));
        p.KeyAnswers.Enqueue((PodModify.Keep, false));
        h.Run(PodMenuEntry.Modify);
        Assert.Equal([0, ShellSheetPage.HpField, ShellSheetPage.HpField], p.Modified.Select(x => x.Field));
        Assert.Equal(r[0x1FC], p.Modified[2].Sheet.Hp);
        Assert.Equal(p.Modified[1].Sheet.Hp + 1, p.Modified[2].Sheet.Hp);
    }

    /// <summary>s186 lane R2: Train's refusal is root:54b0(text, 14, 0), the bottom row for global byte 0x11 × 100 ms
    /// (DOSBox-X menu-widgets/train_refusal), not the text window and a key wait.</summary>
    [PodFact]
    public void Train_refusal_is_the_bottom_line()
    {
        var (g, p, h) = KeyHost();
        var r = g.Memory.Party!.Current!.Record;
        r.AsSpan(0x172, 4).Clear(); // no experience
        g.Memory.PodGlobals[0x11] = 3;
        p.KeyAnswers.Enqueue((0, false)); // the gate: Select
        h.Run(PodMenuEntry.Train);
        var line = Assert.Single(p.BottomLines);
        Assert.Equal((14, 300), (line.Ink, line.Ms));
        Assert.Contains("experience", line.Text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Modify refuses a character with experience of its own (not Create's).</summary>
    [PodFact]
    public void Modify_refuses_a_played_character()
    {
        var (g, p, h) = KeyHost();
        var r = g.Memory.Party!.Current!.Record;
        r[0x172] = 5; r[0x173] = 0; r[0x174] = 0; r[0x175] = 0;
        p.KeyAnswers.Enqueue((0, false)); // the gate: Select
        h.Run(PodMenuEntry.Modify);
        Assert.DoesNotContain(p.Log, l => l.StartsWith("keymenu ", StringComparison.Ordinal) && l != "keymenu Select");
    }

    /// <summary>The shell's icon editor on PoD's record (PoD tpov_0075:3d36 is the same editor): Parts, Head, Next, Keep,
    /// Exit (parts), Exit (main), Yes: the head (0x19A) moved one on.</summary>
    [PodFact]
    public void Icon_editor_steps_the_head_and_keeps_it()
    {
        var (g, p, _) = KeyHost();
        var c = g.Memory.Party!.Current!;
        c.Record[0x19A] = 4;
        foreach (var a in new (int, bool)[] { (0, false), (0, false), (0, false), (2, false), (2, false), (4, false) })
            p.KeyAnswers.Enqueue(a);
        p.Answers.Enqueue(0); // Yes
        PodHostScreens.IconEditor(g, c);
        Assert.Equal(5, c.Record[0x19A]);
    }

    /// <summary>The View page (PoD tpov_00aa:0c9d) shows the character page (PoD tpov_00aa:0041) and Exit takes it down.</summary>
    [PodFact]
    public void View_shows_the_character_page()
    {
        var (g, p, _) = KeyHost();
        var who = g.Memory.Party!.Current!;
        var entries = PodTownScreens.ViewEntries(who, g.Memory.GameMode);
        p.Answers.Enqueue((ushort)(entries.Count - 1)); // Exit
        Assert.NotNull(g.Hooks.View);
        g.Hooks.View!(g);
        Assert.Equal(2, p.Pages);
        Assert.Empty(p.LastPage);
    }

    [PodFact]
    public void View_needs_no_game_folder()
    {
        var p = new KeyPlayer();
        var g = new PodGame(GameModule.OpenContent(PodGameTests.Module()), p, 1);
        g.LoadSave(Path.Combine(PodGameTests.Module(), "saves", "a.json"));
        PodHostScreens.AttachItems(g.Hooks, null);
        PodHostScreens.AttachItemWords(g.Content.ModuleTexts());
        var who = g.Memory.Party!.Current!;
        var sheet = PodHostScreens.Sheet(g, null, who)!;
        Assert.NotEmpty(sheet.Class);
        Assert.NotEmpty(sheet.Race);
        Assert.NotEmpty(sheet.Gender);
        Assert.NotEmpty(sheet.Status);
        Assert.NotEmpty(sheet.Alignment);
        p.Answers.Enqueue(99);
        g.MenuCommand(GoldBox.Core.Explore.AreaCommand.View);
        Assert.Equal(2, p.Pages);
        Assert.Empty(p.LastPage);
        Assert.DoesNotContain(p.Log, line => line.StartsWith("refused", StringComparison.Ordinal));
    }

    /// <summary>Item names come from PoD tpov_00ec:0484 once the items are attached.</summary>
    [PodFact]
    public void Item_names_are_the_programs()
    {
        var (g, _, _) = KeyHost();
        var item = g.Memory.Party!.Current!.Items[0];
        Assert.DoesNotContain("ITEM ", PodHostScreens.ItemName(item), StringComparison.Ordinal);
    }

    /// <summary>The Items page's Ready (PoD tpov_00aa:1845): an unreadied item the class may use is readied.</summary>
    [PodFact]
    public void Items_page_ready_toggles_an_item()
    {
        var (g, p, _) = KeyHost();
        var who = g.Memory.Party!.Current!;
        var item = who.Items.First(i => i[0x34] != 0 && i[0x36] == 0);
        int at = who.Items.IndexOf(item);
        p.Answers.Enqueue((ushort)at); // the item
        p.Answers.Enqueue(0);          // Ready (unready it)
        p.Answers.Enqueue((ushort)who.Items.Count); // Exit
        PodHostScreens.ItemsPage(g, who);
        Assert.Equal(0, item[0x34]);
    }

    /// <summary>PoD tpov_00bb:6c36 / :6c6b: a scroll's spell spent; the last one takes it off the list.</summary>
    [Fact]
    public void Scroll_spend_clears_the_spell_and_drops_an_empty_scroll()
    {
        var c = new EclCharacter(new byte[0x1FE], 0x1FE, CreatureLayout.Pod);
        var scroll = new byte[0x3F];
        scroll[0x2E] = 0x27;
        scroll[0x3C] = 0x83;
        scroll[0x3D] = 0x85;
        scroll[0x2F] = 101;
        c.Items.Add(scroll);
        Assert.True(PodScroll.IsScroll(scroll));
        Assert.False(PodScroll.IsScroll(null));
        Assert.True(PodScroll.Spend(c, scroll, 3));
        Assert.Equal(0, scroll[0x3C]);
        Assert.Single(c.Items);
        Assert.True(PodScroll.Spend(c, scroll, 5));
        Assert.Empty(c.Items);
        Assert.False(PodScroll.Spend(c, scroll, 9));
    }
}
