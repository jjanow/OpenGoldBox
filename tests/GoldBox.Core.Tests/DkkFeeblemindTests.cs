using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights' Feeblemind as Curse's (user, s236; docs/re/original-bugs.md): effect 0x3D, Intelligence and Wisdom 7 while it lasts,
/// no draining touch; Dispel Magic, Heal and FIX give the mind and the spell slots back, and a save keeps it all.
/// </summary>
public sealed class DkkFeeblemindTests
{
    private const byte Mind = EffectHandlers.DkkFeeblemindEffect, DrainingTouch = 0x44;

    private static (byte, byte) MindOf(EclCharacter c) => (c[CreatureField.Abilities + 1], c[CreatureField.Abilities + 2]);

    private static byte[] Slots(EclCharacter c) => c.Record[CreatureLayout.Dkk.Offset(CreatureField.ClericSlots)..][..0x20];

    /// <summary>The spell on <paramref name="t"/> until it fails its save.</summary>
    private static void Enfeeble(Fight fight, EclCharacter caster, EclCharacter t)
    {
        for (int tries = 0; tries < 200 && !t.HasEffect(Mind); tries++)
            Cast(fight, caster, FightSpells.DkkFeeblemind, t);
        Assert.True(t.HasEffect(Mind));
    }

    private static void Cast(Fight fight, EclCharacter caster, byte spell, EclCharacter t)
    {
        var spells = Assert.IsType<FightSpells>(fight.Spells);
        spells.Bind(fight);
        spells.Targets.Clear();
        spells.Targets.Add(t);
        fight.State.Current = caster;
        spells.Effects.Cells.Spell = spell;
        spells.Routine(spell, caster);
        spells.Effects.Cells.Spell = 0;
    }

    private static EclCharacter Cleric(DkkFightFixture f)
    {
        var c = f.Party.First(m => m[CreatureField.Levels] > 0);
        c[CreatureField.Abilities + 2] = c[CreatureField.AbilitiesPermanent + 2] = 18; // a bonus to lose
        f.Kit.CokRecalc!.Class(c);
        return c;
    }

    [DkkFact]
    public void A_played_fight_with_an_enfeebled_member()
    {
        var f = new DkkFightFixture(3, 1, (1, 2));
        var c = Cleric(f);
        var mind = (c[CreatureField.AbilitiesPermanent + 1], c[CreatureField.AbilitiesPermanent + 2]);
        int turns = 0, touches = 0;
        var lines = new List<string?>();
        f.Starting = fight =>
        {
            var fx = Assert.IsType<EffectHandlers>(fight.Effects);
            fx.Event += (who, e) =>
            {
                if (ReferenceEquals(who, c))
                    lines.Add(fx.EffectText);
            };
            Enfeeble(fight, f.Monsters[0], c);
            Assert.Equal((7, 7), MindOf(c));
            Assert.Contains(EffectTexts.CotabStupid, lines);
            Assert.False(c.HasEffect(DrainingTouch));
            fx.HandlerObserver = (id, who, _, _) =>
            {
                turns += id == Mind && ReferenceEquals(who, c) ? 1 : 0;
                touches += id == DrainingTouch ? 1 : 0;
            };
        };
        f.Host.Combat();
        Assert.True(turns > 0, "class 15 never asked it"); // each of its turns: no casting
        Assert.Equal(0, touches);
        if (c.HasEffect(Mind))
            Assert.Equal((7, 7), MindOf(c));
        else
            Assert.Equal(mind, MindOf(c));
    }

    [DkkFact]
    public void The_turn_leaves_no_casting()
    {
        var f = new DkkFightFixture(3, 1, (1, 2));
        var c = Cleric(f);
        var fight = f.Create();
        Enfeeble(fight, f.Monsters[0], c);
        var rec = fight.Record(c);
        rec[CombatRecord.CastAllowed] = 1;
        fight.Effects.Trigger(15, c, fight.State);
        Assert.Equal(0, rec[CombatRecord.CastAllowed]);
    }

    /// <summary>Dispel Magic, Heal and a plain removal: the mind and the slots a class pass took are back.</summary>
    [DkkTheory]
    [InlineData(0)]
    [InlineData(41)]
    [InlineData(53)]
    public void Whatever_ends_it_gives_the_mind_back(byte spell)
    {
        var f = new DkkFightFixture(5, 1, (1, 2));
        var c = Cleric(f);
        var fight = f.Create();
        var (mind, slots) = (MindOf(c), Slots(c));
        Enfeeble(fight, f.Monsters[0], c);
        f.Kit.CokRecalc!.Class(c);
        Assert.NotEqual(slots, Slots(c));
        if (spell == 0)
            ((EffectHandlers)fight.Effects).RemoveEffect(c, Mind);
        for (int tries = 0; tries < 200 && c.HasEffect(Mind); tries++)
            Cast(fight, c, spell, c);
        Assert.False(c.HasEffect(Mind));
        Assert.Equal(mind, MindOf(c));
        Assert.Equal(slots, Slots(c));
    }

    [DkkFact]
    public void Mind_Blank_keeps_it_off()
    {
        var f = new DkkFightFixture(5, 1, (1, 2));
        var c = Cleric(f);
        var fight = f.Create();
        var mind = MindOf(c);
        EffectHandlers.AddEffect(c, 0x3A, 60, 0, false);
        for (int k = 0; k < 50; k++)
            Cast(fight, f.Monsters[0], FightSpells.DkkFeeblemind, c);
        Assert.False(c.HasEffect(Mind) || c.HasEffect(DrainingTouch));
        Assert.Equal(mind, MindOf(c));
    }

