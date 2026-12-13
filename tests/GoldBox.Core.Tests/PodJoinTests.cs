using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>PoD's join <c>tpov_006e:1ea6</c> against the program (fixture <c>pod/program-v1.10/join.json</c>,
/// <c>tools/scripts/pod_join_oracle.py</c>: 400 made-up parties of 0..9 members).</summary>
public class PodJoinTests
{
    private static readonly string? Fixture = PodFixtures.Program("join.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (Fixture is null)
                Skip = "needs the private fixture pod/program-v1.10/join.json";
        }
    }

    [OracleFact]
    public void Pod_join_tpov_006e_1ea6_matches_the_program()
    {
        var path = Fixture!;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var party = new EclParty();
            foreach (var s in k.GetProperty("slots").EnumerateArray())
            {
                var m = new EclCharacter(new byte[0x1FE], 0x1FE);
                m[PodJoin.IconSlot] = (byte)s.GetInt32();
                party.Members.Add(m);
            }
            var c = new EclCharacter(new byte[0x1FE], 0x1FE);
            c[PodJoin.Npc] = (byte)k.GetProperty("npc").GetInt32();
            var globals = new byte[0x400];
            globals[PodJoin.PartySizeGlobal] = (byte)k.GetProperty("global").GetInt32();
            int recalcs = 0;
            PodJoin.Join(party, c, globals, _ => recalcs++);
            var after = k.GetProperty("after").EnumerateArray().Select(x => x.GetInt32()).ToList();
            Assert.Equal(after, party.Members.Select(m => (int)m[PodJoin.IconSlot]).ToList());
            Assert.Equal(k.GetProperty("order").GetArrayLength(), party.Members.Count);
            Assert.Equal(k.GetProperty("current").GetInt32(), party.CurrentIndex);
            Assert.Equal(k.GetProperty("globalAfter").GetInt32(), globals[PodJoin.PartySizeGlobal]);
            Assert.Equal(k.GetProperty("classRecalc").GetInt32(), recalcs);
        }
        Assert.Equal(400, n);
    }
}

/// <summary>The private PoD fixtures' paths (null when absent).</summary>
internal static class PodFixtures
{
    public static string? Find(params string[] parts)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine([d.FullName, "tests", "fixtures-private", "pod", .. parts]);
            if (File.Exists(p) || Directory.Exists(p))
                return p;
        }
        return null;
    }

    public static string? Program(string name) => Find("program-v1.10", name);
}
