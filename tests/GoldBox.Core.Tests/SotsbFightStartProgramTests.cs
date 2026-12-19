using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's fight start <c>tpov_0097:1564</c> (docs/re/sotsb-party.md §4c) against the program run whole under emulation
/// (<c>tools/scripts/sotsb_fightstart_oracle.py</c>, private fixture <c>sotsb/program-v1.30/fightstart.json</c>): the
/// fight built on the SotSB kit from the player's folder (<see cref="SotsbFight.Kit"/>) must give the same 3D arena and
/// view origin, slots, bodies, list after the removals, combat records (0x17 bytes), NPC morale bytes, enemy hit-point
/// percentage, RandSeed, stat recalculations in list order and one trigger 8 per creature with +0x11 = 0.
/// </summary>
public class SotsbFightStartProgramTests
{
    private const int Rec = 0x1B7;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "fightstart.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class FightStartFactAttribute : FactAttribute
    {
        public FightStartFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/fightstart.json";
            else if (!SotsbData.Present)
                Skip = SotsbData.SkipReason;
        }
    }

    private static int I(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    [FightStartFact]
    public void The_fight_start_matches_tpov_0097_1564()
    {
        var content = new SotsbGameDirectory(SotsbData.Dir!);
        var rules = content.RulesTables()!;
        var items = content.ItemTypes()!;
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, removed = 0, bodies = 0, stone = 0, offArena = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var memory = new EclMemory(profile: EclProfiles.Sotsb13) { Party = new EclParty { CurrentIndex = 0 } };
            var who = new List<EclCharacter>();
            foreach (var c in k.GetProperty("creatures").EnumerateArray())
            {
                var b = new byte[Rec];
                b[0x1A6] = (byte)I(c, "status");
                b[0x1A7] = (byte)I(c, "inPlay");
                b[0x1A8] = (byte)I(c, "hostile");
                b[0xE7] = (byte)I(c, "size");
                b[0xFF] = (byte)I(c, "npc");
                b[0x70] = (byte)I(c, "hpMax");
                b[0x1B5] = (byte)I(c, "hp");
                var ch = new EclCharacter(b, Rec, CreatureLayout.Sotsb) { Name = $"C{who.Count}" };
                who.Add(ch);
                memory.Party.Members.Add(ch);
            }
            EncounterHost.WriteCell(memory, FightPlacement.DistanceCell, (ushort)I(k, "distance"));
            EncounterHost.WriteCell(memory, EncounterHost.MoraleThreshold, (ushort)I(k, "morale"));
            EncounterHost.WriteCell(memory, FightPlacement.PartySizeCell, (ushort)I(k, "partySize"));
            var state = new EncounterState();
            EncounterHost.StartFight(memory, state);
            foreach (var c in who.Where(c => c[CombatRules.Hostile] == 1))
                state.Monsters.Add(c);
            var kit = SotsbFight.Kit(rules, items)!;
            var recalcs = new List<int>();
            kit.Recalculate = c => recalcs.Add(who.IndexOf(c));
            int script = I(k, "script");
            var area = new FightStartArea
            {
                ViewMode = 1, PartyX = I(k, "x"), PartyY = I(k, "y"), PartyFacing = I(k, "facing"), EclBlock = script,
                Map = new AreaMap(Convert.FromHexString(k.GetProperty("planes").GetString()!)) { Bounded = script is 0 or 0x50 },
            };
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fight = kit.Create(memory, state, rng.Next, area);
            var map = (CombatMap)fight.Geometry;
            string id = $"case {n}";
            void Check<T>(string what, T want, T got)
            {
                if (!EqualityComparer<T>.Default.Equals(want, got))
                    fails.Add($"{id}: {what}: program {want}, engine {got}");
            }

            Check("arena", k.GetProperty("arena").GetString()!, Convert.ToHexString(map.Arena.Cells()).ToLowerInvariant());
            var header = k.GetProperty("header").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            Check("view x", (sbyte)header[2], map.Arena.ViewX);
            Check("view y", (sbyte)header[3], map.Arena.ViewY);
            var slots = k.GetProperty("slots").EnumerateArray().ToList();
            Check("slot count", slots.Count, map.SlotCount);
            for (int s = 1; s < slots.Count; s++)
            {
                var v = slots[s - 1].EnumerateArray().Select(e => e.GetInt32()).ToArray();
                var c = map.SlotCreature(s);
                Check($"slot {s} creature", v[4], c is null ? -1 : who.IndexOf(c));
                Check($"slot {s} size", v[3], map.SlotSize(s));
                if (v[3] > 0 || c is not null && fight.List.Contains(c))
                    Check($"slot {s} square", ((sbyte)v[0], (sbyte)v[1]), ((sbyte)map.SlotPosition(s).X, (sbyte)map.SlotPosition(s).Y));
            }
            var bl = k.GetProperty("bodies").EnumerateArray().Select(b => b.EnumerateArray().Select(e => e.GetInt32()).ToArray()).ToList();
            // The program's body off the arena (a creature of icon size 0 on a grid square past the arena: a write past
            // the arena buffer) is not made (original-bugs.md).
            offArena += bl.RemoveAll(b => (sbyte)b[0] is < 0 or >= CombatArena.Width || (sbyte)b[1] is < 0 or >= CombatArena.Height);
            bodies += bl.Count;
            Check("body count", bl.Count, map.Bodies.Count);
            for (int b = 0; b < Math.Min(bl.Count, map.Bodies.Count); b++)
            {
                var mb = map.Bodies[b];
                Check($"body {b}", (bl[b][0], bl[b][1], bl[b][2], bl[b][3]), (mb.X, mb.Y, (int)mb.Terrain, who.IndexOf(mb.Creature)));
                if (map.Arena[mb.X, mb.Y] == CombatMap.SotsbBodyPetrified)
                    stone++;
            }
            var after = k.GetProperty("listAfter").EnumerateArray().Select(e => e.GetInt32()).ToList();
            removed += who.Count - after.Count;
            Check("list after", string.Join(",", after), string.Join(",", fight.List.Select(c => who.IndexOf(c))));
            var recs = k.GetProperty("records").EnumerateArray().ToList();
            foreach (int i in after)
            {
                Check($"creature {i} combat record", recs[i].GetProperty("combat").GetString()!,
                    Convert.ToHexString([.. fight.Record(who[i]).Bytes, fight.Record(who[i]).Sotsb16]).ToLowerInvariant());
                Check($"creature {i} morale", I(recs[i], "npc"), (int)who[i][CombatRules.Npc]);
            }
            Check("hp percent", I(k, "hpPercent"), (int)fight.State.HostileHpPercent);
            Check("seed after", k.GetProperty("seedAfter").GetUInt32(), rng.Seed);
            var log = k.GetProperty("log").EnumerateArray().Select(l => l.EnumerateArray().ToList()).ToList();
            Check("recalcs", string.Join(",", log.Where(l => l[0].GetString() == "recalc").Select(l => l[1].GetInt32())),
                string.Join(",", recalcs));
            Check("triggers", string.Join(",", log.Where(l => l[0].GetString() == "trigger").Select(l => $"{l[1].GetInt32()}:{l[2].GetInt32()}:{l[3].GetInt32()}")),
                string.Join(",", fight.List.Select(c => $"{who.IndexOf(c)}:8:0")));
            if (fails.Count > 40)
                break;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(40)));
        Assert.True(n >= 600 && removed > 0 && bodies > 0 && stone > 0, $"coverage: {n} cases, {removed} removed, {bodies} bodies, {stone} stone, {offArena} off the arena");
    }
}

