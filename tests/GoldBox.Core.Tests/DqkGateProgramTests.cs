using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen's script routines the other fixtures left to reading, against her program (tools/scripts/dqk_gate_oracle.py, fixture
/// dqk/program-v1.1/gate.json.gz): the cells with a rule of their own, DAMAGE, the monsters of a fight, the way ahead, TREASURE, a step's clock.
/// </summary>
public sealed class DqkGateProgramTests
{
    private const string Where = "dqk/program-v1.1/gate.json.gz";

    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", Where) is var p && File.Exists(p))
                return p;
        return null;
    }

    private sealed class GateFactAttribute : FactAttribute
    {
        public GateFactAttribute()
        {
            if (Fixture() is null)
                Skip = "needs the private fixture " + Where;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() =>
    {
        using var z = new GZipStream(File.OpenRead(Fixture()!), CompressionMode.Decompress);
        return JsonDocument.Parse(z).RootElement;
    });

    private static JsonElement[] Rows(string kind, int least)
    {
        var rows = Root.Value.GetProperty(kind).EnumerateArray().ToArray();
        Assert.True(rows.Length >= least, $"{kind}: {rows.Length}");
        return rows;
    }

    private static int[] Ints(JsonElement x) => [.. x.EnumerateArray().Select(v => v.GetInt32())];

    private static EclMemory Memory(AreaMap? map = null)
    {
        var m = new EclMemory(profile: EclProfiles.Dqk11);
        if (map is not null)
            (m.DqkMapSize, m.DqkBackdropBits) = ((map.Width, map.Height), map.BackdropBits);
        return m;
    }

    private static IEnumerable<(AreaMap Map, int[] Case)> OnMaps(string kind)
    {
        foreach (var x in Rows(kind, 6))
        {
            var map = new AreaMap(Convert.FromHexString(x.GetProperty("planes").GetString()!), x.GetProperty("w").GetInt32(), x.GetProperty("h").GetInt32())
                { OneBitBarriers = true };
            foreach (var c in x.GetProperty("cases").EnumerateArray())
                yield return (map, Ints(c));
        }
    }

    // ---- cells

    /// <summary>0x40B57: $0010, $0011, $0023, $002D, $0032, $0034, $0035 and $003D, the square's backdrop bits (0x610E7), whatever the cell itself holds.</summary>
    [GateFact]
    public void The_cells_read_with_a_rule_40B57()
    {
        foreach (var (map, v) in OnMaps("read"))
        {
            var m = Memory(map);
            m.Party = new EclParty();
            for (int k = 0; k < v[2]; k++)
                m.Party.Members.Add(new EclCharacter(new byte[DqkRecord.Size], DqkRecord.Size, CreatureLayout.Dqk));
            if (v[1] >= 0)
                m.Party.Members[v[1]].Effects.Add([5, 0, 0, 0, 0, 0, 0, 0, 0]);
            m.PodGlobals[0x21] = (byte)v[0];
            m.PodGlobals[0x3C] = 0xEE;
            var p = m.Position;
            (p.X, p.Y, p.Facing, p.WallAhead, p.EventByte) = ((byte)v[3], (byte)v[4], (byte)v[5], (byte)v[6], (byte)v[7]);
            var ours = new[] { 0x10, 0x11, 0x23, 0x2D, 0x32, 0x34, 0x35, 0x3D }.Select(a => (int)m.ReadTyped((ushort)a, 1));
            Assert.True(v[8..].SequenceEqual(ours), $"{string.Join(" ", v)} / ours {string.Join(" ", ours)}");
        }
    }

    /// <summary>The live way: a game's map answers $003D.</summary>
    [DqkFact]
    public void The_games_map_answers_003D()
    {
        var g = Game();
        g.Load3DMap(62);
        var map = g.Map!;
        var seen = new HashSet<int>();
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                (g.Memory.Position.X, g.Memory.Position.Y) = ((byte)x, (byte)y);
                int b = map.Planes[3 * map.Width * map.Height + y * map.Width + x], bits = (b >> 2 & 2) | (b >> 1 & 1);
                Assert.Equal(bits, g.Memory.ReadTyped(0x3D, 1));
                seen.Add(bits);
            }
        Assert.Contains(2, seen); // what script 62 asks for (0x81AA)
        Assert.Contains(0, seen);
    }

    /// <summary>Each compare of $003D in the shipped scripts, on squares of the shipped maps: the instruction after its IF runs or is skipped by the square's bits.</summary>
    [DqkFact]
    public void The_scripts_compares_of_003D_follow_the_square()
    {
        var g = Game();
        var squares = new Dictionary<int, (int Map, byte X, byte Y)>();
        for (int id = 0; id < 256; id++)
            if (g.LoadMap(id) is { } map)
                for (int y = 0; y < map.Height; y++)
                    for (int x = 0; x < map.Width; x++)
                        squares.TryAdd(map.BackdropBits(x, y), (id, (byte)x, (byte)y));
        Assert.True(squares.ContainsKey(0) && squares.ContainsKey(1) && squares.ContainsKey(2), string.Join(' ', squares.Keys));
        // script, the COMPARE's address, the number, the IF (ecl.py --vm dqk dis)
        (int Script, int Pc, int Number, string If)[] compares =
        [
            (14, 0x8169, 2, "EQ"), (15, 0x90A0, 2, "EQ"), (34, 0x9411, 2, "NE"), (46, 0x80AE, 2, "EQ"), (46, 0x80DA, 0, "EQ"), (46, 0x8158, 1, "EQ"),
            (46, 0x8514, 0, "EQ"), (46, 0x9066, 2, "NE"), (46, 0x909C, 1, "EQ"), (50, 0x9F21, 1, "GT"), (52, 0xA2DC, 2, "NE"), (62, 0x81AA, 2, "EQ"),
            (62, 0x81B7, 0, "EQ"), (62, 0x81FE, 2, "EQ"), (62, 0x82F8, 2, "NE"), (62, 0x8BA8, 0, "EQ"), (65, 0x8644, 2, "NE"), (65, 0x8AB8, 0, "EQ"), (65, 0x92CE, 0, "NE"),
        ];
        foreach (var (script, pc, number, test) in compares)
        {
            g.Vm.LoadScript(script);
            foreach (var (bits, (map, x, y)) in squares)
            {
                g.Load3DMap(map);
                (g.Memory.Position.X, g.Memory.Position.Y) = (x, y);
                g.Vm.RunFrom((ushort)pc, 2); // the COMPARE and its IF
                bool runs = test switch { "EQ" => bits == number, "NE" => bits != number, _ => bits > number };
                Assert.True(runs == (g.Vm.Pc == pc + 7), $"script {script} {pc:X4}, bits {bits}: stands at {g.Vm.Pc:X4}");
            }
        }
    }

    [GateFact]
    public void The_cells_written_with_a_rule_40992()
    {
        foreach (var x in Rows("write", 300))
        {
            var v = Ints(x);
            var m = Memory();
            (m.PodGlobals[0x21], m.PodGlobals[0x39], m.PodA9F2) = ((byte)v[4], (byte)v[5], (byte)v[3]);
            (m.Position.X, m.Position.Y, m.PodWallSet, m.GameMode, m.PreviousGameMode) = (3, 4, 5, (byte)(v[4] != 0 ? 4 : 3), 1);
            m.PodMoved = 0;
            m.WriteTyped((ushort)v[0], (ushort)v[1], (byte)v[2]);
            int[] ours = [m.PodGlobals[v[0] - 1] | m.PodGlobals[v[0]] << 8, m.Position.X, m.Position.Y, m.Position.Facing, m.GameMode, m.PreviousGameMode, m.PodA9F2, m.PodMoved, m.PodWallSet];
            Assert.True(v[6..].SequenceEqual(ours), $"{string.Join(" ", v)} / ours {string.Join(" ", ours)}");
        }
    }

    // ---- the map

    [DqkFact]
    public void The_way_ahead_40483()
    {
        var g = Game();
        foreach (var (map, v) in OnMaps("ahead"))
        {
            g.Loop.Map = map;
            (g.Memory.PodGlobals[0x21], g.Memory.PodGlobals[0x37]) = ((byte)v[0], 9);
            var p = g.Memory.Position;
            (p.X, p.Y, p.Facing) = ((byte)v[1], (byte)v[2], (byte)v[3]);
            byte? ours = PodHostScreens.FreeAhead(g);
            Assert.True((v[4], v[5]) == (ours, g.Memory.PodGlobals[0x37]), $"{map.Width}x{map.Height} {string.Join(" ", v)} / ours {ours}");
        }
    }

    private static PodGame Game() => new(GameModule.OpenContent(TestImportCache.Import("dqk-module", DqkData.Dir!, importer: (f, o) => DqkImporter.Import(f, o)).Dir), new PodGameTests.QueuePlayer(), 1);

    /// <summary>0x43B26: one minute a step, ten while searching.</summary>
    [GateFact]
    public void A_steps_time_43B26()
    {
        foreach (var (map, v) in OnMaps("clock"))
        {
            var m = Memory(map);
            (m.Position.X, m.Position.Y, m.Position.Facing) = ((byte)v[0], (byte)v[1], (byte)v[2]);
            m.PodGlobals[PodExplore.SearchByte] = (byte)v[3];
            for (int k = 0; k < 7; k++)
                m.PodGlobals[PodExplore.ClockFirstByte + k] = (byte)v[4 + k];
            PodExplore.Move3D(m, map, 7);
            var ours = Enumerable.Range(PodExplore.ClockFirstByte, 7).Select(k => (int)m.PodGlobals[k]);
            Assert.True(v[11..].SequenceEqual(ours), $"{string.Join(" ", v)} / ours {string.Join(" ", ours)}");
        }
    }

    // ---- scripts

    private sealed class OneBlock(byte[] block) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => block;
    }

    /// <summary>A host that answers by name and lets everything else pass.</summary>
    public class Answers : DispatchProxy
    {
        public Dictionary<string, Func<object?[], object?>> By { get; } = [];

        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            By.TryGetValue(method!.Name, out var f) ? f(args ?? [])
            : method.ReturnType is { IsValueType: true } t && t != typeof(void) ? Activator.CreateInstance(t) : null;
    }

    private static (EclVm Vm, Dictionary<string, Func<object?[], object?>> By) Script(EclMemory m, params byte[] code)
    {
        var host = DispatchProxy.Create<IEclHost, Answers>();
        int exit = 0x8014 + code.Length;
        var block = new List<byte>();
        for (int k = 0; k < 5; k++)
            block.AddRange(k is 2 or 3 ? [0x01, 0x01, (byte)exit, (byte)(exit >> 8)] : [0x01, 0x01, 0x14, 0x80]);
        block.AddRange([.. code, 0x00]);
        var vm = new EclVm(m, host) { Scripts = new OneBlock([.. block]) };
        vm.LoadScript(1, 1);
        return (vm, ((Answers)(object)host).By);
    }

    /// <summary>
    /// 0x4256C. The program gives half to who fails and all to who saves where the script says everyone or one at random, and the right way
    /// round for the current member (original-bugs.md); ours is right everywhere, so there the test turns the program's blow round.
    /// </summary>
    [GateFact]
    public void Damage_from_a_script_4256C()
    {
        int turned = 0;
        foreach (var x in Rows("damage", 400))
        {
            var ops = Ints(x.GetProperty("ops"));
            var log = x.GetProperty("log").EnumerateArray().Select(l => (Kind: l[0].GetString()!, A: l.EnumerateArray().Skip(1).Select(v => v.GetInt32()).ToArray())).ToList();
            bool save = (ops[0] & 0x80) != 0, all = (ops[0] & 0x40) != 0, current = save && !all && (ops[4] & 0x80) != 0;
            var m = Memory();
            m.Party = new EclParty();
            foreach (var c in x.GetProperty("party").EnumerateArray())
            {
                var one = new EclCharacter(new byte[DqkRecord.Size], DqkRecord.Size, CreatureLayout.Dqk);
                (one.Record[0x64], one.Record[0x18B], one.Hp) = (c[0].GetByte(), c[1].GetByte(), c[2].GetInt32());
                m.Party.Members.Add(one);
            }
            m.Party.CurrentIndex = x.GetProperty("who").GetInt32();
            m.PodGlobals[0x1F] = (byte)m.Party.Members.Count;
            int Who(object? c) => m.Party.Members.IndexOf((EclCharacter)c!);

            var draws = new Queue<ushort>();
            var answers = new Queue<bool>();
            var expected = new List<string>();
            int sum = 0, rolls = 0;
            foreach (var (kind, a) in log)
                switch (kind)
                {
                    case "dice" when ++rolls == 2 && (!save || current):
                        break; // the member it picks before it looks at the flags, and doesn't use
                    case "dice":
                        for (int k = 0, left = a[2] - a[0]; k < a[0]; k++)
                        {
                            int d = Math.Min(left, a[1] - 1);
                            left -= d;
                            draws.Enqueue((ushort)d);
                        }
                        if (sum == 0)
                            sum = a[2] + ops[3];
                        break;
                    case "save":
                        answers.Enqueue(a[3] != 0);
                        expected.Add($"save {a[0]} {a[1]} {a[2]}");
                        break;
                    case "hit":
                        answers.Enqueue(a[2] != 0);
                        expected.Add($"hit {a[0]} {a[1]}");
                        break;
                    case "blow":
                        expected.Add($"blow {a[0]} {a[1]}");
                        break;
                }
            if (save && !current && (!all || (ops[0] & 0x20) == 0)) // the swapped branches
            {
                bool half = (ops[0] & 0x10) != 0;
                expected.Clear();
                foreach (var (_, a) in log.Where(l => l.Kind == "save"))
                {
                    expected.Add($"save {a[0]} {a[1]} {a[2]}");
                    bool inPlay = m.Party.Members[a[0]].Record[0x18B] != 0;
                    string theirs = string.Join(",", log.Where(l => l.Kind == "blow" && l.A[0] == a[0]).Select(l => l.A[1]));
                    Assert.Equal(!inPlay || (a[3] != 0 && !half) ? "" : $"{(a[3] != 0 ? sum : sum / 2)}", theirs);
                    if (inPlay && (a[3] == 0 || half))
                        expected.Add($"blow {a[0]} {(a[3] == 0 ? sum : sum / 2)}");
                    turned++;
                }
            }
            var (vm, by) = Script(m, [EclOpcodes.Damage, .. ops.SelectMany(o => new byte[] { 0x00, (byte)o })]);
            var ours = new List<string>();
            by["Random"] = _ => draws.Dequeue();
            by["PodSavingThrow"] = a => { ours.Add($"save {Who(a[0])} {a[1]} {a[2]}"); return answers.Dequeue(); };
            by["PodAttackHits"] = a => { ours.Add($"hit {Who(a[0])} {a[1]}"); return answers.Dequeue(); };
            by["PodApplyDamage"] = a => { ours.Add($"blow {Who(a[0])} {a[1]}"); return null; };
            vm.RunVector(0);
            Assert.True(expected.SequenceEqual(ours), $"{x}\n{string.Join("; ", expected)}\nours {string.Join("; ", ours)}");
            Assert.Equal(x.GetProperty("gone").GetInt32() != 0, vm.PodPartyGone);
        }
        Assert.True(turned > 100);
    }

    /// <summary>0x43042 with 0x42CBC and 0x419CE: how many come, whose side, the difficulty, their icons, the order of the copies' items and effects.</summary>
    [GateFact]
    public void The_monsters_of_a_fight_43042_419CE()
    {
        foreach (var x in Rows("build", 150))
        {
            var m = Memory();
            m.Party = new EclParty();
            int size = x.GetProperty("party").GetInt32();
            for (int k = 0; k < size; k++)
                m.Party.Members.Add(new EclCharacter(new byte[DqkRecord.Size], DqkRecord.Size, CreatureLayout.Dqk));
            m.Party.CurrentIndex = 0;
            var queue = x.GetProperty("queue").EnumerateArray().Select(Ints).ToList();
            var (vm, by) = Script(m, [.. queue.SelectMany(q => new byte[] { EclOpcodes.LoadMon, 0, (byte)q[0], 0, (byte)q[1], 0, (byte)q[2] }), EclOpcodes.Combat]);
            vm.PodLoadMonWraps = true; // the program's low byte; the game keeps the whole (wide HP)
            (m.PodGlobals[0x26], m.PodGlobals[0x39]) = (x.GetProperty("hard").GetByte(), x.GetProperty("terrain").GetByte());
            var loaded = new List<int>();
            by["PodLoadMonster"] = a =>
            {
                loaded.Add((byte)a[0]!);
                var made = x.GetProperty("made").GetProperty($"{a[0]}");
                var c = new EclCharacter(Convert.FromHexString(made[0].GetString()!), DqkRecord.Size, CreatureLayout.Dqk);
                for (int k = 1; k <= made[1].GetInt32(); k++)
                {
                    var it = new byte[EclCharacter.ItemRecordSize];
                    it[PodRecord.ItemType] = (byte)k;
                    c.Items.Add(it);
                }
                for (int k = 1; k <= made[2].GetInt32(); k++)
                    c.Effects.Add([(byte)k, 0, 0, 0, 0, 0, 0, 0, 0]);
                return c;
            };
            bool fought = false;
            by["PodCombat"] = a =>
            {
                fought = true;
                Assert.Equal("fight", a[0]);
                Assert.Equal(Ints(x.GetProperty("loaded")), loaded);
                Assert.Equal((x.GetProperty("count").GetInt32(), x.GetProperty("slot").GetInt32(), x.GetProperty("first")[1].GetInt32()), (vm.PodMonstersLoaded, vm.PodIconSlot, vm.PodC592));
                Assert.Same(m.Party.Members[0], m.Party.Current);
                var got = x.GetProperty("got").EnumerateArray().Select(g => g.GetRawText());
                var ours = m.Party.Members.Skip(size).Select(c => c.Record is var r
                    ? $"[{r[0x68]},{r[0x64]},{r[0x66]},{r[0x9B]},{c.HpMax},{c.Hp},{r[0xC5]},[{string.Join(",", c.Items.Select(i => i[PodRecord.ItemType]))}],[{string.Join(",", c.Effects.Select(e => e[0]))}]]" : "");
                Assert.True(got.SequenceEqual(ours), $"{string.Join(" ", got)}\nours {string.Join(" ", ours)}");
                return null;
            };
            vm.RunVector(0);
            Assert.True(fought);
        }
    }

        [DqkFact]
    public void Treasure_from_a_script_423E7()
    {
        int items = 0;
        var g = Game();
        foreach (var x in Rows("treasure", 100))
        {
            var code = new List<byte>();
            foreach (var call in x.GetProperty("calls").EnumerateArray())
            {
                var ids = Ints(call[1]);
                code.Add(EclOpcodes.Treasure);
                foreach (int v in Ints(call[0]))
                    code.AddRange([0x02, (byte)v, (byte)(v >> 8)]);
                code.AddRange([0x00, (byte)ids.Length, .. ids.SelectMany(i => new byte[] { 0x00, (byte)i })]);
            }
            var (vm, by) = Script(Memory(), [.. code]);
            by["PodItemTemplate"] = a => (byte)a[0]! is var id && id == 255 ? DqkRecord.TemplateFromFile([0x27, 0x66, 0x27, .. new byte[14]]) : g.ItemTemplate(id);
            vm.RunVector(0);
            Assert.Equal(x.GetProperty("money").EnumerateArray().Select(v => v.GetUInt32()), vm.PodTreasureMoney);
            var theirs = x.GetProperty("items").EnumerateArray().Select(i => i.GetString()).ToList();
            Assert.Equal(theirs, vm.PodTreasureItems.Select(i => Convert.ToHexString(DqkRecord.TemplateToFile(i.AsSpan(PodRecord.ItemType, 17))).ToLowerInvariant()));
            items += theirs.Count;
        }
        Assert.True(items > 100);
    }


    // ---- an item's kind, the slot page, Appraise

    private static EclCharacter Person(string hex) => new(Convert.FromHexString(hex), DqkRecord.Size, CreatureLayout.Dqk);

    private sealed class Handled(List<string> log) : IPodItemHandlerCalls
    {
        public void ItemEffect(byte[] record, byte[] item, bool removed) =>
            log.Add(!removed && item[0x3D] == DqkItems.StatueSpell ? $"cast {item[0x3D]}" : $"effect {item[0x3D]} {(removed ? 1 : 0)}");
        public void Strength(EclCharacter c) => log.Add("strength 0");
        public void RemoveEffect(EclCharacter c, byte id) => log.Add($"end {id}");
    }

    /// <summary>0x5E2A7: what an item does when it is put on or taken off, by its kind; the ring of wizardry's slots and forgotten spells.</summary>
    [DqkFact]
    public void An_item_put_on_or_taken_off_5E2A7()
    {
        var recalc = Game().Recalc!;
        foreach (var x in Rows("kinds", 300))
        {
            var c = Person(x.GetProperty("rec").GetString()!);
            var item = new byte[EclCharacter.ItemRecordSize];
            (item[0x3D], item[0x3E]) = (x.GetProperty("item")[0].GetByte(), x.GetProperty("item")[1].GetByte());
            var log = new List<string>();
            PodReady.Handler(c, x.GetProperty("on").GetInt32() != 0, item, recalc.D, new Handled(log));
            Assert.Equal(x.GetProperty("log").EnumerateArray().Select(l => string.Join(" ", l.EnumerateArray())), log);
            Assert.Equal(x.GetProperty("five").GetInt32(), c.Record[0x17D]);
            Assert.Equal(x.GetProperty("spells").GetString(), Convert.ToHexString(c.Record, 0xCE, 0x89).ToLowerInvariant());
        }
    }

    /// <summary>0x44EEB: the lines of the slot page, the deity's spells and the moon's additional ones.</summary>
    [DqkFact]
    public void The_slot_page_44EEB()
    {
        var g = Game();
        IReadOnlyList<PodSlotRow> rows = [];
        var ui = DispatchProxy.Create<IPodMagicUi, Answers>();
        ((Answers)(object)ui).By["SlotTable"] = a => { rows = (IReadOnlyList<PodSlotRow>)a[0]!; return null; };
        var magic = new PodCampMagic(id => (byte)g.SpellClass(id), g.SpellLevel);
        int moons = 0, deities = 0;
        foreach (var x in Rows("slots", 300))
        {
            var c = Person(x.GetProperty("rec").GetString()!);
            Ints(x.GetProperty("moons")).Select(v => (byte)v).ToArray().CopyTo(g.Memory.PodGlobals[0x1F9..]);
            rows = [];
            new PodCampSpells(g.Memory, magic, ui).SlotTable(c);
            var page = x.GetProperty("page").EnumerateArray().ToList();
            var moon = page.Where(p => p[0].ValueKind == JsonValueKind.String).Select(p => p[1].GetInt32()).ToList();
            // the program's line k is the k-th class with slots, in the order cleric, knight's or druid's, mage, deity: ours the same
            var theirs = page.TakeWhile(p => p[0].ValueKind == JsonValueKind.Number).Select(Ints)
                .Select(p => $"{p[1]} {(p[0] - 14) / 3} {p[2]}").ToList();
            var ours = rows.Where(r => r.Class != PodSlotRow.Moon).SelectMany((r, k) => r.Cells.Select((s, l) => (s, l)).Where(q => q.s != " ").Select(q => $"{k} {q.l} {q.s}")).ToList();
            Assert.True(theirs.SequenceEqual(ours), $"{x.GetProperty("page")}\n{string.Join("; ", theirs)}\nours {string.Join("; ", ours)}");
            Assert.Equal(moon, rows.Where(r => r.Class == PodSlotRow.Moon).Select(r => int.Parse(r.Cells[0])));
            moons += moon.Count;
            deities += rows.Count(r => r.Class == DqkCamp.DeityClass);
        }
        Assert.True(moons > 20 && deities > 20, $"{moons} {deities}");
    }

    /// <summary>0x49B6C: a gem's or a jewel's value for every d100 roll, sold or kept (a kept one's word is twice the value).</summary>
    [GateFact]
    public void Appraise_49B6C()
    {
        var valued = new HashSet<(int, int)>();
        foreach (var v in Rows("gems", 300))
        {
            int jewel = v[0].GetInt32(), sum = v[1].GetInt32();
            var c = Person(new string('0', DqkRecord.Size * 2));
            c.Record[0x4E + 2 * jewel] = 2;
            c.Record[0xC9] = v[2].GetByte();
            bool heavy = v[3].GetInt32() != 0;
            var pool = new uint[7];
            int limit = -1;
            var value = PodItems.Appraise(c, pool, jewel != 0, () => sum, n => { limit = n; return v[6].GetUInt16(); }, (_, _) => v[4].GetInt32() != 0, heavy ? -100000 : 0, out _, asProgram: true);
            Assert.Equal(v[7].GetInt32(), c.Record[0x4E + 2 * jewel]);
            if (jewel != 0)
                Assert.Equal(v[5].GetInt32(), limit);
            var sold = Ints(v[8]);
            var kept = v[9].EnumerateArray().Select(Ints).ToList();
            if (sold.Length > 0)
                Assert.Equal(sold[0], (int)value!);
            if (kept.Count > 0)
                Assert.Equal(kept[0][6] | kept[0][7] << 8, (int)value! << 1);
            if (sold.Length > 0 || kept.Count > 0)
                valued.Add((jewel, sum));
        }
        Assert.Equal(200, valued.Count); // each of the hundred rolls, for gems and for jewels
    }
}
