using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's spells (unit <c>tpov_00c2</c>, docs/re/cotab-spells.md) against the program itself: the private fixture
/// <c>cotab/spells-oracle.json</c> (<c>tools/scripts/cotab_spell_oracle.py</c>) holds made-up creatures run under
/// emulation through the casting level <c>tpov_00ed:286f</c> with range <c>:0de5</c> and duration <c>:0e92</c>, the
/// castable test <c>:001e</c>, the Cast list <c>:0a74</c>, the memorised-spell removal <c>tpov_00ed:1520</c>, the
/// ability recalculation <c>tpov_00e3:18d9</c>, the spell routines (DS:72BA), the cast <c>:12e1</c> and the fight's
/// Cast <c>tpov_008d:276d</c>. Core must give the same records, effects, items, cells and RandSeed.
/// </summary>
public partial class CotabSpellProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "spells-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/spells-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private static readonly Lazy<FightKit> Kit = new(() => PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!);
    private static readonly Lazy<List<JsonElement>> Cases = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        return doc.RootElement.GetProperty("cases").EnumerateArray().Select(e => e.Clone()).ToList();
    });

    private static IEnumerable<JsonElement> Of(string kind) => Cases.Value.Where(c => c.GetProperty("kind").GetString() == kind);

    private static bool PointerByte(int i) => i is >= 0xF2 and < 0xF6 or >= 0x14D and < 0x151 or >= 0x189 and < 0x191;

    private static EclCharacter Load(JsonElement c)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), 0x1A6, CreatureLayout.Cotab);
        foreach (var e in c.GetProperty("effects").EnumerateArray())
        {
            var r = new byte[EclCharacter.EffectRecordSize];
            Convert.FromHexString(e.GetString()!).CopyTo(r, 0);
            x.Effects.Add(r);
        }
        foreach (var it in c.GetProperty("items").EnumerateArray())
            x.Items.Add(Convert.FromHexString(it.GetString()!));
        return x;
    }

    private sealed class Run
    {
        public required JsonElement Case;
        public required List<EclCharacter> All;
        public required List<byte[]> Before;
        public required TurboPascalRandom Rng;
        public required Fight Fight;
        public required EffectHandlers Effects;
        public required FightSpells Spells;
        public required EclMemory Memory;
        /// <summary>The stat recalculations (<c>tpov_00ed:0c20</c>, trapped by the oracle) by creature index.</summary>
        public required List<string> Recalcs;
        public EclCharacter Current => All[Case.GetProperty("current").GetInt32()];
        public JsonElement Result => Case.GetProperty("result");
        public int Spell => Case.GetProperty("spell").GetInt32();
        public bool InFight => Case.TryGetProperty("fight", out var f) && f.GetInt32() != 0;
    }

    private static Run Build(JsonElement k, Func<List<EclCharacter>, IFightGeometry>? geometry = null, bool cok = false)
    {
        var kit = Kit.Value;
        var all = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var memory = new EclMemory(profile: EclProfiles.Cotab13) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange(all);
        if (k.TryGetProperty("mods", out var mods))
        {
            memory.StoreRaw(Fight.CotabPartyThac0Cell, (ushort)mods[0].GetInt32());
            memory.StoreRaw(Fight.CotabMonsterThac0Cell, (ushort)mods[1].GetInt32());
        }
        var fx = new EffectHandlers(rng.Next, kit.Names)
        {
            Cotab = true, CotabClassLevels = kit.CotabClassLevels, CotabHammerAsProgram = true, Cok = cok,
            HealWrapsAsProgram = true, // the maximum HP rebuilt from the rolled ones, as the program
        };
        var fight = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(),
            geometry?.Invoke(all) ?? new GridGeometry(), fx)
        {
            Program = FightProgram.Cotab,
        };
        var spells = new FightSpells(kit.Spells, fx, rng.Next)
        {
            Cotab = true, Globals = memory.SpellGlobals, CotabExperienceRows = kit.CotabExperienceRows, Cok = cok,
        };
        fight.Spells = spells;
        int current = k.GetProperty("current").GetInt32();
        spells.Range(fight, all[current], 1); // binds the engine to the fight (draws nothing)
        fight.State.Current = all[current];
        memory.Party.CurrentIndex = current;
        fx.InCombat = k.TryGetProperty("fight", out var f) && f.GetInt32() != 0;
        fx.List = () => all;
        var recalcs = new List<string>();
        fight.Recalculate = c => recalcs.Add($"recalc {all.IndexOf(c)}");
        fx.Recalculate = fight.Recalculate;
        spells.UsingItem = k.TryGetProperty("item", out var it) && it.GetInt32() != 0;
        // DS:4CCD / 4CCE (Curse's Strength globals, PoR's DS:4844 / 4845): the case's, else the oracle's 18 / 100
        (spells.Globals.Ds4844, spells.Globals.Ds4845) = k.TryGetProperty("g", out var g)
            ? ((byte)g[0].GetInt32(), (byte)g[1].GetInt32())
            : ((byte)18, (byte)100);
        return new Run
        {
            Case = k, All = all, Before = all.Select(c => (byte[])c.Record.Clone()).ToList(), Rng = rng, Fight = fight,
            Effects = fx, Spells = spells, Memory = memory, Recalcs = recalcs,
        };
    }

    /// <summary>The records' changed bytes, effects, items and RandSeed after, as the program left them.</summary>
    private static void Compare(List<string> fails, string what, Run r)
    {
        var res = r.Result;
        string recalcs = string.Join(" | ", res.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() == "recalc")
            .Select(e => $"recalc {e[1].GetInt32()}"));
        if (string.Join(" | ", r.Recalcs) != recalcs)
            fails.Add($"{what}: {string.Join(" | ", r.Recalcs)} vs {recalcs}");
        if (r.Rng.Seed != res.GetProperty("seedAfter").GetUInt32())
            fails.Add($"{what}: RandSeed {TurboPascalRandom.StepsBetween(r.Case.GetProperty("seed").GetUInt32(), res.GetProperty("seedAfter").GetUInt32())} draws in the program, {r.Rng.Draws} here");
        int i = 0;
        foreach (var a in res.GetProperty("after").EnumerateArray())
        {
            var c = r.All[i];
            var want = (byte[])r.Before[i].Clone();
            foreach (var p in a.GetProperty("record").EnumerateArray())
                want[p[0].GetInt32()] = (byte)p[1].GetInt32();
            var diffs = Enumerable.Range(0, want.Length).Where(b => !PointerByte(b) && want[b] != c[b])
                .Select(b => $"+{b:X2} {c[b]} vs {want[b]}").ToList();
            if (diffs.Count > 0)
                fails.Add($"{what} creature {i}: {string.Join(", ", diffs.Take(6))}");
            string got = string.Join(" ", c.Effects.Select(e => Convert.ToHexString(e, 0, 5))),
                wantE = string.Join(" ", a.GetProperty("effects").EnumerateArray().Select(e => e.GetString()!.ToUpperInvariant()));
            if (got != wantE)
                fails.Add($"{what} creature {i} effects: {got} vs {wantE}");
            static string Item(byte[] b) => Convert.ToHexString(b, 0, 0x2A) + Convert.ToHexString(b, 0x2E, b.Length - 0x2E);
            string gotI = string.Join(" ", c.Items.Select(Item)),
                wantI = string.Join(" ", a.GetProperty("items").EnumerateArray().Select(e => Item(Convert.FromHexString(e.GetString()!))));
            if (gotI != wantI)
                fails.Add($"{what} creature {i} items: {gotI} vs {wantI}");
            i++;
        }
    }

    private static void Done(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(30)));
    }

    [OracleFact]
    public void Casting_level_range_and_duration_match_tpov_00ed_286f()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("level"))
        {
            var r = Build(k);
            string what = $"case {n} spell {r.Spell}";
            int level = r.Spells.CasterLevel(r.Spell), range = r.Spells.Range(r.Spell), duration = r.Spells.Duration(r.Spell);
            var res = r.Result;
            if (level != res.GetProperty("level").GetInt32())
                fails.Add($"{what}: level {level} vs {res.GetProperty("level").GetInt32()}");
            if (range != res.GetProperty("range").GetInt32())
                fails.Add($"{what}: range {range} vs {res.GetProperty("range").GetInt32()}");
            if (duration != res.GetProperty("duration").GetInt32())
                fails.Add($"{what}: duration {duration} vs {res.GetProperty("duration").GetInt32()}");
            Compare(fails, what, r);
            n++;
        }
        Done(fails, n, 300);
    }

    [OracleFact]
    public void Castable_test_matches_tpov_00c2_001e()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("cancast"))
        {
            var r = Build(k);
            bool can = r.Spells.CotabCanCast(r.Spell, r.Current, r.InFight);
            if ((can ? 1 : 0) != r.Result.GetProperty("can").GetInt32())
                fails.Add($"case {n} spell {r.Spell}: {can}");
            Compare(fails, $"case {n}", r);
            n++;
        }
        Done(fails, n, 300);
    }

    [OracleFact]
    public void Cast_list_matches_tpov_00c2_0a74()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("list"))
        {
            var r = Build(k);
            var rows = r.Spells.CotabCastList(r.Current, r.InFight);
            var res = r.Result;
            var ids = res.GetProperty("ids").EnumerateArray().Select(x => x.GetInt32()).TakeWhile(x => x != 0).ToList();
            var counts = res.GetProperty("counts").EnumerateArray().Select(x => x.GetInt32()).Take(ids.Count).ToList();
            string got = string.Join(" ", rows.Select(x => $"{x.Id}x{x.Count}")),
                want = string.Join(" ", ids.Zip(counts, (a, b) => $"{a}x{b}"));
            if (got != want)
                fails.Add($"case {n}: {got} vs {want}");
            if ((rows.Count > 0 ? 1 : 0) != res.GetProperty("ok").GetInt32())
                fails.Add($"case {n}: ok {rows.Count > 0}");
            Compare(fails, $"case {n}", r);
            n++;
        }
        Done(fails, n, 150);
    }

    [OracleFact]
    public void Memorised_spell_removal_matches_tpov_00ed_1520()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("remove"))
        {
            var r = Build(k);
            FightSpells.RemoveSpell(r.Current, r.Spell, keep: false);
            Compare(fails, $"case {n} spell {r.Spell}", r);
            n++;
        }
        Done(fails, n, 100);
    }

    [OracleFact]
    public void Ability_recalculation_matches_tpov_00e3_18d9()
    {
        var fails = new List<string>();
        int n = 0;
        var per = new int[6];
        foreach (var k in Of("abil"))
        {
            var r = Build(k);
            int ability = k.GetProperty("ability").GetInt32();
            r.Effects.HealWrapsAsProgram = true; // the program rebuilds the maximum HP from the rolled ones
            r.Effects.CotabRecalculate(ability, r.Current);
            Compare(fails, $"case {n} ability {ability}", r);
            per[ability]++;
            n++;
        }
        Assert.All(per, x => Assert.True(x >= 100));
        Done(fails, n, 600);
    }

    [OracleFact]
    public void Class_table_DS_3EBB_is_read_from_the_program()
    {
        Assert.Equal(new byte[] { 10, 15, 10, 10, 11, 12, 11, 19 }, Kit.Value.CotabClassLevels);
    }

    /// <summary>The routines Core runs (<see cref="FightSpells.CotabModelled"/>) on the targets DS:744F; the cells DS:4CCD /
    /// 4CCE (Curse's Strength globals) and the multi-target flag DS:6FB7 after.</summary>
    [OracleFact]
    public void Modelled_routines_match_DS_72BA()
    {
        var fails = new List<string>();
        int n = 0;
        var notModelled = new SortedSet<int>();
        var perId = new int[101];
        foreach (var k in Of("routine"))
        {
            var r = Build(k);
            int sp = r.Spell;
            perId[sp]++;
            if (!r.Spells.CotabModelled(sp))
            {
                notModelled.Add(sp);
                continue;
            }
            foreach (var t in k.GetProperty("targets").EnumerateArray())
                r.Spells.Targets.Add(r.All[t.GetInt32()]);
            if (k.TryGetProperty("aim", out var aim))
                r.Spells.Aim = (aim[0].GetInt32(), aim[1].GetInt32());
            r.Effects.Cells.Spell = (byte)sp;
            r.Spells.Routine(sp, r.Current);
            string what = $"case {n} spell {sp} (tpov_00c2:{FightSpells.CotabRoutines[sp]:x4})";
            var res = r.Result;
            var g = res.GetProperty("g");
            if (r.Spells.Globals.Ds4844 != g[0].GetInt32() || r.Spells.Globals.Ds4845 != g[1].GetInt32())
                fails.Add($"{what}: DS:4CCD/4CCE {r.Spells.Globals.Ds4844}/{r.Spells.Globals.Ds4845} vs {g[0]}/{g[1]}");
            if (r.Effects.Cells.MultiTarget != res.GetProperty("multi").GetInt32())
                fails.Add($"{what}: DS:6FB7 {r.Effects.Cells.MultiTarget}");
            Compare(fails, what, r);
            n++;
        }
        var bySpell = fails.Select(f => f.Split(' ')[3]).GroupBy(x => x).Select(g => $"{g.Key}:{g.Count()}");
        Assert.True(fails.Count == 0, $"spells (fails): {string.Join(" ", bySpell)}\n" + string.Join("\n", fails.Take(30)));
        Done(fails, n, 200);
        // the other routine kinds (highroutine: ids 65 and up, CotabHighSpellTests) count for their ids
        foreach (var k in Cases.Value.Where(c => c.GetProperty("kind").GetString() is { } s && s != "routine" && s.EndsWith("routine")))
            perId[k.GetProperty("spell").GetInt32()]++;
        // every id Core runs has at least 8 oracle cases, and the oracle runs only those (cotab-spells.md section 8): a routine
        // added to the modelled sets needs its cases first
        Assert.Empty(notModelled);
        // the routine kinds of the later lanes (lowroutine…) count too; their own tests replay them
        foreach (var k in Cases.Value.Where(c => c.GetProperty("kind").GetString() is { } kd && kd != "routine" && kd.Contains("routine")))
            perId[k.GetProperty("spell").GetInt32()]++;
        var spells = Build(Of("routine").First()).Spells;
        var uncovered = Enumerable.Range(1, 100).Where(id => spells.CotabModelled(id) != (perId[id] >= 8)).ToList();
        Assert.True(uncovered.Count == 0, "modelled without 8 cases, or the reverse: " + string.Join(" ", uncovered));
    }

    /// <summary>The Spiritual Hammer fix (docs/re/original-bugs.md): with the program's way the hammer in the list stays
    /// unreadied; fixed, the hammer the caster gave itself is readied when its hands, slot and class allow.</summary>
    [OracleFact]
    public void Spiritual_hammer_is_readied_with_the_fix()
    {
        foreach (bool asProgram in new[] { true, false })
        {
            var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
            c[CreatureField.ItemUsability] = 0xFF;
            c[CreatureField.Levels] = 5;
            var kit = Kit.Value;
            var rng = new TurboPascalRandom(1);
            var memory = new EclMemory(profile: EclProfiles.Cotab13) { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.Add(c);
            var fx = new EffectHandlers(rng.Next, kit.Names) { Cotab = true, CotabHammerAsProgram = asProgram };
            var fight = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(), new GridGeometry(), fx)
            {
                Program = FightProgram.Cotab,
            };
            var spells = new FightSpells(kit.Spells, fx, rng.Next) { Cotab = true, Globals = memory.SpellGlobals };
            fight.Spells = spells;
            spells.Range(fight, c, 1);
            fight.State.Current = c;
            fx.CallHandler(0x17, c, null, false);
            var hammer = Assert.Single(c.Items);
            Assert.Equal(0xA0, hammer[0x3E]);
            Assert.Equal(asProgram ? 0 : 1, hammer[ItemCommands.Readied]);
        }
    }

    /// <summary>
    /// <c>tpov_00c2:12e1</c>(spell, ai, announce, var done) with the target pick and the routine scripted, as the oracle
    /// traps them: outside a fight <see cref="CampCast.Run"/>, in a fight <see cref="FightSpells.CastNow"/> with the
    /// menu's pick loop (a failed pick asks to lose the spell with ai = 0; N picks again). The miscast (effect 0x4A),
    /// the Invisibility removal (every 0x19, <c>tpov_00e3:1573</c>), the memorised-spell removal and done.
    /// </summary>
    [OracleFact]
    public void Cast_matches_tpov_00c2_12e1()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("cast"))
        {
            var r = Build(k);
            int sp = r.Spell;
            var picks = new Queue<int>(k.GetProperty("picked").EnumerateArray().Select(x => x.GetInt32()));
            var answers = new Queue<char>(k.GetProperty("answers").GetString()!);
            bool ai = k.GetProperty("ai").GetInt32() != 0, announce = k.GetProperty("announce").GetInt32() != 0;
            var log = new List<string>();
            bool Answer() => (answers.Count > 0 ? answers.Dequeue() : 'Y') == 'Y';
            bool PickOnce()
            {
                log.Add("pick");
                return (picks.Count > 0 ? picks.Dequeue() : 0) != 0;
            }
            r.Spells.RoutineHook = s => log.Add($"routine {s}");
            bool done = false;
            if (!r.InFight)
            {
                var cc = new CampCast(r.Spells, r.Memory.Party);
                r.Spells.UsingItem = k.GetProperty("item").GetInt32() != 0; // the constructor clears DS:757D
                cc.Run(sp, announce, new CampCast.Hooks
                {
                    CombatOnly = (_, _) => { log.Add("yesno"); return Answer(); },
                    Pick = _ => PickOnce(),
                    Routine = s => log.Add($"routine {s}"),
                }, ref done);
            }
            else
            {
                done = r.Spells.CastNow(r.Fight, r.Current, sp, () =>
                {
                    while (true)
                    {
                        if (PickOnce())
                            return true;
                        if (ai)
                            return false;
                        log.Add("yesno");
                        if (Answer())
                            return false;
                    }
                });
            }
            string what = $"case {n} spell {sp}";
            var res = r.Result;
            if ((done ? 1 : 0) != res.GetProperty("done").GetInt32())
                fails.Add($"{what}: done {done}");
            string want = string.Join(" ", res.GetProperty("log").EnumerateArray()
                .Where(e => e[0].GetString() is "pick" or "yesno" or "routine")
                .Select(e => e[0].GetString() == "routine" ? $"routine {e[1].GetInt32()}" : e[0].GetString()));
            if (string.Join(" ", log) != want)
                fails.Add($"{what}: {string.Join(" ", log)} vs {want}");
            Compare(fails, what, r);
            n++;
        }
        Done(fails, n, 200);
    }

    /// <summary><c>tpov_008d:276d</c>(spell, ai, var done) with the spell known (PoR's 0x14C0F,
    /// <see cref="FightSpells.CombatCastStep"/>): table byte 11 = 0 refuses (done 0); byte 12 div 3 = 0 casts at once
    /// (<c>:12e1</c> with announce 1, then the actions end gives done); else done 1, combat +0 = spell, +3 − delay.</summary>
    [OracleFact]
    public void Fight_cast_matches_tpov_008d_276d()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("fight"))
        {
            var r = Build(k);
            int sp = r.Spell;
            var combatBefore = Convert.FromHexString(k.GetProperty("combat").GetString()!);
            var rec = new CombatRecord();
            combatBefore.AsSpan(0, CombatRecord.Size).CopyTo(rec.Bytes);
            var outcome = FightSpells.CombatCastStep(r.Spells, rec, sp, out sbyte init);
            if (outcome == CombatCastOutcome.Begun)
                rec.InitiativeValue = init;
            var res = r.Result;
            var logKinds = res.GetProperty("log").EnumerateArray().Select(e => e[0].GetString()).Where(e => e != "call").ToList();
            var cast = res.GetProperty("log").EnumerateArray().FirstOrDefault(e => e[0].GetString() == "cast");
            string what = $"case {n} spell {sp}";
            int done = outcome switch { CombatCastOutcome.Begun or CombatCastOutcome.CastNow => 1, _ => 0 };
            if (done != res.GetProperty("done").GetInt32())
                fails.Add($"{what}: {outcome}");
            if ((outcome == CombatCastOutcome.CastNow) != logKinds.SequenceEqual(["cast", "actionsEnd"]))
                fails.Add($"{what}: {outcome} vs {string.Join(" ", logKinds)}");
            if (outcome == CombatCastOutcome.CastNow &&
                (cast[1].GetInt32() != sp || cast[2].GetInt32() != k.GetProperty("ai").GetInt32() || cast[3].GetInt32() != 1))
                fails.Add($"{what}: the cast's arguments {cast}");
            // the program's combat record is 0x40 bytes here; Core's holds the first 22, the rest must stay
            var wantC = Convert.FromHexString(res.GetProperty("combat").GetString()!);
            if (Convert.ToHexString(rec.Bytes) != Convert.ToHexString(wantC, 0, CombatRecord.Size) ||
                !wantC.AsSpan(CombatRecord.Size).SequenceEqual(combatBefore.AsSpan(CombatRecord.Size)))
                fails.Add($"{what}: combat {Convert.ToHexString(rec.Bytes)} vs {Convert.ToHexString(wantC)}");
            Compare(fails, what, r);
            n++;
        }
        Done(fails, n, 200);
    }
}
