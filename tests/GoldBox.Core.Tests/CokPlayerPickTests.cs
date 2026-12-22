using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// The player's side of CoK's target pick <c>tpov_0088:2337</c> (<see cref="FightMenu.AimSpell"/>): a cancelled aim ends
/// the picks, a creature aimed at twice and the caster have their own lines, spells 0x17 and 0x31 never take the caster.
/// And the weapon types whose own picture <c>tpov_0088:1a45</c> flies. Plain unit tests on a made-up fight.
/// </summary>
public class CokPlayerPickTests
{
    private const int Rec = 0x199;

    private sealed class AimChooser(params AimKey[] aims) : IFightMenuChooser
    {
        private readonly Queue<AimKey> _aims = new(aims);
        public int Left => _aims.Count;
        public List<(FightNotice Notice, string? Who)> Notices { get; } = [];
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => FightCommand.End;
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => MoveInput.Escape;
        public AimKey ChooseAim(FightMenu menu, AimView view) => _aims.Dequeue();
        public bool ConfirmFlee(FightMenu menu) => false;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => false;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
        public void Notice(FightNotice notice, EclCharacter? who) => Notices.Add((notice, who?.Name));
    }

    private static (Fight Fight, EclCharacter Me, EclCharacter Enemy) Build()
    {
        var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16], new byte[16],
            new byte[4], new byte[8], new byte[8], new byte[60]);
        var map = new CombatMap(tables) { Cok = true };
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
        EclCharacter Creature(byte side, string name)
        {
            var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cok) { Name = name };
            c[FightRules.InPlay] = 1;
            c[FightRules.Hostile] = side;
            c[FightRules.Hp] = 20;
            memory.Party.Members.Add(c);
            return c;
        }
        var me = Creature(0, "Me");
        var enemy = Creature(1, "Enemy");
        map.SetSlotCreature(1, me);
        map.SetSlotPosition(1, 10, 10);
        map.SetSlotSize(1, 1);
        map.SetSlotCreature(2, enemy);
        map.SetSlotPosition(2, 13, 10);
        map.SetSlotSize(2, 1);
        map.SlotCount = 2;
        map.Rebuild();
        // three picks (area byte 2), fixed range 5
        var info = new SpellInfo(0, 1, 5, 0, 0, 0, 2, 0, 0, 0, 0, 1, 0, 0, 1, 0);
        var spells = new SpellTable(new Dictionary<int, SpellInfo> { [0x17] = info, [0x31] = info, [0x20] = info }, 0x6D);
        var fx = new EffectHandlers(_ => 0);
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), _ => 0,
            new EndActionsController(), map, fx) { Program = FightProgram.Cotab, Cok = true };
        fight.Spells = new FightSpells(spells, fx, _ => 0) { Cotab = true, Cok = true };
        fight.List.Add(me);
        fight.List.Add(enemy);
        fight.State.Current = me;
        return (fight, me, enemy);
    }

    [Fact]
    public void A_cancelled_aim_ends_the_picks_and_keeps_what_was_taken()
    {
        var (fight, me, enemy) = Build();
        var chooser = new AimChooser(AimKey.Next, AimKey.Target, AimKey.Exit, AimKey.Target);
        var (picked, targets, _) = new FightMenu(fight, me, chooser).AimSpell(0x20);
        Assert.True(picked);
        Assert.Equal([enemy], targets);
        Assert.Equal(1, chooser.Left); // the third pick is never asked
        var none = new AimChooser(AimKey.Exit, AimKey.Target);
        Assert.False(new FightMenu(fight, me, none).AimSpell(0x20).Picked);
        Assert.Equal(1, none.Left);
    }

    [Theory]
    [InlineData(0x17)]
    [InlineData(0x31)]
    public void Spells_17_and_31_never_take_the_caster(int spell)
    {
        var (fight, me, enemy) = Build();
        var chooser = new AimChooser(AimKey.Target, AimKey.Next, AimKey.Target, AimKey.Exit);
        var (picked, targets, _) = new FightMenu(fight, me, chooser).AimSpell(spell);
        Assert.True(picked);
        Assert.Equal([enemy], targets);
        Assert.Equal([(FightNotice.SotsbCannotTargetSelf, "Me")], chooser.Notices);
    }

    [Fact]
    public void A_repeat_is_refused_with_its_own_line_for_the_caster()
    {
        var (fight, me, enemy) = Build();
        var chooser = new AimChooser(AimKey.Target, AimKey.Target, AimKey.Next, AimKey.Target, AimKey.Next, AimKey.Target,
            AimKey.Exit);
        var (picked, targets, _) = new FightMenu(fight, me, chooser).AimSpell(0x20);
        Assert.True(picked);
        Assert.Equal([me, enemy], targets); // another spell takes the caster once
        Assert.Equal([(FightNotice.SotsbCannotTargetSelf, "Me"), (FightNotice.AlreadyTargeted, "Enemy")], chooser.Notices);
    }

    [Theory]
    [InlineData(0x1C, 1)]
    [InlineData(0x1D, 1)]
    [InlineData(0x2F, 0)] // Curse's types
    [InlineData(0x65, 0)]
    public void The_readied_weapon_itself_flies_for_types_1C_and_1D(byte type, int flights)
    {
        var (fight, me, enemy) = Build();
        var weapon = new byte[0x3F];
        weapon[0x2E] = type;
        weapon[CombatRules.ItemEquipped] = 1;
        me.Items.Add(weapon);
        int seen = 0;
        fight.State.Flight = _ => seen++;
        fight.MakeAttack(me, enemy);
        Assert.Equal(flights, seen);
    }
}
