using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using static GoldBox.Core.Tests.PodCombatAiProgramTests;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's combat rows of unit <c>tpov_00ec</c> (<see cref="PodCombatRows"/>, <see cref="CombatMap.DistancePod"/>,
/// <see cref="CombatMap.DirectionTowardPod(EclCharacter, EclCharacter)"/>; docs/re/pod-combat-ai.md section 23) against
/// the program run under emulation: <c>tools/scripts/pod_combat_rows_oracle.py</c>, private fixtures
/// <c>pod/program-v1.10/combat-rows-*.json</c> (made-up records; the program's answers).
/// </summary>
public class PodCombatRowsProgramTests
{
    private static JsonElement Load(string name) => JsonDocument.Parse(File.ReadAllText(Find(name)!)).RootElement;

    private static IEnumerable<(JsonElement Root, JsonElement Case, int N)> Cases(string kind)
    {
        var root = Load($"combat-rows-{kind}.json");
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
            yield return (root, k, n++);
        Assert.Equal(300, n);
    }

    private static (List<EclCharacter> Creatures, List<CombatRecord> Combats) Creatures(JsonElement k)
    {
        var crs = new List<EclCharacter>();
        var combats = new List<CombatRecord>();
        foreach (var c in k.GetProperty("creatures").EnumerateArray())
        {
            var rec = new byte[0x1FE];
            if (c.TryGetProperty("fields", out var f))
                foreach (var p in f.EnumerateObject())
                    rec[Convert.ToInt32(p.Name, 16)] = (byte)p.Value.GetInt32();
            var ch = new EclCharacter(rec, 0x1FE, CreatureLayout.Pod);
            if (c.TryGetProperty("items", out var items))
                foreach (var it in items.EnumerateArray())
                {
                    var item = new byte[0x3F];
                    item[0x2E] = (byte)it[0].GetInt32();
                    item[CombatRules.ItemEquipped] = (byte)it[1].GetInt32();
                    ch.Items.Add(item);
                }
            if (c.TryGetProperty("effects", out var effs))
                foreach (var e in effs.EnumerateArray())
                    ch.Effects.Add([(byte)e.GetInt32(), 0, 0, 0, 0]);
            crs.Add(ch);
            var comb = new CombatRecord();
            PodCombatRecord.Load(comb, c.GetProperty("combat").EnumerateArray().Select(b => (byte)b.GetInt32()).ToArray());
            combats.Add(comb);
        }
        return (crs, combats);
    }

    private static byte[] Raw(CombatRecord c) => PodCombatRecord.Raw(c);

    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(v => v.GetInt32()).ToArray();

    private static CombatMap Map(JsonElement root, JsonElement k, List<EclCharacter> crs)
    {
        var terrain = Convert.FromHexString(root.GetProperty("terrain").GetString()!);
        var tables = new CombatTables(terrain, new byte[64], new byte[16], new byte[16], new byte[4], new byte[8], new byte[8],
            new byte[60]);
        var map = new CombatMap(tables) { PodIconCells = Convert.FromHexString(root.GetProperty("icon_cells").GetString()!) };
        var a = k.GetProperty("arena");
        map.Arena.Bytes[2] = (byte)a.GetProperty("origin")[0].GetInt32();
        map.Arena.Bytes[3] = (byte)a.GetProperty("origin")[1].GetInt32();
        map.Arena.Bytes[5] = 1;
        map.Arena.LineMode = (byte)a.GetProperty("mode").GetInt32();
        byte ground = (byte)a.GetProperty("ground").GetInt32();
        for (int x = 0; x < CombatArena.Width; x++)
            for (int y = 0; y < CombatArena.Height; y++)
                map.Arena[x, y] = ground;
        foreach (var s in a.GetProperty("squares").EnumerateArray())
            map.Arena[s[0].GetInt32(), s[1].GetInt32()] = (byte)s[2].GetInt32();
        int n = 0;
        foreach (var s in k.GetProperty("slots").EnumerateArray())
        {
            n++;
            map.SetSlotCreature(n, crs[s[0].GetInt32()]);
            map.SetSlotPosition(n, s[1].GetInt32(), s[2].GetInt32());
            map.SetSlotSize(n, s[3].GetInt32());
        }
        map.SlotCount = n;
        map.Rebuild();
        return map;
    }

    /// <summary>PoD tpov_00ec:2c22, the distance between two creatures (the list's entries put back, not its count).</summary>
    [FixtureFact("combat-rows-dist.json")]
    public void Distance_tpov_00ec_2c22_matches_the_program()
    {
        foreach (var (root, k, n) in Cases("dist"))
        {
            var (crs, _) = Creatures(k);
            var map = Map(root, k, crs);
            int i = 0;
            foreach (var e in k.GetProperty("list").EnumerateArray())
                map.SetTargetAt(++i, new CombatMap.Target(e[0].GetInt32(), e[1].GetInt32(), e[2].GetInt32()));
            map.TargetCount = k.GetProperty("listCount").GetInt32();
            var who = Ints(k.GetProperty("who"));
            int d = map.DistancePod(crs[who[1]], crs[who[0]]);
            Assert.True(k.GetProperty("result").GetInt32() == d, $"case {n}: {d}");
            Assert.Equal(k.GetProperty("count").GetInt32(), map.TargetCount);
            int j = 0;
            foreach (var e in k.GetProperty("after").EnumerateArray())
            {
                var t = map.TargetAt(++j);
                Assert.Equal(Ints(e), new[] { t.Slot, t.Dist, t.Dir });
            }
        }
    }

