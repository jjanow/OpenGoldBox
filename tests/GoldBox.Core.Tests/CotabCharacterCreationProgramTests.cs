using System.Text.Json;
using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's Create (tpov_00a7:0752, with the Train routine tpov_00a7:4d07 it runs) against the program itself: the
/// private fixture <c>cotab/chargen-oracle.json</c> (<c>tools/scripts/cotab_chargen_oracle.py</c>) holds the record,
/// the effect list and RandSeed the routine leaves for a seed, the four list picks, a number of rolls again and the
/// save answer, run under emulation. <see cref="CotabCharacterCreation"/> with the tables read from the player's
/// program must give the same bytes.
/// </summary>
public class CotabCharacterCreationProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "chargen-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (!CotabData.Present)
                Skip = CotabData.SkipReason;
            else if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/chargen-oracle.json";
        }
    }

    /// <summary>Runs the steps as the routine does for one fixture case (list picks are 1-based).</summary>
    internal static (CotabCharacterCreation Creation, uint Seed) Create(CotabProgram ds, uint seed,
        IReadOnlyList<int> picks, int rerolls, CotabTraining.Fixes? fixes = null)
    {
        var rng = new TurboPascalRandom(seed);
        var cc = new CotabCharacterCreation(ds, rng.Next, fixes);
        cc.PickRace(CotabCharacterCreation.RaceCodes[picks[0] - 1]);
        cc.PickGender(picks[1] - 1);
        cc.PickClass(cc.ClassChoices()[picks[2] - 1]);
        cc.PickAlignment(cc.AlignmentChoices()[picks[3] - 1]);
        for (int k = 0; k <= rerolls; k++)
            cc.Roll();
        cc.Keep("ORACLE");
        return (cc, rng.Seed);
    }

    /// <summary>The far pointer to the effect list (0xF2..0xF5): the emulator's heap address, stale on disk.</summary>
    private static bool Stale(int i) => i is >= 0xF2 and <= 0xF5;

    [OracleFact]
    public void Matches_tpov_00a7_0752_under_emulation()
    {
        var ds = CotabProgram.Open(CotabData.Dir!).AsProgram(); // the mistyped thief entries kept (oracle)
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0, saved = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            uint seed = k.GetProperty("seed").GetUInt32();
            var picks = k.GetProperty("picks").EnumerateArray().Select(x => x.GetInt32()).ToList();
            int rerolls = k.GetProperty("rerolls").GetInt32();
            bool keep = k.GetProperty("keep").GetBoolean();
            var (cc, after) = Create(ds, seed, picks, rerolls);
            // the questions: one per roll, then the save question
            if (k.GetProperty("questions").GetInt32() != rerolls + 2)
                fails.Add($"case {n}: {k.GetProperty("questions").GetInt32()} questions");
            if (after != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n} [{string.Join(",", picks)}] r{rerolls}: RandSeed {after:X8} vs {k.GetProperty("seedAfter").GetUInt32():X8}");
            if (!keep)
            {
                if (k.TryGetProperty("record", out _))
                    fails.Add($"case {n}: written although the save question was answered N");
                n++;
                continue;
            }
            saved++;
            var want = Convert.FromHexString(k.GetProperty("record").GetString()!);
            for (int i = 0; i < want.Length; i++)
                if (!Stale(i) && cc.Record[i] != want[i])
                    fails.Add($"case {n} [{string.Join(",", picks)}] r{rerolls} +{i:X3}: {cc.Record[i]:X2} vs {want[i]:X2}");
            var effects = k.GetProperty("effects").EnumerateArray().Select(x => x.GetString()!).ToList();
            var got = cc.Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()).ToList();
            if (!effects.SequenceEqual(got))
                fails.Add($"case {n}: effects {string.Join(" ", got)} vs {string.Join(" ", effects)}");
            n++;
        }
        Assert.True(n > 700 && saved > 600, $"{n} cases, {saved} saved");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }

    private static readonly string? TrainFile = CotabData.Fixtures is { } d2 ? Path.Combine(d2, "train-oracle.json") : null;

    /// <summary>The refusal messages by their call site in tpov_00a7 (the return offset the oracle logs).</summary>
    private static readonly Dictionary<int, CotabTraining.Refusal> Sites = new()
    {
        [0x4D3B] = CotabTraining.Refusal.Status, [0x4D86] = CotabTraining.Refusal.Money,
        [0x528C] = CotabTraining.Refusal.WrongHall, [0x52C1] = CotabTraining.Refusal.NotEnoughXp,
    };

    /// <summary>
    /// The hall's Train (tpov_00a7:4d07 with DS:4FE1 = 0) against the program: <c>cotab/train-oracle.json</c> (records
    /// Create made, then changed; the hall byte, the free flag, the answer, the spell choices). The refusal, the
    /// question, the learn list, the record after and RandSeed must be the program's.
    /// </summary>
    [CotabFact]
    public void Hall_train_matches_tpov_00a7_4d07_under_emulation()
    {
        if (TrainFile is null || !File.Exists(TrainFile))
            return;
        TrainOracle(TrainFile, debug: false);
    }

    private static readonly string? TrainDebugFile = CotabData.Fixtures is { } d4 ? Path.Combine(d4, "train-debug-oracle.json") : null;

    /// <summary>
    /// The same with the debug flag DS:75A1 = 1 (the start menu's J with the developer word; s165):
    /// <c>cotab/train-debug-oracle.json</c>. No status, gold or hall refusal, no fee, a short XP raised to the next
    /// level's; the Client runs it as the Amiga's free training (<see cref="CotabTraining.Check"/>'s freeTraining).
    /// </summary>
    [CotabFact]
    public void Debug_train_matches_tpov_00a7_4d07_under_emulation()
    {
        Assert.True(TrainDebugFile is not null && File.Exists(TrainDebugFile), "train-debug-oracle.json missing");
        TrainOracle(TrainDebugFile!, debug: true);
    }

    private static void TrainOracle(string file, bool debug)
    {
        var ds = CotabProgram.Open(CotabData.Dir!).AsProgram(); // the mistyped thief entries kept (oracle)
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        var fails = new List<string>();
        int n = 0, trained = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var r = Convert.FromHexString(k.GetProperty("before").GetString()!);
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            int hall = k.GetProperty("hall").GetInt32();
            bool free = k.GetProperty("free").GetInt32() != 0;
            var sites = k.GetProperty("messages").EnumerateArray().Select(x => x.GetInt32()).ToList();
            var want = sites.Count == 1 ? Sites[sites[0]] : CotabTraining.Refusal.None;
            var lists = k.GetProperty("lists").EnumerateArray()
                .Select(l => l.EnumerateArray().Select(x => x.GetInt32()).ToList()).ToList();
            var choices = new Queue<int>(k.GetProperty("choices").EnumerateArray().Select(x => x.GetInt32()));
            var (refusal, mask, _) = CotabTraining.Check(r, ds, hall, free, debug, cutBeforeQuestion: true); // the program's order
            int questions = 0;
            var shown = new List<List<int>>();
            if (refusal == CotabTraining.Refusal.None)
            {
                questions = 1;
                if (k.GetProperty("answer").GetString() == "Y")
                {
                    trained++;
                    CotabTraining.Train(r, ds, rng.Next, mask, CotabTraining.Fixes.Faithful, list =>
                    {
                        // the program shows the list again until a spell is chosen (0 = Escape)
                        while (true)
                        {
                            shown.Add(list.ToList());
                            int c = choices.Count > 0 ? choices.Dequeue() : list[0];
                            if (c != 0)
                                return c;
                        }
                    }, free || debug);
                }
            }
            if (refusal != want)
                fails.Add($"case {n}: {refusal} vs {want}");
            if (questions != k.GetProperty("questions").GetInt32())
                fails.Add($"case {n}: {questions} questions vs {k.GetProperty("questions").GetInt32()}");
            if (!shown.Select(l => string.Join(",", l)).SequenceEqual(lists.Select(l => string.Join(",", l))))
                fails.Add($"case {n}: lists [{string.Join(" / ", shown.Select(l => string.Join(",", l)))}] vs [{string.Join(" / ", lists.Select(l => string.Join(",", l)))}]");
            var after = Convert.FromHexString(k.GetProperty("after").GetString()!);
            for (int i = 0; i < after.Length; i++)
                if (r[i] != after[i])
                    fails.Add($"case {n} hall {hall} +{i:X3}: {r[i]:X2} vs {after[i]:X2}");
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n}: RandSeed");
            n++;
        }
        Assert.True(n >= 900 && trained > 100, $"{n} cases, {trained} trained");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }

    private static readonly string? ModifyFile = CotabData.Fixtures is { } d3 ? Path.Combine(d3, "modify-oracle.json") : null;

    /// <summary>
    /// Modify (tpov_00a7:2830) against the program: <c>cotab/modify-oracle.json</c> (records Create made, some with
    /// other XP or a class change; key sequences through the field menu and the name's raw keys, ending with K). The
    /// refusal, the keys the routine read and the record after must be the program's.
    /// </summary>
    [CotabFact]
    public void Modify_matches_tpov_00a7_2830_under_emulation()
    {
        if (ModifyFile is null || !File.Exists(ModifyFile))
            return;
        var ds = CotabProgram.Open(CotabData.Dir!).AsProgram(); // the mistyped thief entries kept (oracle)
        using var doc = JsonDocument.Parse(File.ReadAllText(ModifyFile));
        var fails = new List<string>();
        int n = 0, kept = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var r = Convert.FromHexString(k.GetProperty("before").GetString()!);
            bool refused = k.GetProperty("messages").GetArrayLength() > 0;
            var keys = k.GetProperty("keys").EnumerateArray().Select(x =>
            {
                bool ext = x[0].GetInt32() != 0;
                int code = x[1].ValueKind == JsonValueKind.String ? -1 : x[1].GetInt32();
                return (ext, code);
            }).ToList();
            int used = 0;
            if (CotabModify.Allowed(r, ds) == refused)
                fails.Add($"case {n}: allowed {CotabModify.Allowed(r, ds)} vs refused {refused}");
            else if (!refused)
            {
                var m = new CotabModify(r, ds);
                foreach (var (ext, code) in keys)
                {
                    // Escape: 0 from the menu, 0x1B read raw on the name (made 0 by the routine)
                    m.Key(code < 0 ? 0 : code, ext);
                    used++;
                    if (m.Done)
                        break;
                }
                if (m.Kept)
                    kept++;
            }
            if (used != k.GetProperty("used").GetArrayLength())
                fails.Add($"case {n}: {used} keys read vs {k.GetProperty("used").GetArrayLength()}");
            var after = Convert.FromHexString(k.GetProperty("after").GetString()!);
            for (int i = 0; i < after.Length; i++)
                if (r[i] != after[i])
                    fails.Add($"case {n} +{i:X3}: {r[i]:X2} vs {after[i]:X2}");
            n++;
        }
        Assert.True(n >= 700 && kept > 300, $"{n} cases, {kept} kept");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }
}
