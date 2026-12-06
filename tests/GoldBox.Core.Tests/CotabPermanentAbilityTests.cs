using System.Text.Json;
using GoldBox.Core.Tests.Support;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// Which of the program's routines write a Curse record's ability bytes, and whether the permanent byte goes with the
/// current one (docs/re/cotab-character-format.md "Ability writes"): read off the records the unicorn oracles left
/// (the private fixtures <c>handlers-oracle.json</c>, <c>spells-oracle.json</c>, <c>venue-oracle.json</c>,
/// <c>modify-oracle.json</c>, <c>chargen-oracle.json</c>). The port is compared with the same records by the oracle
/// tests of each routine (<c>CotabHandlerTableTests</c>, <c>CotabSpell*ProgramTests</c>, <c>CotabVenueProgramTests</c>…);
/// this test pins the table itself: the pairs are permanent 0x10 + 2i / current 0x11 + 2i, exceptional Strength
/// current 0x1C / permanent 0x1D.
/// </summary>
public class CotabPermanentAbilityTests
{
    private static string? Fixture(string name) => CotabData.Fixtures is { } d ? Path.Combine(d, name) : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (Fixture("handlers-oracle.json") is not { } f || !File.Exists(f))
                Skip = "needs the private fixtures cotab/*-oracle.json";
        }
    }

    private static bool Permanent(int offset) => offset is 0x10 or 0x12 or 0x14 or 0x16 or 0x18 or 0x1A or 0x1D;

    /// <summary>The ability bytes (0x10..0x1D) a case changed: (routine key, offset) → count.</summary>
    private static SortedDictionary<(string Key, int Offset), int> Changes(string file)
    {
        var seen = new SortedDictionary<(string, int), int>();
        using var doc = JsonDocument.Parse(File.ReadAllText(Fixture(file)!));
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            if (!k.TryGetProperty("result", out var res) || res.ValueKind != JsonValueKind.Object
                || !res.TryGetProperty("after", out var after) || !k.TryGetProperty("creatures", out var before))
                continue;
            string key = k.GetProperty("kind").GetString() + " " + (k.TryGetProperty("id", out var id) ? id.ToString() : k.TryGetProperty("spell", out var sp) ? sp.ToString() : "");
            int n = Math.Min(before.GetArrayLength(), after.GetArrayLength());
            for (int i = 0; i < n; i++)
            {
                byte[] was = Convert.FromHexString(before[i].GetProperty("record").GetString()!);
                foreach (var e in after[i].GetProperty("record").EnumerateArray()) // the changed bytes: [offset, value]
                {
                    int o = e[0].GetInt32();
                    if (o is >= 0x10 and <= 0x1D && was[o] != e[1].GetInt32())
                        seen[(key.Trim(), o)] = seen.GetValueOrDefault((key.Trim(), o)) + 1;
                }
            }
        }
        return seen;
    }

    [OracleFact]
    public void Effect_handlers_write_current_ability_bytes_only()
    {
        var seen = Changes("handlers-oracle.json");
        // 0x22 disease (through 0x2B), 0x2B Strength − 1, 0x44 Feeblemind (Intelligence and Wisdom 7): current bytes
        Assert.Equal(["handler 34", "handler 43", "handler 68"], seen.Keys.Select(x => x.Key).Distinct().Order());
        Assert.DoesNotContain(seen.Keys, x => Permanent(x.Offset));
    }

    [OracleFact]
    public void Spell_routines_write_the_permanent_byte_only_in_raise_dead()
    {
        var seen = Changes("spells-oracle.json");
        Assert.NotEmpty(seen);
        var permanent = seen.Keys.Where(x => Permanent(x.Offset)).ToList();
        Assert.Equal([("highroutine 75", 0x18)], permanent);           // Raise Dead: permanent Constitution − 1
        Assert.Contains(("highroutine 75", 0x19), seen.Keys);          // and the current one rebuilt from it
        Assert.Contains(seen.Keys, x => x.Key == "abil 0");            // the recalculation tpov_00e3:18d9: current bytes
    }

    [OracleFact]
    public void The_temple_writes_current_bytes_and_modify_and_creation_write_both()
    {
        using (var doc = JsonDocument.Parse(File.ReadAllText(Fixture("venue-oracle.json")!)))
        {
            int raised = 0;
            foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
            {
                if (!k.TryGetProperty("record", out var b) || !k.TryGetProperty("out", out var o) || !o.TryGetProperty("record", out var a))
                    continue;
                byte[] was = Convert.FromHexString(b.GetString()!), now = Convert.FromHexString(a.GetString()!);
                for (int i = 0x10; i <= 0x1D; i++)
                    if (Permanent(i))
                        Assert.Equal(was[i], now[i]);                  // the program's Raise Dead too (the s105 bug, fixed in Core)
                if (was[0x19] != now[0x19] && k.GetProperty("entry").ToString() == "7")
                    raised++;
            }
            Assert.True(raised > 0);
        }
        using (var doc = JsonDocument.Parse(File.ReadAllText(Fixture("modify-oracle.json")!)))
        {
            int changed = 0;
            foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
            {
                byte[] was = Convert.FromHexString(k.GetProperty("before").GetString()!), now = Convert.FromHexString(k.GetProperty("after").GetString()!);
                for (int i = 0; i < 6; i++)
                {
                    Assert.Equal(was[0x10 + 2 * i] != now[0x10 + 2 * i], was[0x11 + 2 * i] != now[0x11 + 2 * i]);
                    if (was[0x10 + 2 * i] != now[0x10 + 2 * i])
                        changed++;
                }
                Assert.Equal(was[0x1C] != now[0x1C], was[0x1D] != now[0x1D]);
            }
            Assert.True(changed > 0);
        }
        using (var doc = JsonDocument.Parse(File.ReadAllText(Fixture("chargen-oracle.json")!)))
        {
            int made = 0;
            foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
            {
                if (!k.TryGetProperty("record", out var rec))
                    continue;
                byte[] r = Convert.FromHexString(rec.GetString()!);
                for (int i = 0; i < 6; i++)
                    Assert.Equal(r[0x10 + 2 * i], r[0x11 + 2 * i]);
                Assert.Equal(r[0x1C], r[0x1D]);
                made++;
            }
            Assert.True(made > 500);
        }
    }
}
