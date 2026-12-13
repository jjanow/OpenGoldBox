using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's Create <c>tpov_0075:06df</c> (with Train <c>tpov_0075:4638</c> in creation mode, the icon defaults
/// <c>tpov_0075:38c5</c>, the magic-user's spells <c>tpov_0075:21ee</c> and the starting items <c>tpov_0075:5478</c>)
/// against the program itself: the private fixture <c>pod/program-v1.10/create.json</c>
/// (<c>tools/scripts/pod_create_oracle.py</c>, docs/re/pod-start-menu.md section 2) holds RandSeeds, list picks, answers
/// and names. <see cref="PodCharacterCreation"/>, driven through the same steps, must make the same calls, save the
/// same record and items and leave the same RandSeed (the class rules and the page are trapped on both sides).
/// </summary>
public class PodCharacterCreationTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "create.json");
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
                Skip = "needs the private fixture pod/program-v1.10/create.json";
        }
    }

    private sealed class Rules(List<string> log) : IPodCreationRules
    {
        public void AddEffect(EclCharacter c, byte id) => log.Add($"effect {id}");
        public void ThiefSkills(EclCharacter c) => log.Add("thief");
        public void Saves(EclCharacter c) => log.Add("saves");
        public void ClericSlots(EclCharacter c) => log.Add("slots");
        public void ClassRecalc(EclCharacter c) => log.Add("recalc");
        public void Page(EclCharacter c) => log.Add("page");
        public void AbilityRolled(EclCharacter c, int ability) => log.Add($"ability {ability} 0");
        public void ItemsGiven(EclCharacter c) => log.Add("items");
    }

    /// <summary>PoD tpov_0075:06df driven step by step, equal to the program on every case.</summary>
    [OracleFact]
    public void Create_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        var ds = Convert.FromHexString(root.GetProperty("ds").GetString()!);
        var sets = root.GetProperty("templates").EnumerateArray().Select(t =>
        {
            var b = Convert.FromHexString(t.GetString()!);
            return (IReadOnlyList<byte[]>)Enumerable.Range(0, 254).Select(i => b.AsSpan(i * 17, 17).ToArray()).ToList();
        }).ToList();
        var training = new PodTraining(ds) { FaithfulConDivision = true };
        var fails = new List<string>();
        int n = 0, saved = 0;
        foreach (var k in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var o = k.GetProperty("out");
            Assert.False(o.TryGetProperty("error", out _), $"case {n} stopped");
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var log = new List<string>();
            var picks = k.GetProperty("picks").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var answers = new Queue<string>(k.GetProperty("answers").EnumerateArray().Select(v => v.GetString()!));
            var names = new Queue<string>(k.GetProperty("names").EnumerateArray().Select(v => v.GetString()!));
            var create = new PodCharacterCreation(ds, m => rng.Next((ushort)m), new Rules(log), training);
            byte[]? record = null;
            List<byte[]>? items = null;
            Run();

            void Run()
            {
                log.Add("window 0");
                int step = 0;
                bool Pick(out int p)
                {
                    log.Add("list");
                    p = step < picks.Count ? picks[step] : 0;
                    step++;
                    if (p != 0)
                        return true;
                    log.Add("free");
                    return false;
                }
                if (!Pick(out int p)) return;
                create.PickRace(p - 1);
                if (!Pick(out p)) return;
                create.PickGender(p - 1);
                if (!Pick(out p)) return;
                create.PickClass(create.ClassChoices()[p - 1]);
                if (!Pick(out p)) return;
                create.PickAlignment(create.AlignmentChoices()[p - 1]);
                while (true)
                {
                    create.Roll();
                    log.Add($"line 7 7 15 0 {create.LevelLine()}");
                    log.Add("page 0791");
                    log.Add("page 063d");
                    log.Add("question Reroll stats? ");
                    if ((answers.Count > 0 ? answers.Dequeue() : "N") == "N")
                        break;
                }
                log.Add("page");
                string name;
                do
                {
                    log.Add("input Character name:  13 0 15");
                    name = names.Count > 0 ? names.Dequeue() : "X";
                    if (name.Length > 15)
                        name = name[..15];
                }
                while (!PodCharacterCreation.NameAccepted(name));
                create.SetName(name);
                log.Add("icons");
                create.Keep();
                log.Add($"question Save {name}? ");
                if ((answers.Count > 0 ? answers.Dequeue() : "N") == "N")
                    return;
                create.Finish(sets[k.GetProperty("templates").GetInt32()]);
                log.Add("save ");
                record = create.Record;
                items = create.Character.Items;
            }

            string what = $"case {n}";
            var want = o.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray().Select(x =>
                x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()))).ToList();
            if (!want.SequenceEqual(log))
                fails.Add($"{what}: log\n  want {string.Join("; ", want)}\n  got  {string.Join("; ", log)}");
            var s = o.GetProperty("saved");
            if (s.ValueKind == JsonValueKind.Null)
            {
                if (record is not null)
                    fails.Add($"{what}: saved, the program did not");
            }
            else if (record is null)
                fails.Add($"{what}: not saved");
            else
            {
                saved++;
                var rec = Convert.FromHexString(s.GetProperty("record").GetString()!);
                var at = Enumerable.Range(0, rec.Length).Where(i => i is < 0x1A7 or > 0x1AA && rec[i] != record[i]).ToList();
                if (at.Count > 0)
                    fails.Add($"{what}: record at {string.Join(",", at.Select(i => $"{i:X}:{rec[i]:X2}/{record[i]:X2}"))}");
                var wantItems = s.GetProperty("items").EnumerateArray().Select(v => Convert.FromHexString(v.GetString()!)).ToList();
                if (wantItems.Count != items!.Count
                    || wantItems.Zip(items).Any(p => !p.First.AsSpan(0x2E).SequenceEqual(p.Second.AsSpan(0x2E))
                        || !p.First.AsSpan(0, 0x2A).SequenceEqual(p.Second.AsSpan(0, 0x2A))))
                    fails.Add($"{what}: items ({wantItems.Count} / {items.Count})");
            }
            if (o.GetProperty("seed").GetUInt32() != rng.Seed)
                fails.Add($"{what}: RandSeed");
        }
        Assert.True(n >= 800 && saved > 200, $"{n} cases, {saved} saved");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(5)));
    }
}
