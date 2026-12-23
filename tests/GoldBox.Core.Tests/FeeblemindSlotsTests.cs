using GoldBox.Core.Doors;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// The spell slots a class pass takes from an enfeebled member come back when the feeblemind ends (docs/re/original-bugs.md
/// "A dispelled Feeblemind stays"), on the engines play uses: outside fights and in a fight, with each game's own class pass.
/// </summary>
[Collection("PodHostScreens")] // the static fight hook (RunFight)
public sealed class FeeblemindSlotsTests
{
    private const int Cleric = 0, Mage = 5;

    private static PorPlayer Player(Action<EclVm>? configure = null) => new(new ScriptedEclHost { AnswerFallback = new Random(1) },
        new ScriptedEncounterUi { StopWhenInputMissing = true }, new RecordingCombatRunner(), new NoUi(), ConfigureVm: configure);

    /// <summary>A high cleric / mage with a clear mind whose record has been through the class pass.</summary>
    private static EclCharacter Member(CreatureLayout layout, byte level, Action<EclCharacter> pass)
    {
        var c = new EclCharacter(new byte[layout.RecordSize], layout.RecordSize, layout);
        for (int i = 0; i < 6; i++)
            c[CreatureField.Abilities + i] = c[CreatureField.AbilitiesPermanent + i] = 18;
        c[CreatureField.Levels + Cleric] = c[CreatureField.Levels + Mage] = level;
        pass(c);
        return c;
    }

    /// <summary>Enfeebled, a class pass, then the effect leaves: the whole record is as before the feeblemind, and the slots
    /// did go down in between.</summary>
    private static void GivesBack(EffectHandlers fx, EclCharacter c, byte left, Action<EclCharacter> pass, params int[] cut)
    {
        var clear = (byte[])c.Record.Clone();
        EffectHandlers.AddEffect(c, 0x44, 0, left, false);
        c[CreatureField.Abilities + 1] = c[CreatureField.Abilities + 2] = left;
        pass(c);
        Assert.All(cut, at => Assert.True(c[at] < clear[at], $"slot {at:X} not cut"));
        fx.RemoveEffect(c, 0x44);
        Assert.Equal(clear, c.Record);

        // the game's own handler puts the feeblemind on (it may empty the memorized spells: only mind and slots compared)
        EffectHandlers.AddEffect(c, 0x44, 0, 9, true);
        fx.CallHandler(0x44, c, c.Effects[0], false);
        Assert.Equal(left, c[CreatureField.Abilities + 1]);
        pass(c);
        Assert.All(cut, at => Assert.True(c[at] < clear[at], $"slot {at:X} not cut"));
        fx.RemoveEffect(c, 0x44);
        Assert.Equal((18, 18), (c[CreatureField.Abilities + 1], c[CreatureField.Abilities + 2]));
        Assert.All(cut, at => Assert.Equal(clear[at], c[at]));
    }

    private static Fight FightOf(FightKit kit, EclMemory memory) =>
        kit.Create(memory, new EncounterState(), _ => 0, new FightStartArea { Map = new AreaMap(new byte[AreaMap.PlanesLength]) });

    [CotabFact]
    public void Curse()
    {
        var content = new CotabGameDirectory(CotabData.Dir!);
        var g = PorGame.LoadCotabSave(content, PorViewArt.Load(content), Path.Combine(CotabData.Dir!, "SAVGAMA.DAT"),
            Player(vm => GoldBox.Characters.CotabVmHooks.Attach(vm, GoldBox.Characters.CotabProgram.Open(CotabData.Dir!))), 1);
        var pass = g.Vm.CotabClassRecalc!;
        foreach (var fx in new[] { g.OutsideEffects, (EffectHandlers)FightOf(g.Kit!, g.Memory).Effects })
            GivesBack(fx, Member(CreatureLayout.Cotab, 9, pass), 7, pass, 0x12D, 0x12E);
    }

    [SotsbFact]
    public void Silver_blades()
    {
        var content = GameModule.OpenContent(TestImportCache.Import("sotsb-module", SotsbData.Dir!,
            importer: (g, o) => GoldBox.Data.Module.Sotsb.SotsbImporter.Import(g, o)).Dir);
        var g = PorGame.LoadSotsbSave(content, PorViewArt.Load(content), Path.Combine(SotsbData.Dir!, "SAVGAMA.DAT"), Player(), 1);
        var pass = g.Vm.SotsbClassRecalc!;
        foreach (var fx in new[] { g.OutsideEffects, (EffectHandlers)FightOf(g.Kit!, g.Memory).Effects })
            GivesBack(fx, Member(CreatureLayout.Sotsb, 15, pass), 3, pass, 0x132, 0x137, 0x14C, 0x14D);
    }

