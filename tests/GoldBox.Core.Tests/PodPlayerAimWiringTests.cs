using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// A PoD fight's menu Aim and the player's spell aim run PoD's own player aim (PoD <c>tpov_00a1:3713</c> through
/// <see cref="PodAim.PlayerAimRun"/>, the pick <c>tpov_00a1:1f46</c> with ai 0 through <see cref="PodAim.Pick"/>) on the
/// menu's chooser (FightMenu.PodAim.cs), not the shared or SotSB aim.
/// </summary>
public class PodPlayerAimWiringTests
{
    private const int Rec = 0x1FE;

    /// <summary>A chooser that answers the aim and the walk from scripts and logs what it was shown.</summary>
    private sealed class AimChooser(Queue<AimKey> aims, Queue<ManualInput> walk, bool allyYes = false) : IFightMenuChooser
    {
        public List<AimView> Aims { get; } = [];
        public List<ManualView> Walk { get; } = [];
        public int AllyAsked { get; private set; }
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => FightCommand.End;
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => MoveInput.Escape;
        public AimKey ChooseAim(FightMenu menu, AimView view)
        {
            Aims.Add(view);
            return aims.Count > 0 ? aims.Dequeue() : AimKey.Exit;
        }
        public ManualInput ChooseManual(FightMenu menu, ManualView view)
        {
            Walk.Add(view);
            return walk.Count > 0 ? walk.Dequeue() : ManualInput.Exit;
        }
        public bool ConfirmFlee(FightMenu menu) => false;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally)
        {
            AllyAsked++;
            return allyYes;
        }
        public int? Spell { get; init; }
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => Spell;
        public List<FightNotice> Notices { get; } = [];
        public void Notice(FightNotice notice, EclCharacter? who) => Notices.Add(notice);
    }

    private static EclCharacter Creature(byte side, string name)
    {
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod) { Name = name };
        c.Record[PodFightRecord.Side] = side;
        c.Record[PodFightRecord.InPlay] = 1;
        c[FightRules.Hostile] = side;
        c[FightRules.Hp] = 20;
        return c;
    }

    /// <summary>A PoD fight on an open map: the aimer (party, side 0) at (10, 10), an ally at (11, 10) and an enemy at
    /// (13, 10); PoD's aim unit as the kit wires it.</summary>
    private static (Fight Fight, EclCharacter Me, EclCharacter Ally, EclCharacter Enemy) Build(SpellTable? spells = null,
        int allyX = 11, int enemyX = 13, Func<ushort, ushort>? random = null, bool podRolls = false)
    {
        var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16], new byte[16],
            new byte[4], new byte[8], new byte[8], new byte[60]);
        var map = new CombatMap(tables) { Pod = true, Sotsb = true };
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var me = Creature(0, "Me");
        var ally = Creature(0, "Ally");
        var enemy = Creature(1, "Enemy");
        (EclCharacter C, int X)[] placed = [(me, 10), (ally, allyX), (enemy, enemyX)];
        for (int i = 0; i < placed.Length; i++)
        {
            memory.Party.Members.Add(placed[i].C);
            map.SetSlotCreature(i + 1, placed[i].C);
            map.SetSlotPosition(i + 1, placed[i].X, 10);
            map.SetSlotSize(i + 1, 1);
        }
        map.SlotCount = placed.Length;
        map.Rebuild();
        var table = spells ?? new SpellTable(new Dictionary<int, SpellInfo>(), 0x7F);
        var fx = new EffectHandlers(_ => 0) { PodRolls = podRolls, InCombat = podRolls };
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), random ?? (_ => 0),
            new EndActionsController(), map, fx) { Program = FightProgram.Cotab, Sotsb = true, Pod = true };
        fight.Spells = new FightSpells(table, fx, _ => 0) { Pod = true, Cotab = true };
        fight.PodAim = new PodAim(fight, table) { RangeSeam = s => ((FightSpells)fight.Spells).Range(s) };
        foreach (var (c, _) in placed)
            fight.List.Add(c);
        fight.State.Current = me;
        return (fight, me, ally, enemy);
    }

    [Fact]
    public void The_menus_Aim_in_a_PoD_fight_runs_PoD_tpov_00a1_3713()
    {
        var (fight, me, _, _) = Build();
        var chooser = new AimChooser(new([AimKey.Next, AimKey.Exit]), new());
        var menu = new FightMenu(fight, me, chooser);
        bool done = menu.Aim();
        Assert.False(done);
        // PoD's Aim (attack mode 1, the weapon's range: none, 1): its list is the creatures the target test passes, the
        // aimer first (its own target none; own side no: the ally is left out), so Next goes to the enemy; the menu's
        // square is the candidate's
        Assert.Equal(1, fight.PodAim!.AimState);
        Assert.Equal(2, chooser.Aims.Count);
        Assert.Same(me, chooser.Aims[0].Candidate);
        Assert.Equal((10, 10), chooser.Aims[0].Square);
        Assert.True(chooser.Aims[0].Attack);
        Assert.False(chooser.Aims[0].TargetOffered); // not on the aimer in attack mode
        Assert.Equal(1, chooser.Aims[0].Range);
        Assert.Equal("Enemy", chooser.Aims[1].Candidate?.Name);
        Assert.Equal((13, 10), chooser.Aims[1].Square);
    }

    [Fact]
    public void The_walk_in_a_PoD_Aim_answers_with_PoD_tpov_00a1_2de8s_keys_and_the_ally_attack_asks_and_can_be_refused()
    {
        var (fight, me, ally, _) = Build();
        // Manual, one step east onto the ally (the walk's target test passes on another of the side with own side yes)
        var chooser = new AimChooser(new([AimKey.Manual, AimKey.Exit]), new([new ManualInput(2), ManualInput.Target]));
        var menu = new FightMenu(fight, me, chooser);
        bool done = menu.Aim();
        Assert.Equal(2, chooser.Walk.Count);
        Assert.Equal((10, 10), (chooser.Walk[0].X, chooser.Walk[0].Y));
        Assert.Equal((11, 10), (chooser.Walk[1].X, chooser.Walk[1].Y));
        Assert.Same(ally, chooser.Walk[1].Creature);
        Assert.True(chooser.Walk[1].TargetOffered);
        // Target on the ally: PoD's ally question (tpov_00a1:2a57 from :2ca5), answered no: not done, nothing attacked
        Assert.Equal(1, chooser.AllyAsked);
        Assert.False(done);
        Assert.False(fight.PodAllyAttacked);
    }

    private sealed class RollCalls(Fight fight, List<string> log) : PodAttackCalls(fight)
    {
        public override bool Roll(EclCharacter att, EclCharacter def, byte defense)
        {
            log.Add("roll");
            return false;
        }
    }

    [Fact]
    public void Target_on_an_adjacent_enemy_in_a_PoD_Aim_makes_one_attack_with_one_note()
    {
        // the enemy next to the aimer (11, 10), the ally further (14, 10): Next, Target (offered: within the bare
        // hand's range 1); an enemy: no question; tpov_00a1:182a once (the flank count) and :18b9 (one roll)
        var (fight, me, _, enemy) = Build(allyX: 14, enemyX: 11);
        me[CreatureField.Attacks] = 1;
        fight.Record(me)[CombatRecord.AttackPhase] = 1;
        var log = new List<string>();
        fight.PodCalls = new RollCalls(fight, log);
        var chooser = new AimChooser(new([AimKey.Next, AimKey.Target]), new());
        var menu = new FightMenu(fight, me, chooser);
        int flank = fight.Record(enemy)[CombatRecord.FlankCount];
        menu.Aim();
        Assert.True(chooser.Aims[1].TargetOffered);
        Assert.Equal(0, chooser.AllyAsked);
        Assert.Equal(["roll"], log);
        Assert.Equal(flank + 1, fight.Record(enemy)[CombatRecord.FlankCount]);
        Assert.Equal(1, fight.Record(me)[CombatRecord.MadeAttack]);
    }

    [Fact]
    public void A_player_cast_in_a_PoD_fight_aims_through_PoD_tpov_00a1_1f46_and_hands_its_pick_to_the_spell_unit()
    {
        // spell 1: area byte 1 (two picks), range 5
        var spells = new SpellTable(new Dictionary<int, SpellInfo>
        {
            [1] = new SpellInfo(0, 1, 5, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 1, 0),
        }, 0x7F);
        var (fight, me, _, enemy) = Build(spells);
        // first aim: Next (the enemy), Target; second aim: Exit (the pick ends)
        var chooser = new AimChooser(new([AimKey.Next, AimKey.Target, AimKey.Exit]), new());
        var menu = new FightMenu(fight, me, chooser);
        var (picked, targets, square) = menu.AimSpell(1);
        Assert.True(picked);
        Assert.Equal(["Enemy"], targets.Select(t => t.Name));
        Assert.Equal((13, 10), square);
        Assert.False(chooser.Aims[0].Attack); // a spell's aim: attack mode 0
        Assert.Null(fight.Record(me).Other); // :1e3e: the target := the last aim's result (none: Exit)
        var fs = (FightSpells)fight.Spells;
        Assert.True(fs.Pick(fight, me, 1, targets, square));
        Assert.Equal([enemy], fs.Targets.Select(t => t!));
        Assert.Equal((13, 10), fs.Aim);
    }

    [Fact]
    public void The_turn_menus_Cast_in_a_PoD_fight_runs_PoD_tpov_00a1_24cd_on_the_turn_order()
    {
        // spell 2: casting time 6 (t = 2): begun; the caster (initiative 6 → 4) moves down past the enemy (5), not the
        // ally (1), and its slot runs again
        var spells = new SpellTable(new Dictionary<int, SpellInfo>
        {
            [2] = new SpellInfo(0, 1, 5, 0, 0, 0, 0, 0, 0, 0, 0, 1, 6, 0, 1, 0),
        }, 0x7F);
        var (fight, me, ally, enemy) = Build(spells);
        fight.Record(me).InitiativeValue = 6;
        fight.Record(enemy).InitiativeValue = 5;
        fight.Record(ally).InitiativeValue = 1;
        fight.SetSotsbTurn([me, enemy, ally], 0);
        var chooser = new AimChooser(new(), new()) { Spell = 2 };
        var menu = new FightMenu(fight, me, chooser);
        Assert.True(new PodMenuCalls(menu).Cast(me));
        Assert.Equal([FightNotice.BeginsCasting], chooser.Notices);
        Assert.Equal(2, fight.Record(me)[CombatRecord.SpellCast]);
        Assert.Equal(4, fight.Record(me).InitiativeValue);
        Assert.Equal(["Enemy", "Me", "Ally"], fight.PodOrder.Select(c => c.Name));
        Assert.Equal(0, fight.PodSlot); // DS:B011 − 1: slot 1 runs again (the enemy now)
    }

    [Fact]
    public void An_aim_left_without_a_cast_hands_nothing_to_the_next_pick()
    {
        var spells = new SpellTable(new Dictionary<int, SpellInfo>
        {
            [1] = new SpellInfo(0, 1, 5, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 1, 0),
        }, 0x7F);
        var (fight, me, ally, enemy) = Build(spells);
        var menu = new FightMenu(fight, me, new AimChooser(new([AimKey.Exit]), new()));
        Assert.False(menu.AimSpell(1).Picked);
        var fs = (FightSpells)fight.Spells;
        // another caster's pick (the AI's, an item's) is its own, and the handed pick is gone after it
        Assert.True(fs.Pick(fight, ally, 1, [enemy], null));
        Assert.Equal([enemy], fs.Targets.Select(t => t!));
        Assert.Null(fs.PodPlayerPick);
    }

    /// <summary>Faerie Fire 0x4F: mode 5 (the budget: the casting level, 6 here), effect 7, no save.</summary>
    private static SpellTable BudgetSpell() => new(new Dictionary<int, SpellInfo>
    {
        [0x4F] = new SpellInfo(1, 1, 12, 0, 10, 0, 5, 0, 0, 4, 7, 1, 0, 0, 1, 0),
    }, 0x7F);

    /// <summary>The hold loop PoD tpov_00bb:1ae5 counts the last target as saved; play only does so when it went over the budget
    /// (sizes 4 + 4 above 6), so the pick has to say it did. Sizes 1 + 1: the player leaves the aim, both are taken.</summary>
    [Theory]
    [InlineData(4, true)]
    [InlineData(1, false)]
    public void The_players_budget_pick_spares_the_last_target_only_over_the_budget(int size, bool over)
    {
        var (fight, me, ally, enemy) = Build(BudgetSpell());
        ally[0x1EF] = 1; // both others enemies: Next goes from one to the other
        ally[0x131] = enemy[0x131] = (byte)size;
        var fs = (FightSpells)fight.Spells;
        fs.Effects.CurrentCharacter = () => me;
        var keys = new Queue<AimKey>([AimKey.Next, AimKey.Target, AimKey.Next, AimKey.Target, AimKey.Exit]);
        var menu = new FightMenu(fight, me, new AimChooser(keys, new()));
        bool said = false;
        Assert.True(fs.CastNow(fight, me, 0x4F, () =>
        {
            var (picked, targets, square) = menu.AimSpell(0x4F);
            bool found = picked && fs.Pick(fight, me, 0x4F, targets, square);
            said = fs.CotabPickOverBudget;
            return found;
        }));
        Check(fs, said, over);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(1, false)]
    public void The_computers_budget_pick_spares_the_last_target_only_over_the_budget(int size, bool over)
    {
        int roll = 0; // the search's start in its list of two: one, then the other
        var (fight, me, ally, enemy) = Build(BudgetSpell(), random: sides => (ushort)(sides == 2 ? roll++ & 1 : 0));
        me[0x1EF] = 1; // against both others
        enemy[0x1EF] = 0;
        ally[0x131] = enemy[0x131] = (byte)size;
        var fs = (FightSpells)fight.Spells;
        fs.Effects.CurrentCharacter = () => me;
        bool said = false;
        Assert.True(fs.CastNow(fight, me, 0x4F, () =>
        {
            bool found = fs.Effects.PodFightPick(fight, fs, 0x4F);
            said = fs.CotabPickOverBudget;
            return found;
        }));
        Check(fs, said, over);
    }

    /// <summary>The breaths turn the breather to its first target after the line (<c>tpov_00bb:652d</c>, <c>:6728</c>, <c>:6874</c> call
    /// <c>tpov_0135:0baf</c>); before s232 it kept its facing.</summary>
    [Theory]
    [InlineData(0x53)] // a cone
    [InlineData(0x5A)] // the poison breath
    [InlineData(0x5B)] // the thrown lightning
    public void A_breath_turns_the_breather_to_its_target(byte id)
    {
        var (fight, me, ally, enemy) = Build(BudgetSpell(), podRolls: true);
        var fs = (FightSpells)fight.Spells;
        fs.Effects.UsePodEngine();
        fs.Effects.Attach(fight);
        fs.Effects.PodSpellPickSeam = (s, _) =>
        {
            s.Targets.Clear();
            s.Targets.Add(enemy);
            s.Aim = (13, 10); // straight east of (10, 10)
            return true;
        };
        fs.Effects.CurrentCharacter = () => me;
        fight.Record(me)[CombatRecord.Facing] = 6; // west
        ally[0x1EF] = 1;
        fs.Effects.PodRun(id, me, [id, 0, 0, 3, 0, 0, 0, 0, 0], false);
        Assert.Empty(fs.Effects.Diagnostics);
        Assert.Equal(2, fight.Record(me)[CombatRecord.Facing]);
    }

    /// <summary>An item used by a creature the computer runs takes PoD's own pick <c>tpov_00a1:1f46</c>, not Curse's (before s232).</summary>
    [Fact]
    public void A_computers_item_cast_takes_PoDs_pick()
    {
        var (fight, me, _, enemy) = Build(BudgetSpell());
        var fs = (FightSpells)fight.Spells;
        fs.Effects.CurrentCharacter = () => me;
        int asked = 0;
        fs.Effects.PodSpellPickSeam = (s, spell) =>
        {
            asked = spell;
            s.Targets.Clear();
            s.Targets.Add(enemy);
            return true;
        };
        Assert.True(fight.PodItemCast(me, 0x4F, ai: true, item: true));
        Assert.Equal(0x4F, asked);
        Assert.NotNull(EffectHandlers.FindEffect(enemy, 7));
    }

    private static void Check(FightSpells fs, bool said, bool over)
    {
        Assert.Equal(over, said);
        Assert.False(fs.CotabPickOverBudget); // used by the hold loop
        var lit = fs.Targets.Select(t => EffectHandlers.FindEffect(t!, 7) is not null).ToList();
        Assert.Equal([true, !over], lit);
    }

    [PodFact]
    public void A_kit_made_PoD_fight_aims_through_PoDs_player_aim()
    {
        // the fight as GoldBox.Data's PoD kit builds it for the Client (PodFight.Kit → FightKit.Create): its PoD aim
        // unit and map make the menu take PoD's routines (FightMenu.PodAiming)
        var p = PodProgram.Open(PodData.Dir!) ?? throw new InvalidOperationException("no GAME.EXE");
        var kit = PodFight.Kit(p, new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]))!;
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        var fight = kit.Create(memory, new EncounterState(), _ => 0, new FightStartArea());
        Assert.NotNull(fight.PodAim);
        var map = Assert.IsType<CombatMap>(fight.Map);
        for (int x = 0; x < CombatArena.Width; x++)
            for (int y = 0; y < CombatArena.Height; y++)
                map.Arena[x, y] = 0x45; // the outdoor ground
        var me = Creature(0, "Me");
        var enemy = Creature(1, "Enemy");
        map.SetSlotCreature(1, me);
        map.SetSlotPosition(1, 10, 10);
        map.SetSlotSize(1, 1);
        map.SetSlotCreature(2, enemy);
        map.SetSlotPosition(2, 12, 10);
        map.SetSlotSize(2, 1);
        map.SlotCount = 2;
        map.Rebuild();
        fight.List.Add(me);
        fight.List.Add(enemy);
        fight.State.Current = me;
        var chooser = new AimChooser(new([AimKey.Next, AimKey.Exit]), new());
        Assert.False(new FightMenu(fight, me, chooser).Aim());
        Assert.Equal(1, fight.PodAim!.AimState);                  // PoD's Aim ran (DS:AAE5)
        Assert.Equal("Enemy", chooser.Aims[1].Candidate?.Name);   // its list: own side left out
        Assert.Equal(0, chooser.Aims[0].Lit);                     // Next lit (DS:AAE5 = 1)
    }
}
