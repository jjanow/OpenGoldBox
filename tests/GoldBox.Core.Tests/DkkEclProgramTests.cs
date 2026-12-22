using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights' script machine against the program itself (<c>tools/scripts/dkk_ecl_oracle.py</c>, private fixture
/// dkk/program-v1.10/ecl.json.gz): every case is one instruction run by the dispatcher <c>tpov_002f:2a54</c> on a made-up party
/// and area; here <see cref="EclVm.Step"/> runs the same instruction with the game's <see cref="EncounterHost"/>, and the area
/// cells, PC, compare flags, GOSUB stack, position, picture and redraw bytes, member records, items and RandSeed are compared.
/// </summary>
public class DkkEclProgramTests
{
    private const string Fixture = "ecl.json.gz";

    private static readonly Lazy<JsonDocument> Doc = new(() =>
    {
        using var file = new GZipStream(File.OpenRead(DkkProgramFixture.Find(Fixture)!), CompressionMode.Decompress);
        return JsonDocument.Parse(file);
    });

    private static JsonElement Root => Doc.Value.RootElement;

    private static int I(JsonElement e, string name, int none = 0) => e.TryGetProperty(name, out var v) ? v.GetInt32() : none;

    private static List<byte[]> Hexes(JsonElement e) => e.EnumerateArray().Select(h => Convert.FromHexString(h.GetString()!)).ToList();

    /// <summary>The program's own tables the oracle used: made-up item templates (DS:A2B9) and the shop lists (DS:0007).</summary>
    private sealed class Tables : IEncounterData
    {
        private static readonly byte[] Templates = Convert.FromHexString(Root.GetProperty("templates").GetString()!);
        private static readonly byte[] Shops = Convert.FromHexString(Root.GetProperty("shops").GetString()!);

        public MonsterData? Monster(int disk, int id) => null;
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
        public byte[] DkkItemTemplate(byte id) => Templates.AsSpan(17 * id, 17).ToArray();
        public IReadOnlyList<byte> DkkShopStock(byte set) =>
            Shops.AsSpan(0x17 + Shops[7 + set], Shops[0x0F + set]).ToArray();
    }

    private sealed class Case
    {
        public required EclMemory M;
        public required EclVm Vm;
        public required EncounterHost Host;
        public required ScriptedEclHost Inner;
        public required ScriptedEncounterUi Ui;
        public required RecordingCombatRunner Fights;
        public required TurboPascalRandom Rng;
        public required EclParty Party;
        public required List<List<byte[]>> Items;
        public readonly List<(int Class, int Roll)> Triggers = [];
        public readonly List<(EclCharacter Member, byte[] Item)> Unreadied = [];
        public readonly List<EclCharacter> Recalculated = [];
        public readonly List<EclCharacter> Trained = [];
    }

