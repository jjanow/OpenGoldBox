using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's cloud spells Stinking Cloud <c>tpov_0113:29c5</c> and Cloud Kill <c>tpov_0113:4f39</c> (docs/re/sotsb-party.md
/// §4b "The cloud spells") against the program run under emulation (<c>tools/scripts/sotsb_cloud_oracle.py</c>, private
/// fixture <c>sotsb/program-v1.30/clouds.json</c>): the cells laid (<see cref="EffectHandlers.LayCloud"/> with
/// <see cref="CloudTerrains.Sotsb"/>), the new node's bytes, the arena cells written, the effect's number and the
/// creatures the terrain check is called for, on the combat map tables read from the player's program.
/// </summary>
public class SotsbCloudProgramTests
{
    private const int Rec = 0x1B7;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "clouds.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class CloudFactAttribute : FactAttribute
    {
        public CloudFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/clouds.json";
            else if (!SotsbData.Present)
                Skip = SotsbData.SkipReason;
        }
    }

    private static List<CotabCloud> Clouds(JsonElement list, List<EclCharacter> who)
    {
        var res = new List<CotabCloud>();
        foreach (var c in list.EnumerateArray())
        {
            var k = new CotabCloud
            {
                Caster = who[c.GetProperty("caster").GetInt32()], Index = c.GetProperty("index").GetInt32(),
                X = c.GetProperty("x").GetInt32(), Y = c.GetProperty("y").GetInt32(),
            };
            var used = c.GetProperty("used").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var under = c.GetProperty("under").EnumerateArray().Select(v => v.GetInt32()).ToList();
            for (int i = 0; i < used.Count; i++)
            {
                k.Used[i + 1] = used[i] != 0;
                k.Under[i + 1] = (byte)under[i];
            }
            res.Add(k);
        }
        return res;
    }

    [CloudFact]
    public void The_cloud_spells_match_tpov_0113_29c5_and_4f39()
    {
        var tables = SotsbFight.Tables(SotsbProgram.Open(SotsbData.Open())!.Program.Ds, fromProgram: true);
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, written = 0, overCloud = 0, overBody = 0, checks = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            bool kill = k.GetProperty("kind").GetString() == "kill";
            var map = new CombatMap(tables);
            var arena = map.Arena.Bytes;
            byte b = (byte)k.GetProperty("base").GetInt32();
            Array.Fill(arena, b, CombatArena.HeaderSize, CombatArena.Size - CombatArena.HeaderSize);
            foreach (var c in k.GetProperty("cells").EnumerateArray())
                map.Arena[c[0].GetInt32(), c[1].GetInt32()] = (byte)c[2].GetInt32();
            var before = (byte[])arena.Clone();
            var slotList = k.GetProperty("slots").EnumerateArray().ToList();
            int nslot = slotList.Count == 0 ? 0 : slotList.Max(s => s[2].GetInt32());
            var who = Enumerable.Range(0, Math.Max(nslot, 1) + 1)
                .Select(_ => new EclCharacter(new byte[Rec], Rec, CreatureLayout.Sotsb)).ToList();
            for (int s = 1; s <= nslot; s++)
                map.SetSlotCreature(s, who[s]);
            foreach (var s in slotList)
                map.SetSlotAt(s[0].GetInt32(), s[1].GetInt32(), s[2].GetInt32());
            foreach (var body in k.GetProperty("bodies").EnumerateArray())
                map.Bodies.Add(new CombatMap.Body(who[0], body[0].GetInt32(), body[1].GetInt32(), (byte)body[2].GetInt32()));
            var list1 = Clouds(k.GetProperty("clouds1"), who);
            var list2 = Clouds(k.GetProperty("clouds2"), who);
            var own = kill ? list2 : list1;
            var cur = who[0];
            int number = own.Take(Math.Max(0, own.Count - 1)).Count(x => ReferenceEquals(x.Caster, cur));
            var aim = k.GetProperty("aim");
            var cloud = new CotabCloud { Caster = cur, Index = number, X = aim[0].GetInt32(), Y = aim[1].GetInt32() };
            own.Add(cloud);
            var cells = kill ? CotabCloud.Cells2 : CotabCloud.Cells1;
            int count = cells.Length - 1;
            var slots = EffectHandlers.LayCloud(map, cloud, cells, own, list1, CloudTerrains.Sotsb, kill);

            var node = Convert.FromHexString(k.GetProperty("node").GetString()!);
            for (int i = 1; i <= count; i++)
            {
                if ((node[0x10 + i] != 0) != cloud.Used[i] || node[7 + i] != cloud.Under[i])
                    fails.Add($"case {n} ({(kill ? "kill" : "stinking")}): cell {i} used {cloud.Used[i]} under {cloud.Under[i]:X2}, program {node[0x10 + i]} {node[7 + i]:X2}");
                if (cloud.Used[i])
                {
                    var (x, y) = cloud.Cell(cells, i);
                    var t = CombatArena.InArena(x, y) ? before[CombatArena.HeaderSize + y * CombatArena.Width + x] : 0;
                    if (t == 0x1D || t == 0x1B)
                        overCloud++;
                    if (t is 0x1C or 0x1E && t != cloud.Under[i])
                        overBody++;
                }
            }
            if (node[0x1C] != number)
                fails.Add($"case {n}: number {number}, program {node[0x1C]}");
            var changed = new List<(int, int, int)>();
            for (int i = CombatArena.HeaderSize; i < CombatArena.Size; i++)
                if (arena[i] != before[i])
                    changed.Add(((i - CombatArena.HeaderSize) % CombatArena.Width, (i - CombatArena.HeaderSize) / CombatArena.Width, arena[i]));
            var want = k.GetProperty("arena_changed").EnumerateArray().Select(c => (c[0].GetInt32(), c[1].GetInt32(), c[2].GetInt32())).ToList();
            if (!want.SequenceEqual(changed))
                fails.Add($"case {n}: arena {string.Join(" ", changed)} vs {string.Join(" ", want)}");
            written += changed.Count;
            // The log: the effect (0x28 / 0x5B for the level in minutes, param level + number × 16, removal on), then the
            // terrain checks: Stinking Cloud's slots made unique, Cloud Kill's one per cell (the program's way).
            var log = k.GetProperty("log").EnumerateArray().ToList();
            int level = k.GetProperty("level").GetInt32();
            var effect = log[0];
            if (effect[2].GetInt32() != (kill ? 0x5B : 0x28) || effect[3].GetInt32() != level
                || effect[4].GetInt32() != (byte)(level + number * 16) || effect[5].GetInt32() != 1)
                fails.Add($"case {n}: effect {effect}");
            if (!kill)
                for (int i = 2; i <= count; i++)
                    for (int j = 1; j <= count; j++)
                        if (slots[i] == slots[j] && i != j)
                            slots[i] = 0;
            var checkedSlots = Enumerable.Range(1, count).Where(i => slots[i] != 0).Select(i => slots[i]).ToList();
            var programChecks = log.Skip(1).Select(e => e[1].GetInt32()).ToList();
            if (!checkedSlots.SequenceEqual(programChecks))
                fails.Add($"case {n}: checks {string.Join(",", checkedSlots)} vs {string.Join(",", programChecks)}");
            checks += programChecks.Count;
        }
        Assert.True(n >= 800 && written > 1000 && overCloud > 50 && overBody > 20 && checks > 500,
            $"{n} cases, {written} cells written, {overCloud} over a cloud, {overBody} over a body, {checks} checks");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(25)));
    }
}
