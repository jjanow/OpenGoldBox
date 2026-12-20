using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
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

    /// <summary>The rounds after the start (PoD's round start <c>tpov_00a1:0000</c>, the fight loop <c>tpov_005f:010e</c>):
    /// the Client's runs them on its combat screen; null: <c>f.Run()</c> headless (every creature without a chooser acts
    /// through PoD's AI <c>tpov_0062</c>).</summary>
    public static Action<Fight>? RunFight { get; set; }

    /// <summary>The host's key check for the AI turn (<see cref="FightKit.AiKey"/>, PoD <c>tpov_0062:10d1</c>'s read:
    /// the key waiting, 0 for none); null: the kit's own.</summary>
    public static Func<byte>? AiKey { get; set; }

    /// <summary>
    /// The fight hook (COMBAT with no vault / temple flag, the fight <c>tpov_005f:010e</c>): lanes C and D's kit
    /// (<see cref="PodFight.Kit(GoldBox.Data.Module.Por.PorRulesSet, BaseItemTable)"/>, PoD's effect engine and rolls) on
    /// the creature list (the party, then LOADMON's monsters), the start area from the VM (C's note: DS:A9F3 / A9F4 / A9F5
    /// the party's square and facing, the 3D planes, the dungeon arena by global byte 0x21, SETUPMON's sides
    /// <c>PodSetup.Extra</c>), then the rounds (<see cref="RunFight"/>; headless the kit's controller acts for all: the PoD combat screen and menu <c>tpov_005f</c> are lanes C2 / D2's, and the after-combat unit
    /// <c>tpov_004f</c> is not ported). LOADMON's loader PoD <c>tpov_0055:0367</c> builds the monsters
    /// (<see cref="PodGame.LoadMonster"/>). Without monsters, without the kit or without <see cref="StatRecalc"/>, the
    /// screen is refused.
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
        // PoD tpov_0040:11fd before the fight: the placement distance global byte 0x36 lowered to the free squares ahead
        // (PoD tpov_0055:03d7); tpov_0111:096e is not ported (sprites freed: presentation, s193) (pod-combat.md section 7); the terrain fighters
        // tpov_0055:1740 ran in the VM's COMBAT (PodFightSetUp)
        if (FreeAhead(g) is { } free && free < m.PodGlobals[FightPlacement.PodDistanceByte])
            m.PodGlobals[FightPlacement.PodDistanceByte] = free;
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
        if (AiKey is { } key)
            kit.AiKey = key;
        kit.PodRecalcs = g.Recalc; // the spell unit's recalculation, heal and Restoration (lane E3)
        var fight = kit.Create(m, state, r => r == 0 ? (ushort)0 : g.Rng.Next(r), area, chooser: Chooser, time: g.Camp);
        if (fight.Spells is GoldBox.Core.Game.FightSpells spells)
            spells.PodRandom = g.Rng; // the bursts' Random draws tpov_00ec:3b46 (s211)
        fight.PodC592 = (byte)vm.PodC592; // DS:C592, LOADMON's count: Turn's and the AI heal's limit
        WireEffects(g, fight);
        if (g.Hooks.FightView is { } view)
            fight.PodView = c => view(g, c); // the turn menu's View tpov_00aa:0c9d
        if (g.Hooks.FightUse is { } use)
            fight.PodUse = c => use(g, c); // the turn menu's Use tpov_00aa:1067
        fight.State.Sound = new PodFightSound(g.Hooks); // root:5a00's effects (s192: the fight had no sink)
        LastFight = fight;
        (RunFight ?? (f => f.Run()))(fight);
        AfterCombat(g, fight); // PoD tpov_004f:145f (PodHostScreens.AfterCombat.cs)
    }

    /// <summary>
    /// PoD <c>tpov_0055:03d7</c>(facing, y, x): outdoors (global byte 0x21 = 0) 2, and global byte 0x37 := 2; in 3D the
    /// squares ahead of the party with no wall (PoD <c>tpov_012a:05b9</c>, <see cref="PodExplore.Wall"/>) counted from its
    /// square in its facing, at most 2 (N y − 1, E x + 1, S y + 1, W x − 1; another facing does not step). Null without a
    /// loaded map.
    /// </summary>
    public static byte? FreeAhead(PodGame g)
    {
        var gl = g.Memory.PodGlobals;
        if (gl[FightPlacement.PodDungeonByte] == 0)
        {
            gl[0x37] = 2;
            return 2;
        }
        if (g.Map is not { } map)
            return null;
        var p = g.Memory.Position;
        int x = p.X, y = p.Y, f = p.Facing;
        byte n = 0;
        static int Wrap(int v) => v < 0 ? 15 : v >= 16 ? 0 : v; // tpov_012a:05b9's own wrap of its arguments
        while (n < 2 && PodExplore.Wall(map, g.Vm.CurrentScript, Wrap(x), Wrap(y), f) == 0)
        {
            n++;
            switch (f)
            {
                case 0: y--; break;
                case 2: x++; break;
                case 4: y++; break;
                case 6: x--; break;
            }
        }
        return n;
    }

    /// <summary>The player's side of the fight's menu (the Client's combat chooser); null: every creature acts through
    /// the AI (headless).</summary>
    public static IFightMenuChooser? Chooser { get; set; }

    /// <summary>
    /// The fight's effect engine (the kit's: PoD's handler unit <c>tpov_007c</c>, PoD's rolls) gets the game's host
    /// inputs: DS:880C = 5 for the handlers (the fight's game mode), the creature list, items, the current creature, the
    /// spell table, lane R's recalculations and the game's seams (heal, recalculations, items, level drain) where they
    /// are set; the combat record view (<c>PodEffects.CombatOf</c>) is the engine's own over the fight's records.
    /// </summary>
    private static void WireEffects(PodGame g, Fight fight)
    {
        if (fight.Effects is not EffectHandlers fx || fx.PodEngine is not { } unit)
            return;
        unit.Mode = 5;
        fx.UsePodCombatView();
        unit.Party = () => g.Memory.Party?.Members ?? [];
        unit.ItemsOf = c => c.Items;
        unit.SpellTable ??= g.EffectUnit.SpellTable;
        unit.XpTable ??= g.EffectUnit.XpTable;       // the level drain's DS:71AE and DS:6DB9 (s186 lane S5)
        unit.ClassTable ??= g.EffectUnit.ClassTable;
        fx.PodRecalcs ??= g.Recalc;
        var from = g.Effects.PodSeams;
        var to = fx.PodSeams;
        to.Heal ??= from.Heal;
        to.Recalc ??= from.Recalc;
        to.ClassRecalc ??= from.ClassRecalc;
        to.AddItem ??= from.AddItem;
        to.ReadyItem ??= from.ReadyItem;
        to.Pick ??= from.Pick;
        to.LevelXp ??= from.LevelXp;
        to.LevelLost ??= from.LevelLost;
    }
}
