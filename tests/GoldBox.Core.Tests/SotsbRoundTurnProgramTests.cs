using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's turn <c>tpov_0089:089e</c> (<see cref="Fight.TurnSotsb"/>) and end of round <c>tpov_0089:0f61</c>
/// (<see cref="Fight.EndOfRoundSotsb"/>) against the program run under emulation with every callee trapped and logged
/// (<c>tools/scripts/sotsb_round_oracle.py --turn / --endround</c>, private fixtures
/// <c>sotsb/program-v1.30/round-turn.json</c> and <c>round-end.json</c>; docs/re/sotsb-party.md §4b).
/// </summary>
public class SotsbRoundTurnProgramTests
{
    private const int Rec = 0x1B7;
    private static readonly string? Turn_ = Find("round-turn.json");
    private static readonly string? End_ = Find("round-end.json");
    private static readonly string? Step_ = Find("round-step.json");
    private static readonly string? Dispel_ = Find("round-dispel.json");
    private static readonly string? DispelPass_ = Find("round-dispel-pass.json");
    private static readonly string? Dice_ = Find("round-dice.json");

    private static string? Find(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", name);
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class TurnFactAttribute : FactAttribute
    {
        public TurnFactAttribute()
        {
            if (Turn_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-turn.json";
        }
    }

    public sealed class EndFactAttribute : FactAttribute
    {
        public EndFactAttribute()
        {
            if (End_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-end.json";
        }
    }

    public sealed class StepFactAttribute : FactAttribute
    {
        public StepFactAttribute()
        {
            if (Step_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-step.json";
        }
    }

    public sealed class DiceFactAttribute : FactAttribute
    {
        public DiceFactAttribute()
        {
            if (Dice_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-dice.json";
        }
    }

    public sealed class DispelPassFactAttribute : FactAttribute
    {
        public DispelPassFactAttribute()
        {
            if (DispelPass_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-dispel-pass.json";
        }
    }

    public sealed class DispelFactAttribute : FactAttribute
    {
        public DispelFactAttribute()
        {
            if (Dispel_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/round-dispel.json";
        }
    }

    /// <summary>The oracle's traps on the engine's side: triggers and the terrain check log and apply the case's
    /// writes (<c>c</c> the combat record, <c>r</c> the creature record).</summary>
    private sealed class Logger(List<string> log, JsonElement k) : IFightEffects, IFightController
    {
        public Fight? Fight;
        public List<EclCharacter> All = [];
        public Func<bool> Answer = () => false;

        public void Apply(JsonElement writes, EclCharacter c)
        {
            foreach (var w in writes.EnumerateArray())
            {
                int off = w[1].GetInt32();
                byte v = (byte)w[2].GetInt32();
                if (w[0].GetString() == "c")
                    Fight!.Record(c)[off] = v;
                else
                    c.Record[off] = v;
            }
        }

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            int i = All.IndexOf(c);
            log.Add($"trig {trigger} {i}");
            if (k.TryGetProperty("trig", out var t) && t.TryGetProperty($"{trigger}:{i}", out var w))
                Apply(w, c);
        }

        public void Removed(EclCharacter c, byte[] effect) { }

        public void Terrain(EclCharacter c, FightState fight)
        {
            int i = All.IndexOf(c);
            log.Add($"terrain 0 {i}");
            if (k.TryGetProperty("terr", out var t) && t.TryGetProperty($"{i}", out var w))
                Apply(w, c);
        }

        public void Act(Fight fight, EclCharacter creature, bool auto)
        {
            log.Add($"{(auto ? "ai" : "menu")} {Convert.ToHexString(fight.Record(creature).Bytes).ToLowerInvariant()}");
            // The trapped menu / AI change nothing; the engine's guard then ends the actions, after the program's last
            // read of the record (compared at this call).
            fight.EndActions(creature);
        }

        public bool ContinueBattle()
        {
            log.Add("ask");
            return Answer();
        }
    }

    private static (Fight Fight, List<EclCharacter> All, Logger Logger, List<string> Log) Build(JsonElement k)
    {
        var log = new List<string>();
        var logger = new Logger(log, k);
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        var all = new List<EclCharacter>();
        foreach (var r in k.GetProperty("records").EnumerateArray())
        {
            var c = new EclCharacter(Convert.FromHexString(r.GetString()!), Rec, CreatureLayout.Sotsb);
            all.Add(c);
            memory.Party.Members.Add(c);
        }
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next, logger,
            new GridGeometry(), logger) { Sotsb = true, Program = FightProgram.Cotab };
        logger.Fight = fight;
        logger.All = all;
        var combats = k.GetProperty("combat").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
            Convert.FromHexString(combats[i].GetString()!).AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(all[i]).Bytes);
        return (fight, all, logger, log);
    }

    /// <summary>The oracle's log reduced to the game steps: triggers, the recalculation, the menu or AI with the combat
    /// record it found, the turn's view (<see cref="Fight.TurnTrace"/>), panel (<see cref="Fight.TurnStarted"/>) and
    /// cell redraw (<see cref="Fight.TurnEnded"/>); DS:8E29's visibility test is display only.</summary>
    private static List<string> ProgramLog(JsonElement k) => k.GetProperty("log").EnumerateArray()
        .Select(e => e[0].GetString() switch
        {
            "trig" => $"trig {e[1].GetInt32()} {e[2].GetInt32()}",
            "terrain" => $"terrain {e[1].GetInt32()} {e[2].GetInt32()}",
            "menu" or "ai" => $"{e[0].GetString()} {e[1].GetString()}",
            "clock" => $"clock {e[1].GetInt32()} {e[2].GetInt32()}",
            "visible" => null,
            "panel" => "panel",
            var s => s,
        })
        .OfType<string>().ToList();

    [TurnFact]
    public void The_turn_matches_tpov_0089_089e()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Turn_!));
        var fails = new List<string>();
        int n = 0, acted = 0, skipped = 0, quick = 0, noSpell = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (fight, all, logger, log) = Build(k);
            var me = all[0];
            fight.Recalculate = c =>
            {
                log.Add("recalc");
                logger.Apply(k.GetProperty("recalc"), c);
            };
            fight.TurnTrace = _ => log.Add("view");
            fight.TurnStarted = _ => log.Add("panel");
            fight.TurnEnded = _ => log.Add("cell");
            if ((sbyte)Convert.FromHexString(k.GetProperty("combat")[0].GetString()!)[3] == Fight.SotsbQuickInitiative)
                quick++;
            fight.TurnSotsb(me);
            var want = ProgramLog(k);
            // The engine's view hook stands for tpov_018b:1307(1, 2, c), the cell redraw for tpov_018b:029d(x, y).
            var got = log;
            var wantPlain = want.Select(s => s.StartsWith("view") ? "view" : s.StartsWith("cell") ? "cell" : s).ToList();
            // The combat record: the menu / AI entry carries it as the program had it at that call (the engine's guard
            // ends the actions after); without one, as the routine left it.
            string wantAfter = k.GetProperty("combat_after")[0].GetString()!;
            string gotAfter = Convert.ToHexString(fight.Record(me).Bytes).ToLowerInvariant();
            if (want.Any(s => s.StartsWith("menu") || s.StartsWith("ai")))
            {
                acted++;
                gotAfter = wantAfter;
            }
            else if (want.Count == 1)
                skipped++;
            if (want.Contains("trig 21 0"))
                noSpell++;
            if (!wantPlain.SequenceEqual(got))
                fails.Add($"case {n}: log [{string.Join(", ", got)}] != [{string.Join(", ", wantPlain)}]");
            if (gotAfter != wantAfter)
                fails.Add($"case {n}: combat {gotAfter} != {wantAfter}");
            int current = k.GetProperty("current").GetInt32();
            if ((current == 0) != ReferenceEquals(fight.State.Current, me))
                fails.Add($"case {n}: current");
        }
        Assert.True(n >= 600 && acted > 250 && skipped > 150 && quick > 50 && noSpell > 100,
            $"{n} cases, {acted} acted, {skipped} skipped, {quick} quick, {noSpell} with trigger 0x15");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }

