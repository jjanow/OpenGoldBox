using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Strength raise <c>tpov_00db:1592</c> with its code <c>tpov_00db:151a</c> run inside it, against the program:
/// tools/scripts/cok_strength_oracle.py calls the routine on a grid of record Strength (+0x10), exceptional (+0x1D)
/// and spell Strength/exceptional (fixture cok/program-v1.2/strength.json, 1600 cases). The answer must match
/// <c>FightSpells.CotabRaises</c>, and the out byte, written only on a raise, <see cref="EffectHandlers.StrengthCode"/>.
/// </summary>
public class CokStrengthProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("strength.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/strength.json";
        }
    }

    [OracleFact]
    public void Raise_and_code_match_tpov_00db_1592()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var fails = new List<string>();
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var v = k.EnumerateArray().Select(x => x.GetInt32()).ToArray();
            var rec = new byte[0x199];
            rec[0x10] = (byte)v[0];
            rec[0x1D] = (byte)v[1];
            var c = new EclCharacter(rec, 0x199, CreatureLayout.Cok);
            byte str = (byte)v[2], exc = (byte)v[3];
            bool raises = FightSpells.CotabRaises(c, str, exc);
            int outByte = raises ? EffectHandlers.StrengthCode(str, exc) : 0xEE;
            if ((raises ? 1 : 0) != v[4] || outByte != v[5])
                fails.Add($"rec {v[0]}/{v[1]} spell {v[2]}/{v[3]}: program {v[4]}/{v[5]}, Core {(raises ? 1 : 0)}/{outByte}");
            n++;
        }
        Assert.Equal(1600, n);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }
}
