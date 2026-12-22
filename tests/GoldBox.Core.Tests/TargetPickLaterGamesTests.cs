using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's and SotSB's own ways in the shared fight code, read s233: Curse's target pick <c>tpov_008d:2231</c> (a failed
/// aim ends the picks), SotSB's <c>tpov_00c9:1fa1</c> for the computer's casts, Curse's placement <c>tpov_0121:115a</c>, the
/// fight start freeing the PIC set and COMBAT leaving the sprite flag. Made-up data, no game files.
/// </summary>
public class TargetPickLaterGamesTests
{
    private const int Three = 1, Budget = 0x51, NotSelf = 0x17;

    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    private sealed class ExitAim : IFightMenuChooser
    {
        public int Aims { get; private set; }
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => FightCommand.End;
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => MoveInput.Escape;
        public AimKey ChooseAim(FightMenu menu, AimView view)
        {
            Aims++;
            return AimKey.Exit;
        }
        public bool ConfirmFlee(FightMenu menu) => false;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => false;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
    }

    private static CombatMap Map(bool cotab)
    {
        var icon = new byte[64];
        Array.Fill(icon, (byte)0xFF);
        icon[8] = icon[9] = 0; // size 1: one cell
        var terrain = new byte[64 * 4];
        for (int i = 0; i < 64; i++)
            terrain[i * 4] = 1;
        return new CombatMap(new CombatTables(terrain, icon, new byte[16], new byte[16], [7, 2, 3, 6], new byte[8], new byte[8], new byte[60])) { Cotab = cotab };
    }

