using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's camp scribing on scrolls and bundles against the program: the private fixture
/// <c>sotsb/program-v1.30/scribe.json</c> (<c>tools/scripts/sotsb_scribe_oracle.py</c>): the preparation time
/// <c>tpov_00e1:0023</c>, Scribe's mark <c>:10a7</c> and the finish <c>tpov_010c:095e</c> (<see cref="CampSpells"/>).
/// </summary>
public sealed partial class SotsbSpellProgramTests
{
    private static readonly string? ScribeFile = Find("scribe.json");

    public sealed class ScribeFactAttribute : FactAttribute
    {
        public ScribeFactAttribute()
        {
            if (ScribeFile is null)
                Skip = "needs the private fixture sotsb/program-v1.30/scribe.json";
            else if (!SotsbData.Present)
                Skip = SotsbData.SkipReason;
        }
    }

    private static readonly Lazy<JsonDocument> ScribeDoc = new(() => JsonDocument.Parse(File.ReadAllText(ScribeFile!)));

    private static IEnumerable<JsonElement> ScribeCases(string kind) =>
        ScribeDoc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == kind);

    private static (EclCharacter C, CampSpells S) Scriber(JsonElement k)
    {
        var c = Load(k.GetProperty("creatures")[0]);
        c.Items.AddRange(ScrollItems(k.GetProperty("items")));
        return (c, new CampSpells(Kit.Value.Spells, SotsbScrolls.Readable));
    }

    private static string WantItems(JsonElement res) => ItemsText(ScrollItems(res.GetProperty("items")));

    /// <summary><c>tpov_00e1:0023</c>: the minutes and the preparation hours +0x69.</summary>
    [ScribeFact]
    public void Preparation_time_matches_tpov_00e1_0023()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in ScribeCases("prep"))
        {
            var (c, s) = Scriber(k);
            int got = s.PrepMinutes(c);
            var res = k.GetProperty("result");
            var rec = Convert.FromHexString(res.GetProperty("record").GetString()!);
            if (got != res.GetProperty("minutes").GetInt32() || c[0x69] != rec[0x69])
                fails.Add($"case {n}: {got} / {res.GetProperty("minutes").GetInt32()} min, hours {c[0x69]} / {rec[0x69]}");
            n++;
        }
        Done(fails, n, 200);
    }

    /// <summary><c>tpov_010c:095e</c>(var done, c): the level, done, the book, the items, the spends' messages.</summary>
    [ScribeFact]
    public void Scribing_finish_matches_tpov_010c_095e()
    {
        var fails = new List<string>();
        int n = 0, scribed = 0;
        foreach (var k in ScribeCases("finish"))
        {
            var (c, s) = Scriber(k);
            bool done = k.GetProperty("done").GetInt32() != 0;
            var log = new List<string>();
            int lvl = s.FinishScribe(c, ref done, (_, sp) => { log.Add("restShown"); log.Add($"scribed {sp}"); }, asProgram: true);
            var res = k.GetProperty("result");
            var want = res.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray().Select(x =>
                x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()))).ToList();
            string what = $"case {n}";
            if (lvl != res.GetProperty("level").GetInt32() || (done ? 1 : 0) != res.GetProperty("done").GetInt32())
                fails.Add($"{what}: level {lvl} / {res.GetProperty("level").GetInt32()}, done {done}");
            if (!want.SequenceEqual(log))
                fails.Add($"{what}: log {string.Join("; ", log)} / {string.Join("; ", want)}");
            var rec = Convert.FromHexString(res.GetProperty("record").GetString()!);
            var book = Enumerable.Range(0x71, 0x75).Where(i => rec[i] != c.Record[i]).ToList();
            if (book.Count > 0)
                fails.Add($"{what}: book at {string.Join(",", book.Select(i => $"{i:X}"))}");
            if (ItemsText(c.Items) != WantItems(res))
                fails.Add($"{what}: items\n  got  {ItemsText(c.Items)}\n  want {WantItems(res)}");
            scribed += log.Count / 2;
            n++;
        }
        Assert.True(scribed > 100, $"{scribed} scribed");
        Done(fails, n, 300);
    }

    /// <summary>Scribe <c>tpov_00e1:10a7</c> on the picked spell: its message (or none: marked) and the items.</summary>
    [ScribeFact]
    public void Scribe_mark_matches_tpov_00e1_10a7()
    {
        var said = new Dictionary<CampSpells.ScribeResult, string?>
        {
            [CampSpells.ScribeResult.AlreadyKnown] = "You already know that spell",
            [CampSpells.ScribeResult.AlreadyScribing] = "You are already scribing that spell",
            [CampSpells.ScribeResult.NoSlot] = "You can not scribe that spell.",
            [CampSpells.ScribeResult.Marked] = null,
        };
        var fails = new List<string>();
        int n = 0;
        foreach (var k in ScribeCases("mark"))
        {
            var (c, s) = Scriber(k);
            var r = s.MarkScribe(c, k.GetProperty("spell").GetInt32());
            var res = k.GetProperty("result");
            // the log: list (0, 6), list (3, 3) spell, [message], list (3, 3) 0, "has no copyable scrolls"
            var msgs = res.GetProperty("log").EnumerateArray().Where(l => l[0].GetString() == "message").Select(l => l[1].GetString()).ToList();
            string? want = msgs.Count > 1 ? msgs[0] : null;
            string what = $"case {n} spell {k.GetProperty("spell").GetInt32()}";
            if (said[r] != want)
                fails.Add($"{what}: {r} / {want}");
            if (ItemsText(c.Items) != WantItems(res))
                fails.Add($"{what}: items\n  got  {ItemsText(c.Items)}\n  want {WantItems(res)}");
            n++;
        }
        Done(fails, n, 300);
    }

    /// <summary><c>tpov_00e1:060c</c>(c): the scroll bytes' bit 7 cleared, a bundle through its pieces.</summary>
    [ScribeFact]
    public void Scribe_reset_matches_tpov_00e1_060c()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in ScribeCases("reset"))
        {
            var (c, s) = Scriber(k);
            s.ResetScribe(c);
            var res = k.GetProperty("result");
            if (ItemsText(c.Items) != WantItems(res))
                fails.Add($"case {n}: items got {ItemsText(c.Items)} want {WantItems(res)}");
            n++;
        }
        Done(fails, n, 100);
    }
}
