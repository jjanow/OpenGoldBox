using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's scripted fights on the host (docs/re/pod-combat.md "Hosting"): the DOSBox-X test saves <c>dragons</c> /
/// <c>family</c> (traces fight_gate_dragons / fight_family_hostage) run their scripts to COMBAT; LOADMON's loader
/// PoD <c>tpov_0055:0367</c> builds the monsters, the fight hook PoD <c>tpov_005f:010e</c> places them.
/// </summary>
[Collection("PodHostScreens")] // the static fight hooks (PodHostScreens.RunFight / StatRecalc / Chooser)
public class PodFightHostingTests
{
    internal static string? Fixture(string rel)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", rel);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    /// <summary>An item's power goes on when it is readied and off when it is put away, in a fight and outside one: handler 0x7F
    /// (<see cref="EffectHandlers.PodItemPower"/>), not the effect's own.</summary>
    internal static void PowerOnAndOff(PodGame g, byte effect)
    {
        var (who, item) = g.Memory.Party!.Members.Where(m => !m.HasEffect(effect)).SelectMany(m => m.Items.Where(i => i[0x34] != 0).Select(i => (m, i))).First();
        Assert.False(who.HasEffect(effect));
        item[0x36] = 0; // not cursed
        item[0x3D] = effect;
        item[0x3E] = 0x80;
        Off();
        Assert.False(who.HasEffect(effect));
        On();
        Off();
        On(); // and in a fight
        Assert.Equal(ReadyRefusal.None, PodReady.ReadyInFight(who, item, g.Recalc!, g.Effects).Refusal);
        Assert.False(who.HasEffect(effect));

        void On()
        {
            Assert.Equal(ReadyRefusal.None, PodReady.ReadyInFight(who, item, g.Recalc!, g.Effects).Refusal);
            Assert.NotEqual(0, item[0x34]);
            Assert.Single(who.Effects, e => e[0] == effect);
        }
        void Off()
        {
            g.Vm.PodUnready!(who, item); // the host's own calls, as on the Items page
            g.Recalc!.Stat(who, g.PartyModifier); // the hands count again
            Assert.Equal(0, item[0x34]);
            Assert.False(who.HasEffect(effect));
        }
    }

    [PodFact]
    public void A_readied_items_power_goes_on_and_off()
    {
        if (Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is not null)
            PowerOnAndOff(FromSave("dragons", new PodGameTests.QueuePlayer()), 0x4B);
    }

