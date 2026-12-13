using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Client.Tests;

/// <summary>
/// PoD's fight start on the Client against DOSBox-X (docs/re/pod-combat.md "Hosting"): the <c>dragons</c> test save
/// (trace fight_gate_dragons) runs its script to COMBAT; LOADMON's loader PoD <c>tpov_0055:0367</c> builds the monsters,
/// the fight hook PoD <c>tpov_005f:010e</c> places them, and <see cref="PodCombatDrawer"/> draws the map window
/// (PoD <c>tpov_013e:04b3</c>'s icons, DUNGCOM 1). DOSBox-X's frame <c>dragons_fight</c> (Dominic's turn, a seed of its
/// own) is compared cell by cell at its view origin: every cell without a party member equals the original (the
/// ground, the allies' and monsters' icons and squares: the placement) but the one the fixed placement bug changes;
/// the members' cells differ by the member recolour PoD <c>root:3051</c> (not ported) and the cursor.
/// </summary>
[Collection("PodHostScreens")] // the static fight hooks (PodHostScreens.RunFight / StatRecalc / Chooser)
public class PodCombatDrawerTests
{
    private sealed class NoPlayer : IPodPlayer
    {
        public void Print(string text, bool clearFirst) { }
        public void PrintReturn() { }
        public void ClearText() { }
        public void Pause(int milliseconds) { }
        public ushort Menu(string? prompt, IReadOnlyList<string> items, bool vertical) => 0;
        public int InputNumber() => 0;
        public string InputString() => "";
        public void WaitKey() { }
        public int? PickMember(string prompt) => null;
        public void Refused(string what) => throw new InvalidOperationException("refused " + what);
    }

    [Fact]
    public void The_gate_fights_start_equals_dosbox_but_the_members_recolour()
    {
        if (!PodData.Present || Fixture(Path.Combine("saves", "dragons", "SAVGAMA.PTY")) is not { } pty
            || Fixture(Path.Combine("view", "dragons_fight.png")) is not { } png)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var module = (GameModule)GameModule.OpenContent(dir);
        var g = new PodGame(module, new NoPlayer(), 1);
        g.LoadOriginal(File.ReadAllBytes(pty), n => File.Exists(Path.Combine(PodData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(PodData.Dir!, n)) : null, 'A');
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        PodHostScreens.Attach(g.Hooks);
        var bytes = File.ReadAllBytes(png);
        var (_, _, shot) = IndexedPng.Decode(bytes);
        var rgb = IndexedPng.Palette(bytes)!;
        bool ran = false;
        PodHostScreens.RunFight = fight =>
        {
            ran = true;
            var map = Assert.IsType<CombatMap>(fight.Geometry);
            var dac = VgaPalette.WithEga();
            var drawer = new PodCombatDrawer(g, module.ArtData, c => dac.Load(c.First, c.Rgb6));
            var dominic = g.Memory.Party!.Members.Single(m => m.Name.StartsWith("DOMINIC", StringComparison.Ordinal));
            var (best, bestOrigin, bestBad) = (-1, (0, 0), new List<(int, int)>());
            // the view origin is the current creature's (DOSBox-X: Dominic's turn): the best fitting origin near his square
            var (dx0, dy0) = map.Position(dominic);
            for (int oy = dy0 - 6; oy <= dy0; oy++)
                for (int ox = dx0 - 6; ox <= dx0; ox++)
                {
                    var f = new IndexedFrame(320, 200);
                    var view = new CombatView { Fight = fight, ViewX = ox, ViewY = oy, Dungeon = FightPlacement.PodDungeonArena(g.Memory) };
                    drawer.Draw(f, view);
                    int equal = 0;
                    var bad = new List<(int, int)>();
                    for (int r = 0; r < 7; r++)
                        for (int c = 0; c < 7; c++)
                        {
                            bool same = true;
                            for (int y = 8 + 24 * r; y < 32 + 24 * r && same; y++)
                                for (int x = 8 + 24 * c; x < 32 + 24 * c && same; x++)
                                {
                                    int k = shot[y * 320 + x];
                                    same = dac.Colour(f[x, y]) == (rgb[3 * k], rgb[3 * k + 1], rgb[3 * k + 2]);
                                }
                            if (same)
                                equal++;
                            else
                                bad.Add((ox + c, oy + r));
                        }
                    if (equal > best)
                        (best, bestOrigin, bestBad) = (equal, (ox, oy), bad);
                }
            // every differing cell holds a party member (its recolour root:3051 is not ported; Dominic's under the
            // cursor), but for (26, 12): the original's placement bug puts the seventh ally there (DOSBox-X), the fixed
            // placement with its team (PodFightHostingTests.Gate_fight_placement_with_the_team_bug_kept_matches_dosbox)
            var members = g.Memory.Party!.Members.Where(m => fight.Record(m)[CombatRecord.NotParty] == 0 && m[CreatureField.IconOrder] < 8)
                .Where(map.OnMap).Select(map.Position).ToHashSet();
            members.Add((26, 12));
            Assert.All(bestBad, cell => Assert.Contains(cell, members));
            Assert.True(best >= 40, $"{best} of 49 cells equal at {bestOrigin}");
        };
        try
        {
            g.Begin();
        }
        finally
        {
            PodHostScreens.RunFight = null;
        }
        Assert.True(ran);
    }

    private static string? Fixture(string rel)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "dosbox-v1.10", rel);
            if (File.Exists(p))
                return p;
        }
        return null;
    }
}