    [EndFact]
    public void The_end_of_round_matches_tpov_0089_0f61()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(End_!));
        var fails = new List<string>();
        int n = 0, done = 0, asked = 0, printed = 0, died = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var (fight, all, logger, log) = Build(k);
            fight.State.RoundCounter = (byte)k.GetProperty("round").GetInt32();
            fight.State.RoundLimit = (byte)k.GetProperty("limit").GetInt32();
            fight.State.RoundLimitWraps = true; // the program's byte; ours: DkkFightHpTests.The_idle_limit_does_not_wrap
            fight.State.HostileHpPercent = 0xEE;
            fight.NoContinueQuestion = k.GetProperty("demo").GetInt32() != 0;
            logger.Answer = () => k.GetProperty("answer").GetInt32() == 'Y';
            fight.MinutePassed = () => log.Add("clock 1 1");
            fight.PartyMemberDying = () => log.Add("print");
            fight.RoundViewRedrawn = () => log.Add("redraw");
            fight.EndOfRoundSotsb(out bool isDone);
            var want = ProgramLog(k);
            if (!want.SequenceEqual(log))
                fails.Add($"case {n}: log [{string.Join(", ", log)}] != [{string.Join(", ", want)}]");
            bool wantDone = k.GetProperty("done").GetInt32() != 0;
            if (isDone != wantDone)
                fails.Add($"case {n}: done {isDone} != {wantDone}");
            if (fight.State.RoundCounter != k.GetProperty("round_after").GetInt32())
                fails.Add($"case {n}: round");
            if (fight.State.HostileHpPercent != k.GetProperty("hp_percent").GetInt32())
                fails.Add($"case {n}: HP percentage {fight.State.HostileHpPercent} != {k.GetProperty("hp_percent").GetInt32()}");
            var teams = k.GetProperty("teams").EnumerateArray().Select(v => v.GetInt32()).ToList();
            if (fight.State.TeamCount[0] != teams[0] || fight.State.TeamCount[1] != teams[1])
                fails.Add($"case {n}: teams");
            var status = k.GetProperty("status_after").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var combats = k.GetProperty("combat_after").EnumerateArray().Select(v => v.GetString()).ToList();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Record[0x1A6] != status[i])
                    fails.Add($"case {n}: creature {i} status {all[i].Record[0x1A6]} != {status[i]}");
                if (Convert.ToHexString(fight.Record(all[i]).Bytes).ToLowerInvariant() != combats[i])
                    fails.Add($"case {n}: creature {i} combat record");
                if (status[i] == 6 && Convert.FromHexString(k.GetProperty("records")[i].GetString()!)[0x1A6] == 5)
                    died++;
            }
            done += wantDone ? 1 : 0;
            asked += want.Contains("ask") ? 1 : 0;
            printed += want.Contains("print") ? 1 : 0;
        }
        Assert.True(n >= 600 && done > 200 && n - done > 100 && asked > 80 && printed > 100 && died > 30,
            $"{n} cases, {done} done, {asked} asked, {printed} printed, {died} died");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
    /// <summary>A <c>--squares</c>-style case's map as the oracle set it up (SotsbRoundProgramTests' map with SotSB's
    /// rules on).</summary>
    private static CombatMap SquaresMap(JsonElement k, EclCharacter c)
    {
        var poked = Convert.FromHexString(k.GetProperty("tables").GetString()!);
        var terrain = new byte[66 * CombatTables.TerrainEntrySize];
        poked.AsSpan(0, Math.Min(poked.Length, terrain.Length - 4)).CopyTo(terrain.AsSpan(4));
        var tables = new CombatTables(terrain, poked.AsSpan(0x70, 64).ToArray(), new byte[16], new byte[16], new byte[4],
            new byte[8], new byte[8], new byte[60]);
        var map = new CombatMap(tables) { Sotsb = true };
        map.SlotCount = k.GetProperty("count").GetInt32();
        var slot0 = k.GetProperty("slot0");
        map.SetSlotPosition(0, slot0[0].GetInt32(), slot0[1].GetInt32());
        int i = 1;
        foreach (var sl in k.GetProperty("slots").EnumerateArray())
        {
            map.SetSlotPosition(i, sl[0].GetInt32(), sl[1].GetInt32());
            map.SetSlotSize(i, sl[2].GetInt32());
            i++;
        }
        if (k.GetProperty("me").GetInt32() is > 0 and var me)
            map.SetSlotCreature(me, c);
        byte b = (byte)k.GetProperty("base").GetInt32();
        for (int y = 0; y < CombatArena.Height; y++)
            for (int x = 0; x < CombatArena.Width; x++)
                map.Arena[x, y] = b;
        foreach (var cell in k.GetProperty("cells").EnumerateArray())
        {
            map.Arena[cell[0].GetInt32(), cell[1].GetInt32()] = (byte)cell[2].GetInt32();
            map.SetSlotAt(cell[0].GetInt32(), cell[1].GetInt32(), cell[3].GetInt32());
        }
        return map;
    }

    /// <summary>The AI's step test <c>tpov_0090:06bb</c> (<see cref="MonsterAi.CanStepSotsb"/> through
    /// <see cref="MonsterAi.CanStepCotab(Fight, EclCharacter, int, CombatMap.CotabProbe, Func{int, byte}, out bool)"/> on
    /// a SotSB map): the answer, the edge flag and whether the saving throw was rolled, on every case.</summary>
    [StepFact]
    public void The_step_test_matches_tpov_0090_06bb()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Step_!));
        var fails = new List<string>();
        int n = 0, yes = 0, edges = 0, saves = 0, stinking = 0, cloudkill = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), Rec, CreatureLayout.Sotsb);
            foreach (var e in k.GetProperty("effects").EnumerateArray())
                c.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            var map = SquaresMap(k, c);
            bool save = k.GetProperty("save").GetInt32() != 0;
            int rolls = 0;
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.Add(c);
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]),
                m => { rolls++; return save ? (ushort)(m - 1) : (ushort)0; }, new EndActionsController(), map)
            { Sotsb = true, Program = FightProgram.Cotab };
            Convert.FromHexString(k.GetProperty("combat").GetString()!).AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(c).Bytes);
            int dir = k.GetProperty("dir").GetInt32();
            var probe = map.ProbeCotab(c, dir);
            bool got = MonsterAi.CanStepCotab(fight, c, dir, probe, map.Tables.Cost, out bool edge);
            bool want = k.GetProperty("result").GetInt32() != 0;
            bool wantEdge = k.GetProperty("edge").GetInt32() != 0;
            int wantRolls = k.GetProperty("saves").GetArrayLength();
            if (got != want || edge != wantEdge || rolls != wantRolls)
                fails.Add($"case {n}: {got} edge {edge} rolls {rolls}, program {want} edge {wantEdge} rolls {wantRolls}");
            yes += want ? 1 : 0;
            edges += wantEdge ? 1 : 0;
            saves += wantRolls;
            stinking += probe.Has1E ? 1 : 0;
            cloudkill += probe.Has1C ? 1 : 0;
        }
        Assert.True(n >= 1000 && yes > 150 && edges > 300 && saves > 25 && stinking > 100 && cloudkill > 100,
            $"{n} cases, {yes} yes, {edges} edge, {saves} saves, {stinking} stinking, {cloudkill} cloudkill");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
    /// <summary>Dispel Magic's square test <c>tpov_0113:3337</c> (<see cref="FightSpells"/>' SotSB walk, with the program's
    /// cells) against <c>sotsb_round_oracle.py --dispel</c>: every roll fails, so each node's tried flag and the
    /// generator after show which squares, lists and cells were tested, in order.</summary>
    [DispelFact]
    public void Dispel_magics_square_test_matches_tpov_0113_3337()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Dispel_!));
        var fails = new List<string>();
        int n = 0, rolled = 0, newlyTried = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var effects = new EffectHandlers(rng.Next) { Sotsb = true };
            var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16],
                new byte[16], new byte[4], new byte[8], new byte[8], new byte[60]);
            var map = new CombatMap(tables) { Sotsb = true };
            byte b = (byte)k.GetProperty("base").GetInt32();
            for (int y = 0; y < CombatArena.Height; y++)
                for (int x = 0; x < CombatArena.Width; x++)
                    map.Arena[x, y] = b;
            foreach (var cell in k.GetProperty("cells").EnumerateArray())
                map.Arena[cell[0].GetInt32(), cell[1].GetInt32()] = (byte)cell[2].GetInt32();
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            var current = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
            memory.Party.Members.Add(current);
            var casters = new List<EclCharacter>();
            foreach (var lv in k.GetProperty("casters").EnumerateArray())
            {
                var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
                c.Record[0x116] = (byte)lv.GetInt32();
                casters.Add(c);
                memory.Party.Members.Add(c);
            }
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next,
                new EndActionsController(), map, effects) { Sotsb = true, Program = FightProgram.Cotab };
            fight.State.Current = current;
            var lists = new[] { effects.CotabClouds2, effects.SotsbClouds3, effects.CotabClouds };
            var made = new List<List<CotabCloud>>();
            var listsJson = k.GetProperty("lists").EnumerateArray().ToList();
            for (int li = 0; li < 3; li++)
            {
                var these = new List<CotabCloud>();
                foreach (var cl in listsJson[li].EnumerateArray())
                {
                    var cloud = new CotabCloud
                    {
                        Caster = casters[cl.GetProperty("caster").GetInt32()], Index = cl.GetProperty("index").GetInt32(),
                        X = cl.GetProperty("x").GetInt32(), Y = cl.GetProperty("y").GetInt32(),
                        DispelTried = cl.GetProperty("tried").GetInt32() != 0,
                    };
                    lists[li].Add(cloud);
                    these.Add(cloud);
                }
                made.Add(these);
            }
            var aim = k.GetProperty("aim");
            var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo>()), effects, rng.Next)
            {
                Aim = (aim[0].GetInt32(), aim[1].GetInt32()), CotabDispelCellsAsProgram = true,
            };
            spells.SotsbDispelCloudsFor(fight, (byte)k.GetProperty("level").GetInt32());
            var want = k.GetProperty("tried_after").EnumerateArray().ToList();
            for (int li = 0; li < 3; li++)
            {
                var w = want[li].EnumerateArray().Select(v => v.GetInt32() != 0).ToList();
                var g = made[li].Select(c => c.DispelTried).ToList();
                if (!w.SequenceEqual(g))
                    fails.Add($"case {n}: list {li} tried [{string.Join(",", g)}] != [{string.Join(",", w)}]");
                newlyTried += w.Count(x => x) - listsJson[li].EnumerateArray().Count(cl => cl.GetProperty("tried").GetInt32() != 0);
            }
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
            if (k.GetProperty("seed").GetUInt32() != k.GetProperty("seed_after").GetUInt32())
                rolled++;
            if (lists.Any(l => l.Count != made[Array.IndexOf(lists, l)].Count))
                fails.Add($"case {n}: a cloud was removed");
        }
        Assert.True(n >= 600 && rolled > 300 && newlyTried > 500, $"{n} cases, {rolled} rolled, {newlyTried} newly tried");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
    /// <summary>Dispel Magic's square test with passing rolls (<c>sotsb_round_oracle.py --dispel-pass</c>): the clouds'
    /// effects removed and their handlers run (Curse's cloud end with SotSB's types, <c>Cotab</c> and <c>Sotsb</c> set as
    /// the kit sets them): the clouds left in each list, the arena around the aimed square, the casters' effects and
    /// the generator after.</summary>
    [DispelPassFact]
    public void Dispel_magic_ends_clouds_as_tpov_0113_3337()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(DispelPass_!));
        var fails = new List<string>();
        int n = 0, ended = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var effects = new EffectHandlers(rng.Next) { Sotsb = true, Cotab = true };
            var tables = new CombatTables(new byte[66 * CombatTables.TerrainEntrySize], new byte[64], new byte[16],
                new byte[16], new byte[4], new byte[8], new byte[8], new byte[60]);
            var map = new CombatMap(tables) { Sotsb = true };
            byte b = (byte)k.GetProperty("base").GetInt32();
            for (int y = 0; y < CombatArena.Height; y++)
                for (int x = 0; x < CombatArena.Width; x++)
                    map.Arena[x, y] = b;
            foreach (var cell in k.GetProperty("cells").EnumerateArray())
                map.Arena[cell[0].GetInt32(), cell[1].GetInt32()] = (byte)cell[2].GetInt32();
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            var current = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
            memory.Party.Members.Add(current);
            var casters = new List<EclCharacter>();
            int ci = 0;
            foreach (var lv in k.GetProperty("casters").EnumerateArray())
            {
                var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb);
                c.Record[0x116] = (byte)lv.GetInt32();
                if (k.GetProperty("effects").TryGetProperty(ci.ToString(), out var effs))
                    foreach (var ef in effs.EnumerateArray())
                        c.Effects.Add([(byte)ef[0].GetInt32(), 0, 0, (byte)ef[1].GetInt32(), (byte)ef[2].GetInt32(), 0, 0, 0, 0]);
                casters.Add(c);
                memory.Party.Members.Add(c);
                ci++;
            }
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next,
                new EndActionsController(), map, effects) { Sotsb = true, Program = FightProgram.Cotab };
            fight.State.Current = current;
            // DS:67E7 as the oracle left it (0: the third list's handler tpov_00a4:30b1 does nothing)
            effects.SotsbNotFightMode = !(k.TryGetProperty("mode", out var mode) && mode.GetInt32() == 5);
            var lists = new[] { effects.CotabClouds2, effects.SotsbClouds3, effects.CotabClouds };
            var made = new List<List<CotabCloud>>();
            var listsJson = k.GetProperty("lists").EnumerateArray().ToList();
            for (int li = 0; li < 3; li++)
            {
                var these = new List<CotabCloud>();
                foreach (var cl in listsJson[li].EnumerateArray())
                {
                    var cloud = new CotabCloud
                    {
                        Caster = casters[cl.GetProperty("caster").GetInt32()], Index = cl.GetProperty("index").GetInt32(),
                        X = cl.GetProperty("x").GetInt32(), Y = cl.GetProperty("y").GetInt32(),
                        DispelTried = cl.GetProperty("tried").GetInt32() != 0,
                    };
                    var used = cl.GetProperty("used").EnumerateArray().ToList();
                    var under = cl.GetProperty("under").EnumerateArray().ToList();
                    for (int i = 0; i < used.Count; i++)
                    {
                        cloud.Used[i + 1] = used[i].GetInt32() != 0;
                        cloud.Under[i + 1] = (byte)under[i].GetInt32();
                    }
                    lists[li].Add(cloud);
                    these.Add(cloud);
                }
                made.Add(these);
            }
            var aim = k.GetProperty("aim");
            int ax = aim[0].GetInt32(), ay = aim[1].GetInt32();
            var spells = new FightSpells(new SpellTable(new Dictionary<int, SpellInfo>()), effects, rng.Next)
            {
                Aim = (ax, ay), CotabDispelCellsAsProgram = true,
            };
            spells.SotsbDispelCloudsFor(fight, (byte)k.GetProperty("level").GetInt32());
            var remaining = k.GetProperty("remaining").EnumerateArray().ToList();
            for (int li = 0; li < 3; li++)
            {
                var want = remaining[li].EnumerateArray().Select(v => v.GetInt32()).ToList();
                var got = lists[li].Select(c => made[li].IndexOf(c)).ToList();
                if (!want.SequenceEqual(got))
                    fails.Add($"case {n}: list {li} left [{string.Join(",", got)}] != [{string.Join(",", want)}]");
                ended += made[li].Count - want.Count;
            }
            var arena = k.GetProperty("arena").EnumerateArray().Select(v => v.GetInt32()).ToList();
            int idx = 0;
            for (int dy = -3; dy <= 3; dy++)
                for (int dx = -3; dx <= 3; dx++, idx++)
                    if (map.Arena[ax + dx, ay + dy] != arena[idx])
                        fails.Add($"case {n}: square ({dx},{dy}) {map.Arena[ax + dx, ay + dy]} != {arena[idx]}");
            var effAfter = k.GetProperty("effects_after").EnumerateArray().ToList();
            for (int i = 0; i < casters.Count; i++)
            {
                var want = effAfter[i].EnumerateArray().Select(v => v.GetInt32()).ToList();
                var got = casters[i].Effects.Select(e => (int)e[0]).ToList();
                if (!want.SequenceEqual(got))
                    fails.Add($"case {n}: caster {i} effects [{string.Join(",", got)}] != [{string.Join(",", want)}]");
            }
            if (rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: seed");
        }
        Assert.True(n >= 600 && ended > 300, $"{n} cases, {ended} clouds ended");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
    /// <summary><c>tpov_0145:1211</c>(sides, count): DS:87D9 = count, then the dice <c>tpov_0145:11c6</c> = PoR's 0x2BD18,
    /// <see cref="EffectHandlers"/>' damage dice (<see cref="FightState.DamageDice"/>) against <c>--dice</c>.</summary>
    [DiceFact]
    public void The_counted_dice_match_tpov_0145_1211()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Dice_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var effects = new EffectHandlers(rng.Next) { Sotsb = true };
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng.Next,
                new EndActionsController(), new GridGeometry(), effects) { Sotsb = true };
            effects.Attach(fight);
            byte got = effects.DamageDiceRoll(k.GetProperty("count").GetInt32(), k.GetProperty("sides").GetInt32());
            if (got != k.GetProperty("result").GetInt32() || fight.State.DamageDice != k.GetProperty("ds87d9").GetInt32() ||
                rng.Seed != k.GetProperty("seed_after").GetUInt32())
                fails.Add($"case {n}: {got} / {fight.State.DamageDice}, program {k.GetProperty("result").GetInt32()} / {k.GetProperty("ds87d9").GetInt32()}");
        }
        Assert.True(n >= 1000, $"{n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
}
