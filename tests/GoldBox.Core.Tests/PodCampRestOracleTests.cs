using GoldBox.Core.Shell;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's rest unit (<see cref="PodClock"/>, <see cref="PodCamp"/>, <see cref="PodCampRest"/>; docs/re/pod-camp.md)
/// against the program run under unicorn (tools/scripts/pod_camp_oracle.py; private fixture
/// tests/fixtures-private/pod/program-v1.10/camp_rest.json): PoD tpov_00b2:02e7 (clock + effect timeout :0000),
/// :038a (rest-time decrement, carry :02b5 / :01e9) and the rest loop :0b81 with its ticks :0705, :09d8, :0a8f and
/// finishing steps :07c4, :08a2. Each case's clock bytes, rest time, counters, effect flags, timers, records, effect
/// and item lists after it, the result and the routines it called, in order.
/// <para>PoD routines confirmed here (docs/re/pod-camp.md), one per line:
/// PoD tpov_00b2:0000 effect timeout; PoD tpov_00b2:01e9 carry; PoD tpov_00b2:02b5 rest-time carry;
/// PoD tpov_00b2:02e7 clock; PoD tpov_00b2:038a rest-time borrow; PoD tpov_00b2:05f1 rest-time menu;
/// PoD tpov_00b2:0705 heal tick; PoD tpov_00b2:07c4 memorise step; PoD tpov_00b2:08a2 scribe step;
/// PoD tpov_00b2:09d8 preparation tick; PoD tpov_00b2:0a8f hourly tick; PoD tpov_00b2:0b81 rest loop;
/// PoD tpov_006b:0000 preparation time; PoD tpov_006b:0165 Memorize's No; PoD tpov_006b:01a9 scroll marks off;
/// PoD tpov_006b:025f slots left; PoD tpov_006b:07c0 rest for preparation; PoD tpov_006b:086a sort;
/// PoD tpov_006b:156e difficulty; PoD tpov_006b:15fa game speed;
/// PoD tpov_006b:26f2 FIX, with PoD tpov_006b:1807, PoD tpov_006b:187f, PoD tpov_006b:189f, PoD tpov_006b:1a4e,
/// PoD tpov_006b:1b34, PoD tpov_006b:1b93, PoD tpov_006b:1d63, PoD tpov_006b:1f85, PoD tpov_006b:20c8,
/// PoD tpov_006b:25bd; PoD tpov_006b:2829 camp menu, PoD tpov_006b:0221 scroll marks off, PoD tpov_006b:172b Alter,
/// PoD tpov_006b:03be activity check.</para>
/// </summary>
public class PodCampRestOracleTests
{
    private static readonly string? FixturePath = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "camp_rest.json");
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
                Skip = "needs the private fixture tests/fixtures-private/pod/program-v1.10/camp_rest.json";
        }
    }

    /// <summary>
    /// The program's rest-time menu loop <c>tpov_00b2:05f1</c> over the shell's menu on PoD's clock: the line shown with
    /// the highlighted word, a pick (word codes Rest 0 .. Exit 6 in the shell's order; the extended keys as the program
    /// takes them: Up = Add, Down = Subtract, Left / Right nothing, any other Exit) until Rest or Exit. The oracle
    /// checks the menu's arithmetic on PoD's limits; the shell's own keys (Left / Right move the word) are not the program's.
    /// </summary>
    private static bool RestMenu(RestTimeMenu menu, Func<(int Code, bool Extended)> pick, Action<int> show)
    {
        while (true)
        {
            show(menu.Selected);
            var (code, ext) = pick();
            RestTimeMenu.Key? key = ext
                ? code switch { 0x48 => RestTimeMenu.Key.Up, 0x50 => RestTimeMenu.Key.Down, 0x4B or 0x4D => null, _ => RestTimeMenu.Key.Exit }
                : GoldBox.Core.Shell.ShellRest.Key(code);
            if (key is { } k && menu.Press(k) is { } r)
                return r;
        }
    }

    private sealed class Ui(List<string> log, JsonElement c) : ICampRestUi
    {
        private int _key, _ask;
        public Func<EclCharacter, int> Index { get; set; } = _ => -1;

        /// <summary>The rest-time menu (the shell's on PoD's clock, <see cref="RestTimeMenu.Pod"/>): the oracle's line and
        /// menu, then its answer.</summary>
        public bool ChooseRestTime(RestTimeMenu menu)
        {
            log.Add("show");
            log.Add("menu");
            return c.GetProperty("menu").GetInt32() != 0;
        }

        public bool StopAsked()
        {
            var keys = c.GetProperty("keys");
            int k = _key < keys.GetArrayLength() ? keys[_key].GetInt32() : 0;
            _key++;
            if (k == 0)
                return false;
            var stop = c.GetProperty("stop");
            bool yes = stop[_ask++ % stop.GetArrayLength()].GetInt32() != 0;
            log.Add("show");
            log.Add($"ask {(yes ? 1 : 0)}");
            return yes;
        }

        public void ShowRestTime() => log.Add("show");

        public void PartyHealed(bool anyone) => PartyHealed(anyone, true);

        public void PartyHealed(bool anyone, bool showRestTime)
        {
            if (showRestTime)
                log.Add("show");
            if (anyone)
                log.Add("redraw");
            log.Add("pause");
        }

        public void Memorised(EclCharacter ch, int spell)
        {
            log.Add("show");
            log.Add($"spellmsg {Index(ch)} {spell}");
        }

        public void Scribed(EclCharacter ch, int spell)
        {
            log.Add("show");
            log.Add($"spellmsg {Index(ch)} {spell}");
        }

        public void Interrupted()
        {
            log.Add("pause");
            log.Add("show");
        }
    }

    /// <summary>The shell's questions answered by a script: the menu line by <paramref name="menuLine"/> (the words shown and
    /// the line's keys), everything else as nothing.</summary>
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

    private static readonly HashSet<string> Unlogged = ["text", "d1a", "f9d", "window"];

    [OracleFact]
    public void Rest_unit_matches_the_program_PoD_tpov_00b2()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FixturePath!));
        var levels = doc.RootElement.GetProperty("levels").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var classes = doc.RootElement.GetProperty("classes").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        var fails = new List<string>();
        int n = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var diffs = RunCase(c, levels, classes);
            if (diffs.Count > 0 && fails.Count < 8)
                fails.Add($"case {n} ({c.GetProperty("op").GetString()}): {string.Join("; ", diffs.Take(4))}");
            n++;
        }
        Assert.True(n >= 2100, $"only {n} cases");
        Assert.True(fails.Count == 0, string.Join("\n", fails));
    }

    /// <param name="realSpend">The scroll spend run as PoD has it (<see cref="PodScrolls.Spend"/>, the item's other
    /// bytes from the case's "b"; the free logged), for pod_camp_magic_oracle.py's rest cases.</param>
    internal static List<string> RunCase(JsonElement c, int[] levels, int[] classes, bool realSpend = false)
    {
        var m = new EclMemory(profile: EclProfiles.Pod110);
        foreach (var kv in c.GetProperty("g").EnumerateObject())
            m.PodGlobals[Convert.ToInt32(kv.Name, 16)] = (byte)kv.Value.GetInt32();
        var ds = c.GetProperty("ds");
        m.GameMode = ds.TryGetProperty("880c", out var gm) ? (byte)gm.GetInt32() : (byte)0;
        bool fix = ds.TryGetProperty("ae64", out var fx) && fx.GetInt32() != 0;
        var party = new EclParty();
        var before = new List<byte[]>();
        var effId = new Dictionary<byte[], int>(ReferenceEqualityComparer.Instance);
        var itemId = new Dictionary<byte[], int>(ReferenceEqualityComparer.Instance);
        var readable = new HashSet<byte[]>(ReferenceEqualityComparer.Instance);
        foreach (var p in c.GetProperty("party").EnumerateArray())
        {
            var rec = new byte[0x1FE];
            foreach (var kv in p.GetProperty("rec").EnumerateObject())
                rec[Convert.ToInt32(kv.Name, 16)] = (byte)kv.Value.GetInt32();
            var ch = new EclCharacter(rec, 0x1FE);
            int j = 0;
            foreach (var e in p.GetProperty("effects").EnumerateArray())
            {
                int mins = e[1].GetInt32();
                var b = new byte[EclCharacter.EffectRecordSize];
                b[0] = (byte)e[0].GetInt32();
                b[1] = (byte)mins;
                b[2] = (byte)(mins >> 8);
                ch.Effects.Add(b);
                effId[b] = j++;
            }
            j = 0;
            foreach (var it in p.GetProperty("items").EnumerateArray())
            {
                var b = new byte[EclCharacter.ItemRecordSize];
                int k = 0;
                foreach (var s in it.GetProperty("scroll").EnumerateArray())
                    b[0x3C + k++] = (byte)s.GetInt32();
                if (realSpend && it.TryGetProperty("b", out var bytes))
                    foreach (var kv in bytes.EnumerateObject())
                        b[Convert.ToInt32(kv.Name, 16)] = (byte)kv.Value.GetInt32();
                if (it.GetProperty("readable").GetBoolean())
                    readable.Add(b);
                ch.Items.Add(b);
                itemId[b] = j++;
            }
            party.Members.Add(ch);
            before.Add((byte[])rec.Clone());
        }
        m.Party = party;
        var state = new CampState();
        var rest = c.GetProperty("rest");
        for (int i = 0; i < 7; i++)
            state.RestTime[i] = (ushort)rest[i].GetInt32();
        state.HealTicks = (ushort)c.GetProperty("healTicks").GetInt32();
        state.IntervalTicks = (ushort)c.GetProperty("interval").GetInt32();
        int f = 0;
        foreach (var x in c.GetProperty("flags").EnumerateArray())
            state.EffectFlags[f++] = (byte)x.GetInt32();
        f = 0;
        foreach (var x in c.GetProperty("timers").EnumerateArray())
            state.PrepTimers[f++] = (byte)x.GetInt32();

        var log = new List<string>();
        int Idx(EclCharacter ch) => party.Members.IndexOf(ch);
        void Remove(EclCharacter ch, byte[] e)
        {
            log.Add($"remove {Idx(ch)} {effId[e]} {e[0]}");
            ch.Effects.Remove(e);
        }
        var heal = c.GetProperty("heal");
        string op = c.GetProperty("op").GetString()!;
        bool HealBy(EclCharacter ch, int k, bool withCount)
        {
            int i = Idx(ch);
            log.Add(withCount ? $"heal {i} {k}" : $"heal {i}");
            bool yes = heal[i].GetInt32() != 0;
            if (yes) // the oracle's model of tpov_00e2:212c
                ch.Record[0x1FC] = (byte)Math.Min(ch.Record[0x1FC] + k, ch.Record[0xB2]);
            return yes;
        }
        var dice = c.GetProperty("dice");
        int diceI = 0;
        var rester = new PodCampRest(m, state, id => levels[id])
        {
            Heal = ch => HealBy(ch, 1, op == "fix"),
            Dice = (count, sides) =>
            {
                log.Add($"dice {count} {sides}");
                return dice[diceI++ % dice.GetArrayLength()].GetInt32();
            },
            RemoveEffect = Remove,
            Readable = readable.Contains,
            SpendScroll = realSpend ? (ch, it, sp) =>
            {
                log.Add($"spend {Idx(ch)} {itemId[it]} {sp}");
                PodScrolls.Spend(ch, it, sp);
                if (!ch.Items.Contains(it))
                    log.Add($"free {Idx(ch)} {itemId[it]}");
            } : (ch, it, sp) =>
            {
                log.Add($"spend {Idx(ch)} {itemId[it]} {sp}");
                for (int k = 0; k < 3; k++)
                    if ((it[0x3C + k] & 0x7F) == sp)
                    {
                        it[0x3C + k] = 0;
                        break;
                    }
            },
            Fix = fix,
            AsProgram = realSpend,
        };
        var ui = new Ui(log, c) { Index = Idx };
        var magic = new PodCampMagic(id => classes[id], id => levels[id]) { Readable = readable.Contains };
        var first = party.Members[0];
        int result = 0, var = -1;
        bool year = false, compareResult = true;
        switch (op)
        {
            case "clock":
                year = PodClock.Advance(m, state, c.GetProperty("unit").GetInt32(), c.GetProperty("count").GetInt32(), Remove);
                break;
            case "dec":
                year = PodClock.Decrement(state, c.GetProperty("count").GetInt32(), c.GetProperty("unit").GetInt32(), party.Members);
                break;
            case "rest":
                result = rester.Run(ui, c.GetProperty("display").GetInt32() != 0) ? 1 : 0;
                year = rester.YearCarried;
                break;
            case "prepmin":
                result = magic.PrepMinutes(first);
                break;
            case "clear":
                PodCampMagic.ClearPending(first);
                compareResult = false;
                break;
            case "clearscroll":
                magic.ClearScrollMarks(first);
                compareResult = false;
                break;
            case "slotsleft":
                result = magic.SlotsLeft(first, c.GetProperty("cls").GetInt32(), c.GetProperty("level").GetInt32(), out var);
                break;
            case "sort":
                PodCampMagic.SortMemorised(first);
                compareResult = false;
                break;
            case "restmenu":
            case "speed":
            case "difficulty":
            {
                var picks = c.GetProperty("picks");
                int exit = c.GetProperty("exit").GetInt32(), pi = 0;
                (int, bool) Next(IReadOnlyList<int>? offered)
                {
                    var (al, ext) = pi < picks.GetArrayLength() ? (picks[pi][0].GetInt32(), picks[pi][1].GetInt32() != 0) : (exit, false);
                    pi++;
                    if (offered is not null && !ext && !offered.Contains(al))
                        al = exit; // the oracle's rule: only the words on the menu can be picked
                    log.Add($"pick {al} {(ext ? 1 : 0)}");
                    return (al, ext);
                }
                if (op == "restmenu")
                    result = RestMenu(RestTimeMenu.Pod(state, party.Members), () =>
                    {
                        log.Add("menuwin");
                        return Next(null);
                    }, sel => log.Add($"show {sel}")) ? 1 : 0;
                else if (op == "speed")
                {
                    // The shell's speed menu (ShellAlter.Speed on SpeedRule.Pod) driven by the program's picks: each round
                    // the words offered, a word code or an extended key (Down faster, Up slower, Escape Exit, any other
                    // nothing: the program's next round).
                    var shell = new ScriptedShell((words, keys) =>
                    {
                        var offered = words.Select(w => ShellAlter.SpeedWords.ToList().IndexOf(w)).ToList();
                        while (true)
                        {
                            foreach (var o in offered)
                                log.Add($"item {o}");
                            var (al, ext) = Next(offered);
                            if (!ext)
                                return offered.IndexOf(al);
                            if (al == 0x50)
                                return keys.Down;
                            if (al == 0x48)
                                return keys.Up;
                            if (al == 0x1B)
                                return null;
                        }
                    });
                    ShellAlter.Speed(shell, SpeedRule.Pod(m), _ => { });
                    log.Add("pause");
                }
                else
                {
                    // The shell's LEVEL (ShellAlter.Level on DifficultyRule.Pod): one pick, a word 0..4 sets the level, Exit
                    // (5) keeps it, an extended key goes to the member keys and keeps it.
                    var shell = new ScriptedShell((words, keys) =>
                    {
                        log.Add("menuwin");
                        var (al, ext) = Next(null);
                        return ext ? ShellMenuKeys.Member(al) : al;
                    });
                    ShellAlter.Level(shell, DifficultyRule.Pod(m), k =>
                    {
                        log.Add("portrait");
                        log.Add($"hotkey {k}");
                        log.Add("portrait");
                    });
                }
                compareResult = op == "restmenu";
                break;
            }
            case "camp":
            case "alter":
            {
                var picks = c.GetProperty("picks");
                int exit = c.GetProperty("exit").GetInt32(), pi = 0;
                (int, bool) Next(IReadOnlyList<int>? offered)
                {
                    var (al, ext) = pi < picks.GetArrayLength() ? (picks[pi][0].GetInt32(), picks[pi][1].GetInt32() != 0) : (exit, false);
                    pi++;
                    if (offered is not null && !ext && !offered.Contains(al))
                        al = exit;
                    log.Add($"pick {al} {(ext ? 1 : 0)}");
                    return (al, ext);
                }
                void Hot(int k)
                {
                    log.Add("portrait");
                    log.Add($"hotkey {k}");
                    log.Add("portrait");
                }
                bool Ends(string name)
                {
                    log.Add(name);
                    return c.TryGetProperty("ends", out var en) && en.GetProperty(name).GetInt32() != 0;
                }
                if (op == "camp")
                {
                    log.Add("ec_2ed1");
                    log.Add("title");
                    var stop = c.GetProperty("stop");
                    // The shell's camp (ShellCamp.Run between PoD's entry and exit, PodCampMenu.Run) driven by the program's
                    // picks: its words as the program's codes (no LOAD on PoD: Save 0, View 1, Magic 2, Rest 3, Alter 4,
                    // Fix 5, Exit 6), the codes offered logged as the program's menu items; Escape leaves, another extended
                    // key goes to the member keys (the program's hot-key handler).
                    var menu = new PodCampMenu(m, state) { Readable = readable.Contains };
                    bool quit = false;
                    var codeOf = new Dictionary<string, int>
                    {
                        ["SAVE"] = PodCampMenu.Save, ["VIEW"] = PodCampMenu.View, ["MAGIC"] = PodCampMenu.Magic,
                        ["REST"] = PodCampMenu.Rest, ["ALTER"] = PodCampMenu.Alter, ["FIX"] = PodCampMenu.Fix,
                        ["EXIT"] = PodCampMenu.Exit,
                    };
                    var shell = new ScriptedShell((words, keys) =>
                    {
                        var offered = words.Select(w => codeOf[w]).ToList();
                        while (true)
                        {
                            foreach (var o in offered)
                                log.Add($"item {o}");
                            var (al, ext) = Next(offered);
                            if (ext)
                                return al == 0x1B ? null : ShellMenuKeys.Member(al);
                            return offered.IndexOf(al);
                        }
                    });
                    result = menu.Run(shell, new CampRules
                    {
                        Save = () =>
                        {
                            log.Add("save");
                            bool yes = stop[0].GetInt32() != 0;
                            log.Add($"ask {(yes ? 1 : 0)}");
                            if (yes)
                            {
                                log.Add("quit");
                                quit = true;
                            }
                        },
                        Ended = () => false, // the oracle's quit stub returns: the menu goes on
                        View = () => log.Add("view"),
                        Magic = () => Ends("magic"),
                        Rest = () => Ends("preprest"),
                        Alter = () => log.Add("altermenu"),
                        Fix = () => Ends("fixcmd"),
                        RestOffered = () => !menu.RestCertain(),
                        MemberKey = Hot,
                    }) ? 1 : 0;
                    _ = quit;
                    log.Add("redrawall");
                    log.Add("pause");
                    log.Add("menuclose");
                }
                else
                {
                    // The shell's Alter (ShellAlter.Run with PoD's rules as PodHostScreens.Alter builds them) driven by the
                    // program's picks: its codes Order 0 .. Level 4, Exit 5 (the shell's Exit is word 6, after ANIM), a code
                    // past Exit nothing; Escape leaves, another extended key goes to the member keys. The speed and level
                    // menus are logged as the program's stubs.
                    var shell = new ScriptedShell((words, keys) =>
                    {
                        if (words.All(ShellAlter.SpeedWords.Contains))
                        {
                            log.Add("speedmenu");
                            return null;
                        }
                        if (words.SequenceEqual(ShellAlter.LevelWords))
                        {
                            log.Add("diffmenu");
                            return null;
                        }
                        while (true)
                        {
                            log.Add("menuwin");
                            var (al, ext) = Next(null);
                            if (ext)
                                return al == 0x1B ? null : ShellMenuKeys.Member(al);
                            if (al < 5)
                                return al;
                            if (al == 5)
                                return (int)ShellAlter.Entry.Exit;
                        }
                    });
                    ShellAlter.Run(shell, new AlterRules
                    {
                        Order = () => log.Add("order"),
                        Drop = () =>
                        {
                            if (m.PodGlobals[PodClock.PartySizeGlobal] > 1)
                                log.Add("drop");
                        },
                        Icon = () =>
                        {
                            log.Add("alter3");
                            log.Add("ec_2ed1");
                        },
                        Speed = SpeedRule.Pod(m),
                        Level = DifficultyRule.Pod(m),
                        Animation = AnimationRule.Memory(m),
                        MemberKey = Hot,
                    });
                    compareResult = false;
                }
                break;
            }
            case "check":
                result = PodCampCheck.Allowed(m, first, c.GetProperty("activity").GetInt32(), out var why) ? 1 : 0;
                if (why != PodCampCheck.Refusal.None)
                    log.Add("fixmsg 0 -1");
                break;
            case "fix":
            {
                var fixer = new PodCampFix(rester)
                {
                    AsProgram = true,
                    RemoveEffect = (ch, id, _) =>
                    {
                        int i = ch.Effects.FindIndex(e => e[0] == id);
                        log.Add($"remove {Idx(ch)} {(i >= 0 ? effId[ch.Effects[i]] : -1)} {id}");
                        if (i >= 0)
                            ch.Effects.RemoveAt(i);
                    },
                    CastRestoration = ch =>
                    {
                        log.Add($"cast {Idx(ch)} 102");
                        for (int k = 0; k < 7; k++)
                            if (ch.Record[0x151 + k] < ch.Record[0x15F + k])
                            {
                                ch.Record[0x151 + k]++;
                                break;
                            }
                    },
                    RemoveCurseRoutine = ch => log.Add($"uncurse {Idx(ch)}"),
                    Recalc = (ch, k) => log.Add($"recalc {Idx(ch)} {k}"),
                    Said = (ch, msg) => log.Add($"fixmsg {Idx(ch)} {(int)msg}"),
                    HealHp = (ch, k) => HealBy(ch, k, true),
                    Dice = rester.Dice,
                    Redraw = () =>
                    {
                        log.Add("redraw");
                        log.Add("redrawall");
                    },
                    Current = () => party.Members[0],
                };
                result = fixer.Run(ui) ? 1 : 0;
                year = rester.YearCarried;
                break;
            }
            case "preprest":
                result = magic.RestForPreparation(rester, ui) ? 1 : 0;
                log.Add("redrawall");
                year = rester.YearCarried;
                break;
        }

        var d = new List<string>();
        var after = c.GetProperty("after");
        void Eq<T>(string what, T want, T got)
        {
            if (!EqualityComparer<T>.Default.Equals(want, got))
                d.Add($"{what}: want {want} got {got}");
        }
        string Ints(IEnumerable<int> xs) => string.Join(",", xs);
        Eq("clock", Ints(after.GetProperty("clock").EnumerateArray().Select(x => x.GetInt32())),
            Ints(m.PodGlobals.Slice(4, 7).ToArray().Select(x => (int)x)));
        Eq("rest", Ints(after.GetProperty("rest").EnumerateArray().Select(x => x.GetInt32())), Ints(state.RestTime.Select(x => (int)x)));
        Eq("mode", after.GetProperty("mode").GetInt32(), (int)m.GameMode);
        Eq("speed", after.GetProperty("speed").GetInt32(), (int)m.PodGlobals[0x11]);
        Eq("difficulty", after.GetProperty("difficulty").GetInt32(), (int)m.PodGlobals[0x26]);
        Eq("healTicks", after.GetProperty("healTicks").GetInt32(), (int)state.HealTicks);
        Eq("interval", after.GetProperty("interval").GetInt32(), (int)state.IntervalTicks);
        Eq("resting", after.GetProperty("resting").GetInt32(), rester.Resting ? 1 : 0);
        Eq("year", after.GetProperty("year").GetInt32() != 0, year);
        Eq("flags", after.GetProperty("flags").GetString(), Convert.ToHexString(state.EffectFlags).ToLowerInvariant());
        if (!fix && op != "fix") // PoD tpov_00b2:08a2 returns an unset local under FIX: the program's timers are stack leftovers
            Eq("timers", Ints(after.GetProperty("timers").EnumerateArray().Select(x => x.GetInt32())),
                Ints(state.PrepTimers.Take(party.Members.Count).Select(x => (int)x)));
        if (compareResult)
            Eq("result", c.GetProperty("result").GetInt32(), result);
        if (c.TryGetProperty("var", out var wantVar))
            Eq("var", wantVar.GetInt32(), var);
        int mi = 0;
        foreach (var p in after.GetProperty("party").EnumerateArray())
        {
            var ch = party.Members[mi];
            if (p.TryGetProperty("recdiff", out var recdiff))
            {
                var wantRec = (byte[])before[mi].Clone();
                foreach (var kv in recdiff.EnumerateObject())
                    wantRec[Convert.ToInt32(kv.Name, 16)] = (byte)kv.Value.GetInt32();
                var diff = Enumerable.Range(0, 0x1FE).Where(i => wantRec[i] != ch.Record[i])
                    .Select(i => $"{i:X}:{wantRec[i]}/{ch.Record[i]}").ToList();
                if (diff.Count > 0)
                    d.Add($"m{mi} rec (want/got) {string.Join(" ", diff.Take(8))}");
            }
            Eq($"m{mi} age", p.GetProperty("age").GetInt32(), (int)ch.Word(GameClock.AgeOffset));
            Eq($"m{mi} prep", p.GetProperty("prep").GetInt32(), (int)ch.Record[0xAB]);
            if (p.TryGetProperty("memorised", out var mem))
                Eq($"m{mi} memorised", mem.GetString(), Convert.ToHexString(ch.Record, 0x1E, 141).ToLowerInvariant());
            if (p.TryGetProperty("known", out var known))
                Eq($"m{mi} known", Ints(known.EnumerateArray().Select(x => x.GetInt32())),
                    Ints(Enumerable.Range(1, 0x75).Where(i => ch.Record[0xB2 + i] != 0)));
            Eq($"m{mi} effects", string.Join(";", p.GetProperty("effects").EnumerateArray().Select(e => $"{e[0]},{e[1]},{e[2]}")),
                string.Join(";", ch.Effects.Select(e => $"{effId[e]},{e[0]},{e[1] | e[2] << 8}")));
            Eq($"m{mi} items", string.Join(";", p.GetProperty("items").EnumerateArray().Select(it => Ints(it.EnumerateArray().Select(x => x.GetInt32())))),
                string.Join(";", ch.Items.Select(it => Ints(new int[] { it[0x3C], it[0x3D], it[0x3E] }))));
            mi++;
        }
        var want = c.GetProperty("calls").EnumerateArray()
            .Select(x => string.Join(" ", x.EnumerateArray().Select(y => y.ValueKind == JsonValueKind.String ? y.GetString() : y.GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture))))
            .Where(s => !Unlogged.Contains(s)).ToList();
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
