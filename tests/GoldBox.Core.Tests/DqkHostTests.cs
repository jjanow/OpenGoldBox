using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>The Dark Queen of Krynn on Pools' rules and host (<see cref="FightKit.Dqk"/>, <see cref="PodGame.IsDqk"/>).</summary>
[Collection("PodHostScreens")]
public sealed class DqkHostTests(ITestOutputHelper output)
{
    private static string Module() => TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (g, o) => DqkImporter.Import(g, o)).Dir;

    private static PodGame Game(PodGameTests.QueuePlayer player, bool folder = false) =>
        new(folder ? new DqkGameDirectory(DqkData.Dir!) : GameModule.OpenContent(Module()), player, 1);

    private static PodGame Saved(PodGameTests.QueuePlayer player)
    {
        var g = Game(player);
        g.LoadOriginal(DqkData.Open().Read("SAVGAMA.QSV")!, _ => null, 'A');
        return g;
    }

    [DqkFact]
    public void Folder_and_module_give_the_same_segment_with_her_tables()
    {
        var a = DqkRules.SegmentOf(new DqkGameDirectory(DqkData.Dir!))!;
        var b = DqkRules.SegmentOf(GameModule.OpenContent(Module()))!;
        Assert.Equal(a, b);
        var program = DqkProgram.Open(DqkData.Open())!;
        foreach (var (start, end) in ((int, int)[])[(0x028C, 0x1CB3), (0x6359, 0x6524)])
            Assert.Equal(program.Ds[start..end].ToArray(), a[start..end]);
        Assert.NotEqual(0, a[PodRecalc.Spells + 16 * 140 + 12] + a[PodRecalc.Spells + 16 * 140 + 10]);
    }

    [DqkFact]
    public void The_stat_recalculation_gives_the_saved_values_back()
    {
        var g = Game(new());
        var recalc = g.Recalc!;
        int members = 0, differ = 0;
        foreach (var c in DqkSave.Read(DqkData.Open().Read("SAVGAMA.QSV")!).Members)
        {
            var before = (byte[])c.Record.Clone();
            recalc.Stat(c, 0);
            for (int i = 0x44; i < before.Length; i++)
                if (before[i] != c.Record[i])
                {
                    output.WriteLine($"{c.Name}: 0x{i:X3} {before[i]:X2} -> {c.Record[i]:X2}");
                    differ++;
                }
            members++;
        }
        Assert.Equal((6, 0), (members, differ));
    }

    /// <summary>A fight of the shipped party against <paramref name="count"/> of monster <paramref name="id"/>, built but not run.</summary>
    private static (PodGame Game, Fight Fight) Build(byte id = 1, byte count = 2)
    {
        var g = Saved(new());
        Fight? made = null;
        var before = PodHostScreens.RunFight;
        PodHostScreens.RunFight = f => { made = f; throw new Built(); };
        try
        {
            Queue(g, id, count);
            Assert.Throws<Built>(() => PodHostScreens.Fight(g));
        }
        finally
        {
            PodHostScreens.RunFight = before;
        }
        return (g, made!);
    }

    private sealed class Built : Exception;

    private static void Queue(PodGame g, byte id, byte count)
    {
        for (int k = 0; k < count; k++)
        {
            var m = g.LoadMonster(id, 1, 8)!;
            g.Memory.Party!.Members.Add(m);
            g.Vm.PodMonsters.Add(m);
        }
    }

    [DqkFact]
    public void Handlers_go_to_Pools_and_to_Death_Knights_routines()
    {
        var (_, f) = Build();
        var fx = (EffectHandlers)f.Effects;
        Assert.True(fx is { Dqk: true, PodRolls: true, Cok: false, Dkk: false });
        var c = f.List[0];
        fx.Cells.Other = null;
        sbyte roll = f.State.AttackRoll;
        fx.CallHandler(1, c, new byte[9], false); // Bless
        Assert.Equal(roll + 1, f.State.AttackRoll);
        f.State.AttackRoll = 0;
        f.Record(c)[CombatRecord.Initiative] = 5;
        fx.CallHandler(130, c, new byte[9], false); // Death Knights' 6: the turn is over
        Assert.Equal(0, f.Record(c)[CombatRecord.Initiative]);
        fx.CallHandler(48, c, new byte[9], false); // empty here, Pools' takes 4 off
        Assert.Equal(0, f.State.AttackRoll);
        Assert.False(fx.Dkk);
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("Dark Queen"));
        fx.CallHandler(165, c, new byte[9], false);
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("not built"));
    }

    /// <summary>0x4FFE2 (133): the burst is drawn on the carrier's square before anybody is hurt; 0x4E5FE (41): a dodge takes one off
    /// the hits made (DS:BCDF).</summary>
    [DqkFact]
    public void The_fire_shadows_burst_and_the_dodged_hit()
    {
        var (_, f) = Build();
        var fx = (EffectHandlers)f.Effects;
        var c = f.List[^1];
        var map = (CombatMap)f.Geometry!;
        PodBurstPicture? shown = null;
        int hp = f.List.Sum(x => x.Hp), then = 0;
        f.State.Burst = p => (shown, then) = (p, f.List.Sum(x => x.Hp));
        fx.CallHandler(133, c, new byte[9], false);
        Assert.NotNull(shown);
        var (x, y) = map.Position(c);
        Assert.Equal(((int)x, (int)y), (shown.X, shown.Y));
        Assert.Equal(hp, then);

        var shooter = f.List.First(m => m[FightRules.Hostile] == 0 && m[FightRules.InPlay] != 0 && f.PodCalls.Weapon(m) is not null);
        foreach (var item in shooter.Items)
            item[0x32] = 0; // no plus: it can be avoided
        f.State.Current = shooter;
        f.State.HitsMade[1] = 2;
        f.State.PendingDamage = 5;
        fx.CallHandler(41, c, new byte[9], false);
        Assert.Equal((1, 0), (f.State.HitsMade[1], f.State.PendingDamage));
    }

    [DqkFact]
    public void Effect_133_still_bursts_at_the_last_square_after_removal()
    {
        var (_, f) = Build();
        var carrier = f.List[^1];
        var map = (CombatMap)f.Geometry!;
        var square = map.Position(carrier);
        map.TakeOff(carrier);
        Assert.False(map.OnMap(carrier));
        PodBurstPicture? shown = null;
        f.State.Burst = p => shown = p;
        ((EffectHandlers)f.Effects).CallHandler(133, carrier, new byte[9], true);
        Assert.NotNull(shown);
        Assert.Equal((square.X, square.Y), (shown.X, shown.Y));
        Assert.Equal(4, shown.Rings.Count);
    }

    [DqkFact]
    public void Every_handler_ends_without_reading_a_field_she_lacks()
    {
        var failed = new List<string>();
        for (int run = 2; run < 2 * (EffectHandlers.DqkLastEffect + 1); run++)
        {
            int id = run / 2;
            var (_, f) = Build();
            f.State.PendingDamage = 5;
            var fx = (EffectHandlers)f.Effects;
            var (c, other) = (f.List[0], f.List[^1]);
            fx.Cells.Other = other;
            f.Record(c).Other = other;
            f.State.Current = c;
            var node = new byte[63]; // id 127 reads an item
            node[0] = (byte)id;
            try
            {
                fx.CallHandler((byte)id, c, node, run % 2 == 1);
                Assert.False(fx.Dkk || fx.Cok);
            }
            catch (Exception e) when (e is not Xunit.Sdk.XunitException)
            {
                failed.Add($"{id} removed {run % 2}: {e.GetType().Name} {e.Message.Split('\n')[0]} {e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("GoldBox.Core.Game"))?.Trim()}");
            }
        }
        Assert.True(failed.Count == 0, string.Join('\n', failed));
    }

    /// <summary>0x097A8, 0x0993F, 0x09A8B: who falls goes on its list with status 10; the blast comes later, then status 6 and off the map.
    /// Range of the last two: spell row + 7, its low three bits (87: 0x0A = 2, 124: 0x08 = 0).</summary>
    [DqkTheory]
    [InlineData(154, 78, 1, 6)]
    [InlineData(188, 89, 3, 30)]
    [InlineData(189, 90, 1, 5000)]
    public void Death_blasts_wait_and_go_off(byte effect, byte monster, int low, int high)
    {
        var (_, f) = Build(monster);
        var fx = (EffectHandlers)f.Effects;
        var map = Assert.IsType<CombatMap>(fx.Geometry);
        var (c, near) = (f.List[^1], f.List[^2]);
        Assert.Contains(c.Effects, e => e[0] == effect);
        near.Record[0xCC] = 0; // no magic resistance
        near.Effects.Clear();
        (near.HpMax, near.Hp) = (5000, 5000);
        Assert.True(map.OnMap(c) && map.OnMap(near));
        output.WriteLine($"{map.Position(c)} {map.Position(near)}");
        c.Hp = 0;
        c.Record[0x18B] = 0;
        c.Record[0x64] = 6;
        fx.CallHandler(effect, c, c.Effects.First(e => e[0] == effect), false);
        Assert.Equal((1, (byte)10), (fx.DqkBlastsWaiting, c.Record[0x64]));
        Assert.Equal(5000, near.Hp);
        fx.DqkDeathBlasts();
        int lost = 5000 - near.Hp;
        output.WriteLine($"{effect}: {lost} lost; {string.Join(" | ", fx.Diagnostics.Concat(((FightSpells)f.Spells!).Diagnostics))}");
        Assert.Equal((0, (byte)6), (fx.DqkBlastsWaiting, c.Record[0x64]));
        Assert.False(map.OnMap(c));
        Assert.InRange(lost, low, high);
    }

    /// <summary>The order in which waiting blasts go off when one sets off another (kinds 0 = 154, 1 = 188, 2 = 189): 0x5A2EC and the turn's three
    /// calls (0x2299D) of DQK.EXE v1.1, run with these same lists (s252). An empty kind runs too, so it is shut while the others go off: a
    /// bozak felled by another kind's blast waits until every other kind is done.</summary>
    [DqkTheory]
    [InlineData("0/1/2", "", "0 1 2")]
    [InlineData("/1/2", "1>0:0", "1 2 0")]
    [InlineData("//2", "2>0:0", "2 0")]
    [InlineData("3/1/2", "1>0:0", "3 1 2 0")]
    [InlineData("//2", "2>1:1 1>0:0", "2 1 0")]
    [InlineData("0/1/", "0>2:2", "0 1 2")]
    [InlineData("/1/2", "1>1:3", "1 2 3")]
    public void Chained_death_blasts_go_off_in_the_programs_order(string waiting, string joins, string order)
    {
        var (_, f) = Build(1, 4);
        var fx = (EffectHandlers)f.Effects;
        var spells = (FightSpells)f.Spells!;
        foreach (var c in f.List)
        {
            c.Effects.Clear();
            (c.HpMax, c.Hp) = (5000, 5000);
        }
        var all = f.List.TakeLast(4).ToList();
        var lists = waiting.Split('/');
        for (int kind = 0; kind < 3; kind++)
            foreach (char who in lists[kind])
                fx.DqkWaitingBlasts[kind].Add(all[who - '0']);
        var join = joins.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToDictionary(j => j[0] - '0', j => (Kind: j[2] - '0', Who: j[4] - '0'));
        var went = new List<int>();
        spells.Event += (c, spell, _) =>
        {
            int who = all.IndexOf(c);
            if (spell != 0 || who < 0 || went.Contains(who) || !fx.DqkWaitingBlasts.Any(l => l.Contains(c)))
                return;
            went.Add(who);
            if (join.Remove(who, out var next))
                fx.DqkWaitingBlasts[next.Kind].Add(all[next.Who]);
        };
        fx.DqkDeathBlasts();
        Assert.Equal(order, string.Join(' ', went));
        Assert.Equal(0, fx.DqkBlastsWaiting);
    }

    /// <summary>The program's run with nothing waiting (0x5A2EC, s252): each of the three routines clears DS:BEBD before it looks at its list.</summary>
    [DqkTheory]
    [InlineData(8)]
    [InlineData(0x10)]
    [InlineData(0x21)]
    public void With_no_blast_waiting_the_damage_kind_is_cleared_all_the_same(byte flags)
    {
        var (_, f) = Build(1, 4);
        f.State.DamageFlags = flags;
        ((EffectHandlers)f.Effects).DqkDeathBlasts();
        Assert.Equal(0, f.State.DamageFlags);
    }

    /// <summary>0x50A0E and the check 0x07F9B (0x08399): a pool under a creature takes 1d6 at each step and at the end of a round.</summary>
    [DqkFact]
    public void An_acid_pool_burns_who_stands_in_it()
    {
        var (_, f) = Build(88); // the enchanted kapak
        var fx = (EffectHandlers)f.Effects;
        var map = Assert.IsType<CombatMap>(fx.Geometry);
        var (c, near) = (f.List[^1], f.List[^2]);
        near.Record[0xCC] = 0;
        near.Effects.Clear();
        (near.HpMax, near.Hp) = (50, 50);
        fx.TerrainPod(near, f.State, true, false);
        Assert.Equal(50, near.Hp);
        c.Hp = 0;
        c.Record[0x18B] = 0;
        fx.CallHandler(156, c, new byte[9], false);
        Assert.NotEmpty(map.PodClouds);
        Assert.All(map.PodClouds, p => Assert.InRange(p.PodRounds, 1, 6));
        var (x, y) = map.Position(near);
        map.Arena[x, y] = EffectHandlers.DqkAcid; // under it for sure: the ones beside the kapak are one in two
        fx.TerrainPod(near, f.State, true, false);
        Assert.InRange(50 - near.Hp, 1, 6);
    }

    /// <summary>0x08576: the moon of a robe, bytes b20f + 0x1F9 + robe, for a mage: 0 takes one off, 2 adds one. 0x08F04: who loses a spell
    /// in the making loses the turn.</summary>
    [DqkFact]
    public void The_moon_counts_in_a_save_and_a_lost_spell_ends_the_turn()
    {
        var (g, f) = Build();
        var fx = (EffectHandlers)f.Effects;
        var c = f.List[0];
        c.Effects.Clear();
        c.Record[0xAA] = 5;
        c.Record[0x19D] = 2;
        for (byte phase = 0; phase < 3; phase++)
        {
            g.Memory.PodGlobals[0x1F8 + 2] = phase;
            Assert.Equal(phase - 1, CokExploreRolls.MoonBonus(g.Memory, c));
        }
        fx.InCombat = true;
        c[CreatureField.SaveBonus] = 0;
        foreach (var (phase, never) in new[] { ((byte)0, 19), ((byte)2, 2) }) // 2 to 19 less or plus one; a 1 and a 20 stay
        {
            g.Memory.PodGlobals[0x1F8 + 2] = phase;
            var seen = new HashSet<int>();
            for (int i = 0; i < 1000; i++)
            {
                fx.SavingThrow(c, 4, 0);
                seen.Add(fx.Cells.SaveRoll);
            }
            Assert.Equal(Enumerable.Range(1, 20).Where(n => n != never), seen.Order());
        }
        c.Record[0x19D] = 0;
        Assert.Equal(0, CokExploreRolls.MoonBonus(g.Memory, c));

        var r = f.Record(c);
        (r[CombatRecord.SpellCast], r[CombatRecord.Initiative]) = (15, 5);
        (c.HpMax, c.Hp) = (50, 50);
        c.Record[0xCC] = 0;
        fx.PodNonWeaponDamage(c, 3, 0, false);
        Assert.Equal((0, 0), (r[CombatRecord.SpellCast], r[CombatRecord.Initiative]));
        (c.Hp, r[CombatRecord.Initiative]) = (50, 5);
        fx.PodNonWeaponDamage(c, 3, 0, false);
        Assert.Equal(5, r[CombatRecord.Initiative]);
    }

    /// <summary>A drain in a real fight (101, 0x4F66D) finds her class bits and her experience table.</summary>
    [DqkFact]
    public void A_drain_reads_her_tables()
    {
        var (_, f) = Build();
        var fx = (EffectHandlers)f.Effects;
        var (c, victim) = (f.List[^1], f.List[0]);
        fx.InCombat = true;
        fx.PodEngine!.CombatOf(c).Target = victim;
        byte bits = 0;
        fx.PodSeams.LevelLost = (_, b, _, _) => bits = b;
        int levels = Enumerable.Range(0xA5, 7).Sum(i => victim.Record[i]);
        fx.CallHandler(101, c, new byte[9], false);
        Assert.Equal(levels - 1, Enumerable.Range(0xA5, 7).Sum(i => victim.Record[i]));
        Assert.NotEqual(0, bits);
        Assert.InRange(BitConverter.ToInt32(victim.Record[0x44..0x48].ToArray()), 1, 0x7FFFFFF);
    }

    /// <summary>HMENUWIN (0x422B7) prints its question behind the text there; Pools clears the window. Script 0x3D's coffer: the moan stays.</summary>
    [DqkFact]
    public void A_window_menu_keeps_the_text_before_it()
    {
        var player = new PodGameTests.QueuePlayer();
        var g = Saved(player);
        g.Vm.LoadScript(0x3D);
        player.Log.Clear();
        g.Vm.RunFrom(0x9FCC, 4); // name, moan, new line, menu
        Assert.Equal("print what do you do?", player.Log[^2]);
        Assert.StartsWith("menu ", player.Log[^1]);
        Assert.DoesNotContain("clear", player.Log);
    }

    /// <summary>PROGRAM 3 (0x328CF): script 0x3D runs it twice when the man in the coffer is helped; each takes a level from the one chosen.</summary>
    [DqkFact]
    public void The_vampire_in_the_coffer_takes_two_levels()
    {
        byte[] script = DqkData.Open().LoadBlock(1, 0x3D)!;
        int at = script.AsSpan().IndexOf<byte>([0x1D, 0x38, 0, 3, 0x38, 0, 3, 0x33]); // the key, PROGRAM 3 twice, the empty line
        Assert.True(at > 0);

        var g = Game(new PodGameTests.QueuePlayer(), true);
        var party = new EclParty { CurrentIndex = 1 };
        party.Members.AddRange(DqkSave.Read(DqkData.Open().Read("SAVGAMA.QSV")!).Members);
        g.NewDqk(party);
        party.CurrentIndex = 1;
        int Levels(EclCharacter c) => Enumerable.Range(0xA5, 7).Sum(i => c.Record[i]);
        var said = new List<string?>();
        g.Effects.Event += (_, e) => said.Add(e == EffectEvent.HandlerLine ? g.Effects.EffectText : e.ToString());
        var c = party.Members[1];
        int[] before = [.. party.Members.Select(Levels)];
        int most = c.HpMax;
        var host = new PodGameHost(g);
        host.Program(3);
        host.Program(3);
        Assert.Equal(before[1] - 2, Levels(c));
        Assert.Equal(before.Where((_, i) => i != 1), party.Members.Where((_, i) => i != 1).Select(Levels));
        Assert.True(c.HpMax < most);
        Assert.Equal(2, said.Count);
        Assert.Equal((1, 0), ((int)c[CreatureField.InPlay], (int)c.Record[DqkRecord.Status]));

        // Who has one level is dead after the first; the second finds nothing to take.
        var weak = party.Members[0];
        party.CurrentIndex = 0;
        weak.Record.AsSpan(0xA5, 7).Clear();
        weak.Record[0xA5 + 2] = 1;
        host.Program(3);
        Assert.Equal((0, 8, 0), (Levels(weak), (int)weak.Record[DqkRecord.Status], (int)weak[CreatureField.InPlay]));
        host.Program(3);
        Assert.Equal((0, 8, 0), (Levels(weak), (int)weak.Record[DqkRecord.Status], (int)weak.Hp));
        Assert.Empty(g.Effects.Diagnostics);
    }

    [DqkFact]
    public void Pools_spells_run_on_her_numbers()
    {
        var (_, f) = Build();
        var spells = (FightSpells)f.Spells!;
        var caster = f.List.First(c => c[CreatureField.Levels + 5] > 1); // a mage: the level of another class is 0 (0x0B4E0)
        output.WriteLine(string.Join(' ', f.List.Select(c => c.Name + ":" + string.Join(',', Enumerable.Range(0, 7).Select(k => c[CreatureField.Levels + k])))));
        var target = f.List[^1];
        int hp = target.Hp;
        f.State.Current = caster;
        spells.Targets.Clear();
        spells.Targets.Add(target);
        spells.Routine(15, caster); // Magic Missile
        output.WriteLine($"{target.Name} {hp} -> {target.Hp}, resistance {target.Record[0xCC]}, {string.Join(" | ", spells.Diagnostics)}");
        Assert.True(target.Hp < hp);
        Assert.Equal(57, spells.PodId(127));
        Assert.Equal(-1, spells.PodId(57));
        spells.Routine(138, caster);
        Assert.DoesNotContain(spells.Diagnostics, d => d.Contains("138"));
    }

    /// <summary>Her camp casts through the host: Restoration (102), the raise in PodRestoration on her record; and 0x44D61, who may cast.</summary>
    [DqkFact]
    public void Restoration_in_camp_gives_a_level_back()
    {
        var g = Game(new PodGameTests.QueuePlayer(), true);
        var party = new EclParty { CurrentIndex = 0 };
        party.Members.AddRange(DqkSave.Read(DqkData.Open().Read("SAVGAMA.QSV")!).Members);
        g.NewDqk(party);
        var c = party.Members[0];
        int k = Enumerable.Range(0, 7).First(i => c[CreatureField.Levels + i] > 1);
        byte level = c[CreatureField.Levels + k];
        c.Record[0x9E + k] = (byte)(level + 1);
        c.Record.AsSpan(DqkRecord.Memorised, 137).Clear();
        c.Record[DqkRecord.Memorised] = 102;
        Assert.Equal(CampCast.Outcome.Cast, PodHostScreens.CastOutside(g, 102, false, false, new CampCast.Hooks { PickMember = _ => c }));
        Assert.Equal(level + 1, c[CreatureField.Levels + k]);
        Assert.True(PodCampCheck.Allowed(g.Memory, c, 1, out _));
        g.Memory.PodGlobals[1] = 1; // game byte 2: no magic here
        Assert.False(PodCampCheck.Allowed(g.Memory, c, 1, out _));
        Assert.True(PodCampCheck.Allowed(g.Memory, c, 2, out _));
        c.Record[DqkRecord.Status] = 1;
        Assert.False(PodCampCheck.Allowed(g.Memory, c, 2, out _));
    }

    [DqkTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_new_game_reaches_its_first_text(bool folder)
    {
        var player = new PodGameTests.QueuePlayer();
        var g = Game(player, folder);
        var party = new EclParty { CurrentIndex = 0 };
        party.Members.AddRange(DqkSave.Read(DqkData.Open().Read("SAVGAMA.QSV")!).Members);
        g.NewDqk(party);
        Leave(player);
        g.Begin();
        output.WriteLine($"script {g.Vm.CurrentScript}, {g.Square}, map {g.Map?.Width}x{g.Map?.Height}");
        output.WriteLine(string.Join('\n', player.Log.Take(40).Select(l => "L " + l[..Math.Min(70, l.Length)])));
        Assert.Contains(player.Log, l => l.StartsWith("print ") && l.Length > 20);
        Assert.NotNull(g.Map);
    }

    /// <summary>The first town: the palace, where the guard sends everybody, then out by the gate.</summary>
    private static void Leave(PodGameTests.QueuePlayer player)
    {
        player.Answers.Enqueue(0);
        for (int i = 0; i < 30; i++)
            player.Answers.Enqueue(6);
    }

    [DqkFact]
    public void The_shipped_save_loads_walks_and_saves_again()
    {
        var player = new PodGameTests.QueuePlayer();
        var g = Saved(player);
        Assert.Equal(6, g.Memory.Party!.Members.Count);
        Leave(player);
        g.Begin();
        var squares = new HashSet<(int, int)> { g.Square };
        for (int i = 0; i < 40 && !g.Over && squares.Count < 3; i++)
        {
            int before = squares.Count;
            g.Execute(Core.Explore.AreaCommand.Forward);
            squares.Add(g.Square);
            if (squares.Count == before)
                g.Execute(i % 3 == 0 ? Core.Explore.AreaCommand.TurnLeft : Core.Explore.AreaCommand.TurnRight);
        }
        output.WriteLine($"script {g.Vm.CurrentScript}, 3D {g.Loop.InView3D}, {string.Join(' ', squares)}");
        output.WriteLine(string.Join('\n', player.Log.TakeLast(12)));
        Assert.True(squares.Count > 1);
        var doc = g.Save('B');
        var again = Game(new());
        again.LoadEngineSave(doc);
        Assert.Equal(g.Square, again.Square);
        Assert.Equal(g.Memory.Party.Members.Select(m => m.Name), again.Memory.Party!.Members.Select(m => m.Name));
        Assert.Equal(g.Memory.PodGlobals.ToArray()[..0xC5], again.Memory.PodGlobals.ToArray()[..0xC5]);
    }

    [DqkFact]
    public void A_fight_starts_and_ends()
    {
        var g = Saved(new());
        Queue(g, 1, 3);
        var before = PodHostScreens.RunFight;
        int turns = 0;
        PodHostScreens.RunFight = f =>
        {
            f.State.RoundLimit = 40;
            f.Run();
            turns = f.State.RoundCounter;
        };
        try
        {
            PodHostScreens.Fight(g);
        }
        finally
        {
            PodHostScreens.RunFight = before;
        }
        var fight = PodHostScreens.LastFight!;
        output.WriteLine($"rounds {turns}; {string.Join(", ", fight.List.Select(c => $"{c.Name} {c.Hp}/{c.HpMax}"))}");
        foreach (var d in ((EffectHandlers)fight.Effects).Diagnostics.Distinct())
            output.WriteLine(d);
        Assert.InRange(turns, 1, 100);
        Assert.Empty(g.Vm.PodMonsters);
    }
}

public sealed class DqkTheoryAttribute : TheoryAttribute
{
    public DqkTheoryAttribute()
    {
        if (DqkData.Dir is null)
            Skip = DqkData.SkipReason;
    }
}