/// <summary>
/// A SotSB fight in the host (s156): save A loaded from the player's folder, the kit from <c>PorFight.Kit</c> (SotSB's
/// rules files) with SotSB's stat recalculation, and the script's COMBAT through the encounter host's fight builder.
/// </summary>
public class SotsbFightHostTests
{
    private static string Dir => SotsbData.Dir!;

    /// <summary>Takes the built fight without running it (the default runner would run it to its end).</summary>
    private sealed class Capture : ICombatRunner
    {
        public Fight? Built;
        public int Unbuilt;
        public List<(EclCharacter C, bool OnMap, byte MayCast)> Start = [];
        public void Fight(EncounterState state) => Unbuilt++;
        public void Fight(EncounterState state, Fight fight)
        {
            Built = fight;
            var map = (CombatMap)fight.Geometry;
            Start = fight.List.Select(c => (c, map.OnMap(c), fight.Record(c)[CombatRecord.SotsbMayCast])).ToList();
        }
        public void Loot(EncounterState state, AfterCombatOutcome outcome) { }
        public void PartyDestroyed(EncounterState state) { }
        public void Shop(EncounterState state) { }
        public void Temple(EncounterState state) { }
    }

    private sealed class NoUi : IAreaUi
    {
        public GoldBox.Core.Doors.DoorAction? ChooseDoorAction(GoldBox.Core.Doors.DoorBarrier barrier,
            IReadOnlyList<GoldBox.Core.Doors.DoorAction> choices) => null;
        public void Bump() { }
        public void Hold(TimeSpan time) { }
        public void Message(AreaMessage message) { }
        public bool Camp() => false;
    }

