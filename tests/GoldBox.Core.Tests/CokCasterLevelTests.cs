using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// <see cref="FightSpells.CokCasterLevel"/> against CoK v1.2's casting level <c>tpov_00e6:29fe</c> under emulation
/// (<c>tools/scripts/cok_caster_oracle.py</c> → private fixture <c>cok/program-v1.2/caster_level.json</c>, 800 made-up
/// current characters, casting classes 0..4, the item word and the robe's moon phase).
/// </summary>
public class CokCasterLevelTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "caster_level.json");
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
                Skip = "needs the private fixture cok/program-v1.2/caster_level.json";
        }
    }

    [OracleFact]
    public void Casting_level_matches_tpov_00e6_29fe()
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(File_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var rec = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var c = new EclCharacter(rec, 0x199);
            var memory = new EclMemory(profile: EclProfiles.Cok12);
            ushort phase = (ushort)k.GetProperty("phase").GetInt32();
            memory.Write((ushort)(CokMoons.PhaseCellBase + rec[CokMoons.RobeOffset]), phase);
            byte got = FightSpells.CokCasterLevel(c, (byte)k.GetProperty("class").GetInt32(),
                (k.GetProperty("item").GetInt32() & 0xFF) != 0, memory);
            int want = k.GetProperty("level").GetInt32();
            if (got != want)
                fails.Add($"case {n}: {got} want {want}");
            n++;
        }
        Assert.True(n >= 800, $"{n} cases");
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    [Fact]
    public void Fight_spells_on_CoK_use_the_CoK_casting_level()
    {
        // A knight of level 10 casting a cleric spell (class 0): 10 − 8 = 2 against cleric 0 → 2, where Curse's routine
        // would read PoR's level bytes.
        var rec = new byte[0x199];
        rec[0x100] = 10;
        Assert.Equal(2, FightSpells.CokCasterLevel(new EclCharacter(rec, 0x199), 0, false, null));
        Assert.Equal(6, FightSpells.CokCasterLevel(new EclCharacter(rec, 0x199), 0, true, null));
        Assert.Equal(12, FightSpells.CokCasterLevel(new EclCharacter(rec, 0x199), 4, true, null));
    }
}