    private static Case Start(JsonElement c)
    {
        var party = new EclParty();
        foreach (var k in c.GetProperty("party").EnumerateArray())
            party.Members.Add(DkkProgramFixture.Character(k));
        party.CurrentIndex = party.Members.Count == 0 ? 0 : I(c, "current");
        var m = new EclMemory(null, EclProfiles.Dkk110) { Party = party };
        foreach (var p in c.GetProperty("cells").EnumerateObject())
            m.WriteByteAt(Convert.ToUInt16(p.Name, 16), (byte)p.Value.GetInt32());
        var code = Convert.FromHexString(c.GetProperty("code").GetString()!);
        int at = I(c, "at");
        for (int i = 0; i < code.Length; i++)
            m.WriteByteAt((ushort)(at + i), code[i]);
        var inner = new ScriptedEclHost();
        var ui = new ScriptedEncounterUi();
        var fights = new RecordingCombatRunner();
        var host = new EncounterHost(m, inner, ui, fights, new Tables()) { Map = Map(I(c, "wall")) };
        var vm = new EclVm(m, host);
        host.Vm = vm;
        host.Difficulty = () => CokEclMonsters.Level(m.ReadByteAt(0x4CF4));
        var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
        inner.Rng = rng;
        var t = new Case
        {
            M = m, Vm = vm, Host = host, Inner = inner, Ui = ui, Fights = fights, Rng = rng, Party = party,
            Items = party.Members.Select(x => x.Items.ToList()).ToList(),
        };
        vm.CokRollTrigger = (_, cls, roll) => { t.Triggers.Add((cls, roll)); return roll; };
        vm.CokRules.Unready = (x, it) => t.Unreadied.Add((x, it));
        vm.CokRules.Recalc = t.Recalculated.Add;
        vm.CokStatRecalc = t.Recalculated.Add;
        vm.CokClassRecalc = _ => { };
        var st = c.GetProperty("state");
        Load(t, name => I(st, name));
        var money = c.TryGetProperty("money", out var mo) ? mo.EnumerateArray().Select(v => v.GetUInt32()).ToArray() : new uint[3];
        for (int i = 0; i < 3; i++)
            host.State.Money[DkkEclMonsters.Steel + i] = money[i];
        if (c.TryGetProperty("treasure", out var tr))
            host.State.TreasureItems.AddRange(Hexes(tr));
        foreach (var a in c.TryGetProperty("answers", out var ans) ? ans.EnumerateArray().Select(v => v.GetInt32()) : [])
        {
            inner.MenuChoices.Enqueue((ushort)(code[0] == 0x22 ? 1 - a : a)); // YESNO's menu is Yes, No
            inner.Numbers.Enqueue(a);
            inner.CharacterPicks.Enqueue(party.Members.Count == 0 ? 0 : a % party.Members.Count);
        }
        if (c.TryGetProperty("string", out var str))
            inner.Strings.Enqueue(Latin(str.GetString()!));
        if (c.TryGetProperty("monster", out var monster))
            host.MonsterLoader = _ => DkkProgramFixture.Character(monster);
        if (c.TryGetProperty("scripts", out var scripts))
            vm.Scripts = new Blocks(scripts.EnumerateObject().ToDictionary(p => int.Parse(p.Name, CultureInfo.InvariantCulture),
                p => Convert.FromHexString("0000" + p.Value.GetString()!)));
        if (vm.Scripts is not null)
            vm.SetCurrentScript(0x21, m.Disk);
        vm.DkkCanTrain = x => { t.Trained.Add(x); return Training.Value.AbleToTrain(x.Record) ? (byte)1 : (byte)0; };
        vm.Pc = (ushort)at;
        c.GetProperty("flags").EnumerateArray().Select(v => v.GetInt32() != 0).ToArray().CopyTo(vm.Flags, 0);
        if (c.TryGetProperty("gosub", out var gs))
        {
            var stack = (Stack<ushort>)typeof(EclVm).GetField("_gosub", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(vm)!;
            foreach (int v in gs.EnumerateArray().Select(v => v.GetInt32()).Reverse())
                stack.Push((ushort)v);
        }
        return t;
    }

    private sealed class Blocks(Dictionary<int, byte[]> scripts) : IEclScriptSource
    {
        public byte[]? LoadBlock(int disk, int script) => scripts.GetValueOrDefault(script);
    }

    /// <summary>The can-train test on the program's experience and level tables (the recalculation fixture's).</summary>
    private static readonly Lazy<CokTraining> Training = new(() =>
    {
        using var fx = new DkkProgramFixture("train.json");
        return new CokTraining(fx.Ds, DkkProgramFixture.Recalc(fx.Ds));
    });

    private static MapPlanes Map(int wall)
    {
        var planes = new byte[1024];
        planes.AsSpan(0, 512).Fill((byte)(wall * 0x11));
        planes.AsSpan(512, 256).Fill(0x34);
        return new MapPlanes(planes);
    }

    /// <summary>The state bytes both sides have, by the oracle's names.</summary>
    private static void Load(Case t, Func<string, int> v)
    {
        var (m, vm, st) = (t.M, t.Vm, t.Host.State);
        var p = m.Position;
        (p.X, p.Y, p.Facing, p.WallAhead, p.EventByte) = ((byte)v("x"), (byte)v("y"), (byte)v("facing"), (byte)v("wall"), (byte)v("event"));
        m.AreaMapShown = v("areaMap") != 0;
        m.GameMode = (byte)v("mode");
        m.PreviousGameMode = (byte)v("prev");
        m.BigPictureCovers = v("covers") != 0;
        vm.LeaveArea = v("leave") != 0;
        m.PictureShown = v("picture") != 0;
        st.SpriteShown = v("sprite") != 0;
        m.ViewRedrawFlags = (v("backdrop") != 0 ? ViewRedraw.Backdrop : 0) | (v("position") != 0 ? ViewRedraw.Position : 0)
            | (v("sky") != 0 ? ViewRedraw.Sky : 0);
        m.EncounterSpriteUp = v("closeS") != 0;
        m.CloseUpUp = v("closeP") != 0;
        m.CloseUpHead = 255; // the program has no portrait heads
        t.Host.CokMonsters.UndeadCount = v("undead");
        st.MonstersLoaded = v("loaded") != 0;
        st.MonsterCount = v("count");
        st.IconSlot = v("slot");
        st.Sprite = (byte)v("setSprite");
        st.Picture = (byte)v("setPicture");
        st.Duel = v("duel") != 0;
        m.PiecesLoadedInLoop = v("pieces") != 0;
        m.FilesLoadedInLoop = v("files") != 0;
        m.EntryLayoutDue = v("layout") != 0;
        m.Disk = (byte)v("disk");
        m.SpecialWriteValues.Clear();
        m.TypesText = false;
        m.Ds84D3 = false;
        m.FilesLoadedSinceSwitch = false;
    }

    private static int? State(Case t, string name)
    {
        var (m, vm, st) = (t.M, t.Vm, t.Host.State);
        int B(bool b) => b ? 1 : 0;
        int Special(int a) => m.SpecialWriteValues.TryGetValue((ushort)a, out var v) ? v & 0xFF : 0;
        return name switch
        {
            "x" => m.Position.X, "y" => m.Position.Y, "facing" => m.Position.Facing, "wall" => m.Position.WallAhead,
            "event" => m.Position.EventByte, "areaMap" => B(m.AreaMapShown), "mode" => m.GameMode, "prev" => m.PreviousGameMode,
            "covers" => B(m.BigPictureCovers), "leave" => B(vm.LeaveArea), "stop" => B(vm.StopFlag), "newecl" => B(vm.ScriptChanged),
            "picture" => B(m.PictureShown), "sprite" => B(st.SpriteShown),
            "backdrop" => B(m.ViewRedrawFlags.HasFlag(ViewRedraw.Backdrop)),
            "position" => B(m.ViewRedrawFlags.HasFlag(ViewRedraw.Position)), "sky" => B(m.ViewRedrawFlags.HasFlag(ViewRedraw.Sky)),
            "closeS" => B(m.EncounterSpriteUp), "closeP" => B(m.CloseUpUp), "colour1" => Special(0xC059), "colour2" => Special(0xC05F),
            "undead" => t.Host.CokMonsters.UndeadCount, "loaded" => B(st.MonstersLoaded), "count" => st.MonsterCount,
            "slot" => st.IconSlot, "setSprite" => st.Sprite, "setPicture" => st.Picture, "sides" => vm.PodSetup.Extra,
            "duel" => B(st.Duel), "filesSince" => B(m.FilesLoadedSinceSwitch), "pieces" => B(m.PiecesLoadedInLoop),
            "files" => B(m.FilesLoadedInLoop), "layout" => B(m.EntryLayoutDue), "disk" => m.Disk, "fromHall" => B(m.Ds84D3),
            _ => null, // bigRedraw: DS:C464 is the redraw routine's own request, trapped in the oracle
        };
    }

    private static readonly string[] Names =
    [
        "x", "y", "facing", "wall", "event", "areaMap", "mode", "prev", "covers", "leave", "stop", "newecl", "picture", "sprite",
        "backdrop", "position", "sky", "closeS", "closeP", "colour1", "colour2", "undead", "loaded", "count", "slot", "setSprite",
        "setPicture", "sides", "duel", "filesSince", "pieces", "files", "layout", "disk", "fromHall",
    ];

    private static bool InScript(int a) => a is >= 0x8000 and < 0x9E00;

    private static IEnumerable<int> Cells()
    {
        for (int a = 0x4B00; a < 0x4F00; a++) yield return a;
        for (int a = 0x7A00; a < 0x8000; a++) yield return a;
        for (int a = 0x9000; a < 0x9E00; a++) yield return a;
    }

    private static string Node(byte[] b, int next) =>
        Convert.ToHexString(b.Select((x, i) => i >= next && i < next + 4 ? (byte)0 : x).ToArray());

    /// <summary>Everything the program changed against the port's state, as text; empty when equal.</summary>
    private static List<string> Compare(JsonElement c, Case t, byte[] before)
    {
        var d = new List<string>();
        var o = c.GetProperty("out");
        void Eq(string what, object got, object want)
        {
            if (!got.Equals(want))
                d.Add($"{what} {got}, program {want}");
        }
        if (!t.Vm.StopFlag) // a run that ends leaves PC behind
            Eq("pc", (int)t.Vm.Pc, I(o, "pc"));
        Eq("flags", string.Concat(t.Vm.Flags.Select(f => f ? 1 : 0)), string.Concat(o.GetProperty("flags").EnumerateArray().Select(v => v.GetInt32())));
        Eq("gosub", string.Join(",", t.Vm.GosubStack), string.Join(",", o.GetProperty("gosub").EnumerateArray().Select(v => v.GetInt32())));
        Eq("seed", t.Rng.Seed, o.GetProperty("seed").GetUInt32());
        var (st, given) = (o.GetProperty("state"), c.GetProperty("state"));
        foreach (var n in Names)
            if (State(t, n) is { } got)
                Eq(n, got, n == "prev" && o.GetProperty("log").EnumerateArray().Any(l => l[0].GetString() == "3e:06f3")
                    ? I(given, "mode") // the shop screen itself (not run here) stores the mode there
                    : I(st, n, I(given, n)));
        var cells = o.GetProperty("cells").EnumerateObject().ToDictionary(p => Convert.ToInt32(p.Name, 16), p => p.Value.GetInt32());
        int k = 0;
        foreach (int a in Cells())
        {
            int want = cells.TryGetValue(a, out var w) ? w : before[k];
            if (t.M.ReadByteAt((ushort)a) != want)
                d.Add($"${a:X4} = {t.M.ReadByteAt((ushort)a)}, program {want} (was {before[k]})");
            k++;
        }
        Eq("current", t.Party.CurrentIndex, I(o, "current"));
        var all = t.Party.Members;
        var members = o.GetProperty("party").EnumerateArray().ToList();
        Eq("members", all.Count, members.Count);
        for (int i = 0; i < Math.Min(all.Count, members.Count); i++)
        {
            var want = members[i].ValueKind == JsonValueKind.Null ? c.GetProperty("party")[i] : members[i];
            var record = Convert.FromHexString(want.GetProperty("record").GetString()!);
            for (int j = Math.Min((int)record[0], 15) + 1; j < 16; j++)
                record[j] = all[i].Record[j]; // past the name's length: what an earlier name left
            foreach (var (at, wide) in new[] { (0xD6, all[i].Hp), (0x28, all[i].HpMax) })
                if (wide > 255 && (byte)wide == record[at])
                    record[at] = all[i].Record[at]; // the program keeps the low byte of scaled hit points
            var diff = DkkProgramFixture.Diff(record, all[i].Record);
            if (diff != "")
                d.Add($"member {i}: {diff}");
            if (!all[i].Items.Select(b => Node(b, 0x2A)).SequenceEqual(Hexes(want.GetProperty("items")).Select(b => Node(b, 0x2A))))
                d.Add($"member {i}: items differ ({all[i].Items.Count}, program {want.GetProperty("items").GetArrayLength()})");
            if (!all[i].Effects.Select(b => Node(b, 5)).SequenceEqual(Hexes(want.GetProperty("effects")).Select(b => Node(b, 5))))
                d.Add($"member {i}: effects differ");
        }
        Eq("money", string.Join(",", t.Host.State.Money.Skip(DkkEclMonsters.Steel).Take(3)),
            string.Join(",", o.GetProperty("money").EnumerateArray().Select(v => v.GetUInt32())));
        // the 41 name bytes and the loose ones of a new item are what the program's stack held: from 0x2A on
        Eq("treasure", string.Join(",", t.Host.State.TreasureItems.Select(b => Node(b, 0x2A)[0x54..])),
            string.Join(",", Hexes(o.GetProperty("treasure")).Select(b => Node(b, 0x2A)[0x54..])));
        return d;
    }

    private static List<JsonElement> Log(JsonElement c, string name) =>
        c.GetProperty("out").GetProperty("log").EnumerateArray().Where(l => l[0].GetString() == name).ToList();

    /// <summary>What the instruction asked of the screen, sound, clock, map and venue routines, in the program's calls and in the
    /// port's host requests.</summary>
    private static IEnumerable<string> Requests(string name, JsonElement c, Case t)
    {
        var log = c.GetProperty("out").GetProperty("log").EnumerateArray()
            .Select(l => (Name: l[0].GetString()!, A: l.EnumerateArray().Skip(1).ToArray())).ToList();
        int N(JsonElement e) => e.GetInt32();
        string Hosts(params string[] starts) => string.Join("|", t.Inner.Calls.Where(x => starts.Any(x.StartsWith)));
        string Shown() => string.Join("|", t.Ui.Calls);
        (string Got, string Want)? pair = name switch
        {
            "CLOCK" => (Hosts("AdvanceClock"), string.Join("|", log.Select(l => $"AdvanceClock {N(l.A[1])} {N(l.A[0])}"))),
            "JOURNAL" => (Hosts("PrintClear"), $"PrintClear JOURNAL ENTRY {N(log.First(l => l.Name == "cf:1372").A[0])}"), // no program text here
            "SOUND" => (Hosts("Sound", "Music"), string.Join("|", log.Select(l => l.Name == "0:5dc0" ? $"Sound {N(l.A[0])}"
                : l.Name == "0:5dfd" ? $"Music {N(l.A[0])}" : ""))),
            "WHO" => (Hosts("PickCharacter"), "PickCharacter " + Latin(log.First(l => l.Name == "who").A[1].GetString()!)),
            "VMENU" => (Hosts("VerticalMenu").Split(" [", 2)[^1][..^1],
                string.Join("|", log.First(l => l.Name == "vmenu").A.Skip(1).Select(x => Latin(x.GetString()!)))),
            "HMENU" => (Hosts("HorizontalMenu")["HorizontalMenu [".Length..^1],
                Unmarked(Latin(log.First(l => l.Name == "hmenu").A[1].GetString()!), Hosts("HorizontalMenu")["HorizontalMenu [".Length..^1])),
            "LOADFILES" => (Hosts("LoadMap"), string.Join("|", log.Where(l => l.Name == "f7:111b").Select(l => $"LoadMap {N(l.A[0])}"))),
            "LOADPIECES" => (Hosts("LoadWallSet"), Slots(c, log.Where(l => l.Name == "f7:0ec5").Select(l => (N(l.A[0]), N(l.A[1]))))),
            "LOADMON" => (Shown(), string.Join("|", log.Where(l => l.Name == "10b:016f").Select(l => $"LoadCombatIcon {N(l.A[1])} {N(l.A[0])}"))),
            "COMBAT" => (t.Fights.Calls.FirstOrDefault()?.Split(' ')[0] ?? "vault", log.First(l => l.Name is not "wall").Name switch
            {
                "32:000e" => "vault", "3e:06f3" => "Shop", "38:07d3" => "Temple", "4b:00ec" => "Fight", _ => "Loot",
            }),
            "PICTURE" => (string.Join("|", t.Ui.Calls.Where(x => x.StartsWith("ShowPicture"))) + (t.M.BigPictureShown is { } big ? $" big {big.Id}" : ""),
                string.Join("|", log.Where(l => l.Name == "f2:00a4").Select(l => $"ShowPicture {N(l.A[3])} -"))
                + string.Concat(log.Where(l => l.Name == "f2:0712").Select(l => $" big {N(l.A[0])}"))),
            "QUESTION" => (Hosts("MenuQuestion"), log[0] is { Name: "0:52eb" } q && (N(q.A[7]), N(q.A[8])) == (0x2BED, 0xBCE) ? "MenuQuestion" : ""),
            "CALLSOUND" => (Hosts("Call"), log.Any(l => l.Name == "0:5dc0") ? "Call B203" : "Call 6803"),
            _ => null,
        };
        if (pair is { } p && p.Got != p.Want)
            yield return $"asked [{p.Got}], program [{p.Want}]";
    }

    /// <summary>The menu line without the program's marks: tpov_0041:152d adds 0x20 to every letter and digit that is not an
    /// item's first (its colour code; the first is the hotkey).</summary>
    private static string Unmarked(string line, string plain) => line.Length != plain.Length ? line
        : new(line.Select((ch, i) => ch == plain[i] + 0x20 && plain[i] is >= '0' and <= '_' && i > 0
            || ch == char.ToUpperInvariant(plain[i]) || (ch is ' ' or '|' && plain[i] is '|' or ' ') ? plain[i] : ch).ToArray());

    /// <summary>The wall slots LOADPIECES leaves: sets loaded and slots emptied (words of DS:C078 at FFFF), in slot order.</summary>
    private static string Slots(JsonElement c, IEnumerable<(int Slot, int Set)> loaded)
    {
        var words = c.GetProperty("out").GetProperty("walls").EnumerateArray().Select(v => v.GetInt32()).ToArray();
        return string.Join("|", loaded.Select(l => (l.Slot, Text: $"LoadWallSet {l.Slot} {l.Set}"))
            .Concat(Enumerable.Range(0, 4).Where(i => words[2 * i] == 0xFFFF).Select(i => (Slot: i, Text: $"LoadWallSet {i} empty")))
            .OrderBy(x => x.Slot).Select(x => x.Text));
    }

    public static TheoryData<string> Opcodes => new(
        "FLOW", "COMPARE", "MATH", "LOGIC", "CMPAND", "RANDOM", "READ", "WRITE", "SAVETEXT", "TABLE", "ON", "LOADCHAR", "CHKPARTY",
        "ROB", "FINDITEM", "FINDSPECIAL", "DAMAGE", "CLOCK", "WHO", "ADDNPC", "SPELL", "DESTROY", "ADDEP", "DUMP", "PRINT", "INPUT",
        "YESNO", "VMENU", "HMENU", "PLAIN", "SOUND", "JOURNAL", "PICTURE", "CALL", "LOADMON", "SETUPMON", "APPROACH", "CLRMON",
        "COMBAT", "TREASURE", "SHOP", "LOADFILES", "LOADPIECES", "IF", "TEXTCELL", "CMPTEXT", "EDGE", "PLACE", "STATUS", "NEWECL",
        "QUESTION", "ADDEP1", "LOADMONS", "CALLSOUND");

    [DkkProgramTheory(Fixture)]
    [MemberData(nameof(Opcodes))]
    public void Opcode_matches_the_program(string name)
    {
        var fails = new List<string>();
        int n = 0, bad = 0;
        foreach (var c in Root.GetProperty("ops").EnumerateArray())
        {
            if (c.GetProperty("name").GetString() != name)
                continue;
            n++;
            List<string> d;
            try
            {
                var t = Start(c);
                var before = Cells().Select(a => t.M.ReadByteAt((ushort)a)).ToArray();
                t.Vm.Step();
                d = Compare(c, t, before);
                if (name == "NEWECL" && !t.Vm.Vectors.Select(v => (int)v).SequenceEqual(
                        c.GetProperty("out").GetProperty("vectors").EnumerateArray().Select(v => v.GetInt32())))
                    d.Add("vectors " + string.Join(",", t.Vm.Vectors));
                d.AddRange(Requests(name, c, t));
                if (name == "COMBAT") // the step after the fight (trapped in the oracle) is DkkAfterCombat's own test
                    d.RemoveAll(x => c.GetProperty("out").GetProperty("log").EnumerateArray().Any(l => l[0].GetString() == "3b:1318")
                        && (x.StartsWith("member") || x.StartsWith("current") || x.StartsWith("leave") || x.StartsWith("$7EC7") || x.StartsWith("$4CF5") || x.StartsWith("$7F3E")));
            }
            catch (Exception e) when (e is not Xunit.Sdk.XunitException)
            {
                d = [e.GetType().Name + " " + e.Message];
            }
            if (d.Count == 0)
                continue;
            bad++;
            fails.Add($"case {n} {c.GetProperty("code").GetString()} at {I(c, "at"):X}: " + string.Join("; ", d.Take(6)));
        }
        Assert.True(n > 0, "no case");
        Assert.True(bad == 0, $"{bad} of {n} differ:\n" + string.Join("\n", fails.Take(12)));
    }

    /// <summary>
    /// Whole runs of the area loop <c>tpov_002f:2e06</c> on made-up scripts: the entry (a new game, the demo, a load), then
    /// steps, Looks and camps, with NEWECL, the view flag, PROGRAM 0 and 9 and a killed party in the vectors. Every
    /// dispatched instruction and the state at each command read are the program's.
    /// </summary>
    [DkkProgramFact(Fixture)]
    public void Area_loop_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0, bad = 0, reads = 0;
        foreach (var c in Root.GetProperty("loops").EnumerateArray())
        {
            n++;
            string? d;
            try
            {
                d = Loop(c, ref reads);
            }
            catch (Exception e) when (e is not Xunit.Sdk.XunitException)
            {
                d = e.GetType().Name + " " + e.Message;
            }
            if (d is null)
                continue;
            bad++;
            fails.Add($"case {n} (keys {string.Join(",", c.GetProperty("keys").EnumerateArray())}): {d}");
        }
        Assert.True(n > 200 && reads > 900, $"{n} cases, {reads} command reads");
        Assert.True(bad == 0, $"{bad} of {n} differ:\n" + string.Join("\n", fails.Take(40)));
    }