    private static readonly Lazy<string> ModuleDir = new(() => TestImportCache.Import("sotsb-module", Dir,
        importer: (g, o) => GoldBox.Data.Module.Sotsb.SotsbImporter.Import(g, o)).Dir);

    [SotsbHostFact]
    public void A_scripts_combat_starts_a_sotsb_fight_in_the_host() => CombatStartsAFight(new SotsbGameDirectory(Dir));

    /// <summary>The same from the imported module (its rules files: the kit's tables and the recalculation's,
    /// <c>rules/recalc.json</c>), with save A from the folder.</summary>
    [SotsbHostFact]
    public void A_scripts_combat_starts_a_sotsb_fight_from_the_module() =>
        CombatStartsAFight(GoldBox.Data.Module.GameModule.OpenContent(ModuleDir.Value));

    /// <summary>The module's <c>features.difficulty</c> on SotSB's play (step 18c, s207 lane D): the level LOADMON's
    /// scaling reads (<see cref="GoldBox.Data.Por.PorGame.Encounter"/>'s Difficulty, from $4CF4) is the save's word where
    /// the module allows the choice, and the module's default where it does not.</summary>
    [SotsbHostFact]
    public void A_module_that_forbids_the_level_plays_sotsb_at_its_default()
    {
        var root = Path.Combine(new TempFolder().Path, "locked");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, GoldBox.Data.Module.ModuleManifest.FileName),
            "{ \"formatVersion\": \"0.2\", \"id\": \"locked\", \"dependsOn\": [{ \"id\": \"sotsb\" }], " +
            "\"features\": { \"difficulty\": { \"allowed\": false, \"default\": \"novice\" } } }");
        foreach (bool locked in new[] { false, true })
        {
            var content = locked
                ? GoldBox.Data.Module.GameModule.OpenContent(root, [Path.GetDirectoryName(ModuleDir.Value)!])
                : GoldBox.Data.Module.GameModule.OpenContent(ModuleDir.Value);
            var player = new GoldBox.Data.Por.PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
                new ScriptedEncounterUi { StopWhenInputMissing = true }, new Capture(), new NoUi(), QuickFight: true);
            var g = GoldBox.Data.Por.PorGame.FromSotsbSave(content, GoldBox.Data.Por.PorViewArt.Load(new SotsbContent(Dir)),
                Path.Combine(Dir, "SAVGAMA.DAT"), player, 1);
            g.SotsbLevel = DifficultyLevel.Champion; // the save's word: CHAMPION
            Assert.Equal(locked ? DifficultyLevel.Novice : DifficultyLevel.Champion, g.Encounter.Difficulty!());
        }
    }

    private static void CombatStartsAFight(GoldBox.Data.Games.IGameContent content)
    {
        Assert.True(GoldBox.Data.Por.PorFight.Kit(content) is { Sotsb: true });
        var runner = new Capture();
        var player = new GoldBox.Data.Por.PorPlayer(new ScriptedEclHost { StopWhenInputMissing = true },
            new ScriptedEncounterUi { StopWhenInputMissing = true }, runner, new NoUi(), QuickFight: true);
        var g = GoldBox.Data.Por.PorGame.FromSotsbSave(content, GoldBox.Data.Por.PorViewArt.Load(new SotsbContent(Dir)),
            Path.Combine(Dir, "SAVGAMA.DAT"), player, 1);
        Assert.True(g.Kit is { Sotsb: true, Program: FightProgram.Cotab });
        Assert.NotNull(g.Vm.SotsbStatRecalc);
        g.Encounter.ClearMonsters();
        g.Encounter.LoadMonster(1, 4, 1);
        g.Encounter.Combat();
        Assert.Equal(0, runner.Unbuilt);
        var fight = Assert.IsType<Fight>(runner.Built);
        Assert.True(fight.Sotsb);
        // At the fight's start (the after-combat step has run since: the runner did not fight)
        Assert.Equal(6 + 4, runner.Start.Count);
        Assert.All(runner.Start, s => Assert.Equal(1, s.MayCast));
        Assert.All(runner.Start.Where(s => s.C[CombatRules.InPlay] != 0), s => Assert.True(s.OnMap));
        Assert.DoesNotContain(g.Vm.Diagnostics, d => d.Contains("tpov_0151:2141"));
        // The stat recalculation the records ran is SotSB's (the movement it writes: 0x1B6 = the return / 2, > 0 for a
        // party member in play), not PoR's START 0x1758 (which writes PoR's offsets).
        Assert.All(runner.Start.Take(6).Select(s => s.C).Where(c => c[CombatRules.InPlay] != 0), c => Assert.True(c.Record[0x1B6] > 0));
    }
}
