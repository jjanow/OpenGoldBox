using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's party menu <c>tpov_0075:011f</c> against the program itself: the private fixture
/// <c>pod/program-v1.10/menu.json</c> (<c>tools/scripts/pod_menu_oracle.py</c>, docs/re/pod-start-menu.md section 1)
/// holds made-up states (enabled bytes, current and party, the DS cells, the global bytes 0x23 / 0x2F), a pick and the
/// answers. <see cref="PodStartMenuLoop"/> must make the same calls in the same order (up to the next pass's list) and
/// leave the same enabled bytes, DS cells and global byte 0x2F.
/// </summary>
public class PodStartMenuTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "menu.json");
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
                Skip = "needs the private fixture pod/program-v1.10/menu.json";
        }
    }

    private sealed class Stop : Exception;

    private sealed class Calls(JsonElement c, List<string> log) : IPodStartMenuCalls
    {
        private bool _current = c.GetProperty("current").ValueKind != JsonValueKind.Null;
        private bool _party = c.GetProperty("party").GetArrayLength() > 0;
        private bool _listed;
        private int _asked;

        public bool HasCurrent => _current;
        public bool HasParty => _party;

        public byte CurrentNpcByte
        {
            get
            {
                int cur = c.GetProperty("current").GetInt32();
                return cur < 0
                    ? (byte)c.GetProperty("outsider_npc").GetInt32()
                    : (byte)c.GetProperty("party")[cur][1].GetInt32();
            }
        }

        private void Clear()
        {
            if (c.GetProperty("clears").GetInt32() != 0)
                _current = _party = false;
        }

        private void L(params object[] a) => log.Add(string.Join(",", a));

        public void Frame() => L("frame");
        public void PartyRedraw() => L("redraw");
        public void BuildList(int count) => L("build", count);
        public void Window(int kind) => L("window", kind);

        public string? Pick(IReadOnlyList<string> names, ref int position)
        {
            if (_listed)
            {
                L("list2", position);
                throw new Stop();
            }
            _listed = true;
            L("list", string.Join("|", names), position);
            position = c.GetProperty("position").GetInt32();
            int pick = c.GetProperty("pick").GetInt32();
            return pick >= 0 && pick < names.Count ? names[pick] : "Zzz";
        }

        public void FreeList() => L("free");

        public void Run(PodMenuEntry entry)
        {
            L(entry switch
            {
                PodMenuEntry.Create => "create", PodMenuEntry.Drop => "drop", PodMenuEntry.Modify => "modify",
                PodMenuEntry.Train => "train", PodMenuEntry.View => "view", PodMenuEntry.Add => "add",
                PodMenuEntry.InitializeInput => "input", _ => "?" + entry,
            });
            if (entry == PodMenuEntry.Drop)
                Clear();
        }

        public bool Gate()
        {
            L("gate");
            return c.GetProperty("gate").GetInt32() != 0;
        }

        public byte ClassChange()
        {
            L("classchange");
            return (byte)c.GetProperty("class").GetInt32();
        }

        public bool HasEffect(byte id)
        {
            L("has", id);
            return c.GetProperty("has")[id == 0x69 ? 1 : 0].GetInt32() != 0;
        }

        public void RemoveEffect(byte id) => L("unaffect", id);
        public void AddEffect(byte id) => L("affect", id, 0, 255, 0);
        public void WriteOut() => L("writeout");

        public void RemoveCurrent(bool keepCount, bool freeIcon)
        {
            L("remove", freeIcon ? 1 : 0, keepCount ? 1 : 0);
            Clear();
        }

        public void Load() => L("load", 0);
        public void Save() => L("save", 0, 0);
        public void Start(PodBeginStart start) => L(start == PodBeginStart.Root1557 ? "start1557" : "start153b");
        public void Begun() => L("p167d");
        public void PositionLine() => L("position");

        public bool Ask(int text, bool yes)
        {
            L("ask", text, 1);
            var a = c.GetProperty("answers");
            int v = _asked < a.GetArrayLength() ? a[_asked].GetInt32() : 0;
            _asked++;
            return yes ? v == 1 : v == 0;
        }

        public void Quit()
        {
            L("quit", 0);
            throw new Stop();
        }

        public void NewGame() => L("newgame");
    }

    private static string Row(JsonElement l)
    {
        var parts = l.EnumerateArray().ToList();
        if (parts[0].GetString() == "list")
            return "list," + string.Join("|", parts[1].EnumerateArray().Select(x => x.GetString())) + "," + parts[6];
        return string.Join(",", parts.Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.ToString()));
    }

    [OracleFact]
    public void Menu_pass_matches_the_program_tpov_0075_011f_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        var names = root.GetProperty("names").EnumerateArray().Select(x => x.GetString()!).ToList();
        int n = 0, bad = 0;
        string? first = null;
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            n++;
            var o = c.GetProperty("out");
            var cells = c.GetProperty("cells").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            var globals = new byte[0x400];
            globals[0x23] = (byte)c.GetProperty("g23").GetInt32();
            globals[0x2F] = (byte)c.GetProperty("g2f").GetInt32();
            var log = new List<string>();
            var loop = new PodStartMenuLoop(new Calls(c, log), globals, names)
            {
                Enabled = c.GetProperty("enabled").EnumerateArray().Select(x => x.GetInt32() != 0).ToArray(),
                D880C = cells[0], D880D = cells[1], D880E = cells[2] != 0, D8811 = cells[3] != 0, DAAD5 = cells[4],
                Saved = cells[5] != 0, C594 = cells[6], C5C3 = cells[7],
            };
            try
            {
                loop.Enter();
                while (loop.Pass() == PodStartMenuLoop.Result.Again) { }
            }
            catch (Stop) { }
            var want = o.GetProperty("log").EnumerateArray().Select(Row).ToList();
            var wantEnabled = o.GetProperty("enabled").EnumerateArray().Select(x => x.GetInt32() != 0).ToArray();
            var wantCells = o.GetProperty("cells").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            int[] got = [loop.D880C, loop.D880D, loop.D880E ? 1 : 0, loop.D8811 ? 1 : 0, loop.DAAD5, loop.Saved ? 1 : 0,
                loop.C594, loop.C5C3];
            bool ok = want.SequenceEqual(log) && wantEnabled.SequenceEqual(loop.Enabled)
                && wantCells.SequenceEqual(got)
                && o.GetProperty("g2f").GetInt32() == globals[0x2F];
            if (!ok)
            {
                bad++;
                first ??= $"case {n}: want [{string.Join("; ", want)}] cells {string.Join(",", wantCells)} " +
                          $"got [{string.Join("; ", log)}] cells {string.Join(",", got)}";
            }
        }
        Assert.True(n >= 800, $"{n} cases");
        Assert.True(bad == 0, $"{bad} of {n} differ; {first}");
    }

    [Fact]
    public void Enabled_bytes_tpov_0075_014b_PoD()
    {
        var none = PodStartMenu.Enabled(false, 5);
        Assert.Equal(new[] { 0, 6, 8, 11, 12 }, PodStartMenu.Listed(none));
        var cur = PodStartMenu.Enabled(true, 0);
        Assert.False(cur[(int)PodMenuEntry.Train]);
        Assert.True(PodStartMenu.Enabled(true, 1)[(int)PodMenuEntry.HumanChangeClass]);
    }

    [Fact]
    public void Party_list_removal_tpov_0075_3770_PoD()
    {
        var party = new EclParty();
        for (int i = 0; i < 3; i++)
            party.Members.Add(new EclCharacter(new byte[0x1FE], 0x1FE));
        var g = new byte[0x400];
        g[0x1F] = 3;
        party.CurrentIndex = 0;
        Assert.NotNull(PodPartyList.Remove(party, g, keepCount: false, freeIcon: true));
        Assert.Equal((0, 2, (byte)2), (party.CurrentIndex, party.Members.Count, g[0x1F]));
        party.CurrentIndex = 1;
        PodPartyList.Remove(party, g, keepCount: true, freeIcon: false);
        Assert.Equal((0, 1, (byte)2), (party.CurrentIndex, party.Members.Count, g[0x1F]));
        PodPartyList.Remove(party, g, keepCount: false, freeIcon: false);
        Assert.Equal((-1, 0), (party.CurrentIndex, party.Members.Count));
    }
}
