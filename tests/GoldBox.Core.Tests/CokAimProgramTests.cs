using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's Aim and the AI's target search against the program (tools/scripts/cok_aim_oracle.py, fixture
/// cok/program-v1.2/aim.json, s227 lane I): Aim <c>tpov_0088:3b80</c> whole with its menu <c>:3026</c>, walk
/// <c>:33ce</c>, list <c>:38d2</c> and step <c>:39ad</c> (<see cref="FightMenu"/>'s SotsbAim with CokAim's rules),
/// Target <c>:3219</c> (<see cref="FightMenu.TargetAttack"/>) and the search <c>:3f9f</c>
/// (<see cref="MonsterAi.AcquireTarget"/>). The attack <c>:1a45</c>, its note <c>:19b6</c> and the effects' triggers are
/// answered by the case on both sides.
/// </summary>
public class CokAimProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "aim.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || CokData.Dir is null)
                Skip = "needs the private fixture cok/program-v1.2/aim.json and GOLDBOX_COK_DIR";
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    /// <summary>The case's side of the fight: the scripted effects, menus and question.</summary>
    private sealed class Script : IFightEffects, IFightMenuChooser
    {
        public readonly List<EclCharacter> All = [];
        public readonly List<string> Log = [];
        public readonly HashSet<(int, int)> Blocks = [];
        public Queue<string> Keys = new(), Answers = new();

        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            Log.Add($"trig {trigger} {All.IndexOf(c)}");
            if (Blocks.Contains((trigger, All.IndexOf(c))))
                fight.TargetBlocked = 1;
        }

        public void Removed(EclCharacter c, byte[] effect) { }

        private string Key()
        {
            string k = Keys.Count > 0 ? Keys.Dequeue() : "Esc";
            Log.Add($"key {k}");
            return k;
        }

        public AimKey ChooseAim(FightMenu menu, AimView view)
        {
            if (view.Attack)
                Log.Add($"range {view.Distance}");
            if (view.Candidate is { } cand)
                Log.Add($"panel {All.IndexOf(cand)}");
            Log.Add($"aim {(view.TargetOffered ? 1 : 0)}");
            return Key() switch
            {
                "N" => AimKey.Next,
                "P" => AimKey.Prev,
                "M" => AimKey.Manual,
                "T" => AimKey.Target,
                "C" => AimKey.Center,
                "E" or "Esc" or "nil" => AimKey.Exit,
                _ => AimKey.Other, // an extended key or space: nothing
            };
        }

        private static readonly string[] Dirs = ["Up", "PgUp", "Right", "PgDn", "Down", "End", "Left", "Home"];

        public ManualInput ChooseManual(FightMenu menu, ManualView view)
        {
            if (view.Attack && view.LineReached)
                Log.Add($"range {view.Distance}");
            if (view.Creature is { } who)
                Log.Add($"panel {All.IndexOf(who)}");
            Log.Add($"walk {(view.TargetOffered ? 1 : 0)} {view.X} {view.Y}");
            string k = Key();
            return k switch
            {
                "T" => ManualInput.Target,
                "E" or "Esc" => ManualInput.Exit,
                "Space" => ManualInput.Center,
                _ => new ManualInput(Array.IndexOf(Dirs, k)),
            };
        }

        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally)
        {
            string a = Answers.Count > 0 ? Answers.Dequeue() : "N";
            Log.Add($"ask {a}");
            return a == "Y";
        }

        public void Notice(FightNotice notice, EclCharacter? who)
        {
            if (notice == FightNotice.Sweeps)
                Log.Add("sweep");
            else if (notice == FightNotice.GodsIntervene)
                Log.Add("gods");
        }

        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => throw new InvalidOperationException();
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => throw new InvalidOperationException();
        public bool ConfirmFlee(FightMenu menu) => throw new InvalidOperationException();
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => throw new InvalidOperationException();
    }

    private static List<string> ProgramLog(JsonElement k) => k.GetProperty("log").EnumerateArray()
        .Select(e => string.Join(' ', e.EnumerateArray().Select(x => x.ToString()))).ToList();

    private static (Fight Fight, Script Script, TurboPascalRandom Rng) Build(JsonElement k)
    {
        var kit = Kit.Value;
        var map = new CombatMap(kit.Tables) { Cok = true };
        Convert.FromHexString(k.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var s = new Script();
        s.All.AddRange(k.GetProperty("records").EnumerateArray()
            .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)));
        var all = s.All;
        var places = k.GetProperty("places").EnumerateArray().ToList();
        for (int i = 0; i < places.Count; i++)
        {
            map.SetSlotCreature(i + 1, all[i]);
            map.SetSlotPosition(i + 1, places[i][0].GetInt32(), places[i][1].GetInt32());
            map.SetSlotSize(i + 1, places[i][2].GetInt32());
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        if (k.TryGetProperty("bodies", out var bodies))
            foreach (var b in bodies.EnumerateArray())
                map.Bodies.Add(new CombatMap.Body(all[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), 5));
        var rng = new TurboPascalRandom(k.TryGetProperty("seed", out var seed) ? seed.GetUInt32() : 1);
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange(all);
        EncounterHost.WriteCell(memory, EncounterHost.AttackedAllies, 0);
        var fight = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(), map, s)
        {
            Program = kit.Program,
            Cok = true,
        };
        var combats = k.GetProperty("combats").EnumerateArray().ToList();
        var effs = k.GetProperty("effects").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
        {
            Convert.FromHexString(combats[i].GetString()!).AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(all[i]).Bytes);
            foreach (var e in effs[i].EnumerateArray())
                all[i].Effects.Add([.. e.EnumerateArray().Select(x => (byte)x.GetInt32()), 0, 0, 0, 0]);
        }
        foreach (var it in k.GetProperty("items").EnumerateArray())
            all[0].Items.Add(Convert.FromHexString(it.GetString()!));
        foreach (var b in k.GetProperty("blocks").EnumerateArray())
            s.Blocks.Add((b[0].GetInt32(), b[1].GetInt32()));
        int y = k.GetProperty("yeller").GetInt32();
        fight.CokYeller = y >= 0 ? all[y] : null;
        var want = ProgramLog(k);
        s.Keys = new(want.Where(l => l.StartsWith("key ")).Select(l => l[4..]));
        s.Answers = new(want.Where(l => l.StartsWith("ask ")).Select(l => l[4..]));
        fight.State.Flight = f => s.Log.Add($"fly {f.FromX} {f.FromY} {f.ToX} {f.ToY}");
        bool attackDone = k.GetProperty("attackDone").GetInt32() != 0;
        fight.NoteSeam = (a, d) => s.Log.Add($"note {all.IndexOf(a)} {all.IndexOf(d)}");
        byte[]? ammo = null;
        fight.AttackAmmoSeam = x => ammo = x;
        fight.MakeAttackSeam = (a, d, _) =>
        {
            s.Log.Add($"attack {all.IndexOf(a)} {all.IndexOf(d)} {(ammo is null ? -1 : a.Items.IndexOf(ammo))} {a.Record[0x18F]}");
            return new FightRules.AttackOutcome(false, false, attackDone, 0, 0);
        };
        return (fight, s, rng);
    }

    /// <summary>The program's heap pointers in a record: the effects, items and equipment, next and combat record.</summary>
    private static readonly (int From, int To)[] Pointers = [(0xE3, 0xE7), (0x143, 0x17B), (0x17F, 0x187)];

    private static void Records(List<string> fails, int n, JsonElement k, Fight fight, List<EclCharacter> all)
    {
        static byte[] After(JsonElement k, string before, string after, int i) => Convert.FromHexString(
            k.GetProperty(after).TryGetProperty(i.ToString(), out var a) ? a.GetString()! : k.GetProperty(before)[i].GetString()!);
        for (int i = 0; i < all.Count; i++)
        {
            var want = After(k, "records", "recordsAfter", i);
            for (int b = 0; b < want.Length; b++)
                if (all[i].Record[b] != want[b] && !Pointers.Any(p => b >= p.From && b < p.To))
                    fails.Add($"case {n} record {i} +0x{b:X}: {all[i].Record[b]:x2} vs {want[b]:x2}");
            var wc = After(k, "combats", "combatsAfter", i);
            var gc = fight.Record(all[i]).Bytes;
            for (int b = 0; b < CombatRecord.Size; b++)
                if (gc[b] != wc[b] && b is < 0x0A or > 0x0D)
                    fails.Add($"case {n} combat {i} +0x{b:X}: {gc[b]:x2} vs {wc[b]:x2}");
        }
    }

    private static void Logs(List<string> fails, int n, List<string> got, List<string> want)
    {
        // the panel is drawn before the target test in the program, after it here: the triggers in their own order
        static List<string> Trigs(List<string> l) => l.Where(e => e.StartsWith("trig")).ToList();
        static List<string> Rest(List<string> l) => l.Where(e => !e.StartsWith("trig")).ToList();
        if (!Rest(got).SequenceEqual(Rest(want)))
            fails.Add($"case {n}: [{string.Join(", ", Rest(got))}]\n   want [{string.Join(", ", Rest(want))}]");
        else if (!Trigs(got).SequenceEqual(Trigs(want)))
            fails.Add($"case {n} triggers: [{string.Join(", ", Trigs(got))}]\n   want [{string.Join(", ", Trigs(want))}]");
    }

    private static int Has(List<string> log, string what) => log.Any(l => l.StartsWith(what)) ? 1 : 0;

    /// <summary>Where the program offers Target with no creature though squares are not allowed (the original bug fixed,
    /// docs/re/original-bugs.md) the case is compared up to that menu, which here shows no Target.</summary>
    [OracleFact]
    public void Aim_matches_tpov_0088_3b80()
    {
        var fails = new List<string>();
        int n = 0, walks = 0, attacks = 0, asked = 0, sweeps = 0, squaresTaken = 0, bodies = 0, bugs = 0, done = 0;
        foreach (var k in Root.Value.GetProperty("aim").EnumerateArray())
        {
            n++;
            var (fight, s, _) = Build(k);
            bool squares = k.GetProperty("squares").GetInt32() != 0;
            bool got = new FightMenu(fight, s.All[0], s).CotabAim(k.GetProperty("range").GetInt32(),
                k.GetProperty("attack").GetInt32() != 0, squares, k.GetProperty("takes").GetInt32() != 0,
                out var who, out var square);
            var want = ProgramLog(k);
            int bug = squares ? -1 : Enumerable.Range(0, want.Count).Where(i => want[i] == "aim 1"
                && !want.Take(i).Reverse().TakeWhile(l => !l.StartsWith("key")).Any(l => l.StartsWith("panel"))).FirstOrDefault(-1);
            if (bug >= 0)
            {
                bugs++;
                Logs(fails, n, s.Log.Take(bug + 1).ToList(), [.. want.Take(bug), "aim 0"]);
                continue;
            }
            Logs(fails, n, s.Log, want);
            if ((got ? 1 : 0) != k.GetProperty("done").GetInt32())
                fails.Add($"case {n}: done {got}");
            var r = k.GetProperty("result");
            if (got && ((who is null ? -1 : s.All.IndexOf(who)) != r[0].GetInt32() || square != (r[1].GetInt32(), r[2].GetInt32())))
                fails.Add($"case {n}: result {(who is null ? -1 : s.All.IndexOf(who))} {square} vs {r}");
            if (EncounterHost.ReadCell(fight.Memory, EncounterHost.AttackedAllies) != k.GetProperty("allies").GetInt32())
                fails.Add($"case {n}: attacked allies");
            Records(fails, n, k, fight, s.All);
            walks += Has(want, "walk");
            attacks += Has(want, "attack");
            asked += Has(want, "ask");
            sweeps += Has(want, "sweep");
            squaresTaken += got && who is null ? 1 : 0;
            bodies += k.GetProperty("bodies").GetArrayLength() > 0 ? 1 : 0;
            done += got ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(12)));
        Assert.True(n >= 1000 && walks > 300 && attacks > 100 && asked > 30 && bodies > 150 && squaresTaken > 10 && done > 200,
            $"{n} cases, {walks} walks, {attacks} attacks, {asked} asked, {sweeps} sweeps, {bodies} bodies, {squaresTaken} squares, {bugs} bug cases, {done} done");
    }

    [OracleFact]
    public void Target_matches_tpov_0088_3219()
    {
        var fails = new List<string>();
        int n = 0, ammo = 0, asked = 0, sweeps = 0, refused = 0;
        foreach (var k in Root.Value.GetProperty("target").EnumerateArray())
        {
            n++;
            var (fight, s, _) = Build(k);
            bool got = new FightMenu(fight, s.All[0], s).TargetAttack(s.All[k.GetProperty("target").GetInt32()]);
            var want = ProgramLog(k);
            Logs(fails, n, s.Log, want);
            if ((got ? 1 : 0) != k.GetProperty("done").GetInt32())
                fails.Add($"case {n}: done {got}");
            if (EncounterHost.ReadCell(fight.Memory, EncounterHost.AttackedAllies) != k.GetProperty("allies").GetInt32())
                fails.Add($"case {n}: attacked allies");
            Records(fails, n, k, fight, s.All);
            ammo += want.Any(l => l.StartsWith("attack") && l.Split(' ')[3] != "-1") ? 1 : 0;
            asked += Has(want, "ask");
            sweeps += Has(want, "sweep");
            refused += 1 - Has(want, "attack");
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(12)));
        Assert.True(n >= 500 && ammo > 100 && asked > 100 && sweeps > 10 && refused > 30,
            $"{n} cases, {ammo} with ammunition, {asked} asked, {sweeps} sweeps, {refused} refused");
    }

    [OracleFact]
    public void The_ais_target_search_matches_tpov_0088_3f9f()
    {
        var fails = new List<string>();
        int n = 0, found = 0, yelled = 0, kept = 0, none = 0, moved = 0, unheeded = 0;
        foreach (var k in Root.Value.GetProperty("search").EnumerateArray())
        {
            n++;
            var (fight, s, rng) = Build(k);
            int other = k.GetProperty("other").GetInt32(), want = k.GetProperty("otherAfter").GetInt32();
            fight.Record(s.All[0]).Other = other >= 0 ? s.All[other] : null;
            if (fight.CokYeller is { } yeller)
            {
                fight.CokYeller = null; // the order before the yeller's swap
                int at = FightSearch.EnemiesNear(fight, s.All[0], k.GetProperty("range").GetInt32()).ToList().IndexOf(yeller);
                fight.CokYeller = yeller;
                bool heeds = s.All[0].HasEffect(Fight.CokYellEffect);
                moved += heeds && at > 0 ? 1 : 0;
                unheeded += !heeds && at >= 0 ? 1 : 0;
            }
            bool got = MonsterAi.AcquireTarget(fight, s.All[0], k.GetProperty("range").GetInt32(),
                k.GetProperty("relaxed").GetInt32() != 0, k.GetProperty("force").GetInt32() != 0);
            Logs(fails, n, s.Log, ProgramLog(k));
            var after = fight.Record(s.All[0]).Other;
            if ((got ? 1 : 0) != k.GetProperty("found").GetInt32())
                fails.Add($"case {n}: found {got}");
            if ((after is null ? -1 : s.All.IndexOf(after)) != want)
                fails.Add($"case {n}: target {(after is null ? -1 : s.All.IndexOf(after))} vs {want}");
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n}: seed");
            if (((CombatMap)fight.Geometry).Arena.LineMode != k.GetProperty("lineMode").GetInt32())
                fails.Add($"case {n}: arena +6");
            Records(fails, n, k, fight, s.All);
            found += got ? 1 : 0;
            none += got ? 0 : 1;
            kept += got && other == want ? 1 : 0;
            yelled += got && other != want && want == k.GetProperty("yeller").GetInt32() && s.All[0].HasEffect(Fight.CokYellEffect) ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(12)));
        Assert.True(n >= 500 && found > 200 && none > 50 && kept > 20 && yelled > 10 && moved >= 10 && unheeded > 30,
            $"{n} cases, {found} found, {none} none, {kept} kept, {yelled} on the yeller, {moved} moved first, {unheeded} unheeded");
    }

    /// <summary>Alt-X <c>tpov_0088:41e2</c>: the menu's command with the Client's word test (ExploreScreen.AltXAllowed:
    /// ParamStr(2) against <c>PartyMsg.DebugWord</c>, read from the program).</summary>
    [OracleFact]
    public void Alt_x_matches_tpov_0088_41e2()
    {
        var fails = new List<string>();
        string word = CokProgram.Open(CokData.Open())!.Texts()[GoldBox.Data.Cotab.CotabTextCatalog.DebugWordKey];
        int n = 0, worked = 0;
        foreach (var k in Root.Value.GetProperty("altx").EnumerateArray())
        {
            n++;
            var (fight, s, _) = Build(k);
            var map = (CombatMap)fight.Geometry;
            bool got = new FightMenu(fight, s.All[0], s)
            {
                CheatEnabled = CotabTitle.IsDebugWord(CotabTitle.ParamStr("X " + k.GetProperty("param").GetString(), 2), word),
            }.Perform(FightCommand.GodsIntervene);
            Logs(fails, n, s.Log, ProgramLog(k));
            if ((got ? 1 : 0) != k.GetProperty("found").GetInt32())
                fails.Add($"case {n}: answer {got}");
            var sizes = k.GetProperty("sizes").EnumerateArray().Select(x => x.GetInt32()).ToList();
            for (int i = 1; i < sizes.Count; i++)
                if (map.SlotSize(i) != sizes[i])
                    fails.Add($"case {n}: slot {i} size {map.SlotSize(i)} vs {sizes[i]}");
            Records(fails, n, k, fight, s.All);
            worked += got ? 1 : 0;
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(12)));
        Assert.True(n >= 300 && worked is > 60 and < 240, $"{n} cases, {worked} worked");
    }
}
