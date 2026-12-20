using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's after-combat share <c>tpov_0047:0037</c> (<see cref="AfterCombat"/> ShareCok) and award <c>tpov_0047:0379</c>
/// (SotSB's AwardSotsb) against the program run under emulation: the private fixtures
/// <c>cok/program-v1.2/after_share.json</c> and <c>after_award.json</c> (<c>tools/scripts/cok_after_oracle.py</c>).
/// </summary>
public class CokAfterCombatTests
{
    private const int Rec = 0x199;
    private static readonly string? Share_ = CokOracleTests.Find("after_share.json");
    private static readonly string? Award_ = CokOracleTests.Find("after_award.json");

    public sealed class ShareFactAttribute : FactAttribute
    {
        public ShareFactAttribute()
        {
            if (Share_ is null)
                Skip = "needs the private fixture cok/program-v1.2/after_share.json";
        }
    }

    public sealed class AwardFactAttribute : FactAttribute
    {
        public AwardFactAttribute()
        {
            if (Award_ is null)
                Skip = "needs the private fixture cok/program-v1.2/after_award.json";
        }
    }

    private static EclCharacter Make(string hex) => new(Convert.FromHexString(hex), Rec, CreatureLayout.Cok);

    [ShareFact]
    public void Share_matches_tpov_0047_0037()
    {
        var root = JsonDocument.Parse(File.ReadAllText(Share_!)).RootElement;
        var fails = new List<string>();
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            string what = $"case {n++}";
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
            var state = new EncounterState { Duel = k.GetProperty("duel").GetInt32() != 0 };
            var recs = k.GetProperty("records").EnumerateArray().ToList();
            var items = k.GetProperty("items").EnumerateArray().ToList();
            var nps = k.GetProperty("notparty").EnumerateArray().ToList();
            for (int j = 0; j < recs.Count; j++)
            {
                var c = Make(recs[j].GetString()!);
                foreach (var it in items[j].EnumerateArray())
                    c.Items.Add(Convert.FromHexString(it.GetString()!));
                memory.Party.Members.Add(c);
                if (nps[j].GetInt32() == 1)
                    state.NotParty.Add(c);
            }
            EncounterHost.WriteCell(memory, 0x7EE3 - 0x1100, (ushort)k.GetProperty("noitems").GetInt32());
            EncounterHost.WriteCell(memory, 0x7F3E - 0x1100, (ushort)k.GetProperty("size").GetInt32());
            int p = 0;
            foreach (var v in k.GetProperty("pool").EnumerateArray())
                state.Money[p++] = v.GetUInt32();
            foreach (var t in k.GetProperty("treasure").EnumerateArray())
                state.TreasureItems.Add(Convert.FromHexString(t.GetString()!));
            int thrown = k.GetProperty("thrown").GetInt32();
            state.LastThrownItem = thrown >= 0 ? state.TreasureItems[thrown] : null;

            var step = new AfterCombat(memory, state, _ => 0, []);
            int share = step.ShareCok((byte)k.GetProperty("notinplay").GetInt32());
            if (share != k.GetProperty("share").GetInt32())
                fails.Add($"{what}: share {share} vs {k.GetProperty("share")}");
            var after = k.GetProperty("poolafter").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
            for (int q = 0; q < 7; q++)
                if (state.Money[q] != after[q])
                    fails.Add($"{what}: pool {q} {state.Money[q]} vs {after[q]}");
            if (step.CokHostileFound != (k.GetProperty("found").GetInt32() != 0))
                fails.Add($"{what}: found {step.CokHostileFound} vs {k.GetProperty("found")}");
            if (state.TreasureItems.Count != k.GetProperty("count").GetInt32())
                fails.Add($"{what}: treasure {state.TreasureItems.Count} vs {k.GetProperty("count")}");
        }
        Assert.True(n > 0);
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(25)));
    }

    [AwardFact]
    public void Award_matches_tpov_0047_0379()
    {
        var root = JsonDocument.Parse(File.ReadAllText(Award_!)).RootElement;
        var fails = new List<string>();
        int n = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            string what = $"case {n++}";
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
            foreach (var r in k.GetProperty("records").EnumerateArray())
                memory.Party.Members.Add(Make(r.GetString()!));
            memory.Cells4900[AfterCombat.SotsbNoExperienceCell - 0x4B00] = (ushort)k.GetProperty("noexp").GetInt32();
            var step = new AfterCombat(memory, new EncounterState(), _ => 0, []);
            step.AwardSotsb(memory.Party.Members, k.GetProperty("share").GetInt32());
            var exp = k.GetProperty("exp").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
            for (int i = 0; i < exp.Length; i++)
            {
                uint got = memory.Party.Members[i].DWord(CombatRules.Experience);
                if (got != exp[i])
                    fails.Add($"{what}: record {i} exp {got} vs {exp[i]}");
            }
        }
        Assert.True(n > 0);
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(25)));
    }
}
