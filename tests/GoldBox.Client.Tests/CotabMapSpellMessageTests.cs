using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Tests;

/// <summary>
/// Curse's two map spells' lines in the combat panel (docs/re/cotab-spells.md §15): Dimension Door
/// (<c>tpov_00c2:4931</c>: the view brought onto the caster's new square with delta 0, then <c>tpov_00ed:1788</c>(caster,
/// CS:4927, row 10, pause 1)) and Cloud Kill (<c>tpov_00c2:4f95</c>: <c>tpov_00ed:1788</c>(caster, CS:4F7B, row 10, pause
/// 0) while the clouded cells still show their old ground, then the view rebuilt on the aim, the game-speed delay and
/// the clear). Our wordings (no game files); a Curse module gives the program's by key.
/// </summary>
public class CotabMapSpellMessageTests
{
    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    private sealed class Rig
    {
        public readonly CombatView View = new() { Speed = 1 };
        public readonly CombatChooser Chooser;
        public readonly CombatMap Map;
        public readonly FightSpells Spells;
        public readonly EclCharacter Mage = new() { Name = "Mage", [FightRules.InPlay] = 1 };
        /// <summary>Every wait: chained (typing) or not, the panel rows, the view's corner, the ground held on screen.</summary>
        public readonly List<(bool Chained, IReadOnlyList<string> Rows, int ViewX, int ViewY, Dictionary<(int X, int Y), byte>? Held)> Waits = [];

        public Rig((int X, int Y) at)
        {
            Chooser = new CombatChooser(q =>
            {
                if (q is DelayRequest d)
                    Waits.Add((d.Chained, View.Panel.Lines, View.ViewX, View.ViewY,
                        View.HeldGround is { } h ? new Dictionary<(int X, int Y), byte>(h) : null));
                return null;
            }, View);
            var icon = new byte[64];
            Array.Fill(icon, (byte)0xFF);
            icon[8] = 0; icon[9] = 0; // size 1: one cell
            Map = new CombatMap(new CombatTables(new byte[64 * 4], icon, new byte[16], new byte[16], [7, 2, 3, 6],
                new byte[8], new byte[8], new byte[60]));
            var fight = new Fight(new EclMemory(), new EncounterState(),
                new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), Map);
            Spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo>()), new EffectHandlers(_ => 0) { Cotab = true }, _ => 0)
                { Cotab = true };
            fight.Spells = Spells;
            View.Fight = fight;
            Map.SetSlotCreature(1, Mage);
            Map.SetSlotPosition(1, at.X, at.Y);
            Map.SetSlotSize(1, 1);
            Map.SlotCount = 2;
            Map.Rebuild();
        }

        public static string Row(IReadOnlyList<string> rows, int r) => rows[r - 1].Trim();

        public static string Join(IReadOnlyList<string> rows, int from, int to) =>
            string.Join(" ", Enumerable.Range(from, to - from + 1).Select(k => Row(rows, k)).Where(x => x.Length > 0));
    }

    [Fact]
    public void Dimension_door_centres_the_view_on_the_new_square_then_shows_its_line_with_the_pause()
    {
        var r = new Rig((40, 18));
        r.View.ViewX = 3;
        r.View.ViewY = 3;
        r.Chooser.SpellEvent(r.Mage, 83, EffectEvent.SpellTeleported);
        var w = Assert.Single(r.Waits, x => !x.Chained);
        Assert.Equal((37, 15), (w.ViewX, w.ViewY)); // ScrollView(40, 18, delta 0): the view's centre on the square
        Assert.Equal("MAGE", Rig.Row(w.Rows, 10));
        Assert.Equal("STEPS THROUGH SPACE", Rig.Join(w.Rows, 11, 12));
        Assert.All(r.View.Panel.Lines.Skip(9).Take(12), l => Assert.Equal("", l.Trim())); // rows 10–21 cleared after
    }

    [Fact]
    public void Cloud_kill_types_its_line_over_the_old_ground_then_draws_the_cloud_and_pauses()
    {
        var r = new Rig((10, 10));
        r.Chooser.Typing = () => true;
        r.Chooser.Attach(r.View.Fight!);
        var cloud = new CotabCloud { Caster = r.Mage, X = 20, Y = 12 };
        cloud.Used[1] = true;
        cloud.Shown[1] = 0x11;
        cloud.Used[2] = true; // north
        cloud.Shown[2] = 0x12;
        r.Spells.Effects.CotabClouds2.Add(cloud);
        r.Spells.Aim = (20, 12);
        r.Map.Arena[20, 12] = 0x1C;
        r.Map.Arena[20, 11] = 0x1C;
        r.Chooser.SpellEvent(r.Mage, 91, EffectEvent.SpellDeadlyCloudFormed);
        var typing = r.Waits.Where(x => x.Chained).ToList();
        Assert.NotEmpty(typing);
        Assert.All(typing, t => Assert.Equal(new Dictionary<(int X, int Y), byte> { [(20, 12)] = 0x11, [(20, 11)] = 0x12 }, t.Held));
        var w = Assert.Single(r.Waits, x => !x.Chained); // the game-speed delay after the drawing
        Assert.Null(w.Held);
        Assert.Equal((17, 9), (w.ViewX, w.ViewY)); // ScrollView(aim, 255): rebuilt on the aim
        Assert.Equal("MAGE", Rig.Row(w.Rows, 10));
        Assert.Equal("CONJURES A DEADLY FOG", Rig.Join(w.Rows, 11, 12));
        Assert.All(r.View.Panel.Lines.Skip(9).Take(12), l => Assert.Equal("", l.Trim()));
    }

    [Fact]
    public void A_curse_module_gives_both_lines_by_key()
    {
        var t = new CombatText(new Dictionary<string, string>
        {
            [EffectTexts.CotabTeleports] = "Jumps",
            [EffectTexts.CotabDeadlyCloud] = "Makes fog",
        });
        Assert.Equal("JUMPS", t.Effect(EffectTexts.CotabTeleports, amiga: false));
        Assert.Equal("MAKES FOG", t.Effect(EffectTexts.CotabDeadlyCloud, amiga: false));
    }

    [Fact]
    public void A_curse_module_gives_the_fight_texts_pors_keys_name()
    {
        // CotabTextCatalog pairs PoR's CombatMsg.* keys with Curse's strings: the fight shows those, not our wordings
        var t = new CombatText(new Dictionary<string, string>
        {
            ["CombatMsg.BeginsCasting"] = "Begins Casting",
            [EffectTexts.Asleep] = "Sleeps",
        });
        Assert.Equal("BEGINS CASTING", t[CombatMsg.BeginsCasting]);
        Assert.Equal("SLEEPS", t.Effect(EffectTexts.Asleep, amiga: false));
        Assert.Equal(new CombatText()[CombatMsg.AndMisses], t[CombatMsg.AndMisses]); // absent: our words
    }
}
