using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's Ready / unready CoK <c>tpov_00a8:1ea7</c> with its item handler CoK <c>tpov_00a8:1d96</c> (<see cref="CokItems"/>)
/// against the program under unicorn (tools/scripts/cok_ready_oracle.py; private fixture
/// tests/fixtures-private/cok/program-v1.2/ready.json, 600 random cases and a sweep of the 128 ITEMS types): the record after (but for the pointers), each
/// item's readied byte, the messages, the item named, and the handler's calls (item effect, Strength, effect 0x17).
/// </summary>
public class CokItemsProgramTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "ready.json");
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
                Skip = "needs the private fixture tests/fixtures-private/cok/program-v1.2/ready.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private sealed class Calls(List<string> log, List<byte[]> items) : ICokItemsCalls
    {
        public void ItemEffect(EclCharacter c, byte[] item, byte id, bool removed)
        {
            log.Add($"effect,{id},{items.IndexOf(item)},{(removed ? 1 : 0)},1");
        }
        public void Strength(EclCharacter c) => log.Add("strength,0");
        public void RemoveEffect(EclCharacter c, byte id) => log.Add($"remove,{id}");
    }

    /// <summary>CoK <c>tpov_00a8:1ea7</c> / <c>:1d96</c>: every case equals the program.</summary>
    [OracleFact]
    public void Cok_ready_and_item_handler_match_the_program()
    {
        var itemsFile = Directory.EnumerateFiles(CokData.Dir!, "*", SearchOption.TopDirectoryOnly)
            .FirstOrDefault(f => string.Equals(Path.GetFileName(f), "ITEMS", StringComparison.OrdinalIgnoreCase));
        if (itemsFile is null)
            throw new InvalidOperationException("ITEMS file not found in CokData.Dir");
        var bytes = File.ReadAllBytes(itemsFile);
        byte Table(int t, int k) => bytes[2 + t * 16 + k];

        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string tag = $"case {n}";
            var rec = Convert.FromHexString(c.GetProperty("record").GetString()!);
            var ch = new EclCharacter(rec, 0x199, CreatureLayout.Cok);
            var items = c.GetProperty("items").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)).ToList();
            ch.Items.AddRange(items);
            var eq = c.GetProperty("equipment").EnumerateArray().Select(x => x.GetInt32() is var j and >= 0 ? items[j] : null)
                .ToArray();
            var item = items[c.GetProperty("pick").GetInt32()];
            var log = new List<string>();
            var calls = new Calls(log, items);
            var res = CokItems.Ready(ch, item, eq, Table, (byte)c.GetProperty("mode").GetInt32(),
                (readied, it) => CokItems.Handler(ch, readied, it, calls));
            var shown = new List<string>();
            if (res.Message == CokItems.Message.AlreadyUsing)
                shown.Add($"name,{items.IndexOf(res.InTheWay!)}");
            shown.AddRange(log);
            if (res.Message != CokItems.Message.None)
                shown.Add("box," + res.Message switch
                {
                    CokItems.Message.Cursed => "It's Cursed",
                    CokItems.Message.WrongClass => "Wrong Class",
                    CokItems.Message.AlreadyUsing => "already using ",
                    CokItems.Message.HandsFull => "Your hands are full!",
                    CokItems.Message.WrongOrder => "Wrong Magical Order",
                    CokItems.Message.KenderOnly => "Usable Only By Kender",
                    _ => ""
                });
            var want = c.GetProperty("calls").EnumerateArray()
                .Select(a => string.Join(",", a.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString()! : x.GetRawText())))
                .ToList();
            Assert.True(want.SequenceEqual(shown), $"{tag}: want [{string.Join("; ", want)}] got [{string.Join("; ", shown)}]");
            var ready = c.GetProperty("readied_after").EnumerateArray().Select(x => x.GetInt32()).ToList();
            for (int i = 0; i < items.Count; i++)
                Assert.True(ready[i] == items[i][0x34], $"{tag}: item {i} readied");
            var after = Convert.FromHexString(c.GetProperty("record_after").GetString()!);
            for (int k = 0; k < 0x199; k++)
                if (k < 0x147 || k >= 0x147 + 13 * 4)
                    Assert.True(after[k] == ch.Record[k], $"{tag}: record byte {k:X}");
            n++;
        }
        Assert.Equal(728, n);
    }

    /// <summary>The handler's calls on a CoK engine (<see cref="CokItemCalls"/>): kind 0x80 readied adds the item's power
    /// (+0x3D) through handler 120 <c>tpov_0065:3888</c> and unreadied removes it; kind 3 runs the Strength
    /// recalculation <c>tpov_00db:1743</c>(0) as <see cref="CokAbilities.Recalculate"/> does.</summary>
    [Fact]
    public void Item_calls_run_the_item_power_and_the_strength_recalculation()
    {
        var fx = new EffectHandlers(_ => 0) { Cok = true, Cotab = true, CotabClassLevels = [10, 15, 10, 10, 11, 12, 11, 10] };
        var calls = new CokItemCalls(fx, m => Assert.Fail(m));
        var c = new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok);
        var item = new byte[0x3F];
        item[0x3E] = 0x80;
        item[0x3D] = 0x2A;
        CokItems.Handler(c, true, item, calls);
        Assert.NotNull(EffectHandlers.FindEffect(c, 0x2A));
        CokItems.Handler(c, false, item, calls);
        Assert.Null(EffectHandlers.FindEffect(c, 0x2A));

        c[CreatureField.AbilitiesPermanent] = 12;
        var gauntlets = new byte[0x3F];
        gauntlets[0x3E] = 0x03;
        gauntlets[0x34] = 1;
        c.Items.Add(gauntlets);
        var want = new EclCharacter((byte[])c.Record.Clone(), 0x199, CreatureLayout.Cok);
        want.Items.Add(gauntlets);
        CokAbilities.Recalculate(0, want, fx.CotabClassLevels, fx);
        CokItems.Handler(c, true, gauntlets, calls);
        Assert.Equal(want.Record, c.Record);
    }
}
