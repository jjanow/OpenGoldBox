using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>Dark Queen's party rules against the program's own routines (docs/re/dqk-party.md, <c>dqk_party_oracle.py</c>: made-up members, 100 or more of each kind).</summary>
public sealed class DqkPartyRulesTests
{
    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dqk", "program-v1.1", "party.json") is var p && File.Exists(p))
                return p;
        return null;
    }

    private sealed class RulesTheoryAttribute : TheoryAttribute
    {
        public RulesTheoryAttribute() => Skip = DqkData.Dir is null ? "needs GOLDBOX_DQK_DIR"
            : Fixture() is null ? "needs the private fixture tests/fixtures-private/dqk/program-v1.1/party.json" : null;
    }

    private static readonly Lazy<byte[]> Segment = new(() => DqkRules.SegmentOf(new DqkGameDirectory(DqkData.Dir!))!);
    private static readonly Lazy<JsonDocument> Cases = new(() => JsonDocument.Parse(File.ReadAllText(Fixture()!)));

    private static byte[] Hex(JsonElement k, string name) => Convert.FromHexString(k.GetProperty(name).GetString()!);

    private static int[] Args(JsonElement k) => [.. k.GetProperty("args").EnumerateArray().Select(v => v.GetInt32())];

    private static EclCharacter Member(JsonElement k)
    {
        var c = new EclCharacter(Hex(k, "in"), DqkRecord.Size, CreatureLayout.Dqk);
        if (k.TryGetProperty("items", out var items))
            c.Items.AddRange(items.EnumerateArray().Select(i => DqkRecord.ItemFromFile(Convert.FromHexString(i.GetString()!))));
        if (k.TryGetProperty("effects", out var effects))
            c.Effects.AddRange(effects.EnumerateArray().Select(e => DqkRecord.EffectFromFile(Convert.FromHexString(e.GetString()!))));
        return c;
    }

    private static Func<int, int> Rolls(JsonElement k, List<string> wrong)
    {
        var rolls = new Queue<(int, int)>(k.GetProperty("rolls").EnumerateArray().Select(r => (r[0].GetInt32(), r[1].GetInt32())));
        return n =>
        {
            if (!rolls.TryDequeue(out var r) || r.Item1 != n)
            {
                wrong.Add($"roll of {n}");
                return 0;
            }
            return r.Item2;
        };
    }

    private static string? Compare(byte[] ours, byte[] theirs, params int[] but)
    {
        var d = Enumerable.Range(0x44, DqkRecord.Size - 0x44).Where(o => ours[o] != theirs[o] && !but.Contains(o)).Select(o => $"{o:X}:{ours[o]:X2}/{theirs[o]:X2}").ToList();
        return d.Count == 0 ? null : string.Join(' ', d);
    }

    private sealed class NoCalls : IPodModifyCalls
    {
        public void Page() { }
        public void Draw(int field, bool lit) { }
        public void Recalc(EclCharacter c) { }
        public void PagePart() { }
        public void Kept(EclCharacter c) { }
    }

    private sealed class TrainCalls(bool yes, int spell) : IPodTrainingCalls
    {
        public PodTraining.Refusal Why;
        public bool Gate() => true;
        public void Refused(PodTraining.Refusal why) => Why = why;
        public bool Ask(EclCharacter c, IReadOnlyList<(int Class, int Level)> lines) => yes;
        public void Congratulated() { }
        public (int Spell, bool More) Learn(EclCharacter c) => (spell, true);
        public bool HasEffect(EclCharacter c, byte id) => c.HasEffect(id);
        public void AddEffect(EclCharacter c, byte id) => throw new InvalidOperationException();
    }

    [RulesTheory]
    [InlineData("stat")]
    [InlineData("class")]
    [InlineData("most")]
    [InlineData("least")]
    [InlineData("ready")]
    [InlineData("xp")]
    [InlineData("gain")]
    [InlineData("loss")]
    [InlineData("train")]
    [InlineData("order")]
    [InlineData("ability")]
    public void The_rules_match_the_program(string kind)
    {
        var ds = Segment.Value;
        var recalc = new PodRecalc(ds, PodTables.Dqk) { FaithfulConEffect = true, FaithfulAttackRate = true, ThiefDexAsProgram = true };
        var training = new PodTraining(ds, PodTables.Dqk) { ByteHp = true, FaithfulConDivision = true, CutBeforeQuestion = true, FaithfulReadyFlag = true };
        var problems = new List<string>();
        int n = 0;
        foreach (var k in Cases.Value.RootElement.GetProperty("cases").EnumerateArray().Where(k => k.GetProperty("kind").GetString() == kind))
        {
            var c = Member(k);
            var wrong = new List<string>();
            PodModify Bounds() => new(c, ds, new NoCalls()) { FaithfulFighterHp = true, FaithfulKnightHp = true, FaithfulConDivision = true };
            void Result(int ours, int mask = 0xFF)
            {
                if ((ours & mask) != (k.GetProperty("result").GetInt64() & mask))
                    wrong.Add($"{ours} for {k.GetProperty("result").GetInt64() & mask}");
            }
            void Record(params int[] but)
            {
                if (Compare(c.Record, Hex(k, "record"), but) is { } d)
                    wrong.Add(d);
            }
            switch (kind)
            {
                case "stat":
                case "class":
                    if (kind == "stat")
                        recalc.Stat(c, 0);
                    else
                        recalc.Class(c);
                    Record();
                    var after = k.GetProperty("after").EnumerateArray().Select(i => Convert.FromHexString(i.GetString()!)[10]).ToArray();
                    if (!after.SequenceEqual(c.Items.Select(i => i[0x34])))
                        wrong.Add("readied items");
                    break;
                case "most": Result(Bounds().MaxHp(c.Record)); break;
                case "least": Result(Bounds().MinHp(c.Record)); break;
                case "ready": Result(training.CanTrain(c.Record) ? 1 : 0); break;
                case "xp": Result(training.ExperienceFor(c.Record, Args(k)[0], (byte)Args(k)[1]), -1); break;
                case "gain": training.HitPoints(c, (byte)Args(k)[1], (byte)Args(k)[0], Rolls(k, wrong)); Record(); break;
                case "loss": training.HitPointsLower(c, (byte)Args(k)[1], (byte)Args(k)[0], Rolls(k, wrong), r => Bounds().MaxHp(r)); Record(); break;
                case "ability":
                    recalc.Abilities(c, (byte)Args(k)[0]);
                    Record();
                    var ends = c.Effects.Select(e => Convert.ToHexStringLower(e.AsSpan(0, 5))).ToList();
                    if (!ends.SequenceEqual(k.GetProperty("ends").EnumerateArray().Select(e => e.GetString())))
                        wrong.Add("effects " + string.Join(' ', ends));
                    break;
                case "order": training.Advance(c, recalc.Class); Record(); break;
                case "train":
                    byte hall = (byte)Args(k)[0];
                    var hallTraining = new PodTraining(ds, PodTables.Dqk) { ByteHp = true, FaithfulConDivision = true, CutBeforeQuestion = true, FaithfulReadyFlag = true, Hall = () => hall };
                    var calls = new TrainCalls(Args(k)[1] != 0, Args(k)[2]);
                    hallTraining.Train(c, false, Rolls(k, wrong), recalc.Class, calls);
                    int said = k.GetProperty("said").EnumerateArray().Select(v => v.GetInt32()).FirstOrDefault();
                    var why = said switch { 0x74FA => PodTraining.Refusal.NotConscious, 0x7519 => PodTraining.Refusal.NotTaught, 0x7538 => PodTraining.Refusal.NotEnoughXp, _ => PodTraining.Refusal.None };
                    if (why != calls.Why)
                        wrong.Add($"{calls.Why} for {why}");
                    Record();
                    break;
            }
            if (wrong.Count > 0)
                problems.Add($"case {n}: {string.Join("; ", wrong.Distinct())}");
            n++;
        }
        Assert.True(n >= 100 && problems.Count == 0, $"{problems.Count} of {n} differ\n{string.Join('\n', problems.Take(25))}");
    }

    /// <summary>Create from the page's end to the kit: race, gender, class, alignment and deity, age, dice, Create's training, spells and items.</summary>
    [RulesTheory]
    [InlineData("create")]
    public void Creation_matches_the_program(string kind)
    {
        var ds = Segment.Value;
        var recalc = new PodRecalc(ds, PodTables.Dqk) { FaithfulConEffect = true, FaithfulAttackRate = true, ThiefDexAsProgram = true };
        var templates = DqkData.Open().Read("ITEM.DAT")!.Chunk(17).Where(t => t.Length == 17).Select(t => DqkRecord.TemplateFromFile(t)).ToList();
        var problems = new List<string>();
        int n = 0;
        foreach (var k in Cases.Value.RootElement.GetProperty("cases").EnumerateArray().Where(k => k.GetProperty("kind").GetString() == kind))
        {
            var wrong = new List<string>();
            var training = new PodTraining(ds, PodTables.Dqk) { ByteHp = true, FaithfulConDivision = true, CutBeforeQuestion = true, FaithfulReadyFlag = true };
            var cc = new DqkCharacterCreation(ds, Rolls(k, wrong), recalc, training);
            var a = Args(k);
            void Same(string name)
            {
                if (Compare(cc.Character.Record, Hex(k, name)) is { } d)
                    wrong.Add(name + " " + d);
            }
            cc.PickRace(a[0]);
            cc.PickGender(a[2]);
            Assert.Contains(a[1], cc.ClassChoices());
            cc.PickClass(a[1]);
            Assert.Contains(a[3], cc.AlignmentChoices());
            cc.PickAlignment(a[3]);
            int deity = Hex(k, "chosen")[DqkRecord.Deity];
            Assert.Equal(cc.DeityChoices().Count > 0, deity != 0 && a[0] is not (3 or 4));
            if (cc.DeityChoices().Count > 0)
            {
                Assert.Contains(deity, cc.DeityChoices());
                cc.PickDeity(deity);
            }
            Same("chosen");
            cc.Roll();
            Same("rolled");
            Assert.Equal(k.GetProperty("effects").EnumerateArray().Select(e => e.GetString()), cc.Character.Effects.Select(e => Convert.ToHexStringLower(e.AsSpan(0, 5))));
            cc.Finish(templates);
            Same("record");
            var items = cc.Character.Items.Select(i => Convert.ToHexStringLower(DqkRecord.TemplateToFile(i.AsSpan(PodRecord.ItemType, 17))));
            if (!items.SequenceEqual(k.GetProperty("after").EnumerateArray().Select(i => i.GetString())))
                wrong.Add("items");
            if (wrong.Count > 0)
                problems.Add($"case {n} ({string.Join(',', a)}): {string.Join("; ", wrong.Distinct())}");
            n++;
        }
        Assert.True(n >= 100 && problems.Count == 0, $"{problems.Count} of {n} differ\n{string.Join('\n', problems.Take(25))}");
    }
}
