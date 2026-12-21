using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's fight loop order and two AI routines against the program (tools/scripts/cok_c2_fight_oracle.py, fixture
/// cok/program-v1.2/c2_fight.json, s222 lane C2): the turn order <c>tpov_0058:02a0</c>
/// (<see cref="FightRules.TurnOrderSotsb"/>, called by <c>Fight.RoundCok</c>), the weapon worth <c>tpov_005b:14ca</c>
/// (<see cref="MonsterAi.WeaponPriority(BaseItemTable, EclCharacter, byte[], EclCharacter?, byte, bool)"/>) and the
/// spell area test <c>tpov_005b:02b7</c> (<see cref="MonsterAi.AreaBlockedCotab"/>, the saving throw run on both sides).
/// </summary>
public class CokFightProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "c2_fight.json");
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
                Skip = "needs the private fixture cok/program-v1.2/c2_fight.json and GOLDBOX_COK_DIR";
        }
    }

    private const int Rec = 0x199;
    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    private static void Done(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void Turn_order_matches_tpov_0058_02a0()
    {
        var fails = new List<string>();
        int n = 0, dropped = 0, ties = 0;
        foreach (var k in Root.Value.GetProperty("order").EnumerateArray())
        {
            n++;
            var inits = k.GetProperty("initiatives").EnumerateArray().Select(v => (sbyte)v.GetInt32()).ToList();
            var list = inits.Select(_ => new EclCharacter(new byte[Rec], Rec, CreatureLayout.Cok)).ToList();
            var init = new Dictionary<EclCharacter, sbyte>(ReferenceEqualityComparer.Instance);
            for (int i = 0; i < list.Count; i++)
                init[list[i]] = inits[i];
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var order = FightRules.TurnOrderSotsb(list, c => init[c], rng.Next);
            var slots = k.GetProperty("slots").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var want = slots.TakeWhile(v => v >= 0).ToList(); // the turns run up to the first empty slot
            var got = order.Select(c => list.FindIndex(x => ReferenceEquals(x, c))).ToList();
            if (!want.SequenceEqual(got))
                fails.Add($"case {n}: order {string.Join(",", got)} != {string.Join(",", want)}");
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n}: seed");
            if (slots.Count(v => v >= 0) < inits.Count)
                dropped++;
            if (k.GetProperty("seed").GetUInt32() != k.GetProperty("seedAfter").GetUInt32())
                ties++;
        }
        Assert.True(dropped > 30 && ties > 300, $"{n} cases, {dropped} with creatures dropped, {ties} with draws");
        Done(fails, n, 600);
    }

    [OracleFact]
    public void Weapon_worth_matches_tpov_005b_14ca()
    {
        var items = new BaseItemTable(Convert.FromHexString(Root.Value.GetProperty("items").GetString()!));
        var fails = new List<string>();
        int n = 0, eight = 0;
        foreach (var k in Root.Value.GetProperty("worth").EnumerateArray())
        {
            n++;
            var recs = k.GetProperty("records").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), Rec, CreatureLayout.Cok)).ToList();
            var item = Convert.FromHexString(k.GetProperty("item").GetString()!);
            var target = k.GetProperty("target").GetBoolean() ? recs[1] : null;
            int got = MonsterAi.WeaponPriority(items, recs[0], item, target, recs[0][CreatureField.HandsUsed], cok: true);
            int want = k.GetProperty("worth").GetInt32();
            if (got != want)
                fails.Add($"case {n}: {got} vs {want} (type {item[0x2E]:X2})");
            if (item[0x2E] == MonsterAi.CokUndeadWeaponType && target is not null && (sbyte)target[CreatureField.UndeadTurnIndex] > 0 && want != 0)
                eight++;
        }
        Assert.True(eight > 5, $"{eight} cases of the undead branch");
        Done(fails, n, 600);
    }

    [OracleFact]
    public void Area_test_matches_tpov_005b_02b7()
    {
        var kit = Kit.Value;
        var fails = new List<string>();
        int n = 0, blocked = 0;
        foreach (var k in Root.Value.GetProperty("area").EnumerateArray())
        {
            n++;
            var all = k.GetProperty("records").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), Rec, CreatureLayout.Cok)).ToList();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty() };
            memory.Party.Members.AddRange(all);
            var eh = new EffectHandlers(rng.Next) { Cotab = true, Cok = true };
            var fight = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(),
                new CombatMap(kit.Tables) { Cok = true }, eh)
            {
                Program = kit.Program,
                Cok = true,
            };
            fight.Spells = new FightSpells(kit.Spells, eh, rng.Next) { Cotab = true, Cok = true };
            eh.Attach(fight);
            fight.State.Current = all[k.GetProperty("current").GetInt32()];
            var list = k.GetProperty("list").EnumerateArray().Select(v => all[v.GetInt32() - 1]).ToList();
            bool got = MonsterAi.AreaBlockedCotab(fight, k.GetProperty("spell").GetInt32(), list);
            int want = k.GetProperty("result").GetInt32();
            blocked += want;
            if ((got ? 1 : 0) != want || rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n}: {got} vs {want}, seed {rng.Seed} vs {k.GetProperty("seedAfter").GetUInt32()}");
        }
        Assert.True(blocked > 100, $"{blocked} blocked");
        Done(fails, n, 600);
    }
}
