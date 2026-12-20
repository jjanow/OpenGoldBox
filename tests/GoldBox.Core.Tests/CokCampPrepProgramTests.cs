using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's camp sort <c>tpov_009a:0fb2</c> (<see cref="CampSpells.Sort"/>) and preparation time <c>tpov_009a:0032</c>
/// (<see cref="CampSpells.PrepMinutes"/>, no items) on the CoK layout against the program
/// (tools/scripts/cok_campprep_oracle.py, fixture cok/program-v1.2/campprep.json).
/// </summary>
public class CokCampPrepProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "campprep.json");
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
                Skip = "needs the private fixture cok/program-v1.2/campprep.json";
            else if (CokData.Open() is null)
                Skip = "needs GOLDBOX_COK_DIR";
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);

    private static EclCharacter Record(string memorised)
    {
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        var m = Convert.FromHexString(memorised);
        for (int i = 0; i < m.Length; i++)
            c[0x1E + i] = m[i];
        return c;
    }

    [OracleFact]
    public void Sort_matches_tpov_009a_0fb2()
    {
        int n = 0;
        foreach (var t in Root.Value.GetProperty("sort").EnumerateArray())
        {
            var c = Record(t[0].GetString()!);
            CampSpells.Sort(c);
            var got = new byte[58];
            for (int i = 0; i < 58; i++)
                got[i] = c[0x1E + i];
            Assert.Equal(t[1].GetString(), Convert.ToHexString(got).ToLowerInvariant());
            n++;
        }
        Assert.Equal(300, n);
    }

    [OracleFact]
    public void PrepMinutes_matches_tpov_009a_0032()
    {
        var kit = CokFight.Kit(CokData.Open()) ?? throw new InvalidOperationException("no CoK fight kit");
        var spells = new CampSpells(kit.Spells, _ => false);
        int n = 0;
        foreach (var t in Root.Value.GetProperty("prep").EnumerateArray())
        {
            var c = Record(t[0].GetString()!);
            Assert.True(spells.PrepMinutes(c) == t[1].GetInt32(), $"case {n}: {t[0]}");
            Assert.Equal(t[2].GetInt32(), c[0x58]);
            n++;
        }
        Assert.Equal(300, n);
    }
}
