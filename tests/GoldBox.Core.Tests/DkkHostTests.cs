using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights on the game host (<c>PorGame.Dkk.cs</c>): the new game, the loader and the writer, <c>--area</c>, the start
/// menu's reset. The shipped <c>SAVGAMA.PTY</c> is the program's own write of a new game with six members; the saves under
/// <c>fixtures-private/dkk/dosbox-v1.10</c> are the program's after play (<c>GOLDBOX_DKK_DIR</c>; skipped without).
/// </summary>
public sealed class DkkHostTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly Lazy<string> Module =
        new(() => TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)).Dir);

    private static Opened Open()
    {
        var content = GameModule.OpenContent(Module.Value);
        return new(content, PorViewArt.Load(content));
    }

    private sealed record Opened(GoldBox.Data.Games.IGameContent Content, PorViewArt Art);

    private static PorPlayer Player(ScriptedEclHost? host = null) => new(host ?? new ScriptedEclHost { AnswerFallback = new Random(1) },
        new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi());

    private static string Shipped => Path.Combine(DkkData.Dir!, "SAVGAMA.PTY");

    private static string? Saves(string folder) =>
        DkkTraceReplayTests.Fixtures is { } f && Directory.Exists(Path.Combine(f, folder)) ? Path.Combine(f, folder) : null;

    private static PorGame NewGame()
    {
        var c = Open();
        var party = PorGame.LoadDkkSave(c.Content, c.Art, Shipped, Player(), 1).Memory.Party!;
        return PorGame.DkkNewGame(c.Content, PorViewArt.Load(c.Content), party, Player(), 1);
    }

    [DkkFact]
    public void The_new_game_written_from_the_start_menu_is_the_shipped_save()
    {
        var g = NewGame();
        Assert.Equal((7, 13, 0), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing));
        var files = g.SaveDkk('A', 0); // the start menu's DS:8C4F := 8C4E (4), then 8C4E := 0
        Assert.Equal(File.ReadAllBytes(Shipped)[..DkkSaveGame.OffNames], files.Pty[..DkkSaveGame.OffNames]);
        Assert.Equal(0, g.Memory.ByteCellOverflows);
    }

    [DkkFact]
    public void Begin_starts_script_16_and_a_save_after_it_loads_again()
    {
        var g = NewGame();
        var trace = new ListTraceSink();
        g.Vm.Trace = trace;
        g.RunSotsbBegin();
        var first = trace.Events.First(e => e.Kind == "restore").Fields;
        Assert.Equal(("16", "1"), (first["script"], first["disk"]));
        Assert.NotEqual(EclStopReason.Fault, g.EntryRun.Reason);
        Assert.Equal(0, g.Memory.ByteCellOverflows);
    }

    /// <summary>The program's saves, read by our loader and written again: every byte of the game file, the records and the
    /// vault (the recalculations of a loaded member are the kit's and leave a record the program wrote as it is).</summary>
    [DkkTheory]
    [InlineData("save_outpost", 'B')]
    [InlineData("save_vault", 'C')]
    [InlineData("save_overland", 'D')]
    public void A_program_save_loads_and_is_written_again(string folder, char slot)
    {
        if (Saves(folder) is not { } dir)
            return; // the private traces are not in this checkout
        var c = Open();
        var path = Path.Combine(dir, DkkSaveGame.FileName(slot));
        var bytes = File.ReadAllBytes(path);
        var g = PorGame.LoadDkkSave(c.Content, c.Art, path, Player(), 1);
        Assert.Empty(g.Vm.Diagnostics.Where(d => !d.StartsWith("load: members not recalculated", StringComparison.Ordinal)));
        g.Memory.PreviousGameMode = bytes[DkkSaveGame.OffPreviousMode];
        var files = g.SaveDkk(slot, bytes[DkkSaveGame.OffMode]);
        Assert.Equal(bytes[..DkkSaveGame.OffNames], files.Pty[..DkkSaveGame.OffNames]);
        var vault = Path.Combine(dir, PodVault.FileName(slot));
        if (File.Exists(vault))
            Assert.Equal(File.ReadAllBytes(vault), files.Read(PodVault.FileName(slot)));
        // through the engine save, a file of ours
        var temp = TestTemp.Create("test-");
        try
        {
            var json = Path.Combine(temp, "b.json");
            g.Memory.Party!.Members[0].Hp = 300;
            ModuleJson.Write(json, g.SaveDkkDocument('B', bytes[DkkSaveGame.OffMode]));
            Assert.True(PorGame.IsDkkSave(json));
            var again = PorGame.LoadDkkSave(c.Content, c.Art, json, Player(), 1);
            Assert.Equal(300, again.Memory.Party!.Members[0].Hp);
            Assert.Equal(files.Pty[..DkkSaveGame.OffNames], again.SaveDkk('B', bytes[DkkSaveGame.OffMode]).Pty[..DkkSaveGame.OffNames]);
            Assert.Equal(files.Read(PodVault.FileName(slot)), again.SaveDkk('B').Read(PodVault.FileName('B')));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [DkkFact]
    public void Area_jump_enters_the_block()
    {
        var c = Open();
        var party = PorGame.LoadDkkSave(c.Content, c.Art, Shipped, Player(), 1).Memory.Party!;
        var host = new ScriptedEclHost { AnswerFallback = new Random(1) };
        var g = PorGame.EnterDkk(c.Content, c.Art, 36, 6, 9, 0, Player(host), 1, party: party);
        Assert.NotEqual(EclStopReason.Fault, g.EntryRun.Reason);
        Assert.Equal(36, g.Vm.CurrentScript);
        Assert.NotNull(g.Loop.Map);
        Assert.NotEqual(0xFFFF, c.Art.DkkWallSlots[0].Set);
        var f = new IndexedFrame(320, 200);
        g.DrawView(f, 0, 0, false);
        Assert.True(f.Pixels.ToArray().Count(p => p != 0) > 5000); // a wall face, sky and floor in the 88 x 88 view
        Assert.Equal(0, g.Memory.ByteCellOverflows);
    }

    /// <summary>PROGRAM 0's menu with the last member gone (<c>tpov_0065:08ad</c>): the next command starts script 16 anew.</summary>
    [DkkFact]
    public void The_start_menus_reset_starts_the_area_loop_over()
    {
        var c = Open();
        var party = PorGame.LoadDkkSave(c.Content, c.Art, Shipped, Player(), 1).Memory.Party!;
        var g = PorGame.EnterDkk(c.Content, c.Art, 36, 6, 9, 0, Player(), 1, party: party);
        g.DkkVaultFile = PodVault.Write([5, 0, 0], []);
        var trace = new ListTraceSink();
        g.Vm.Trace = trace;
        g.Vm.RunStepCommand(_ => // as PROGRAM 0 in the command's scripts: no command read in between
        {
            g.DkkReset();
            Assert.Equal(0, g.Memory.ReadByteAt(0x4BF2));
            Assert.Equal((7, 13, 2), (g.Memory.Position.X, g.Memory.Position.Y, g.Memory.Position.Facing));
            Assert.Null(g.DkkVaultFile);
        });
        Assert.Equal("16", trace.Events.First(e => e.Kind == "restore").Fields["script"]);
        Assert.False(g.Vm.RestartArea);
    }

    /// <summary>A Champions bank balance waits in the vault, and goes into the save as the program's writer puts it there.</summary>
    [DkkFact]
    public void The_bank_word_is_the_first_vaults_steel()
    {
        var g = NewGame();
        g.Memory.WriteWordAt(DkkVault.BankCell, 300);
        var (money, items, fromBank) = g.DkkVaultNow();
        Assert.Equal((30000u, true, 0), (money[0], fromBank, items.Count));
        Assert.Equal(30000u, PodVault.Read(g.SaveDkk('B').Read("VAULTB.DAT")!).Money[0]);
    }

    /// <summary>
    /// Every script block of the converted module on a running game: vectors 0-4 with the encounter host, seeded menu answers
    /// and bounded steps, the script switch after a NEWECL included. No opcode without a handler, no fault, no exception.
    /// </summary>
    [DkkFact]
    public void Every_vector_of_the_converted_module_runs_on_the_game_host()
    {
        var c = Open();
        var blocks = Enumerable.Range(1, 3).SelectMany(d => Enumerable.Range(1, 255).Where(b => c.Content.LoadBlock(d, b) is not null)
            .Select(b => (Disk: d, Block: b))).DistinctBy(x => x.Block).ToList();
        Assert.Equal(25, blocks.Count);
        var bad = new List<string>();
        var ends = new SortedDictionary<string, int>();
        var diags = new SortedDictionary<string, int>(StringComparer.Ordinal);
        long steps = 0;
        foreach (var (disk, block) in blocks)
            for (int seed = 1; seed <= 3; seed++)
                for (int v = 0; v < 5; v++)
                {
                    var rng = new Random(seed * 1000 + block * 10 + v);
                    var ui = new ScriptedEncounterUi(new Queue<ushort>(Enumerable.Range(0, 400).Select(_ => (ushort)rng.Next(3))));
                    var inner = new ScriptedEclHost { AnswerFallback = rng };
                    var player = new PorPlayer(inner, ui, new RecordingCombatRunner(), new NoUi());
                    var g = PorGame.LoadDkkSave(c.Content, c.Art, Shipped, player, (uint)seed);
                    try
                    {
                        g.Memory.Disk = (byte)disk;
                        g.Memory.LoadScriptBlock(c.Content.LoadBlock(disk, block)!);
                        g.Vm.SetCurrentScript(block, disk);
                        g.Vm.InitScript();
                        g.Vm.CommandRead();
                        var r = g.Vm.RunVector(v, 5_000);
                        steps += r.Steps;
                        if (r.Reason is EclStopReason.NewScript)
                            r = g.Vm.FollowScriptChanges(5_000);
                        ends[r.Reason.ToString()] = ends.GetValueOrDefault(r.Reason.ToString()) + 1;
                        if (r.Reason is EclStopReason.Fault or EclStopReason.UnhandledOpcode)
                            bad.Add($"block {block} vector {v} seed {seed}: {r.Reason} {r.Message}");
                    }
                    catch (Exception e) when (e is not EclAwaitingInput)
                    {
                        bad.Add($"block {block} vector {v} seed {seed}: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n')[0]}");
                    }
                    if (g.Memory.ByteCellOverflows > 0)
                        bad.Add($"block {block} vector {v} seed {seed}: {g.Memory.ByteCellOverflows} words in byte cells");
                    foreach (var d in g.Encounter.Diagnostics)
                        diags[d] = diags.GetValueOrDefault(d) + 1;
                }
        output.WriteLine($"{steps} steps; ends {string.Join(", ", ends)}\n{string.Join("\n", diags.Select(d => $"{d.Value} x {d.Key}"))}");
        Assert.True(bad.Count == 0, $"{bad.Count}:\n" + string.Join("\n", bad.Take(20)));
        Assert.True(steps > 4_000, $"{steps} steps");
    }

    /// <summary>The opcodes only Pools of Darkness and Death Knights have, on the running game's whole host chain: each reaches the player.</summary>
    [DkkFact]
    public void Death_Knights_own_opcodes_reach_the_player()
    {
        var c = Open();
        var inner = new ScriptedEclHost();
        var fights = new RecordingCombatRunner();
        var g = PorGame.LoadDkkSave(c.Content, c.Art, Shipped, new PorPlayer(inner, new ScriptedEncounterUi(), fights, new NoUi()), 1);
        void Run(params byte[] code)
        {
            inner.Calls.Clear();
            for (int i = 0; i < code.Length; i++)
                g.Memory.WriteByteAt((ushort)(0x8100 + i), code[i]);
            Assert.Contains(g.Vm.RunFrom(0x8100, 1).Reason, new[] { EclStopReason.Budget, EclStopReason.Exit });
        }
        Run(0x1D); // WAITKEY
        Assert.Equal("HorizontalMenu [Press button or enter to continue]", Assert.Single(inner.Calls));
        Run(0x1F, 0x00, 41); // JOURNAL
        Assert.Equal(["PrintClear This is recorded as journal entry 41.", "HorizontalMenu [Press button or enter to continue]"], inner.Calls);
        Run(0x22); // YESNO
        Assert.Contains("HorizontalMenu [Yes|No]", inner.Calls);
        Run(0x23, 0x00); // CLEARTEXT
        Assert.Contains("ClearTextWindow", inner.Calls);
        Run(0x31, 0x01, 0x30, 0x4B, 0x00, 0x01, 0x80, 0x01, 0x04); // HMENUWIN, one word
        Assert.Equal("Print what do you do", inner.Calls[0]);
        Assert.StartsWith("HorizontalMenu", inner.Calls[1]);
        Run(0x3C, 0x00, 1); // SHOP
        Assert.Contains(fights.Calls, x => x.StartsWith("Shop", StringComparison.Ordinal));
        Assert.NotEmpty(g.Encounter.State.TreasureItems);
    }

    /// <summary>The start menu's reset clears the flags its routine clears (<c>tpov_0065:08ad</c>), and a shop leaves the previous mode
    /// equal to the mode (<c>tpov_003e:06f3</c>).</summary>
    [DkkFact]
    public void Reset_and_shop_leave_the_programs_flags()
    {
        var g = NewGame();
        (g.Memory.GameMode, g.Memory.PreviousGameMode) = (4, 3);
        g.Encounter.Shop(1);
        Assert.Equal((4, 4), (g.Memory.GameMode, g.Memory.PreviousGameMode));
        g.Memory.BigPictureCovers = g.Encounter.State.SpriteShown = g.Encounter.State.Duel = g.Vm.LeaveArea = true;
        g.Memory.PictureShown = true;
        g.DkkReset();
        Assert.False(g.Memory.BigPictureCovers || g.Encounter.State.SpriteShown || g.Encounter.State.Duel || g.Vm.LeaveArea || g.Memory.PictureShown);
    }

    private sealed class NoUi : IAreaUi
    {
        public DoorAction? ChooseDoorAction(DoorBarrier barrier, IReadOnlyList<DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }
}
