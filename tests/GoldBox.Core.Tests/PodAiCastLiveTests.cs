using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's AI cast on the live path (s186 lane B): the fight the game builds (the fight hook <see cref="PodHostScreens.Fight"/>
/// on the gate save <c>dragons</c>, the kit's <see cref="PodKitAiCalls"/>) with the hostiles given every spell the AI may
/// pick (table byte 0x0B ≠ 0, priority byte 0x0D above 0) and made NPCs (+0x147 ≥ 0x80). Before the wiring
/// <c>tpov_00a1:24cd</c> answered 0 and no PoD monster ever cast; now a hostile announces a cast, and the handlers' host
/// reports no call without a host.
/// </summary>
[Collection("PodHostScreens")] // the static fight hooks (RunFight)
public class PodAiCastLiveTests
{
    [PodFact]
    public void Hostile_casters_cast_through_pods_ai_on_the_live_fight()
    {
        if (Run(_ => true) is not var (fx, casts, _))
            return;
        Assert.Contains(casts, x => x.Caster[FightRules.Hostile] == 1);
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("no host yet", StringComparison.Ordinal));
    }

    /// <summary>Only spells with a casting time (byte 0x0C div 3 above 0): the AI begins them (the line, combat +0, the
    /// caster down the turn order) and casts them at its next turn (<c>tpov_00bb:121c</c> from <c>tpov_0062:000f</c>).</summary>
    [PodFact]
    public void Begun_spells_are_cast_at_the_casters_next_turn()
    {
        if (Run(s => s.CastTime / 3 > 0) is not var (fx, casts, begun))
            return;
        Assert.Contains(begun, x => x.Caster[FightRules.Hostile] == 1);
        Assert.Contains(casts, x => begun.Contains(x));
        Assert.DoesNotContain(fx.Diagnostics, d => d.Contains("no host yet", StringComparison.Ordinal));
    }

    /// <summary>
    /// The handlers' host on the live fight (s186 lane B): the summoned hammer 0x17 (the item add tpov_00ec:19de and the
    /// ready tpov_00aa:1845 on the current character), a gaze 0x46 (DS:AB3E's pick tpov_00a1:1f46) and the charm 0x4D
    /// (the map squares, the area search tpov_0130:08d7 and DS:A6E8's creature) run with no call left without a host.
    /// </summary>
    [PodFact]
    public void Handlers_host_answers_hammer_gaze_and_charm_on_the_live_fight()
    {
        if (PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return;
        var g = PodFightHostingTests.FromSave("dragons", new PodGameTests.QueuePlayer());
        Fight? seen = null;
        EclCharacter? charmed = null;
        PodHostScreens.RunFight = f =>
        {
            if (seen is not null)
                return;
            seen = f;
            var fx = Assert.IsType<EffectHandlers>(f.Effects);
            var member = f.List.First(c => c[FightRules.Hostile] == 0);
            var monster = f.List.First(c => c[FightRules.Hostile] == 1);
            foreach (var it in member.Items)
                it[0x34] = 0; // no weapon readied: the hammer is readied
            f.RecalculateStats(member);
            f.State.Current = member;
            int before = member.Items.Count;
            fx.PodRun(0x17, member, null, false);
            Assert.Equal(before + 1, member.Items.Count);
            Assert.Equal(1, member.Items[^1][0x34]);
            f.State.Current = monster;
            fx.PodRun(0x46, monster, null, false);
            fx.PodRun(0x4D, monster, null, false);
            charmed = monster;
            Assert.NotNull(f.Record(monster).Other);
            Assert.NotSame(monster, f.Record(monster).Other);
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.NotNull(charmed);
        var effects = Assert.IsType<EffectHandlers>(seen!.Effects);
        Assert.DoesNotContain(effects.Diagnostics, d => d.Contains("no host yet", StringComparison.Ordinal));
    }

    /// <summary>The gaze 0x3A (stones) in a fight played to its end, the pick the fight's own: the hostile creatures' gazes
    /// strike the party and nobody of their own side. The other gaze on that code, 0x72, stands in no class and never runs.</summary>
    [PodFact]
    public void Hostile_gazes_strike_the_party_in_a_played_fight()
    {
        if (PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return;
        var g = PodFightHostingTests.FromSave("dragons", new PodGameTests.QueuePlayer());
        bool ran = false;
        PodHostScreens.RunFight = f =>
        {
            if (ran)
                return;
            ran = true;
            var fx = Assert.IsType<EffectHandlers>(f.Effects);
            Assert.Null(fx.PodSpellPickSeam);
            var struck = new List<EclCharacter>();
            var monsters = f.List.Where(c => c[FightRules.Hostile] == 1).ToList();
            foreach (var m in monsters)
                m.Effects.Add([0x3A, 0, 0, 0, 0, 0, 0, 0, 0]);
            void Look()
            {
                foreach (var c in f.List)
                    if (!struck.Contains(c) && c[FightRules.Status] == 7)
                        struck.Add(c);
            }
            fx.Event += (_, _) => Look();
            f.AiMoveStarting = _ => Look();
            f.Run();
            Look();
            Assert.NotEmpty(struck);
            Assert.DoesNotContain(struck, monsters.Contains);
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
    }

    private static (EffectHandlers Fx, List<(EclCharacter Caster, int Spell)> Casts, List<(EclCharacter Caster, int Spell)> Begun)?
        Run(Func<SpellInfo, bool> filter)
    {
        if (PodFightHostingTests.Fixture(Path.Combine("pod", "dosbox-v1.10", "saves", "dragons", "SAVGAMA.PTY")) is null)
            return null;
        var player = new PodGameTests.QueuePlayer();
        var g = PodFightHostingTests.FromSave("dragons", player);
        Fight? seen = null;
        var casts = new List<(EclCharacter Caster, int Spell)>();
        var begun = new List<(EclCharacter Caster, int Spell)>();
        PodHostScreens.RunFight = f =>
        {
            if (seen is not null)
                return;
            seen = f;
            var fs = Assert.IsType<FightSpells>(f.Spells);
            var ids = Enumerable.Range(1, fs.Table.Size)
                .Where(s => fs.Table[s].WhenCast != 0 && fs.Table[s].AiPriority > 0 && filter(fs.Table[s]))
                .Select(s => (byte)s).ToList();
            Assert.NotEmpty(ids);
            foreach (var c in f.List.Where(c => c[FightRules.Hostile] == 1))
            {
                c[PodAi.Npc] = 0xB2;
                for (int k = 0; k < ids.Count && k < PodAi.SpellSlots; k++)
                    c[PodAi.Spells + 1 + k] = ids[k];
            }
            fs.Announce = (c, s) => casts.Add((c, s));
            // the Client's hooks on the AI (CombatPlayer): lines, panel, refusals, the move prompt
            var ai = Assert.IsType<FightKit.AllQuickController>(f.Controller).Ai;
            ai.Message = (_, _) => { };
            ai.PanelRedrawn = _ => { };
            ai.ReadyNotice = (_, _, _) => { };
            f.AiMoveStarting = _ => { };
            fs.Event += (c, s, e) =>
            {
                if (e == EffectEvent.BeginsCasting)
                    begun.Add((c, s));
            };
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
        Assert.NotNull(seen);
        Assert.DoesNotContain(seen!.Diagnostics, d => d.Contains("times in one round", StringComparison.Ordinal));
        return (Assert.IsType<EffectHandlers>(seen!.Effects), casts, begun);
    }
}
