using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's spent-ammunition part of the attack <c>tpov_0088:1a45</c> against the program
/// (tools/scripts/cok_c1_drop_oracle.py, fixture cok/program-v1.2/c1_drop.json, s222 lane C1):
/// <see cref="FightRules.DropSpentWeaponCok"/> (the type-0x43 gate <c>tpov_00e6:3086</c>, the count, the copy into the
/// treasure list after the last thrown item, the removal <c>tpov_00e6:1697</c>).
/// </summary>
public class CokDropProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "c1_drop.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || CokData.Dir is null)
                Skip = "needs the private fixture cok/program-v1.2/c1_drop.json and GOLDBOX_COK_DIR";
        }
    }

    private static string Name(JsonElement e) => e.ValueKind == JsonValueKind.Number ? e.GetInt32().ToString() : e.GetString()!;

    [OracleFact]
    public void Drop_matches_tpov_0088_1a45()
    {
        var items = CokFight.Kit(CokData.Open())!.Items;
        var root = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;
        var fails = new List<string>();
        int n = 0, copies = 0, gated = 0;
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var attacker = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
            var own = c.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            attacker.Items.AddRange(own);
            var treasure = c.GetProperty("treasure").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            var state = new EncounterState();
            state.TreasureItems.AddRange(treasure);
            var outside = new byte[0x3F];
            string last = Name(c.GetProperty("last"));
            state.LastThrownItem = last == "-1" ? null : last == "x" ? outside : treasure[int.Parse(last)];
            var fight = new FightState();
            fight.AttacksMade[1] = (byte)c.GetProperty("made").GetInt32();
            var ammo = own[c.GetProperty("ammo").GetInt32()];
            FightRules.DropSpentWeaponCok(attacker, ammo, fight, state, items);
            byte[]? copy = state.TreasureItems.FirstOrDefault(t => !treasure.Contains(t));
            string Of(byte[]? t) => t is null ? "-1" : ReferenceEquals(t, outside) ? "x" : ReferenceEquals(t, copy) ? "c"
                : treasure.Contains(t) ? treasure.IndexOf(t).ToString() : "?";
            void Check(string what, string got, string want)
            {
                if (got != want)
                    fails.Add($"case {n} {what}: {got} vs {want}");
            }
            Check("count", ammo[0x39].ToString(), c.GetProperty("countAfter").GetInt32().ToString());
            Check("items", string.Join(",", attacker.Items.Select(t => own.IndexOf(t))),
                string.Join(",", c.GetProperty("itemsAfter").EnumerateArray().Select(Name)));
            Check("treasure", string.Join(",", state.TreasureItems.Select(Of)),
                string.Join(",", c.GetProperty("treasureAfter").EnumerateArray().Select(Name)));
            Check("last", Of(state.LastThrownItem), Name(c.GetProperty("lastAfter")));
            if (c.GetProperty("copy").GetString() is { } hex && copy is not null)
            {
                var want = Convert.FromHexString(hex);
                var got = (byte[])copy.Clone();
                got.AsSpan(0x2A, 4).Clear(); // the list link: the program's heap
                want.AsSpan(0x2A, 4).Clear();
                Check("copy", Convert.ToHexString(got), Convert.ToHexString(want));
                copies++;
            }
            int r = c.GetProperty("readied").GetInt32();
            gated += r >= 0 && own[r][0x2E] == CokRecordRules.ThrowableType ? 1 : 0;
        }
        Assert.True(n >= 500, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(copies > 20 && gated > 20, $"only {copies} copies, {gated} gated");
    }
}