    internal static PodGame FromSave(string save, IPodPlayer player, bool folder = true)
    {
        var pty = Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", save, "SAVGAMA.PTY"))!;
        var g = new PodGame(GoldBox.Data.Module.GameModule.OpenContent(PodGameTests.Module()), player, 1);
        g.LoadOriginal(File.ReadAllBytes(pty), n => File.Exists(Path.Combine(PodData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(PodData.Dir!, n)) : null, 'A');
        if (folder)
            g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        PodHostScreens.Attach(g.Hooks);
        return g;
    }

    [PodFact]
    public void Dragons_save_starts_the_gate_fight_with_loadmons_monsters()
    {
        if (Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return;
        var player = new PodGameTests.QueuePlayer();
        var g = FromSave("dragons", player);
        Fight? seen = null;
        byte? ahead = null;
        var lines = new List<string>();
        var basilisks = new List<(int Status, int InPlay, int Size, (int, int) At)>();
        var auto = new List<(int Side, bool Npc, int Auto)>();
        PodHostScreens.RunFight = f =>
        {
            if (seen is not null)
                return; // the gate fight only (after it the step after combat lets the script go on to its next fight)
            seen = f;
            ahead = PodHostScreens.FreeAhead(g);
            var map = Assert.IsType<CombatMap>(f.Geometry);
            foreach (var c in g.Memory.Party!.Members)
                lines.Add($"{c.Name} hp {c[CreatureField.Hp]} hostile {c[CreatureField.Hostile]} at {map.Position(c)}");
            foreach (var c in f.List)
                auto.Add((c.Record[PodLeadership.Side], c.Record[PodLeadership.Npc] > 0x7F, c.Record[PodLeadership.Autocombat]));
            foreach (var c in f.List.Where(c => c.Name.StartsWith("GREAT BASILISK", StringComparison.Ordinal)))
                basilisks.Add((c.Record[PodFightSetUp.Status], c[FightRules.InPlay], map.SlotSize(map.Slot(c)), map.Position(c)));
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.DoesNotContain("refused FIGHT", player.Log);
        Assert.NotNull(seen);
        // PoD tpov_0055:03d7 as the fight starts: at Kuto's gate (14, 11) facing W the wall test tpov_012a:05b9 finds the
        // gate (wall 14), so no square ahead is free; the placement that follows matches DOSBox-X
        // (Gate_fight_placement_with_the_team_bug_kept_matches_dosbox). (Read after Begin, as before s178, it measured the
        // square the script leaves the party on after the fight.)
        Assert.Equal((byte)0, ahead);
        // the party (6), then LOADMON x3: 4 white dragons, 15 black mages, 7 Phlanarian allies (trace fight_gate_dragons)
        // and COMBAT's terrain fighters PoD tpov_0055:1740 (EclVm.PodFightSetUp.cs, ported after this test was written):
        // 10 great basilisks, status 9 (tpov_0055:1740). The placement tpov_0065:184c places a status 9 creature and takes it
        // out of play with size 0 (pod-combat.md section 2), so its square stays free and the next one takes it too: the
        // basilisks stand three or four to a square, out of play. The program's way: the fight start oracle
        // (PodFightStartProgramTests, 600 cases with status 9 creatures) gives the same stacked slots.
        Assert.Equal(42, lines.Count);
        Assert.Equal(10, lines.Count(l => l.StartsWith("GREAT BASILISK", StringComparison.Ordinal)));
        Assert.Equal(10, basilisks.Count);
        Assert.All(basilisks, b => Assert.Equal((9, 0, 0), (b.Status, b.InPlay, b.Size)));
        Assert.Equal("(37, 19) x4, (22, 6) x3, (30, 9) x3",
            string.Join(", ", basilisks.GroupBy(b => b.At).Select(k => $"{k.Key} x{k.Count()}")));
        Assert.Equal(29, lines.Count(l => l.Contains("hostile 1")));
        // PoD tpov_00a1:4943 before the start (PodLeadership, wired in FightKit.Create): the party's own characters are
        // the player's (+0x1F0 = 0), every creature of the other side is under the AI
        Assert.NotEmpty(auto);
        Assert.All(auto.Where(a => a.Side == 0 && !a.Npc), a => Assert.Equal(0, a.Auto));
        Assert.All(auto.Where(a => a.Side != 0), a => Assert.Equal(1, a.Auto));
        Assert.DoesNotContain(lines, l => l.EndsWith("at (-1, -1)", StringComparison.Ordinal) || l.EndsWith("at (255, 255)", StringComparison.Ordinal));
    }

    /// <summary>The gate fight runs to its end headless (the kit's controller for every side): PoD's rounds, effects
    /// with the combat record view, the end of the fight.</summary>
    [PodFact]
    public void Dragons_fight_runs_headless_to_its_end()
    {
        if (Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return;
        var player = new PodGameTests.QueuePlayer();
        var g = FromSave("dragons", player);
        var effects = new List<int>();
        g.Hooks.Sound = (music, n) => { if (!music) effects.Add(n); }; // root:5a00 (s192: the fight had no sink)
        Fight? seen = null;
        int fled = 0;
        PodHostScreens.RunFight = f =>
        {
            seen = f;
            f.Run();
            fled = f.List.Count(c => c[FightRules.Hostile] == 1 && c[FightRules.Status] == 3 && c[FightRules.Hp] > 0);
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.NotNull(seen);
        var fx = Assert.IsType<EffectHandlers>(seen!.Effects);
        Assert.NotNull(fx.PodEngine);
        // the fight ends by the program's own rules: a side out, or 15 rounds with no attack (the round limit,
        // Fight.Pod.cs); headless every member acts through PoD's AI tpov_0062 with its stand-ins (pod-combat-ai.md
        // section 21); seed 1 ends with the hostile side out: the hostiles' +0x147 = 0x80 and global byte 0x1A = 0 make
        // the morale tpov_0062:11e7 send them fleeing once their side is hurt (pod-combat.md "Headless"), so most flee
        Assert.True(seen.Rounds < 1000);
        Assert.Equal(0, seen.State.TeamCount[1]);
        Assert.True(seen.State.TeamCount[0] > 0);
        Assert.True(fled > 0);
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("tpov_00ec:2c22", StringComparison.Ordinal));
        // the fight's sounds are PoD's own effects (PodSoundWords): hits DS:3DF8 among them, nothing outside the table
        Assert.IsType<PodFightSound>(seen.State.Sound);
        Assert.Contains(GoldBox.Core.Sound.PodSoundWords.Hit, effects);
        Assert.All(effects, e => Assert.Contains(e, new[] { 2, 5, 6, 7, 8, 9, 10, 11, 12 }));
        // then COMBAT's after-combat step PoD tpov_004f:145f (PodHostScreens.AfterCombat): the party is not gone, the
        // summary is shown and the monsters leave the list; headless the loot is left
        var after = Assert.IsType<PodAfterCombatState>(PodHostScreens.LastAfterCombat);
        Assert.Equal(0, after.PartyGone);
        Assert.Empty(g.Vm.PodMonsters);
        Assert.Contains(player.Log, l => l == "key" || l.Contains("Press button", StringComparison.OrdinalIgnoreCase)); // the summary's wait
    }

    /// <summary>The gate (spell 126, PoD <c>tpov_00bb:62b4</c>) cast by a party member from save <c>gate_summon</c>: two
    /// of the ten great basilisks waiting (status 9, COMBAT's terrain fighters <c>tpov_0055:1740</c>) come in on the
    /// caster's side (+0x1EF := 0), and from the next round each takes its own turn through PoD's AI and attacks the
    /// hostiles. Seed 1's black mages kill the 45-HP basilisks within round 0, so the test gives them 250 HP once in.</summary>
    [PodFact]
    public void Gated_basilisks_take_party_side_turns_and_attack_the_hostiles()
    {
        if (Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "gate_summon", "SAVGAMA.PTY")) is null)
            return;
        var g = FromSave("gate_summon", new PodGameTests.QueuePlayer());
        bool cast = false, ran = false;
        var gated = new List<EclCharacter>();
        var turns = new HashSet<EclCharacter>();
        var targets = new List<EclCharacter>();
        PodHostScreens.RunFight = f =>
        {
            f.TurnStarted = c =>
            {
                if (gated.Contains(c))
                    turns.Add(c);
                if (cast || !c.Name.StartsWith("CLARISSA", StringComparison.Ordinal))
                    return;
                cast = true;
                ran = ((FightSpells)f.Spells).PodCastNowAi(f, c, 126);
                foreach (var b in f.List.Where(b => b.Name.StartsWith("GREAT BASILISK", StringComparison.Ordinal) && b[FightRules.Status] == 0))
                {
                    gated.Add(b);
                    b[FightRules.Hp] = 250;
                }
            };
            f.AttackStarting = (a, d) => { if (gated.Contains(a)) targets.Add(d); };
            f.Run();
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.True(ran);
        Assert.Equal(2, gated.Count);
        Assert.All(gated, b => Assert.Equal(0, b[FightRules.Hostile]));
        Assert.Equal(2, turns.Count);
        Assert.NotEmpty(targets);
        Assert.All(targets, d => Assert.Equal(1, d[FightRules.Hostile]));
    }

    /// <summary>On a PoD map the downed and place paths run PoD's tpov_0135:0f14 / :122b (PodCombatSquares):
    /// a downed party member leaves a body square 0x1F (status not 7), not SotSB's 0x1E / 0x1C (0x1C is PoD's Cloudkill);
    /// put back on its square (PoD tpov_0135:122b, moving) its icon size returns and the ground is restored.</summary>
    [PodFact]
    public void Pod_map_downs_and_places_with_pods_routines()
    {
        if (Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return;
        var g = FromSave("dragons", new PodGameTests.QueuePlayer());
        PodHostScreens.RunFight = f =>
        {
            var map = Assert.IsType<CombatMap>(f.Geometry);
            Assert.True(map.Pod);
            var c = g.Memory.Party!.Members[0];
            c[CreatureField.Status] = 0;
            var (x, y) = map.Position(c);
            byte ground = map.Arena[x, y];
            map.Downed(c, f.State);
            Assert.Equal(0x1F, map.Arena[x, y]); // PoD tpov_0135:0f14: 0x1F unless status 7 (0x1E)
            Assert.Equal(0, map.IconSize(c));
            Assert.Contains(map.Bodies, b => b is not null && ReferenceEquals(b.Creature, c) && b.Terrain == map.GroundPod((byte)x, (byte)y));
            Assert.True(map.TryPlace(c, x, y, true, f.State)); // PoD tpov_0135:122b with lay
            Assert.NotEqual(0, map.IconSize(c));
            Assert.Equal(ground, map.Arena[x, y]);
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
    }

    /// <summary>
    /// The gate fight's placement (PoD tpov_0065:184c) with the original's team-variable bug kept puts the seventh ally at
    /// (26, 12), where DOSBox-X's frame dragons_fight shows a Phlanarian (PodCombatDrawerTests compares the cells); with
    /// the bug fixed (the default, original-bugs.md) it stands at (31, 13) with its team. Every other creature's square is
    /// the same either way.
    /// </summary>
    [PodFact]
    public void Gate_fight_placement_with_the_team_bug_kept_matches_dosbox()
    {
        if (Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return;
        var at = new Dictionary<bool, List<(string, (int, int))>>();
        foreach (bool bug in new[] { false, true })
        {
            FightPlacement.PodKeepPlacementTeamBug = bug;
            try
            {
                var g = FromSave("dragons", new PodGameTests.QueuePlayer());
                PodHostScreens.RunFight = f =>
                {
                    var map = (CombatMap)f.Geometry;
                    at[bug] = [.. g.Memory.Party!.Members.Select(c => (c.Name, map.Position(c)))];
                };
                g.Begin();
            }
            finally
            {
                PodHostScreens.RunFight = null;
                FightPlacement.PodKeepPlacementTeamBug = false;
            }
        }
        Assert.Contains(("PHLANARIAN WAR", (26, 12)), at[true]);
        Assert.DoesNotContain(at[false], x => x.Item2 == (26, 12));
        Assert.Contains(("PHLANARIAN WAR", (31, 13)), at[false]);
        Assert.Equal(at[false].Where(x => x.Item2 != (31, 13)).Order(), at[true].Where(x => x.Item2 != (26, 12)).Order());
    }
}
