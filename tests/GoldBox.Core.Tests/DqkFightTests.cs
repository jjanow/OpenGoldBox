using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Pod;
using Xunit.Abstractions;

namespace GoldBox.Core.Tests;

/// <summary>Whole headless fights of The Dark Queen of Krynn through the ordinary host (<see cref="PodHostScreens.Fight"/>), on
/// the shipped save and the private ones made in the program (dosbox-v1.1/saves: D before the dragon fight, F under water).</summary>
[Collection("PodHostScreens")]
public sealed class DqkFightTests(ITestOutputHelper output)
{
    private static byte[] SaveOf(char letter)
    {
        if (letter == 'A')
            return DqkData.Open().Read("SAVGAMA.QSV")!;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dqk", "dosbox-v1.1", "saves", $"SAVGAM{letter}.QSV");
            if (File.Exists(p))
                return File.ReadAllBytes(p);
        }
        throw new InvalidOperationException("no save " + letter);
    }

    [DqkTheory]
    [InlineData(200)]
    [InlineData(0x4B)]
    public void A_readied_items_power_goes_on_and_off(byte effect)
    {
        var g = Game('A');
        g.UseRecalc(PodProgram.RecalcFor(new DqkGameDirectory(DqkData.Dir!)));
        PodFightHostingTests.PowerOnAndOff(g, effect);
    }

    /// <summary>The shell hands the game its own recalculation (PodModule, <see cref="PodGame.UseRecalc"/>): it has to know the water too.</summary>
    [DqkFact]
    public void Water_slows_with_the_recalculation_the_shell_gives()
    {
        var g = Game('A');
        g.UseRecalc(PodProgram.RecalcFor(new DqkGameDirectory(DqkData.Dir!)));
        var c = g.Memory.Party!.Members.First(m => !m.HasEffect(Fight.DqkFreeInWater));
        int Move(byte water)
        {
            g.Memory.PodGlobals[0x3B] = water;
            g.Recalc!.Stat(c, g.PartyModifier);
            return c.Record[0x199];
        }
        int dry = Move(0), wet = Move(1);
        Assert.True(dry >= 3, $"moves {dry}");
        Assert.Equal(dry / 3, wet);
    }

    internal static PodGame Game(char save, params (byte Id, int Count)[] monsters)
    {
        var g = new PodGame(new DqkGameDirectory(DqkData.Dir!), new PodGameTests.QueuePlayer(), 1);
        g.LoadOriginal(SaveOf(save), _ => null, save);
        foreach (var (id, count) in monsters)
            for (int k = 0; k < count; k++)
                if (g.LoadMonster(id, 1, 8) is { } m)
                {
                    g.Memory.Party!.Members.Add(m);
                    g.Vm.PodMonsters.Add(m);
                }
        return g;
    }

    internal static Fight Play(PodGame g, Action<Fight>? run = null)
    {
        var before = PodHostScreens.RunFight;
        PodHostScreens.RunFight = run ?? (f => { f.State.RoundLimit = 60; f.Run(); });
        try
        {
            PodHostScreens.Fight(g);
        }
        finally
        {
            PodHostScreens.RunFight = before;
        }
        return PodHostScreens.LastFight!;
    }

    private static string Outcome(Fight f) =>
        string.Join(";", f.List.Select(c => $"{c.Name} {c.Hp} {c[FightRules.Status]} {c[CreatureField.Experience]}")) + $" r{f.State.RoundCounter}";

    [DqkTheory]
    [InlineData('A')]
    [InlineData('D')]
    [InlineData('F')]
    public void Every_shipped_monster_fights_to_the_end(char save)
    {
        var failed = new List<string>();
        var notes = new HashSet<string>();
        int fought = 0, over = 0;
        for (int id = 1; id < 256; id++)
        {
            var g = Game(save, ((byte)id, 3));
            if (g.Vm.PodMonsters.Count == 0)
                continue;
            fought++;
            try
            {
                var f = Play(g);
                over += f.State.TeamCount.Take(2).Any(n => n == 0) ? 1 : 0;
                notes.UnionWith(((EffectHandlers)f.Effects).Diagnostics);
                Assert.Empty(g.Vm.PodMonsters);
                Assert.All(g.Memory.Party!.Members, c => Assert.False(c.HasEffect(Fight.DqkWaterDrag)));
            }
            catch (Exception e)
            {
                failed.Add($"{id}: {e.GetType().Name} {e.Message.Split('\n')[0]} {string.Join(" < ", e.StackTrace?.Split('\n').Where(l => l.Contains("GoldBox.")).Take(3).Select(l => l.Trim()[..Math.Min(160, l.Trim().Length)]) ?? [])}");
            }
        }
        output.WriteLine($"{save}: {fought} monsters, {over} fights won or lost within 60 rounds");
        output.WriteLine(string.Join('\n', notes.Order().Take(40)));
        Assert.True(failed.Count == 0, $"{failed.Count} of {fought}\n" + string.Join('\n', failed.Take(8)));
        Assert.True(fought > 60, $"{fought} monsters");
        Assert.True(over > fought / 2, $"{over} of {fought} ended");
    }

    [DqkFact]
    public void The_same_seed_gives_the_same_fight() =>
        Assert.Equal(Outcome(Play(Game('D', (1, 4)))), Outcome(Play(Game('D', (1, 4)))));

    [DqkFact]
    public void Under_water_the_party_drags_and_has_no_missiles()
    {
        Play(Game('F', (1, 3)), f =>
        {
            Assert.True(f.DqkUnderWater);
            foreach (var c in f.List)
            {
                Assert.Equal(f.Record(c)[CombatRecord.NotParty] == 0, c.HasEffect(Fight.DqkWaterDrag));
                Assert.False(f.PodFindAmmo(c, out var ammo) && ammo is not null, c.Name);
            }
        });
        Play(Game('D', (1, 3)), f =>
        {
            Assert.False(f.DqkUnderWater);
            Assert.DoesNotContain(f.List, c => c.HasEffect(Fight.DqkWaterDrag));
        });
    }

    /// <summary>The five-headed dragon (0x2D554, the sides word 0x20) as ECL 65 sets it up at $A8BF: a body and five heads, six
    /// creatures at fixed places; nobody leaves it.</summary>
    [DqkFact]
    public void The_five_headed_dragon_stands_in_its_six_places()
    {
        var g = Game('A', (74, 1), (56, 1), (62, 1), (67, 1), (65, 1), (71, 1));
        g.Vm.PodSetup = g.Vm.PodSetup with { Extra = Fight.DqkFiveHeads };
        g.Memory.PodGlobals[Fight.DqkDungeonByte] = 1;
        Play(g, f =>
        {
            var map = (CombatMap)f.Geometry!;
            foreach (var (x, y, tile) in FightPlacement.DqkDragonSquares)
                Assert.Equal(tile, map.Arena[x, y]);
            var foes = f.List.Where(c => c[FightRules.Hostile] == 1).ToList();
            Assert.Equal(6, foes.Count);
            Assert.Equal(FightPlacement.DqkDragonHeads, foes.Select(c => map.SlotPosition(map.Slot(c))));
        });
    }

    /// <summary>The kender's taunt: offered once in a fight, it marks the enemies who fail their save.</summary>
    [DqkFact]
    public void A_kender_taunts_once()
    {
        var g = Game('A', (1, 8));
        g.Memory.Party!.Members[0][CreatureField.Race] = Fight.CokKenderRace;
        Play(g, f =>
        {
            var kender = f.List[0];
            var foes = f.List.Where(c => c[FightRules.Hostile] == 1).ToList();
            foreach (var c in foes)
                c.Record[0x7B] = 10;
            Assert.True(f.DqkTauntOffered(kender));
            Assert.False(f.DqkTauntOffered(f.List[1]));
            f.DqkTaunt(kender);
            Assert.False(f.DqkTauntOffered(kender));
            Assert.InRange(foes.Count(c => c.HasEffect(PodAim.DqkLureEffect)), 1, 8);
            Assert.DoesNotContain(f.List.Except(foes), c => c.HasEffect(PodAim.DqkLureEffect));
        });
    }

    /// <summary>The weapon that strikes an enchanted baaz (monster 87, effect 187) sticks in it and is the owner's again, once,
    /// after the fight.</summary>
    [DqkFact]
    public void A_weapon_stuck_in_a_baaz_comes_back_after_the_fight()
    {
        var g = Game('D', (87, 1));
        EclCharacter? owner = null;
        byte[]? held = null;
        int count = 0;
        Play(g, f =>
        {
            var map = (CombatMap)f.Geometry!;
            var foe = f.List.Single(c => c[FightRules.Hostile] == 1);
            Assert.True(foe.HasEffect(187));
            owner = f.List.First(c => c[FightRules.Hostile] == 0 && c[FightRules.InPlay] != 0 && f.PodCalls.Weapon(c) is { } w && w[0x36] == 0);
            count = owner.Items.Count;
            var at = map.Position(owner);
            map.SetSlotPosition(map.Slot(foe), at.X + 1, at.Y);
            map.Rebuild();
            owner.Record[0x7F] = 3; // 1d20 against Dexterity - 3
            for (int i = 0; i < 300 && f.Encounter.CokHeldItems.Count == 0; i++)
            {
                (foe[FightRules.Status], foe[FightRules.InPlay], foe.Hp) = (0, 1, 200);
                f.Record(owner)[CombatRecord.Movement] = 24;
                f.Record(owner)[CombatRecord.AttackPhase] = 1;
                owner[FightRules.AttacksLeft + 1] = 2;
                f.State.Current = owner;
                f.MakeAttack(owner, foe);
            }
            var (who, item) = Assert.Single(f.Encounter.CokHeldItems);
            Assert.Same(owner, who);
            held = item;
            Assert.Equal(count - 1, owner.Items.Count);
            (foe[FightRules.Status], foe[FightRules.InPlay], foe.Hp) = (6, 0, 0);
        });
        Assert.Equal(count, owner!.Items.Count);
        Assert.Same(held, owner.Items[^1]);
        Assert.Empty(PodHostScreens.LastFight!.Encounter.CokHeldItems);
    }

    private sealed class NoDamage(Fight fight) : PodAttackCalls(fight)
    {
        public override bool Roll(EclCharacter att, EclCharacter def, byte defense) => true;
        public override int Damage(EclCharacter att, EclCharacter def, int phase) => 0;
    }

    /// <summary>0x26177: a hit without damage still calls the attacker's class 2 when it carries effect 184 (the gas spore, monster
    /// 6), which leaves 185 on the one it touches; without 184 nothing is called.</summary>
    [DqkFact]
    public void A_hit_without_damage_counts_for_a_carrier_of_184() => Play(Game('D', (6, 1)), f =>
    {
        var spore = f.List.Single(c => c[FightRules.Hostile] == 1);
        var member = f.List.First(c => c[FightRules.Hostile] == 0 && c[FightRules.InPlay] != 0);
        Assert.True(spore.HasEffect(Fight.DqkEmptyBlow));
        var own = spore.Effects.ToList();
        var classes = new List<int>();
        ((EffectHandlers)f.Effects).TriggerObserver = (k, c) =>
        {
            if (c == spore && k is 2 or 3)
                classes.Add(k);
        };
        f.PodCalls = new NoDamage(f);
        void Hit()
        {
            f.Record(spore)[CombatRecord.AttackPhase] = 1;
            spore[FightRules.AttacksLeft + 1] = 1;
            f.MakeAttack(spore, member);
        }
        spore.Effects.RemoveAll(e => e[0] == Fight.DqkEmptyBlow);
        Hit();
        Assert.Empty(classes);
        spore.Effects.Clear();
        spore.Effects.AddRange(own);
        Hit();
        Assert.Equal([2], classes);
        Assert.True(member.HasEffect(185));
    });

    /// <summary>The fight's end (0x2252F): with an age changed, a member above the limit of its race dies of it, one at the limit
    /// does not.</summary>
    [DqkFact]
    public void Old_age_takes_a_member_after_the_fight()
    {
        foreach (int over in new[] { 0, 1 })
        {
            var g = Game('D', (1, 1));
            var member = g.Memory.Party!.Members[0];
            Play(g, f =>
            {
                int race = member[CreatureField.Race];
                int age = PodAging.DqkLimits[race] + over;
                (member.Record[0x52], member.Record[0x53]) = ((byte)age, (byte)(age >> 8));
                ((EffectHandlers)f.Effects).SotsbCell7D44 = 1;
                f.State.RoundLimit = 0;
                foreach (var c in f.List.Where(c => c[FightRules.Hostile] == 1))
                    (c[FightRules.Status], c[FightRules.InPlay], c.Hp) = (6, 0, 0);
                f.Run();
            });
            Assert.Equal(over == 1, member[FightRules.Status] == 8);
        }
    }

    [DqkFact]
    public void Leadership_precedes_the_opening_trigger_and_the_last_turn_blasts_before_cleanup()
    {
        var g = Game('D', (1, 1));
        var members = g.Memory.Party!.Members;
        var knight = members[0];
        var npc = members[1];
        // Guarantee a leader, even on a roll of 100.
        knight.Record[0x151 + DqkLeadership.KnightClass] = 10;
        knight.Record[0x19A] = 3;
        knight.Record[0x83] = 18;
        npc[CreatureField.Npc] = 0x80;
        npc.Record[0x7B] = 10;
        Play(g, f =>
        {
            Assert.Equal((knight, npc), f.DkkLeadershipShown);
            var events = new List<string>();
            ((EffectHandlers)f.Effects).TriggerObserver = (trigger, _) =>
            {
                if (trigger != Fight.PodTriggerFightBegun)
                    return;
                Assert.Equal(0, npc[CreatureField.AutoCombat]);
                if (events.Count == 0)
                    events.Add("start");
            };
            f.PodTurnSeam = _ =>
            {
                events.Add("turn");
                f.List.Single(c => c[FightRules.Hostile] == 1)[FightRules.InPlay] = 0;
            };
            f.DqkBurstsSeam = () => events.Add("blasts");
            f.PodDropSeam = c =>
            {
                if (c == f.List[0])
                    events.Add("clean");
            };
            f.Run(1);
            Assert.Equal(["start", "turn", "blasts", "clean"], events);
        });
    }

    /// <summary>The order of the end (0x2336C): the ageing (0x2252F) first, then each creature in turn loses 176 and 208 and its dropped
    /// effects (0x22401).</summary>
    [DqkFact]
    public void Ageing_comes_before_each_ones_clean_up() => Play(Game('D', (1, 1)), f =>
    {
        foreach (var c in f.List)
            foreach (byte id in Fight.DqkEndedEffects)
                c.Effects.Add([id, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        var member = f.List.First(c => c[FightRules.Hostile] == 0);
        int age = PodAging.DqkLimits[member[CreatureField.Race]] + 1;
        (member.Record[0x52], member.Record[0x53]) = ((byte)age, (byte)(age >> 8));
        ((EffectHandlers)f.Effects).SotsbCell7D44 = 1;
        int pages = 0;
        f.SotsbAgingPage = _ =>
        {
            pages++;
            Assert.All(f.List, c => Assert.True(c.HasEffect(0xB0) && c.HasEffect(0xD0)));
        };
        int at = 0;
        f.PodDropSeam = c =>
        {
            Assert.Same(f.List[at++], c);
            for (int i = 0; i < f.List.Count; i++)
                Assert.Equal((i >= at, i >= at), (f.List[i].HasEffect(0xB0), f.List[i].HasEffect(0xD0)));
        };
        f.EndPod();
        Assert.True(pages > 0);
        Assert.Equal(f.List.Count, at);
    });

    /// <summary>The fight's end (0x22401) takes effects 176 and 208 off everybody.</summary>
    [DqkFact]
    public void The_end_of_a_fight_takes_176_and_208_off()
    {
        var g = Game('D', (1, 1));
        var member = g.Memory.Party!.Members[0];
        Play(g, f =>
        {
            foreach (byte id in (byte[])[.. Fight.DqkEndedEffects, 0x11])
                member.Effects.Add([id, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
            f.State.RoundLimit = 3;
            f.Run();
        });
        Assert.False(member.HasEffect(0xB0));
        Assert.False(member.HasEffect(0xD0));
        Assert.True(member.HasEffect(0x11)); // one no list names stays
    }

    /// <summary>A creature that stands in the kapaks' acid (0x07F9B) loses 1d6 at each step and round; elsewhere nothing.</summary>
    [DqkFact]
    public void Acid_under_a_creature_hurts() => Play(Game('D', (1, 1)), f =>
    {
        var map = (CombatMap)f.Geometry!;
        var fx = (EffectHandlers)f.Effects;
        var c = f.List[0];
        int hp = c.Hp = 100;
        fx.TerrainPod(c, f.State, endOfRound: true, save: false);
        Assert.Equal(hp, c.Hp);
        var at = map.Position(c);
        map.Arena[at.X, at.Y] = CombatMap.DqkAcid;
        fx.TerrainPod(c, f.State, endOfRound: true, save: false);
        Assert.InRange(hp - c.Hp, 1, 6);
    });

    /// <summary>After the fight: a stuck weapon comes back, experience goes up, the script's = flag is set.</summary>
    [DqkFact]
    public void A_won_fight_pays_and_hands_back()
    {
        var g = Game('D', (1, 1));
        var member = g.Memory.Party!.Members[0];
        var weapon = new byte[63];
        weapon[0x2E] = 5;
        ushort worth = 0;
        var before = g.Memory.Party.Members.Take(6).Select(c => c.PoolsRecord.DWord(0x172)).ToList();
        Play(g, f =>
        {
            f.Encounter.CokHeldItems.Add((member, weapon));
            var foe = f.List.Single(c => c[FightRules.Hostile] == 1);
            worth = foe.Pools.Word(0x198);
            (foe[FightRules.Status], foe[FightRules.InPlay], foe.Hp) = (6, 0, 0);
        });
        Assert.Contains(member.Items, i => ReferenceEquals(i, weapon));
        Assert.True(g.Vm.Flags[0]);
        Assert.False(g.Vm.Flags[1]);
        var after = g.Memory.Party.Members.Take(6).Select(c => c.PoolsRecord.DWord(0x172)).ToList();
        Assert.True(worth == 0 || after.Zip(before).Any(p => p.First > p.Second), $"worth {worth}");
    }
}
