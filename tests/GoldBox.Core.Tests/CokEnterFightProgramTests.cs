using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>CoK's entry into the fight <c>tpov_00db:22b7</c>(creature, hit points, text) with its placement
/// <c>tpov_0116:10f3</c> against the program on made-up combat maps (tools/scripts/cok_enterfight_oracle.py): the
/// answer, the creature's status, in-play and hit-point bytes, the slot table afterwards and the message.</summary>
public class CokEnterFightProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("enterfight.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/enterfight.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();

    /// <summary>An icon size past the cell table's eight sizes (a random byte no record holds): the program's probe
    /// reads past DS's table; a machine artifact (rule (b)), skipped as in CokDimensionDoorProgramTests.</summary>
    private static bool PastTable(JsonElement c)
    {
        var sizes = Ints(c.GetProperty("sizes"));
        return (sizes[c.GetProperty("who").GetInt32()] & 0x7F) > 7;
    }

    private static readonly Dictionary<string, string> Keys = new()
    {
        ["gates in"] = CokD5Texts.GatesIn,
        ["goes mad!"] = CokEffectTexts.GoesMad,
        ["takes a new form"] = CokEffectTexts.NewForm,
    };

    [OracleFact]
    public void Enter_fight_22b7_matches_the_program()
    {
        int n = 0, refused = 0, outside = 0;
        var fails = new List<string>();
        foreach (var c in Root.Value.GetProperty("cases").EnumerateArray())
        {
            if (PastTable(c))
                continue;
            var places = c.GetProperty("places").EnumerateArray().Select(Ints).ToList();
            var sizes = Ints(c.GetProperty("sizes"));
            int who = c.GetProperty("who").GetInt32();
            var before = Ints(c.GetProperty("before"));
            bool inFight = c.GetProperty("mode").GetInt32() == 5;
            var recs = places.Select(_ => new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok)).ToArray();
            var map = new CombatMap(Kit.Value.Tables) { Cok = true };
            Convert.FromHexString(c.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
            for (int i = 0; i < places.Count; i++)
            {
                recs[i][CreatureField.Size] = (byte)sizes[i];
                map.SetSlotCreature(i + 1, recs[i]);
                map.SetSlotPosition(i + 1, places[i][0], places[i][1]);
                map.SetSlotSize(i + 1, places[i][2]);
            }
            map.SlotCount = places.Count + 1;
            map.Rebuild();
            var r = recs[who];
            var rb = r.Record;
            rb[0x188] = (byte)before[0];
            rb[0x189] = (byte)before[1];
            rb[0x197] = (byte)before[2];
            var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, InCombat = inFight, Geometry = map, List = () => recs };
            var events = new List<string>();
            fx.Event += (w, ev) => events.Add($"{Array.IndexOf(recs, w)} {ev} {fx.EffectText}");

            bool answer = fx.CokEnterFight(r, (byte)c.GetProperty("hp").GetInt32(), Keys[c.GetProperty("text").GetString()!]);

            var o = c.GetProperty("out");
            var msgs = o.GetProperty("calls").EnumerateArray().Where(x => x[0].GetString() == "message")
                .Select(x => $"{x[1].GetInt32()} {EffectEvent.EffectGained} {Keys[x[2].GetString()!]}").ToList();
            var got = $"{(answer ? 1 : 0)} [{rb[0x188]},{rb[0x189]},{rb[0x197]}] " +
                string.Join(" ", Enumerable.Range(1, places.Count).Select(k =>
                    $"{map.SlotPosition(k).X & 0xFF},{map.SlotPosition(k).Y & 0xFF},{map.SlotSize(k)}")) + " " + string.Join("|", events);
            var want = $"{o.GetProperty("answer").GetInt32()} [{string.Join(",", Ints(o.GetProperty("after")))}] " +
                string.Join(" ", o.GetProperty("slots").EnumerateArray().Select(s => string.Join(",", Ints(s)))) + " " + string.Join("|", msgs);
            if (got != want)
                fails.Add($"case {n} who {who} fight {inFight}: {got}\n   vs {want}");
            refused += o.GetProperty("answer").GetInt32() == 0 ? 1 : 0;
            outside += inFight ? 0 : 1;
            n++;
        }
        Assert.True(n >= 300 && refused > 10 && outside > 30, $"only {n} cases, {refused} refused, {outside} outside");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(10)));
    }
}
