using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's item use PoD <c>tpov_00aa:1e0a</c> (<see cref="PodUse"/>) against the program under unicorn
/// (tools/scripts/pod_use_oracle.py; private fixture tests/fixtures-private/pod/program-v1.10/pod_use.json, 800 cases):
/// the calls in order (scroll test, spell list, message, name, cast, dice, after-cast, spend, removal), done, the item
/// after and DS:AE61.
/// </summary>
public class PodUseProgramTests
{
    private static readonly string? FixturePath = PodFixture.Find("program-v1.10", "pod_use.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_use.json";
            else if (!Support.PodData.Present)
                Skip = Support.PodData.SkipReason;
        }
    }

    private sealed class Calls(JsonElement c, List<string> log) : IPodUseCalls
    {
        private int I(string k) => c.GetProperty(k).GetInt32();
        public bool IsScroll(byte[] item) { log.Add("scroll"); return I("scroll") != 0; }
        public byte PickScrollSpell(byte[] item) { log.Add("pick,2,1,true"); return (byte)I("pick"); }
        public void FightRedraw() => log.Add("redraw");
        public void ItemMessage(EclCharacter user, byte[] item, bool inFight)
        {
            log.Add("msg,10,0");
            if (inFight)
                log.Add("draw,0,23,10,0");
            log.Add(inFight ? "name,5,23,0,1" : "name,1,22,0,1");
            log.Add("d1a");
            log.Add("89");
        }
        public bool Cast(byte spell, byte ai) { log.Add($"cast,{spell},{ai},0"); return I("cast") != 0; }
        public byte D100() { log.Add("dice,1,100"); return (byte)I("roll"); }
        public void Oops(EclCharacter user) => log.Add("msg,oops");
        public bool FightAfterCast(EclCharacter user) { log.Add("after"); return I("after") != 0; }
        public void SpendScroll(EclCharacter user, byte[] item, byte spell) => log.Add($"spend,{spell}");
        public void RemoveItem(EclCharacter user, byte[] item) => log.Add("remove");
    }

    /// <summary>PoD <c>tpov_00aa:1e0a</c>: every case equals the program.</summary>
    [OracleFact]
    public void Pod_item_use_matches_the_program()
    {
        var recalc = GoldBox.Data.Pod.PodProgram.RecalcFor(Support.PodData.Dir!)!;
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string tag = $"case {n}";
            var ch = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x1FE, CreatureLayout.Pod);
            var item = Convert.FromHexString(c.GetProperty("item").GetString()!);
            var log = new List<string>();
            bool done = PodUse.Use(ch, item, c.GetProperty("done").GetInt32() != 0, (byte)c.GetProperty("mode").GetInt32(),
                recalc.D, new Calls(c, log), out bool flag);
            var want = c.GetProperty("calls").EnumerateArray().Select(a =>
            {
                var parts = a.EnumerateArray().Select(x => x.ValueKind switch
                {
                    JsonValueKind.String => x.GetString(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    _ => x.GetRawText(),
                }).ToList();
                // the "oops" line: DS:9D93 + 1, 1
                return parts[0] == "msg" && parts[^1] == "1" && parts[^2] != "10" ? "msg,oops" : string.Join(",", parts);
            }).ToList();
            Assert.True(want.SequenceEqual(log), $"{tag}: want [{string.Join("; ", want)}] got [{string.Join("; ", log)}]");
            Assert.True(c.GetProperty("done_after").GetInt32() == (done ? 1 : 0), $"{tag}: done");
            Assert.Equal(c.GetProperty("item_after").GetString(), Convert.ToHexString(item).ToLowerInvariant());
            Assert.True((c.GetProperty("ae61").GetInt32() != 0) == flag, $"{tag}: DS:AE61");
            n++;
        }
        Assert.Equal(800, n);
    }
}
