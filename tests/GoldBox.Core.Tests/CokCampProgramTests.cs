using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's camp rules against the program (tools/scripts/cok_camp_oracle.py, fixture cok/program-v1.2/camp.json): the
/// moons' midnight step <c>tpov_00af:0143</c>, the clock carry <c>tpov_00af:0459</c>, the slots left
/// <c>tpov_009a:0700</c>, Memorize's moon bonus <c>tpov_009a:0b24</c> and the refusal check <c>tpov_009a:08d8</c>.
/// </summary>
public class CokCampProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "camp.json");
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
                Skip = "needs the private fixture cok/program-v1.2/camp.json";
        }
    }

    /// <summary>The fixture and the CoK game files (the spell table).</summary>
    public sealed class CokOracleFactAttribute : FactAttribute
    {
        public CokOracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/camp.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static IEnumerable<JsonElement> Section(string name) =>
        JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty(name).EnumerateArray().ToList();

    private static int[] Ints(JsonElement t, string name) => [.. t.GetProperty(name).EnumerateArray().Select(e => e.GetInt32())];

    private static EclMemory Moons(JsonElement t)
    {
        var m = new EclMemory(profile: EclProfiles.Cok12);
        var ph = Ints(t, "phases");
        var co = Ints(t, "counters");
        for (int i = 0; i < 3; i++)
        {
            m.Write((ushort)(CokMoons.PhaseCellBase + 1 + i), (ushort)ph[i]);
            m.Write((ushort)(CokMoons.CounterCellBase + 1 + i), (ushort)co[i]);
        }
        return m;
    }

    private static void CheckMoons(JsonElement t, EclMemory m, List<KrynnMoonIcon> icons, int k, List<string> bad)
    {
        var ph = Ints(t, "phasesAfter");
        var co = Ints(t, "countersAfter");
        var want = t.GetProperty("icons").EnumerateArray()
            .Select(a => new KrynnMoonIcon(a[2].GetInt32(), a[4].GetInt32())).ToList();
        for (int i = 0; i < 3; i++)
        {
            if (CokMoons.Phase(m, i + 1) != ph[i] || CokMoons.Counter(m, i + 1) != co[i])
                bad.Add($"{k}: moon {i + 1} phase {CokMoons.Phase(m, i + 1)}/{ph[i]} counter {CokMoons.Counter(m, i + 1)}/{co[i]}");
        }
        if (!icons.SequenceEqual(want))
            bad.Add($"{k}: icons [{string.Join(' ', icons)}] want [{string.Join(' ', want)}]");
    }

    [OracleFact]
    public void Midnight_advance_matches_the_program()
    {
        var bad = new List<string>();
        int k = 0;
        foreach (var t in Section("moons"))
        {
            var m = Moons(t);
            CheckMoons(t, m, CokMoons.Midnight(m), k++, bad);
        }
        Assert.True(k >= 40, $"{k} trials");
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(30)));
    }

    [OracleFact]
    public void Clock_carry_matches_the_program()
    {
        var bad = new List<string>();
        int k = 0;
        foreach (var t in Section("clock"))
        {
            var m = Moons(t);
            var c = new EclCharacter(new byte[EclProfiles.Cok12.RecordSize], EclProfiles.Cok12.RecordSize);
            c.SetWord(GameClock.AgeOffset, (ushort)t.GetProperty("age").GetInt32());
            var party = new EclParty();
            party.Members.Add(c);
            ushort[] clock = [.. Ints(t, "clock").Select(v => (ushort)v)];
            var icons = CokMoons.Normalise(clock, party, m);
            var want = Ints(t, "clockAfter");
            if (!clock.Select(v => (int)v).SequenceEqual(want))
                bad.Add($"{k}: clock [{string.Join(' ', clock)}] want [{string.Join(' ', want)}]");
            if (c.Word(GameClock.AgeOffset) != t.GetProperty("ageAfter").GetInt32())
                bad.Add($"{k}: age {c.Word(GameClock.AgeOffset)}");
            CheckMoons(t, m, icons, k++, bad);
        }
        Assert.True(k >= 40, $"{k} trials");
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(30)));
    }

    private static CokCampSpells Spells()
    {
        var kit = CokFight.Kit(CokData.Open()) ?? throw new InvalidOperationException("no CoK fight kit");
        return new CokCampSpells(kit.Spells);
    }

    [CokOracleFact]
    public void Slots_left_match_the_program()
    {
        var spells = Spells();
        var bad = new List<string>();
        int k = 0, compared = 0;
        foreach (var t in Section("slots"))
        {
            var c = new EclCharacter(Convert.FromHexString(t.GetProperty("record").GetString()!), EclProfiles.Cok12.RecordSize);
            int cls = t.GetProperty("class").GetInt32(), level = t.GetProperty("level").GetInt32();
            int al = t.GetProperty("al").GetInt32(), count = t.GetProperty("count").GetInt32();
            var got = spells.SlotsLeft(c, cls, level, out var n);
            k++;
            if (got is null)
                continue;                                                  // the program's unset local (no caller asks)
            compared++;
            if (got != al || (n ?? 0xEE) != count)
                bad.Add($"{k - 1}: class {cls} level {level}: {got}/{n} want {al}/{count}");
        }
        Assert.True(compared >= 400, $"{compared} of {k} compared");
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(30)));
    }

    [CokOracleFact]
    public void Moon_bonus_matches_the_program()
    {
        var spells = Spells();
        var bad = new List<string>();
        int k = 0;
        foreach (var t in Section("bonus"))
        {
            var m = new EclMemory(profile: EclProfiles.Cok12);
            var ph = Ints(t, "phases");
            for (int i = 0; i < 3; i++)
                m.Write((ushort)(CokMoons.PhaseCellBase + 1 + i), (ushort)ph[i]);
            var c = new EclCharacter(Convert.FromHexString(t.GetProperty("record").GetString()!), EclProfiles.Cok12.RecordSize);
            int bonus = spells.MoonBonus(c, m);
            bool any = spells.HasSlots(c, m);
            if (bonus != t.GetProperty("bonus").GetInt32() || any != (t.GetProperty("al").GetInt32() != 0))
                bad.Add($"{k}: bonus {bonus} any {any} want {t.GetProperty("bonus")} al {t.GetProperty("al")}");
            k++;
        }
        Assert.True(k >= 150, $"{k} trials");
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(30)));
    }

    /// <summary>tpov_009a:08d8: Cast is refused while the area word [DS:4B28]+0x1CA ($4BE5) is non-zero; any activity
    /// when status +0x188 is 1 or in play +0x189 is 0 (s222: this used to read PoR's $49E5).</summary>
    [OracleFact]
    public void Refusal_check_matches_the_program()
    {
        var bad = new List<string>();
        int k = 0;
        foreach (var t in Section("check"))
        {
            var m = new EclMemory(profile: EclProfiles.Cok12);
            m.Write(CampSpells.NoMagicCell(m), (ushort)t.GetProperty("area").GetInt32());
            var rec = new byte[EclProfiles.Cok12.RecordSize];
            rec[0x188] = (byte)t.GetProperty("status").GetInt32();
            rec[0x189] = (byte)t.GetProperty("inPlay").GetInt32();
            var c = new EclCharacter(rec, EclProfiles.Cok12.RecordSize);
            var r = CampSpells.Check((CampActivity)t.GetProperty("activity").GetInt32(), c, m);
            bool ok = t.GetProperty("al").GetInt32() == 1;
            if ((r == CampRefusal.None) != ok || (t.GetProperty("line").GetInt32() == 1) == ok)
                bad.Add($"{k}: activity {t.GetProperty("activity")} area {t.GetProperty("area")} -> {r}, program al {(ok ? 1 : 0)}");
            k++;
        }
        Assert.Equal(CampSpells.CotabAntiMagicCell, CampSpells.NoMagicCell(new EclMemory(profile: EclProfiles.Cok12)));
        Assert.True(bad.Count == 0, string.Join("\n", bad.Take(10)));
    }
}
