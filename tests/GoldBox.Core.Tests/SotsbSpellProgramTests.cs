using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Sotsb;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's spells (unit <c>tpov_0113</c>, docs/re/sotsb-spells.md) against the program itself: the private fixture
/// <c>sotsb/program-v1.30/spells.json</c> (<c>tools/scripts/sotsb_cast_oracle.py</c>) holds the spell, routine and learn
/// tables after the builder <c>tpov_0113:67a1</c>, and made-up characters run through the castable test <c>:0000</c>,
/// the casting level <c>tpov_0151:2e86</c> with range <c>:0ee1</c> and duration <c>:0f97</c>, the lists <c>:0b3e</c>
/// and the cast <c>:1403</c> outside a fight (pick and routines for real). Core must give the same answers, records,
/// effects, targets and RandSeed.
/// </summary>
public sealed partial class SotsbSpellProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "spells.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/spells.json";
            else if (!SotsbData.Present)
                Skip = SotsbData.SkipReason;
        }
    }

    private const int Rec = 0x1B7;

    private static readonly Lazy<SotsbGameDirectory> Dir = new(() => new SotsbGameDirectory(SotsbData.Dir!));
    private static readonly Lazy<FightKit> Kit = new(() => SotsbFight.Kit(Dir.Value.RulesTables()!, Dir.Value.ItemTypes()!)!);
    /// <summary>The stat recalculation <c>tpov_0151:2141</c> on the segment an imported module gives (as
    /// SotsbRecalcTests).</summary>
    private static readonly Lazy<SotsbRecalc> Recalc = new(() =>
    {
        var program = SotsbProgram.Open(new SotsbContent(SotsbData.Dir!))!;
        var rules = SotsbProgramImport.Decode(program);
        var start = Directory.EnumerateFiles(SotsbData.Dir!).First(f =>
            string.Equals(Path.GetFileName(f), "START.EXE", StringComparison.OrdinalIgnoreCase));
        var bits = SotsbRecalcRules.ClassBits(SotsbItemClassBits.Read(File.ReadAllBytes(start))!)!;
        return new SotsbRecalc(SotsbRecalcRules.Segment(rules, bits, SotsbProgramImport.RecalcCells(rules, program.Program.Ds))!);
    });
    private static readonly Lazy<JsonDocument> Doc = new(() => JsonDocument.Parse(File.ReadAllText(File_!)));

    private static IEnumerable<JsonElement> Of(string kind) =>
        Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == kind);

    private static byte[] LearnTable() => Convert.FromHexString(Doc.Value.RootElement.GetProperty("table").GetProperty("learn").GetString()!);

    /// <summary>The record with the oracle's cleared pointers (effects, items, link, combat; readied unless kept).</summary>
    private static EclCharacter Load(JsonElement c, bool readied = false)
    {
        var b = Convert.FromHexString(c.GetProperty("record").GetString()!);
        foreach (var (o, n) in new[] { (0xFB, 4), (0x161, 4), (0x165, readied ? 0 : 52), (0x19D, 4), (0x1A1, 4) })
            Array.Clear(b, o, n);
        var x = new EclCharacter(b, Rec, CreatureLayout.Sotsb);
        foreach (var e in c.GetProperty("effects").EnumerateArray())
        {
            var r = new byte[EclCharacter.EffectRecordSize];
            Convert.FromHexString(e.GetString()!).CopyTo(r, 0);
            x.Effects.Add(r);
        }
        if (c.TryGetProperty("items", out var items))
            foreach (var it in items.EnumerateArray())
            {
                var ib = Convert.FromHexString(it.GetString()!);
                Array.Clear(ib, 0x2A, 4);
                Array.Clear(ib, 0x3F, 4);
                x.Items.Add(ib);
            }
        return x;
    }

    private static bool Pointer(int i) => i is >= 0xFB and < 0xFF or >= 0x161 and < 0x199 or >= 0x19D and < 0x1A5;

    private static void Done(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(30)));
    }

    /// <summary><c>rules/spells.json</c> as <c>goldbox-import sotsb</c> decodes it, the kit's table, and Core's routine
    /// table are the program's own (after <c>tpov_0113:67a1</c>).</summary>
    [OracleFact]
    public void The_spell_and_routine_tables_are_the_programs()
    {
        var t = Doc.Value.RootElement.GetProperty("table");
        var bytes = Convert.FromHexString(t.GetProperty("spells").GetString()!);
        var rules = SotsbProgramImport.Decode(SotsbProgram.Open(SotsbData.Open())!).Spells!;
        Assert.Equal(0x449D, rules.DsOffset);
        Assert.Equal(117, rules.Spells.Count);
        foreach (var s in rules.Spells)
        {
            var e = bytes.AsSpan(16 * (s.Id - 1), 16).ToArray();
            int[] got = [s.CastClass, s.Level, s.RangeFixed, s.RangePerLevel, s.DurationFixed, s.DurationPerLevel, s.Area,
                s.Target, s.Save, s.SaveType, s.Effect, s.WhenCast, s.CastTime, s.AiPriority, s.Offensive, s.AiRadius];
            Assert.Equal(e.Select(b => (int)b), got);
            var k = Kit.Value.Spells[s.Id];
            Assert.Equal(e[0], k.CastClass);
            Assert.Equal(e[7], k.Target);
        }
        var routines = t.GetProperty("routines").EnumerateArray().Select(r => r.GetInt32()).ToArray();
        Assert.Equal(routines, FightSpells.SotsbRoutines.Select(r => (int)r));
        Assert.Equal(117, t.GetProperty("names").GetArrayLength());
    }

    [OracleFact]
    public void Castable_matches_tpov_0113_0000()
    {
        var fails = new List<string>();
        int n = 0, yes = 0;
        var table = Kit.Value.Spells;
        foreach (var k in Of("cancast"))
        {
            var c = Load(k.GetProperty("creatures")[0], readied: true);
            int id = k.GetProperty("id").GetInt32();
            // ids 118..127 (AND 0x7F) read the bytes past the table (DS:449D + 16·id); the lists never hold one
            if ((id & 0x7F) > FightSpells.SotsbLastId)
                continue;
            bool got = FightSpells.SotsbCanCast(table[id & 0x7F].CastClass, c, k.GetProperty("scroll").GetInt32() != 0,
                k.GetProperty("fight").GetInt32() != 0);
            int want = k.GetProperty("result").GetProperty("answer").GetInt32();
            yes += want;
            if ((got ? 1 : 0) != want)
                fails.Add($"case {n} id {id}: {got}");
            n++;
        }
        Assert.True(yes > 30, $"{yes} castable");
        Done(fails, n, 250);
    }

    private sealed class Run
    {
        public required List<EclCharacter> All;
        public required TurboPascalRandom Rng;
        public required EffectHandlers Effects;
        public required FightSpells Spells;
        public required EclMemory Memory;
    }

    private static Run Build(JsonElement k)
    {
        var kit = Kit.Value;
        var all = k.GetProperty("creatures").EnumerateArray().Select(c => Load(c)).ToList();
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var memory = new EclMemory(profile: EclProfiles.Sotsb13) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange(all);
        var fx = new EffectHandlers(rng.Next, kit.Names)
        {
            Cotab = true, Sotsb = true, SotsbSpellTable = kit.SotsbSpellBytes, SotsbClassLevels = kit.SotsbClassLevels,
            HealWrapsAsProgram = true, // the maximum HP rebuilt from the rolled ones, as the program
            SotsbHammerAsProgram = true, // 28's handler 0x17 as the program runs it (the hammer never readied)
        };
        var spells = new FightSpells(kit.Spells, fx, rng.Next)
        {
            Cotab = true, Globals = memory.SpellGlobals, SotsbMemory = memory, SotsbBlastAsProgram = true,
            SotsbHarmAsProgram = true,
        };
        // the area modifiers [DS:67CA] + 0x6E0 / 0x6E2 / 0x6E4 ($7F70..$7F72) of the routine cases
        if (k.TryGetProperty("mods", out var mods))
            for (int i = 0; i < 3; i++)
                memory.Write((ushort)(0x7F70 + i), (ushort)mods[i].GetInt32());
        fx.Recalculate = c => Recalc.Value.Stat(c, memory.Read(0x7F72));
        fx.List = () => all;
        fx.CurrentCharacter = () => memory.Party.Current;
        return new Run { All = all, Rng = rng, Effects = fx, Spells = spells, Memory = memory };
    }

    [OracleFact]
    public void Casting_level_range_and_duration_match_tpov_0151_2e86()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("level"))
        {
            var r = Build(k);
            int id = k.GetProperty("id").GetInt32();
            r.Spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
            var res = k.GetProperty("result");
            byte level = r.Spells.CasterLevel(id), range = r.Spells.Range(id);
            ushort duration = r.Spells.Duration(id);
            if (level != res.GetProperty("level").GetInt32() || range != res.GetProperty("range").GetInt32() ||
                duration != res.GetProperty("duration").GetInt32() || r.Rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n} id {id}: {level} {range} {duration}, program {res.GetProperty("level")} " +
                          $"{res.GetProperty("range")} {res.GetProperty("duration")}");
            n++;
        }
        Done(fails, n, 300);
    }

    /// <summary><c>tpov_0113:0b3e</c> modes 0, 1, 4, 5: the rows (DS:60E9), their counts (DS:5D00), the stars of the
    /// pending rows and where the level headings go (the node list DS:5CFC; a heading's text starts with the level's
    /// ordinal).</summary>
    [OracleFact]
    public void Lists_match_tpov_0113_0b3e()
    {
        var fails = new List<string>();
        int n = 0, rows = 0;
        var table = Kit.Value.Spells;
        var learn = LearnTable();
        foreach (var k in Of("list"))
        {
            var c = Load(k.GetProperty("creatures")[0]);
            int mode = k.GetProperty("mode").GetInt32();
            var got = SotsbSpellLists.Build(mode, c, table, id => FightSpells.SotsbCanCast(table[id].CastClass, c, false, false), learn);
            var res = k.GetProperty("result");
            var ids = res.GetProperty("ids").EnumerateArray().Select(v => v.GetInt32()).TakeWhile(v => v != 0).ToList();
            var counts = res.GetProperty("counts").EnumerateArray().Select(v => v.GetInt32()).ToList();
            var want = new List<string>();
            foreach (var node in res.GetProperty("nodes").EnumerateArray())
            {
                string text = node[0].GetString()!;
                want.Add(node[1].GetInt32() == 1 ? $"H{text[0]}" : text.StartsWith(" *") ? "*" : "-");
            }
            var have = new List<string>();
            foreach (var row in got)
            {
                if (row.HeadingLevel is { } h)
                    have.Add(h == 0 ? "H " : $"H{h}"); // level 0 (ids 101..109): the ordinal DS:09E1 is blank
                have.Add(row.Pending ? "*" : "-");
            }
            string what = $"case {n} mode {mode}";
            if ((got.Count > 0 ? 1 : 0) != res.GetProperty("ok").GetInt32())
                fails.Add($"{what}: answer");
            if (!got.Select(r => r.Spell).SequenceEqual(ids))
                fails.Add($"{what}: ids {string.Join(",", got.Select(r => r.Spell))} vs {string.Join(",", ids)}");
            else if (!got.Select(r => r.Count).SequenceEqual(counts.Take(got.Count)))
                fails.Add($"{what}: counts");
            if (!have.SequenceEqual(want))
                fails.Add($"{what}: nodes {string.Join("", have)} vs {string.Join("", want)}");
            rows += got.Count;
            n++;
        }
        Assert.True(rows > 500, $"{rows} rows");
        Done(fails, n, 240);
    }

    /// <summary>
    /// <c>tpov_0113:1403</c>(spell, 0, announce, var done) outside a fight: the combat-only question, the effect-0x44
    /// refusal, the pick <c>:1253</c> (the member pick answered as the oracle's), the Invisibility removal, the
    /// memorised-spell removal and the routines Core models (<see cref="FightSpells.SotsbModelled"/>; the cases of the
    /// others are counted, not compared).
    /// </summary>
    [OracleFact]
    public void Cast_outside_a_fight_matches_tpov_0113_1403()
    {
        var fails = new List<string>();
        int n = 0, skipped = 0;
        var modelled = new HashSet<int>();
        foreach (var k in Of("cast"))
        {
            var r = Build(k);
            int sp = k.GetProperty("spell").GetInt32();
            int cur = k.GetProperty("current").GetInt32();
            r.Memory.Party.CurrentIndex = cur;
            var cc = new CampCast(r.Spells, r.Memory.Party);
            r.Spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
            int rem = k.GetProperty("remembered").GetInt32();
            r.Memory.SpellGlobals.Ds6DB5 = rem >= 0 ? r.All[rem] : null;
            var answers = new Queue<int>(k.GetProperty("answers").EnumerateArray().Select(a => a.GetInt32()));
            var members = new Queue<int>(k.GetProperty("members").EnumerateArray().Select(a => a.GetInt32()));
            bool routineRuns = r.Spells.Table[sp].Target != 0 && !r.Spells.SotsbCannotCast(r.All[cur]);
            if (routineRuns && !r.Spells.SotsbModelled(sp))
            {
                skipped++;
                continue;
            }
            var before = r.All.Select(c => (byte[])c.Record.Clone()).ToList();
            bool done = false;
            var outcome = cc.Run(sp, k.GetProperty("announce").GetInt32() != 0, new CampCast.Hooks
            {
                CombatOnly = (_, _) => (answers.Count > 0 ? answers.Dequeue() : 'Y') == 'Y',
                PickMember = _ =>
                {
                    int m = members.Count > 0 ? members.Dequeue() : -1;
                    return m >= 0 && m < r.All.Count ? r.All[m] : null;
                },
            }, ref done);
            if (outcome == CampCast.Outcome.Cast)
                modelled.Add(sp);
            var res = k.GetProperty("result");
            string what = $"case {n} spell {sp} ({outcome})";
            if ((done ? 1 : 0) != res.GetProperty("done").GetInt32())
                fails.Add($"{what}: done {done}");
            var cs = res.GetProperty("creatures");
            for (int i = 0; i < r.All.Count; i++)
            {
                var want = (byte[])before[i].Clone();
                foreach (var ch in cs[i].GetProperty("changed").EnumerateArray())
                    want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
                var have = r.All[i].Record;
                var diff = Enumerable.Range(0, Rec).Where(j => !Pointer(j) && have[j] != want[j]).ToList();
                if (diff.Count > 0)
                    fails.Add($"{what}: creature {i} bytes " + string.Join(" ", diff.Take(6).Select(j => $"{j:X}:{have[j]:X2}/{want[j]:X2}")));
                string effects = string.Join(" ", r.All[i].Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
                string wantEffects = string.Join(" ", cs[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
                if (effects != wantEffects)
                    fails.Add($"{what}: creature {i} effects {effects} vs {wantEffects}");
            }
            if (outcome is CampCast.Outcome.Cast or CampCast.Outcome.NoTarget)
            {
                string targets = string.Join(",", r.Spells.Targets.Select(t => t is null ? -1 : r.All.IndexOf(t)));
                string wantTargets = string.Join(",", res.GetProperty("targets").EnumerateArray().Select(t => t.GetInt32()));
                if (targets != wantTargets)
                    fails.Add($"{what}: targets {targets} vs {wantTargets}");
            }
            var g = r.Memory.SpellGlobals.Ds6DB5;
            if ((g is null ? -1 : r.All.IndexOf(g)) != res.GetProperty("remembered").GetInt32())
                fails.Add($"{what}: remembered");
            if (r.Rng.Seed != res.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{what}: seed");
            n++;
        }
        Assert.True(modelled.Count >= 10, $"{modelled.Count} spells cast ({skipped} cases not modelled)");
        Done(fails, n, 100);
    }

    /// <summary>The SotSB spells Core casts (<see cref="FightSpells.SotsbModelled"/>) on the program's table: outside a
    /// fight (target mode ≠ 0) and all of them; the cast cases above prove the camp ones under the oracle.</summary>
    [OracleFact]
    public void The_modelled_spells_are_pinned()
    {
        var fx = new EffectHandlers(_ => 0) { Cotab = true, Sotsb = true };
        var s = new FightSpells(Kit.Value.Spells, fx, _ => 0) { Cotab = true };
        var all = Enumerable.Range(1, 117).Where(s.SotsbModelled).ToList();
        // every modelled routine is one the routine cases run clean (none modelled without oracle cases)
        var (_, clean, _) = RoutineRuns();
        var (_, inFight, _) = RoutineRuns("fight");
        clean.UnionWith(inFight);
        Assert.Equal(string.Join(",", all), string.Join(",", clean));
        Assert.True(PinnedModelled == string.Join(",", all), "modelled " + string.Join(",", all));
    }

    /// <summary>The modelled ids (s156, lanes V2, V3).</summary>
    private const string PinnedModelled =
        "1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77,78,79,80,81,82,83,84,85,86,87,88,89,90,91,92,93,94,95,96,97,98,99,100,101,102,103,104,105,106,107,108,109,110,111,112,113,114,115,116,117";

    /// <summary>The per-id differences of the routine cases (each routine called alone, outside a fight, on the
    /// oracle's target list), for the ids Core models; and the ids whose every case matches.</summary>
    private static (List<string> Fails, SortedSet<int> Clean, int Cases) RoutineRuns(string kind = "routine")
    {
        var fails = new List<string>();
        var bad = new HashSet<int>();
        var seen = new SortedSet<int>();
        var compared = new Dictionary<int, int>();
        int n = 0;
        foreach (var k in Of(kind))
        {
            int sp = k.GetProperty("spell").GetInt32();
            var r = Build(k);
            if (!r.Spells.SotsbModelled(sp))
                continue;
            // Strength (35) on a first target with no class: the program adds an unset byte (original bug, fixed)
            if (sp == 35 && NoStrengthClass(r.All[k.GetProperty("targets")[0].GetInt32()]))
                continue;
            // 56 on a target with magic resistance +0x1A5: the damage's class 6 runs the resistance test tpov_0145:01e1
            // (a 1d100 Core does not draw, not ported [?]): its generator is not compared
            bool resistRoll = sp == 56 && r.All[k.GetProperty("targets")[0].GetInt32()][0x1A5] != 0;
            // 68 outside a fight: the program runs class 9 through the nil creature of a zeroed combat record (a machine
            // artifact); its fight cases give the record a creature
            if (sp == 68 && kind == "routine")
                continue;
            int cur = k.GetProperty("current").GetInt32();
            r.Memory.Party.CurrentIndex = cur;
            r.Effects.InCombat = false;
            r.Spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
            // 79 / 81: the hold loop's last target counts as saved whatever the pick did (Curse's lost-last-target bug,
            // fixed only for a pick over its budget): replay the program's way
            r.Spells.CotabAsProgram = sp is 79 or 81 or 84 or 92; // 84 / 92: the cone's listing as the program's
            r.Spells.Targets.Clear();
            foreach (var t in k.GetProperty("targets").EnumerateArray())
                r.Spells.Targets.Add(r.All[t.GetInt32()]);
            r.Effects.Cells.Spell = (byte)sp;
            // Fire Shield's letter menu tpov_016b:03c9 for a player-run caster (s157): the case's letters, each question
            // logged as the program's ["menu", question, letter]
            var menus = new List<string>();
            if (k.TryGetProperty("letters", out var ls))
            {
                var letters = new Queue<int>(ls.EnumerateArray().Select(a => a.GetInt32()));
                r.Spells.CotabMenu = (_, q) =>
                {
                    char a = (char)(letters.Count > 0 ? letters.Dequeue() : 'Y');
                    menus.Add($"{q}:{(int)a}");
                    return a;
                };
            }
            var map = kind == "fight" ? FightOn(k, r) : null;
            var arenaBefore = map is null ? null : (byte[])map.Arena.Bytes.Clone();
            var before = r.All.Select(c => (byte[])c.Record.Clone()).ToList();
            var evs = new List<string>();
            r.Effects.Event += (c, e) => evs.Add($"{r.All.IndexOf(c)}:{e}");
            r.Rng.Drawn = (n2, v2) => evs.Add($"R{n2}={v2}");
            r.Spells.Routine(sp, r.All[cur]);
            // a cone (84, 92) with no creature on its main line: the program's sides go by a direction byte it never
            // set (Curse's original bug, fixed in CotabCone): not compared
            if (r.Spells.Diagnostics.Any(d => d.Contains("no creature on its main line", StringComparison.Ordinal)))
                continue;
            seen.Add(sp);
            compared[sp] = compared.GetValueOrDefault(sp) + 1;
            var res = k.GetProperty("result");
            string what = $"case {n} spell {sp}";
            var cs = res.GetProperty("creatures");
            for (int i = 0; i < r.All.Count; i++)
            {
                var want = (byte[])before[i].Clone();
                foreach (var ch in cs[i].GetProperty("changed").EnumerateArray())
                    want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
                var have = r.All[i].Record;
                var diff = Enumerable.Range(0, Rec).Where(j => !Pointer(j) && have[j] != want[j]).ToList();
                if (diff.Count > 0)
                {
                    fails.Add($"{what}: creature {i} bytes " + string.Join(" ", diff.Take(6).Select(j => $"{j:X}:{have[j]:X2}/{want[j]:X2}")));
                    bad.Add(sp);
                }
                string effects = string.Join(" ", r.All[i].Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
                string wantEffects = string.Join(" ", cs[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
                if (effects != wantEffects)
                {
                    fails.Add($"{what}: creature {i} effects {effects} vs {wantEffects}");
                    bad.Add(sp);
                }
                if (cs[i].TryGetProperty("items", out var wantItems))
                {
                    string Strip(string h)
                    {
                        var b = Convert.FromHexString(h);
                        Array.Clear(b, 0x2A, 4);
                        Array.Clear(b, 0x3F, 4);
                        return Convert.ToHexString(b);
                    }
                    string items = string.Join(" ", r.All[i].Items.Select(b => Strip(Convert.ToHexString(b))));
                    string want2 = string.Join(" ", wantItems.EnumerateArray().Select(e => Strip(e.GetString()!)));
                    if (items != want2)
                    {
                        fails.Add($"{what}: creature {i} items");
                        bad.Add(sp);
                    }
                }
            }
            if (k.TryGetProperty("letters", out _))
            {
                string wantMenus = string.Join(" ", res.GetProperty("log").EnumerateArray()
                    .Where(e => e[0].GetString() == "menu").Select(e => $"{e[1].GetInt32()}:{e[2].GetInt32()}"));
                if (string.Join(" ", menus) != wantMenus)
                {
                    fails.Add($"{what}: menus {string.Join(" ", menus)} vs {wantMenus}");
                    bad.Add(sp);
                }
            }
            if (map is not null)
            {
                foreach (var f in FightDifferences(res, r, map, arenaBefore!))
                {
                    fails.Add($"{what}: {f}");
                    bad.Add(sp);
                }
            }
            if (r.Rng.Seed != res.GetProperty("seedAfter").GetUInt32() && !resistRoll)
            {
                fails.Add($"{what}: seed "+ string.Join(" | ", r.Effects.Diagnostics.Concat(r.Spells.Diagnostics)) + $" t={r.Spells.Targets.Count} modelled={r.Spells.SotsbModelled(sp)} pend={r.Effects.Cells.PendingEffect} spell={r.Effects.Cells.Spell} seeds={k.GetProperty("seed").GetUInt32():X8}/{r.Rng.Seed:X8}/{res.GetProperty("seedAfter").GetUInt32():X8} ev={string.Join(",", evs)}");
                bad.Add(sp);
            }
            n++;
        }
        seen.ExceptWith(bad);
        // every modelled id compared on at least 2 cases (some ids' cases do not finish under the oracle; the cones skip
        // their stale-direction cases)
        foreach (var (id, c) in compared)
            if (c < 2)
                fails.Add($"case - spell {id}: only {c} cases compared");
        return (fails, seen, n);
    }

    /// <summary>
    /// The fight kind's setup (sotsb_cast_oracle.py <c>fight</c>): creature k in slot k + 1 at the case's square (size
    /// 1), the arena the case's terrain, no bodies or clouds, the aim the case's square; a SotSB fight bound to the
    /// spells (DS:67E7 = 5).
    /// </summary>
    private static CombatMap FightOn(JsonElement k, Run r)
    {
        var map = new CombatMap(Kit.Value.Tables) { Sotsb = true };
        Array.Fill(map.Arena.Bytes, (byte)k.GetProperty("base").GetInt32(), CombatArena.HeaderSize,
            CombatArena.Size - CombatArena.HeaderSize);
        foreach (var c in k.GetProperty("cells").EnumerateArray())
            map.Arena[c[0].GetInt32(), c[1].GetInt32()] = (byte)c[2].GetInt32();
        var sq = k.GetProperty("squares").EnumerateArray().ToList();
        for (int i = 0; i < r.All.Count; i++)
        {
            map.SetSlotCreature(i + 1, r.All[i]);
            map.SetSlotPosition(i + 1, sq[i][0].GetInt32(), sq[i][1].GetInt32());
            map.SetSlotSize(i + 1, 1);
        }
        map.SlotCount = r.All.Count;
        map.Rebuild();
        var fight = new Fight(r.Memory, new EncounterState(), Kit.Value.Items, r.Rng.Next, new EndActionsController(), map,
            r.Effects) { Program = FightProgram.Cotab, Sotsb = true };
        fight.Spells = r.Spells;
        map.State = fight.State; // as FightPlacement
        r.Effects.LeaveMap = c => map.Remove(c, shown: true); // as FightKit wires it
        var cur = r.All[k.GetProperty("current").GetInt32()];
        r.Spells.Range(fight, cur, k.GetProperty("spell").GetInt32());
        fight.State.Current = cur;
        r.Effects.InCombat = true;
        // $4BE6 ([DS:67C6] + 0x1CC): Fireball's case value, else what the oracle reads through a nil DS:67C6 (0000:01CC)
        r.Memory.Write(FightSpells.CotabFireballRangeCell,
            k.TryGetProperty("area1CC", out var a1) ? (ushort)a1.GetInt32() : (ushort)0xC70B);
        var aim = k.GetProperty("aim");
        r.Spells.Aim = (aim[0].GetInt32(), aim[1].GetInt32());
        if (k.GetProperty("spell").GetInt32() == 68)
            fight.State.Record(cur).Other = r.All[k.GetProperty("targets")[0].GetInt32()]; // as the oracle's +0x0A
        if (k.GetProperty("spell").GetInt32() == 113)
            foreach (var (c, i) in r.All.Select((c, i) => (c, i)).Where(t => t.c[0x1A6] == 7))
            {
                int x = sq[i][0].GetInt32(), y = sq[i][1].GetInt32();
                map.Bodies.Add(new CombatMap.Body(c, x, y, map.Arena[x, y]));
                map.Arena[x, y] = 0x1C;
            }
        if (k.TryGetProperty("numbers", out var nums))
            r.Spells.SotsbNumbers = new Queue<int>(nums.EnumerateArray().Select(x => x.GetInt32()));
        return map;
    }

    /// <summary>The fight kind's map, cloud lists and bodies against the program's.</summary>
    private static IEnumerable<string> FightDifferences(JsonElement res, Run r, CombatMap map, byte[] before)
    {
        var arena = map.Arena.Bytes;
        var changed = new List<string>();
        for (int i = CombatArena.HeaderSize; i < CombatArena.Size; i++)
            if (arena[i] != before[i])
                changed.Add($"{(i - CombatArena.HeaderSize) % CombatArena.Width},{(i - CombatArena.HeaderSize) / CombatArena.Width},{arena[i]}");
        var want = res.GetProperty("arena").EnumerateArray().Select(c => $"{c[0]},{c[1]},{c[2]}").ToList();
        if (!want.SequenceEqual(changed))
            yield return $"arena {string.Join(" ", changed)} vs {string.Join(" ", want)}";
        var lists = new[] { r.Effects.CotabClouds, r.Effects.CotabClouds2, r.Effects.SotsbClouds3 };
        var cl = res.GetProperty("clouds").EnumerateArray().ToList();
        for (int l = 0; l < 3; l++)
        {
            string have = string.Join(" ", lists[l].Select(c =>
                $"{r.All.IndexOf(c.Caster)}:{string.Join(".", Enumerable.Range(1, 9).Select(i => c.Under[i]))}:" +
                $"{string.Join(".", Enumerable.Range(1, 9).Select(i => c.Used[i] ? 1 : 0))}:{(byte)c.X},{(byte)c.Y}:{c.Index}"));
            string wantL = string.Join(" ", cl[l].EnumerateArray().Select(n =>
            {
                var b = n.EnumerateArray().Select(x => x.GetInt32()).ToList(); // caster, then node +7 .. +0x1C
                return $"{b[0]}:{string.Join(".", b.Skip(2).Take(9))}:{string.Join(".", b.Skip(11).Take(9).Select(v => v != 0 ? 1 : 0))}:" +
                       $"{b[20]},{b[21]}:{b[22]}";
            }));
            if (have != wantL)
                yield return $"clouds {l + 1} {have} vs {wantL}";
        }
        string bodies = string.Join(" ", map.Bodies.Where(b => b is not null).Select(b => $"{r.All.IndexOf(b!.Creature)},{b.X},{b.Y},{b.Terrain}"));
        string wantB = string.Join(" ", res.GetProperty("bodies").EnumerateArray().Select(b => $"{b[0]},{b[1]},{b[2]},{b[3]}"));
        if (bodies != wantB)
            yield return $"bodies {bodies} vs {wantB}";
    }

    /// <summary>The routines run in a fight on a made-up combat map (the fight kind) match the program's: records,
    /// effects, RandSeed, arena, the three cloud lists and the bodies (ids Core models).</summary>
    [OracleFact]
    public void Routines_in_a_fight_match_the_programs()
    {
        var (fails, clean, n) = RoutineRuns("fight");
        Assert.True(fails.Count == 0, $"{fails.Count} differ; clean {string.Join(",", clean)}; bad ids " +
            string.Join(",", fails.Select(f => f.Split(' ')[3].TrimEnd(':')).Distinct()) + "\n" + string.Join("\n", fails.Take(40)));
        Assert.True(n >= 50, $"only {n} cases");
    }

    /// <summary>tpov_0113:2e2c's class tests all fail: no magic-user, cleric, thief or fighter level (or old one above
    /// the level at the change +0xEF).</summary>
    private static bool NoStrengthClass(EclCharacter t)
    {
        sbyte at = (sbyte)t[0xEF];
        bool Has(int k) => (sbyte)t[0x111 + k] > 0 || at < (sbyte)t[0x118 + k];
        return !(Has(5) || Has(0) || Has(6) || Has(2));
    }

    /// <summary>Every routine Core models (<see cref="FightSpells.SotsbModelled"/>) called alone outside a fight
    /// matches the program's on the oracle's records, effects and RandSeed.</summary>
    [OracleFact]
    public void Routines_match_the_programs_DS_8A8E()
    {
        var (fails, clean, n) = RoutineRuns();
        Assert.True(fails.Count == 0, $"{fails.Count} differ; clean {string.Join(",", clean)}; bad ids " +
            string.Join(",", fails.Select(f => f.Split(' ')[3].TrimEnd(':')).Distinct()) + "\n" + string.Join("\n", fails.Take(40)));
        Assert.True(n >= 400, $"only {n} cases");
    }
}
