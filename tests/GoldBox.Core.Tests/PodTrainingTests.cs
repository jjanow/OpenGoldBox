using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's training routine <c>tpov_0075:4638</c> against the program itself: the private fixture
/// <c>pod/program-v1.10/train.json</c> (<c>tools/scripts/pod_train_oracle.py</c>, docs/re/pod-start-menu.md section 5)
/// holds made-up records, creation flags, RandSeeds, gate and question answers and learn picks. <see cref="PodTraining"/>
/// must make the same calls and leave the same record, DS:AE84 and RandSeed (the class recalculation
/// <c>tpov_0102 @02f5</c> is trapped on both sides).
/// </summary>
public class PodTrainingTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "train.json");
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
                Skip = "needs the private fixture pod/program-v1.10/train.json";
        }
    }

    private static readonly Dictionary<PodTraining.Refusal, string> Refusals = new()
    {
        [PodTraining.Refusal.NotConscious] = "we only train conscious people",
        [PodTraining.Refusal.NotEnoughXp] = "Not Enough Experience",
    };

    private sealed class Calls(byte[] ds, List<string> log, int gate, char answer, List<(int, bool)> learn,
        HashSet<int> effects) : IPodTrainingCalls
    {
        private int _learnt;

        private string ClassName(int k)
        {
            int at = PodTraining.ClassNames + 27 * k;
            return System.Text.Encoding.Latin1.GetString(ds, at + 1, ds[at]);
        }

        public bool Gate()
        {
            log.Add("gate");
            return gate != 0;
        }

        public void Refused(PodTraining.Refusal why) => log.Add($"say 14 0 {Refusals[why]}");

        public bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines)
        {
            log.Add("window 1 1 38 22");
            log.Add("name 4 4 0");
            log.Add($"line {(c.Record[0] + 4) & 0xFF} 4 10 0  will become:");
            int row = 4;
            foreach (var (cls, level) in lines)
            {
                row++;
                log.Add($"line 6 {row} 10 0 {(row == 5 ? "    a level " : "and a level ")}{level} {ClassName(cls)}");
            }
            log.Add("question Do you wish to train?  0");
            return answer == 'Y';
        }

        public void Congratulated() => log.Add("message Congratulations...");

        public (int Spell, bool More) Learn(EclCharacter c)
        {
            log.Add("learn 4 4");
            var (s, m) = _learnt < learn.Count ? learn[_learnt] : (0, false);
            _learnt++;
            return (s & 0xFF, m);
        }

        public bool HasEffect(EclCharacter c, byte id)
        {
            log.Add($"has {id}");
            return effects.Contains(id);
        }

        public void AddEffect(EclCharacter c, byte id) => log.Add($"add {id}");
    }

    /// <summary>PoD tpov_0075:4638 (with tpov_0102:12d1, tpov_00aa @36ba / :363b, tpov_0102:0c12, tpov_00ec:38fa)
    /// equal to the program on every case.</summary>
    [OracleFact]
    public void Train_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        Assert.Equal(0, root.GetProperty("ds_base").GetInt32());
        var ds = Convert.FromHexString(root.GetProperty("ds").GetString()!);
        var training = new PodTraining(ds) { CutBeforeQuestion = true, FaithfulConDivision = true, ByteHp = true }; // the program's order
        var fails = new List<string>();
        int n = 0, trained = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var o = k.GetProperty("out");
            Assert.False(o.TryGetProperty("error", out _), $"case {n} stopped");
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), 0x1FE);
            bool creating = k.GetProperty("creating").GetInt32() != 0;
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var log = new List<string>();
            var learn = k.GetProperty("learn").EnumerateArray()
                .Select(p => (p[0].GetInt32(), p[1].GetInt32() != 0)).ToList();
            var effects = k.GetProperty("effects").EnumerateArray().Select(v => v.GetInt32()).ToHashSet();
            var calls = new Calls(ds, log, k.GetProperty("gate").GetInt32(), k.GetProperty("answer").GetString()![0],
                learn, effects);
            var (check, ran) = training.Train(c, creating, m => rng.Next((ushort)m), _ => log.Add("recalc"), calls);
            if (ran)
                trained++;
            string what = $"case {n}";
            var want = o.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray().Select(x =>
                x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()))).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"{what}: log\n  want {string.Join("; ", want)}\n  got  {string.Join("; ", log)}");
            var rec = Convert.FromHexString(o.GetProperty("record").GetString()!);
            var at = Enumerable.Range(0, rec.Length).Where(i => rec[i] != c.Record[i]).ToList();
            if (at.Count > 0)
                fails.Add($"{what}: record at {string.Join(",", at.Select(i => $"{i:X}:{rec[i]:X2}/{c.Record[i]:X2}"))}");
            if ((o.GetProperty("out").GetInt32() != 0) != check.Out)
                fails.Add($"{what}: DS:AE84");
            if (o.GetProperty("seed").GetUInt32() != rng.Seed)
                fails.Add($"{what}: RandSeed");
        }
        Assert.True(n >= 1200 && trained > 300, $"{n} cases, {trained} trained");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(6)));
    }

    /// <summary>Decided (user, s156, SotSB; PoD's tpov_0075:4638 has the same order): the program cuts the excess
    /// experience before "Do you wish to train?"; the engine cuts it only on Yes.</summary>
    [OracleFact]
    public void The_experience_is_cut_only_when_the_character_trains()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var ds = Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!);
        var engine = new PodTraining(ds);
        var program = new PodTraining(ds) { CutBeforeQuestion = true };
        int cut = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("creating").GetInt32() != 0)
                continue;
            var bytes = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var a = new EclCharacter((byte[])bytes.Clone(), 0x1FE);
            var b = new EclCharacter((byte[])bytes.Clone(), 0x1FE);
            var ca = engine.Check(a, false);
            program.Check(b, false);
            if (!a.Record.AsSpan().SequenceEqual(b.Record))
            {
                cut++;
                Assert.True(a.Record.AsSpan(0x172, 4).SequenceEqual(bytes.AsSpan(0x172, 4)));
                Assert.Equal(ca.Refusal == PodTraining.Refusal.None && !ca.Out, ca.Cap > 0);
            }
        }
        Assert.True(cut > 0);
    }

    /// <summary>PoD tpov_00aa @36ba's Constitution bug fixed: a cleric / magic-user with Con 4 (bonus −1 per class) rising
    /// to level 3 in both loses a point between the two classes instead of gaining 127 (0xFE / 2 unsigned).</summary>
    [OracleFact]
    public void A_negative_constitution_bonus_is_divided_signed()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var ds = Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!);
        var con4 = new byte[0x1FE];
        con4[0x19] = 4;
        Assert.Equal(-1, new PodTraining(ds).ConBonus(0, con4));
        byte Gain(bool faithful)
        {
            var c = new EclCharacter(new byte[0x1FE], 0x1FE);
            c.Record[0x19] = 4;
            c.Record[0x151] = 3; // cleric 3
            c.Record[0x156] = 3; // magic-user 3
            c.Record[0xB2] = 10;
            var t = new PodTraining(ds) { FaithfulConDivision = faithful };
            t.HitPoints(c, 2, (byte)(t.Bit(0) | t.Bit(5)), _ => 0);
            return (byte)(c.Record[0xB2] - 10);
        }
        Assert.Equal(1 + 127, Gain(true)); // two 1-point rolls / 2 = 1, plus 0xFE / 2
        Assert.Equal(0, Gain(false));      // 1 + (−2 / 2)
    }
}
