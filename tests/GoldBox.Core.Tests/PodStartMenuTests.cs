using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's party menu <c>tpov_0075:011f</c> against the program itself: the private fixture
/// <c>pod/program-v1.10/menu.json</c> (<c>tools/scripts/pod_menu_oracle.py</c>, docs/re/pod-start-menu.md section 1)
/// holds made-up states (enabled bytes, current and party, the DS cells, the global bytes 0x23 / 0x2F), a pick and the
/// answers. The shell's hall (<see cref="ShellHall"/>, backlog step 18b merge step 11) on PoD's rules (<see cref="PodHall"/>),
/// given the program's pick, must make the same rule calls in the same order (the list, its frames and position are the
/// shell's and left out of the comparison) and leave the same enabled bytes, DS cells and global byte 0x2F.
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

    /// <summary>The program's presentation calls (the list window, its frames, the party list, the position line):
    /// the shell's own, not compared.</summary>
    private static readonly HashSet<string> Presentation = ["frame", "redraw", "build", "window", "list", "list2", "free",
        "position", "p167d"];

    private sealed class Calls(JsonElement c, List<string> log) : IPodHallCalls
    {
        private bool _current = c.GetProperty("current").ValueKind != JsonValueKind.Null;
        private bool _party = c.GetProperty("party").GetArrayLength() > 0;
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

    /// <summary>The shell's list answered with the program's pick: the picked name of the program's list (its enabled
    /// names) found among the shell's entries; a pick of no entry answers Escape. The second list ends the case.</summary>
    private sealed class Ui(JsonElement c, PodHall hall, IReadOnlyList<string> names) : IShellUi
    {
        private bool _listed;
        public void Print(string text, bool clearFirst) { }
        public void WaitKey() { }
        public void Pause(int milliseconds) { }
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => null;
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => throw new InvalidOperationException();

        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items, ShellMenuKeys keys)
        {
            if (_listed)
                throw new Stop();
            _listed = true;
            var listed = PodStartMenu.Listed(hall.Enabled).Select(k => names[k]).ToList();
            int pick = c.GetProperty("pick").GetInt32();
            int k = PodStartMenu.Match(names, pick >= 0 && pick < listed.Count ? listed[pick] : "Zzz");
            if (k >= PodStartMenu.Count || PodHall.Entry((PodMenuEntry)k) is not { } e)
                return null;
            int i = items.ToList().IndexOf(ShellHall.Words[(int)e]);
            return i >= 0 ? i : null;
        }

        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => null;
        public int? ChooseMember(string prompt) => null;
        public long? Amount(string prompt, long max) => null;
        public bool YesNo(string prompt) => false;
        public string InputText(string prompt, int maxLength) => "";
        public void TextPage(IReadOnlyList<string> lines) { }
    }

    private static string Row(JsonElement l)
    {
        var parts = l.EnumerateArray().ToList();
        if (parts[0].GetString() == "list")
            return "list";
        return string.Join(",", parts.Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.ToString()));
    }

    [OracleFact]
    public void Menu_pass_matches_the_program_tpov_0075_011f_PoD()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        var root = doc.RootElement;
        var names = root.GetProperty("names").EnumerateArray().Select(x => x.GetString()!).ToList();
        int n = 0, bad = 0, input = 0;
        string? first = null;
        foreach (var c in root.GetProperty("cases").EnumerateArray())
        {
            var o = c.GetProperty("out");
            var want = o.GetProperty("log").EnumerateArray().Select(Row).Where(r => !Presentation.Contains(r.Split(',')[0])).ToList();
            if (want.Contains("input"))
            {
                input++; // Initialize Mouse/Joystick: a machine setting, not in the shell's hall
                continue;
            }
            n++;
            var cells = c.GetProperty("cells").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            var globals = new byte[0x400];
            globals[0x23] = (byte)c.GetProperty("g23").GetInt32();
            globals[0x2F] = (byte)c.GetProperty("g2f").GetInt32();
            var log = new List<string>();
            var hall = new PodHall(new Calls(c, log), globals)
            {
                Enabled = c.GetProperty("enabled").EnumerateArray().Select(x => x.GetInt32() != 0).ToArray(),
                D880C = cells[0], D880D = cells[1], D880E = cells[2] != 0, D8811 = cells[3] != 0, DAAD5 = cells[4],
                Saved = cells[5] != 0, C594 = cells[6], C5C3 = cells[7],
            };
            try
            {
                hall.Enter();
                ShellHall.Run(new Ui(c, hall, names), hall.Rules());
            }
            catch (Stop) { }
            var wantEnabled = o.GetProperty("enabled").EnumerateArray().Select(x => x.GetInt32() != 0).ToArray();
            var wantCells = o.GetProperty("cells").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            int[] got = [hall.D880C, hall.D880D, hall.D880E ? 1 : 0, hall.D8811 ? 1 : 0, hall.DAAD5, hall.Saved ? 1 : 0,
                hall.C594, hall.C5C3];
            bool ok = want.SequenceEqual(log) && wantEnabled.SequenceEqual(hall.Enabled)
                && wantCells.SequenceEqual(got)
                && o.GetProperty("g2f").GetInt32() == globals[0x2F];
            if (!ok)
            {
                bad++;
                first ??= $"case {n}: want [{string.Join("; ", want)}] cells {string.Join(",", wantCells)} " +
                          $"got [{string.Join("; ", log)}] cells {string.Join(",", got)}";
            }
        }
        Assert.True(n >= 700, $"{n} cases ({input} Initialize Mouse/Joystick cases left out)");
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
