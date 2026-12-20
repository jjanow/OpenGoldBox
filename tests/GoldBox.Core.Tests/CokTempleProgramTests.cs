using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's temple heal entries <c>tpov_0044</c> (<see cref="CokTemple"/>) and the money totals <c>tpov_00a8:3424</c> /
/// <c>tpov_00b3:00d3</c> (<see cref="CokShop"/>) against the program under unicorn (tools/scripts/cok_temple_oracle.py;
/// private fixture tests/fixtures-private/cok/program-v1.2/temple.json, 400 cures and 100 totals): the calls in order
/// (questions, price, effects removed with the lock, heal amounts, recalculations), the record and the pool after.
/// </summary>
public class CokTempleProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "temple.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/temple.json";
        }
    }

    private static uint[] Pool(JsonElement e) => e.EnumerateArray().Select(x => x.GetUInt32()).ToArray();

    [OracleFact]
    public void Cok_money_totals_match_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("totals").EnumerateArray())
        {
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x199, CreatureLayout.Cok);
            Assert.True(c.GetProperty("character").GetUInt32() == CokShop.CharacterSteel(ch), $"case {n}: character");
            Assert.True(c.GetProperty("pool_total").GetUInt32()
                == unchecked((uint)CokShop.PoolSteelTotal(Pool(c.GetProperty("pool")))), $"case {n}: pool");
            n++;
        }
        Assert.Equal(100, n);
    }

    private static readonly Dictionary<string, CokTemple.Cure> Entries = new()
    {
        ["blindness"] = CokTemple.Cure.Blindness, ["disease"] = CokTemple.Cure.Disease,
        ["light"] = CokTemple.Cure.CureLight, ["serious"] = CokTemple.Cure.CureSerious,
        ["critical"] = CokTemple.Cure.CureCritical, ["heal"] = CokTemple.Cure.Heal,
        ["raise"] = CokTemple.Cure.RaiseDead, ["poison"] = CokTemple.Cure.Poison,
        ["curse"] = CokTemple.Cure.RemoveCurse, ["stone"] = CokTemple.Cure.StoneToFlesh,
    };

    [OracleFact]
    public void Cok_temple_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cures").EnumerateArray())
        {
            string entry = c.GetProperty("entry").GetString()!;
            string tag = $"case {n} ({entry})";
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x199, CreatureLayout.Cok);
            foreach (var it in c.GetProperty("items").EnumerateArray())
                ch.Items.Add(Convert.FromHexString(it.GetString()!));
            var pool = Pool(c.GetProperty("pool"));
            var calls = new Calls(c.GetProperty("effects").EnumerateArray().Select(x => (byte)x.GetInt32()).ToHashSet(),
                c.GetProperty("answers").GetString()!, (byte)c.GetProperty("dice").GetInt32());
            new CokTemple(calls) { AsProgram = true }.Run(Entries[entry], ch, pool);
            var want = c.GetProperty("log").EnumerateArray().Select(l => string.Join(' ', l.EnumerateArray().Select(x =>
                x.ValueKind switch
                {
                    JsonValueKind.String => x.GetString(),
                    JsonValueKind.True => "True",
                    JsonValueKind.False => "False",
                    _ => x.GetRawText(),
                }))).ToList();
            Assert.True(want.SequenceEqual(calls.Log), $"{tag}: log {string.Join(", ", calls.Log)} want {string.Join(", ", want)}");
            Assert.True(Pool(c.GetProperty("pool_after")).SequenceEqual(pool), $"{tag}: pool");
            var after = Convert.FromHexString(c.GetProperty("record_after").GetString()!);
            var got = (byte[])ch.Record.Clone();
            Array.Copy(after, 0x143, got, 0x143, 4); // the item list's far pointer the emulator wrote
            Assert.True(after.AsSpan().SequenceEqual(got), $"{tag}: record");
            n++;
        }
        Assert.Equal(400, n);
    }

    /// <summary>The fixed Raise Dead (docs/re/original-bugs.md CoK section): the permanent Constitution 0x18 drops with
    /// the current one, and max HP loses what the point gave by CoK's Constitution rule (DS:3903, Con 17 to 16 on a
    /// level-5 class 2 warrior); the program's way keeps 0x18 and takes PoR's per-class sum.</summary>
    [Fact]
    public void Fixed_raise_dead_lowers_permanent_con_and_max_hp_by_cok_rule()
    {
        byte[] table = [10, 15, 10, 10, 11, 12, 11, 10];
        EclCharacter Dead()
        {
            var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
            c.Record[CokTemple.Status] = 6;
            c.Record[CokTemple.Race] = 6;
            c.Record[CokTemple.Con] = 17;
            c.Record[CokTemple.ConPermanent] = 17;
            c.Record[CokTemple.Levels + 2] = 5;
            c.Record[CokTemple.HpRolled] = 30;
            c.Record[CokTemple.HpMax] = (byte)(30 + CokAbilities.ConstitutionHitPoints(c, 17, table)!.Value);
            CokShop.SetSteel(c, 6000);
            return c;
        }
        var fixedC = Dead();
        byte lost = (byte)(CokAbilities.ConstitutionHitPoints(fixedC, 17, table)!.Value - CokAbilities.ConstitutionHitPoints(fixedC, 16, table)!.Value);
        Assert.True(lost > 0);
        byte maxBefore = fixedC.Record[CokTemple.HpMax];
        Assert.True(new CokTemple(new Calls([], "Y", 1)) { ClassLevels = table }.Run(CokTemple.Cure.RaiseDead, fixedC, new uint[16]));
        Assert.Equal(16, fixedC.Record[CokTemple.Con]);
        Assert.Equal(16, fixedC.Record[CokTemple.ConPermanent]);
        Assert.Equal(maxBefore - lost, fixedC.Record[CokTemple.HpMax]);
        Assert.Equal(1, fixedC.Record[CokTemple.Hp]);

        var program = Dead();
        Assert.True(new CokTemple(new Calls([], "Y", 1)) { AsProgram = true, ClassLevels = table }.Run(CokTemple.Cure.RaiseDead, program, new uint[16]));
        Assert.Equal(16, program.Record[CokTemple.Con]);
        Assert.Equal(17, program.Record[CokTemple.ConPermanent]);
    }

    private sealed class Calls(HashSet<byte> effects, string answers, byte dice) : ICokTempleCalls
    {
        public readonly List<string> Log = [];
        private int _answer;

        public void MemberMessage(EclCharacter c, CokTemple.Cure cure, bool paid, bool refused) => Log.Add(paid ? "member 1" : "member 0");
        public bool YesNo(CokTemple.Asked question, CokTemple.Cure cure)
        {
            char a = answers[_answer++];
            Log.Add($"yesno {a}");
            return a == 'Y';
        }
        public void ClearBox() => Log.Add("clear");
        public void PriceText(CokTemple.Cure cure, ushort price) => Log.Add($"price {price}");
        public void NoMoney() => Log.Add("message");
        public bool HasEffect(EclCharacter c, byte id) => effects.Contains(id);
        public void RemoveEffect(EclCharacter c, byte id, bool locked) => Log.Add($"remove {id} {(locked ? 1 : 0)}");
        public void Recalculate(EclCharacter c, int which) => Log.Add($"recalc {which}");
        public void RestoreHitPoints(EclCharacter c, byte amount) => Log.Add($"heal {amount}");
        public void RemoveCurse(EclCharacter c) => Log.Add("curse True");
        public byte Dice(int sides, int count)
        {
            Log.Add($"dice {sides} {count}");
            return dice;
        }
    }
}
