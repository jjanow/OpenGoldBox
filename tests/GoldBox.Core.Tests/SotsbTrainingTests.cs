using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's training routine <c>tpov_00ef:4a8e</c> against the program itself: the private fixture
/// <c>sotsb/program-v1.30/train.json</c> (<c>tools/scripts/sotsb_train_oracle.py</c>, docs/re/sotsb-town.md §8) holds
/// made-up records, hall masks, free-training and creation flags, RandSeeds, answers and learn picks. <see cref="SotsbTraining"/>
/// with the class recalculation <see cref="SotsbRecalc.Class"/> must make the same calls and leave the same record,
/// DS:8DBB and RandSeed.
/// </summary>
public class SotsbTrainingTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "train.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/train.json";
        }
    }

    private static readonly Dictionary<SotsbTraining.Refusal, string> Refusals = new()
    {
        [SotsbTraining.Refusal.NotConscious] = "we only train conscious people",
        [SotsbTraining.Refusal.WrongClass] = "We don't train that class here",
        [SotsbTraining.Refusal.NotEnoughXp] = "Not Enough Experience",
    };

    private sealed class Calls(byte[] ds, List<string> log, char answer, List<(int, bool)> learn, HashSet<int> effects)
        : ISotsbTrainingCalls
    {
        private int _learnt;

        private string ClassName(int k)
        {
            int at = SotsbTraining.ClassNames + 27 * k;
            return System.Text.Encoding.Latin1.GetString(ds, at + 1, ds[at]);
        }

        public void Refused(SotsbTraining.Refusal why) => log.Add($"say 14 {Refusals[why]}");

        public bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines)
        {
            log.Add("clear");
            log.Add("name");
            log.Add($"line 4 {(c.Record[0] + 4) & 0xFF} 10  will become:");
            int row = 4;
            foreach (var (cls, level) in lines)
            {
                row++;
                log.Add($"line {row} 6 10 {(row == 5 ? "    a level " : "and a level ")}{level} {ClassName(cls)}");
            }
            log.Add("question Do you wish to train? ");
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

    [OracleFact]
    public void Learn_list_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var training = new SotsbTraining(Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!));
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("learn").EnumerateArray())
        {
            n++;
            var want = k.GetProperty("list").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var got = training.Learnable(Convert.FromHexString(k.GetProperty("record").GetString()!));
            Assert.True(want.SequenceEqual(got), $"case {n}: want {string.Join(",", want)} got {string.Join(",", got)}");
        }
        Assert.True(n >= 100);
    }

    [OracleFact]
    public void Train_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        Assert.Equal(0, root.GetProperty("ds_base").GetInt32());
        var ds = Convert.FromHexString(root.GetProperty("ds").GetString()!);
        var training = new SotsbTraining(ds) { CutBeforeQuestion = true, ByteHp = true }; // the program's order
        var recalc = new SotsbRecalc(ds) { FaithfulHumanThiefRow = true, FaithfulAttackRate = true, ThiefDexAsProgram = true }; // the program's row 6 (oracle)
        var fails = new List<string>();
        int n = 0, errors = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var o = k.GetProperty("out");
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), EclCharacter.SotsbRecordSize);
            bool creating = k.GetProperty("creating").GetInt32() != 0;
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var log = new List<string>();
            if (!creating)
                log.Add("gate");
            var learn = k.GetProperty("learn").EnumerateArray()
                .Select(p => (p[0].GetInt32(), p[1].GetInt32() != 0)).ToList();
            var effects = k.GetProperty("effects").EnumerateArray().Select(v => v.GetInt32()).ToHashSet();
            var calls = new Calls(ds, log, k.GetProperty("answer").GetString()![0], learn, effects);
            var (check, _) = training.Train(c, (byte)k.GetProperty("hall").GetInt32(), k.GetProperty("free").GetInt32() != 0,
                creating, m => rng.Next((ushort)m), recalc.Class, calls);
            string what = $"case {n}";
            if (o.TryGetProperty("error", out var err))
            {
                // the program's run-time error: the hit-point roll's division by zero with no class held (free training
                // on an empty record; unicorn reports the byte division as int 0 or int 8); the port skips the roll
                errors++;
                if (err.GetString() is not ("int 0x0" or "int 0x8") || c.Record.AsSpan(0x111, 7).ToArray().Any(l => (sbyte)l > 0))
                    fails.Add($"{what}: the program stopped with {err.GetString()}");
                continue;
            }
            var want = o.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray().Select(x =>
                x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()))).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"{what}: log\n  want {string.Join("; ", want)}\n  got  {string.Join("; ", log)}");
            var rec = Convert.FromHexString(o.GetProperty("record").GetString()!);
            var at = Enumerable.Range(0, rec.Length).Where(i => rec[i] != c.Record[i]).ToList();
            if (at.Count > 0)
                fails.Add($"{what}: record at {string.Join(",", at.Select(i => $"{i:X}:{rec[i]:X2}/{c.Record[i]:X2}"))}");
            if ((o.GetProperty("out").GetInt32() != 0) != check.Out)
                fails.Add($"{what}: DS:8DBB");
            if (o.GetProperty("seed").GetUInt32() != rng.Seed)
                fails.Add($"{what}: RandSeed");
        }
        Assert.True(n > 1000 && errors < 5, $"{n} cases, {errors} stopped");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(6)));
    }

    [OracleFact]
    public void The_experience_is_cut_only_when_the_character_trains()
    {
        // Decided (user, s156): the program cuts the excess experience before "Do you wish to train?"; the engine cuts
        // it only on Yes. Pinned on the oracle's cases: with a No answer the record's experience is left as it was.
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var ds = Convert.FromHexString(doc.RootElement.GetProperty("ds").GetString()!);
        var fixedOrder = new SotsbTraining(ds);
        var program = new SotsbTraining(ds) { CutBeforeQuestion = true };
        int cut = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("creating").GetInt32() != 0)
                continue;
            var bytes = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var a = new EclCharacter((byte[])bytes.Clone(), EclCharacter.SotsbRecordSize);
            var b = new EclCharacter((byte[])bytes.Clone(), EclCharacter.SotsbRecordSize);
            byte hall = (byte)k.GetProperty("hall").GetInt32();
            bool free = k.GetProperty("free").GetInt32() != 0;
            if (free)
                continue; // free training (DS:8DBC) raises the experience itself first
            var ca = fixedOrder.Check(a, hall, free, false);
            program.Check(b, hall, free, false);
            if (!a.Record.AsSpan().SequenceEqual(b.Record))
            {
                // the program cut the experience here; the engine left it as it was (bytes 0x12C..0x12F) and keeps the
                // cut pending only when the training goes ahead (to the question), never on a refusal
                cut++;
                Assert.True(a.Record.AsSpan(0x12C, 4).SequenceEqual(bytes.AsSpan(0x12C, 4)));
                Assert.True(a.Record.AsSpan(0, 0x12C).SequenceEqual(b.Record.AsSpan(0, 0x12C)));
                Assert.True(a.Record.AsSpan(0x130).SequenceEqual(b.Record.AsSpan(0x130)));
                Assert.Equal(ca.Refusal == SotsbTraining.Refusal.None && !ca.Out, ca.Cap > 0);
            }
        }
        Assert.True(cut > 0);
    }
}
