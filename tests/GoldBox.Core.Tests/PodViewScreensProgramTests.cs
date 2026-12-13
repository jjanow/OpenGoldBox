using System.IO.Compression;
using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's paladin entries of View, Lay <c>tpov_00aa:3332</c> and Cure <c>tpov_00aa:3455</c> (<see cref="PodPaladin"/>),
/// against the program: the private fixture <c>pod/program-v1.10/pod_view.json.gz</c>
/// (<c>tools/scripts/pod_view_oracle.py GAMEDIR 1000</c>, its "lay" and "cure" cases). Every call out the program makes
/// is compared in order (the pick and its prompt, the heal and its amount, the hit-point line, the "cure anyway"
/// question, the effect lookup and the effects added), then the line printed and the paladin's record after. The
/// oracle's targets have no effects, so Cure's disease fix (user s179) plays as the program there; the fix itself is
/// checked by the unit tests below.
/// </summary>
public class PodViewScreensProgramTests
{
    private const int Rec = 0x1FE;

    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "pod_view.json.gz");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class ViewFactAttribute : FactAttribute
    {
        public ViewFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture pod/program-v1.10/pod_view.json.gz";
        }
    }

    private static EclCharacter Member(string hex)
    {
        var b = Convert.FromHexString(hex);
        return new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = Encoding.Latin1.GetString(b, 1, Math.Min((int)b[0], 15)) };
    }

    /// <summary>The fake host: answers from the case's script, logs in the oracle's words.</summary>
    private sealed class Calls(List<EclCharacter> party, int head, Dictionary<string, Queue<int>> script) : IPodPaladinCalls
    {
        public readonly List<string> Log = [];
        public EclCharacter? Picked;
        private int Take(string k, int dflt) => script.TryGetValue(k, out var q) && q.Count > 0 ? q.Dequeue() : dflt;
        private int Who(EclCharacter c) => party.IndexOf(c);

        public EclCharacter? Pick(bool cure)
        {
            Log.Add($"pick,{(cure ? "Cure whom? " : "Heal whom? ")},1,0,{head}");
            int k = Take("pick", -1);
            return Picked = k >= 0 ? party[k] : null;
        }
        public bool Heal(EclCharacter target, byte amount)
        {
            Log.Add($"heal,{Who(target)},{amount},0");
            return Take("heal", 0) != 0;
        }
        public void HpLine(EclCharacter target) => Log.Add($"hpline,{Who(target)},1");
        public bool CureAnyway(EclCharacter target)
        {
            Log.Add($"who,{Who(target)},is not diseased,0,0");
            Log.Add("yesno,cure anyway: ,78");
            Log.Add("whoend");
            return Take("yesno", 0) != 0;
        }
        public bool HasEffect(EclCharacter c, byte id)
        {
            if (id != PodPaladin.CuredThisWeek)
                return c.Effects.Any(e => e[0] == id); // the disease test: not in the program (no effects in the cases)
            Log.Add($"find,{Who(c)},{id}");
            return Take("find", 0) != 0;
        }
        public void RemoveEffectLocked(EclCharacter c, byte id) => Log.Add($"remove,{Who(c)},{id}");
        public void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
            Log.Add($"effect,{Who(c)},{id},{minutes},{param},{(onRemove ? 1 : 0)}");
    }

    [ViewFact]
    public void Lay_and_Cure_match_PoD_tpov_00aa_3332_and_3455()
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        var fails = new List<string>();
        int n = 0, picked = 0, asked = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string kind = k.GetProperty("kind").GetString()!;
            if (kind is not ("lay" or "cure"))
                continue;
            n++;
            var party = k.GetProperty("party").EnumerateArray().Select(p => Member(p.GetString()!)).ToList();
            var script = k.GetProperty("script").EnumerateObject().ToDictionary(p => p.Name,
                p => new Queue<int>(p.Value.EnumerateArray().Select(v => v.GetInt32())));
            var calls = new Calls(party, k.GetProperty("head").GetInt32(), script);
            var paladin = party[0];
            var result = kind == "lay" ? PodPaladin.Lay(paladin, calls) : PodPaladin.Cure(paladin, calls);
            string? line = result switch
            {
                SotsbAbilityResult.Healed => " feels better",
                SotsbAbilityResult.Unaffected => " is unaffected",
                SotsbAbilityResult.CuredHealthy => " cures the healthy",
                _ => null,
            };
            var got = new List<string>(calls.Log);
            if (line is not null)
            {
                // Lay's line names the target, Cure's healthy line the paladin
                var named = result == SotsbAbilityResult.CuredHealthy ? paladin : calls.Picked!;
                // the line comes before Lay's effect, after Cure's
                string msg = $"msg,{named.Name}{line}";
                int at = kind == "lay" ? got.FindIndex(l => l.StartsWith("effect,")) : got.Count;
                got.Insert(at < 0 ? got.Count : at, msg);
            }
            if (result != SotsbAbilityResult.NoTarget)
                picked++;
            if (calls.Log.Contains("whoend"))
                asked++;
            var want = k.GetProperty("calls").EnumerateArray().Select(c => c.GetString()!)
                .Where(c => c is not ("clear" or "page")).ToList();
            if (!want.SequenceEqual(got))
                fails.Add($"case {n} ({kind}): program [{string.Join(" | ", want)}], engine [{string.Join(" | ", got)}]");
            var after = Convert.FromHexString(k.GetProperty("party_after")[0].GetString()!);
            if (after[PodPaladin.CuresLeft] != paladin.Record[PodPaladin.CuresLeft])
                fails.Add($"case {n} ({kind}): cures left program {after[PodPaladin.CuresLeft]}, engine {paladin.Record[PodPaladin.CuresLeft]}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 200 && picked > 50 && asked > 20, $"coverage: {n} cases, {picked} picked, {asked} asked");
    }

    private sealed class TradeCalls(List<EclCharacter> party, List<byte[]> items, Dictionary<string, Queue<int>> script) : IPodTradeCalls
    {
        public readonly List<string> Log = [];
        private int Take(string k, int dflt) => script.TryGetValue(k, out var q) && q.Count > 0 ? q.Dequeue() : dflt;
        public EclCharacter? Pick(EclCharacter? start)
        {
            Log.Add($"pick,Trade with Whom?,1,1,{party.IndexOf(start!)}");
            int k = Take("pick", -1);
            return k >= 0 ? party[k] : null;
        }
        public bool Overloaded(EclCharacter target, byte[] item)
        {
            Log.Add($"over,{party.IndexOf(target)},0,{items.IndexOf(item)}");
            return Take("over", 0) != 0;
        }
        public void SayOverloaded() => Log.Add("msg,Overloaded");
        public void Give(EclCharacter target, byte[] item) => Log.Add($"give,{party.IndexOf(target)},{items.IndexOf(item)}");
        public void Remove(EclCharacter member, byte[] item) => Log.Add($"remove,{party.IndexOf(member)},{items.IndexOf(item)}");
        public void Recalculate(EclCharacter target) => Log.Add($"recount,{party.IndexOf(target)}");
    }

    /// <summary>Trade an item, PoD <c>tpov_00aa:1a95</c> (<see cref="PodViewScreens.TradeItem"/>): the oracle's "tradei"
    /// cases, every call out in order and the member DS:82E2 after.</summary>
    [ViewFact]
    public void Trade_item_matches_PoD_tpov_00aa_1a95()
    {
        using var gz = new GZipStream(File.OpenRead(File_!), CompressionMode.Decompress);
        using var doc = JsonDocument.Parse(gz);
        var fails = new List<string>();
        int n = 0, given = 0, over = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("kind").GetString() != "tradei")
                continue;
            n++;
            var party = k.GetProperty("party").EnumerateArray().Select(p => Member(p.GetString()!)).ToList();
            var items = k.GetProperty("items").EnumerateArray().Select(i => Convert.FromHexString(i.GetString()!)).ToList();
            var script = k.GetProperty("script").EnumerateObject().ToDictionary(p => p.Name,
                p => new Queue<int>(p.Value.EnumerateArray().Select(v => v.GetInt32())));
            var calls = new TradeCalls(party, items, script);
            var after = PodViewScreens.TradeItem(party[0], items[k.GetProperty("item").GetInt32()],
                party[k.GetProperty("sel").GetInt32()], calls);
            var want = k.GetProperty("calls").EnumerateArray().Select(c => c.GetString()!).Where(c => c != "clear").ToList();
            if (!want.SequenceEqual(calls.Log))
                fails.Add($"case {n}: program [{string.Join(" | ", want)}], engine [{string.Join(" | ", calls.Log)}]");
            if (k.GetProperty("sel_after").GetInt32() != party.IndexOf(after!))
                fails.Add($"case {n}: DS:82E2 after: program {k.GetProperty("sel_after").GetInt32()}, engine {party.IndexOf(after!)}");
            given += calls.Log.Count(l => l.StartsWith("give,"));
            over += calls.Log.Count(l => l == "msg,Overloaded");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(20)));
        Assert.True(n >= 100 && given > 10 && over > 10, $"coverage: {n} cases, {given} given, {over} overloaded");
    }

    private sealed class FixCalls(EclCharacter target, bool anyway) : IPodPaladinCalls
    {
        public readonly List<string> Log = [];
        public EclCharacter? Pick(bool cure) => target;
        public bool Heal(EclCharacter t, byte amount) => true;
        public void HpLine(EclCharacter t) { }
        public bool CureAnyway(EclCharacter t)
        {
            Log.Add("asked");
            return anyway;
        }
        public bool HasEffect(EclCharacter c, byte id) => c.Effects.Any(e => e[0] == id);
        public void RemoveEffectLocked(EclCharacter c, byte id)
        {
            Log.Add($"remove {id:X2}");
            c.Effects.RemoveAll(e => e[0] == id);
        }
        public void AddEffect(EclCharacter c, byte id, ushort minutes, byte param, bool onRemove) =>
            c.Effects.Add([id, 0, 0, 0, 0, 0, 0, 0, 0]);
    }

    private static EclCharacter Paladin(byte cures)
    {
        var b = new byte[Rec];
        b[0xAE] = 3;
        b[PodPaladin.CuresLeft] = cures;
        return new EclCharacter(b, Rec, CreatureLayout.Pod) { Name = "PAL" };
    }

    [Theory]
    [InlineData(0x1F)]
    [InlineData(0x22)]
    [InlineData(0x2B)]
    [InlineData(0x2C)]
    public void Cure_removes_the_four_diseases_without_asking(byte disease)
    {
        var paladin = Paladin(1);
        var target = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod) { Name = "SICK" };
        target.Effects.Add([disease, 0, 0, 0, 0, 0, 0, 0, 0]);
        target.Effects.Add([0x10, 0, 0, 0, 0, 0, 0, 0, 0]);
        var calls = new FixCalls(target, anyway: false);
        Assert.Equal(SotsbAbilityResult.Cured, PodPaladin.Cure(paladin, calls));
        Assert.DoesNotContain("asked", calls.Log);
        Assert.Equal(["remove 1F", "remove 22", "remove 2B", "remove 2C"], calls.Log);
        Assert.Equal([(byte)0x10], target.Effects.Select(e => e[0]));
        Assert.Equal(0, paladin.Record[PodPaladin.CuresLeft]);
        Assert.Contains(paladin.Effects, e => e[0] == PodPaladin.CuredThisWeek);
    }

    [Fact]
    public void Cure_on_a_healthy_member_asks_and_spends_only_on_yes()
    {
        var target = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Pod) { Name = "WELL" };
        var no = Paladin(2);
        var noCalls = new FixCalls(target, anyway: false);
        Assert.Equal(SotsbAbilityResult.Declined, PodPaladin.Cure(no, noCalls));
        Assert.Equal(["asked"], noCalls.Log);
        Assert.Equal(2, no.Record[PodPaladin.CuresLeft]);
        var yes = Paladin(2);
        Assert.Equal(SotsbAbilityResult.CuredHealthy, PodPaladin.Cure(yes, new FixCalls(target, anyway: true)));
        Assert.Equal(1, yes.Record[PodPaladin.CuresLeft]);
    }
}
