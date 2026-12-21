using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's NPC treasure share <c>tpov_0047:1618</c> (Curse <c>tpov_0045:150e</c>; the shared port
/// <see cref="FightRules.NpcTreasureShare"/> on <see cref="CreatureLayout.Cok"/>: NPC byte 0xE7, share 0xE8, status 0x188)
/// against the program under unicorn (tools/scripts/cok_npcshare_oracle.py; private fixture
/// tests/fixtures-private/cok/program-v1.2/npcshare.json, 400 parties): the pool's seven dwords after and whether the
/// share's window opens (a coin was taken).
/// </summary>
public class CokNpcShareProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "npcshare.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/npcshare.json";
        }
    }

    [OracleFact]
    public void Cok_npc_share_matches_the_program()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0, took = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var party = c.GetProperty("party").EnumerateArray().Select(m =>
            {
                var rec = new byte[0x199];
                rec[0xE7] = (byte)m[0].GetInt32();
                rec[0xE8] = (byte)m[1].GetInt32();
                rec[0x188] = (byte)m[2].GetInt32();
                return new EclCharacter(rec, 0x199, CreatureLayout.Cok);
            }).ToList();
            var pool = c.GetProperty("pool").EnumerateArray().Select(v => v.GetUInt32()).ToArray();
            var named = FightRules.NpcTreasureShare(party, pool);
            Assert.Equal(c.GetProperty("pool_after").EnumerateArray().Select(v => v.GetUInt32()), pool);
            bool windowed = c.GetProperty("took").GetBoolean();
            // The window names the okay NPCs with a share; none is named (no window) when no coin was taken.
            if (!windowed)
                Assert.Empty(named);
            else
                Assert.Equal(party.Count(p => p.Record[0xE7] > 0x7F && p.Record[0x188] == 0 && p.Record[0xE8] > 0), named.Count);
            took += windowed ? 1 : 0;
            n++;
        }
        Assert.Equal(400, n);
        Assert.InRange(took, 50, 350);
    }
}
