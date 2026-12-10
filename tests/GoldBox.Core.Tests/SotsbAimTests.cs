using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's Aim <c>tpov_00c9:37db</c> (docs/re/sotsb-party.md §8 "Aim"): the berserk search on its rig. Aim itself and
/// its walk run on a combat map under the oracle (SotsbAimProgramTests.cs, <c>sotsb_round_oracle.py --aim</c>).
/// </summary>
public class SotsbAimTests
{
    private const int Rec = 0x1B7;

    private sealed class Script(params AimKey[] keys) : IFightMenuChooser
    {
        private readonly Queue<AimKey> _keys = new(keys);
        public readonly List<(EclCharacter C, bool Offered, int Range)> Shown = [];
        public int Asked;

        public AimKey ChooseAim(FightMenu menu, AimView view)
        {
            Shown.Add((view.Candidate, view.TargetOffered, view.Range));
            return _keys.Count > 0 ? _keys.Dequeue() : AimKey.Exit;
        }

        public ManualInput ChooseManual(FightMenu menu, ManualView view) => ManualInput.Exit;

        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally)
        {
            Asked++;
            return false;
        }

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => throw new InvalidOperationException();
        public DoneCommand ChooseDone(FightMenu menu, IReadOnlyList<DoneCommand> entries) => throw new InvalidOperationException();
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => throw new InvalidOperationException();
        public bool ConfirmFlee(FightMenu menu) => throw new InvalidOperationException();
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => throw new InvalidOperationException();
    }

    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    /// <summary>The aimer at (0, 0), an ally at (1, 0), an enemy at (5, 0); no weapons (range 1).</summary>
    private static (Fight Fight, EclCharacter Aimer, EclCharacter Ally, EclCharacter Enemy) Build()
    {
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        var geo = new GridGeometry();
        var all = new List<EclCharacter>();
        foreach (var (x, side) in new[] { (0, 0), (1, 0), (5, 1) })
        {
            var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
            c[CreatureField.InPlay] = 1;
            c[CreatureField.Hostile] = (byte)side;
            geo.Place(c, x, 0);
            memory.Party.Members.Add(c);
            all.Add(c);
        }
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), _ => 0, new Idle(), geo)
        { Sotsb = true, Program = FightProgram.Cotab };
        return (fight, all[0], all[1], all[2]);
    }

    [Fact]
    public void The_berserk_search_takes_the_nearest_other_creature_of_either_side()
    {
        var (fight, aimer, ally, enemy) = Build();
        var fx = new EffectHandlers(_ => 0) { Sotsb = true };
        fx.Attach(fight);
        Assert.Same(ally, fx.SotsbCalls.NearestFoe(aimer)); // tpov_0186:08d1, then DS:86D6: the second entry
        Assert.Same(ally, fx.SotsbCalls.NearestFoe(enemy));
        Assert.Empty(fx.Diagnostics);
    }
}
