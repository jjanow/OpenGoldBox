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
/// PoD gate <c>tpov_00bb:62b4</c> (spell 126, PodEnterFight <c>tpov_00e2:21fc</c>): a creature out of play (0x1ED = 9,
/// 0x1EE = 0, no slot) is put back on a free square beside the caster and the combat map then draws its icon there.
/// The fight is the dragons save's; the creature taken out is its last hostile on the map.
/// </summary>
[Collection("PodHostScreens")]
public class PodGateDrawTests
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
    public void A_gated_creature_enters_the_map_and_is_drawn()
    {
        if (!PodData.Present || Fixture(Path.Combine("saves", "dragons", "SAVGAMA.PTY")) is not { } pty)
            return;
        var dir = TestImportCache.Import("pod-module", PodData.Dir!, importer: (g, o) => PodImporter.Import(g, o)).Dir;
        var module = (GameModule)GameModule.OpenContent(dir);
        var g = new PodGame(module, new NoPlayer(), 1);
        g.LoadOriginal(File.ReadAllBytes(pty), n => File.Exists(Path.Combine(PodData.Dir!, n)) ? File.ReadAllBytes(Path.Combine(PodData.Dir!, n)) : null, 'A');
        g.UseRecalc(PodProgram.RecalcFor(PodData.Dir!));
        PodHostScreens.Attach(g.Hooks);
        bool ran = false;
        int diff = -1;
        PodHostScreens.RunFight = fight =>
        {
            if (ran) return;
            ran = true;
            var map = Assert.IsType<CombatMap>(fight.Geometry);
            var hostiles = fight.List.Where(c => c[FightRules.Hostile] == 1).ToList();
            var h = hostiles.Last(c => map.OnMap(c));
            var caster = hostiles[0];
            int slot = map.Slot(h);
            h[0x1ED] = 9; h[0x1EE] = 0; map.SetSlotSize(slot, 0); map.Rebuild();
            Assert.False(map.OnMap(h));
            var spells = (FightSpells)fight.Spells;
            typeof(FightSpells).GetMethod("BindFight", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(spells, [fight]);
            fight.State.Current = caster;
            spells.Routine(126, caster);
            Assert.Empty(spells.Diagnostics);
            Assert.Equal(0, h[0x1ED]);
            Assert.Equal(1, h[0x1EE]);
            Assert.True(map.OnMap(h));
            var dac = VgaPalette.WithEga();
            var drawer = CombatArt.Pod(g, module.ArtData, c => dac.Load(c.First, c.Rgb6));
            var (hx, hy) = map.Position(h);
            var f1 = new IndexedFrame(320, 200);
            drawer.DrawPodMap(f1, new CombatView { Fight = fight, ViewX = hx - 3, ViewY = hy - 3, Dungeon = FightPlacement.PodDungeonArena(g.Memory) });
            h[0x1EE] = 0; map.SetSlotSize(map.Slot(h), 0);
            var f0 = new IndexedFrame(320, 200);
            drawer.DrawPodMap(f0, new CombatView { Fight = fight, ViewX = hx - 3, ViewY = hy - 3, Dungeon = FightPlacement.PodDungeonArena(g.Memory) });
            diff = 0;
            for (int y = 0; y < 200; y++) for (int x = 0; x < 320; x++) if (f0[x, y] != f1[x, y]) diff++;
        };
        try { g.Begin(); } finally { PodHostScreens.RunFight = null; }
        Assert.True(ran);
        Assert.True(diff > 0, "the entered creature's icon is drawn");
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
