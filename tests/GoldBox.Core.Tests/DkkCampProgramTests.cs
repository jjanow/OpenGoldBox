using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights of Krynn's camp and step rules against the program (tools/scripts/dkk_camp_oracle.py, fixture
/// dkk/program-v1.10/camp.json; docs/re/dkk-camp.md): the shared camp classes on <see cref="CreatureLayout.Dkk"/>,
/// <see cref="DkkCampFix"/>, <see cref="CampRest"/>, <see cref="CokOverland"/> and the 3D step.
/// </summary>
public class DkkCampProgramTests
{
    private const ushort Clock = 0x4BC6;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", "camp.json");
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
                Skip = "needs the private fixture dkk/program-v1.10/camp.json";
            else if (!DkkData.Present)
                Skip = DkkData.SkipReason;
        }
    }

    private static readonly Lazy<JsonDocument> Doc = new(() => JsonDocument.Parse(File.ReadAllText(File_!)));
    private static readonly Lazy<SpellTable> Table = new(() => DkkFight.Kit(DkkData.Open())!.Spells);

    private static IEnumerable<JsonElement> Part(string name) => Doc.Value.RootElement.GetProperty(name).EnumerateArray();
    private static int Int(JsonElement t, string name) => t.GetProperty(name).GetInt32();
    private static int[] Ints(JsonElement t, string name) => Ints(t.GetProperty(name));
    private static int[] Ints(JsonElement t) => [.. t.EnumerateArray().Select(x => x.GetInt32())];
    private static byte[] Hex(JsonElement t) => Convert.FromHexString(t.GetString()!);
    private static EclCharacter Record(JsonElement t) => new(Hex(t), EclProfiles.Dkk110.RecordSize, CreatureLayout.Dkk);

    private static EclCharacter[] Party(JsonElement t)
    {
        var recs = t.GetProperty("recs").EnumerateArray().Select(Record).ToArray();
        int i = 0;
        foreach (var list in t.GetProperty("effects").EnumerateArray())
        {
            foreach (var n in list.EnumerateArray())
                recs[i].Effects.Add([.. Ints(n).Select(v => (byte)v), 0, 0, 0, 0]);
            i++;
        }
        return recs;
    }

    private static EclMemory Memory(params EclCharacter[] members)
    {
        var m = new EclMemory(profile: EclProfiles.Dkk110);
        var p = new EclParty();
        p.Members.AddRange(members);
        p.CurrentIndex = 0;
        m.Party = p;
        m.StoreRaw(m.Profile.Cells.PartySize, (ushort)members.Length);
        return m;
    }

    private static void Cells(EclMemory m, int first, int[] values)
    {
        for (int i = 0; i < values.Length; i++)
            m.StoreRaw((ushort)(first + i), (ushort)values[i]);
    }

    private static int[] Cells(EclMemory m, int first, int count) => [.. Enumerable.Range(first, count).Select(a => (int)m.Read((ushort)a))];

    private static CampSpells Spells() => new(Table.Value, _ => false) { Cok = true, Dkk = true };

    private static void NoneBad(List<string> bad, int n) =>
        Assert.True(bad.Count == 0, $"{bad.Count} of {n}\n" + string.Join("\n", bad.Take(10)));

    /// <summary>The first difference of the members from the program's records and effect lists.</summary>
    private static string Compare(EclCharacter[] members, JsonElement o)
    {
        string why = "";
        var outs = o.GetProperty("recs").EnumerateArray().Select(Hex).ToArray();
        var effects = o.GetProperty("effects").EnumerateArray().ToArray();
        for (int i = 0; i < members.Length; i++)
        {
            for (int k = 0; k < outs[i].Length; k++)
                if (members[i].Record[k] != outs[i][k])
                {
                    why += $" member {i} +0x{k:X} {members[i].Record[k]} vs {outs[i][k]}";
                    break;
                }
            var got = string.Join("; ", members[i].Effects.Select(e => string.Join(",", e[..5])));
            var want = string.Join("; ", effects[i].EnumerateArray().Select(e => string.Join(",", Ints(e))));
            if (got != want)
                why += $" member {i} effects [{got}] vs [{want}]";
        }
        return why;
    }

    [OracleFact]
    public void Preparation_time_matches_the_program()
    {
        var bad = new List<string>();
        int n = 0, none = 0;
        foreach (var t in Part("prep"))
        {
            var c = Record(t.GetProperty("rec"));
            int m = Spells().PrepMinutes(c);
            if (m != Int(t, "minutes") || c[CampSpells.PrepHours] != Int(t, "hours"))
                bad.Add($"{n}: {m} / {c[CampSpells.PrepHours]} want {t.GetProperty("minutes")} / {t.GetProperty("hours")}");
            n++;
            none += m == 0 ? 1 : 0;
        }
        NoneBad(bad, n);
        Assert.True(n >= 50 && none is > 3 && none < n - 20, $"{n} trials, {none} without");
    }

    [OracleFact]
    public void Sort_matches_the_program()
    {
        int n = 0;
        foreach (var t in Part("sort"))
        {
            var c = Record(t.GetProperty("rec"));
            CampSpells.Sort(c);
            Assert.Equal(t.GetProperty("after").GetString(), Convert.ToHexString(c.Record, DkkRecord.CharacterSize, 74).ToLowerInvariant());
            n++;
        }
        Assert.True(n >= 20);
    }

    [OracleFact]
    public void Slots_left_match_the_program()
    {
        var spells = new CokCampSpells(Table.Value);
        var bad = new List<string>();
        int k = 0, compared = 0;
        foreach (var t in Part("slots"))
        {
            var c = Record(t.GetProperty("rec"));
            if (!DkkRecord.HasCaster(c.Record))
            {
                Assert.Equal((byte)0, spells.SlotsLeft(c, 0, 1, out _)); // the program answers an unset local; Memorize refuses before it
                continue;
            }
            foreach (var cell in t.GetProperty("cells").EnumerateArray())
            {
                var v = Ints(cell);
                if (spells.SlotsLeft(c, v[0], v[1], out var count) is not { } left)
                    continue; // no cleric level: the program's unset local, nobody asks
                compared++;
                if (left != v[2] || (count ?? 0xEE) != v[3])
                    bad.Add($"{k}: class {v[0]} level {v[1]}: {left}/{count} want {v[2]}/{v[3]}");
            }
            k++;
        }
        NoneBad(bad, compared);
        Assert.True(compared >= 400, $"{compared} compared");
    }

    [OracleFact]
    public void Memorize_s_table_and_moon_bonus_match_the_program()
    {
        var spells = new CokCampSpells(Table.Value);
        var bad = new List<string>();
        int k = 0;
        foreach (var t in Part("bonus"))
        {
            var c = Record(t.GetProperty("rec"));
            var m = Memory(c);
            Cells(m, CokMoons.PhaseCellBase + 1, Ints(t, "phases"));
            bool any = spells.HasSlots(c, m);
            if (!DkkRecord.HasCaster(c.Record))
            {
                Assert.False(any); // as above
                continue;
            }
            int bonus = spells.MoonBonus(c, m), want = Int(t, "bonus");
            if (any != (Int(t, "any") != 0) || bonus != want)
                bad.Add($"{k}: any {any} bonus {bonus} want {t.GetProperty("any")} {t.GetProperty("bonus")}");
            k++;
        }
        NoneBad(bad, k);
    }

    [OracleFact]
    public void Refusal_check_matches_the_program()
    {
        int k = 0;
        foreach (var t in Part("check"))
        {
            var c = Record(t.GetProperty("rec"));
            var m = Memory(c);
            m.StoreRaw(CampSpells.NoMagicCell(m), (ushort)Int(t, "area"));
            Assert.True(CampSpells.Check((CampActivity)Int(t, "activity"), c, m) == CampRefusal.None == (Int(t, "al") == 1), $"trial {k}");
            k++;
        }
        Assert.True(k >= 50);
    }

    private sealed class Ui(EclCharacter[] members, List<string> log) : ICampRestUi
    {
        public bool ChooseRestTime(RestTimeMenu menu) => true;
        public bool StopAsked() => false;
        public void ShowRestTime() { }
        public void PartyHealed(bool anyone)
        {
            log.Add("healed");
            if (anyone)
                log.Add("list");
        }
        public void Interrupted() => log.Add("text");
        public void Memorised(EclCharacter c, int spell) => log.Add($"mem {Array.IndexOf(members, c)} {spell}");
        public void Scribed(EclCharacter c, int spell) => log.Add($"scribe {Array.IndexOf(members, c)} {spell}");
    }

    private static string Line(JsonElement[] a) =>
        string.Join(" ", a.Select(x => x.ValueKind == JsonValueKind.Array ? string.Join(",", Ints(x)) : x.ToString()));

    [OracleFact]
    public void Rest_loop_clock_moons_and_effect_timers_match_the_program()
    {
        var bad = new List<string>();
        int n = 0, memorised = 0, gone = 0, held = 0;
        foreach (var t in Part("rest"))
        {
            n++;
            var o = t.GetProperty("out");
            var members = Party(t);
            var draws = new Queue<int>();
            var expected = new List<string>();
            foreach (var call in o.GetProperty("log").EnumerateArray())
            {
                var a = call.EnumerateArray().ToArray();
                if (a[0].GetString() == "dice")
                    foreach (int d in Ints(a[3]))
                        draws.Enqueue(d);
                else if (a[0].GetString() != "icon")
                    expected.Add(a[0].GetString() == "gone" ? $"gone {a[1]} {a[2]}" : Line(a));
            }
            var m = Memory(members);
            Cells(m, Clock, Ints(t, "clock"));
            Cells(m, CokMoons.PhaseCellBase + 1, Ints(t, "phases"));
            Cells(m, CokMoons.CounterCellBase + 1, Ints(t, "counters"));
            m.StoreRaw(CampRest.CotabSafeTicksCell, (ushort)Int(t, "safe"));
            m.StoreRaw(CampRest.CotabInterruptPercentCell, (ushort)Int(t, "percent"));
            Func<ushort, ushort> random = _ => (ushort)(draws.Dequeue() - 1);
            var fx = new EffectHandlers(random) { Cok = true, Dkk = true, Cotab = true, List = () => members, InCombat = false };
            var state = new CampState { Camping = true, HealTicks = (ushort)Int(t, "heal"), IntervalTicks = (ushort)Int(t, "interval") };
            Array.Copy(Ints(t, "restTime").Select(v => (ushort)v).ToArray(), state.RestTime, 7);
            var log = new List<string>();
            var rest = new CampRest(m, state, Spells(), random, (c, e) =>
            {
                log.Add($"gone {Array.IndexOf(members, c)} {e[0]}");
                c.Effects.RemoveAll(x => ReferenceEquals(x, e));
            }, c => fx.RestoreHitPoints(c, 1, false));
            bool got = rest.Run(new Ui(members, log), quiet: true, prepare: Int(t, "fixFlag") == 0);

            string why = got != (Int(o, "ax") != 0) ? " flag" : "";
            if (!log.SequenceEqual(expected))
                why += $" log [{string.Join("; ", log.Take(6))}] vs [{string.Join("; ", expected.Take(6))}]";
            void Same(string what, int[] mine)
            {
                if (!mine.SequenceEqual(Ints(o, what)))
                    why += $" {what} {string.Join(",", mine)} vs {string.Join(",", Ints(o, what))}";
            }
            Same("restTime", [.. state.RestTime.Select(v => (int)v)]);
            Same("clock", Cells(m, Clock, 7));
            Same("phases", Cells(m, CokMoons.PhaseCellBase + 1, 3));
            Same("counters", Cells(m, CokMoons.CounterCellBase + 1, 3));
            if (Int(t, "fixFlag") == 0) // under FIX the scribe finish answers an unset local: junk timers that finish nothing
                Same("timers", [.. state.PrepTimers.Take(members.Length).Select(v => (int)v)]);
            if (draws.Count != 0 || state.HealTicks != Int(o, "heal") || state.IntervalTicks != Int(o, "interval"))
                why += $" {draws.Count} draws left, heal {state.HealTicks}, interval {state.IntervalTicks}";
            why += Compare(members, o);
            memorised += expected.Any(e => e.StartsWith("mem")) ? 1 : 0;
            gone += expected.Any(e => e.StartsWith("gone")) ? 1 : 0;
            held += Int(t, "fixFlag");
            if (why.Length > 0)
                bad.Add($"trial {n}:{why}");
        }
        NoneBad(bad, n);
        Assert.True(n >= 150 && memorised >= 20 && gone >= 40 && held >= 20, $"{n} trials, {memorised} memorised, {gone} gone, {held} held");
    }

    [OracleFact]
    public void Moon_icons_match_the_program()
    {
        int n = 0;
        foreach (var t in Part("rest"))
        {
            var want = t.GetProperty("out").GetProperty("log").EnumerateArray().Select(a => a.EnumerateArray().ToArray())
                .Where(a => a[0].GetString() == "icon").Select(a => new KrynnMoonIcon(a[1].GetInt32(), a[2].GetInt32())).ToList();
            var m = Memory();
            Cells(m, CokMoons.PhaseCellBase + 1, Ints(t, "phases"));
            Cells(m, CokMoons.CounterCellBase + 1, Ints(t, "counters"));
            var got = new List<KrynnMoonIcon>();
            for (int night = 0; night < 3 && got.Count < want.Count; night++) // a trial rests two days at the most
                got.AddRange(CokMoons.Midnight(m));
            Assert.Equal(want, got);
            n += want.Count;
        }
        Assert.True(n >= 40);
    }

    [OracleFact]
    public void Fix_matches_the_program()
    {
        var bad = new List<string>();
        int n = 0, second = 0, raised = 0;
        foreach (var t in Part("fix"))
        {
            n++;
            var o = t.GetProperty("out");
            var members = Party(t);
            var draws = new Queue<int>();
            var expected = new List<string>();
            foreach (var call in o.GetProperty("log").EnumerateArray())
            {
                var a = call.EnumerateArray().ToArray();
                if (a[0].GetString() == "dice")
                    foreach (int d in Ints(a[3]))
                        draws.Enqueue(d);
                else
                    expected.Add(a[0].GetString() == "rest" ? "rest " + string.Join(",", Ints(a[2])) : Line(a));
            }
            var m = Memory(members);
            m.Party!.CurrentIndex = Int(t, "current");
            m.StoreRaw(CampSpells.NoMagicCell(m), (ushort)Int(t, "area"));
            Func<ushort, ushort> random = _ => (ushort)(draws.Dequeue() - 1);
            var fx = new EffectHandlers(random) { Cok = true, Dkk = true, Cotab = true, List = () => members, InCombat = false };
            var state = new CampState { Camping = true };
            Array.Copy(Ints(t, "restTime").Select(v => (ushort)v).ToArray(), state.RestTime, 7);
            var rests = new Queue<int>(Ints(t, "rests"));
            var log = new List<string>();
            var rest = new CampRest(m, state, Spells(), random, (_, _) => { }, _ => false);
            var fix = new DkkCampFix(rest, random)
            {
                AsProgram = true,
                RemoveEffect = (c, id, locked) =>
                {
                    int at = c.Effects.FindIndex(e => e[0] == id);
                    if (at < 0)
                        return;
                    c.Effects.RemoveAt(at);
                    log.Add($"gone {Array.IndexOf(members, c)} {id} {(locked ? 1 : 0)}");
                },
                CurseRoutine = c => log.Add($"curse {Array.IndexOf(members, c)}"),
                // the length of the program's text for each cure
                Message = (c, said) => log.Add($"said {(said == DkkCampFix.Said.SightRegained ? Int(t, "current") : Array.IndexOf(members, c))} {said switch
                {
                    DkkCampFix.Said.Healed => 9, DkkCampFix.Said.Flesh => 24, DkkCampFix.Said.Detoxified => 13,
                    DkkCampFix.Said.Raised => 29, DkkCampFix.Said.CurseRelieved => 22, _ => 13,
                }}"),
                HealHp = (c, k) => fx.RestoreHitPoints(c, k, false),
                Redraw = () => log.Add("list"),
                QuietRest = () =>
                {
                    log.Add("rest " + string.Join(",", state.RestTime));
                    return rests.Dequeue() != 0;
                },
            };
            bool interrupted = fix.Run(null!);
            string why = Int(t, "area") == 0 && interrupted != (Int(o, "flag") != 0) ? " flag" : ""; // no magic: the program leaves the flag unset
            if (!log.SequenceEqual(expected))
            {
                int at = log.Zip(expected).TakeWhile(p => p.First == p.Second).Count();
                why += $" log at {at}: [{string.Join("; ", log.Skip(at).Take(4))}] vs [{string.Join("; ", expected.Skip(at).Take(4))}]";
            }
            if (draws.Count != 0)
                why += $" {draws.Count} draws left";
            if (!state.RestTime.Select(v => (int)v).SequenceEqual(Ints(o, "restTime")))
                why += $" rest time {string.Join(",", state.RestTime)}";
            why += Compare(members, o);
            second += expected.Count(e => e.StartsWith("rest")) > 1 ? 1 : 0;
            raised += expected.Any(e => e.EndsWith(" 29")) ? 1 : 0;
            if (why.Length > 0)
                bad.Add($"trial {n}:{why}");
        }
        NoneBad(bad, n);
        Assert.True(n >= 150 && second >= 60 && raised >= 5, $"{n} trials, {second} with the second round, {raised} raised");
    }

    private static AreaLoop Loop(EclMemory m)
    {
        var vm = new EclVm(m, new ScriptedEclHost());
        return new AreaLoop(vm, new TurboPascalRandom(1), new NullUi());
    }

    private sealed class NullUi : IAreaUi
    {
        public bool Camp() => false;
        public void Bump() { }
        public GoldBox.Core.Doors.DoorAction? ChooseDoorAction(GoldBox.Core.Doors.DoorBarrier barrier, IReadOnlyList<GoldBox.Core.Doors.DoorAction> choices) =>
            throw new InvalidOperationException("Death Knights has no door menu");
        public void Message(AreaMessage message) { }
    }

    [OracleFact]
    public void Steps_on_the_map_and_overland_match_the_program()
    {
        var bad = new List<string>();
        int n = 0;
        foreach (var t in Part("step"))
        {
            bool overland = t.GetProperty("kind").GetString() == "overland";
            var m = Memory();
            Cells(m, Clock, Ints(t, "clock"));
            m.Position.Facing = (byte)Int(t, "facing");
            var at = Ints(t, "at");
            m.StoreRaw(0x7ECA, (ushort)Int(t, "search"));
            var loop = Loop(m);
            int[] after;
            if (overland)
            {
                m.GameMode = 3;
                Cells(m, CokOverland.CellX, at);
                loop.VmStep();
                after = [.. Cells(m, CokOverland.CellX, 2), .. Cells(m, 0x4BF0, 2)];
            }
            else
            {
                m.GameMode = 4;
                (m.Position.X, m.Position.Y) = ((byte)at[0], (byte)at[1]);
                loop.Move();
                after = [m.Position.X, m.Position.Y];
            }
            int[] want = overland ? [.. Ints(t, "after"), .. Ints(t, "from")] : Ints(t, "after");
            if (!after.SequenceEqual(want) || !Cells(m, Clock, 7).SequenceEqual(Ints(t, "clockAfter")))
                bad.Add($"{n}: {(overland ? "overland" : "map")} {string.Join(",", at)} facing {m.Position.Facing}: {string.Join(",", after)} want {string.Join(",", want)}; clock {string.Join(",", Cells(m, Clock, 7))} want {string.Join(",", Ints(t, "clockAfter"))}");
            n++;
        }
        NoneBad(bad, n);
        Assert.True(n >= 80);
    }

    [OracleFact]
    public void The_forward_key_s_edge_cell_matches_the_program()
    {
        int n = 0, edges = 0;
        foreach (var t in Part("forward"))
        {
            var at = Ints(t, "at");
            var m = Memory();
            m.GameMode = 4;
            (m.Position.X, m.Position.Y, m.Position.Facing) = ((byte)at[0], (byte)at[1], (byte)Int(t, "facing"));
            var loop = Loop(m);
            loop.SetMap(new AreaMap(Hex(t.GetProperty("planes"))));
            loop.Vm.ForwardKey((byte)loop.Map!.Passage(at[0], at[1], m.Position.Facing)); // AreaLoop.Execute's call
            Assert.Equal((Int(t, "edge"), Ints(t, "after")[0], Ints(t, "after")[1]), (m.Read(0x7ED5), m.Position.X, m.Position.Y));
            n++;
            edges += Int(t, "edge");
        }
        Assert.True(n >= 50 && edges >= 5);
    }
}