    [PodFact]
    public void Pools_of_darkness()
    {
        var g = PodGameTests.ShippedA(new PodGameTests.QueuePlayer());
        Action<EclCharacter> pass = g.Recalc!.Class;
        GivesBack(g.Effects, Member(CreatureLayout.Pod, 20, pass), 3, pass, 0x17D, 0x182, 0x194, 0x195, 0x196, 0x197);
    }

    [PodFact]
    public void Pools_of_darkness_in_a_fight()
    {
        var g = PodGameTests.ShippedA(new PodGameTests.QueuePlayer());
        Action<EclCharacter> pass = g.Recalc!.Class;
        g.Vm.PodMonsters.Add(Member(CreatureLayout.Pod, 1, pass));
        bool ran = false;
        PodHostScreens.RunFight = f =>
        {
            ran = true;
            GivesBack((EffectHandlers)f.Effects, Member(CreatureLayout.Pod, 20, pass), 3, pass, 0x17D, 0x182, 0x194, 0x197);
        };
        try
        {
            PodHostScreens.Fight(g);
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.True(ran);
    }

    /// <summary>A level gained while enfeebled: the slots of the new level, and the cleric spells known by them.</summary>
    [PodFact]
    public void Spells_of_a_level_gained_meanwhile_are_known()
    {
        var g = PodGameTests.ShippedA(new PodGameTests.QueuePlayer());
        Action<EclCharacter> pass = g.Recalc!.Class;
        var c = Member(CreatureLayout.Pod, 9, pass);
        Assert.Equal(0, c[0xB2 + PodCampFix.Heal]);
        EffectHandlers.AddEffect(c, 0x44, 0, 3, false);
        c[CreatureField.Abilities + 1] = c[CreatureField.Abilities + 2] = 3;
        c[CreatureField.Levels + Cleric] = 12;
        pass(c);
        Assert.Equal((0, 0), (c[0x182], c[0xB2 + PodCampFix.Heal]));
        g.Effects.RemoveEffect(c, 0x44);
        Assert.True(c[0x182] > 0);
        Assert.Equal(1, c[0xB2 + PodCampFix.Heal]);
    }

    /// <summary>Only what the mind decides changes: a readied item the class pass would take off stays, and so do the saves.</summary>
    [PodFact]
    public void The_rest_of_the_class_pass_stays_away()
    {
        var g = PodGameTests.ShippedA(new PodGameTests.QueuePlayer());
        var c = Member(CreatureLayout.Pod, 20, g.Recalc!.Class);
        c[0xAC] = 1; // THAC0 base
        c[0x17D] = 40; // more than the pass gives: not the feeblemind's
        EffectHandlers.AddEffect(c, 0x44, 0, 3, false);
        c[CreatureField.Abilities + 1] = c[CreatureField.Abilities + 2] = 3;
        g.Effects.RemoveEffect(c, 0x44);
        Assert.Equal((1, 40), (c[0xAC], c[0x17D]));
    }

    /// <summary>FIX as play builds it: the pool heals, and Heal takes a feeblemind away with the mind and the slots back (the
    /// calls out of <c>tpov_006b</c> were left at their stand-ins until s236, so nobody was healed).</summary>
    [PodFact]
    public void Pools_fix_heals_and_ends_a_feeblemind()
    {
        var g = PodGameTests.ShippedA(new PodGameTests.QueuePlayer());
        var c = Member(CreatureLayout.Pod, 20, g.Recalc!.Class);
        var slots = c.Record[0x17D..0x198];
        (c.HpMax, c.Hp) = (60, 10);
        EffectHandlers.AddEffect(c, 0x44, 0, 3, false);
        c[CreatureField.Abilities + 1] = c[CreatureField.Abilities + 2] = 3;
        g.Recalc!.Class(c);
        g.Memory.Party!.Members.Clear();
        g.Memory.Party.Members.Add(c);
        var fix = PodHostScreens.NewFix(g, PodHostScreens.NewRest(g), (_, _) => { });
        var n = new PodCampFix.Counts { Pool = 30, Heal = 1 };
        fix.HandOut(n);
        Assert.Equal((40, 0), (c.Hp, n.Pool));
        fix.Cures(n);
        Assert.False(c.HasEffect(0x44));
        Assert.Equal((18, 18), (c[CreatureField.Abilities + 1], c[CreatureField.Abilities + 2]));
        Assert.Equal(slots, c.Record[0x17D..0x198]);
        (c[CreatureField.Levels + Mage], c[0x15F + Mage]) = (19, 20); // a drained level: FIX's Restoration
        fix.Cures(new PodCampFix.Counts { Restoration = 1 });
        Assert.Equal(20, c[CreatureField.Levels + Mage]);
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