    /// <summary>Saved with the feeblemind, loaded, and only then taken away by FIX, on the engine of the camp.</summary>
    [DkkFact]
    public void A_save_keeps_it_and_FIX_ends_it()
    {
        var content = GameModule.OpenContent(TestImportCache.Import("dkk-module", DkkData.Dir!, importer: (g, o) => DkkImporter.Import(g, o)).Dir);
        PorGame Load(string path) => PorGame.LoadDkkSave(content, PorViewArt.Load(content), path, new PorPlayer(
            new ScriptedEclHost { AnswerFallback = new Random(1) }, new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi()), 1);
        var g = Load(Path.Combine(DkkData.Dir!, "SAVGAMA.PTY"));
        int at = g.Memory.Party!.Members.FindIndex(m => m[CreatureField.Levels] > 0);
        var c = g.Memory.Party.Members[at];
        c[CreatureField.Abilities + 2] = c[CreatureField.AbilitiesPermanent + 2] = 18;
        g.Vm.CokClassRecalc!(c);
        var (mind, slots) = (MindOf(c), Slots(c));
        EffectHandlers.AddEffect(c, Mind, 0, 9, false);
        g.OutsideEffects.CallHandler(Mind, c, null, false);
        Assert.Equal((7, 7), MindOf(c));

        var dir = Directory.CreateTempSubdirectory("gb-dkk-feeble").FullName;
        try
        {
            var path = Path.Combine(dir, "a.json");
            PorEngineSave.Write(path, g.SaveDkkDocument('A'));
            var back = Load(path);
            c = back.Memory.Party!.Members[at];
            Assert.True(c.HasEffect(Mind));
            Assert.Equal((7, 7), MindOf(c));
            Assert.NotEqual(slots, Slots(c)); // the load's class pass counts Wisdom 7
            var healer = back.Memory.Party.Members[0];
            DkkRecord.SetCaster(healer.Record, true);
            healer[CreatureField.ClericSlots + 5] = 1; // a level-6 slot for the Heal
            back.Memory.Party.Members[1].Hp--; // FIX does nothing for a party that misses no hit point
            var spells = new CampSpells(new SpellTable(new Dictionary<int, SpellInfo>()), _ => false) { Cok = true, Dkk = true };
            var fix = new DkkCampFix(new CampRest(back.Memory, new CampState(), spells, _ => 0, (_, _) => { }, _ => false), _ => 0)
            {
                RemoveEffect = (m, id, _) => back.OutsideEffects.RemoveEffect(m, id),
                QuietRest = () => false,
            };
            fix.Run(null!);
            Assert.False(c.HasEffect(Mind));
            Assert.Equal(mind, MindOf(c));
            if (at != 0)
                Assert.Equal(slots, Slots(c));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    /// <summary>The temple's Heal and the shell's REPAIR on the engine of the town.</summary>
    [DkkTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_temple_ends_it(bool repair)
    {
        var f = new DkkFightFixture(5, 1, (1, 2));
        var c = Cleric(f);
        var fight = f.Create();
        var (mind, slots) = (MindOf(c), Slots(c));
        Enfeeble(fight, f.Monsters[0], c);
        f.Kit.CokRecalc!.Class(c);
        var temple = new DkkTemple(new TempleCalls((EffectHandlers)fight.Effects));
        if (repair)
            temple.Repair([c], Shell.Rules1992.RepairRule.Totsf);
        else
            temple.Run(DkkTemple.Cure.Heal, c);
        Assert.False(c.HasEffect(Mind));
        Assert.Equal(mind, MindOf(c));
        Assert.Equal(slots, Slots(c));
    }

    private sealed class TempleCalls(EffectHandlers fx) : IDkkTempleCalls
    {
        public bool Ask(EclCharacter c, DkkTemple.Text line) => false;
        public void Say(EclCharacter c, DkkTemple.Text line) { }
        public void RemoveEffect(EclCharacter c, byte id, bool locked) => fx.RemoveEffect(c, id);
        public void Recalculate(EclCharacter c, int which) => fx.CotabRecalculate(which, c);
        public void RestoreHitPoints(EclCharacter c, int amount) { }
        public void RemoveCurse(EclCharacter c) { }
        public byte Dice(int sides, int count) => 1;
        public CokTraining? Training => null;
        public void RecalculateClass(EclCharacter c) { }
    }

    /// <summary>The gaze's spell cell (docs/re/original-bugs.md): left at 10 by the program, a globe then stops weapon hits.</summary>
    [DkkFact]
    public void The_charm_gaze_leaves_no_spell_behind()
    {
        foreach (bool asProgram in new[] { false, true })
        {
            int gazes = 0;
            var left = new HashSet<byte>();
            for (int monster = 1; monster < 128; monster++)
            {
                var f = new DkkFightFixture((uint)monster, 2, (monster, 2));
                if (!f.Monsters.Any(m => m.HasEffect(81)))
                    continue;
                f.Starting = fight =>
                {
                    var fx = (EffectHandlers)fight.Effects;
                    fx.MirrorAsProgram = asProgram;
                    fx.Event += (_, _) => gazes += fx.EffectText == DkkEffectTexts.Gazes ? 1 : 0;
                    fx.TriggerObserver = (cls, _) =>
                    {
                        if (cls == 5) // a weapon blow
                            left.Add(fx.Cells.Spell);
                    };
                };
                f.Host.Combat();
            }
            Assert.True(gazes > 0);
            Assert.Equal(asProgram, left.Contains(10));
        }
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
