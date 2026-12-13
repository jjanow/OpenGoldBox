using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Data.Pod;

public static partial class PodHostScreens
{
    /// <summary>The last fight the hook ran (for the Client's screen and the tests), or null.</summary>
    public static Fight? LastFight { get; private set; }

    /// <summary>A stand-in for PoD's stat recalculation <c>tpov_00ec:0ebf</c> (tests); null: the game's
    /// <see cref="PodGame.Recalc"/>. The fight start's records need one (PoR's reads fields PoD's record lacks), so
    /// without either the fight is refused.</summary>
    public static Action<EclCharacter>? StatRecalc { get; set; }

    /// <summary>The rounds after the start (the combat screen and PoD's round start <c>tpov_00a1:0000</c>, lanes C2 / D2):
    /// null refuses them after the placement (the shared round runs SotSB's round start, which reads fields PoD's record
    /// lacks); headless, <c>f =&gt; f.Run()</c>.</summary>
    public static Action<Fight>? RunFight { get; set; }

    /// <summary>
    /// The fight hook (COMBAT with no vault / temple flag, the fight <c>tpov_005f:010e</c>): lanes C and D's kit
    /// (<see cref="PodFight.Kit(GoldBox.Data.Module.Por.PorRulesSet, BaseItemTable)"/>, PoD's effect engine and rolls) on
    /// the creature list (the party, then LOADMON's monsters), the start area from the VM (C's note: DS:A9F3 / A9F4 / A9F5
    /// the party's square and facing, the 3D planes, the dungeon arena by global byte 0x21, SETUPMON's sides
    /// <c>PodSetup.Extra</c>), then the rounds (<see cref="RunFight"/>; headless the kit's controller acts for all: the PoD combat screen and menu <c>tpov_005f</c> are lanes C2 / D2's, and the after-combat unit
    /// <c>tpov_004f</c> is not ported). Without monsters (the loader <c>tpov_0055:0367</c> is not ported, so LOADMON
    /// appends none), without the kit or without <see cref="StatRecalc"/>, the screen is refused.
    /// </summary>
    public static void Fight(PodGame g)
    {
        var vm = g.Vm;
        var m = g.Memory;
        if (g.Kit is not { } kit || vm.PodMonsters.Count == 0 || (StatRecalc ?? (g.Recalc is { } r ? c => r.Stat(c, g.PartyModifier) : null)) is not { } recalc)
        {
            g.Player.Refused("FIGHT");
            return;
        }
        var state = new EncounterState();
        state.Monsters.AddRange(vm.PodMonsters);
        var p = m.Position;
        var area = new FightStartArea
        {
            ViewMode = FightPlacement.PodDungeonArena(m) ? 1 : 0,
            PartyX = p.X, PartyY = p.Y, PartyFacing = p.Facing,
            Map = g.Map, EclBlock = vm.CurrentScript, PodSides = vm.PodSetup.Extra,
        };
        kit.Recalculate = recalc;
        kit.PodRecalcs = g.Recalc; // the spell unit's recalculation, heal and Restoration (lane E3)
        var fight = kit.Create(m, state, r => r == 0 ? (ushort)0 : g.Rng.Next(r), area, time: g.Camp);
        LastFight = fight;
        if (RunFight is { } run)
            run(fight);
        else
            g.Player.Refused("COMBAT ROUNDS");
    }
}
