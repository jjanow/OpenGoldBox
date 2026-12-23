using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Handlers 74–77, 84 and 121 (docs/re/spells-effects.md "Handlers 73–139"), which need combat slots or the fight and
/// are not in the emulated fixture: hand-made fights on the player's combat tables.
/// </summary>
public class EffectHandlersHoldsTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private sealed class Script(params ushort[] values)
    {
        private int _i;
        public ushort Next(ushort sides) => _i < values.Length ? values[_i++] : (ushort)0;
    }

    private static readonly Lazy<CombatTables> Tables = new(() => PorCombatTables.Open(PorData.Open())!);

    private static EclCharacter Creature(byte hostile, byte hp = 20)
    {
        var c = new EclCharacter();
        c[FightRules.InPlay] = 1;
        c[FightRules.Hostile] = hostile;
        c[FightRules.Hp] = hp;
        c[FightRules.HpMax] = hp;
        c[FightRules.Size] = 1;
        for (int i = 0; i < 5; i++)
            c[EffectHandlers.Saves + i] = 15;
        return c;
    }

    /// <summary>Two creatures side by side on an open arena (slots 1 and 2), the engine attached.</summary>
    private static (Fight Fight, EffectHandlers Fx, EclCharacter A, EclCharacter B) Setup(Script s, int bx = 11)
    {
        var map = new CombatMap(Tables.Value);
        for (int y = 0; y < CombatArena.Height; y++)
            for (int x = 0; x < CombatArena.Width; x++)
                map.Arena[x, y] = 23;
        var a = Creature(1);
        var b = Creature(0);
        map.SetSlotCreature(1, a);
        map.SetSlotPosition(1, 10, 10);
        map.SetSlotSize(1, 1);
        map.SetSlotCreature(2, b);
        map.SetSlotPosition(2, bx, 10);
        map.SetSlotSize(2, 1);
        map.SlotCount = 3;
        map.Rebuild();
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange([b, a]);
        var fx = new EffectHandlers(s.Next);
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable([]), s.Next, new EndActionsController(), map, fx);
        fx.Attach(fight);
        fight.Record(a).Other = b;
        return (fight, fx, a, b);
    }

    [PorFact]
    public void Blood_drain_attaches_drains_1d4_each_action_and_lets_go_when_full()
    {
        // 76: attach (0x4B, 207 minutes = 12 drains' worth, param = slot 2) and hold the victim (0x3A, movement 0)
        var (fight, fx, a, b) = Setup(new Script(3, 3, 3));
        EffectHandlers.AddEffect(a, 76, 0, 0xFF, false);
        fx.Trigger(2, a, fight.State);
        var node = EffectHandlers.FindEffect(a, 0x4B)!;
        Assert.Equal(0xCF, node[1]);
        Assert.Equal(2, node[3]);
        Assert.NotNull(EffectHandlers.FindEffect(b, 0x3A));
        // 75 at its action start: 1d4 = 4 non-weapon damage, minutes − 4 × 16
        fx.Trigger(FightRules.TriggerActionStart, a, fight.State);
        Assert.Equal(16, b[FightRules.Hp]);
        Assert.Equal(0xCF - 0x40, node[1]);
        // 0x8F ÷ 16 = 8 > 4: again; then 0x4F ÷ 16 = 4, not above 4: the drain ends and the victim is let go
        fx.Trigger(FightRules.TriggerActionStart, a, fight.State);
        fx.Trigger(FightRules.TriggerActionStart, a, fight.State);
        Assert.Equal(8, b[FightRules.Hp]);
        Assert.Null(EffectHandlers.FindEffect(a, 0x4B));
        Assert.Null(EffectHandlers.FindEffect(b, 0x3A));
        Assert.Equal(1, fight.Record(a)[CombatRecord.Turned]);
    }

    [PorFact]
    public void A_hold_takes_only_a_victim_weaker_than_Strength_19()
    {
        var (fight, fx, a, b) = Setup(new Script());
        EffectHandlers.AddEffect(a, 77, 0, 0xFF, false);
        b[EffectHandlers.Str] = 19;
        fx.CallHandler(77, a, EffectHandlers.FindEffect(a, 77), false);
        Assert.Null(EffectHandlers.FindEffect(a, 0x4A));
        b[EffectHandlers.Str] = 18;
        fx.CallHandler(77, a, EffectHandlers.FindEffect(a, 77), false);
        Assert.Equal(2, EffectHandlers.FindEffect(a, 0x4A)![3]);
        Assert.NotNull(EffectHandlers.FindEffect(b, 0x3A));
        // the victim drops: the hold ends at the holder's next action start (removal call frees the victim)
        b[FightRules.InPlay] = 0;
        fx.Trigger(FightRules.TriggerActionStart, a, fight.State);
        Assert.Null(EffectHandlers.FindEffect(a, 0x4A));
        Assert.Null(EffectHandlers.FindEffect(b, 0x3A));
    }

    [PorFact]
    public void Acid_breath_fires_once_on_a_quarter_chance_within_4_squares()
    {
        // 1d100 = 26: nothing
        var (fight, fx, a, b) = Setup(new Script(25));
        EffectHandlers.AddEffect(a, 0x50, 0, 0xFF, false);
        EffectHandlers.AddEffect(a, 121, 0, 0xFF, false);
        fx.Trigger(0x0E, a, fight.State);
        Assert.NotNull(EffectHandlers.FindEffect(a, 121));
        // 1d100 = 25, 8d4 = 8 × 4 = 32, save 1d20 = 20 (made): halved to 16; record and the acid bite 0x50 go
        (fight, fx, a, b) = Setup(new Script(24, 3, 3, 3, 3, 3, 3, 3, 3, 19), 12);
        b[FightRules.Hp] = 40;
        EffectHandlers.AddEffect(a, 0x50, 0, 0xFF, false);
        EffectHandlers.AddEffect(a, 121, 0, 0xFF, false);
        fx.Trigger(0x0E, a, fight.State);
        Assert.Equal(24, b[FightRules.Hp]);
        Assert.Null(EffectHandlers.FindEffect(a, 121));
        Assert.Null(EffectHandlers.FindEffect(a, 0x50));
    }

    [PorFact]
    public void Charm_gaze_charms_a_target_that_fails_its_save_and_is_no_spell_afterwards()
    {
        // save 1d20 = 2 (fails with −2): charm 0x0B, param = hostile 1 × 128 + 12, and the charm handler takes it
        var (fight, fx, a, b) = Setup(new Script(1), 14);
        EffectHandlers.AddEffect(a, 84, 0, 0xFF, false);
        fx.Trigger(0x0E, a, fight.State);
        Assert.Equal(0, fx.Cells.Spell); // the program leaves 10, and the next weapon hit passes for a spell
        var charm = EffectHandlers.FindEffect(b, 0x0B)!;
        Assert.Equal(0x8C + 0x20, charm[3]); // the charm handler's first call adds 0x20 + hostile × 64 (0 here)
        Assert.Equal(1, b[FightRules.Hostile]);

        (fight, fx, a, b) = Setup(new Script(1), 14);
        fx.MirrorAsProgram = true;
        EffectHandlers.AddEffect(a, 84, 0, 0xFF, false);
        fx.Trigger(0x0E, a, fight.State);
        Assert.Equal(10, fx.Cells.Spell);
    }

    /// <summary>
    /// Original bug, fixed (docs/re/original-bugs.md "held for good"): the holding attack puts 0x3A on the victim without
    /// an end and only the holder's own record takes it off, at its death or its next action. A fight that ends before
    /// that leaves it: movement 0 in every later fight. The end of the fight takes it off, however it ends.
    /// </summary>
    [PorTheory]
    [InlineData("victim fled", CreatureStatus.Fled, false)]
    [InlineData("victim down when it ends", CreatureStatus.Dying, false)]
    [InlineData("holder fled", CreatureStatus.Okay, false)]
    [InlineData("party destroyed", CreatureStatus.Dead, false)]
    [InlineData("duel", CreatureStatus.Okay, true)]
    public void A_held_member_is_free_again_after_the_fight(string how, CreatureStatus status, bool duel)
    {
        var (fight, fx, a, b) = Setup(new Script());
        EffectHandlers.AddEffect(a, 77, 0, 0xFF, false);
        fx.CallHandler(77, a, EffectHandlers.FindEffect(a, 77), false);
        output.WriteLine(how);
        if (how == "holder fled")
        {
            a[CombatRules.InPlay] = 0;
            a[CombatRules.Status] = (byte)CreatureStatus.Fled;
        }
        b[CombatRules.InPlay] = (byte)(status == CreatureStatus.Okay ? 1 : 0);
        b[CombatRules.Status] = (byte)status;
        Assert.NotNull(EffectHandlers.FindEffect(b, AfterCombat.HeldEffect)); // left over, as the program leaves it
        EffectHandlers.AddEffect(b, 0x12, 100, 0, false);                      // another effect stays

        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange([b, a]);
        var state = new EncounterState { Duel = duel };
        state.NotParty.Add(a);
        EncounterHost.WriteCell(memory, AfterCombat.PartySize, 1);
        new AfterCombat(memory, state, _ => 0, []).Run();
        Assert.Null(EffectHandlers.FindEffect(b, AfterCombat.HeldEffect));
        Assert.NotNull(EffectHandlers.FindEffect(b, 0x12));
    }

    /// <summary>Saves and characters from before the fix are freed on loading; nothing in the game's data gives 0x3A
    /// for a reason: no monster, no spell (the holding attacks alone do).</summary>
    [PorFact]
    public void Loading_frees_a_held_member_and_nothing_else_in_the_game_gives_the_effect()
    {
        var content = PorData.Open();
        var spells = content.Program()!.Spells()!;
        Assert.DoesNotContain(Enumerable.Range(1, SpellTable.Count), i => spells[i].Effect == AfterCombat.HeldEffect);
        for (int disk = 1; disk <= 8; disk++)
            for (int id = 0; id < 256; id++)
                Assert.DoesNotContain(content.Monster(disk, (byte)id)?.Effects ?? [], e => e[0] == AfterCombat.HeldEffect);

        var tmp = Directory.CreateTempSubdirectory("goldbox-held-");
        try
        {
            var doc = GoldBox.Data.Module.Por.PorEngineSave.FromFolders(File.ReadAllBytes(content.Find("SAVGAMA.DAT")!), "SAVGAMA.DAT",
                GoldBox.Data.Module.Por.PorEngineSave.Identity(content), content.LoadBlock, [content.Root]);
            var c = GoldBox.Data.Module.Por.PorEngineSave.Character(doc.Party![0]);
            int effects = c.Effects.Count;
            EffectHandlers.AddEffect(c, AfterCombat.HeldEffect, 0, 0xFF, false);
            EffectHandlers.AddEffect(c, AfterCombat.HeldEffect, 0, 0xFF, false);
            doc.Party[0] = GoldBox.Data.Module.Por.PorEngineSave.Character(c, "A");
            var path = Path.Combine(tmp.FullName, "a.json");
            GoldBox.Data.Module.Por.PorEngineSave.Write(path, doc);
            var player = new PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
                new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new ScriptedAreaUi());
            var g = PorGame.LoadAtPartyMenu(content, PorViewArt.Load(content), path, player, 1);
            Assert.Equal(effects, g.Memory.Party!.Members[0].Effects.Count);
            Assert.Null(EffectHandlers.FindEffect(g.Memory.Party.Members[0], AfterCombat.HeldEffect));

            var roster = new PorRoster(tmp.FullName);
            roster.Save(c, null);
            Assert.Equal(effects, roster.Load(c.Name)!.Effects.Count);
        }
        finally
        {
            tmp.Delete(recursive: true);
        }
    }

    /// <summary>Mirror Image takes a weapon hit (original bug, fixed: docs/re/original-bugs.md): 1d(images + 1) above 1
    /// costs an image and the damage is 0; 1 is a hit on the caster; the last image takes the effect with it.</summary>
    [PorFact]
    public void Mirror_Image_takes_weapon_hits()
    {
        // each hit: 1d6 damage, then 1d(images + 1)
        var (fight, fx, a, b) = Setup(new Script(4, 1, 4, 0, 4, 1, 4));
        a[FightRules.DamageDice + 1] = 1;
        a[FightRules.DamageSides + 1] = 6;
        EffectHandlers.AddEffect(b, 0x1C, 20, 2, false);
        int Hit() => FightRules.WeaponDamage(a, b, 1, false, fight.State, fight.Random, fx);
        Assert.Equal(0, Hit());
        Assert.Equal(1, EffectHandlers.FindEffect(b, 0x1C)![3]);
        Assert.Equal(5, Hit());
        Assert.Equal(1, EffectHandlers.FindEffect(b, 0x1C)![3]);
        Assert.Equal(0, Hit());
        Assert.Null(EffectHandlers.FindEffect(b, 0x1C));
        Assert.Equal(5, Hit());
        // an area spell passes the images, as in the program
        (fight, fx, a, b) = Setup(new Script(1));
        EffectHandlers.AddEffect(b, 0x1C, 20, 2, false);
        fx.Cells.Spell = 0x33;
        fx.Cells.MultiTarget = 1;
        fight.State.PendingDamage = 9;
        fx.CallHandler(0x1C, b, EffectHandlers.FindEffect(b, 0x1C), false);
        Assert.Equal(9, fight.State.PendingDamage);
    }
}
