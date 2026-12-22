using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's fight start <c>tpov_005e:1c58</c> with its placement <c>:17f7</c>, search <c>:1379</c> and square test
/// <c>:122c</c> against the program run whole (<c>tools/scripts/cok_fightstart_oracle.py</c>, s227): the fight built on
/// the CoK kit must give the same arena and view origin, slots, bodies, list after the removals, combat records, morale
/// and in-play bytes, hit-point percentage, generator state and recalculations. The program's triggers
/// (8 then 0x16 for each creature in list order, +0x11 = 0 before) are checked against the order
/// <see cref="FightPlacement.Start"/> is written in, not against observed engine calls.
/// </summary>
public class CokFightStartProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("fightstart.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/fightstart.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static int I(JsonElement e, string name) => e.GetProperty(name).GetInt32();
    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(v => v.GetInt32()).ToArray();

    [OracleFact]
    public void The_fight_start_matches_tpov_005e_1c58()
    {
        var kit = CokFight.Kit(CokData.Open())!;
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, removed = 0, bodies = 0, waiting = 0, offArena = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
            var who = new List<EclCharacter>();
            foreach (var c in k.GetProperty("creatures").EnumerateArray())
            {
                var b = new byte[0x199];
                b[0x188] = (byte)I(c, "status");
                b[0x189] = (byte)I(c, "inPlay");
                b[0x18A] = (byte)I(c, "hostile");
                b[0xCF] = (byte)I(c, "size");
                b[0xE7] = (byte)I(c, "npc");
                b[0x62] = (byte)I(c, "hpMax");
                b[0x197] = (byte)I(c, "hp");
                var ch = new EclCharacter(b, 0x199, CreatureLayout.Cok) { Name = $"C{who.Count}" };
                who.Add(ch);
                memory.Party.Members.Add(ch);
            }
            EncounterHost.WriteCell(memory, FightPlacement.DistanceCell, (ushort)I(k, "distance"));
            EncounterHost.WriteCell(memory, EncounterHost.MoraleThreshold, (ushort)I(k, "morale"));
            EncounterHost.WriteCell(memory, FightPlacement.PartySizeCell, (ushort)I(k, "partySize"));
            EncounterHost.WriteCell(memory, EncounterHost.AttackedAllies, 0xA5A5);
            var state = new EncounterState();
            EncounterHost.StartFight(memory, state);
            foreach (var c in who.Where(c => c[CombatRules.Hostile] == 1))
                state.Monsters.Add(c);
            var log = new List<string>();
            kit.Recalculate = c => log.Add($"recalc,{who.IndexOf(c)}");
            int script = I(k, "script");
            var area = new FightStartArea
            {
                ViewMode = I(k, "view"), PartyX = I(k, "x"), PartyY = I(k, "y"), PartyFacing = I(k, "facing"),
                EclBlock = script, Duel = I(k, "duel") != 0,
                Map = new AreaMap(Convert.FromHexString(k.GetProperty("planes").GetString()!)) { Bounded = script is 0 or 0x50 },
            };
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fight = kit.Create(memory, state, rng.Next, area);
            var map = (CombatMap)fight.Geometry;
            void Check<T>(string what, T want, T got)
            {
                if (!EqualityComparer<T>.Default.Equals(want, got))
                    fails.Add($"case {n}: {what}: program {want}, engine {got}");
            }

            Check("arena", k.GetProperty("arena").GetString()!, Convert.ToHexString(map.Arena.Cells()).ToLowerInvariant());
            var header = Ints(k.GetProperty("header"));
            Check("view", ((sbyte)header[2], (sbyte)header[3]), (map.Arena.ViewX, map.Arena.ViewY));
            var slots = k.GetProperty("slots").EnumerateArray().Select(Ints).ToList();
            Check("slot count", slots.Count, map.SlotCount);
            for (int s = 1; s < slots.Count; s++)
            {
                var v = slots[s - 1];
                var c = map.SlotCreature(s);
                Check($"slot {s} creature", v[4], c is null ? -1 : who.IndexOf(c));
                Check($"slot {s} size", v[3], map.SlotSize(s));
                Check($"slot {s} square", ((sbyte)v[0], (sbyte)v[1]), ((sbyte)map.SlotPosition(s).X, (sbyte)map.SlotPosition(s).Y));
            }
            var bl = k.GetProperty("bodies").EnumerateArray().Select(Ints).ToList();
            // A creature of icon size 0 on a grid square past the arena: the program's body write past the arena buffer is
            // not made (FightPlacement.PlaceAll).
            offArena += bl.RemoveAll(b => (sbyte)b[0] is < 0 or >= CombatArena.Width || (sbyte)b[1] is < 0 or >= CombatArena.Height);
            bodies += bl.Count;
            Check("bodies", string.Join(" ", bl.Select(b => $"{b[0]},{b[1]},{b[2]},{b[3]}")),
                string.Join(" ", map.Bodies.Select(b => $"{b.X},{b.Y},{b.Terrain},{who.IndexOf(b.Creature)}")));
            var after = Ints(k.GetProperty("listAfter"));
            removed += who.Count - after.Length;
            Check("list after", string.Join(",", after), string.Join(",", fight.List.Select(c => who.IndexOf(c))));
            var recs = k.GetProperty("records").EnumerateArray().ToList();
            foreach (int i in after)
            {
                Check($"creature {i} combat record", recs[i].GetProperty("combat").GetString()!,
                    Convert.ToHexString(fight.Record(who[i]).Bytes).ToLowerInvariant());
                Check($"creature {i} morale, in play", (I(recs[i], "npc"), I(recs[i], "inPlay")),
                    (who[i][CombatRules.Npc], who[i][CombatRules.InPlay]));
                if (who[i][CombatRules.Status] == 9)
                    waiting++;
            }
            Check("hp percent", I(k, "hpPercent"), (int)fight.State.HostileHpPercent);
            Check("seed after", k.GetProperty("seedAfter").GetUInt32(), rng.Seed);
            Check("party size", I(k, "partySizeAfter"), EncounterHost.ReadCell(memory, FightPlacement.PartySizeCell));
            Check("attacked allies", I(k, "attackedAllies"), EncounterHost.ReadCell(memory, EncounterHost.AttackedAllies));
            var want = k.GetProperty("log").EnumerateArray().Select(l => string.Join(",", l.EnumerateArray())).ToList();
            Check("recalculations", string.Join(" ", want.Where(l => l.StartsWith("recalc"))), string.Join(" ", log));
            Check("triggers", string.Join(" ", want.Where(l => l.StartsWith("trigger"))),
                string.Join(" ", fight.List.Select(c => $"trigger,{who.IndexOf(c)},8,0 trigger,{who.IndexOf(c)},22,0")));
            Check("round, limit", (0, 15), (fight.State.RoundCounter, fight.State.RoundLimit));
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases ({offArena} bodies off the arena):\n" + string.Join("\n", fails.Take(40)));
        Assert.True(n >= 400 && removed > 0 && bodies > 0 && waiting > 0,
            $"coverage: {n} cases, {removed} removed, {bodies} bodies, {waiting} waiting");
    }
}