    private static string? Loop(JsonElement c, ref int reads)
    {
        const int Step = 0, Camp = 4, Look = 6;
        var t = Start(c);
        var (vm, m) = (t.Vm, t.M);
        var before = Cells().Select(a => m.ReadByteAt((ushort)a)).ToArray();
        var sink = new ListTraceSink();
        vm.Trace = sink;
        vm.ScriptSwitchEventByte = _ => 0x34;
        vm.NewGameAlternate = I(c, "demo") != 0;
        vm.LoadingSave = I(c, "loading") != 0;
        var camps = new Queue<int>(c.GetProperty("camps").EnumerateArray().Select(v => v.GetInt32()));
        t.Inner.OnCamp = () => camps.TryDequeue(out var x) && x != 0;
        t.Inner.OnProgram = id => vm.RestartArea |= id == 0 && I(c, "restart") != 0;
        var o = c.GetProperty("out");
        var shots = o.GetProperty("shots").EnumerateArray().ToList();
        var keys = c.GetProperty("keys").EnumerateArray().Select(v => v.GetInt32()).ToList();

        string? Differs(int k)
        {
            var want = shots[k];
            var got = sink.Steps.OrderBy(s => s.Seq).Select(s => $"{s.Pc:X4}:{s.Op:X2}").ToList();
            sink.Steps.Clear();
            var steps = want.GetProperty("steps").EnumerateArray().Select(s => $"{s[0].GetInt32():X4}:{s[1].GetInt32():X2}").ToList();
            if (!got.SequenceEqual(steps))
                return $"read {k}: ran {string.Join(" ", got)}, program {string.Join(" ", steps)}";
            var d = new List<string>();
            var (st, given) = (want.GetProperty("state"), c.GetProperty("state"));
            foreach (var name in Names)
                if (name is not ("stop" or "newecl") && State(t, name) is { } v && v != I(st, name, I(given, name)))
                    d.Add($"{name} {v}, program {I(st, name, I(given, name))}");
            var cells = want.GetProperty("cells").EnumerateObject().ToDictionary(p => Convert.ToInt32(p.Name, 16), p => p.Value.GetInt32());
            int i = 0;
            foreach (int a in Cells())
            {
                int w = cells.TryGetValue(a, out var x) ? x : before[i];
                if (a < 0x8000 && m.ReadByteAt((ushort)a) != w)
                    d.Add($"${a:X4} = {m.ReadByteAt((ushort)a)}, program {w}");
                i++;
            }
            if (vm.CurrentScript != I(want, "script"))
                d.Add($"script {vm.CurrentScript}, program {I(want, "script")}");
            if (t.Party.CurrentIndex != I(want, "current"))
                d.Add($"current {t.Party.CurrentIndex}, program {I(want, "current")}");
            return d.Count == 0 ? null : $"read {k}: " + string.Join("; ", d.Take(6));
        }

        vm.RunAreaEntry();
        bool over = vm.LeaveArea || vm.DemoEntryRan, top;
        if (shots.Count == 0)
        {
            var steps = o.GetProperty("rest").EnumerateArray().Select(s => s[0].GetInt32()).ToList();
            var got = sink.Steps.OrderBy(s => s.Seq).Select(s => (int)s.Pc).ToList();
            return over && got.SequenceEqual(steps) && t.Party.Members.Count == I(o, "members") ? null
                : $"the program ended in the entry (demo {I(c, "demo")}): over {over}, {got.Count} steps of {steps.Count}, {t.Party.Members.Count} members";
        }
        for (int k = 0; ; k++)
        {
            reads++;
            m.WriteByteAt(0x7EC9, 0); // the command read's own start
            if (Differs(k) is { } d)
                return d;
            if (k + 1 >= shots.Count)
                break;
            if (over)
                return $"over at read {k}, the program goes on";
            int key = keys[k];
            if (key == Look)
                m.WriteByteAt(0x7ECA, (byte)(m.ReadByteAt(0x7ECA) | 2));
            var r = key == Camp ? vm.RunCampCommand() : m.ReadByteAt(0x7ECA) > 1 ? vm.RunLookCommand()
                : vm.RunStepAfterRead(mem =>
                {
                    if (mem.GameMode == 4)
                        mem.Position.X = (byte)((mem.Position.X + 1) & 15);
                });
            top = key == Step;
            over = r.AreaLoopEnded || vm.LeaveArea;
            if (!over)
                vm.CommandRead(top);
        }
        return null;
    }

