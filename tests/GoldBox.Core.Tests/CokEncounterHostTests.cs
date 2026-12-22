using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's encounter opcodes reach CoK's bodies through the live host chain (s220 lane X): every vector of every shipped
/// CoK block runs on an <see cref="EncounterHost"/> over the game folder's MON/ITEM blocks (as <c>PorGame</c> builds it), and
/// LOADMON builds 0x199-byte CoK records (<c>tpov_004e:0437</c> → <c>tpov_009e:161b</c>), CLRMON clears the undead count
/// DS:8859 (<c>tpov_003e:12fe</c>), TREASURE runs <see cref="CokEclTreasure"/> (<c>tpov_003e:1d21</c>).
/// </summary>
public class CokEncounterHostTests(ITestOutputHelper output)
{
    private static readonly EclProfile K = EclProfiles.Cok12;

    /// <summary>The game folder's MON and ITEM blocks, with a log of the blocks asked for.</summary>
    private sealed class Counting(IEncounterData inner) : IEncounterData
    {
        public List<(int Disk, int Id)> Monsters { get; } = [];
        public List<(int Disk, int Id)> ItemLists { get; } = [];
        public MonsterData? Monster(int disk, int id) { Monsters.Add((disk, id)); return inner.Monster(disk, id); }
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) { ItemLists.Add((disk, id)); return inner.ItemList(disk, id); }
    }

    /// <summary>Stops at the fight: CoK's after-combat is A_cok_fight_that_ends_runs_coks_after_combat_share's (this
    /// test walks every vector).</summary>
    private sealed class StopAtFight : ICombatRunner
    {
        public void Fight(EncounterState state) => throw new EclAwaitingInput("fight");
        public void Loot(EncounterState state, AfterCombatOutcome outcome) { }
        public void PartyDestroyed(EncounterState state) { }
        public void Shop(EncounterState state) { }
        public void Temple(EncounterState state) { }
    }

    private sealed record Run(EncounterHost Host, Counting Data, EclRunResult Result, ListTraceSink Trace, List<byte> MadeTypes, List<string> Diagnostics);

    private static IEnumerable<(int Disk, int Block, int Vector, Run Run)> EveryVector()
    {
        var dir = CokData.Open();
        var source = new SotsbVmTests.AnyDisk(dir);
        foreach (var (disk, file) in dir.EclFiles())
            foreach (var e in file.Entries)
                for (int v = 0; v < K.VectorCount; v++)
                {
                    var memory = new EclMemory(profile: K);
                    CokProfileTests.ApplyShippedSave(memory, CokData.Dir!);
                    memory.Disk = (byte)disk;
                    var data = new Counting(new PorEncounterData(dir));
                    var host = new EncounterHost(memory, new ScriptedEclHost(), new ScriptedEncounterUi(), new StopAtFight(), data);
                    var made = new List<byte>();
                    host.CokItemMaker = (type, _) => { made.Add(type); return new byte[CokEclTreasure.ItemSize]; };
                    var trace = new ListTraceSink();
                    var vm = new EclVm(memory, host) { Scripts = source, Trace = trace };
                    host.CurrentBlock = () => vm.CurrentScript;
                    vm.LoadScript(e.Id, disk);
                    var r = vm.RunVector(v, 5000);
                    yield return (disk, e.Id, v, new Run(host, data, r, trace, made, [.. host.Diagnostics, .. vm.Diagnostics]));
                }
    }

    [CokFact]
    public void Loadmon_and_treasure_of_the_shipped_blocks_run_the_cok_bodies()
    {
        int loads = 0, cokRecords = 0;
        var otherRecords = new List<string>();
        foreach (var (disk, block, vector, run) in EveryVector())
        {
            if (run.Data.Monsters.Count > 0)
                loads++;
            foreach (var m in run.Host.State.Monsters)
            {
                if (m.Record.Length == CokEclMonsters.RecordSize && m.Layout == CreatureLayout.Cok)
                    cokRecords++;
                else
                    otherRecords.Add($"ECL{disk} block {block} vector {vector}: a {m.Record.Length}-byte record");
            }
        }
        output.WriteLine($"vectors with LOADMON {loads}, CoK records {cokRecords}");
        Assert.True(loads > 0, "no shipped vector reached LOADMON");
        Assert.True(cokRecords > 0, "LOADMON made no CoK record");
        Assert.Empty(otherRecords);
    }

    /// <summary>
    /// Every TREASURE the shipped blocks hold (static walk), run from its own address on the live host: the money words
    /// land in the encounter state, and a random item (its count byte 0x80 and up) goes through CoK's type roll to the
    /// item maker seam (<c>tpov_00b3:1039</c>, not ported: <see cref="EncounterHost.CokItemMaker"/>), a fixed list through
    /// the ITEM block of the current disk. None runs PoR's treasure maker (its random item table is not asked for).
    /// </summary>
    [CokFact]
    public void Every_shipped_treasure_runs_cok_treasure_on_the_encounter_host()
    {
        var dir = CokData.Open();
        var source = new SotsbVmTests.AnyDisk(dir);
        int runs = 0, random = 0, fixedLists = 0;
        foreach (var (disk, file) in dir.EclFiles())
            foreach (var e in file.Entries)
            {
                var an = new EclAnalysis(file.Decode(e), K);
                foreach (var ins in an.Instructions.Values.Where(i => i.Op == (byte)EclOpcodes.Treasure).OrderBy(i => i.Offset))
                {
                    var memory = new EclMemory(profile: K);
                    CokProfileTests.ApplyShippedSave(memory, CokData.Dir!);
                    memory.Disk = (byte)disk;
                    var data = new Counting(new PorEncounterData(dir));
                    var host = new EncounterHost(memory, new ScriptedEclHost(), new ScriptedEncounterUi(), new StopAtFight(), data);
                    var made = new List<byte>();
                    host.CokItemMaker = (type, _) => { made.Add(type); return new byte[CokEclTreasure.ItemSize]; };
                    var trace = new ListTraceSink();
                    var vm = new EclVm(memory, host) { Scripts = source, Trace = trace };
                    host.CurrentBlock = () => vm.CurrentScript;
                    vm.LoadScript(e.Id, disk);
                    vm.RunFrom(ins.Address, 1);
                    var step = Assert.Single(trace.Steps);
                    Assert.Equal((byte)EclOpcodes.Treasure, step.Op);
                    runs++;
                    if (made.Count > 0)
                    {
                        random++;
                        Assert.All(made, t => Assert.True(t is >= 1 and <= 38, $"type {t}"));
                        Assert.Equal(made.Count, host.State.TreasureItems.Count);
                    }
                    if (data.ItemLists.Count > 0)
                    {
                        fixedLists++;
                        Assert.All(data.ItemLists, l => Assert.Equal(disk, l.Disk));
                    }
                    output.WriteLine($"ECL{disk} block {e.Id} ${ins.Address:X4}: items {host.State.TreasureItems.Count}, made [{string.Join(",", made)}], "
                        + $"ITEM blocks [{string.Join(",", data.ItemLists.Select(l => l.Id))}], money [{string.Join(",", host.State.Money)}]");
                }
            }
        output.WriteLine($"TREASURE runs {runs}, random {random}, fixed lists {fixedLists}");
        Assert.Equal(49, runs); // every TREASURE of the 22 shipped blocks
        Assert.Equal(7, random);
        Assert.Equal(34, fixedLists);
        Assert.True(random > 0, "no random item reached CoK's item maker seam");
        Assert.True(fixedLists > 0, "no item list read from the ITEM block");
    }

    /// <summary>
    /// Script block 80 at $8869 as shipped, the flight from the minotaurs: CHKPARTY [$7D1B], a compare of the slowest
    /// member's movement with 12, then "you avoid them" ($8886) or "not fast enough" ($88A5). The party is the shipped
    /// one (its +0x198 as the recalculation leaves it, CokRecalcTests), the movement then set. The program writes no
    /// answer, so its compare reads the menu's 1 and the flight always fails (original bug, fixed).
    /// </summary>
    [CokTheory]
    [InlineData(12, true, 0x8886)]
    [InlineData(11, true, 0x88A5)]
    [InlineData(12, false, 0x88A5)]
    public void The_flight_from_the_minotaurs_asks_the_slowest_members_movement(int slowest, bool corrected, int branch)
    {
        var dir = CokData.Open();
        var memory = new EclMemory(profile: K);
        CokProfileTests.ApplyShippedSave(memory, CokData.Dir!);
        memory.Disk = 3;
        var party = new EclParty();
        for (int i = 1; i <= 6; i++)
        {
            var c = new EclCharacter(File.ReadAllBytes(dir.Find($"CHRDATA{i}.SAV")!), 0x199, CreatureLayout.Cok);
            Assert.InRange(c[0x198], 1, 15); // a real movement outside a fight
            c[0x198] = (byte)(i == 4 ? slowest : 15);
            party.Members.Add(c);
        }
        memory.Party = party;
        var trace = new ListTraceSink();
        var host = new EncounterHost(memory, new ScriptedEclHost(), new ScriptedEncounterUi(), new StopAtFight(), new PorEncounterData(dir));
        var vm = new EclVm(memory, host) { Scripts = new SotsbVmTests.AnyDisk(dir), Trace = trace };
        vm.CokRules.MovementSelectorFixed = corrected;
        vm.LoadScript(80, 3);
        memory.Write(0x7F79, 1); // FLEE, the menu's answer
        vm.RunFrom(0x8869, 4);
        var last = trace.Steps[^1];
        Assert.Equal(branch, last.Op == (byte)EclOpcodes.Goto ? 0x88A5 : last.Pc);
    }

    /// <summary>One MON block: an undead record (+0xDA 1) as block 7, a living one as block 8.</summary>
    private sealed class TwoMonsters : IEncounterData
    {
        public MonsterData? Monster(int disk, int id)
        {
            if (id is not (7 or 8))
                return null;
            var r = new byte[CokEclMonsters.RecordSize];
            r[CokEclMonsters.Undead] = (byte)(id == 7 ? 1 : 0);
            r[0x197] = r[0x62] = 30;
            return new MonsterData(r, [], []);
        }
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
    }

    /// <summary>
    /// The CoK profile's LOADMON and CLRMON through the host itself (what EclVm calls): the undead count DS:8859 counts
    /// a LOADMON whose record has +0xDA set (once per LOADMON, not per copy), and CLRMON clears it with the list.
    /// </summary>
    [Fact]
    public void Host_loadmon_counts_undead_and_clrmon_clears_the_count()
    {
        var memory = new EclMemory(profile: K);
        var host = new EncounterHost(memory, new ScriptedEclHost(), new ScriptedEncounterUi(), new StopAtFight(), new TwoMonsters());
        host.LoadMonster(7, 3, 0);
        host.LoadMonster(8, 2, 0);
        Assert.Equal(5, host.State.MonsterCount);
        Assert.All(host.State.Monsters, m => Assert.Same(CreatureLayout.Cok, m.Layout));
        Assert.Equal(1, host.CokMonsters.UndeadCount);
        host.LoadMonster(7, 1, 0);
        Assert.Equal(2, host.CokMonsters.UndeadCount);
        host.ClearMonsters();
        Assert.Equal(0, host.State.MonsterCount); // the shared CLRMON resets the count (the records stay, as DS:5D96)
        Assert.Equal(0, host.CokMonsters.UndeadCount);
    }

    /// <summary>Kills every loaded monster in the fight and records what the loot step received.</summary>
    private sealed class KillAll : ICombatRunner
    {
        public AfterCombatOutcome? Looted;
        public bool Destroyed;
        public void Fight(EncounterState state)
        {
            foreach (var m in state.Monsters)
            {
                m[CombatRules.Hostile] = 1;
                m[CombatRules.Status] = (byte)CreatureStatus.Dead;
            }
        }
        public void Loot(EncounterState state, AfterCombatOutcome outcome) => Looted = outcome;
        public void PartyDestroyed(EncounterState state) => Destroyed = true;
        public void Shop(EncounterState state) { }
        public void Temple(EncounterState state) { }
    }

    /// <summary>
    /// A CoK fight that ends runs CoK's after-combat step on the host (tpov_0047:1968, Curse's shape): the share
    /// tpov_0047:0037 takes the slain monsters' seven coin words at +0xEB into the pool (PoR's share read a money field
    /// the CoK record does not map and threw), and the loot step gets Curse's summary line.
    /// </summary>
    [Fact]
    public void A_cok_fight_that_ends_runs_coks_after_combat_share()
    {
        var memory = new EclMemory(profile: K) { Party = new EclParty { CurrentIndex = 0 } };
        var member = new EclCharacter(new byte[CokEclMonsters.RecordSize], CokEclMonsters.RecordSize, CreatureLayout.Cok);
        member[CombatRules.Status] = (byte)CreatureStatus.Okay;
        member[CombatRules.InPlay] = 1;
        memory.Party.Members.Add(member);
        EncounterHost.WriteCell(memory, AfterCombat.PartySize, 1);
        var runner = new KillAll();
        var sound = new GoldBox.Core.Sound.SoundLog();
        var host = new EncounterHost(memory, new ScriptedEclHost(), new ScriptedEncounterUi(), runner, new TwoMonsters()) { Sound = sound };
        host.LoadMonster(8, 2, 0);
        foreach (var m in host.State.Monsters)
            m.SetWord(AfterCombat.CokCoins, 50); // 50 silver each
        host.Combat();
        // COMBAT tpov_003e:191c stops and restores the sound timer around its unit loads (sound.md section 13.5)
        Assert.Contains("load(", sound.Calls);
        Assert.Equal(sound.Calls.Count(c => c == "load("), sound.Calls.Count(c => c == "load)"));
        Assert.False(runner.Destroyed);
        var outcome = Assert.IsType<AfterCombatOutcome>(runner.Looted);
        Assert.True(outcome.Won);
        Assert.NotNull(outcome.Summary);
        Assert.Equal(100u, host.State.Money[0]);
    }

    /// <summary>
    /// tpov_0047:185f on the live host: an item held away in the fight (DS:609E, <see cref="EncounterState.CokHeldItems"/>)
    /// goes back to its owner through the carry check tpov_00a8:32b0 the host binds (<see cref="AfterCombat.CokCanCarry"/>
    /// = <see cref="CokShop.CanCarry(EclCharacter, byte[], Action{EclCharacter})"/>, EncounterHost.AfterCombatStepCotab):
    /// one that fits is appended with +0x2A..+0x2D cleared, one heavier than the limit (allowance + 1500) is lost.
    /// </summary>
    [Fact]
    public void A_cok_fight_that_ends_returns_held_items_that_fit_and_loses_the_rest()
    {
        var memory = new EclMemory(profile: K) { Party = new EclParty { CurrentIndex = 0 } };
        var member = new EclCharacter(new byte[CokEclMonsters.RecordSize], CokEclMonsters.RecordSize, CreatureLayout.Cok);
        member[CombatRules.Status] = (byte)CreatureStatus.Okay;
        member[CombatRules.InPlay] = 1;
        memory.Party.Members.Add(member);
        EncounterHost.WriteCell(memory, AfterCombat.PartySize, 1);
        var runner = new KillAll();
        var host = new EncounterHost(memory, new ScriptedEclHost(), new ScriptedEncounterUi(), runner, new TwoMonsters());
        host.LoadMonster(8, 2, 0);
        int limit = Carrying.StrengthAllowance(member) + 1500;
        Assert.InRange(limit, 2, 0x7FFF);
        byte[] Item(int weight, byte tag)
        {
            var it = new byte[GoldBox.Data.Module.Cok.CokSaveGame.ItemFileRecordSize];
            BitConverter.GetBytes((ushort)weight).CopyTo(it, 0x37);
            it[0x2A] = it[0x2B] = it[0x2C] = it[0x2D] = 0xEE; // the held-away bytes
            it[0x10] = tag;
            return it;
        }
        host.State.CokHeldItems.Add((member, Item(1, 1)));
        host.State.CokHeldItems.Add((member, Item(limit + 1, 2)));
        host.Combat();
        Assert.Empty(host.State.CokHeldItems);
        var back = Assert.Single(member.Items);
        Assert.Equal(1, back[0x10]);
        Assert.Equal(0, back[0x2A] | back[0x2B] | back[0x2C] | back[0x2D]);
    }

    /// <summary>The CoK VM's effect engine is CoK's (handler table DS:6B94 on Curse's engine), and DAMAGE's to-hit and
    /// save run its dispatcher tpov_00db:057c (CokRollTrigger) without a game binding one.</summary>
    [Fact]
    public void A_cok_vm_binds_its_roll_trigger_to_coks_dispatcher()
    {
        var memory = new EclMemory(profile: K);
        var vm = new EclVm(memory, new ScriptedEclHost());
        Assert.True(vm.Effects.Cok);
        Assert.True(vm.Effects.Cotab);
        Assert.NotNull(vm.CokRollTrigger);
        var m = new EclCharacter(new byte[CokEclMonsters.RecordSize], CokEclMonsters.RecordSize, CreatureLayout.Cok);
        Assert.Equal(17, vm.CokRollTrigger!(m, 16, 17)); // no effects: the roll stays
        Assert.False(new EclVm(new EclMemory(profile: EclProfiles.Cotab13), new ScriptedEclHost()).Effects.Cok);
    }

    /// <summary>
    /// CoK's CALL $2E10 (tpov_003e:329b, read s222): with no redraw flag up nothing is drawn; with the picture flag DS:884A
    /// up (outdoors: $4BE6 and $4C38 are 0) DS:8830-8831 are zeroed, DS:713A := 1, the view redraw tpov_0102:00ba draws
    /// the big picture and clears DS:713A, and the five flags are cleared (SotSB's $2DCB body, no DS:47FB test).
    /// </summary>
    [Fact]
    public void Cok_call_2E10_redraws_the_view_when_a_flag_is_up()
    {
        var memory = new EclMemory(profile: K);
        var ui = new ScriptedEncounterUi();
        var host = new EncounterHost(memory, new ScriptedEclHost(), ui, new KillAll(), new TwoMonsters());
        host.Call(0x2E10);
        Assert.DoesNotContain("ViewRedrawn", ui.Calls);

        memory.PictureShown = true;
        memory.CloseUpUp = true;
        memory.ViewRedrawFlags = ViewRedraw.Position;
        Assert.False(memory.FilesLoadedSinceSwitch); // CoK has no DS:47FB test
        host.Call(0x2E10);
        Assert.Contains("RestoreView", ui.Calls);
        Assert.Contains("ViewRedrawn", ui.Calls);
        Assert.False(memory.PictureShown);
        Assert.False(memory.CloseUpUp);
        Assert.False(memory.BigPictureRedraw);
        Assert.Equal(ViewRedraw.None, memory.ViewRedrawFlags);
    }

    /// <summary>
    /// CoK's COMBAT tpov_003e:191c's fight branch: DS:4B4E := 0 first, outdoors the overland's big picture 0x79 loaded
    /// after the fight (tpov_0105:07ed), and DS:4B49 := 3 outdoors ($4BE6 = 0), else 4.
    /// </summary>
    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 4)]
    public void A_cok_fight_ends_in_coks_game_mode_and_loads_the_overland_picture(ushort viewFlag, byte mode)
    {
        var memory = new EclMemory(profile: K) { Party = new EclParty { CurrentIndex = 0 } };
        var member = new EclCharacter(new byte[CokEclMonsters.RecordSize], CokEclMonsters.RecordSize, CreatureLayout.Cok);
        member[CombatRules.Status] = (byte)CreatureStatus.Okay;
        member[CombatRules.InPlay] = 1;
        memory.Party.Members.Add(member);
        EncounterHost.WriteCell(memory, AfterCombat.PartySize, 1);
        memory.Write(K.Cells.ViewFlag, viewFlag);
        memory.BigPictureCovers = true;
        var host = new EncounterHost(memory, new ScriptedEclHost(), new ScriptedEncounterUi(), new KillAll(), new TwoMonsters());
        host.LoadMonster(8, 2, 0);
        host.Combat();
        Assert.Equal(mode, memory.GameMode);
        Assert.False(memory.BigPictureCovers);
        Assert.Equal(viewFlag == 0 ? 0x79 : 0xFF, memory.BigPicture);
    }

    /// <summary>
    /// CoK's CALL tpov_003e:329b knows $2E10, $B203, $C01E, $C018 and $6803 only: PoR's redraw $2C90 and SotSB's mirror
    /// duel $8000 / solo fight $8001 do nothing.
    /// </summary>
    [Theory]
    [InlineData(0x2C90)]
    [InlineData(0x8000)]
    [InlineData(0x8001)]
    public void Cok_call_ignores_the_other_games_ids(ushort id)
    {
        var memory = new EclMemory(profile: K) { PictureShown = true, ViewRedrawFlags = ViewRedraw.Position };
        var ui = new ScriptedEncounterUi();
        new EncounterHost(memory, new ScriptedEclHost(), ui, new KillAll(), new TwoMonsters()).Call(id);
        Assert.Empty(ui.Calls);
        Assert.True(memory.PictureShown);
        Assert.Equal(ViewRedraw.Position, memory.ViewRedrawFlags);
    }

    /// <summary>
    /// CoK's ENCMENU tpov_003e:23e5: the window is cleared in 3D only, and the menu animates in 3D unless the loaded set
    /// (DS:6E00) is 9, where Curse tests 80. The encounter draw tpov_004e:0575 loads the sprite's set in 3D, over the id a
    /// PICTURE before it left (9 here); outdoors it loads nothing.
    /// </summary>
    [Theory]
    [InlineData(1, 8, "")]
    [InlineData(1, 0x50, "")]
    [InlineData(1, 9, " clear=True animate=False")]
    [InlineData(0, 8, " clear=False animate=False")]
    public void Cok_encounter_menu_holds_picture_9_still(ushort viewFlag, byte sprite, string look)
    {
        var memory = new EclMemory(profile: K) { Party = new EclParty() };
        memory.Write(K.Cells.ViewFlag, viewFlag);
        memory.LoadedPicture = 9;
        var ui = new ScriptedEncounterUi();
        var host = new EncounterHost(memory, new ScriptedEclHost(), ui, new KillAll(), new TwoMonsters());
        host.EncounterMenu(new EclEncounterMenu(sprite, 0, 0x3A, F, new ushort[5], ["A", "B", "C"], 9, 9));
        string call = Assert.Single(ui.Calls, c => c.StartsWith("EncounterMenu", StringComparison.Ordinal));
        if (look.Length == 0)
            Assert.DoesNotContain("clear=", call);
        else
            Assert.EndsWith(look, call);
        Assert.Equal(viewFlag == 0 ? 9 : sprite, memory.LoadedPicture);
        Assert.Equal(viewFlag != 0, memory.EncounterSpriteUp);
    }

    /// <summary>The fight's top level tpov_0058:0172 ends with DS:4B59 := 1: the after-combat texts type out.</summary>
    [Fact]
    public void Coks_after_combat_texts_type_out()
    {
        var memory = new EclMemory(profile: K) { Party = new EclParty(), TypesText = true };
        memory.Write(K.Cells.ViewFlag, 1);
        var runner = new TypingRunner(memory);
        var host = new EncounterHost(memory, new ScriptedEclHost(), new ScriptedEncounterUi(), runner, new TwoMonsters());
        host.LoadMonster(8, 2, 0);
        host.Combat();
        Assert.True(runner.TypedAfter);
    }

    /// <summary>
    /// CoK's COMBAT tpov_003e:191c without monsters: area word 0x6D8 = 1 opens the shop (tested first), 0x5C4 = 1 the
    /// temple, each cleared as it is used; with neither, the after-combat step alone.
    /// </summary>
    [Theory]
    [InlineData(1, 1, "shop", 0, 1)]
    [InlineData(0, 1, "temple", 0, 0)]
    [InlineData(2, 1, "temple", 2, 0)]
    [InlineData(0, 0, "after", 0, 0)]
    public void Coks_combat_without_monsters_opens_the_venue(ushort shop, ushort temple, string opened, ushort shopAfter, ushort templeAfter)
    {
        const ushort shopCell = 0x6E6C, templeCell = 0x6DE2; // PoR's cells: area words 0x6D8 / 0x5C4
        var memory = new EclMemory(profile: K) { Party = new EclParty() };
        memory.Write(K.Cells.ViewFlag, 1);
        EncounterHost.WriteCell(memory, shopCell, shop);
        EncounterHost.WriteCell(memory, templeCell, temple);
        var runner = new VenueRunner();
        new EncounterHost(memory, new ScriptedEclHost(), new ScriptedEncounterUi(), runner, new TwoMonsters()).Combat();
        Assert.Equal(opened, runner.Opened);
        Assert.Equal(shopAfter, EncounterHost.ReadCell(memory, shopCell));
        Assert.Equal(templeAfter, EncounterHost.ReadCell(memory, templeCell));
    }

    private sealed class VenueRunner : ICombatRunner
    {
        public string Opened = "";
        public void Fight(EncounterState state) => Opened += "fight";
        public void Loot(EncounterState state, AfterCombatOutcome outcome) => Opened += "after";
        public void PartyDestroyed(EncounterState state) => Opened += "after";
        public void Shop(EncounterState state) => Opened += "shop";
        public void Temple(EncounterState state) => Opened += "temple";
    }

    private sealed class TypingRunner(EclMemory memory) : ICombatRunner
    {
        public bool? TypedAfter;
        public void Fight(EncounterState state) => memory.TypesText = false;
        public void Loot(EncounterState state, AfterCombatOutcome outcome) => TypedAfter = memory.TypesText;
        public void PartyDestroyed(EncounterState state) => TypedAfter = memory.TypesText;
        public void Shop(EncounterState state) { }
        public void Temple(EncounterState state) { }
    }

    private const ushort F = 0x4C40;
}
