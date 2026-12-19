using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Client.Screens;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using GoldBox.Data.Sotsb;
using Xunit.Abstractions;

namespace GoldBox.Client.Tests;

/// <summary>
/// The party tools on a Secret of the Silver Blades game (docs/party-tools.md "On SotSB", PLAN step 2 G7): LEVEL UP runs
/// SotSB's training <c>tpov_00ef:4a8e</c>, FIX STATS its class recalculation <c>tpov_0164:0366</c>, ENCAMP-FIX its heal
/// <c>tpov_0145:21bf</c>; no FIX DRAIN (no Restoration) and no class conversion; the race hack, auto-ammo and the member
/// rows on SotSB's numbers. Needs GOLDBOX_SOTSB_DIR (the program's data segment and recalculation tables).
/// </summary>
public class SotsbPartyToolsTests(ITestOutputHelper output)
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

    private static (SotsbTraining Tr, SotsbRecalc Recalc) Program()
    {
        var content = new SotsbGameDirectory(Dir()!);
        var ds = SotsbProgram.StartMenuSegment(content) ?? throw new InvalidOperationException("no data segment");
        var recalc = SotsbProgram.RecalcFor(content) ?? throw new InvalidOperationException("no recalculation tables");
        return (new SotsbTraining(ds), recalc);
    }

    private static void SetXp(byte[] r, int v)
    {
        r[0x12C] = (byte)v; r[0x12D] = (byte)(v >> 8); r[0x12E] = (byte)(v >> 16); r[0x12F] = (byte)(v >> 24);
    }

    private static int Xp(byte[] r) => r[0x12C] | r[0x12D] << 8 | r[0x12E] << 16 | r[0x12F] << 24;

    /// <summary>A human (race 6) of <paramref name="cls"/> at <paramref name="level"/> with every ability 16 and the
    /// experience <paramref name="xp"/>, class-recalculated as SotSB's training does.</summary>
    private static EclCharacter Member(SotsbRecalc recalc, int cls, int level, int xp)
    {
        var c = new EclCharacter(null, EclCharacter.SotsbRecordSize, CreatureLayout.Sotsb) { Name = "TESTER" };
        var r = c.Record;
        for (int k = 0x10; k <= 0x1B; k++)
            r[k] = 16;
        r[0x6B] = 6;                 // human
        r[0x6C] = (byte)cls;         // single class
        r[0x111 + cls] = (byte)level;
        r[0xEE] = (byte)level;       // the highest level
        r[0x70] = 10;                // max HP
        r[0x1B5] = 10;               // HP
        SetXp(r, xp);
        recalc.Class(c);
        return c;
    }

    [SotsbDataFact]
    public void Level_up_runs_SotSBs_training_to_the_level_the_experience_buys()
    {
        var (tr, recalc) = Program();
        int xp = tr.ExperienceFor(2, 4);                    // a fighter's experience for level 4
        Assert.True(xp > 0);
        var c = Member(recalc, 2, 1, xp);
        Assert.Equal([(2, 2)], SotsbPartyTools.CanRise(c, tr));
        var rng = new Random(7);
        int n = SotsbPartyTools.LevelUp(c, tr, recalc.Class, m => rng.Next(m),
            _ => throw new InvalidOperationException("no spell for a fighter"));
        Assert.Equal(3, n);                                  // 1 → 4, three trainings
        Assert.Equal(4, c.Record[0x111 + 2]);
        Assert.Equal(xp, Xp(c.Record));                      // the hall's cap undone: nothing lost
        Assert.True(c.Record[0x70] > 10 && c.Record[0x70] == c.Record[0x1B5]); // HP rose, the damage kept (none)
        Assert.Empty(SotsbPartyTools.CanRise(c, tr));
        Assert.Equal(0, SotsbPartyTools.LevelUp(c, tr, recalc.Class, _ => 0, _ => 0));

        var hurt = Member(recalc, 2, 1, xp);
        hurt.Record[0x1A6] = 4;                              // not okay: the hall's first test
        Assert.Equal(0, SotsbPartyTools.LevelUp(hurt, tr, recalc.Class, _ => 0, _ => 0));
        Assert.Equal(1, hurt.Record[0x111 + 2]);
    }

    /// <summary>SotSB's own drain bookkeeping: training pays a drained level back one step per class raised (0xF0 / 0xF1,
    /// sotsb-town.md §8 step 6); the tool's level-up does the same, as the hall.</summary>
    [SotsbDataFact]
    public void Level_up_pays_a_pending_drain_as_the_hall()
    {
        var (tr, recalc) = Program();
        var c = Member(recalc, 2, 2, tr.ExperienceFor(2, 3));
        c.Record[0xF0] = 2;
        c.Record[0xF1] = 8;
        Assert.Equal(1, SotsbPartyTools.LevelUp(c, tr, recalc.Class, _ => 0, _ => 0));
        Assert.Equal(1, c.Record[0xF0]);
        Assert.Equal(4, c.Record[0xF1]);                     // 8 − 8 / 2
    }

    [SotsbDataFact]
    public void A_new_magic_user_level_offers_SotSBs_learn_list()
    {
        var (tr, recalc) = Program();
        var c = Member(recalc, 5, 1, tr.ExperienceFor(5, 2));
        IReadOnlyList<int>? offered = null;
        int n = SotsbPartyTools.LevelUp(c, tr, recalc.Class, _ => 0, list => { offered = list; return list[^1]; });
        Assert.Equal(1, n);
        Assert.NotNull(offered);
        Assert.Equal(tr.Learnable(Member(recalc, 5, 2, 0).Record).Count > 0, offered!.Count > 0);
        Assert.Equal(1, c.Record[0x70 + offered[^1]]);
    }

    /// <summary>Where SotSB's experience table ends for each class: the cell after the last level is −1, so the training's
    /// own test (<c>next &gt; 0</c>) stops there (the bytes further on are other data, some above 0, which the tool never
    /// reads: <see cref="SotsbPartyTools.LastLevel"/>); printed as s138 did for Curse.</summary>
    [SotsbDataFact]
    public void No_class_rises_past_the_experience_tables_last_level()
    {
        var (tr, recalc) = Program();
        for (int cls = 0; cls < 7; cls++)
        {
            var cells = Enumerable.Range(0, 46).Select(l => tr.ExperienceFor(cls, l)).ToList();
            int last = SotsbPartyTools.LastLevel(tr, cls);
            output.WriteLine($"class {cls}: last level {last}, cells 2..{last}: {string.Join(" ", cells.Skip(2).Take(last - 1))}; "
                + $"after it: {string.Join(" ", cells.Skip(last + 1).Take(4))}");
            Assert.True(cells[last + 1] <= 0);              // the druid (class 1): no table at all, so last level 1
            var c = Member(recalc, cls, last, int.MaxValue / 2);
            Assert.Equal(0, SotsbPartyTools.Trainable(c, tr));
            Assert.Equal(0, SotsbPartyTools.LevelUp(c, tr, recalc.Class, _ => 0, l => l[0]));
        }
    }

    [SotsbDataFact]
    public void Race_hack_makes_SotSBs_demi_humans_human_6()
    {
        var (_, recalc) = Program();
        var elf = Member(recalc, 2, 1, 0);
        elf.Record[0x6B] = 1;                                // elf
        var human = Member(recalc, 2, 1, 0);
        var party = new EclParty();
        party.Members.Add(elf);
        party.Members.Add(human);
        var store = new RaceHackStore();
        Assert.Equal(1, store.Hack(party));
        Assert.Equal(6, elf.Record[0x6B]);
        Assert.Equal(6, human.Record[0x6B]);                 // a human stays one (not PoR's 7)
        Assert.Equal(1, store.Restore(party));
        Assert.Equal(1, elf.Record[0x6B]);
    }

    [SotsbDataFact]
    public void Auto_ammo_tops_up_SotSBs_arrows_bolts_and_darts_with_its_recalculation()
    {
        var (_, recalc) = Program();
        var c = Member(recalc, 2, 1, 0);
        byte[] Item(byte type, byte count, sbyte plus)
        {
            var it = new byte[0x43];
            it[0x2E] = type;
            it[0x39] = count;
            it[0x32] = (byte)plus;
            it[0x37] = 1;
            return it;
        }
        c.Items.Add(Item(0x1E, 3, 1));                       // arrows +1 (the highest plus set here: 1)
        c.Items.Add(Item(0x0C, 2, 0));                       // bolts
        c.Items.Add(Item(0x05, 1, 0));                       // darts
        c.Items.Add(Item(0x49, 1, 0));                       // PoR's arrow type: not SotSB's ammunition
        c.Items.Add(Item(0x1E, 4, 2));                       // arrows +2: above the plus
        var plain = new EclParty();
        var c0 = Member(recalc, 2, 1, 0);
        foreach (var it in c.Items) c0.Items.Add((byte[])it.Clone());
        plain.Members.Add(c0);
        new PartyWatch().Tick(plain, false, new ClientSettings { AutoAmmoAmount = 50 }, _ => { }); // default plus 0
        Assert.Equal([3, 50, 50, 1, 4], c0.Items.Select(i => (int)i[0x39])); // +1 arrows left alone since s207
        var party = new EclParty();
        party.Members.Add(c);
        int recalcs = 0;
        var watch = new PartyWatch();
        watch.Tick(party, false, new ClientSettings { AutoAmmoAmount = 50, AutoAmmoMaxPlus = 1 }, _ => recalcs++); // one maximum since s207
        Assert.Equal(3, watch.ToppedUp);
        Assert.Equal([50, 50, 50, 1, 4], c.Items.Select(i => (int)i[0x39]));
        Assert.Equal(1, recalcs);                            // SotSB's tpov_0151:2141, not PoR's weight word
    }

    [SotsbDataFact]
    public void The_page_on_SotSB_lists_SotSBs_tools_and_runs_them()
    {
        var (tr, recalc) = Program();
        var c = Member(recalc, 2, 1, tr.ExperienceFor(2, 3));
        c.Record[0x1B5] = 3;                                 // hurt: 3 of 10
        var party = new EclParty();
        party.Members.Add(c);
        var s = new ClientSettings
        {
            ToolLevelUp = true, ToolFixStats = true, ToolEncampFix = true, ToolFixDrain = true, ToolClassConversion = true,
            ToolInventoryCopy = true, ToolRaceHack = true,
        };
        int recalcs = 0, classRecalcs = 0;
        var screen = new PartyToolsScreen(TestFont(), new Host(), new PartyToolsContext
        {
            Party = () => party,
            Settings = s,
            Sotsb = true,
            SotsbHall = tr,
            Recalculate = _ => recalcs++,
            ClassRecalc = m => { classRecalcs++; recalc.Class(m); },
            Effects = p => new EffectHandlers(_ => 0) { Sotsb = true, List = () => p.Members },
        });
        Assert.Equal(["LEVEL UP", "FIX STATS (THE PARTY)", "ENCAMP-FIX (THE PARTY)", "RACE HACK (THE PARTY)",
            "INVENTORY COPY", "BACK"], screen.RowLabels);    // no FIX DRAIN (no Restoration), no CLASS CONVERSION
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.Confirm);             // LEVEL UP → the member list
        Assert.StartsWith("TESTER", screen.SelectedLabel);
        Assert.Contains("L1 ", screen.SelectedLabel);         // seven class levels: not the old level after them
        Press(screen, input, GameAction.Confirm);             // TESTER
        Assert.Equal(3, c.Record[0x111 + 2]);
        Assert.Equal("TESTER TRAINED 2 TIMES.", screen.Note);
        Assert.Equal(1, recalcs);                              // SotSB's stat recalculation after the tool
        int classAfterLevelUp = classRecalcs;
        Assert.Equal(2, classAfterLevelUp);                    // the training's own tpov_0164:0366, once per level
        Press(screen, input, GameAction.MenuDown);
        Assert.Equal("FIX STATS (THE PARTY)", screen.SelectedLabel);
        Press(screen, input, GameAction.Confirm);
        Assert.Equal(classAfterLevelUp + 1, classRecalcs);
        Press(screen, input, GameAction.MenuDown);
        int missing = c.Record[0x70] - c.Record[0x1B5];      // the level-up kept the damage (7)
        Assert.Equal(7, missing);
        Press(screen, input, GameAction.Confirm);             // ENCAMP-FIX: SotSB's heal tpov_0145:21bf, one point at a time
        Assert.Equal(c.Record[0x70], c.Record[0x1B5]);
        Assert.Equal("7 HP HEALED.", screen.Note);
    }

    /// <summary>The running game's context (<see cref="PartyToolsContext.For"/>) on the shipped save A: SotSB's routines
    /// wired (no PoR hall tables, no spells for FIX DRAIN), FIX STATS and ENCAMP-FIX leave the loaded party as the loader
    /// left it (it ran the same recalculations; everyone is at full HP) with no VM diagnostic; the learn page's names are
    /// SotSB's (DS:348B + 35·id).</summary>
    [SotsbDataFact]
    public void The_running_games_context_on_save_A_wires_SotSBs_routines()
    {
        var dir = Dir()!;
        var content = new SotsbGameDirectory(dir);
        PorGame? game = null;
        using var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => game!.Memory)
        {
            Resources = ClientResources.Load(content),
            Game = () => game,
        };
        var who = new PorPlayer(player, player, player, player, QuickFight: true);
        game = PorGame.LoadSotsbSave(content, PorViewArt.Load(content), Path.Combine(dir, "SAVGAMA.DAT"), who, 1);
        var (tr, recalc) = Program();
        var s = new ClientSettings { ToolLevelUp = true, ToolFixStats = true, ToolEncampFix = true, ToolFixDrain = true };
        var x = PartyToolsContext.For(player, s, new RaceHackStore(), null, tr);
        Assert.True(x.Sotsb);
        Assert.Same(tr, x.SotsbHall);
        Assert.Null(x.Training);                              // PoR's hall tables never touch a SotSB record
        Assert.Null(x.Spells);
        Assert.NotNull(x.ClassRecalc);
        Assert.NotNull(x.Recalculate);
        var party = game.Memory.Party;
        Assert.NotEmpty(party.Members);
        var before = party.Members.Select(m => m.Record.ToArray()).ToList();
        int diagnostics = game.Vm.Diagnostics.Count;
        var screen = new PartyToolsScreen(TestFont(), new Host(), x);
        Assert.Equal(["LEVEL UP", "FIX STATS (THE PARTY)", "ENCAMP-FIX (THE PARTY)", "BACK"], screen.RowLabels);
        var input = new ActionInput(InputBindings.Defaults());
        Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.Confirm);             // FIX STATS
        Press(screen, input, GameAction.MenuDown);
        Press(screen, input, GameAction.Confirm);             // ENCAMP-FIX
        Assert.Equal("0 HP HEALED.", screen.Note);
        Assert.Equal(diagnostics, game.Vm.Diagnostics.Count);
        for (int i = 0; i < before.Count; i++)
            Assert.Equal(before[i], party.Members[i].Record);
        // the learn page's names: SotSB's spell names for the ids its learn list gives
        var ds = SotsbProgram.StartMenuSegment(content)!;
        var list = tr.Learnable(Member(recalc, 5, 2, 0).Record);
        Assert.NotEmpty(list);
        foreach (int id in list)
        {
            string expected = System.Text.Encoding.Latin1.GetString(ds, 0x348B + 35 * id + 1, ds[0x348B + 35 * id]);
            output.WriteLine($"{id}: {x.SpellName(id)} / {expected}");
            Assert.Equal(expected.Trim(), x.SpellName(id)?.Trim(), ignoreCase: true); // not PoR's 56 names
        }
    }

    /// <summary>AUTO-IDENTIFY, QUICK OFF AFTER FIGHTS and SORT ITEMS on SotSB's layout (hide mask +0x35, Quick 0x1A9, NPC
    /// 0xFF, status 0x1A6; SotSB's ITEMS slots).</summary>
    [SotsbDataFact]
    public void Item_cheats_work_on_SotSBs_record()
    {
        var (_, recalc) = Program();
        var c = Member(recalc, 2, 1, 0);
        var npc = Member(recalc, 2, 1, 0);
        npc.Record[0xFF] = 0x80;                             // an NPC keeps Quick (the program's party-to-manual)
        c.Record[0x1A9] = 1;
        npc.Record[0x1A9] = 1;
        var party = new EclParty();
        party.Members.Add(c);
        party.Members.Add(npc);
        Assert.Equal(1, PartyTools.QuickOff(party.Members));
        Assert.Equal(0, c.Record[0x1A9]);
        Assert.Equal(1, npc.Record[0x1A9]);

        var hidden = new byte[0x43];
        hidden[0x2E] = SotsbRecalc.ArrowType;
        hidden[0x35] = 3;
        c.Items.Add(hidden);
        Assert.Equal(1, PartyTools.IdentifyAll(c));
        Assert.Equal(0, hidden[0x35]);

        var types = recalc.Items;
        int armour = Enumerable.Range(1, 127).First(t => types[t, BaseItemTable.Slot] == 1);
        int weapon = Enumerable.Range(1, 127).First(t => types[t, BaseItemTable.Slot] == 0);
        var a = new byte[0x43];
        a[0x2E] = (byte)armour;
        var w = new byte[0x43];
        w[0x2E] = (byte)weapon;
        c.Items.Clear();
        c.Items.AddRange([a, w]);
        Assert.True(PartyTools.SortItems(c, types));         // by SotSB's ITEMS slot: the weapon first
        Assert.Same(w, c.Items[0]);
    }

    private static TextFont TestFont() => new(new byte[177 * 8]);
}
