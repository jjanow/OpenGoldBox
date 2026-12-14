using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Client.Tests;

/// <summary>
/// Secret of the Silver Blades' start menu <c>tpov_00ef:01a1</c> (<see cref="SotsbStartMenu"/>, <see cref="PartyMenuFlow.Sotsb"/>)
/// with scripted answers: the enabled entries, Load, Remove to the roster (<c>NAME.WHO</c>) through the character gate,
/// Add from the roster, Exit's two questions; and the title's timing (<see cref="SotsbTitle"/>).
/// </summary>
public class SotsbStartMenuFlowTests
{
    private static string? Dir()
    {
        var d = Environment.GetEnvironmentVariable("GOLDBOX_SOTSB_DIR");
        return string.IsNullOrWhiteSpace(d) || !Directory.Exists(d) ? null : d;
    }

    public sealed class SotsbDataFactAttribute : FactAttribute
    {
        public SotsbDataFactAttribute()
        {
            if (Dir() is null)
                Skip = "needs GOLDBOX_SOTSB_DIR";
        }
    }

    [Fact]
    public void The_enabled_entries_follow_the_routines_bytes()
    {
        static string On(bool[] e) => string.Concat(Enumerable.Range(0, SotsbStartMenu.Count).Where(i => e[i]).Select(i => SotsbStartMenu.Letters[i]));
        Assert.Equal("CALIE", On(SotsbStartMenu.Enabled(current: false, hallOrFreeTraining: false)));
        Assert.Equal("CDMVARSBE", On(SotsbStartMenu.Enabled(current: true, hallOrFreeTraining: false)));
        Assert.Equal("CDMTHVARSBE", On(SotsbStartMenu.Enabled(current: true, hallOrFreeTraining: true)));
        Assert.Equal(SotsbMenuEntry.InitializeMouse, SotsbStartMenu.EntryOf('i'));
        Assert.False(SotsbStartMenu.ClearsSaved('S'));
        Assert.True(SotsbStartMenu.ClearsSaved('B'));
        Assert.True(SotsbStartMenu.ClearsSaved('V'));
        // the Amiga's h0:17e7e: only Drop, Modify, Train, H, Add, Remove and Begin clear its saved flag
        Assert.Equal("DMTHARB", string.Concat(Enum.GetValues<SotsbMenuEntry>().Where(SotsbStartMenu.AmigaClearsSaved)
            .Select(e => SotsbStartMenu.Letters[(int)e])));
        // the Amiga's gadget bytes (h0:17ed4–17fa8): no Initialize, Load on with a member, Add off above five PCs
        Assert.Equal("CALE", On(SotsbStartMenu.AmigaEnabled(current: false, hallOrFreeTraining: true, playerCharacters: 0)));
        Assert.Equal("CDMVARLSBE", On(SotsbStartMenu.AmigaEnabled(current: true, hallOrFreeTraining: false, playerCharacters: 5)));
        Assert.Equal("CDMTHVRLSBE", On(SotsbStartMenu.AmigaEnabled(current: true, hallOrFreeTraining: true, playerCharacters: 6)));
        Assert.True(SotsbStartMenu.AmigaLoadAsks(current: true, saved: false));
        Assert.False(SotsbStartMenu.AmigaLoadAsks(current: true, saved: true));
        Assert.False(SotsbStartMenu.AmigaLoadAsks(current: false, saved: false));
        Assert.False(SotsbStartMenu.BeginReturns(0, demo: false));
        Assert.True(SotsbStartMenu.BeginReturns(0, demo: true));
        Assert.True(SotsbStartMenu.RemoveSetsEmptyFlag(0, ds67F6: false));
        Assert.False(SotsbStartMenu.RemoveSetsEmptyFlag(0, ds67F6: true));
        Assert.Equal(0xF7, SotsbAddSources.NpcByte(SotsbAddSources.Mode.Curse));
        Assert.Equal(0x84, SotsbAddSources.NpcByte(SotsbAddSources.Mode.Curse, faithful: true));
    }

    [Fact]
    public void The_add_test_uses_sotsbs_record()
    {
        static EclCharacter C(string name, byte npc = 0, byte paladin = 0, byte ranger = 0, byte align = 0)
        {
            var r = new byte[EclProfiles.Sotsb13.RecordSize];
            r[0] = (byte)name.Length;
            System.Text.Encoding.Latin1.GetBytes(name).CopyTo(r, 1);
            r[0xFF] = npc;
            r[0x114] = paladin;
            r[0x115] = ranger;
            r[0x120] = align;
            return new EclCharacter(r, r.Length);
        }
        var party = new List<EclCharacter> { C("A", paladin: 3, align: 0) };
        Assert.True(SotsbStartMenu.AddTest(party, C("B"), 1).Joins);
        var evil = SotsbStartMenu.AddTest(party, C("E", align: 2), 1);
        Assert.Equal((false, AddRefusal.Conflict, "A"), (evil.Joins, evil.Refusal, evil.ConflictName));
        Assert.False(SotsbStartMenu.AddTest(party, C("A", paladin: 3), 1).Joins); // already in
    }

    [Fact]
    public void Under_the_Amiga_art_the_Amiga_page_follows_the_credits_on_the_Amigas_clock()
    {
        // h0:21be4: after the credits, TITLE.TLB tile 5 and h0:218fa(10): ten seconds, not the fast DOS clock
        var t = new SotsbTitle(music: true, amigaPage: true);
        t.Advance(TimeSpan.Zero);
        t.Advance(TimeSpan.FromSeconds(3.75 + 12.5 + 12.5 + 15 + 20 + 0.01));
        Assert.Equal(SotsbTitleStep.AmigaCredits, t.Step);
        t.Advance(TimeSpan.FromSeconds(63.75 + 9.9));
        Assert.Equal(SotsbTitleStep.AmigaCredits, t.Step);
        t.Advance(TimeSpan.FromSeconds(63.75 + 10.01));
        Assert.Equal(SotsbTitleStep.Done, t.Step);
        Assert.False(t.EndedByKey);
    }