    /// <summary>PoD tpov_00ec:36c5, the direction between two creatures (straight directions asked first).</summary>
    [FixtureFact("combat-rows-dir.json")]
    public void Direction_tpov_00ec_36c5_matches_the_program()
    {
        foreach (var (root, k, n) in Cases("dir"))
        {
            var (crs, _) = Creatures(k);
            var map = Map(root, k, crs);
            var who = Ints(k.GetProperty("who"));
            Assert.True(k.GetProperty("result").GetInt32() == map.DirectionTowardPod(crs[who[1]], crs[who[0]]), $"case {n}");
        }
    }

    /// <summary>PoD tpov_00ec:0ebf's readied pointers, then tpov_00ec:3280, :32c3 and :330e.</summary>
    [FixtureFact("combat-rows-weapon.json")]
    public void Readied_items_and_weapon_tests_tpov_00ec_3280_32c3_330e_match_the_program()
    {
        foreach (var (_, k, n) in Cases("weapon"))
        {
            var (crs, _) = Creatures(k);
            var c = crs[0];
            var table = new byte[BaseItemTable.EntrySize * BaseItemTable.Count];
            foreach (var p in k.GetProperty("itemTable").EnumerateObject())
                Ints(p.Value).Select(v => (byte)v).ToArray().CopyTo(table, int.Parse(p.Name) * BaseItemTable.EntrySize);
            var items = new BaseItemTable(table);
            var slots = PodCombatRows.Readied(c, items).Select(it => it is null ? -1 : c.Items.IndexOf(it)).ToArray();
            Assert.True(Ints(k.GetProperty("slots")).SequenceEqual(slots), $"case {n}: slots {string.Join(',', slots)}");
            Assert.Equal(k.GetProperty("ranged").GetInt32() != 0, PodCombatRows.HasRangedWeapon(c, items));
            Assert.Equal(k.GetProperty("thrown").GetInt32() != 0, PodCombatRows.HasThrowableWeapon(c, items));
            bool found = PodCombatRows.FindAmmo(c, items, out var ammo);
            Assert.Equal(k.GetProperty("ammo").GetInt32() != 0, found);
            Assert.Equal(k.GetProperty("ammoItem").GetInt32(), ammo is null ? -1 : c.Items.IndexOf(ammo));
        }
    }

    /// <summary>PoD tpov_00ec:0e7a, helpless (effect ids DS:400E..4011 looked up by tpov_00ec:27c1).</summary>
    [FixtureFact("combat-rows-helpless.json")]
    public void Helpless_tpov_00ec_0e7a_matches_the_program()
    {
        foreach (var (root, k, n) in Cases("helpless"))
        {
            Assert.Equal(Ints(root.GetProperty("helpless_ids")), PodCombatRows.HelplessEffects.Select(b => (int)b));
            var (crs, _) = Creatures(k);
            Assert.True((k.GetProperty("result").GetInt32() != 0) == PodCombatRows.IsHelpless(crs[0]), $"case {n}");
        }
    }

    /// <summary>PoD tpov_00ec:2cf6, a creature's actions end.</summary>
    [FixtureFact("combat-rows-ends.json")]
    public void End_of_actions_tpov_00ec_2cf6_matches_the_program()
    {
        foreach (var (_, k, _) in Cases("ends"))
        {
            var (_, combats) = Creatures(k);
            Assert.True(PodCombatRows.EndActions(combats[0]));
            Assert.Equal(Ints(k.GetProperty("combat")), Raw(combats[0]).Select(b => (int)b));
        }
    }

    /// <summary>PoD tpov_00ec:2851, what a hit does.</summary>
    [FixtureFact("combat-rows-damage.json")]
    public void Damage_tpov_00ec_2851_matches_the_program()
    {
        foreach (var (_, k, n) in Cases("damage"))
        {
            var (crs, combats) = Creatures(k);
            var teams = Ints(k.GetProperty("teams")).Select(v => (byte)v).ToArray();
            var c = crs[0];
            PodCombatRows.Damage(c, k.GetProperty("damage").GetInt32(), combats[0], k.GetProperty("mode").GetInt32() == 5, teams);
            var got = $"{c.Record[PodCombatRows.Hp]} {c.Record[PodCombatRows.Status]} {c.Record[PodCombatRows.InPlay]} " +
                      $"{string.Join(',', teams)} {string.Join(',', Raw(combats[0]))}";
            var exp = $"{k.GetProperty("hp")} {k.GetProperty("status")} {k.GetProperty("inPlay")} " +
                      $"{string.Join(',', Ints(k.GetProperty("teamsAfter")))} {string.Join(',', Ints(k.GetProperty("combat")))}";
            Assert.True(exp == got, $"case {n}: expected {exp} got {got}");
        }
    }

    /// <summary>PoD tpov_00ec:2a17, the team count, and tpov_00ec:29f3, the other side.</summary>
    [FixtureFact("combat-rows-teams.json")]
    public void Team_count_tpov_00ec_2a17_and_side_29f3_match_the_program()
    {
        foreach (var (_, k, _) in Cases("teams"))
        {
            var (crs, _) = Creatures(k);
            var teams = new byte[] { 9, 9 };
            PodCombatRows.CountTeams(crs, teams);
            Assert.Equal(Ints(k.GetProperty("teamsAfter")), teams.Select(b => (int)b));
            Assert.Equal(Ints(k.GetProperty("sides")), crs.Select(c => (int)PodAim.OtherSide(c)));
        }
    }
}
