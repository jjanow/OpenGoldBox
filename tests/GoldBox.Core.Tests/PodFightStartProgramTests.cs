using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

// The fight start's call tree runs every routine of PoD tpov_0065 but the empty initialiser (entry counts over the
// oracle's 600 cases, s176 lane C3): PoD tpov_0065:0000, PoD tpov_0065:008d, PoD tpov_0065:0183, PoD tpov_0065:0228,
// PoD tpov_0065:1090 and PoD tpov_0065:1209 among them; PoD tpov_0065:1e18 is empty.
/// <summary>
/// PoD's fight start <c>tpov_0065:1c1e</c> (docs/re/pod-combat.md section 2) against the program run whole under emulation
/// (<c>tools/scripts/pod_fightstart_oracle.py</c>, private fixture <c>pod/program-v1.10/fightstart.json</c>): the fight
/// built on the PoD kit from the player's folder (<see cref="PodFight.Kit(PodProgram, BaseItemTable)"/>) must give the same
/// 3D or outdoor arena and view origin, slots, bodies, list after the removals, combat records (PoD's 0x16 bytes), NPC
/// morale bytes, in-play bytes, enemy hit-point percentage, RandSeed, stat recalculations in list order and one trigger
/// 8 per creature with PoD +0x10 = 0.
/// </summary>
[Collection("PodHostScreens")] // FightPlacement.PodKeepPlacementTeamBug, shared with PodFightHostingTests
public class PodFightStartProgramTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "fightstart.json");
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
                Skip = "needs the private fixture pod/program-v1.10/fightstart.json";
            else if (!PodData.Present)
                Skip = PodData.SkipReason;
        }
    }

    private static int I(JsonElement e, string name) => e.GetProperty(name).GetInt32();

    [FightStartFact]
    public void The_fight_start_matches_PoD_tpov_0065_1c1e()
    {
        var program = PodProgram.Open(PodData.Dir!)!;
        var items = new BaseItemTable(File.ReadAllBytes(Directory.EnumerateFiles(PodData.Dir!)
            .First(f => Path.GetFileName(f).Equals("ITEMS", StringComparison.OrdinalIgnoreCase))));
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, removed = 0, bodies = 0, outdoor = 0, offArena = 0, moraleFixed = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
            var who = new List<EclCharacter>();
            foreach (var c in k.GetProperty("creatures").EnumerateArray())
            {
                var b = new byte[Rec];
                b[0x1ED] = (byte)I(c, "status");
                b[0x1EE] = (byte)I(c, "inPlay");
                b[0x1EF] = (byte)I(c, "hostile");
                b[0x131] = (byte)I(c, "size");
                b[0x147] = (byte)I(c, "npc");
                b[0xB2] = (byte)I(c, "hpMax");
                b[0x1FC] = (byte)I(c, "hp");
                var ch = new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = $"C{who.Count}" };
                who.Add(ch);
                memory.Party.Members.Add(ch);
            }
            var g = memory.PodGlobals;
            g[FightPlacement.PodPartySizeByte] = (byte)I(k, "partySize");
            g[FightPlacement.PodDungeonByte] = (byte)I(k, "dungeon");
            g[FightPlacement.PodRiverByte] = (byte)I(k, "river");
            g[FightPlacement.PodDistanceByte] = (byte)I(k, "distance");
            var state = new EncounterState();
            foreach (var c in who.Where(c => c[CombatRules.Hostile] == 1))
                state.Monsters.Add(c);
            var kit = PodFight.Kit(program, items)!;
            var recalcs = new List<int>();
            kit.Recalculate = c => recalcs.Add(who.IndexOf(c));
            int script = I(k, "script");
            var area = new FightStartArea
            {
                ViewMode = FightPlacement.PodDungeonArena(memory) ? 1 : 0, PartyX = I(k, "x"), PartyY = I(k, "y"),
                PartyFacing = I(k, "facing"), EclBlock = script, PodSides = I(k, "sides"),
                Map = new AreaMap(Convert.FromHexString(k.GetProperty("planes").GetString()!)) { Bounded = script is 0 or 0x50 },
            };
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            Fight fight;
            FightPlacement.PodKeepPlacementTeamBug = true; // the program's team variable (original-bugs.md "PoD placement team")
            try
            {
                fight = kit.Create(memory, state, rng.Next, area);
            }
            finally
            {
                FightPlacement.PodKeepPlacementTeamBug = false;
            }
            var map = (CombatMap)fight.Geometry;
            string id = $"case {n}";
            if (n == 1)
            {
                // the kit's aim reads PoD tpov_00bb:0d5b (FightSpells.PodRange), not the bare seam default 1: a spell
                // whose range is a fixed amount above 1 (no per-level part, no area, not a touch spell)
                var table = kit.Spells;
                int sp = Enumerable.Range(1, table.Size - 1).First(i => table[i].RangeVar == 0 && table[i].RangeFixed is > 1 and < 0xFF
                                                                        && table[i].Area == 0 && i != 0x7D);
                Assert.Equal(table[sp].RangeFixed, fight.PodAim!.SpellRange(sp));
                Assert.Equal(((FightSpells)fight.Spells!).Range(sp), fight.PodAim.SpellRange(sp));
            }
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
            }
            var after = k.GetProperty("listAfter").EnumerateArray().Select(e => e.GetInt32()).ToList();
            removed += who.Count - after.Count;
            Check("list after", string.Join(",", after), string.Join(",", fight.List.Select(c => who.IndexOf(c))));
            var recs = k.GetProperty("records").EnumerateArray().ToList();
            foreach (int i in after)
            {
                Check($"creature {i} combat record", recs[i].GetProperty("combat").GetString()!,
                    Convert.ToHexString(PodCombatRecord.Raw(fight.Record(who[i]))).ToLowerInvariant());
                // A friendly creature past the party with morale 0 or above 0x66: the program gives it the party's
                // size + 0x80, the engine 100 + 0x80 (user s179, original-bugs.md "PoD friendly creatures' morale").
                var src = k.GetProperty("creatures")[i];
                int npcIn = I(src, "npc") & 0x7F, wantNpc = I(recs[i], "npc");
                if (I(src, "hostile") == 0 && i + 1 > I(k, "partySize") && (npcIn == 0 || npcIn > 0x66))
                {
                    Check($"creature {i} program morale reset", I(k, "partySize") + 0x80, wantNpc);
                    wantNpc = FightPlacement.PodNotPartyMorale + 0x80;
                    moraleFixed++;
                }
                Check($"creature {i} morale", wantNpc, (int)who[i][CombatRules.Npc]);
                Check($"creature {i} in play", I(recs[i], "inPlay"), (int)who[i][FightRules.InPlay]);
            }
            Check("hp percent", I(k, "hpPercent"), (int)fight.State.HostileHpPercent);
            Check("seed after", k.GetProperty("seedAfter").GetUInt32(), rng.Seed);
            var log = k.GetProperty("log").EnumerateArray().Select(l => l.EnumerateArray().ToList()).ToList();
            Check("recalcs", string.Join(",", log.Where(l => l[0].GetString() == "recalc").Select(l => l[1].GetInt32())),
                string.Join(",", recalcs));
            Check("triggers", string.Join(",", log.Where(l => l[0].GetString() == "trigger").Select(l => $"{l[1].GetInt32()}:{l[2].GetInt32()}:{l[3].GetInt32()}")),
                string.Join(",", fight.List.Select(c => $"{who.IndexOf(c)}:8:0")));
            if (I(k, "dungeon") == 0)
                outdoor++;
            if (fails.Count > 40)
                break;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differences in {n} cases:\n" + string.Join("\n", fails.Take(40)));
        Assert.True(n >= 600 && removed > 0 && bodies > 0 && outdoor > 100 && moraleFixed > 0, $"coverage: {n} cases, {removed} removed, {bodies} bodies, {outdoor} outdoors, {offArena} off the arena, {moraleFixed} morale fixes");
    }
}
