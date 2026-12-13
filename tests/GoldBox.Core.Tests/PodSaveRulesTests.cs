using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Data.Module.Pod;

namespace GoldBox.Core.Tests;

/// <summary>PoD's save rules beside the codec (<see cref="PodSaveRules"/>): the room test PoD <c>tpov_006e:2823</c>
/// against the program (fixture <c>pod/program-v1.10/save_room.json</c>, <c>tools/scripts/pod_save_room_oracle.py</c>:
/// 300 made-up parties) and the roster names of PoD <c>tpov_006e:09f2</c>.</summary>
public class PodSaveRulesTests
{
    private static readonly string? Fixture = PodFixtures.Program("save_room.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (Fixture is null)
                Skip = "needs the private fixture pod/program-v1.10/save_room.json";
        }
    }

    [OracleFact]
    public void Pod_room_test_tpov_006e_2823_matches_the_program()
    {
        var path = Fixture!;
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        int n = 0;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var party = k.GetProperty("members").EnumerateArray().Select(m =>
            {
                var c = new EclCharacter(new byte[0x1FE], 0x1FE);
                for (int i = 0; i < m[0].GetInt32(); i++)
                    c.Items.Add(new byte[0x3F]);
                for (int i = 0; i < m[1].GetInt32(); i++)
                    c.Effects.Add(new byte[9]);
                return c;
            }).ToList();
            Assert.Equal(k.GetProperty("room").GetInt32(), PodSaveRules.RoomNeeded(party));
        }
        Assert.Equal(300, n);
    }

    [Fact]
    public void Pod_roster_erase_tpov_006e_09f2_names_pc_thg_efx()
    {
        Assert.Equal(["GUYDEVAL.pc", "GUYDEVAL.thg", "GUYDEVAL.efx"], PodSaveRules.RosterErased("Guy de Valois"));
    }
}
