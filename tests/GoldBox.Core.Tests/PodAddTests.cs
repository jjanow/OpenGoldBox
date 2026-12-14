using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's Add <c>tpov_0075:34c0</c> and Drop <c>tpov_0075:23ca</c> (with the removal <c>tpov_0075:3770</c> and the join
/// run for real) against the program itself: the private fixture <c>pod/program-v1.10/add.json</c>
/// (<c>tools/scripts/pod_add_oracle.py</c>, docs/re/pod-start-menu.md sections 1.1-1.3). <see cref="PodAdd"/> and
/// <see cref="PodDrop"/> must make the same calls and leave the same party, current member, party size, DS:AE83 and
/// display list.
/// </summary>
public class PodAddTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "add.json");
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
                Skip = "needs the private fixture pod/program-v1.10/add.json";
        }
    }

    private static EclCharacter Rec(string name, int npc, int ranger, int slot)
    {
        var c = new EclCharacter(new byte[0x1FE], 0x1FE);
        c.Record[0] = (byte)name.Length;
        Encoding.Latin1.GetBytes(name).CopyTo(c.Record, 1);
        c.Record[0x147] = (byte)npc;
        c.Record[0x155] = (byte)ranger;
        c.Record[0x19C] = (byte)slot;
        return c;
    }

    private static string NameOf(EclCharacter c) => Encoding.Latin1.GetString(c.Record, 1, c.Record[0]);

    private sealed class Calls(JsonElement c, List<string> log, EclParty party, byte[] globals)
        : IPodAddCalls, IPodDropCalls
    {
        private int _picks, _asked;
        private void L(params object[] a) => log.Add(string.Join(",", a));

        public void ClearWindow() => L("clear", 1, 1, 38, 22);
        public void Window(int kind) => L("window", kind);

        public (int Answer, bool Extended) Source()
        {
            L("source");
            var s = c.GetProperty("source");
            return (s[0].GetInt32(), s[1].GetInt32() != 0);
        }

        public IReadOnlyList<PodAdd.Entry> List(byte mode)
        {
            L("list", mode);
            return c.GetProperty("files").EnumerateArray().Select((f, i) => new PodAdd.Entry(f[0].GetString()!, "F" + i))
                .ToList();
        }

        public (int Answer, bool Extended, int Index) Pick(IReadOnlyList<string> names, int index)
        {
            L("pick", string.Join("|", names));
            var p = c.GetProperty("picks");
            if (_picks >= p.GetArrayLength())
                return (1, false, 0);
            var k = p[_picks++];
            return (k[0].GetInt32(), k[1].GetInt32() != 0, k[2].GetInt32());
        }

        public void Picked() => L("picked");

        public EclCharacter Load(string file, byte mode)
        {
            L("load", file, 0, 1);
            var f = c.GetProperty("files")[int.Parse(file[1..])];
            return Rec(f[0].GetString()!.Trim(), f[1].GetInt32(), f[2].GetInt32(), 0xFF);
        }

        public void Join(EclCharacter ch)
        {
            PodJoin.Join(party, ch, globals, _ => L("recalc"));
            L("icon", 1);
        }

        public void TooManyRangers() => L("say", "rangers");
        public void Free(EclCharacter ch) => L("freemem", NameOf(ch));
        public void FreeList() => L("free");

        // Drop
        public bool HasCurrent => party.Current is not null;
        public byte InPlay => (byte)(c.TryGetProperty("inplay", out var v) ? v.GetInt32() : 1);

        public bool Gate()
        {
            L("gate");
            return c.GetProperty("gate").GetInt32() != 0;
        }

        public bool Ask(PodDropText text)
        {
            L("ask");
            var a = c.GetProperty("answers");
            return _asked < a.GetArrayLength() && a[_asked++].GetInt32() != 0;
        }

        public void Say(PodDropText text) => L("say", text switch
        {
            PodDropText.Dumped => "dumped", PodDropText.Farewell => "farewell", _ => "relief",
        });

        public void Erase() => L("erase", NameOf(party.Current!));

        public void RemoveCurrent()
        {
            PodPartyList.Remove(party, globals, keepCount: false, freeIcon: true, slot => L("iconfree", slot));
            L("freerec");
        }

        public void PartyRedraw() => L("redraw");
    }

    private static string Row(JsonElement l)
    {
        var parts = l.EnumerateArray().ToList();
        if (parts[0].GetString() == "pick")
            return "pick," + string.Join("|", parts[1].EnumerateArray().Select(x => x.GetString()));
        return string.Join(",", parts.Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.ToString()));
    }

    [OracleFact]
    public void Add_and_Drop_match_the_program_tpov_0075_34c0_23ca_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0, bad = 0;
        string? first = null;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            n++;
            var o = c.GetProperty("out");
            var party = new EclParty();
            foreach (var m in c.GetProperty("party").EnumerateArray())
            {
                var r = Rec(m[0].GetString()!, m[1].GetInt32(), m[2].GetInt32(), m[3].GetInt32());
                r.Record[0x1EE] = (byte)(c.TryGetProperty("inplay", out var ip) ? ip.GetInt32() : 1);
                party.Members.Add(r);
            }
            if (c.TryGetProperty("current", out var cur) && cur.ValueKind == JsonValueKind.Number)
                party.CurrentIndex = cur.GetInt32();
            var globals = new byte[0x400];
            globals[0x1F] = (byte)c.GetProperty("size").GetInt32();
            byte ae83 = (byte)c.GetProperty("ae83").GetInt32();
            var log = new List<string>();
            var calls = new Calls(c, log, party, globals);
            var display = new List<string>();
            if (c.GetProperty("routine").GetString() == "tpov_0075:34c0")
                PodAdd.Run(calls, party, globals, ref ae83);
            else
                PodDrop.Run(calls);
            var want = o.GetProperty("log").EnumerateArray().Select(Row).ToList();
            var wantParty = o.GetProperty("party").EnumerateArray().Select(x => x.GetString()).ToList();
            string? wantCur = o.GetProperty("current").ValueKind == JsonValueKind.Null ? null : o.GetProperty("current").GetString();
            // Add leaves the joined member current (the join's DS:9CEE); a refused pick leaves it as it was.
            string? gotCur = party.Current is null ? null : NameOf(party.Current);
            var gotParty = party.Members.Select(NameOf).ToList();
            bool ok = want.SequenceEqual(log) && wantParty.SequenceEqual(gotParty) && wantCur == gotCur
                && o.GetProperty("size").GetInt32() == globals[0x1F] && o.GetProperty("ae83").GetInt32() == ae83;
            if (!ok)
            {
                bad++;
                first ??= $"case {n}: want [{string.Join("; ", want)}] party {string.Join(",", wantParty)} cur {wantCur} " +
                          $"size {o.GetProperty("size")} ae83 {o.GetProperty("ae83")} got [{string.Join("; ", log)}] " +
                          $"party {string.Join(",", gotParty)} cur {gotCur} size {globals[0x1F]} ae83 {ae83}";
            }
        }
        Assert.True(n >= 600, $"{n} cases");
        Assert.True(bad == 0, $"{bad} of {n} differ; {first}");
    }

    [Fact]
    public void Scan_lists_player_characters_not_in_the_party_tpov_006e_0000_PoD()
    {
        byte[] File(string name, int npc, int size = 0x1FE)
        {
            var b = new byte[size];
            b[0] = (byte)name.Length;
            Encoding.Latin1.GetBytes(name).CopyTo(b, 1);
            b[0x147] = (byte)npc;
            return b;
        }
        var list = PodAdd.Scan(1, [("A.PC", File("ANNA", 0)), ("B.PC", File("BO", 0x80)), ("C.PC", File("CY", 0)),
            ("D.PC", File("DEE", 0, 0x1B7))], ["CY"]);
        Assert.Equal([new PodAdd.Entry("ANNA           ", "A.PC")], list);
    }
}

/// <summary>s186 lane C: PoD tpov_006e:033c's list build (read whole): the scan runs for DS:AE83 0 and 1 only.</summary>
public class PodAddListTests
{
    [Fact]
    public void The_list_is_the_scan_for_modes_0_and_1_and_empty_otherwise()
    {
        var rec = new byte[0x1FE];
        rec[0] = 4;
        "ANNA"u8.CopyTo(rec.AsSpan(1));
        var files = new[] { ("ANNA.PC", rec) };
        Assert.Equal([new PodAdd.Entry("ANNA           ", "ANNA.PC")], PodAdd.Scan(1, files, []));
        Assert.Empty(PodAdd.Scan(2, files, []));
        Assert.Empty(PodAdd.Scan(1, files, ["ANNA"])); // a party member's name
    }
}
