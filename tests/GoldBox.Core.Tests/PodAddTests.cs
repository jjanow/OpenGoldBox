using System.Text;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's Add <c>tpov_0075:34c0</c> and Drop <c>tpov_0075:23ca</c> (with the removal <c>tpov_0075:3770</c> and the join
/// run for real) against the program itself: the private fixture <c>pod/program-v1.10/add.json</c>
/// (<c>tools/scripts/pod_add_oracle.py</c>, docs/re/pod-start-menu.md sections 1.1-1.3). The shell's Add
/// (<see cref="ShellAdd"/>) on <see cref="PodAdd.Join"/> must load the same files, refuse and join the same characters and
/// leave the same party, current member and party size (its windows and lists are the shell's own); <see cref="PodDrop"/>
/// must make the same calls too.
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

    /// <summary>The program's picks of a case answered to the shell's Add: the answers that are no pick (an arrow, another
    /// key) and picks of a row the program has marked are passed over, its Exit and Escape leave.</summary>
    private static void Add(JsonElement c, List<string> log, EclParty party, byte[] globals)
    {
        var files = c.GetProperty("files").EnumerateArray().ToList();
        var taken = new HashSet<int>();
        int picks = 0;
        IReadOnlyList<AddRow> Rows() => [.. files.Select((f, i) => new AddRow(f[0].GetString()!.Trim(), "", () =>
        {
            log.Add($"load,F{i},0,1");
            return Rec(f[0].GetString()!.Trim(), f[1].GetInt32(), f[2].GetInt32(), 0xFF);
        }))];
        var ui = new ScriptShell
        {
            OnPickPage = (_, _) => c.GetProperty("source")[0].GetInt32() is var a && (a == 2 || a == 0x1B && c.GetProperty("source")[1].GetInt32() != 0)
                ? null : 0,
            OnListPage = (_, rows, _) =>
            {
                var p = c.GetProperty("picks");
                while (picks < p.GetArrayLength())
                {
                    var k = p[picks++];
                    int answer = k[0].GetInt32(), row = k[2].GetInt32();
                    if (answer == 1 || answer == 0x1B && k[1].GetInt32() != 0)
                        return null;
                    if (answer == 0 && !files[row][0].GetString()!.StartsWith('*') && taken.Add(row))
                        return new ShellListAnswer(0, row);
                }
                return null;
            },
        };
        ShellAdd.Run(ui, new AddRules
        {
            Sources = [new AddSource("POOLS", Rows), new AddSource("SECRET", Rows)],
            Join = ch => PodAdd.Join(party, ch, globals, _ => log.Add("recalc"), "rangers"),
            Say = text =>
            {
                if (text is not (ShellAdd.Nobody or ShellAdd.PartyFull)) // the shell's, not the program's
                    log.Add("say," + text);
            },
        });
    }

    private sealed class Calls(JsonElement c, List<string> log, EclParty party, byte[] globals) : IPodDropCalls
    {
        private int _asked;
        private void L(params object[] a) => log.Add(string.Join(",", a));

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
            var log = new List<string>();
            var want = o.GetProperty("log").EnumerateArray().Select(Row).ToList();
            if (c.GetProperty("routine").GetString() == "tpov_0075:34c0")
            {
                Add(c, log, party, globals);
                want.RemoveAll(l => !(l.StartsWith("load,") || l.StartsWith("say,") || l == "recalc"));
            }
            else
                PodDrop.Run(new Calls(c, log, party, globals));
            var wantParty = o.GetProperty("party").EnumerateArray().Select(x => x.GetString()).ToList();
            string? wantCur = o.GetProperty("current").ValueKind == JsonValueKind.Null ? null : o.GetProperty("current").GetString();
            // Add leaves the joined member current (the join's DS:9CEE); a refused pick leaves it as it was.
            string? gotCur = party.Current is null ? null : NameOf(party.Current);
            var gotParty = party.Members.Select(NameOf).ToList();
            bool ok = want.SequenceEqual(log) && wantParty.SequenceEqual(gotParty) && wantCur == gotCur
                && o.GetProperty("size").GetInt32() == globals[0x1F];
            if (!ok)
            {
                bad++;
                first ??= $"case {n}: want [{string.Join("; ", want)}] party {string.Join(",", wantParty)} cur {wantCur} " +
                          $"size {o.GetProperty("size")} got [{string.Join("; ", log)}] " +
                          $"party {string.Join(",", gotParty)} cur {gotCur} size {globals[0x1F]}";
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
