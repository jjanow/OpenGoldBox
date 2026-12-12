using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's fight view (read s131, docs/re/cotab-start-menu.md "The demo fight"): the flight <c>tpov_00ed:1aa4</c>, the
/// missile pictures of <c>tpov_008d:2bf1</c> and DS:7600 set again at each AI step (<c>tpov_005a:0d03</c>).
/// </summary>
public class CotabFightViewTests
{
    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    private sealed class Rig
    {
        public readonly CombatView View = new() { Speed = 1 };
        public readonly List<(int Ms, int Cx, int ViewX)> Draws = [];
        /// <summary>Every wait: its length, whether a flight frame is up, whether the dragon is in its attack pose.</summary>
        public readonly List<(int Ms, bool Flying, bool DragonPosed)> Waits = [];
        public readonly CombatChooser Chooser;
        public readonly CombatMap Map;
        public readonly Fight Fight;
        public readonly EclCharacter Dragon = new() { Name = "DRAGON", [FightRules.Hostile] = 1, [FightRules.InPlay] = 1 };

        public Rig()
        {
            Chooser = new CombatChooser(q =>
            {
                if (q is DelayRequest d && View.Flying is { } f)
                    Draws.Add(((int)d.Duration.TotalMilliseconds, f.Cx, View.ViewX));
                if (q is DelayRequest w)
                    Waits.Add(((int)w.Duration.TotalMilliseconds, View.Flying is not null, View.Attacking.Contains(Dragon)));
                return null;
            }, View);
            var icon = new byte[64];
            Array.Fill(icon, (byte)0xFF);
            icon[8] = 0; icon[9] = 0;                                   // size 1: one cell
            byte[] two = [0, 0, 1, 0, 0, 1, 1, 1];                      // size 2: 2 × 2 cells
            two.CopyTo(icon, 16);
            Map = new CombatMap(new CombatTables(new byte[64 * 4], icon, new byte[16], new byte[16], [7, 2, 3, 6],
                new byte[8], new byte[8], new byte[60]));
            Fight = new Fight(new EclMemory(), new EncounterState(),
                new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), Map)
            { Program = FightProgram.Cotab };
            Map.SetSlotCreature(1, Dragon);
            Map.SetSlotSize(1, 2);
            Map.SlotCount = 2;
        }

