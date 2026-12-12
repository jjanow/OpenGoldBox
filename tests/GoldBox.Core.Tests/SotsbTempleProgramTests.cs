using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's temple entries against the program itself: the private fixture <c>sotsb/program-v1.30/temple.json</c>
/// (<c>tools/scripts/sotsb_temple_oracle.py</c>, docs/re/sotsb-town.md section 5) holds made-up members, effect sets and
/// RandSeeds run through each entry of <c>tpov_006c</c>. <see cref="SotsbTemple"/> must make the same calls (effect
/// searches, removals with the lock, recalculations, messages) and leave the same record and RandSeed.
/// </summary>
public class SotsbTempleProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "temple.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/temple.json";
        }
    }

    /// <summary>The program's texts of <see cref="SotsbTemple.Said"/> (CS strings of tpov_006c, DS:0142).</summary>
    public static readonly IReadOnlyDictionary<SotsbTemple.Said, string> Texts = new Dictionary<SotsbTemple.Said, string>
    {
        [SotsbTemple.Said.NotBlind] = "is not blind",
        [SotsbTemple.Said.CanSee] = "can see!",
        [SotsbTemple.Said.NotDiseased] = "is not Diseased",
        [SotsbTemple.Said.Cured] = "is cured",
        [SotsbTemple.Said.Healed] = "is healed",
        [SotsbTemple.Said.MustBeRaised] = "must be raised from dead",
        [SotsbTemple.Said.Stonemason] = "can only be healed by a stonemason",
        [SotsbTemple.Said.NotHere] = "is not here",
        [SotsbTemple.Said.NoNeed] = "has no need of healing",
        [SotsbTemple.Said.FullyHealed] = "is fully healed",
        [SotsbTemple.Said.NotDead] = "is not dead yet",
        [SotsbTemple.Said.CannotBeRaised] = "cannot be raised",
        [SotsbTemple.Said.Resurrected] = "is ressurected",
        [SotsbTemple.Said.NoLongerPoisoned] = "is no longer poisoned",
        [SotsbTemple.Said.NotPoisoned] = "is not poisoned",
        [SotsbTemple.Said.CurseLifted] = "rejoices.  The curse has been lifted!",
        [SotsbTemple.Said.NotCursed] = "is not cursed",
        [SotsbTemple.Said.StoneCured] = "is turned to flesh",
        [SotsbTemple.Said.NotStoned] = "is not petrified",
    };

    private sealed class Calls(HashSet<byte> effects, List<string> log) : ISotsbTempleCalls
    {
        public bool HasEffect(EclCharacter c, byte id)
        {
            log.Add($"has {id}");
            return effects.Contains(id);
        }

        public void RemoveEffect(EclCharacter c, byte id, bool locked)
        {
            log.Add($"remove {id} {(locked ? 1 : 0)}");
            effects.Remove(id);
        }

        public void Abilities(EclCharacter c, int kind) => log.Add($"abilities {kind}");
        public void Recalculate(EclCharacter c) => log.Add("recalc");
        public void RemoveCurse(EclCharacter c) => log.Add("removeCurse 1");
        public void Message(EclCharacter c, SotsbTemple.Said text, int row) => log.Add($"message 1 {row} {Texts[text]}");
    }

    private static readonly Dictionary<string, SotsbTemple.Cure> Entries = new()
    {
        ["blindness"] = SotsbTemple.Cure.Blindness, ["disease"] = SotsbTemple.Cure.Disease,
        ["cureLight"] = SotsbTemple.Cure.CureLight, ["cureSerious"] = SotsbTemple.Cure.CureSerious,
        ["cureCritical"] = SotsbTemple.Cure.CureCritical, ["heal"] = SotsbTemple.Cure.Heal,
        ["poison"] = SotsbTemple.Cure.Poison, ["raiseDead"] = SotsbTemple.Cure.RaiseDead,
        ["removeCurse"] = SotsbTemple.Cure.RemoveCurse, ["stoneToFlesh"] = SotsbTemple.Cure.StoneToFlesh,
    };

    [OracleFact]
    public void Entries_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        Assert.Equal(SotsbTemple.Diseases, doc.RootElement.GetProperty("diseases").EnumerateArray().Select(v => (byte)v.GetInt32()));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            string entry = k.GetProperty("entry").GetString()!;
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("record").GetString()!), EclCharacter.SotsbRecordSize);
            c.Items.AddRange(k.GetProperty("items").EnumerateArray().Select(i => Convert.FromHexString(i.GetString()!)));
            var effects = k.GetProperty("effects").EnumerateArray().Select(v => (byte)v.GetInt32()).ToHashSet();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var log = new List<string>();
            new SotsbTemple(m => rng.Next((ushort)m), new Calls(effects, log)) { AsProgram = true }.Run(Entries[entry], c);
            var o = k.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray().Select(x =>
                x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()))).ToList();
            string what = $"case {n} {entry}";
            if (!want.SequenceEqual(log))
                fails.Add($"{what}: log\n  want {string.Join("; ", want)}\n  got  {string.Join("; ", log)}");
            var rec = Convert.FromHexString(o.GetProperty("record").GetString()!);
            var at = Enumerable.Range(0, rec.Length).Where(i => (i < 0x161 || i >= 0x165) && (i < 0xFB || i >= 0xFF) && rec[i] != c.Record[i]).ToList();
            if (at.Count > 0)
                fails.Add($"{what}: record at {string.Join(",", at.Select(i => $"{i:X}:{rec[i]:X2}/{c.Record[i]:X2}"))}");
            if (o.GetProperty("seed").GetUInt32() != rng.Seed)
                fails.Add($"{what}: RandSeed");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} cases differ:\n" + string.Join("\n", fails.Take(6)));
    }

    [Fact]
    public void Heal_near_full_hp_does_not_wrap_and_raise_dead_lowers_the_permanent_constitution()
    {
        var c = new EclCharacter(null, EclCharacter.SotsbRecordSize);
        c[CreatureField.HpMax] = 20;
        c[CreatureField.Hp] = 19;
        var log = new List<string>();
        new SotsbTemple(_ => 3, new Calls([], log)).Run(SotsbTemple.Cure.Heal, c); // 1d4 = 4: 20 - 19 - 4 < 0
        Assert.Equal(19, c[CreatureField.Hp]);
        var q = new EclCharacter(null, EclCharacter.SotsbRecordSize);
        q[CreatureField.HpMax] = 20;
        q[CreatureField.Hp] = 19;
        new SotsbTemple(_ => 3, new Calls([], log)) { AsProgram = true }.Run(SotsbTemple.Cure.Heal, q);
        Assert.Equal(16, q[CreatureField.Hp]); // the program: 19 + (byte)(20 - 19 - 4) wraps to 16
        var d = new EclCharacter(null, EclCharacter.SotsbRecordSize);
        d[CreatureField.Status] = 6;
        d[CreatureField.Race] = 2;
        d[CreatureField.Abilities + 4] = 12;
        d[CreatureField.AbilitiesPermanent + 4] = 12;
        new SotsbTemple(_ => 0, new Calls([], log)).Run(SotsbTemple.Cure.RaiseDead, d);
        Assert.Equal(11, d[CreatureField.Abilities + 4]);
        Assert.Equal(11, d[CreatureField.AbilitiesPermanent + 4]);
    }

    [Fact]
    public void Raise_dead_takes_off_what_the_lost_constitution_point_gave()
    {
        // A fighter of level 5 with Constitution 17: SotSB's own rule (16c0, DS:4CA9) gives 3 HP a level at 17, 2 at 16.
        static EclCharacter Dead()
        {
            var d = new EclCharacter(null, EclCharacter.SotsbRecordSize);
            d[CreatureField.Status] = 6;
            d[CreatureField.Abilities + 4] = 17;
            d[CreatureField.AbilitiesPermanent + 4] = 17;
            d[CreatureField.Levels + 2] = 5;
            d[CreatureField.HpRolled] = 35;
            d[CreatureField.HpMax] = 50;
            return d;
        }
        byte[] table = [10, 10, 10, 10, 10, 10, 10];
        var log = new List<string>();
        var fixedRaise = Dead();
        new SotsbTemple(_ => 0, new Calls([], log)) { ClassLevels = table }.Run(SotsbTemple.Cure.RaiseDead, fixedRaise);
        Assert.Equal(45, fixedRaise[CreatureField.HpMax]); // 15 - 10 (the five levels' point)
        var program = Dead();
        new SotsbTemple(_ => 0, new Calls([], log)) { AsProgram = true }.Run(SotsbTemple.Cure.RaiseDead, program);
        Assert.Equal(49, program[CreatureField.HpMax]); // tpov_006c:04c7: (50 - 35) div ((16 - 14) x 5) = 1
        var noTable = Dead();
        new SotsbTemple(_ => 0, new Calls([], log)).Run(SotsbTemple.Cure.RaiseDead, noTable);
        Assert.Equal(50, noTable[CreatureField.HpMax]);
    }

    [Fact]
    public void The_temple_is_free_and_has_an_exit_row()
    {
        Assert.Equal(11, SotsbTemple.Rows);
        Assert.Equal(10, (int)SotsbTemple.Cure.Exit);
    }
}