    private static string Latin(string hex) => new(Convert.FromHexString(hex).Select(b => (char)b).ToArray());

    /// <summary>The script loader <c>tpov_0041:0313</c>: the block it asks for (ECL and the disk, 1 for the demo's disk 5) and the area.</summary>
    [DkkProgramFact(Fixture)]
    public void Script_loader_matches_the_program()
    {
        int n = 0;
        foreach (var c in Root.GetProperty("loads").EnumerateArray())
        {
            n++;
            var asked = c.GetProperty("asked");
            int disk = I(c, "disk");
            Assert.Equal(("ECL" + (disk == 5 ? 1 : disk), I(c, "id")), (Latin(asked[0].GetString()!), asked[2].GetInt32()));
            var m = new EclMemory(null, EclProfiles.Dkk110);
            m.LoadScriptBlock(Enumerable.Repeat((byte)0xEE, 0x1E02).ToArray());
            m.LoadScriptBlock(Convert.FromHexString(c.GetProperty("block").GetString()!));
            var want = Convert.FromHexString(c.GetProperty("area").GetString()!);
            Assert.Equal(want.Concat(new byte[0x1E00 - want.Length]), Enumerable.Range(0x8000, 0x1E00).Select(a => m.ReadByteAt((ushort)a)));
        }
        Assert.Equal(12, n);
    }