    private static (Fight Fight, FightSpells Spells, List<EclCharacter> All) Build(FightProgram program, bool sotsb = false)
    {
        var layout = sotsb ? CreatureLayout.Sotsb : program == FightProgram.Cotab ? CreatureLayout.Cotab : CreatureLayout.Por;
        var info = new SpellInfo(0, 1, 10, 0, 0, 0, 2, 0, 0, 0, 0, 1, 0, 1, 1, 0); // area 2: three picks, offensive
        var table = new SpellTable(new Dictionary<int, SpellInfo> { [Three] = info, [NotSelf] = info, [Budget] = info with { Area = 5 } }, 100);
        var all = new List<EclCharacter>();
        var map = Map(program == FightProgram.Cotab && !sotsb);
        for (int i = 0; i < 4; i++)
        {
            var c = new EclCharacter(new byte[0x1C0], 0x1C0, layout) { [FightRules.Hostile] = (byte)(i == 0 ? 0 : 1), [FightRules.InPlay] = 1 };
            c[FightRules.Hp] = 10;
            all.Add(c);
            map.SetSlotCreature(i + 1, c);
            map.SetSlotPosition(i + 1, 20 + i, 10);
            map.SetSlotSize(i + 1, 1);
        }
        map.SlotCount = 5;
        map.Rebuild();
        var fight = new Fight(new EclMemory(), new EncounterState(), new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]),
            _ => 0, new Idle(), map) { Program = program, Sotsb = sotsb };
        var fx = new EffectHandlers(_ => 0) { Cotab = program == FightProgram.Cotab, Sotsb = sotsb };
        var spells = new FightSpells(table, fx, _ => 3) { Cotab = program == FightProgram.Cotab };
        fight.Spells = spells;
        return (fight, spells, all);
    }

    [Fact]
    public void A_failed_aim_ends_curses_computer_picks()
    {
        var (fight, spells, all) = Build(FightProgram.Cotab);
        int asked = 0;
        spells.CokAimSeam = (who, _) =>
        {
            fight.Record(who).Other = asked == 0 ? all[1] : all[2];
            return ++asked != 2; // the second search finds nobody; a third would
        };
        Assert.True(spells.PickAuto(fight, all[0], Three));
        Assert.Equal([all[1]], spells.Targets);
        Assert.Equal(2, asked);
    }

    [Theory]
    [InlineData(FightProgram.Cotab, 1)]
    [InlineData(FightProgram.Por, 3)]
    public void A_cancelled_aim_ends_the_players_picks_in_curse_and_uses_one_up_in_por(FightProgram program, int aims)
    {
        var (fight, _, all) = Build(program);
        var chooser = new ExitAim();
        Assert.False(new FightMenu(fight, all[0], chooser).AimSpell(Three).Picked);
        Assert.Equal(aims, chooser.Aims);
    }

    [Fact]
    public void The_computers_cast_in_sotsb_picks_with_sotsbs_routine()
    {
        var (fight, spells, all) = Build(FightProgram.Cotab, sotsb: true);
        // the caster is refused for spell 0x17
        spells.SotsbAcquireSeam = (who, _) => (fight.Record(who).Other = all[0]) is not null;
        Assert.False(spells.PickAuto(fight, all[0], NotSelf));
        // the budget reads SotSB's level byte +0xEE, not Curse's +0xE5: 2d4 = 8 against 4 + 8
        foreach (var c in all)
            c.Record[0xEE] = 3;
        all[2].Record[0xEE] = 9;
        int n = 0;
        spells.SotsbAcquireSeam = (who, _) => (fight.Record(who).Other = all[++n]) is not null;
        Assert.True(spells.PickAuto(fight, all[0], Budget));
        Assert.Equal([all[1], all[2]], spells.Targets);
        Assert.True(spells.CotabPickOverBudget);
    }

    /// <summary>Curse's probe leaves a cloud square out of the terrain test (<c>tpov_0121:0d04</c>), so a member put back on one
    /// gets the plain ground 23; PoR's takes the cloud's own number.</summary>
    [Theory]
    [InlineData(true, 23)]
    [InlineData(false, 0x1E)]
    public void Putting_a_member_back_on_a_cloud_square(bool cotab, int ground)
    {
        var (fight, _, all) = Build(cotab ? FightProgram.Cotab : FightProgram.Por);
        var map = (CombatMap)fight.Map!;
        for (int x = 0; x < 50; x++)
            for (int y = 0; y < 25; y++)
                map.Arena[x, y] = 1;
        map.Arena[5, 5] = 0x1E;
        all[0][FightRules.Size] = 1;
        Assert.True(map.TryPlace(all[0], 5, 5, true, fight.State));
        Assert.Equal(ground, map.Arena[5, 5]);
    }

    private sealed class NoData : IEncounterData
    {
        public MonsterData? Monster(int disk, int id) => null;
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
    }

    public static TheoryData<string> Later => new() { EclProfiles.Cotab13Name, EclProfiles.Sotsb13Name, "" };

    [Theory]
    [MemberData(nameof(Later))]
    public void Combat_keeps_the_sprite_flag_and_a_fight_frees_the_pic_set(string name)
    {
        var m = name.Length == 0 ? new EclMemory() : new EclMemory(profile: name == EclProfiles.Cotab13Name ? EclProfiles.Cotab13 : EclProfiles.Sotsb13);
        m.Party = new EclParty();
        m.Party.Members.Add(new EclCharacter());
        var host = new EncounterHost(m, new ScriptedEclHost(), new ScriptedEncounterUi(), new RecordingCombatRunner(), new NoData());
        host.State.SpriteShown = true;
        host.State.MonstersLoaded = true;
        (m.LoadedPictureName, m.LoadedPicture, m.BigPicture) = ("PIC", 7, 0x78);
        host.Combat();
        Assert.True(host.State.SpriteShown);
        if (name.Length == 0)
            return; // PoR's art store is not modelled
        // outdoors Curse's COMBAT loads the overland's picture 121 again itself
        Assert.Equal(("", 0xFF, name == EclProfiles.Cotab13Name ? 0x79 : 0xFF), (m.LoadedPictureName, m.LoadedPicture, m.BigPicture));
    }
}
