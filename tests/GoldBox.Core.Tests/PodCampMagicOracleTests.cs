using GoldBox.Core.Shell;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's camp Magic menu, its commands and Order (<see cref="PodCampSpells"/>, <see cref="PodScrollLists"/>,
/// <see cref="PodCampOrder"/>, <see cref="PodScrolls"/>, <see cref="PodRestTimeLine"/>; docs/re/pod-camp.md section 9)
/// against the program run under unicorn (tools/scripts/pod_camp_magic_oracle.py; private fixture
/// tests/fixtures-private/pod/program-v1.10/camp_magic.json): each case's party order, current member, memorised
/// bytes, items, list rows and the routines it called, in order (the list window, messages and questions answered from
/// the case).
/// <para>PoD routines confirmed here, one per line:
/// PoD tpov_006b:10ac Magic menu; PoD tpov_006b:04f2 Cast; PoD tpov_006b:05c9 slot table;
/// PoD tpov_006b:0920 Memorize; PoD tpov_006b:0b69 Scribe; PoD tpov_006b:0ee9 Display; PoD tpov_006b:0e2c Display entry;
/// PoD tpov_006b:11ce move up; PoD tpov_006b:1326 move down; PoD tpov_006b:1445 Order;
/// PoD tpov_00b2:0472 two digits; PoD tpov_00b2:04fd rest-time line;
/// PoD tpov_00bb:09de scroll lists (modes 3, 6) with PoD tpov_00bb:095a, PoD tpov_00bb:0858, PoD tpov_00bb:0335;
/// PoD tpov_00bb:6c6b scroll spend; PoD tpov_00bb:6c36 readable; PoD tpov_00b2:08a2 scribe step with the real spend.</para>
/// </summary>
public class PodCampMagicOracleTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "camp_magic.json");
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
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/camp_magic.json";
        }
    }

    private static string J(params object[] xs) => JsonSerializer.Serialize(xs);

    /// <summary>The shell's questions answered by a script: the menu line by <paramref name="menuLine"/>, everything else as
    /// nothing.</summary>
    private sealed class ScriptedShell(Func<IReadOnlyList<string>, ShellMenuKeys, int?> menuLine) : IShellUi
    {
        public void Print(string text, bool clearFirst) { }
        public void WaitKey() { }
        public void Pause(int milliseconds) { }
        public int? MenuLine(string? prompt, IReadOnlyList<string> words) => menuLine(words, new ShellMenuKeys());
        public int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys) => menuLine(words, keys);
        public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => null;
        public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) => null;
        public int? ChooseMember(string prompt) => null;
        public long? Amount(string prompt, long max) => null;
        public bool YesNo(string prompt) => false;
        public string InputText(string prompt, int maxLength) => "";
        public void TextPage(IReadOnlyList<string> lines) { }
    }

    private sealed class Ui(List<string> log, JsonElement c, EclParty party) : IPodMagicUi
    {
        private int _list, _ask;

        public (int Spell, bool More) List(int mode, int action, ref int index)
        {
            log.Add(J("list", mode, action, index));
            var lists = c.GetProperty("lists");
            int sp = 0, more = 0, idx = -1;
            if (_list < lists.GetArrayLength())
            {
                var l = lists[_list];
                (sp, more, idx) = (l[0].GetInt32(), l[1].GetInt32(), l[2].GetInt32());
            }
            _list++;
            if (idx != -2)
                index = idx;
            return (sp, more != 0);
        }

        public void ClearWindow() => log.Add(J("title"));
        public void Cast(int spell) => log.Add(J("cast", spell));
        public void MemberMessage(EclCharacter ch, int text) => log.Add(J("mmsg", ch.Record[2] - '0', text, 10, 1));
        public void Message(int text) => log.Add(J("msg", text));

        public bool AskNo()
        {
            var stop = c.GetProperty("stop");
            int yes = stop[_ask++ % stop.GetArrayLength()].GetInt32();
            log.Add(J("ask", yes));
            return yes == 0;
        }

        public void Redraw() => log.Add(J("ec_2ed1"));

        public void SlotTable(IReadOnlyList<PodSlotRow> rows)
        {
            int y = 0x12;
            foreach (var r in rows)
            {
                log.Add(J("text", 1, y, 10, "label"));
                for (int k = 0; k < 9; k++)
                    log.Add(J("text", 0x0E + 3 * k, y, 10, r.Cells[k]));
                y++;
            }
        }

        public void DisplayList(IReadOnlyList<PodDisplayEntry> entries)
        {
            log.Add(J("d4"));
            log.Add(J("menuwin"));
            var l = entries.Select(e => e.Kind switch
            {
                PodDisplayKind.Blank => new object[] { "blank", 1 },
                PodDisplayKind.Name => ["name", e.Member, 1],
                PodDisplayKind.Effect => ["effect", e.Effect, 0],
                _ => ["none", 0],
            }).ToArray();
            log.Add(J("dlist", l));
            log.Add(J("release"));
        }
    }

    [OracleFact]
    public void Camp_magic_and_order_match_the_program_PoD_tpov_006b()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var levels = doc.RootElement.GetProperty("levels").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var classes = doc.RootElement.GetProperty("classes").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var fails = new List<string>();
        var ops = new Dictionary<string, int>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            string op = c.GetProperty("op").GetString()!;
            ops[op] = ops.GetValueOrDefault(op) + 1;
            var diffs = op == "rest" ? PodCampRestOracleTests.RunCase(c, levels, classes, realSpend: true) : RunCase(c, levels, classes);
            if (diffs.Count > 0 && fails.Count < 8)
                fails.Add($"case {n} ({op}): {string.Join("; ", diffs.Take(4))}");
            n++;
        }
        Assert.True(n >= 600, $"only {n} cases");
        Assert.True(ops.Count == 13, string.Join(",", ops.Keys));
        Assert.True(fails.Count == 0, string.Join("\n", fails));
    }

    private static List<string> RunCase(JsonElement c, int[] levels, int[] classes)
    {
        var m = new EclMemory(profile: EclProfiles.Pod110);
        foreach (var kv in c.GetProperty("g").EnumerateObject())
            m.PodGlobals[Convert.ToInt32(kv.Name, 16)] = (byte)kv.Value.GetInt32();
        var party = new EclParty();
        var itemId = new Dictionary<byte[], int>(ReferenceEqualityComparer.Instance);
        var readable = new HashSet<byte[]>(ReferenceEqualityComparer.Instance);
        int mi0 = 0;
        foreach (var p in c.GetProperty("party").EnumerateArray())
        {
            var rec = new byte[0x1FE];
            foreach (var kv in p.GetProperty("rec").EnumerateObject())
                rec[Convert.ToInt32(kv.Name, 16)] = (byte)kv.Value.GetInt32();
            rec[0] = 2;
            rec[1] = (byte)'M';
            rec[2] = (byte)('0' + mi0++);
            var ch = new EclCharacter(rec, 0x1FE);
            foreach (var e in p.GetProperty("effects").EnumerateArray())
            {
                var b = new byte[EclCharacter.EffectRecordSize];
                b[0] = (byte)e[0].GetInt32();
                b[1] = (byte)e[1].GetInt32();
                ch.Effects.Add(b);
            }
            int j = 0;
            foreach (var it in p.GetProperty("items").EnumerateArray())
            {
                var b = new byte[EclCharacter.ItemRecordSize];
                int k = 0;
                foreach (var s in it.GetProperty("scroll").EnumerateArray())
                    b[0x3C + k++] = (byte)s.GetInt32();
                if (it.TryGetProperty("b", out var bytes))
                    foreach (var kv in bytes.EnumerateObject())
                        b[Convert.ToInt32(kv.Name, 16)] = (byte)kv.Value.GetInt32();
                if (it.GetProperty("readable").GetBoolean())
                    readable.Add(b);
                ch.Items.Add(b);
                itemId[b] = j++;
            }
            party.Members.Add(ch);
        }
        m.Party = party;
        party.CurrentIndex = c.GetProperty("cur").GetInt32();
        var cur = party.Current!;
        var log = new List<string>();
        var ui = new Ui(log, c, party);
        var magic = new PodCampMagic(id => classes[id], id => levels[id]) { Readable = readable.Contains };
        int Idx(EclCharacter ch) => ch.Record[2] - '0'; // the oracle names members by their first place
        var picks = c.TryGetProperty("picks", out var pk) ? pk : default;
        int pi = 0;
        (int, bool) Next(IReadOnlyList<int>? offered)
        {
            int exit = c.GetProperty("exit").GetInt32();
            var (al, ext) = pi < picks.GetArrayLength() ? (picks[pi][0].GetInt32(), picks[pi][1].GetInt32() != 0) : (exit, false);
            pi++;
            if (offered is not null && !ext && !offered.Contains(al))
                al = exit;
            log.Add(J("pick", al, ext ? 1 : 0));
            return (al, ext);
        }
        void Hot(int k)
        {
            log.Add(J("portrait"));
            log.Add(J("hotkey", k));
            log.Add(J("portrait"));
        }
        bool Check(int activity)
        {
            bool ok = PodCampCheck.Allowed(m, cur, activity, out _);
            if (!ok)
                log.Add(J("mmsg", Idx(cur), -1, 10, 1)); // tpov_006b:03be's own messages
            return ok;
        }
        var spells = new PodCampSpells(m, magic, ui) { Check = Check };
        int? result = null;
        var d = new List<string>();
        var after = c.GetProperty("after");
        string op = c.GetProperty("op").GetString()!;
        switch (op)
        {
            case "moveup":
                PodCampOrder.MoveUp(party.Members, cur);
                party.SetCurrent(cur);
                break;
            case "movedown":
                PodCampOrder.MoveDown(party.Members, cur);
                party.SetCurrent(cur);
                break;
            case "order":
                PodCampOrder.Run(party, _ => Next(null), (ch, t) => log.Add(J("mmsg", Idx(ch), t, 10, 0)),
                    () => log.Add(J("pause")), Hot, ch => log.Add(J("partyredraw", Idx(ch))));
                break;
            case "line":
            {
                var rest = c.GetProperty("rest").EnumerateArray().Select(x => (ushort)x.GetInt32()).ToArray();
                foreach (var dr in PodRestTimeLine.Line(rest, c.GetProperty("highlight").GetInt32()))
                    log.Add(J("text", dr.X, dr.Y, dr.Colour, dr.Text ?? "label"));
                break;
            }
            case "slots":
                result = spells.SlotTable(cur) ? 1 : 0;
                break;
            case "cast":
                spells.RunCast();
                break;
            case "memorize":
                spells.RunMemorize();
                break;
            case "scribe":
                spells.RunScribe();
                break;
            case "display":
                spells.RunDisplay();
                break;
            case "magic":
            {
                // The shell's Magic (ShellMagic.Run) driven by the program's picks: each round the words offered (as the
                // program's codes Cast 0 .. Exit 5), a word or an extended key (the member keys; Escape the hot-key
                // handler, then the menu ends, as tpov_006b:10ac's loop test).
                var shell = new ScriptedShell((words, keys) =>
                {
                    var offered = words.Select(w => ShellMagic.Words.ToList().IndexOf(w)).ToList();
                    foreach (var o in offered)
                        log.Add(J("item", o));
                    var (al, ext) = Next(offered);
                    if (ext && al == 0x1B)
                    {
                        Hot(al);
                        return null;
                    }
                    return ext ? ShellMenuKeys.Member(al) : offered.IndexOf(al);
                });
                result = ShellMagic.Run(shell, new MagicRules
                {
                    Cast = () => log.Add(J("cast")),
                    Memorize = () => log.Add(J("memorize")),
                    Scribe = () => log.Add(J("scribe")),
                    Display = () => log.Add(J("display")),
                    Rest = () =>
                    {
                        log.Add(J("preprest"));
                        return c.GetProperty("ends").GetInt32() != 0;
                    },
                    RestOffered = spells.RestOffered,
                    MemberKey = Hot,
                }) ? 1 : 0;
                break;
            }
            case "scrolls":
            {
                var types = c.GetProperty("types");
                int TypeClass(int t) => types.TryGetProperty(t.ToString(System.Globalization.CultureInfo.InvariantCulture), out var v) ? v.GetInt32() : 0;
                int f = c.GetProperty("f1276").GetInt32();
                var rows = PodScrollLists.Build(c.GetProperty("mode").GetInt32(), cur, id => levels[id], PodScrolls.Readable,
                    TypeClass, (ch, id) => ch.HasEffect(id), _ =>
                    {
                        log.Add(J("f1276"));
                        return f;
                    });
                result = rows.Count > 0 ? 1 : 0;
                string Ints(IEnumerable<int> xs) => string.Join(",", xs);
                Eq("ids", Ints(after.GetProperty("ids").EnumerateArray().Select(x => x.GetInt32())), Ints(rows.Select(r => r.Spell)));
                Eq("rowitems", Ints(after.GetProperty("rowitems").EnumerateArray().Select(x => x.GetInt32())),
                    Ints(rows.Select(r => itemId[r.Scroll!])));
                var nodes = new List<string>();
                foreach (var r in rows)
                {
                    if (r.HeadingLevel is int h)
                        nodes.Add($"1 H{h}");
                    nodes.Add($"0 {(r.Pending ? " *" : "  ")}S{r.Spell:D3}");
                }
                Eq("nodes", string.Join("|", after.GetProperty("nodes").EnumerateArray().Select(x => $"{x[0].GetInt32()} {x[1].GetString()}")),
                    string.Join("|", nodes));
                break;
            }
            case "spend":
            {
                var it = cur.Items[c.GetProperty("item").GetInt32()];
                PodScrolls.Spend(cur, it, c.GetProperty("spell").GetInt32());
                if (!cur.Items.Contains(it))
                    log.Add(J("free", Idx(cur), itemId[it]));
                break;
            }
        }

        void Eq<T>(string what, T want, T got)
        {
            if (!EqualityComparer<T>.Default.Equals(want, got))
                d.Add($"{what}: want {want} got {got}");
        }
        if (result is int r0)
            Eq("result", c.GetProperty("result").GetInt32(), r0);
        Eq("order", string.Join(",", after.GetProperty("order").EnumerateArray().Select(x => x.GetInt32())),
            string.Join(",", party.Members.Select(ch => ch.Record[2] - '0')));
        Eq("cur", after.GetProperty("cur").GetInt32(), cur.Record[2] - '0');
        int mi = 0;
        foreach (var p in after.GetProperty("party").EnumerateArray())
        {
            var ch = party.Members.First(x => x.Record[2] - '0' == mi);
            Eq($"m{mi} memorised", p.GetProperty("memorised").GetString(), Convert.ToHexString(ch.Record, 0x1E, 141).ToLowerInvariant());
            Eq($"m{mi} items", string.Join(";", p.GetProperty("items").EnumerateArray().Select(x => string.Join(",", x.EnumerateArray().Select(y => y.GetInt32())))),
                string.Join(";", ch.Items.Select(it => $"{itemId[it]},{it[0x2F]},{it[0x35]},{it[0x3C]},{it[0x3D]},{it[0x3E]}")));
            mi++;
        }
        var want = c.GetProperty("calls").EnumerateArray().Select(x => x.GetRawText()).ToList();
        if (!want.SequenceEqual(log))
        {
            int k = 0;
            while (k < want.Count && k < log.Count && want[k] == log[k])
                k++;
            d.Add($"calls differ at {k}: want [{string.Join(" | ", want.Skip(k).Take(4))}] got [{string.Join(" | ", log.Skip(k).Take(4))}]");
        }
        return d;
    }
}
