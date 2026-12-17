using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Client.Tests;

/// <summary>
/// The party tools on a Pools of Darkness game (<see cref="PartyToolsContext.ForPod"/>, docs/party-tools.md section 6c):
/// PoD's routines from the module's rules files (PoD tpov_00ec:0ebf, tpov_0102:02f5, tpov_00e2:212c, tpov_00bb:4eb8,
/// training tpov_0075:4638), and the race hack on PoD's race codes (the elf is race 0).
/// </summary>
public class PodPartyToolsScreenTests
{
    private sealed class Host : IScreenHost
    {
        public void Push(IScreen screen) { }
        public void Pop() { }
        public void Quit() { }
        public void SaveBindings() { }
    }

    private static void Press(IScreen s, ActionInput input, GameAction a)
    {
        input.Update(default, default, default, TimeSpan.Zero, _ => null);
        input.Inject(a);
        s.Update(input);
    }

    private static TextFont TestFont() => new(new byte[177 * 8]);

    /// <summary>Save A of the module: the load ran PoD's tail recalculations (tpov_006e:10ba :1a51-:1a6a), so FIX STATS
    /// (stat, class, stat) and ENCAMP-FIX (full HP) leave every record as loaded; the rows are PoD's.</summary>
    [Fact]
    public void Pod_save_a_tools_are_wired_and_fix_stats_keeps_the_loaded_records()
    {
        if (!PodData.Present)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var pod = PodModule.Open(ClientOptions.Parse(["--module", dir, "--unplayable"]), null, Path.GetTempPath())!;
        var save = pod.SavePath("A", Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves"));
        using var runner = new ScriptRunner();
        GoldBox.Data.Pod.PodGame game = null!;
        game = pod.NewGame(pod.NewPlayer(runner, () => game, new MenuHighlight()), 1, save);
        Assert.NotNull(game.Recalc);
        var s = new ClientSettings
        {
            ToolLevelUp = true, ToolFixStats = true, ToolEncampFix = true, ToolFixDrain = true, ToolClassConversion = true,
            ToolInventoryCopy = true, ToolRaceHack = true,
        };
        var x = PartyToolsContext.ForPod(game, s, new RaceHackStore());
        Assert.NotNull(x.PodHall);
        var screen = new PartyToolsScreen(TestFont(), new Host(), x);
        Assert.Equal(["LEVEL UP", "FIX STATS (THE PARTY)", "ENCAMP-FIX AND FIX DRAIN", "RACE HACK (THE PARTY)",
            "INVENTORY COPY", "BACK"], screen.RowLabels);    // no CLASS CONVERSION (PoR's)
        var party = game.Memory.Party!;
        var before = party.Members.Select(m => m.Record.ToArray()).ToList();
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.Confirm);             // FIX STATS
        Assert.Equal("THAC0, SAVES AND SPELL SLOTS FIXED.", screen.Note);
        for (int i = 0; i < before.Count; i++)
            Assert.True(before[i].AsSpan().SequenceEqual(party.Members[i].Record),
                $"{party.Members[i].Name}: {string.Join(",", Enumerable.Range(0, 0x1FE).Where(k => before[i][k] != party.Members[i].Record[k]).Select(k => $"{k:X3}"))}");
        Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.Confirm);             // ENCAMP-FIX AND FIX DRAIN
        Assert.EndsWith("HP HEALED.", screen.Note);
    }

    /// <summary>RACE HACK on PoD: an elf (race 0) becomes human 5 and is put back by RESTORE RACES, through the engine
    /// save's section too (race 0 is a race, not "none"); the monster race 6 stays.</summary>
    [Fact]
    public void Pod_race_hack_keeps_the_elf_race_0_through_the_save_section()
    {
        EclCharacter Pc(string name, byte race)
        {
            var r = new byte[0x1FE];
            r[0xAD] = race;
            return new EclCharacter(r, 0x1FE, CreatureLayout.Pod) { Name = name };
        }
        var party = new EclParty();
        party.Members.Add(Pc("ELF", 0));
        party.Members.Add(Pc("MON", 6));
        party.Members.Add(Pc("HUM", 5));
        var store = new RaceHackStore();
        Assert.Equal(1, store.Hack(party));
        Assert.Equal(5, party.Members[0][PartyTools.Race]);
        Assert.Equal(6, party.Members[1][PartyTools.Race]);
        var copy = new RaceHackStore();
        copy.Read(store.Write());
        Assert.Equal([("ELF", (byte)0)], copy.Members);
        Assert.Equal(1, copy.Restore(party));
        Assert.Equal(0, party.Members[0][PartyTools.Race]);
    }

    /// <summary>The game load's recalculations (PoD tpov_006e:10ba's tail, PodMemberLoad) on save A of the module: every
    /// loaded record equals the save's bytes outside the pointer fields, but for one thing: the shipped party's damage
    /// bonus 0x1FA lacks the readied weapon's ITEMS +11 (type 8's 1), which the program's weapon pass tpov_00ec:0029
    /// adds (oracle-confirmed): the shipped save was written with other tables, the first load adds it.</summary>
    [Fact]
    public void Pod_save_a_load_recalcs_reproduce_the_saved_records()
    {
        if (!PodData.Present)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var pod = PodModule.Open(ClientOptions.Parse(["--module", dir, "--unplayable"]), null, Path.GetTempPath())!;
        var save = pod.SavePath("A", Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves"))!;
        using var runner = new ScriptRunner();
        GoldBox.Data.Pod.PodGame game = null!;
        game = pod.NewGame(pod.NewPlayer(runner, () => game, new MenuHighlight()), 1, save);
        Assert.NotNull(game.Recalc);
        var files = GoldBox.Data.Module.Por.PorEngineSave.IsEngineSave(save)
            ? PodEngineSave.ToOriginalFiles(GoldBox.Data.Module.Por.PorEngineSave.Read(save))
            : throw new InvalidOperationException("save A is not an engine save: " + save);
        byte[]? Read(string name) => files.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)).Bytes;
        var raw = new PodSaveGame(files[0].Bytes).ReadMembers(Read);
        var members = game.Memory.Party!.Members;
        Assert.Equal(raw.Count, members.Count);
        bool Pointer(int k) => k is >= 0x143 and < 0x147 || k is >= 0x1A7 and < 0x1DF || k is >= 0x1E3 and < 0x1EB;
        var diffs = new List<string>();
        for (int i = 0; i < raw.Count; i++)
        {
            var weapon = game.Recalc!.Equipment(members[i].Record)[0];
            byte table11 = weapon is null ? (byte)0 : game.Recalc.D(PodRecalc.ItemTable + weapon[0x2E] * 16 + 11);
            foreach (int k in Enumerable.Range(0, 0x1FE).Where(k => !Pointer(k) && raw[i].Record[k] != members[i].Record[k]))
                if (!(k == 0x1FA && members[i].Record[k] == (byte)(raw[i].Record[k] + table11)))
                    diffs.Add($"{members[i].Name} 0x{k:X3}: {raw[i].Record[k]:X2} -> {members[i].Record[k]:X2}");
        }
        Assert.True(diffs.Count == 0, string.Join("; ", diffs.Take(20)));
    }

    /// <summary>LEVEL UP on PoD through the screen: a magic-user given the next level's experience trains (PoD
    /// tpov_0075:4638) and picks a spell on the learn page (tpov_00bb:09de mode 4), written at 0xB2 + id.</summary>
    [Fact]
    public void Pod_level_up_trains_a_magic_user_and_learns_a_spell()
    {
        if (!PodData.Present)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var pod = PodModule.Open(ClientOptions.Parse(["--module", dir, "--unplayable"]), null, Path.GetTempPath())!;
        var save = pod.SavePath("A", Path.Combine(Path.GetTempPath(), "goldbox-tests", "no-saves"));
        using var runner = new ScriptRunner();
        GoldBox.Data.Pod.PodGame game = null!;
        game = pod.NewGame(pod.NewPlayer(runner, () => game, new MenuHighlight()), 1, save);
        var x = PartyToolsContext.ForPod(game, new ClientSettings { ToolLevelUp = true }, new RaceHackStore());
        var members = game.Memory.Party!.Members;
        int who = members.FindIndex(m => m.Record[0x156] is > 0 and < 30 && m.Record[0x1ED] == 0);
        Assert.True(who >= 0, "no magic-user in save A");
        var c = members[who];
        byte lv = c.Record[0x156];
        int xp = x.PodHall!.ExperienceFor(5, (byte)(lv + 1));
        BitConverter.GetBytes(xp).CopyTo(c.Record, 0x172);
        var known = c.Record.AsSpan(0xB2, 0x7F).ToArray();
        var screen = new PartyToolsScreen(TestFont(), new Host(), x);
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.Confirm);             // LEVEL UP
        for (int k = 0; k < who; k++)
            Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.Confirm);             // the magic-user
        Assert.True(c.Record[0x156] > lv, screen.Note);
        Press(screen, input, GameAction.Confirm);             // the learn page's first spell
        Assert.Contains("LEARNED SPELL", screen.Note);
        Assert.True(Enumerable.Range(1, 0x7E).Any(id => known[id] == 0 && c.Record[0xB2 + id] == 1));
    }
}
