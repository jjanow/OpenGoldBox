using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's camp Fix against the program itself: the private fixture <c>sotsb/program-v1.30/fix.json</c>
/// (<c>tools/scripts/sotsb_fix_oracle.py</c>, docs/re/sotsb-town.md section 2) holds made-up parties, effect sets, RandSeeds,
/// rest times and rest answers run through <c>tpov_00e1:2f86</c>. <see cref="SotsbCampFix"/> must make the same calls
/// (effect searches, removals with the lock, rests with their rest time, messages, redraws) and leave the same records,
/// flag, RandSeed and rest time.
/// </summary>
public class SotsbCampFixProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "fix.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/fix.json";
        }
    }

    /// <summary>The program's texts of <see cref="SotsbCampFix.Said"/> (CS strings of tpov_00e1).</summary>
    public static readonly IReadOnlyDictionary<SotsbCampFix.Said, string> Texts = new Dictionary<SotsbCampFix.Said, string>
    {
        [SotsbCampFix.Said.Healed] = "is healed",
        [SotsbCampFix.Said.Flesh] = "is changed back to flesh",
        [SotsbCampFix.Said.Detoxified] = "is detoxified",
        [SotsbCampFix.Said.Raised] = "has been raised from the dead",
        [SotsbCampFix.Said.CurseRelieved] = "is relieved of a curse",
        [SotsbCampFix.Said.DiseaseCured] = "is cured of disease",
        [SotsbCampFix.Said.Sight] = "regains sight",
    };

    private sealed class Calls(List<EclCharacter> party, List<HashSet<byte>> effects, Queue<int> rests, ushort[] restTime,
        int current, EffectHandlers fx, List<string> log) : ISotsbFixCalls
    {
        private int Who(EclCharacter c) => party.IndexOf(c);

        public bool HasEffect(EclCharacter c, byte id)
        {
            log.Add($"has {Who(c)} {id}");
            return effects[Who(c)].Contains(id);
        }

        public void RemoveEffect(EclCharacter c, byte id, bool locked)
        {
            log.Add($"remove {Who(c)} {id} {(locked ? 1 : 0)}");
            effects[Who(c)].Remove(id);
        }

        public void Abilities(EclCharacter c, int kind) => log.Add($"abilities {Who(c)} {kind}");
        public void RemoveCurse(EclCharacter c) => log.Add($"removeCurse {Who(c)}");
        public void Message(EclCharacter c, SotsbCampFix.Said text) => log.Add($"message {Who(c)} 1 10 {Texts[text]}");
        public bool Heal(EclCharacter c, byte amount) => fx.SotsbRestoreHitPoints(c, amount, false);

        public bool Rest()
        {
            log.Add("rest 0 " + string.Join(" ", restTime));
            return rests.Count > 0 && rests.Dequeue() != 0;
        }

        public void Redraw()
        {
            log.Add($"partyList {current}");
            log.Add("position");
        }
    }

    [OracleFact]
    public void Fix_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var party = k.GetProperty("records").EnumerateArray()
                .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), EclCharacter.SotsbRecordSize)).ToList();
            var effects = k.GetProperty("effects").EnumerateArray()
                .Select(e => e.EnumerateArray().Select(v => (byte)v.GetInt32()).ToHashSet()).ToList();
            var rests = new Queue<int>(k.GetProperty("rests").EnumerateArray().Select(v => v.GetInt32()));
            var restTime = k.GetProperty("restTime").EnumerateArray().Select(v => (ushort)v.GetInt32()).ToArray();
            int current = k.GetProperty("current").GetInt32();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var log = new List<string>();
            var fx = new EffectHandlers(_ => 0) { Sotsb = true };
            var calls = new Calls(party, effects, rests, restTime, current, fx, log);
            bool interrupted = new SotsbCampFix(m => rng.Next((ushort)m), calls, party, restTime)
            {
                AsProgram = true, Current = party[current],
            }.Run();
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray().Select(x =>
                x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()))).ToList();
            string what = $"case {n}";
            if (!want.SequenceEqual(log))
                fails.Add($"{what}: log\n  want {string.Join("; ", want)}\n  got  {string.Join("; ", log)}");
            var recs = o.GetProperty("records").EnumerateArray().Select(r => Convert.FromHexString(r.GetString()!)).ToList();
            for (int m = 0; m < party.Count; m++)
            {
                var rec = recs[m];
                var at = Enumerable.Range(0, rec.Length).Where(i => (i < 0x161 || i >= 0x165) && (i < 0xFB || i >= 0xFF)
                    && (i < 0x19D || i >= 0x1A1) && rec[i] != party[m].Record[i]).ToList();
                if (at.Count > 0)
                    fails.Add($"{what}: member {m} record at {string.Join(",", at.Select(i => $"{i:X}:{rec[i]:X2}/{party[m].Record[i]:X2}"))}");
            }
            if ((o.GetProperty("interrupted").GetInt32() != 0) != interrupted)
                fails.Add($"{what}: interrupted");
            if (o.GetProperty("seed").GetUInt32() != rng.Seed)
                fails.Add($"{what}: RandSeed");
            var t = o.GetProperty("restTime").EnumerateArray().Select(v => (ushort)v.GetInt32()).ToArray();
            if (!t.SequenceEqual(restTime))
                fails.Add($"{what}: rest time {string.Join(" ", t)} / {string.Join(" ", restTime)}");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(6)));
        Assert.True(n >= 500, $"only {n} cases");
    }

    /// <summary>The engine's fixes (docs/re/original-bugs.md): one memorised Cure Disease cures one member, one Cure
    /// Blindness cures the blind member (not the current character), once.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void One_cure_cures_one_member(bool asProgram)
    {
        EclCharacter M(byte hp)
        {
            var c = new EclCharacter(null, EclCharacter.SotsbRecordSize);
            c[CreatureField.HpMax] = 20;
            c[CreatureField.Hp] = hp;
            c[CreatureField.InPlay] = 1;
            return c;
        }
        var cleric = M(20);
        cleric[0x1E] = 0x27; // Cure Disease
        cleric[0x1F] = 0x25; // Cure Blindness
        var a = M(10);
        var b = M(10);
        var party = new List<EclCharacter> { cleric, a, b };
        var effects = new List<HashSet<byte>> { new(), new() { 0x22, 0x21 }, new() { 0x1F, 0x21 } };
        // a has 0x21 too, but the disease cure treats a first, so a's blindness waits (both ways)
        effects[1].Remove(0x21);
        var log = new List<string>();
        var calls = new Calls(party, effects, new Queue<int>([0, 1]), new ushort[7], 0,
            new EffectHandlers(_ => 0) { Sotsb = true }, log);
        new SotsbCampFix(_ => 0, calls, party, new ushort[7]) { AsProgram = asProgram, Current = cleric }.Run();
        int diseaseCured = log.Count(l => l.EndsWith("is cured of disease"));
        Assert.Equal(asProgram ? 2 : 1, diseaseCured);
        if (!asProgram)
        {
            Assert.Contains("remove 2 33 0", log); // b's blindness, b named
            Assert.DoesNotContain("remove 0 33 0", log);
        }
        else
            Assert.True(log.Count(l => l.EndsWith("regains sight")) == 0); // b was treated by the disease cure
    }
    /// <summary>The engine's fix of the raise's max HP (as the temple's, <c>SotsbTemple.RaiseDeadMaxHp</c>): a level-5
    /// fighter raised from Constitution 17 to 16 loses the 5 HP the point gave (the program: 1).</summary>
    [Theory]
    [InlineData(false, 45)]
    [InlineData(true, 49)]
    public void Raise_dead_takes_off_what_the_lost_constitution_point_gave(bool asProgram, int hpMax)
    {
        var cleric = new EclCharacter(null, EclCharacter.SotsbRecordSize);
        cleric[CreatureField.HpMax] = 20;
        cleric[CreatureField.Hp] = 20;
        cleric[CreatureField.InPlay] = 1;
        cleric[0x1E] = 0x4B; // Raise Dead
        var dead = new EclCharacter(null, EclCharacter.SotsbRecordSize);
        dead[CreatureField.Status] = 6;
        dead[CreatureField.Abilities + 4] = 17;
        dead[CreatureField.AbilitiesPermanent + 4] = 17;
        dead[CreatureField.Levels + 2] = 5;
        dead[CreatureField.HpRolled] = 35;
        dead[CreatureField.HpMax] = 50;
        var party = new List<EclCharacter> { cleric, dead };
        var log = new List<string>();
        var calls = new Calls(party, [new(), new()], new Queue<int>([0, 1]), new ushort[7], 0,
            new EffectHandlers(_ => 0) { Sotsb = true }, log);
        new SotsbCampFix(_ => 0, calls, party, new ushort[7])
        {
            AsProgram = asProgram, Current = cleric, ClassLevels = [10, 10, 10, 10, 10, 10, 10],
        }.Run();
        Assert.Contains(log, l => l.EndsWith("has been raised from the dead"));
        Assert.Equal(hpMax, dead[CreatureField.HpMax]);
    }
}
