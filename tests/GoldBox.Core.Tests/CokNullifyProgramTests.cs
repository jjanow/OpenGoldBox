using System.Text.Json;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's <c>tpov_0065:009b</c> (cancel the pending effect) against the program: tools/scripts/cok_nullify_oracle.py
/// calls it on an id × pending-effect grid with DS:6B2E..6B31 preset (fixture cok/program-v1.2/nullify.json, 81
/// cases). DS:6B2F (pending effect) and DS:6B30 (damage) become 0 exactly when
/// <see cref="EffectHandlers.NullifyClears"/> says so; the neighbours DS:6B2E and DS:6B31 stay.
/// </summary>
public class CokNullifyProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("nullify.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/nullify.json";
        }
    }

    [OracleFact]
    public void Nullify_matches_tpov_0065_009b()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            byte id = (byte)k[0].GetInt32(), pending = (byte)k[1].GetInt32();
            int[] after = k[2].EnumerateArray().Select(x => x.GetInt32()).ToArray();
            bool clears = EffectHandlers.NullifyClears(id, pending);
            int[] core = [0xA5, clears ? 0 : pending, clears ? 0 : 0x5A, 0xC3];
            Assert.True(core.SequenceEqual(after), $"id {id} pending {pending}: program [{string.Join(",", after)}], Core [{string.Join(",", core)}]");
            n++;
        }
        Assert.Equal(81, n);
    }
}
