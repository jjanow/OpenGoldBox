using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights' shop, money, temple and after-combat rules (<see cref="DkkShop"/>, <see cref="CokShop"/> on its record,
/// <see cref="DkkTemple"/>, <see cref="AfterCombat"/>) against the program under unicorn: tools/scripts/dkk_town_oracle.py,
/// private fixture tests/fixtures-private/dkk/program-v1.10/town.json. The record is the program's 216 bytes.
/// </summary>
public class DkkTownProgramTests
{
    private static readonly string? FixturePath = Find();
    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(FixturePath!)).RootElement);

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", "town.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/dkk/program-v1.10/town.json";
        }
    }

    private const int Program = 0xD8;

    private static EclCharacter Make(JsonElement hex, JsonElement? items = null)
    {
        var bytes = new byte[436];
        Convert.FromHexString(hex.GetString()!).CopyTo(bytes, 0);
        var c = new EclCharacter(bytes, bytes.Length, CreatureLayout.Dkk);
        if (items is { } l)
            c.Items.AddRange(Bytes(l));
        return c;
    }

    private static IEnumerable<byte[]> Bytes(JsonElement l) => l.EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!));

    private static uint[] Pool(JsonElement e) => [0, 0, 0, 0, .. e.EnumerateArray().Select(x => x.GetUInt32())];

    private static int Int(JsonElement c, string name) => c.GetProperty(name).GetInt32();

    /// <summary>Runs every case of a list; a case answers its differences.</summary>
    private static void Each(string list, int count, Func<JsonElement, IEnumerable<string>> run)
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Root.Value.GetProperty(list).EnumerateArray())
        {
            fails.AddRange(run(c).Select(x => $"{list} {n}: {x}"));
            n++;
        }
        Assert.Equal(count, n);
        Assert.True(fails.Count == 0, $"{fails.Count}:\n" + string.Join("\n", fails.Take(20)));
    }

    /// <summary>The record's program bytes except the far pointers (effects, combat, items, next).</summary>
    private static IEnumerable<string> Record(JsonElement want, EclCharacter c)
    {
        var w = Convert.FromHexString(want.GetString()!);
        for (int i = 0; i < Program; i++)
            if (w[i] != c.Record[i] && i is not (>= 0x3A and < 0x3E or >= 0x7D and < 0x81 or >= 0xB9 and < 0xC1))
                yield return $"rec {i:X}: {c.Record[i]:X} want {w[i]:X}";
    }

    /// <summary>Items from +0x2E on: the name line and the next pointer are the lists' working space.</summary>
    private static IEnumerable<string> Items(JsonElement want, IEnumerable<byte[]> got)
    {
        string a = string.Join(' ', Bytes(want).Select(x => Convert.ToHexString(x, 0x2E, 0x11)));
        string b = string.Join(' ', got.Select(x => Convert.ToHexString(x, 0x2E, 0x11)));
        if (a != b)
            yield return $"items [{b}] want [{a}]";
    }

    private static IEnumerable<string> PoolIs(JsonElement want, uint[] got)
    {
        if (!Pool(want).SequenceEqual(got.Take(7)))
            yield return $"pool {string.Join(',', got)} want {string.Join(',', Pool(want))}";
    }

    private static IEnumerable<string> After(JsonElement c, EclCharacter m, uint[] pool) =>
        Record(c.GetProperty("after"), m).Concat(Items(c.GetProperty("items_after"), m.Items)).Concat(PoolIs(c.GetProperty("pool_after"), pool));

    [OracleFact]
    public void Buy_matches_tpov_003e_0453() => Each("buy", 120, c =>
    {
        var m = Make(c.GetProperty("record"), c.GetProperty("items"));
        var pool = Pool(c.GetProperty("pool"));
        var item = Convert.FromHexString(c.GetProperty("item").GetString()!);
        var r = CokShop.Buy(m, pool, item, Int(c, "cls"), it => !DkkShop.Refuses(m, it, true), () => { }, _ => { });
        string want = c.GetProperty("log")[0].GetString() switch
        {
            "message 1743" => "NoMoney",
            "message 2ACC" => "CannotCarry",
            _ => "Bought",
        };
        return After(c, m, pool).Concat(want == r.ToString() ? [] : [$"{r} want {want}"]);
    });

    [OracleFact]
    public void Sell_matches_tpov_0092_2077() => Each("sell", 120, c =>
    {
        var m = Make(c.GetProperty("record"), c.GetProperty("items"));
        var pool = Pool(c.GetProperty("pool"));
        if (c.GetProperty("answer").GetString() == "Y")
            CokShop.Sell(m, pool, m.Items[Int(c, "at")], PodShop.Allowance(m));
        return After(c, m, pool);
    });

    [OracleFact]
    public void Identify_matches_tpov_0092_21d3() => Each("identify", 120, c =>
    {
        var m = Make(c.GetProperty("record"), c.GetProperty("items"));
        var pool = Pool(c.GetProperty("pool"));
        bool known = c.GetProperty("answer").GetString() == "Y"
            && DkkShop.Identify(m, pool, m.Items[Int(c, "at")]) == ShopRules.IdentifyResult.Identified;
        return After(c, m, pool).Concat(known == (Int(c, "flag") == 1) ? [] : [$"identified {known}"]);
    });

    [OracleFact]
    public void Pool_matches_tpov_009d_03b9() => Each("pool", 120, c => Coins(c, (party, pool) => ShopRules.PoolMoney(party, pool)));

    [OracleFact]
    public void Share_matches_tpov_009d_04dc() =>
        Each("share", 120, c => Coins(c, (party, pool) => ShopRules.Share(party, pool, PodShop.Allowance, cotab: true)));

    private static IEnumerable<string> Coins(JsonElement c, Func<List<EclCharacter>, uint[], bool> run)
    {
        var party = c.GetProperty("records").EnumerateArray().Select(x => Make(x)).ToList();
        var pool = Pool(c.GetProperty("pool"));
        bool pooled = run(party, pool);
        var after = c.GetProperty("after").EnumerateArray().ToList();
        return party.SelectMany((m, i) => Record(after[i], m).Select(x => $"member {i} {x}")).Concat(PoolIs(c.GetProperty("pool_after"), pool))
            .Concat(pooled == (Int(c, "pooled") == 1) ? [] : [$"pooled {pooled}"]);
    }

    /// <summary>One stone, with the program's Random from the case's seed; its lost item on an empty list is kept here
    /// (<c>asProgram</c>), the game fixes it.</summary>
    [OracleFact]
    public void Appraise_matches_tpov_009d_0dc2() => Each("appraise", 150, c =>
    {
        var m = Make(c.GetProperty("record"), c.GetProperty("items"));
        var pool = Pool(c.GetProperty("pool"));
        var random = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
        CokShop.Appraise(m, pool, Int(c, "jewelry") == 1, () => Int(c, "roll"), k => (ushort)random.Next(k),
            (_, _) => Int(c, "keep") == 1, PodShop.Allowance(m), out _, asProgram: true);
        return After(c, m, pool);
    });

    internal static CokTraining Training()
    {
        var ds = new byte[0x10000];
        foreach (var p in Root.Value.GetProperty("ds").EnumerateObject())
            Convert.FromHexString(p.Value.GetString()!).CopyTo(ds, Convert.ToInt32(p.Name, 16));
        return new CokTraining(ds, new CokRecalc(ds, KrynnTables.Dkk));
    }

    private static readonly Dictionary<string, DkkTemple.Cure> Entries = new()
    {
        ["blindness"] = DkkTemple.Cure.Blindness, ["disease"] = DkkTemple.Cure.Disease, ["light"] = DkkTemple.Cure.CureLight,
        ["serious"] = DkkTemple.Cure.CureSerious, ["critical"] = DkkTemple.Cure.CureCritical, ["heal"] = DkkTemple.Cure.Heal,
        ["poison"] = DkkTemple.Cure.Poison, ["raise"] = DkkTemple.Cure.RaiseDead, ["curse"] = DkkTemple.Cure.RemoveCurse,
        ["stone"] = DkkTemple.Cure.StoneToFlesh, ["restoration"] = DkkTemple.Cure.Restoration,
    };

    [OracleFact]
    public void Temple_matches_tpov_0038_and_its_spells()
    {
        var training = Training();
        Each("cures", 720, c =>
        {
            var m = Make(c.GetProperty("record"), c.GetProperty("items"));
            foreach (var x in c.GetProperty("effects").EnumerateArray())
                m.Effects.Add([(byte)x.GetInt32(), 0, 0, 0, 0, 0, 0, 0, 0]);
            var calls = new Calls(c.GetProperty("answer").GetString()!, (byte)Int(c, "dice"), training);
            string entry = c.GetProperty("entry").GetString()!;
            if (entry == "resurrection")
                DkkTempleSpells.Resurrection(m, calls);
            else
                new DkkTemple(calls).Run(Entries[entry], m);
            // "is raised" / "is alive" are the spells' own lines, the Client's to say; a question is logged with its answer
            var want = c.GetProperty("log").EnumerateArray().Select(x => x.GetString()!).Where(x => x != "member").ToList();
            var log = want.SequenceEqual(calls.Log) ? [] : new[] { $"log {string.Join(", ", calls.Log)} want {string.Join(", ", want)}" };
            return log.Concat(Record(c.GetProperty("after"), m)).Select(x => $"({entry}) {x}");
        });
    }

    private sealed class Calls(string answer, byte dice, CokTraining training) : IDkkTempleCalls
    {
        public readonly List<string> Log = [];
        public bool Ask(EclCharacter c, DkkTemple.Text line)
        {
            Log.Add($"yesno {answer}");
            return answer == "Y";
        }
        public void Say(EclCharacter c, DkkTemple.Text line) { }
        public void RemoveEffect(EclCharacter c, byte id, bool locked) => Log.Add($"remove {id} {(locked ? 1 : 0)}");
        public void Recalculate(EclCharacter c, int which) => Log.Add($"recalc {which}");
        public void RestoreHitPoints(EclCharacter c, int amount) => Log.Add($"heal {amount}");
        public void RemoveCurse(EclCharacter c) => Log.Add("curse");
        public byte Dice(int sides, int count)
        {
            Log.Add($"dice {count} {sides}");
            return dice;
        }
        public CokTraining? Training => training;
        public void RecalculateClass(EclCharacter c) => Log.Add("class");
    }

    private static EclMemory Memory(IEnumerable<EclCharacter> party)
    {
        var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange(party);
        return memory;
    }

    [OracleFact]
    public void Share_of_experience_matches_tpov_003b_0000() => Each("sharexp", 200, c =>
    {
        var items = c.GetProperty("items").EnumerateArray().ToList();
        var party = c.GetProperty("records").EnumerateArray().Select((r, i) => Make(r, items[i])).ToList();
        var memory = Memory(party);
        var state = new EncounterState { Duel = Int(c, "duel") != 0 };
        foreach (var (x, i) in c.GetProperty("notparty").EnumerateArray().Select((x, i) => (x.GetInt32(), i)))
            if (x == 1)
                state.NotParty.Add(party[i]);
        EncounterHost.WriteCell(memory, 0x7EE3 - 0x1100, (ushort)Int(c, "noitems"));
        EncounterHost.WriteCell(memory, 0x7F3E - 0x1100, (ushort)Int(c, "size"));
        Pool(c.GetProperty("pool")).CopyTo(state.Money, 0);
        state.TreasureItems.AddRange(Bytes(c.GetProperty("treasure")));
        state.LastThrownItem = Int(c, "thrown") is >= 0 and var t ? state.TreasureItems[t] : null;
        var step = new AfterCombat(memory, state, _ => 0, []);
        int share = step.ShareCok((byte)Int(c, "notinplay"));
        return PoolIs(c.GetProperty("pool_after"), state.Money).Concat(Items(c.GetProperty("treasure_after"), state.TreasureItems))
            .Concat(share == Int(c, "share") ? [] : [$"share {share} want {Int(c, "share")}"])
            .Concat(step.CokHostileFound == (Int(c, "found") != 0) ? [] : ["hostile found"]);
    });

    /// <summary>The experience and the can-train byte (<c>tpov_00cf:38c7</c>) of every member.</summary>
    [OracleFact]
    public void Award_matches_tpov_003b_02fa()
    {
        var training = Training();
        Each("award", 200, c =>
        {
            var party = c.GetProperty("records").EnumerateArray().Select(x => Make(x)).ToList();
            var memory = Memory(party);
            memory.WriteByteAt(AfterCombat.SotsbNoExperienceCell, (byte)Int(c, "noexp"));
            var step = new AfterCombat(memory, new EncounterState(), _ => 0, []) { CanTrain = m => DkkTempleSpells.SetCanTrain(m, training) };
            step.AwardSotsb(party, Int(c, "share"));
            var after = c.GetProperty("after").EnumerateArray().ToList();
            return party.SelectMany((m, i) => Record(after[i], m).Select(x => $"member {i} {x}"));
        });
    }

    private static readonly Dictionary<AfterCombatSummary, int> Lines = new()
    {
        [AfterCombatSummary.PartyFled] = 0x17FA, [AfterCombatSummary.Lost] = 0x180F, [AfterCombatSummary.WonDuel] = 0x182E,
        [AfterCombatSummary.PartyWon] = 0x184D, [AfterCombatSummary.FoundTreasure] = 0x18B4,
    };

    private const int NoTreasure = 0x18D3, ExperienceLine = 0x193A;

    [OracleFact]
    public void Summary_matches_tpov_003b_09b7() => Each("summary", 200, c =>
    {
        var memory = Memory([]);
        int share = Int(c, "share");
        var state = new EncounterState { Duel = Int(c, "duel") != 0, CotabLastShare = share };
        Pool(c.GetProperty("pool")).CopyTo(state.Money, 0);
        for (int i = 0; i < Int(c, "treasure"); i++)
            state.TreasureItems.Add(new byte[0x3F]);
        EncounterHost.WriteCell(memory, AfterCombat.MirrorDuel, (ushort)Int(c, "mirror"));
        EncounterHost.WriteCell(memory, AfterCombat.CombatResult, 7);
        memory.WriteByteAt(AfterCombat.SotsbNoExperienceCell, (byte)Int(c, "noexp"));
        var step = new AfterCombat(memory, state, _ => 0, [])
        {
            Flags = new AfterCombat.CotabFlags(HostileFound: Int(c, "found") != 0, Fled: Int(c, "fled") != 0, Won: Int(c, "won") != 0),
        };
        var o = step.DkkSummary(new AfterCombatOutcome(false, false, false, false, share, 0));
        var got = new List<string> { $"3 {Lines[o.Summary!.Value]:X}" };
        if (o.ExperienceShown)
            got.AddRange([$"5 = {o.ExperienceShare}", $"7 {ExperienceLine:X}"]);
        if (o.TreasureLine)
            got.Add($"10 {(state.TreasureItems.Count > 0 || state.Money.Any(v => v != 0) ? Lines[AfterCombatSummary.FoundTreasure] : NoTreasure):X}");
        var want = c.GetProperty("lines").EnumerateArray().Select(l =>
            l[1].GetInt32() < 0 ? $"{l[0].GetInt32()} = {l[2].GetInt64()}" : $"{l[0].GetInt32()} {l[1].GetInt32():X}").ToList();
        int result = EncounterHost.ReadCell(memory, AfterCombat.CombatResult);
        return PoolIs(c.GetProperty("pool_after"), state.Money)
            .Concat(got.SequenceEqual(want) ? [] : [$"[{string.Join(", ", got)}] want [{string.Join(", ", want)}]"])
            .Concat(result == Int(c, "result") ? [] : [$"$7EC7 {result:X}"]);
    });

    /// <summary>Buy's rows: 30 cells as the program's, but a long name never covers the price (at most the window's 38 cells).</summary>
    [Fact]
    public void A_long_name_leaves_the_price_whole()
    {
        Assert.Equal(CotabVenues.ListRow("Long Sword", 120), DkkShop.ListRow("Long Sword", 120));
        Assert.Equal(new string('X', 28) + " 12500", DkkShop.ListRow(new string('X', 28), 12500));
        string longest = DkkShop.ListRow(new string('X', 45), 12500);
        Assert.Equal(38, longest.Length);
        Assert.EndsWith("X 12500", longest);
    }
}