    [Fact]
    public void The_title_waits_run_four_times_fast_with_the_music_and_a_key_ends_it()
    {
        var t = new SotsbTitle(music: true);
        t.Advance(TimeSpan.Zero);
        Assert.Equal(SotsbTitleStep.Logo, t.Step);
        t.Advance(TimeSpan.FromSeconds(3.76));
        Assert.Equal(SotsbTitleStep.Castle, t.Step);
        t.Advance(TimeSpan.FromSeconds(3.75 + 12.5 + 12.5 + 15 + 20 + 0.01));
        Assert.Equal(SotsbTitleStep.Done, t.Step);
        Assert.False(t.EndedByKey);
        var silent = new SotsbTitle(music: false);
        silent.Advance(TimeSpan.Zero);
        silent.Advance(TimeSpan.FromSeconds(14.9));
        Assert.Equal(SotsbTitleStep.Logo, silent.Step);
        silent.Key(TimeSpan.FromSeconds(15.5));
        Assert.Equal(SotsbTitleStep.Done, silent.Step);
        Assert.True(silent.EndedByKey);
        Assert.Equal(SotsbTitle.CreditTexts, SotsbTitle.CreditLines.Count);
    }

    /// <summary>
    /// The roster writer <c>tpov_00f8:0da0</c> (Remove) when the file exists: the overwrite question (the exists test
    /// root:6931); N asks a new file name, which also becomes the record's name (<c>:1135</c>–<c>:1144</c>), and the
    /// character is written under it; the old file is left alone.
    /// </summary>
    [SotsbDataFact]
    public void Remove_with_a_new_file_name_renames_the_character()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        var temp = Directory.CreateTempSubdirectory("goldbox-sotsb-menu-");
        try
        {
            using var runner = new ScriptRunner();
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            player.SaveFolder = temp.FullName;
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            var answers = new Queue<object?>();
            var asked = new List<PlayerRequest>();
            object? Ask(PlayerRequest q)
            {
                asked.Add(q);
                return answers.Count > 0 ? answers.Dequeue() : throw new InvalidOperationException("no answer for " + q.GetType().Name);
            }
            string first = PorGame.LoadSotsbSave(content, art, Path.Combine(Dir()!, "SAVGAMA.DAT"), who, 1).Memory.Party!.Members[0].Name;
            string roster = Path.Combine(temp.FullName, "characters");
            Directory.CreateDirectory(roster);
            string old = Path.Combine(roster, GoldBox.Data.Module.Sotsb.SotsbSaveGame.RosterStem(first) + ".WHO");
            File.WriteAllBytes(old, [1, 2, 3]);
            var flow = new PartyMenuFlow(Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(temp.FullName, "por")), 1)
            {
                Sotsb = new SotsbMenuHooks
                {
                    NewGame = (party, demo) => game = PorGame.SotsbNewGame(content, art, party, who, 1, demo),
                    Load = l => game = PorGame.LoadSotsbSave(content, art, Path.Combine(Dir()!, $"SAVGAM{l}.DAT"), who, 1),
                    Save = (l, g) => null,
                    RosterFolder = roster,
                    AmigaKeys = () => false,
                },
                SaveSlots = () => ['A'],
                Quit = () => { },
                Resources = player.Resources,
            };
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 2)); // Load (Create, Add, Load, Initialize, Exit)
            answers.Enqueue(0); // slot A
            answers.Enqueue(new ListAnswer(0, 5)); // S on Remove (C D M V A R S B E)
            answers.Enqueue(0); // Pick Character: Select
            answers.Enqueue(1); // overwrite? N
            answers.Enqueue("Newbie"); // new file name (the input makes it upper case)
            try
            {
                flow.Run();
            }
            catch (InvalidOperationException)
            {
                // the scripted answers ran out on the menu
            }
            Assert.Contains(asked, q => q is TextRequest);
            Assert.Equal([1, 2, 3], File.ReadAllBytes(old));
            var record = File.ReadAllBytes(Path.Combine(roster, "NEWBIE.WHO"));
            Assert.Equal("NEWBIE", System.Text.Encoding.Latin1.GetString(record, 1, record[0]));
            Assert.DoesNotContain(flow.Party.Members, m => m.Name == first);
        }
        finally
        {
            temp.Delete(true);
        }
    }

    /// <summary>
    /// The Amiga's roster writer <c>h0:272ce</c> (Remove under the Amiga keys, s164) when the file exists: "Update
    /// NAME?" (the character's name); N asks a new file name (up to 15, the stem cut to 8), which is the file's name only:
    /// the record keeps the character's name (no copy, unlike DOS's <c>:1135</c>). Escape at the new name writes nothing
    /// and the member stays (the Amiga removes it unsaved, h0:1813c: an original bug, fixed).
    /// </summary>
    [SotsbDataFact]
    public void Amiga_remove_with_a_new_file_name_keeps_the_name()
    {
        var temp = Directory.CreateTempSubdirectory("goldbox-sotsb-amiga-menu-");
        try
        {
            var content = new SotsbGameDirectory(Dir()!);
            using (var r0 = new ScriptRunner())
            {
                PorGame? g0 = null;
                var p0 = new ClientPlayer(r0, () => g0!.Memory) { Resources = ClientResources.Load(content), Game = () => g0 };
                var w0 = new PorPlayer(p0, p0, p0, p0, QuickFight: true);
                g0 = PorGame.LoadSotsbSave(content, PorViewArt.Load(content), Path.Combine(Dir()!, "SAVGAMA.DAT"), w0, 1);
                var names = g0.Memory.Party!.Members.Select(m => m.Name).ToList();
                string roster = Path.Combine(temp.FullName, "characters");
                Directory.CreateDirectory(roster);
                foreach (var name in names.Take(2))
                    File.WriteAllBytes(Path.Combine(roster, GoldBox.Data.Module.Sotsb.SotsbSaveGame.RosterStem(name) + ".WHO"), [1, 2, 3]);
                var answers = new Queue<object?>();
                var asked = new List<PlayerRequest>();
                var menus = new List<(int Current, IReadOnlyList<string> Rows, string? Prompt, bool Amiga)>();
                using var runner = new ScriptRunner();
                var flow = AmigaFlow(runner, temp.FullName, answers, asked, menus, () => { });
                answers.Enqueue(new Entry(SotsbMenuEntry.Load)); // nobody: no question
                answers.Enqueue(0);                              // slot A
                answers.Enqueue(new Entry(SotsbMenuEntry.Remove)); // the head, no gate
                answers.Enqueue(1);                              // Update NAME? N
                answers.Enqueue("New<bie>=+");                   // the new file name: the Amiga strips < > = + (h0:1714a)
                answers.Enqueue(new Entry(SotsbMenuEntry.Remove)); // the next head
                answers.Enqueue(1);                              // Update NAME? N
                answers.Enqueue(null);                           // Escape at the new file name
                try
                {
                    flow.Run();
                }
                catch (InvalidOperationException)
                {
                    // the scripted answers ran out on the menu
                }
                var texts = asked.OfType<TextRequest>().ToList();
                Assert.Equal(2, texts.Count);
                Assert.All(texts, t => Assert.True(t.MaxLength == 15 && t.EscapeGivesUp));
                Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(roster, GoldBox.Data.Module.Sotsb.SotsbSaveGame.RosterStem(names[0]) + ".WHO")));
                var record = File.ReadAllBytes(Path.Combine(roster, "NEWBIE.WHO"));
                Assert.Equal(names[0], System.Text.Encoding.Latin1.GetString(record, 1, record[0]));
                // Escape: nothing written, the second member kept
                Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(roster, GoldBox.Data.Module.Sotsb.SotsbSaveGame.RosterStem(names[1]) + ".WHO")));
                var stems = new[] { "NEWBIE" }.Concat(names.Take(2).Select(GoldBox.Data.Module.Sotsb.SotsbSaveGame.RosterStem)).ToList();
                Assert.All(Directory.GetFiles(roster), f => Assert.Contains(Path.GetFileNameWithoutExtension(f), stems));
                Assert.Equal(2, Directory.GetFiles(roster, "*.WHO").Length - 1); // the two old records and NEWBIE's
                Assert.DoesNotContain(flow.Party.Members, m => m.Name == names[0]);
                Assert.Contains(flow.Party.Members, m => m.Name == names[1]);
            }
        }
        finally
        {
            temp.Delete(true);
        }
    }

    /// <summary>
    /// The Amiga's other two users of the stem filter h0:1714a (read s170): creation's name prompt h0:d626 asks again
    /// while the typed name's stem is empty (the name itself kept as typed) and ends the creation on Escape; Drop's
    /// erase h0:26856 deletes the Amiga stem's file (DOS's stem keeps the "+": "A+B").
    /// </summary>
    [SotsbDataFact]
    public void Amiga_create_refuses_an_empty_stem_and_drop_erases_the_amiga_stem()
    {
        var temp = Directory.CreateTempSubdirectory("goldbox-sotsb-amiga-stem-");
        try
        {
            var answers = new Queue<object?>();
            var asked = new List<PlayerRequest>();
            var menus = new List<(int Current, IReadOnlyList<string> Rows, string? Prompt, bool Amiga)>();
            string roster = Path.Combine(temp.FullName, "characters");
            using (var runner = new ScriptRunner())
            {
                var flow = AmigaFlow(runner, temp.FullName, answers, asked, menus, () => { });
                answers.Enqueue(new Entry(SotsbMenuEntry.Create));
                answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 5)); // human
                answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // male
                answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 2)); // fighter
                answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // the first alignment
                answers.Enqueue(1);                                        // reroll: no
                answers.Enqueue("...");                                    // stem empty: asked again
                answers.Enqueue("[?]");                                    // again
                answers.Enqueue(null);                                     // Escape: the creation ends
                try
                {
                    flow.Run();
                }
                catch (InvalidOperationException)
                {
                    // the scripted answers ran out on the menu
                }
                var names = asked.OfType<TextRequest>().ToList();
                Assert.Equal(3, names.Count);
                Assert.All(names, t => Assert.True(t.MaxLength == 15 && t.EscapeGivesUp));
                Assert.Empty(flow.Party.Members);
                Assert.False(Directory.Exists(roster) && Directory.EnumerateFiles(roster).Any());
            }
            answers.Clear();
            asked.Clear();
            Directory.CreateDirectory(roster);
            foreach (var stem in new[] { "AB", "A+B" })
                File.WriteAllBytes(Path.Combine(roster, stem + ".WHO"), [1]);
            using (var runner = new ScriptRunner())
            {
                var flow = AmigaFlow(runner, temp.FullName, answers, asked, menus, () => { });
                answers.Enqueue(new Entry(SotsbMenuEntry.Load));
                answers.Enqueue(0);                                        // slot A
                answers.Enqueue(new Entry(SotsbMenuEntry.Drop, Rename: "A+B"));
                answers.Enqueue(0);                                        // Drop A+B forever? yes
                answers.Enqueue(0);                                        // Are you sure? yes
                try
                {
                    flow.Run();
                }
                catch (InvalidOperationException)
                {
                }
                Assert.DoesNotContain(flow.Party.Members, m => m.Name == "A+B");
                // The roster keeps every character (ROSTER DELETES removed, user s193): Drop erases no file.
                Assert.Equal(["A+B.WHO", "AB.WHO"], Directory.GetFiles(roster).Select(Path.GetFileName).Order(StringComparer.Ordinal));
            }
        }
        finally
        {
            temp.Delete(true);
        }
    }

    [Fact]
    public void Amiga_roster_stems_drop_seventeen_characters()
    {
        // h0:1714a (s169): DOS's ten (space . * , ? / \ : ; |) and = + < > " [ ], cut to eight, upper case.
        Assert.Equal(17, GoldBox.Data.Module.Sotsb.SotsbSaveGame.AmigaStemDrops.Length);
        Assert.Equal("NEWBIE", GoldBox.Data.Module.Sotsb.SotsbSaveGame.AmigaRosterStem("New<bie>=+"));
        Assert.Equal("NEW<BIE>", GoldBox.Data.Module.Sotsb.SotsbSaveGame.RosterStem("New<bie>=+")); // DOS keeps them
        Assert.Equal("ABCDEFGH", GoldBox.Data.Module.Sotsb.SotsbSaveGame.AmigaRosterStem("a\"b[c]d e.f*g,h?i"));
        Assert.Equal("", GoldBox.Data.Module.Sotsb.SotsbSaveGame.AmigaRosterStem("[=+]"));
    }

    [SotsbDataFact]
    public void Load_remove_to_the_roster_add_back_and_exit()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        var temp = Directory.CreateTempSubdirectory("goldbox-sotsb-menu-");
        try
        {
            using var runner = new ScriptRunner();
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            player.SaveFolder = temp.FullName;
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            var answers = new Queue<object?>();
            var asked = new List<PlayerRequest>();
            bool quit = false;
            object? Ask(PlayerRequest q)
            {
                asked.Add(q);
                return answers.Count > 0 ? answers.Dequeue() : throw new InvalidOperationException("no answer for " + q.GetType().Name);
            }
            string roster = Path.Combine(temp.FullName, "characters");
            var flow = new PartyMenuFlow(Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(temp.FullName, "por")), 1)
            {
                Sotsb = new SotsbMenuHooks
                {
                    NewGame = (party, demo) => game = PorGame.SotsbNewGame(content, art, party, who, 1, demo),
                    Load = l => game = PorGame.LoadSotsbSave(content, art, Path.Combine(Dir()!, $"SAVGAM{l}.DAT"), who, 1),
                    Save = (l, g) => player.SaveSotsb(l, g, "menu"),
                    RosterFolder = roster,
                    AmigaKeys = () => false, // DOS's keys whatever the art
                },
                SaveSlots = () => ['A'],
                SaveGame = (l, party, g) => player.SaveSotsb(l, g!, "menu"),
                Quit = () => quit = true,
                Resources = player.Resources,
            };
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 2)); // Load (Create, Add, Load, Initialize, Exit)
            answers.Enqueue(0); // slot A
            answers.Enqueue(new ListAnswer(0, 5)); // S on Remove (C D M V A R S B E)
            answers.Enqueue(0); // Pick Character: Select
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 4)); // Add
            answers.Enqueue(0); // Secret
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // the one roster row; six members end the loop
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 8)); // Exit
            answers.Enqueue(0); // Quit to DOS: yes
            answers.Enqueue(0); // Game NOT saved: quit anyway
            flow.Run();
            Assert.True(quit);
            var menus = asked.OfType<PickRequest>().Where(p => p.TopRow == SotsbStartMenu.FirstRow).ToList();
            Assert.Equal(5, menus[0].Rows.Count);
            Assert.Equal(9, menus[1].Rows.Count);
            Assert.Equal(2, menus[1].Selected); // the list row is kept between passes (DOSBox-X s156)
            Assert.Single(Directory.GetFiles(roster, "*.WHO"));
            Assert.Equal(6, flow.Party.Members.Count);
            Assert.Equal(6, flow.Party.Members.Select(m => m[0x155]).Distinct().Count());
        }
        finally
        {
            temp.Delete(true);
        }
    }

    /// <summary>Create (tpov_00ef:07c6) from the menu: the four lists, one reroll, the name, the icon editor's Exit, the
    /// save question: the roster's NAME.WHO holds the record <see cref="SotsbCharacterCreation"/> makes from the same
    /// generator; then Add it and Modify it (Add on Strength's field, Keep): the record's Strength rises within the
    /// race's limit and Keep makes it permanent. A loaded member (not Create's experience) is refused.</summary>
    [SotsbDataFact]
    public void Create_writes_the_roster_and_modify_changes_the_new_member()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        var temp = Directory.CreateTempSubdirectory("goldbox-sotsb-create-");
        try
        {
            using var runner = new ScriptRunner();
            PorGame? game = null;
            var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
            player.SaveFolder = temp.FullName;
            var who = new PorPlayer(player, player, player, player, QuickFight: true);
            var answers = new Queue<object?>();
            var asked = new List<PlayerRequest>();
            bool quit = false;
            object? Ask(PlayerRequest q)
            {
                asked.Add(q);
                // the icon editor: its Exit word, then yes
                if (q is IconRequest ic)
                    return ic.Hotkeys is { } keys ? keys.IndexOf('E') : 0;
                return answers.Count > 0 ? answers.Dequeue() : throw new InvalidOperationException("no answer for " + q.GetType().Name);
            }
            string roster = Path.Combine(temp.FullName, "characters");
            var ds = GoldBox.Data.Sotsb.SotsbProgram.StartMenuSegment(content)!;
            var recalc = GoldBox.Data.Sotsb.SotsbProgram.RecalcFor(content)!;
            var flow = new PartyMenuFlow(Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(temp.FullName, "por")), 1)
            {
                Sotsb = new SotsbMenuHooks
                {
                    NewGame = (party, demo) => game = PorGame.SotsbNewGame(content, art, party, who, 1, demo),
                    Load = l => game = PorGame.LoadSotsbSave(content, art, Path.Combine(Dir()!, $"SAVGAM{l}.DAT"), who, 1),
                    Save = (l, g) => player.SaveSotsb(l, g, "menu"),
                    RosterFolder = roster,
                    AmigaKeys = () => false, // DOS's keys whatever the art
                    ProgramDs = ds,
                    Recalc = recalc,
                },
                SaveSlots = () => ['A'],
                SaveGame = (l, party, g) => player.SaveSotsb(l, g!, "menu"),
                Quit = () => quit = true,
                Resources = player.Resources,
            };
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // Create (Create, Add, Load, Initialize, Exit)
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 5)); // human
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // male
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 2)); // the human's third class (fighter)
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // the first alignment
            answers.Enqueue(0); // reroll: yes
            answers.Enqueue(1); // reroll: no
            answers.Enqueue("Tester");
            answers.Enqueue(0); // save Tester: yes
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 1)); // Add
            answers.Enqueue(0); // Secret
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 0)); // the new roster row
            answers.Enqueue(new ListAnswer(1, 0)); // Add's list: Exit
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 2)); // Modify (C D M V A R S B E)
            answers.Enqueue(0); // Pick Character: Select
            answers.Enqueue(ModifyKey.Right); // Add on Strength
            answers.Enqueue(ModifyKey.Keep);
            answers.Enqueue(new ListAnswer(PickRequest.RowChosen, 8)); // Exit
            answers.Enqueue(0); // Quit to DOS: yes
            answers.Enqueue(0); // Game NOT saved: quit anyway
            try
            {
                flow.Run();
            }
            catch (InvalidOperationException e)
            {
                Assert.Fail(e.Message + " after " + string.Join(", ", asked.Select(a => a.GetType().Name)));
            }
            Assert.True(quit);
            Assert.Equal(2, asked.OfType<SheetRequest>().Count());
            var file = Assert.Single(Directory.GetFiles(roster, "*.WHO"));
            var saved = File.ReadAllBytes(file);
            var rng = new TurboPascalRandom(1);
            var cc = new SotsbCharacterCreation(ds, n => rng.Next((ushort)n), recalc);
            cc.PickRace(6);
            cc.PickGender(0);
            cc.PickClass(cc.ClassChoices()[2]);
            cc.PickAlignment(cc.AlignmentChoices()[0]);
            cc.Roll();
            cc.Roll();
            cc.Name("Tester");
            cc.Keep();
            // the abilities, levels, experience and hit points as the core made them
            Assert.Equal(cc.Record.AsSpan(0x10, 0x0E).ToArray(), saved.AsSpan(0x10, 0x0E).ToArray());
            Assert.Equal(cc.Record.AsSpan(0x111, 7).ToArray(), saved.AsSpan(0x111, 7).ToArray());
            Assert.Equal(cc.Record.AsSpan(0x12C, 4).ToArray(), saved.AsSpan(0x12C, 4).ToArray());
            Assert.Equal(cc.Record[0x70], saved[0x70]);
            var m = Assert.Single(flow.Party.Members);
            byte str = cc.Record[0x11], hi = ds[SotsbCharacterCreation.AbilityLimits + 16 * 6 + 2];
            Assert.Equal(Math.Min(str + 1, hi), m.Record[0x11]);
            Assert.Equal(m.Record[0x11], m.Record[0x10]);
            Assert.Equal(1, m.Record[0x100]);
        }
        finally
        {
            temp.Delete(true);
        }
    }

    /// <summary>An answer to the start menu by entry: the row is found among the Amiga's enabled entries; with
    /// <paramref name="MakeNpc"/> the current member is made an NPC first (record 0xFF bit 7, the Amiga's +0x9a).</summary>
    private sealed record Entry(SotsbMenuEntry E, bool MakeNpc = false, string? Rename = null);

    /// <summary>
    /// A SotSB flow under the Amiga keys on the real game (slot A is the game folder's SAVGAM A), its questions answered
    /// from <paramref name="answers"/>; an <see cref="Entry"/> answer picks the entry's row among
    /// <see cref="SotsbStartMenu.AmigaEnabled"/>'s (free training told apart by the row count).
    /// </summary>
    private static PartyMenuFlow AmigaFlow(ScriptRunner runner, string saves, Queue<object?> answers, List<PlayerRequest> asked,
        List<(int Current, IReadOnlyList<string> Rows, string? Prompt, bool Amiga)> menus, Action quit, List<PorGame?>? gameAtMenu = null,
        IReadOnlyDictionary<string, string>? texts = null)
    {
        var content = new SotsbGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game };
        player.SaveFolder = saves;
        var who = new PorPlayer(player, player, player, player, QuickFight: true);
        PartyMenuFlow? flow = null;
        object? Ask(PlayerRequest q)
        {
            asked.Add(q);
            if (q is PickRequest { TopRow: SotsbStartMenu.FirstRow } p)
            {
                menus.Add((flow!.Party.CurrentIndex, p.Rows, p.Prompt, p.SotsbAmigaKeys));
                gameAtMenu?.Add((PorGame?)typeof(PartyMenuFlow).GetField("_sotsbGame",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(flow));
            }
            if (q is ModifyRequest)
                return ModifyKey.Exit; // a member Modify allows: leave its page
            if (answers.Count == 0)
                throw new InvalidOperationException("no answer for " + q.GetType().Name);
            var next = answers.Dequeue();
            if (next is Entry e && q is PickRequest pick)
            {
                var party = flow!.Party;
                int pcs = party.Members.Count(c => !SotsbStartMenu.RemoveDrops(c)); // as the menu counted them
                if (e.MakeNpc)
                    party.Current!.Record[0xFF] |= 0x80;
                if (e.Rename is { } rename)
                    party.Current!.Name = rename;
                var on = new[] { false, true }.Select(t => SotsbStartMenu.AmigaEnabled(party.Current is not null, t, pcs))
                    .First(en => en.Count(b => b) == pick.Rows.Count);
                int row = Enumerable.Range(0, SotsbStartMenu.Count).Where(i => on[i]).ToList().IndexOf((int)e.E);
                if (row < 0)
                    throw new InvalidOperationException($"{e.E} is off");
                return new ListAnswer(PickRequest.RowChosen, row);
            }
            return next;
        }
        var ds = GoldBox.Data.Sotsb.SotsbProgram.StartMenuSegment(content)!;
        var recalc = GoldBox.Data.Sotsb.SotsbProgram.RecalcFor(content)!;
        flow = new PartyMenuFlow(Ask, new PartyMenuTexts(null, player.Resources), null, null, new PorRoster(Path.Combine(saves, "por")), 1)
        {
            Sotsb = new SotsbMenuHooks
            {
                NewGame = (party, demo) => game = PorGame.SotsbNewGame(content, art, party, who, 1, demo),
                Load = l => game = PorGame.LoadSotsbSave(content, art, Path.Combine(Dir()!, $"SAVGAM{l}.DAT"), who, 1),
                Save = (l, g) => player.SaveSotsb(l, g, "menu"),
                RosterFolder = Path.Combine(saves, "characters"),
                ProgramDs = ds,
                Recalc = recalc,
                AmigaKeys = () => true,
                Texts = texts ?? new Dictionary<string, string>(),
            },
            SaveSlots = () => ['A'],
            SaveGame = (l, party, g) => player.SaveSotsb(l, g!, "menu"),
            Quit = quit,
            Resources = player.Resources,
        };
        return flow;
    }

    /// <summary>
    /// The Amiga start menu <c>h0:17e7e</c> under the Amiga keys (s163): keypad 7 / 1 pick the previous / next member
    /// (wrapping), J turns free training on (Train and H offered, "training on"), Modify acts on the current member with
    /// no WHO? gate and then steps to the next one (also after its refusal), Remove takes the current member with no
    /// gate either. Its gadgets: no Initialize, Load on with a party, Add off above five player characters. The DOS run
    /// of the same menu keeps the gate (<see cref="Load_remove_to_the_roster_add_back_and_exit"/>).
    /// </summary>
    [SotsbDataFact]
    public void The_amiga_keys_act_on_the_current_member_and_step_after_modify()
    {
        var temp = Directory.CreateTempSubdirectory("goldbox-sotsb-amiga-menu-");
        try
        {
            var answers = new Queue<object?>();
            var asked = new List<PlayerRequest>();
            var menus = new List<(int Current, IReadOnlyList<string> Rows, string? Prompt, bool Amiga)>();
            bool quit = false;
            using var runner = new ScriptRunner();
            var flow = AmigaFlow(runner, temp.FullName, answers, asked, menus, () => quit = true);
            answers.Enqueue(new ListAnswer(PickRequest.FreeTrainingKey, 0));   // J with nobody: nothing (h0:17ac0)
            answers.Enqueue(new ListAnswer(ChoiceRequest.NextMember, 0));      // keypad 1 with nobody: nothing
            answers.Enqueue(new Entry(SotsbMenuEntry.Load));                   // nobody: no question
            answers.Enqueue(0); // slot A
            answers.Enqueue(new ListAnswer(ChoiceRequest.NextMember, 0));      // keypad 1
            answers.Enqueue(new ListAnswer(ChoiceRequest.PreviousMember, 0));  // keypad 7
            answers.Enqueue(new ListAnswer(ChoiceRequest.PreviousMember, 0));  // keypad 7: the last before the head
            answers.Enqueue(new ListAnswer(ChoiceRequest.NextMember, 0));      // keypad 1: the head after the last
            answers.Enqueue(new ListAnswer(PickRequest.MemberClicked, 3));     // a click on the fourth member
            answers.Enqueue(new ListAnswer(PickRequest.MemberClicked, 0));     // and on the first (0x85 steps, wrapping)
            answers.Enqueue(new ListAnswer(PickRequest.FreeTrainingKey, 0));   // J
            answers.Enqueue(new Entry(SotsbMenuEntry.Modify));
            answers.Enqueue(new Entry(SotsbMenuEntry.Remove));
            answers.Enqueue(new Entry(SotsbMenuEntry.Exit));
            answers.Enqueue(0); // Quit to DOS: yes
            answers.Enqueue(0); // Game NOT saved: quit anyway
            try
            {
                flow.Run();
            }
            catch (InvalidOperationException e)
            {
                Assert.Fail(e.Message + " after " + string.Join(", ", asked.Select(a => a.GetType().Name)));
            }
            Assert.True(quit);
            Assert.All(menus, m => Assert.True(m.Amiga));
            int n = 6;
            Assert.Equal([-1, -1, -1, 0, 1, 0, n - 1, 0, 3, 0, 0, 1, 0], menus.Select(m => m.Current)); // after Remove: the removal's head
            // nobody: Create, Add, Load, Exit (no Initialize, h0:17f80); J with nobody changed nothing
            Assert.Equal(4, menus[2].Rows.Count);
            Assert.Equal(menus[0].Rows, menus[2].Rows);
            int add = flow.Party.Members.Count(c => !SotsbStartMenu.RemoveDrops(c)) + 1 <= SotsbStartMenu.AmigaAddLimit ? 1 : 0;
            Assert.Equal(9 + add, menus[9].Rows.Count);                       // free training off: no Train, no H; Load on
            Assert.Equal(11 + add, menus[10].Rows.Count);                     // on: Train and H offered
            Assert.Equal(0, add);                                             // six player characters: Add off
            Assert.Equal(12, menus[^1].Rows.Count);                           // five left: Add on again
            Assert.Equal("TRAINING ON", menus[10].Prompt!.ToUpperInvariant());
            // Modify opened on the current member (the head) with no gate; its Exit, then the step
            var modify = Assert.Single(asked.OfType<ModifyRequest>());
            Assert.Same(flow.Party.Members[0], modify.Character);
            Assert.DoesNotContain(asked.OfType<ChoiceRequest>(), c => c.MenuPrompt is "WHO? ");
            Assert.Equal(n - 1, flow.Party.Members.Count);                    // Remove took the current member (the second)
        }
        finally
        {
            temp.Delete(true);
        }
    }

    /// <summary>
    /// The Amiga's Load with a party (<c>h0:18172</c>, s163): with the game not saved "load anyway?"; N leaves all as it
    /// was; Y removes every member before the slot list (<c>h0:1bd0a</c>, no roster write), so giving the list up leaves
    /// nobody. A load sets the saved flag (<c>h0:27bde</c>): the next Load asks nothing. A click on the current member
    /// opens View (<c>h0:2991c</c>, answer 5); Remove of an NPC asks Drop's two questions once, with no WHO? gate
    /// (<c>h0:18150</c>).
    /// </summary>
    [SotsbDataFact]
    public void The_amiga_load_asks_when_unsaved_and_removes_the_party_first()
    {
        var temp = Directory.CreateTempSubdirectory("goldbox-sotsb-amiga-load-");
        try
        {
            var answers = new Queue<object?>();
            var asked = new List<PlayerRequest>();
            var menus = new List<(int Current, IReadOnlyList<string> Rows, string? Prompt, bool Amiga)>();
            bool quit = false;
            using var runner = new ScriptRunner();
            var games = new List<PorGame?>();
            // a quit question without "Quit anyway": the Client's own words, not the quit question
            var flow = AmigaFlow(runner, temp.FullName, answers, asked, menus, () => quit = true, games,
                new Dictionary<string, string> { ["PartyMsg.SotsbQuitUnsaved"] = "QUIT? " });
            answers.Enqueue(new Entry(SotsbMenuEntry.Load));   // 0 nobody: no question
            answers.Enqueue(0);                                // slot A
            answers.Enqueue(new Entry(SotsbMenuEntry.Load));   // 1 loaded: saved, no question
            answers.Enqueue(0);                                // slot A again
            answers.Enqueue(new Entry(SotsbMenuEntry.Modify)); // 2 clears the saved flag (h0:18002), steps to the second
            answers.Enqueue(new ListAnswer(PickRequest.MemberClicked, 1)); // 3 the current member: View
            answers.Enqueue(null);                             // leave the page
            answers.Enqueue(new Entry(SotsbMenuEntry.Load));   // 4 not saved: the question
            answers.Enqueue(1);                                // N: nothing
            answers.Enqueue(new Entry(SotsbMenuEntry.Load));   // 5
            answers.Enqueue(0);                                // Y: every member removed
            answers.Enqueue(null);                             // the slot list given up
            answers.Enqueue(new Entry(SotsbMenuEntry.Load));   // 6 nobody: no question
            answers.Enqueue(0);                                // slot A
            answers.Enqueue(new Entry(SotsbMenuEntry.Remove, MakeNpc: true)); // 7 the head as an NPC: Drop's questions
            answers.Enqueue(0);                                // drop: yes
            answers.Enqueue(0);                                // sure: yes
            answers.Enqueue(new Entry(SotsbMenuEntry.Exit));   // 8
            answers.Enqueue(0);                                // Quit to DOS: yes
            answers.Enqueue(0);                                // Game NOT saved: quit anyway
            try
            {
                flow.Run();
            }
            catch (InvalidOperationException e)
            {
                Assert.Fail(e.Message + " after " + string.Join(", ", asked.Select(a => a.GetType().Name)));
            }
            Assert.True(quit);
            Assert.Empty(answers);
            Assert.Equal([-1, 0, 0, 1, 1, 1, -1, 0, 0], menus.Select(m => m.Current));
            Assert.NotNull(games[5]);
            Assert.Null(games[6]);                             // the load given up: the game reset (h0:1dafc)
            Assert.NotNull(games[7]);
            // the questions in order: 2 slot lists, the page, Load's question (N), Load's question (Y), a slot list given
            // up, a slot list, Drop's two, Exit's two
            var questions = asked.Where(q => q is not PickRequest { TopRow: SotsbStartMenu.FirstRow } and not ModifyRequest).ToList();
            Assert.Equal(11, questions.Count);
            Assert.IsType<SheetRequest>(questions[2]);
            var loadAnyway = Assert.IsType<ChoiceRequest>(questions[3]);
            Assert.Equal("LOAD UNSAVED? ", loadAnyway.MenuPrompt!.ToUpperInvariant());
            Assert.Equal(loadAnyway.MenuPrompt, Assert.IsType<ChoiceRequest>(questions[4]).MenuPrompt);
            Assert.DoesNotContain(asked.OfType<ChoiceRequest>(), c => c.MenuPrompt is "WHO? ");
            Assert.False(Directory.Exists(Path.Combine(temp.FullName, "characters"))); // Load's removal writes no roster
            Assert.Equal(5, flow.Party.Members.Count);                                   // the NPC dropped
        }
        finally
        {
            temp.Delete(true);
        }
    }

    /// <summary>View's spell lists on the start menu (S, <c>PartyMenuFlow.ViewSpells</c>) take SotSB's castable test
    /// (<c>tpov_0113:0b3e</c> with <c>:0000</c>, <see cref="FightSpells.SotsbCanCast"/>) on a SotSB flow, not Curse's.</summary>
    [SotsbDataFact]
    public void The_start_menus_view_lists_use_sotsbs_castable_test()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var resources = ClientResources.Load(content);
        var flow = new PartyMenuFlow(_ => null, new PartyMenuTexts(null, resources), null, null, new PorRoster(Path.GetTempPath()), 1)
        {
            Sotsb = new SotsbMenuHooks
            {
                NewGame = (_, _) => throw new InvalidOperationException(),
                Load = _ => throw new InvalidOperationException(),
                Save = (_, _) => null,
                RosterFolder = Path.GetTempPath(),
            },
            Resources = resources,
        };
        var spells = flow.ViewSpells(resources.Spells!, resources);
        Assert.NotNull(spells.SotsbCastable);
        Assert.Null(spells.CotabCastable);
    }

    /// <summary>
    /// root:008b's title menu: at start-up the two title lines (rows 22, 23) and the blank prompt root:0055 under 30 s;
    /// after a demo run (the loop's end, after the title and the key drain root:733f) the prompt root:006E and no title
    /// line, under 10 s. Both time out to D (DOSBox-X s158: the demo again).
    /// </summary>
    [SotsbDataFact]
    public void The_title_menu_after_a_demo_has_the_demo_prompt_and_no_title_lines()
    {
        ChoiceRequest Ask(TimeSpan timeOut, bool afterDemo)
        {
            var content = new SotsbGameDirectory(Dir()!);
            var resources = ClientResources.Load(content);
            ChoiceRequest? asked = null;
            var flow = new PartyMenuFlow(q =>
            {
                if (asked is not null)
                    throw new OperationCanceledException(); // the start menu: stop here
                asked = Assert.IsType<ChoiceRequest>(q);
                return CotabTitle.Play;
            }, new PartyMenuTexts(null, resources), null, null, new PorRoster(Path.GetTempPath()), 1)
            {
                Sotsb = new SotsbMenuHooks
                {
                    NewGame = (_, _) => throw new InvalidOperationException(),
                    Load = _ => throw new InvalidOperationException(),
                    Save = (_, _) => null,
                    RosterFolder = Path.GetTempPath(),
                    Texts = new Dictionary<string, string>
                    {
                        ["PartyMsg.TitlePrompt"] = "              ",
                        ["PartyMsg.TitleWords"] = "Play Demo",
                        ["PartyMsg.SotsbTitleLine1"] = "line 1",
                        ["PartyMsg.SotsbTitleLine2"] = "line 2",
                        ["PartyMsg.SotsbDemoPrompt"] = "Secret of the Silver Blades ",
                    },
                    TitleTimeOut = timeOut,
                    TitleAfterDemo = afterDemo,
                },
                Resources = resources,
            };
            Assert.Throws<OperationCanceledException>(flow.Run);
            return asked!;
        }

        var start = Ask(CotabTitle.StartTimeOut, false);
        Assert.Equal("              ", start.MenuPrompt);
        Assert.Equal([22, 23], start.BlankLines!.Select(l => l.Item1));
        Assert.Equal((TimeSpan.FromSeconds(30), CotabTitle.Demo), start.TimeOut);

        var after = Ask(CotabTitle.AfterDemoTimeOut, true);
        Assert.Equal("Secret of the Silver Blades ", after.MenuPrompt);
        Assert.Empty(after.BlankLines!);
        Assert.True(after.BlankScreen);
        Assert.Equal((byte)13, after.MenuPromptColour);
        Assert.Equal((TimeSpan.FromSeconds(10), CotabTitle.Demo), after.TimeOut);
    }

    /// <summary>
    /// The demo (<c>tpov_0050:3db9</c> with DS:67E9 set): script 3's entry runs, then no command loop (:3e95) and the area
    /// loop returns, so START shows the title again (<c>root:008b</c>); the Client's loop counts as ended there
    /// (<see cref="EclVm.DemoEntryRan"/>), which takes the explore screen back to the title (<c>Program.SotsbMenuAfter</c>).
    /// </summary>
    [SotsbDataFact]
    public void The_demo_ends_the_area_loop_after_its_entry()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var art = PorViewArt.Load(content);
        using var runner = new ScriptRunner();
        PorGame? game = null;
        var player = new ClientPlayer(runner, () => game!.Memory) { Resources = ClientResources.Load(content), Game = () => game, TypesText = false };
        var who = new PorPlayer(player, player, player, player, QuickFight: true);
        game = PorGame.SotsbNewGame(content, art, new EclParty(), who, 1, demo: true);
        runner.Start(() => game.RunSotsbBegin());
        for (int asked = 0; runner.Busy && asked < 20000; asked++)
        {
            if (runner.Pending is null)
            {
                Thread.Sleep(1);
                continue;
            }
            runner.Answer(null);
        }
        Assert.Null(runner.Fault);
        Assert.False(runner.Busy);
        Assert.Equal(3, game.Vm.CurrentScript);
        Assert.True(game.Vm.NewGameAlternate);
        Assert.True(game.Loop.Ended);
    }
}
