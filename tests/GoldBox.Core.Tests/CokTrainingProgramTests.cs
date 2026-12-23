using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Train (<c>tpov_00a4:4d9e</c>), K (<c>:5812</c>) and the order change (<c>:567f</c>) as <see cref="CokTraining"/>
/// ports them, against the program run under emulation (<c>tools/scripts/cok_party_oracle.py</c>, private fixture
/// <c>cok/program-v1.2/train.json</c>): random records, halls, the creating and debug flags, answers, spell picks and
/// dice. Records holding a class whose XP row the program leaves unset (druid, paladin, a knight with no order: none in the game) are skipped and counted.
/// </summary>
public class CokTrainingProgramTests
{
    private const int Rec = 0x199;
    private static readonly string? File_ = Find();

    private static string? Find(string name = "train.json")
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", name);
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
                Skip = "needs the private fixture cok/program-v1.2/train.json";
        }
    }

    private static (byte[] Ds, JsonDocument Doc) Load(string? file = null)
    {
        var doc = JsonDocument.Parse(File.ReadAllBytes(file ?? File_!));
        var root = doc.RootElement;
        var ds = new byte[0x10000];
        Convert.FromHexString(root.GetProperty("ds").GetString()!).CopyTo(ds, root.GetProperty("ds_base").GetInt32());
        Convert.FromHexString(root.GetProperty("dice").GetString()!).CopyTo(ds, root.GetProperty("dice_base").GetInt32());
        return (ds, doc);
    }

    private static CokTraining Training(byte[] ds) =>
        new(ds, new CokRecalc(ds) { ThiefResidue = 7, FaithfulSpecialBonus = true, FaithfulThiefRaceRows = true, ThiefDexAsProgram = true })
        {
            Faithful = true,
            CutBeforeQuestion = true, // the program's order; ours cuts on Yes (original-bugs.md)
        };

    private static string Expect(JsonElement k, byte[] before, byte[] after)
    {
        var want = before.ToArray();
        foreach (var p in k.GetProperty("changed").EnumerateObject())
            want[Convert.ToInt32(p.Name, 16)] = (byte)p.Value.GetInt32();
        var diffs = Enumerable.Range(0, Rec).Where(i => want[i] != after[i])
            .Select(i => $"{i:X}: {after[i]} want {want[i]}").Take(6).ToList();
        return diffs.Count == 0 ? "" : string.Join(", ", diffs);
    }

    [OracleFact]
    public void Train_matches_the_program() => CheckTrain(null, 200, 50);

    /// <summary>
    /// Train in the scripts' training halls: ECL1 blocks 16, 17 and 18 store 127 into $7EA8 (the area +0x550) before
    /// PROGRAM 0 (tpov_003e:3473 -> the start menu), so every class trains there; fixture
    /// <c>cok/program-v1.2/train-hall127.json</c> (<c>cok_party_oracle.py GAMEDIR 600 hall127</c>).
    /// </summary>
    [OracleFact]
    public void Train_in_the_scripts_hall_127_matches_the_program()
    {
        var file = Find("train-hall127.json");
        Assert.NotNull(file);
        CheckTrain(file, 200, 50);
    }

    private static void CheckTrain(string? file, int minCases, int minTrained)
    {
        var (ds, doc) = Load(file);
        using var _ = doc;
        var failures = new List<string>();
        int n = 0, skipped = 0, trained = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("mode").GetString() != "train")
                continue;
            var before = Convert.FromHexString(k.GetProperty("record").GetString()!);
            if (Enumerable.Range(0, 8).Any(i => (sbyte)before[0xF9 + i] > 0 && CokTraining.ExperienceRow(before, i) is null))
            {
                skipped++;
                continue;
            }
            n++;
            var c = new EclCharacter(before.ToArray(), Rec, CreatureLayout.Cok);
            bool creating = k.GetProperty("creating").GetInt32() != 0;
            var t = Training(ds);
            var rolls = new Queue<int>(k.GetProperty("rolls").EnumerateArray().Select(x => x.GetInt32()));
            var picks = new Queue<(int, int)>(k.GetProperty("picks").EnumerateArray()
                .Select(x => (x[0].GetInt32(), x[1].GetInt32())));
            var log = new List<string>();
            if (!creating)
                log.Add("member");
            var plan = t.Begin(c, (byte)k.GetProperty("hall").GetInt32(), creating, k.GetProperty("debug").GetInt32() != 0);
            if (plan.Refusal != CokTraining.Refusal.None && (!creating || plan.Refusal == CokTraining.Refusal.Status))
                log.Add("refuse " + plan.Refusal switch
                {
                    CokTraining.Refusal.Status => "status",
                    CokTraining.Refusal.WrongHall => "hall",
                    _ => "xp",
                });
            else if (plan.Trains)
            {
                bool go = true;
                if (!creating)
                {
                    var a = k.GetProperty("answers")[0].GetString()!;
                    log.Add("yesno " + a);
                    go = a == "Y";
                    if (go)
                        log.Add("message");
                }
                if (go)
                {
                    var dice = new List<string>();
                    bool learns = t.LevelUp(c, plan.Trained, creating, (sides, count) =>
                    {
                        int r = rolls.Count > 0 ? rolls.Dequeue() : count;
                        dice.Add($"dice {sides} {count} {r}");
                        return r;
                    });
                    if (learns)
                    {
                        int spell = 0;
                        while (true)
                        {
                            var (s, more) = picks.Count > 0 ? picks.Dequeue() : (0, 0);
                            log.Add($"pick {s} {more}");
                            spell = s;
                            if (s != 0 || more == 0)
                                break;
                        }
                        CokTraining.Learn(c, spell);
                    }
                    log.AddRange(dice);
                }
            }
            var want = k.GetProperty("log").EnumerateArray()
                .Select(e => string.Join(" ", e.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText())))
                .ToList();
            // the program rolls before the pick; this test lists the dice last
            want = want.Where(s => !s.StartsWith("dice")).Concat(want.Where(s => s.StartsWith("dice"))).ToList();
            string diff = Expect(k, before, c.Record);
            bool nothing = k.GetProperty("nothing").GetInt32() != 0;
            if (diff != "" || !want.SequenceEqual(log) || nothing != plan.NothingToTrain)
                failures.Add($"case {n}: {diff} log [{string.Join("; ", log)}] want [{string.Join("; ", want)}] nothing {plan.NothingToTrain} want {nothing}");
            if (plan.Trains)
                trained++;
        }
        Assert.True(n >= minCases && trained >= minTrained, $"{n} cases, {trained} trained, {skipped} skipped");
        Assert.True(failures.Count == 0, $"{failures.Count} of {n} differ:\n" + string.Join("\n", failures.Take(12)));
    }

    [OracleFact]
    public void Knighthood_matches_the_program()
    {
        var (ds, doc) = Load();
        using var _ = doc;
        var failures = new List<string>();
        int n = 0, advanced = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string mode = k.GetProperty("mode").GetString()!;
            if (mode == "train")
                continue;
            n++;
            var before = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var c = new EclCharacter(before.ToArray(), Rec, CreatureLayout.Cok);
            var t = Training(ds);
            var log = new List<string>();
            if (mode == "advance")
            {
                t.Advance(c);
                advanced++;
            }
            else
            {
                log.Add("member");
                var state = t.Knight(c.Record);
                if (state != CokTraining.Knighthood.None)
                {
                    string key = k.GetProperty("keys")[0].GetString()!;
                    bool offered = state == CokTraining.Knighthood.Qualifies;
                    if (key == "C" && !offered)
                        key = "E";
                    log.Add($"menu {(offered ? "true" : "false")} {key}");
                    if (key == "C")
                    {
                        t.Advance(c);
                        advanced++;
                    }
                }
            }
            var want = k.GetProperty("log").EnumerateArray()
                .Select(e => string.Join(" ", e.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText())))
                .ToList();
            string diff = Expect(k, before, c.Record);
            if (diff != "" || !want.SequenceEqual(log))
                failures.Add($"{mode} case {n}: {diff} log [{string.Join("; ", log)}] want [{string.Join("; ", want)}]");
        }
        Assert.True(n >= 400 && advanced >= 300, $"{n} cases, {advanced} advanced");
        Assert.True(failures.Count == 0, $"{failures.Count} of {n} differ:\n" + string.Join("\n", failures.Take(12)));
    }
}
