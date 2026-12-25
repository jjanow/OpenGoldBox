using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>Faults players reported of the original games (docs/community-issues.md), each tried in ours.</summary>
[Collection("PodHostScreens")] // the static fight hooks (RunFight)
public sealed class PlayersReportsTests
{
    private static byte[] Effect(byte id, byte param = 0) => [id, 0, 0, param, 0, 0, 0, 0, 0];

    private static void Automatic(Fight f)
    {
        foreach (var c in f.List)
            c[CombatRules.AutoCombat] = 1;
    }

    /// <summary>POR-B6, the kobold caves: every fight of script 13 is played to its end, with several seeds.</summary>
    [PorFact]
    public void Kobold_cave_fights_come_to_an_end()
    {
        (int Monster, int Count, int Picture)[][] fights =
        [
            [(0, 20, 0)], [(31, 4, 31), (0, 35, 0), (1, 11, 1)], [(120, 5, 120), (0, 45, 0), (1, 8, 1)],
            [(31, 2, 31), (120, 2, 120), (0, 8, 0), (87, 2, 11)], [(31, 3, 31), (120, 3, 120), (0, 20, 0), (1, 4, 1)],
            [(124, 1, 70)], [(104, 1, 11)], [(121, 1, 121)], [(0, 10, 0)],
        ];
        var dir = PorData.Open();
        for (int k = 0; k < fights.Length; k++)
            for (uint seed = 1; seed <= 2; seed++)
            {
                var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
                    new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new ScriptedAreaUi());
                var g = PorGame.FromSave(dir, PorViewArt.Load(dir), dir.Find("SAVGAMA.DAT")!, player, seed);
                g.Memory.Disk = 8;
                g.Encounter.ClearMonsters();
                foreach (var (monster, count, picture) in fights[k])
                    g.Encounter.LoadMonster((ushort)monster, (ushort)count, (ushort)picture);
                Assert.NotEmpty(g.Encounter.State.Monsters);
                var kit = PorFight.Kit(dir)!;
                var f = kit.Create(g.Memory, g.Encounter.State, g.Rng.Next,
                    PorFight.Area(g.Memory, (g.Encounter.Map as MapPlanes)?.Planes, 13));
                Automatic(f);
                Assert.InRange(f.Run(300), 1, 299);
            }
    }

    /// <summary>COTAB-B4: an Ioun Stone (kind 8) adds its point below 18 and none at 18.</summary>
    [Theory]
    [InlineData(1)] // intelligence
    [InlineData(2)] // wisdom
    public void An_ioun_stone_adds_its_point_below_18_only(int ability)
    {
        foreach (byte score in (byte[])[17, 18])
        {
            var c = new EclCharacter(new byte[CreatureLayout.Cotab.RecordSize], CreatureLayout.Cotab.RecordSize, CreatureLayout.Cotab);
            c[CreatureField.AbilitiesPermanent + ability] = score;
            var stone = new byte[0x3F];
            (stone[0x34], stone[0x3D], stone[0x3E]) = (1, (byte)ability, 0x88);
            c.Items.Add(stone);
            CotabAbilities.Recalculate(ability, c);
            Assert.Equal(18, c[CreatureField.Abilities + ability]);
        }
    }

    /// <summary>COTAB-B5: a wand loses a charge with every use and is gone with the last.</summary>
    [Fact]
    public void A_wand_runs_out_of_charges()
    {
        var c = new EclCharacter(new byte[CreatureLayout.Cotab.RecordSize], CreatureLayout.Cotab.RecordSize, CreatureLayout.Cotab);
        var wand = new byte[0x3F];
        wand[0x3C] = 3;
        c.Items.Add(wand);
        for (int left = 2; left >= 0; left--)
        {
            FightSpells.SpendItem(c, wand, false, 15);
            Assert.Equal((left, left > 0), ((int)wand[0x3C], c.Items.Contains(wand)));
        }
    }

    /// <summary>COTAB-B7: a level 9 fighter who becomes a level 15 ranger strikes twice a round once his old class is back;
    /// the programs give him the fighter's 3/2.</summary>
    [SotsbFact]
    public void A_former_fighter_keeps_the_better_attack_rate_in_the_silver_blades()
    {
        foreach (bool faithful in (bool[])[true, false])
        {
            var content = new GoldBox.Data.Games.SotsbGameDirectory(SotsbData.Dir!);
            var recalc = new SotsbRecalc(GoldBox.Data.Sotsb.SotsbProgram.StartMenuSegment(content)!) { FaithfulAttackRate = faithful };
            var c = new EclCharacter(new byte[CreatureLayout.Sotsb.RecordSize], CreatureLayout.Sotsb.RecordSize, CreatureLayout.Sotsb);
            var r = c.Record;
            (r[0x111 + 4], r[0x118 + 2], r[0x6B]) = (15, 9, 6);
            r[0xEF] = 9; // the level of the former class, below the new one's
            recalc.Class(c);
            Assert.Equal(faithful ? 3 : 4, r[0x121]);
        }
    }

    /// <summary>POD-B4: a readied Ring of Electrical Immunity (ITEM0 block 1) stops a dragon's lightning every time.</summary>
    [PodFact]
    public void A_ring_of_electrical_immunity_stops_a_dragons_lightning()
    {
        if (PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return;
        var g = PodFightHostingTests.FromSave("dragons", new PodGameTests.QueuePlayer());
        int hits = 0, bolts = 0;
        bool ran = false;
        PodHostScreens.RunFight = f =>
        {
            if (ran)
                return;
            ran = true;
            var fx = Assert.IsType<EffectHandlers>(f.Effects);
            var party = f.List.Where(c => c[FightRules.Hostile] == 0).ToList();
            var dragon = f.List.First(c => c[FightRules.Hostile] == 1);
            var wearers = party.Where((_, i) => i % 2 == 0).ToList();
            foreach (var c in wearers)
            {
                var ring = new byte[0x3F];
                Convert.FromHexString("2e775a2e00010006000100" + "00e803000680").CopyTo(ring, 0x2E);
                c.Items.RemoveAll(i => i[0x2E] == 0x2E);
                c.Items.Add(ring);
                Assert.Equal(ReadyRefusal.None, PodReady.ReadyInFight(c, ring, g.Recalc!, fx).Refusal);
                Assert.True(c.HasEffect(6));
            }
            for (int i = 0; i < 60; i++)
            {
                foreach (var c in f.List)
                    (c[FightRules.Status], c[FightRules.InPlay], c.Hp) = (0, 1, 250);
                f.State.Current = dragon;
                var node = Effect(0x5B, 3);
                fx.PodRun(0x5B, dragon, node, false);
                bolts += node[3] == 2 ? 1 : 0;
                Assert.All(wearers, c => Assert.Equal(250, c.Hp));
                hits += party.Except(wearers).Count(c => c.Hp < 250);
            }
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.True(bolts > 10 && hits > 0, $"{bolts} bolts, {hits} hits");
    }

    /// <summary>DKK-B7: Protection from Evil, 10' Radius sits on the caster alone, and in a fight it also guards whoever stands beside him.</summary>
    [DkkFact]
    public void Protection_from_evil_radius_guards_the_ones_beside_its_carrier()
    {
        var rig = new DkkFightFixture(1, 1, (26, 2));
        var f = rig.Create();
        var map = (CombatMap)f.Geometry!;
        var carrier = rig.Party[0];
        carrier.Effects.Add(Effect(0x2D));
        var foe = f.List.First(c => c[FightRules.Hostile] != 0);
        foe[CreatureField.Alignment] = 8;
        f.State.Current = foe;
        int near = 0, far = 0;
        foreach (var c in rig.Party.Where(c => c != carrier && c[FightRules.InPlay] != 0))
        {
            c.Effects.Clear();
            f.State.AttackRoll = 10;
            f.Effects.Trigger(FightRules.TriggerDefenderAc, c, f.State);
            bool beside = map.InAuraRange(carrier, c, 1);
            Assert.Equal(beside ? 8 : 10, f.State.AttackRoll);
            (near, far) = beside ? (near + 1, far) : (near, far + 1);
        }
        Assert.True(near > 0, $"{near} beside him, {far} away");
    }

    /// <summary>DKK-B8: fights with a companion (an NPC, played by the computer) in the party end.</summary>
    [DkkFact]
    public void Fights_with_a_companion_come_to_an_end()
    {
        int fought = 0;
        for (int id = 1; id < 128; id += 3)
        {
            var f = new DkkFightFixture((uint)id, 1, (id, 3));
            if (f.Monsters.Count == 0)
                continue;
            var friend = f.Party[5];
            friend[CreatureField.Npc] = 0xB2;
            friend[CreatureField.AutoCombat] = 1;
            f.Host.Combat();
            fought++;
            Assert.True(f.Fought!.State.RoundCounter < 100, $"{id} {f.Fought.State.RoundCounter} rounds");
        }
        Assert.True(fought > 15, $"{fought} monsters");
    }

    /// <summary>DKK-B4: every dragonlance of the item file can be readied and put away; none is cursed.</summary>
    [DkkFact]
    public void A_dragonlance_can_be_put_away()
    {
        var dir = DkkData.Open();
        var word = GoldBox.Data.Dkk.DkkProgram.Open(dir)!.ItemWords().Single(w => w.Value == "Dragonlance").Key;
        byte lanceWord = byte.Parse(string.Concat(word.Reverse().TakeWhile(char.IsDigit).Reverse()));
        var lances = dir.ItemTemplates()!.Chunk(17).Where(t => t.Length == 17 && t[1..4].Contains(lanceWord)).ToList();
        Assert.NotEmpty(lances);
        foreach (var template in lances)
        {
            var rig = new DkkFightFixture(1, 1, (26, 1));
            var f = rig.Create();
            var lance = new byte[0x3F];
            template.CopyTo(lance, 0x2E);
            Assert.Equal(0, lance[0x36]);
            lance[0x34] = 0;
            var c = rig.Party[0];
            c[CreatureField.ItemUsability] |= f.Items[lance[0x2E], 13]; // one of a class that may use it
            foreach (var worn in c.Items)
                worn[0x34] = 0;
            f.RecalculateStats(c);
            c.Items.Add(lance);
            Assert.Equal(ReadyRefusal.None, f.ReadyItem!(c, lance).Refusal);
            Assert.Equal(1, lance[0x34]);
            f.RecalculateStats(c);
            Assert.Equal(ReadyRefusal.None, f.ReadyItem(c, lance).Refusal);
            Assert.Equal(0, lance[0x34]);
            Assert.False(lance[0x3E] == 0x80 && c.HasEffect(lance[0x3D]));
        }
    }

    /// <summary>DQK-B12: a mage who hits an enemy is unharmed, but for a target behind a Fire Shield (effect 112), which gives back twice
    /// the blow.</summary>
    [DqkFact]
    public void A_mage_who_hits_an_enemy_is_hurt_by_a_fire_shield_alone()
    {
        foreach (bool shield in (bool[])[false, true])
        {
            int hits = 0, hurt = 0;
            DqkFightTests.Play(DqkFightTests.Game('A', (1, 1)), f =>
            {
                var map = (CombatMap)f.Geometry!;
                var foe = f.List.Single(c => c[FightRules.Hostile] == 1);
                var mage = f.List.First(c => c[FightRules.Hostile] == 0 && c[CreatureField.Levels + 5] > 0);
                foe.Effects.Clear();
                if (shield)
                    foe.Effects.Add(Effect(112));
                var at = map.Position(mage);
                map.SetSlotPosition(map.Slot(foe), at.X + 1, at.Y);
                map.Rebuild();
                for (int i = 0; i < 200; i++)
                {
                    (foe[FightRules.Status], foe[FightRules.InPlay], foe.Hp) = (0, 1, 200);
                    (mage[FightRules.Status], mage[FightRules.InPlay], mage.Hp) = (0, 1, 200);
                    f.Record(mage)[CombatRecord.AttackPhase] = 1;
                    mage[FightRules.AttacksLeft + 1] = 1;
                    f.State.Current = mage;
                    f.MakeAttack(mage, foe);
                    int dealt = 200 - foe.Hp;
                    hits += dealt > 0 ? 1 : 0;
                    hurt += mage.Hp < 200 ? 1 : 0;
                    if (!shield)
                        Assert.Equal(200, mage.Hp);
                }
            });
            Assert.True(hits > 5, $"{hits} hits");
            Assert.Equal(shield, hurt > 0);
        }
    }

    /// <summary>GSF-B5: an invisible member can't be picked by an enemy who does not see the invisible; one who does (effect 0x18) may.</summary>
    [GtsfFact]
    public void An_invisible_member_is_no_target_for_who_cannot_see_him()
    {
        var (g, kit) = GtsfGame.New();
        g.Memory.Write(g.Memory.Profile.Cells.ViewFlag, 0);
        for (int id = 1; id < 128 && g.Encounter.State.Monsters.Count == 0; id++)
            g.Encounter.LoadMonster((ushort)id, 4, 0);
        var f = kit.Create(g.Memory, g.Encounter.State, g.Rng.Next, GtsfGame.Area(g));
        var foe = f.List.First(c => c[FightRules.Hostile] != 0);
        var member = f.List.First(c => c[FightRules.Hostile] == 0);
        foe.Effects.Clear();
        f.State.Current = foe;
        Assert.True(FightMoves.CanTarget(f, foe, member));
        member.Effects.Add(Effect(FightRules.InvisibilityEffect));
        Assert.False(FightMoves.CanTarget(f, foe, member));
        foe.Effects.Add(Effect(0x18));
        Assert.True(FightMoves.CanTarget(f, foe, member));
    }
}
