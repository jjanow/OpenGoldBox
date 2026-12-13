using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's Ready / unready PoD <c>tpov_00aa:1845</c> with its item handler PoD <c>tpov_00aa:1675</c> (<see cref="PodReady"/>)
/// against the program under unicorn (tools/scripts/pod_ready_oracle.py; private fixture
/// tests/fixtures-private/pod/program-v1.10/pod_ready.json, 900 cases): the record after (but for the pointers), each
/// item's readied byte, the messages, the item named, and the handler's calls (item effect, Strength, effect 0x17).
/// </summary>
public class PodReadyProgramTests
{
    private static readonly string? FixturePath = PodFixture.Find("program-v1.10", "pod_ready.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (FixturePath is null)
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/pod_ready.json";
            else if (!Support.PodData.Present)
                Skip = Support.PodData.SkipReason;
        }
    }

    private sealed class Calls(List<string> log, List<byte[]> items) : IPodItemHandlerCalls
    {
        public bool Ae80;
        public void ItemEffect(byte[] record, byte[] item, bool removed)
        {
            Ae80 = true;
            log.Add($"effect,{item[0x3D]},{items.IndexOf(item)},{(removed ? 1 : 0)}");
        }
        public void Strength(EclCharacter c) => log.Add("strength,0");
        public void RemoveEffect(EclCharacter c, byte id) => log.Add($"remove,{id}");
    }

    /// <summary>PoD <c>tpov_00aa:1845</c> / <c>:1675</c>: every case equals the program.</summary>
    [OracleFact]
    public void Pod_ready_and_item_handler_match_the_program()
    {
        var recalc = GoldBox.Data.Pod.PodProgram.RecalcFor(Support.PodData.Dir!)!;
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string tag = $"case {n}";
            var rec = Convert.FromHexString(c.GetProperty("record").GetString()!);
            var ch = new EclCharacter(rec, 0x1FE, CreatureLayout.Pod);
            var items = c.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            ch.Items.AddRange(items);
            var eq = c.GetProperty("equipment").EnumerateArray().Select(x => x.GetInt32() is var j and >= 0 ? items[j] : null)
                .ToArray();
            var item = items[c.GetProperty("pick").GetInt32()];
            var log = new List<string>();
            var calls = new Calls(log, items);
            var res = PodReady.Ready(ch, item, eq, (t, k) => recalc.D(PodRecalc.ItemTable + t * 16 + k),
                (byte)c.GetProperty("mode").GetInt32(), (readied, it) => PodReady.Handler(ch, readied, it, recalc.D, calls));
            var shown = new List<string>();
            if (res.Message == PodReady.Message.AlreadyUsing)
                shown.Add($"name,{items.IndexOf(res.InTheWay!)}");
            shown.AddRange(log);
            if (res.Message != PodReady.Message.None)
                shown.Add("box," + res.Message switch
                {
                    PodReady.Message.Cursed => "It's Cursed!",
                    PodReady.Message.WrongClass => "Wrong Class",
                    PodReady.Message.AlreadyUsing => "already using ",
                    _ => "Your hands are full!",
                });
            var want = c.GetProperty("calls").EnumerateArray()
                .Select(a => string.Join(",", a.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText())))
                .ToList();
            Assert.True(want.SequenceEqual(shown), $"{tag}: want [{string.Join("; ", want)}] got [{string.Join("; ", shown)}]");
            var after = Convert.FromHexString(c.GetProperty("record_after").GetString()!);
            for (int k = 0; k < 0x1FE; k++)
                if (k is < 0x1A7 or > 0x1DE)
                    Assert.True(after[k] == ch.Record[k], $"{tag}: record +0x{k:X} want {after[k]} got {ch.Record[k]}");
            var ready = c.GetProperty("readied_after").EnumerateArray().Select(x => x.GetInt32()).ToList();
            for (int i = 0; i < items.Count; i++)
                Assert.True(ready[i] == items[i][0x34], $"{tag}: item {i} readied");
            Assert.True((c.GetProperty("ae80").GetInt32() == 1) == calls.Ae80, $"{tag}: DS:AE80");
            n++;
        }
        Assert.Equal(900, n);
    }
}
