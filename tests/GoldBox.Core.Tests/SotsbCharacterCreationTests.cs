using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's Create <c>tpov_00ef:07c6</c> against the program itself: the private fixture
/// <c>sotsb/program-v1.30/create.json</c> (<c>tools/scripts/sotsb_create_oracle.py</c>, docs/re/sotsb-start-menu.md
/// "Create") holds every race × gender × class × alignment and 300 random picks, each from a RandSeed, with rerolls
/// and the save answer. <see cref="SotsbCharacterCreation"/> must ask the same questions and leave the same record,
/// effect list and RandSeed.
/// </summary>
public class SotsbCharacterCreationTests
{
    internal static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "create.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/create.json";
        }
    }

    [OracleFact]
    public void Create_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        Assert.Equal(0, doc.RootElement.GetProperty("ds_base").GetInt32());
        MatchOracle(Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!));
    }

    /// <summary>Every case of the fixture on <paramref name="ds"/> (the program's segment, or a module's rebuilt one).</summary>
    internal static void MatchOracle(byte[] ds)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        var recalc = new SotsbRecalc(ds) { FaithfulHumanThiefRow = true, FaithfulAttackRate = true, ThiefDexAsProgram = true }; // the program's row 6 (oracle)
        var fails = new List<string>();
        int n = 0, kept = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var picks = k.GetProperty("picks").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            int rerolls = k.GetProperty("rerolls").GetInt32();
            bool keep = k.GetProperty("keep").GetBoolean();
            var cc = new SotsbCharacterCreation(ds, m => rng.Next((ushort)m), recalc);
            cc.PickRace(SotsbCharacterCreation.RaceCodes[picks[0] - 1]);
            cc.PickGender(picks[1] - 1);
            cc.PickClass(cc.ClassChoices()[picks[2] - 1]);
            cc.PickAlignment(cc.AlignmentChoices()[picks[3] - 1]);
            var questions = new List<string>();
            for (int roll = 0; roll <= rerolls; roll++)
            {
                cc.Roll();
                questions.Add("Reroll stats? ");
            }
            cc.Name("ORACLE");
            cc.Keep();
            questions.Add("Save ORACLE? ");
            string what = $"case {n} ({string.Join(",", picks)})";
            var wantQ = k.GetProperty("questions").EnumerateArray().Select(q => q.GetString()!).ToList();
            if (!wantQ.SequenceEqual(questions))
                fails.Add($"{what}: questions {string.Join("|", wantQ)}");
            if (k.GetProperty("seedAfter").GetUInt32() != rng.Seed)
                fails.Add($"{what}: RandSeed");
            if (!keep)
            {
                if (k.TryGetProperty("record", out _))
                    fails.Add($"{what}: written without Y");
                continue;
            }
            kept++;
            var rec = Convert.FromHexString(k.GetProperty("record").GetString()!);
            // the effect list's far pointer 0xFB is the program's heap address
            var at = Enumerable.Range(0, rec.Length).Where(i => i is < 0xFB or > 0xFE && rec[i] != cc.Record[i]).ToList();
            if (at.Count > 0)
                fails.Add($"{what}: record at {string.Join(",", at.Select(i => $"{i:X}:{rec[i]:X2}/{cc.Record[i]:X2}"))}");
            var effects = k.GetProperty("effects").EnumerateArray().Select(e => e.GetString()!).ToList();
            var got = cc.Character.Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()).ToList();
            if (!effects.SequenceEqual(got))
                fails.Add($"{what}: effects {string.Join(",", effects)} / {string.Join(",", got)}");
        }
        Assert.True(n >= 800 && kept > 700, $"{n} cases, {kept} kept");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(8)));
    }
}