        public void PutDragon(int x, int y)
        {
            Map.SetSlotPosition(1, x, y);
            Map.Rebuild();
        }
    }

    [Fact]
    public void A_long_flight_puts_the_view_on_the_target_and_comes_in_from_its_edge()
    {
        // From (1, 1) to (20, 1), view at 0: neither near nor both in view → the view stays and the icon walks out of it
        // (drawn once at third 19, past the edge, as the program steps before it draws); then the view is rebuilt on
        // the target (centre 20 → view x 17) and the walk goes on from the square where the path enters that view.
        var r = new Rig();
        r.Chooser.FlightCotab(FlightAnimation.Bolt(1, 1, 20, 1));
        var first = r.Draws.TakeWhile(d => d.ViewX == 0).Select(d => d.Cx).ToList();
        Assert.Equal(Enumerable.Range(4, 16), first);                  // 4 .. 19: one third out of the start first
        var second = r.Draws.Skip(first.Count).ToList();
        Assert.All(second, d => Assert.Equal(17, d.ViewX));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 9], second.Select(d => d.Cx));
        Assert.Equal(17, r.View.ViewX);
        Assert.Null(r.View.Flying);
    }

    [Fact]
    public void A_short_flight_inside_the_view_walks_all_but_its_last_step_then_draws_on_the_target()
    {
        var r = new Rig();
        r.Chooser.FlightCotab(FlightAnimation.Spell(1, 1, 4, 1));
        // The line (3, 3) → (12, 3): 9 steps and the failing call, 10 entries; the walk covers entries 0 .. 7.
        Assert.Equal([4, 5, 6, 7, 8, 9, 10, 11, 12], r.Draws.Select(d => d.Cx));
        Assert.Equal(0, r.View.ViewX);
    }

    [Fact]
    public void Curse_missiles_use_its_own_pictures()
    {
        var sling = FlightAnimation.MissileCotab(0, 0, 5, 0, 0x2F, 2);
        Assert.Equal(10, sling.DelayMs);
        Assert.Equal([new FlightFrame(8, false, false), new FlightFrame(8, true, false)], sling.Frames);
        var other = FlightAnimation.MissileCotab(0, 0, 5, 0, 0x30, 2);
        Assert.Equal(20, other.DelayMs);
        Assert.Equal([new FlightFrame(7, false, false), new FlightFrame(7, true, false)], other.Frames);
        Assert.Single(FlightAnimation.MissileCotab(0, 0, 5, 0, 0x64, 2).Frames); // 'd' is an arrow in Curse
    }

    [Fact]
    public void An_ai_step_sets_the_map_flag_again_and_brings_the_view_onto_a_creature_half_in_view()
    {
        var r = new Rig();
        r.PutDragon(1, 5);
        r.Chooser.Attach(r.Fight);
        r.View.ViewX = 4;
        r.View.ViewY = 2;
        // No cell in view: DS:7600 = 0, nothing scrolls.
        r.Fight.State.CotabStepFaced!(r.Dragon, 2);
        Assert.False(r.Chooser.MapShown);
        Assert.Equal(4, r.View.ViewX);
        // Half in view (cells x 3 and 4): DS:7600 = 1, 0b3f's ScrollView(its square, 3): centre 7 → 3, view x 0.
        r.PutDragon(3, 5);
        r.Fight.State.CotabStepFaced!(r.Dragon, 2);
        Assert.True(r.Chooser.MapShown);
        Assert.Equal(0, r.View.ViewX);
    }

    [Fact]
    public void A_por_ai_step_keeps_the_cursor_box_unless_the_icons_side_changes()
    {
        // PoR 0xB3B2 → 0x31232(0, 0, new facing) (read s173): the footprint's ground (and the box on it) is drawn again
        // only when old facing shr 2 differs from the new one's; else the icon is drawn over the cell as it is.
        var r = new Rig();
        r.PutDragon(5, 5);
        r.Chooser.Attach(r.Fight);
        r.View.ViewX = 2;
        r.View.ViewY = 2;
        r.Fight.Record(r.Dragon)[CombatRecord.Facing] = 2;
        r.View.Cursor = (5, 5);
        r.Fight.State.StepFaced!(r.Dragon, 0);   // 0 → 2: the same side
        Assert.Equal((5, 5), r.View.Cursor);
        r.Fight.State.StepFaced!(r.Dragon, 6);   // 6 → 2: the side changed
        Assert.Null(r.View.Cursor);
    }

    [Fact]
    public void A_curse_ai_step_is_held_for_its_machine_time_seen_or_not()
    {
        // No wait in the program and none in its sound command: each step of an AI creature takes the step's
        // instructions at 3000 cycles (40 ms) before its sound, in view or not (DOSBox-X s151: 34-42 ms between plain
        // steps); PoR keeps its one-frame display point (its auto-stop wait paces the walk).
        var r = new Rig();
        var pauses = new List<DelayRequest>();
        var chooser = new CombatChooser(q => { if (q is DelayRequest d) pauses.Add(d); return null; }, r.View);
        r.Dragon[CombatRules.AutoCombat] = 1;
        r.PutDragon(5, 5);
        chooser.Attach(r.Fight);
        r.View.ViewX = 2;
        r.View.ViewY = 2;
        r.Fight.State.CotabStepFaced!(r.Dragon, 2);
        Assert.True(chooser.MapShown);
        r.Fight.StepDrawn!(r.Dragon, (4, 5));
        Assert.Equal(40, CombatChooser.CotabAiStepMs);
        var seen = Assert.Single(pauses);
        // The rig's dragon is the 2 x 2 icon, facing 0 (not mirrored), the view not scrolled: 94 ms from the step's due time.
        Assert.InRange(seen.Duration.TotalMilliseconds, 84, 94);
        Assert.True(seen.Animation);
        pauses.Clear();
        r.PutDragon(30, 5);
        r.Fight.State.CotabStepFaced!(r.Dragon, 2);
        Assert.False(chooser.MapShown);
        r.Fight.StepDrawn!(r.Dragon, (29, 5));
        Assert.InRange(Assert.Single(pauses).Duration.TotalMilliseconds, 30, 40); // no credit: at most one step's time
    }

    [Fact]
    public void A_curse_ai_step_drawn_mirrored_scrolled_or_big_is_held_for_its_drawing()
    {
        // DOSBox-X at 3000 cycles (s151, the seed-0 demo fight, step sound to step sound): one-cell icons 34-38 ms,
        // mirrored 84.5, scrolled 152 / 169, mirrored and scrolled 245; the dragon's 2 x 2 icon 85-97, mirrored 270-283,
        // mirrored and scrolled 630.
        Assert.Equal(40, CombatChooser.CotabAiDrawnStepMs(1, false, false));
        Assert.Equal(86, CombatChooser.CotabAiDrawnStepMs(1, true, false));
        Assert.Equal(160, CombatChooser.CotabAiDrawnStepMs(1, false, true));
        Assert.Equal(252, CombatChooser.CotabAiDrawnStepMs(1, true, true));
        Assert.Equal(94, CombatChooser.CotabAiDrawnStepMs(4, false, false));
        Assert.Equal(278, CombatChooser.CotabAiDrawnStepMs(4, true, false));
        Assert.Equal(582, CombatChooser.CotabAiDrawnStepMs(4, true, true));
    }

    [Fact]
    public void An_ai_step_with_DS_75FE_set_shows_the_map_even_off_view()
    {
        // tpov_005a:0cd4–0cf6: DS:7600 := 0 only when DS:75FE = 0, no cell in view and hostile.
        var r = new Rig();
        r.PutDragon(1, 5);
        r.Chooser.Attach(r.Fight);
        r.View.ViewX = 4;
        r.View.ViewY = 2;
        r.Fight.State.CotabAttacking = 1;
        r.Fight.State.CotabStepFaced!(r.Dragon, 2);
        Assert.True(r.Chooser.MapShown);
        Assert.Equal(0, r.View.ViewX); // 0b3f's ScrollView(its square, 3)
    }

    [Fact]
    public void A_party_members_skull_stands_on_the_ground_before_its_body()
    {
        // tpov_0121:0e6f draws the cell (:0572) and the nine frames, then stores the body entry and terrain 0x1F, then
        // holds: the skull's see-through pixels show the old ground (DOSBox-X s132, the demo's turn 9: Cynthia's cell).
        var r = new Rig();
        var hero = new EclCharacter { Name = "CYNTHIA" };
        r.Map.SetSlotCreature(2, hero);
        r.Map.SetSlotSize(2, 1);
        r.Map.SetSlotPosition(2, 5, 5);
        r.Map.SlotCount = 2;
        r.Map.Rebuild();
        r.Map.Arena[5, 5] = 7;
        r.Fight.Memory.Party = new EclParty();
        r.Fight.Memory.Party.Members.AddRange([hero, r.Dragon]);
        (int X, int Y, byte Terrain)? seen = null;
        var chooser = new CombatChooser(q =>
        {
            if (q is DelayRequest && r.View.HitMarker is not null)
                seen ??= r.View.HitMarkerGround;
            return null;
        }, r.View);
        chooser.Attach(r.Fight);
        var message = new AttackMessage(r.Dragon, hero, 0, 48, true, true, false);
        r.Fight.State.AttackMessage!(message); // the message, then Core's map removal (Fight.Cotab's attack end)
        r.Map.Downed(hero, r.Fight.State, sound: false);
        Assert.Equal(ArenaBuilder.Body, r.Map.Arena[5, 5]);
        chooser.AttackEnd(message, down: true);
        Assert.Equal((5, 5, (byte)7), seen);
        Assert.Null(r.View.HitMarkerGround);
    }

    [Fact]
    public void A_cast_sets_the_map_flag_at_the_casters_pose_after_the_pick()
    {
        // tpov_00c2:12e1 stores DS:7600 = 1 at :14fb, after the target's pick and right before 0b3f(0, 1, dir, caster).
        var r = new Rig();
        r.PutDragon(1, 5);
        r.Chooser.Attach(r.Fight);
        r.View.ViewX = 4;
        r.Fight.State.CotabStepFaced!(r.Dragon, 2);
        Assert.False(r.Chooser.MapShown);
        r.Fight.State.Posed!(r.Dragon);
        Assert.True(r.Chooser.MapShown);
    }

    /// <summary>
    /// The caster's pose on a cast (SotSB <c>tpov_0113:1647</c>, <c>tpov_018b:0ab9</c> with frame 1; Curse's
    /// <c>0b3f(0, 1, dir, caster)</c>) has no wait of its own: the sound start (root:7e60) follows, then the flight
    /// <c>tpov_0151:1a5e</c> opens with <c>tpov_018b:0959(8, 0xFF, …)</c>, whose <c>:0797</c> always rebuilds the view
    /// with every creature at frame 0 and copies it before the first flight frame's Delay(30). The pose shows only
    /// for the machine's drawing time (DOSBox-X s157: one grab of ~60 ms; machine time, rule s126 (b)), so the Client
    /// waits nothing on it and the caster is never in its pose at a wait.
    /// </summary>
    [Fact]
    public void A_casters_pose_holds_no_wait_before_the_flights_rebuild()
    {
        var r = new Rig();
        r.PutDragon(2, 2);
        r.Chooser.Attach(r.Fight);
        r.Fight.State.Posed!(r.Dragon);
        Assert.Empty(r.Waits);
        r.Fight.State.Flight!(FlightAnimation.Spell(2, 2, 5, 2));
        Assert.NotEmpty(r.Waits);
        Assert.True(r.Waits[0].Flying);                 // the first wait is the first flight frame's
        Assert.All(r.Waits, w => Assert.False(w.DragonPosed));
        // Aimed at its own square the flight draws nothing (1a5e returns before 0959): still no wait on the pose.
        var own = new Rig();
        own.PutDragon(2, 2);
        own.Chooser.Attach(own.Fight);
        own.Fight.State.Posed!(own.Dragon);
        Assert.True(FlightAnimation.Spell(2, 2, 2, 2).DrawsNothing);
        Assert.Empty(own.Waits);
    }
}
