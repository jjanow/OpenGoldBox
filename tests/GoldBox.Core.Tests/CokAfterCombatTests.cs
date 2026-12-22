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
    private static readonly string? Summary_ = CokOracleTests.Find("after_summary.json");

    public sealed class SummaryFactAttribute : FactAttribute
    {
        public SummaryFactAttribute()
        {
            if (Summary_ is null)
                Skip = "needs the private fixture cok/program-v1.2/after_summary.json";
        }
    }

    /// <summary>The summary <c>tpov_0047:0b23</c>'s line constants by their offset in the unit (CS:0A00 ...).</summary>
    private static readonly Dictionary<int, AfterCombatSummary> SummaryLines = new()
    {
        [0xA00] = AfterCombatSummary.PartyFled, [0xA14] = AfterCombatSummary.Lost, [0xA2D] = AfterCombatSummary.WonDuel,
        [0xA44] = AfterCombatSummary.PartyWon, [0xAA0] = AfterCombatSummary.FoundTreasure,
    };

    private const int BankLine1 = 0xA57, BankLine2 = 0xA7D, ExperienceLine = 0xAED;

    /// <summary>
    /// <see cref="AfterCombat.CokSummary"/> against <c>tpov_0047:0b23</c> run under emulation (800 cases of random
    /// DS:43C4, 43C5, 883E, 8844, $7EE6, $4CF5 and share): the same lines on the same rows, the share shown, $7EC7 = 0x80
    /// after the lost line, and the treasure list and pool emptied after the fled line.
    /// </summary>
    [SummaryFact]
    public void Summary_matches_tpov_0047_0b23()
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Summary_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
            var state = new EncounterState { Duel = k.GetProperty("duel").GetInt32() != 0 };
            int share = k.GetProperty("share").GetInt32();
            state.CotabLastShare = share;
            state.TreasureItems.Add(new byte[0x3F]);
            var pool = k.GetProperty("poolafter").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
            state.Money[0] = 5;
            EncounterHost.WriteCell(memory, AfterCombat.MirrorDuel, (ushort)k.GetProperty("mirror").GetInt32());
            EncounterHost.WriteCell(memory, AfterCombat.CombatResult, 7);
            memory.Cells4900[AfterCombat.SotsbNoExperienceCell - 0x4B00] = (ushort)k.GetProperty("noexp").GetInt32();
            var step = new AfterCombat(memory, state, _ => 0, [])
            {
                Flags = new AfterCombat.CotabFlags(HostileFound: k.GetProperty("found").GetInt32() != 0,
                    Fled: k.GetProperty("fled").GetInt32() != 0, Won: k.GetProperty("won").GetInt32() != 0),
            };
            var outcome = step.CokSummary(new AfterCombatOutcome(false, false, false, false, share, 0));
            var got = new List<string>();
            if (outcome.Summary == AfterCombatSummary.BankFee)
                got.AddRange([$"5 {BankLine1:X}", $"7 {BankLine2:X}"]);
            else
                got.Add($"3 {SummaryLines.First(p => p.Value == outcome.Summary).Key:X}");
            if (outcome.ExperienceShown)
                got.AddRange([$"5 = {outcome.ExperienceShare}", $"7 {ExperienceLine:X}"]);
            var want = k.GetProperty("lines").EnumerateArray().Select(l =>
            {
                var a = l.EnumerateArray().ToArray();
                return a[1].GetInt32() < 0 ? $"{a[0].GetInt32()} = {a[2].GetInt64()}" : $"{a[0].GetInt32()} {a[1].GetInt32():X}";
            }).ToList();
            if (!got.SequenceEqual(want))
                fails.Add($"case {n}: [{string.Join(", ", got)}] want [{string.Join(", ", want)}]");
            int result = EncounterHost.ReadCell(memory, AfterCombat.CombatResult);
            if (result != k.GetProperty("result").GetInt32())
                fails.Add($"case {n}: $7EC7 {result:X} want {k.GetProperty("result").GetInt32():X}");
            // the program frees the list's nodes (FreeMem, trapped) and leaves DS:6B28 as it was; the pool is zeroed
            bool cleared = pool.All(v => v == 0);
            if (outcome.Summary == AfterCombatSummary.PartyFled && (state.TreasureItems.Count > 0 || state.Money[0] != 0 || !cleared))
                fails.Add($"case {n}: fled, the treasure list and pool are emptied (program {cleared})");
            n++;
        }
        Assert.True(n >= 800);
        Assert.True(fails.Count == 0, $"{fails.Count} of {n}:\n" + string.Join("\n", fails.Take(25)));
    }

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

    /// <summary>Original bug, fixed ("Fear after the fight"): a member who won the fight frightened (0x6F) or berserk
    /// (0x4D) is a player's again before the results: no defeat, no NPC's share of the coins. CoK and SotSB; the
    /// original's behaviour behind <see cref="AfterCombat.EndMindEffects"/>.</summary>
    [Theory]
    [InlineData(true, 0x6F, true)]
    [InlineData(true, 0x4D, true)]
    [InlineData(false, 0x6F, true)]
    [InlineData(false, 0x4D, true)]
    [InlineData(true, 0x6F, false)]
    [InlineData(false, 0x6F, false)]
    public void Fear_and_berserk_end_before_the_results(bool cok, int effect, bool fix)
    {
        var c = cok ? new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cok)
            : new EclCharacter(new byte[0x1BF], 0x1BF, CreatureLayout.Sotsb);
        c[CombatRules.InPlay] = 1;
        c[CreatureField.Npc] = 0xB3;
        c[CreatureField.AutoCombat] = 1;
        c.Effects.Add([(byte)effect, 10, 0, 0, 1, 0, 0, 0, 0]);
        var memory = new EclMemory(profile: cok ? EclProfiles.Cok12 : EclProfiles.Sotsb13) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.Add(c);
        EncounterHost.WriteCell(memory, 0x7F3E - 0x1100, 1);
        var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = cok, Sotsb = !cok, List = () => memory.Party.Members };
        var outcome = new AfterCombat(memory, new EncounterState(), _ => 0, [])
        {
            RemoveEffect = (m, id) => fx.RemoveEffect(m, id),
            EndMindEffects = fix,
        }.Run();
        Assert.Equal(!fix, outcome.PartyDefeated);
        Assert.Equal(fix ? 0 : 0xB3, c[CreatureField.Npc]);
        if (!fix)
            return;
        Assert.Empty(c.Effects);
        Assert.Equal(0, c[CreatureField.AutoCombat]);
        c[CreatureField.TreasureShare] = 7;
        uint[] pool = [100, 0, 0, 0, 0, 0, 0];
        Assert.Empty(FightRules.NpcTreasureShare(memory.Party.Members, pool));
        Assert.Equal(100u, pool[0]);
    }
}
