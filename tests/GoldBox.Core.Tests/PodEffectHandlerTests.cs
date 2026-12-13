using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's effect-handler unit tpov_007c against the program (<c>tools/scripts/pod_handler_oracle.py</c>, private fixture
/// <c>pod/program-v1.10/handlers.json</c>, docs/re/pod-effects.md): the table of the builder tpov_007c:32f6 (PoD), and every ported handler called straight through
/// its table entry on made-up records, its calls out of the unit answered from the program's run.
/// </summary>
public class PodEffectHandlerTests
{
    private const int Rec = 0x1FE;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "handlers.json");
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
                Skip = "needs the private fixture pod/program-v1.10/handlers.json";
        }
    }

    private static JsonElement? root;
    private static JsonElement Root() => root ??= JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;

    [OracleFact]
    public void Table_matches_the_builder_tpov_007c_32f6()
    {
        // PoD tpov_007c:32f6 builds DS:A7E6 + 4·id
        var table = Root().GetProperty("table");
        foreach (var p in table.EnumerateObject())
        {
            int id = int.Parse(p.Name);
            string? want = p.Value.ValueKind == JsonValueKind.Null ? null : p.Value.GetString()!.Replace("tpov_007c:", "");
            string? got = PodEffects.Table.TryGetValue(id, out var g) ? g : null;
            Assert.True(want == got, $"id {id}: want {want}, got {got}");
        }
    }

    /// <summary>Answers the calls out of tpov_007c from the program's log and records the port's calls in the same form.</summary>
    private sealed class Replay(JsonElement[] log, Func<object?, string> name, byte[] found, byte[] item) : IPodEffectCalls
    {
        public readonly List<string> Got = [];
        private int k;

        private int Next(params object?[] args)
        {
            var parts = args.Select(a => a switch
            {
                null => "\"0000:0000\"",
                string s => JsonSerializer.Serialize(s),
                PodText t => JsonSerializer.Serialize(t.ToString()),
                EclCharacter or byte[] => JsonSerializer.Serialize(name(a)),
                _ => Convert.ToInt32(a).ToString(),
            });
            string line = "[" + string.Join(",", parts);
            int ans = k < log.Length && log[k].GetArrayLength() > 1 &&
                      log[k][log[k].GetArrayLength() - 1].ValueKind == JsonValueKind.Number
                ? log[k][log[k].GetArrayLength() - 1].GetInt32()
                : 0;
            Got.Add(line + (args[0] is "delay" or "root:047f:0498" ? "" : "," + ans) + "]");
            k++;
            return ans;
        }

        public byte Dice(byte count, byte sides) => (byte)Next("tpov_00e2:1374", count, sides);
        public byte Dice2(byte count, byte sides) => (byte)Next("tpov_00e2:13bf", count, sides);
        public bool Save(EclCharacter c, byte type, byte modifier) => Next("tpov_00e2:12c9", c, type, modifier) != 0;
        public void RemoveEffect(EclCharacter c, byte id, byte[]? node) => Next("tpov_00e2:0104", c, id, node);
        public void AddEffect(EclCharacter c, byte id, ushort duration, byte param, byte removal) =>
            Next("tpov_00e2:13e5", c, id, duration, param, removal);
        public void AddEffectText(EclCharacter c, byte id, ushort duration, byte param, byte removal, byte a, byte b, PodText text) =>
            Next("tpov_00e2:2039", c, id, duration, param, removal, a, b, text);
        public void Damage(EclCharacter c, ushort damage, byte reduction, byte saved) =>
            Next("tpov_00e2:1d19", c, damage, reduction, saved);
        public void CallHandler(byte id, EclCharacter c, byte[]? node, byte removed) =>
            Next("tpov_00e2:00bd", id, "var", node, removed);
        public bool Heal(EclCharacter c, byte count, byte sides) => Next("tpov_00e2:212c", c, count, sides) != 0;
        public void CombatLine(EclCharacter c, byte a, PodText text) => Next("tpov_00e2:0000", c, a, text);
        public byte[]? FindEffect(EclCharacter c, byte id) => Next("tpov_00ec:27c1", c, id, "stack") != 0 ? found : null;
        public byte[]? FindAmmo(EclCharacter c) => Next("tpov_00ec:330e", c, "stack") != 0 ? item : null;
        public void Recalc(EclCharacter c) => Next("tpov_00ec:0ebf", c);
        public void EndActions(EclCharacter c) => Next("tpov_00ec:2cf6", c);
        public void CountTeams() => Next("tpov_00ec:2a17");
        public void Message(EclCharacter c, PodText text, byte colour, byte row) => Next("tpov_00ec:1b08", c, text, colour, row);
        public void ClearMessages() => Next("tpov_00ec:1bef");
        public void EffectMessage(EclCharacter c, byte flag, PodText text) => Next("tpov_00ec:2601", c, flag, text);
        public void HealedMessage(EclCharacter c) => Next("tpov_00ec:296e", c);
        public void Panel(EclCharacter c) => Next("tpov_00ec:0c95", c);
        public void Status(EclCharacter c, byte isCurrent) => Next("tpov_00ec:0987", c, isCurrent);
        public void ForgetSpell(EclCharacter c, byte spell) => Next("tpov_00ec:186d", c, spell);
        public byte Distance(EclCharacter a, EclCharacter b) => (byte)Next("tpov_00ec:2c22", a, b);
        public byte Side(EclCharacter c) => (byte)Next("tpov_00ec:29f3", c);
        public Func<EclCharacter?>? Picked;
        public EclCharacter? Pick(byte a, byte b, bool intoB16C) =>
            Next("ds:ab3e", a, b, intoB16C ? "ds:b16c" : "stack") != 0 ? Picked!() : null;
        public void IconFlash(byte n) => Next("tpov_00ec:1e6d", n);
        public void Ray(ushort x1, ushort y1, ushort x2, ushort y2, byte a, byte b) =>
            Next("tpov_00ec:1f07", x1, y1, x2, y2, a, b);
        public void RemoveItem(EclCharacter c, byte[] item) => Next("tpov_00ec:18ef", c, item);
        public void AddItem(EclCharacter c, byte[] item) => Next("tpov_00ec:19de", c, Convert.ToHexString(item).ToLowerInvariant());
        public void ReadyItem(byte[] item) => Next("tpov_00aa:1845", item);
        public byte StrengthBonus(EclCharacter c) => (byte)Next("tpov_00ec:1712", c);
        public void Delay() => Next("delay");
        public int LevelXp(EclCharacter c, byte level, byte cls) => Next("tpov_0102:12d1", c, level, cls);
        public void LevelLost(EclCharacter c, byte classByte, byte classes, byte z) =>
            Next("tpov_00aa:36ba", c, classByte, classes, z);
        public void ClassRecalc(EclCharacter c) => Next("tpov_0102:02f5", c);
        public void WindowText(byte a, byte b, byte d, byte e, byte f, byte g, byte h, PodText text) =>
            Next("root:047f:0498", a, b, d, e, f, g, h, text);
        public byte Roll1276(EclCharacter c, byte n) => (byte)Next("tpov_0102:1276", c, n);
        public byte MapX(EclCharacter c) => (byte)Next("tpov_0135:0ca2", c);
        public byte MapY(EclCharacter c) => (byte)Next("tpov_0135:0cca", c);
        public byte MapIcon(EclCharacter c) => (byte)Next("tpov_0135:0cf2", c);
        public void DrawIcon(byte x, byte y, ushort a, byte b, byte icon) => Next("tpov_0130:08d7", x, y, a, b, icon);
    }

    private static string Line(JsonElement x)
    {
        // the program's log entry, in the replay's form (a one-element entry has no answer)
        return JsonSerializer.Serialize(x);
    }

    [OracleFact]
    public void Ported_handlers_match_the_program()
    {
        var spellTable = Convert.FromHexString(Root().GetProperty("spellTable").GetString()!);
        var xpTable = Convert.FromHexString(Root().GetProperty("xpTable").GetString()!);
        var classTable = Convert.FromHexString(Root().GetProperty("classTable").GetString()!);
        var itemTable = Convert.FromHexString(Root().GetProperty("itemTable").GetString()!);
        var globalsAt = Root().GetProperty("globalsAt").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var perRoutine = new Dictionary<string, int>();
        var notPorted = new SortedSet<string>();
        int n = 0, errors = 0;
        foreach (var k in Root().GetProperty("cases").EnumerateArray())
        {
            if (k.GetProperty("error").ValueKind != JsonValueKind.Null)
            {
                errors++;
                continue;
            }
            byte id = (byte)k.GetProperty("id").GetInt32();
            string routine = k.GetProperty("routine").GetString()!;
            // PoD tpov_007c:24f9 (0x65, 0x66) drains a class read from stack residue when the target has no level at all
            if (routine is "tpov_007c:2827" or "tpov_007c:284f" &&
                Convert.FromHexString(k.GetProperty("other").GetString()!).AsSpan(0x151, 7).IndexOfAnyExcept((byte)0) < 0)
                continue;
            // PoD tpov_007c:2078 / :212c add stack residue for a Constitution outside 4..20 (rule (b): 0 in the port)
            if (routine is "tpov_007c:2078" or "tpov_007c:212c")
            {
                byte con = Convert.FromHexString(k.GetProperty("carrier").GetString()!)[0x19];
                if (con is < 4 or > 20 && k.GetProperty("cellsAfter")[0].GetInt32() != k.GetProperty("cells")[0].GetInt32())
                    continue;
            }
            bool same = k.GetProperty("same").GetBoolean();
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("carrier").GetString()!), Rec);
            var cur = same ? c : new EclCharacter(Convert.FromHexString(k.GetProperty("current").GetString()!), Rec);
            var other = new EclCharacter(Convert.FromHexString(k.GetProperty("other").GetString()!), Rec);
            var item = Convert.FromHexString(k.GetProperty("item").GetString()!);
            // PoD tpov_007c:3294 (0x7F) is run with an item for its node
            var node = id == 0x7F ? item : Convert.FromHexString(k.GetProperty("node").GetString()!);
            var combat = new PodCombat(Convert.FromHexString(k.GetProperty("combat").GetString()!)) { Target = other };
            var found = new byte[9];
            var cells = k.GetProperty("cells").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            string Name(object? o) => o switch
            {
                null => "0000:0000",
                _ when ReferenceEquals(o, c) => "carrier",
                _ when ReferenceEquals(o, cur) => "current",
                _ when ReferenceEquals(o, other) => "other",
                _ when ReferenceEquals(o, node) => "node",
                _ when ReferenceEquals(o, found) => "found",
                _ when ReferenceEquals(o, item) => "item",
                _ => "?",
            };
            // the program's heap calls (GetMem / FreeMem of handler 0x17's new item) are machine artifacts: left out
            var log = k.GetProperty("calls").EnumerateArray()
                .Where(x => x[0].GetString() is not ("getmem" or "freemem")).ToArray();
            var calls = new Replay(log, Name, found, item);
            calls.Picked = () => other;
            var fx = new PodEffects(calls)
            {
                Current = cur,
                Other = other,
                Mode = (byte)k.GetProperty("mode").GetInt32(),
                CombatOf = x => ReferenceEquals(x, c) || ReferenceEquals(x, cur) || ReferenceEquals(x, other)
                    ? combat
                    : throw new InvalidOperationException(),
                SpellTable = spellTable,
                XpTable = xpTable,
                ClassTable = classTable,
                ItemTable = itemTable,
                WeaponOf = x => x.Record[0x1AB] != 0 || x.Record[0x1AC] != 0 || x.Record[0x1AD] != 0 || x.Record[0x1AE] != 0
                    ? item
                    : null,
                Combatant = _ => other,
                ItemsOf = x => ReferenceEquals(x, c) && (x.Record[0x1A7] | x.Record[0x1A8] | x.Record[0x1A9] | x.Record[0x1AA]) != 0
                    ? [item]
                    : [],
                Picked = same ? other : cur,
                Party = () => same ? [c, other] : [c, other, cur],
            };
            var globals = k.GetProperty("globals").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            for (int g = 0; g < globalsAt.Length; g++)
                SetGlobal(fx, globalsAt[g], globals[g]);
            Array.Copy(cells, fx.Cells, cells.Length);
            var cBefore = (byte[])c.Record.Clone();
            var uBefore = (byte[])cur.Record.Clone();
            var oBefore = (byte[])other.Record.Clone();
            var nBefore = (byte[])node.Clone();
            var bBefore = (byte[])combat.Bytes.Clone();
            fx.Handler(id, c, node, k.GetProperty("removed").GetInt32() != 0);
            if (fx.Diagnostics.Count > 0)
            {
                notPorted.Add(routine);
                continue;
            }
            string where = $"PoD {routine} (id 0x{id:X2}) case {n}";
            var want = k.GetProperty("cellsAfter").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            for (int i = 0; i < want.Length; i++)
                if (i is < 0x12 or > 0x15)
                    Assert.True(want[i] == fx.Cells[i], $"{where}: DS:{0xA7D0 + i:X4} want {want[i]} got {fx.Cells[i]}");
            Assert.True(k.GetProperty("otherAfter").GetString() == Name(fx.Other), $"{where}: DS:A7E2 {Name(fx.Other)}");
            var globalsAfter = k.GetProperty("globalsAfter").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            for (int g = 0; g < globalsAt.Length; g++)
                Assert.True(globalsAfter[g] == Global(fx, globalsAt[g]), $"{where}: DS:{globalsAt[g]:X4}");
            Check(where + " carrier", k.GetProperty("carrierChanged"), cBefore, c.Record);
            if (!same)
                Check(where + " current", k.GetProperty("currentChanged"), uBefore, cur.Record);
            Check(where + " other", k.GetProperty("otherChanged"), oBefore, other.Record);
            Check(where + " node", k.GetProperty(id == 0x7F ? "itemChanged" : "nodeChanged"), nBefore, node);
            // combat record: +9..+0x0C the target pointer (nil or the other creature)
            var cw = (byte[])bBefore.Clone();
            foreach (var x in k.GetProperty("combatChanged").EnumerateArray())
                cw[x[0].GetInt32()] = (byte)x[1].GetInt32();
            bool nil = cw[9] == 0 && cw[10] == 0 && cw[11] == 0 && cw[12] == 0;
            Assert.True(nil == (combat.Target is null), $"{where}: combat target");
            for (int i = 0; i < cw.Length; i++)
                if (i is < 9 or > 12)
                    Assert.True(cw[i] == combat.Bytes[i], $"{where}: combat +0x{i:X}");
            var wantLog = log.Select(Line).ToList();
            Assert.True(wantLog.SequenceEqual(calls.Got),
                $"{where}: calls\n want {string.Join(" ", wantLog)}\n got  {string.Join(" ", calls.Got)}");
            perRoutine[routine] = perRoutine.GetValueOrDefault(routine) + 1;
            n++;
        }
        Assert.True(n >= 3500, $"{n} cases");
        Assert.True(notPorted.Count == 0, "not ported: " + string.Join(" ", notPorted));
        Assert.Equal(0, errors);
        // every routine the port runs is pinned by its cases (30 per id)
        Assert.All(perRoutine, p => Assert.True(p.Value >= 20, $"{p.Key}: {p.Value} cases"));
    }

    private static void SetGlobal(PodEffects fx, int ds, byte v)
    {
        switch (ds)
        {
            case 0x9CFE: fx.Cell9CFE = v; break;
            case 0x94D5: fx.Cell94D5 = v; break;
            case 0xAE8D: fx.CellAE8D = v; break;
            case 0xA6E8: fx.CellA6E8 = v; break;
            case 0xAE80: fx.CellAE80 = v; break;
            case 0xAED7: fx.CellAED7 = v; break;
            case 0xB16C: fx.CellB16C = v; break;
            case 0xAE8A: fx.CellAE8A = v; break;
            default: throw new InvalidOperationException($"DS:{ds:X4}");
        }
    }

    private static byte Global(PodEffects fx, int ds) => ds switch
    {
        0x9CFE => fx.Cell9CFE,
        0x94D5 => fx.Cell94D5,
        0xAE8D => fx.CellAE8D,
        0xA6E8 => fx.CellA6E8,
        0xAE80 => fx.CellAE80,
        0xAED7 => fx.CellAED7,
        0xB16C => fx.CellB16C,
        0xAE8A => fx.CellAE8A,
        _ => throw new InvalidOperationException($"DS:{ds:X4}"),
    };

    private static void Check(string where, JsonElement changed, byte[] before, byte[] after)
    {
        var want = (byte[])before.Clone();
        foreach (var x in changed.EnumerateArray())
            want[x[0].GetInt32()] = (byte)x[1].GetInt32();
        for (int i = 0; i < want.Length; i++)
            Assert.True(want[i] == after[i], $"{where}: byte 0x{i:X} want {want[i]} got {after[i]}");
    }
}