    [DkkProgramFact(Fixture)]
    public void Script_init_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Root.GetProperty("init").EnumerateArray())
        {
            n++;
            var t = Start(c);
            t.Vm.LoadingSave = I(c, "loading") != 0;
            var before = Cells().Select(a => t.M.ReadByteAt((ushort)a)).ToArray();
            t.Vm.InitScript();
            var d = Compare(c, t, before);
            // DS:DB74 := 1 and DS:C5F6 / C5F7 are in the state; the vectors:
            var want = c.GetProperty("out").GetProperty("vectors").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            if (!t.Vm.Vectors.Select(v => (int)v).SequenceEqual(want))
                d.Add($"vectors {string.Join(",", t.Vm.Vectors)}, program {string.Join(",", want)}");
            if (d.Count > 0)
                fails.Add($"case {n}: " + string.Join("; ", d.Take(8)));
        }
        Assert.True(n > 0 && fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(8)));
    }

    [DkkProgramFact(Fixture)]
    public void View_distance_matches_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Root.GetProperty("view").EnumerateArray())
        {
            n++;
            var walls = c.GetProperty("walls").EnumerateArray().Select(w => w.EnumerateArray().Select(v => v.GetInt32()).ToArray())
                .ToDictionary(w => (w[0], w[1], w[2]), w => w[3]);
            var m = new EclMemory(null, EclProfiles.Dkk110);
            m.WriteByteAt(0x4BE6, (byte)I(c, "viewflag"));
            m.WriteByteAt(0x7EC1, 77);
            (m.Position.X, m.Position.Y, m.Position.Facing) = ((byte)I(c, "x"), (byte)I(c, "y"), (byte)I(c, "facing"));
            var host = new EncounterHost(m, new ScriptedEclHost(), new ScriptedEncounterUi(), new RecordingCombatRunner())
            {
                Map = new Asked(walls),
            };
            int got = host.ViewDistance(), cell = m.ReadByteAt(0x7EC1);
            if (got != I(c, "distance") || cell != I(c, "cell"))
                fails.Add($"case {n}: {got} cell {cell}, program {I(c, "distance")} cell {I(c, "cell")}");
        }
        Assert.True(n > 0 && fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(8)));
    }

    private sealed class Asked(Dictionary<(int, int, int), int> walls) : IWallMap
    {
        public int WallType(int x, int y, int face) => walls[(x, y, face)]; // a square the program never asked for throws
    }

    /// <summary>Up and Down in a script's menu (<c>tpov_0041:1631</c>): the member they leave current.</summary>
    [DkkProgramFact(Fixture)]
    public void Menu_member_keys_match_the_program()
    {
        var rows = Root.GetProperty("picks").EnumerateArray().Select(r => r.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToList();
        Assert.Contains(rows, r => r[3] != 1);
        foreach (var r in rows)
        {
            var m = new EclMemory(null, EclProfiles.Dkk110) { Party = new EclParty(), GameMode = (byte)r[0] };
            for (int i = 0; i < 3; i++)
                m.Party.Members.Add(new EclCharacter(new byte[436]));
            m.Party.CurrentIndex = 1;
            m.WriteByteAt(0x4CF7, (byte)r[1]);
            if (PartySelection.DkkMenuPicks(m))
                PartySelection.SelectSotsb(m.Party, r[2] == 0x48 ? PartySelection.SotsbUp : PartySelection.SotsbDown);
            Assert.Equal((r[0], r[1], r[2], r[3]), (r[0], r[1], r[2], m.Party.CurrentIndex));
        }
    }

    [DkkProgramFact(Fixture)]
    public void If_skips_match_the_program()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var c in Root.GetProperty("skip").EnumerateArray())
        {
            n++;
            var code = Convert.FromHexString(c.GetProperty("code").GetString()!);
            var m = new EclMemory(null, EclProfiles.Dkk110) { Party = new EclParty() };
            m.WriteByteAt(0x8200, EclOpcodes.IfEq);
            for (int i = 0; i < code.Length; i++)
                m.WriteByteAt((ushort)(0x8201 + i), code[i]);
            var vm = new EclVm(m, new ScriptedEclHost()) { Pc = 0x8200 };
            vm.Step();
            if (vm.Pc - 0x8201 != I(c, "length"))
                fails.Add($"opcode {code[0]:X2}: {vm.Pc - 0x8201} bytes, program {I(c, "length")}");
        }
        Assert.True(n > 0 && fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(12)));
    }
}
