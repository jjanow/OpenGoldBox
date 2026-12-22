using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's spell routines of ids 65 and up (docs/re/cotab-spells.md section 8, section 14) against the program: the oracle kind
/// "highroutine" of <c>cotab/spells-oracle.json</c> (<c>tools/scripts/cotab_spell_oracle.py</c>), run the program's way
/// (<see cref="FightSpells.CotabAsProgram"/>); then the fixes of original bugs, each both ways.
/// </summary>
public partial class CotabSpellProgramTests
{
    /// <summary>The ids whose effect minutes depend on the casting-level routine's unset local (Entangle with a caster
    /// that has a casting class: cotab-spells.md section 14) and are not compared.</summary>
    private static bool ResidueMinutes(Run r) =>
        r.Spell == 78 && !(r.Current[CreatureField.Levels] == 0 && r.Current[CreatureField.Levels + 5] == 0 &&
                          (sbyte)r.Current[CreatureField.Levels + 3] < 9 && (sbyte)r.Current[CreatureField.Levels + 4] < 8);

    [OracleFact]
    public void High_routines_match_DS_72BA()
    {
        var fails = new List<string>();
        int n = 0;
        var perId = new SortedDictionary<int, int>();
        int unsetDir = 0;
        foreach (var k in Of("highroutine"))
        {
            var r = Build(k, k.TryGetProperty("places", out var places) ? all => ConeMap(k, places, all) : null);
            int sp = r.Spell;
            perId[sp] = perId.GetValueOrDefault(sp) + 1;
            Assert.True(r.Spells.CotabModelled(sp), $"spell {sp} not modelled");
            r.Spells.CotabAsProgram = true;
            foreach (var t in k.GetProperty("targets").EnumerateArray())
                r.Spells.Targets.Add(r.All[t.GetInt32()]);
            r.Memory.StoreRaw(FightSpells.CotabOutdoorCell, (ushort)(k.TryGetProperty("area", out var area) ? area.GetInt32() : 1));
            if (k.TryGetProperty("aim", out var aim))
                r.Spells.Aim = (aim[0].GetInt32(), aim[1].GetInt32());
            if (k.TryGetProperty("other", out var other))
                r.Fight.Record(r.Current).Other = r.All[other.GetInt32()];
            var menu = new Queue<char>(k.TryGetProperty("menu", out var m) ? m.GetString()! : "");
            var menuLog = new List<string>();
            r.Spells.CotabMenu = (_, _) =>
            {
                char a = menu.Count > 0 ? menu.Dequeue() : 'Y';
                menuLog.Add($"menu {(int)a}");
                return a;
            };
            r.Effects.Cells.PendingEffect = (byte)(k.TryGetProperty("pend", out var pend) ? pend.GetInt32() : 0);
            r.Effects.Cells.Spell = (byte)sp;
            r.Spells.Routine(sp, r.Current);
            string what = $"case {n} spell {sp} (tpov_00c2:{FightSpells.CotabRoutines[sp]:x4})";
            if (r.Spells.Diagnostics.Count > 0)
                what += " [" + string.Join("; ", r.Spells.Diagnostics) + "]";
            if (r.Spells.Diagnostics.Any(d => d.Contains("direction is a stack byte")))
            {
                unsetDir++; // the program's side direction is stack residue there (cotab-spells.md section 14): not compared
                n++;
                continue;
            }
            var res = r.Result;
            var g = res.GetProperty("g");
            if (r.Spells.Globals.Ds4844 != g[0].GetInt32() || r.Spells.Globals.Ds4845 != g[1].GetInt32())
                fails.Add($"{what}: DS:4CCD/4CCE {r.Spells.Globals.Ds4844}/{r.Spells.Globals.Ds4845} vs {g[0]}/{g[1]}");
            if (r.Effects.Cells.MultiTarget != res.GetProperty("multi").GetInt32())
                fails.Add($"{what}: DS:6FB7 {r.Effects.Cells.MultiTarget}");
            string wantMenu = string.Join(" ", res.GetProperty("log").EnumerateArray().Where(e => e[0].GetString() == "menu")
                .Select(e => $"menu {e[1].GetInt32()}"));
            if (string.Join(" ", menuLog) != wantMenu)
                fails.Add($"{what}: {string.Join(" ", menuLog)} vs {wantMenu}");
            if (res.TryGetProperty("tlist", out var tl))
            {
                string gotT = string.Join(" ", r.Spells.Targets.Select(t => t is null ? -1 : r.All.IndexOf(t))),
                    wantT = string.Join(" ", tl.EnumerateArray().Select(x => x.GetInt32()));
                if (gotT != wantT)
                    fails.Add($"{what}: targets {gotT} vs {wantT}");
            }
            if (ResidueMinutes(r))
            {
                // the minutes are the oracle's stack residue (not modelled, and not the same for each target): taken
                // from the program's record of each creature
                var after = res.GetProperty("after");
                for (int i = 0; i < r.All.Count; i++)
                {
                    var want = after[i].GetProperty("effects").EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!))
                        .Where(x => x[0] == 0x88).ToList();
                    var got = r.All[i].Effects.Where(e => e[0] == 0x88).ToList();
                    for (int j = 0; j < Math.Min(want.Count, got.Count); j++)
                        (got[j][1], got[j][2]) = (want[j][1], want[j][2]);
                }
            }
            Compare(fails, what, r);
            n++;
        }
        var bySpell = fails.Select(f => f.Split(' ')[3]).GroupBy(x => x).Select(g => $"{g.Key}:{g.Count()}");
        Assert.True(fails.Count == 0, $"spells (fails): {string.Join(" ", bySpell)}\n" + string.Join("\n", fails.Take(40)));
        Assert.All(perId, p => Assert.True(p.Value >= 8, $"spell {p.Key}: {p.Value} cases"));
        Assert.True(unsetDir * 10 < n, $"{unsetDir} cone cases with the side direction unset");
        Done(fails, n, 300);
    }

    /// <summary>Curse's effect handlers ported for these spells (docs/re/cotab-spells.md section 10), each run through
    /// <c>tpov_00e3:00c7</c>(id, creature, record, removed): the creature, its effects, its combat record and the cells
    /// DS:6FB5 (no target), 6FB9 (attack roll), 6FAD / 6FAE (effect and damage pending), 6FAF (element mask) after.</summary>
    [OracleFact]
    public void High_effect_handlers_match_DS_6FC4()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Of("highhandler"))
        {
            var r = Build(k);
            byte id = (byte)k.GetProperty("id").GetInt32();
            var who = r.All[k.GetProperty("who").GetInt32()];
            var rec = r.Fight.Record(who);
            var combat = Convert.FromHexString(k.GetProperty("combat").GetString()!);
            combat.AsSpan(0, CombatRecord.Size).CopyTo(rec.Bytes);
            var cells = k.GetProperty("cells");
            byte Cell(int a) => (byte)cells.GetProperty(a.ToString()).GetInt32();
            r.Fight.State.TargetBlocked = Cell(0x6FB5);
            r.Fight.State.AttackRoll = (sbyte)Cell(0x6FB9);
            r.Effects.Cells.PendingEffect = Cell(0x6FAD);
            r.Fight.State.PendingDamage = Cell(0x6FAE);
            r.Fight.State.DamageFlags = Cell(0x6FAF);
            int node = k.GetProperty("node").GetInt32();
            if (id == 3 && node < 0)
            {
                n++; // handler 3 with a nil record reads the param at 0000:0003 (rule (b) degenerate); Sticks to Snakes passes the record
                continue;
            }
            r.Effects.CallHandler(id, who, node >= 0 ? who.Effects[node] : null, k.GetProperty("removed").GetInt32() != 0);
            string what = $"case {n} handler 0x{id:X2}";
            var want = r.Result.GetProperty("cells");
            var got = new Dictionary<int, byte>
            {
                [0x6FB5] = r.Fight.State.TargetBlocked, [0x6FB9] = (byte)r.Fight.State.AttackRoll,
                [0x6FAD] = r.Effects.Cells.PendingEffect, [0x6FAE] = checked((byte)r.Fight.State.PendingDamage),
                [0x6FAF] = r.Fight.State.DamageFlags,
            };
            foreach (var (a, v) in got)
                if (v != want.GetProperty(a.ToString()).GetInt32())
                    fails.Add($"{what}: DS:{a:X4} {v} vs {want.GetProperty(a.ToString()).GetInt32()}");
            var wantC = Convert.FromHexString(r.Result.GetProperty("combat").GetString()!);
            // the actions end tpov_00ed:27e4 (handlers 3 and 0x1B) is trapped by the oracle (logged, nothing changed):
            // its call is compared, Core's FightRules.EndActions changes to the combat record are not
            bool endsActions = id is 3 or 0x1B;
            if (endsActions != r.Result.GetProperty("log").EnumerateArray().Any(e => e[0].GetString() == "actionsEnd"))
                fails.Add($"{what}: the actions end");
            if (!endsActions && Convert.ToHexString(rec.Bytes) != Convert.ToHexString(wantC, 0, CombatRecord.Size))
                fails.Add($"{what}: combat {Convert.ToHexString(rec.Bytes)} vs {Convert.ToHexString(wantC, 0, CombatRecord.Size)}");
            Compare(fails, what, r);
            n++;
        }
        Done(fails, n, 96);
    }

    /// <summary>The highcone cases' combat map: the terrain cells, line mode, creature slots in list order (the caster
    /// slot 1), the grid rebuilt (as the oracle's tpov_0121:03e7).</summary>
    private static CombatMap ConeMap(JsonElement k, JsonElement places, List<EclCharacter> all)
    {
        var map = new CombatMap(Kit.Value.Tables);
        Convert.FromHexString(k.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        map.Arena.LineMode = (byte)k.GetProperty("linemode").GetInt32();
        var p = places.EnumerateArray().ToList();
        for (int i = 0; i < p.Count; i++)
        {
            map.SetSlotCreature(i + 1, all[i]);
            map.SetSlotPosition(i + 1, p[i][0].GetInt32(), p[i][1].GetInt32());
            map.SetSlotSize(i + 1, p[i][2].GetInt32());
        }
        map.SlotCount = p.Count + 1;
        map.Rebuild();
        return map;
    }

    /// <summary>A caster and one target on Curse's record layout, the spell routine run on them (the fixes below).</summary>
    private static (EclCharacter Caster, EclCharacter Target, FightSpells Spells) HighCast(int spell, bool asProgram,
        Action<EclCharacter, EclCharacter> setup)
    {
        var kit = Kit.Value;
        var caster = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
        var target = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
        foreach (var c in new[] { caster, target })
        {
            c[CreatureField.Levels + 2] = 5; // a fighter: no casting class
            c[CreatureField.HpMax] = 30;
            c[CreatureField.Hp] = 20;
            c[CreatureField.InPlay] = 1;
            for (int i = 0; i < 5; i++)
                c[CreatureField.Saves + i] = 20; // saves only on 20
        }
        setup(caster, target);
        var rng = new TurboPascalRandom(7);
        var memory = new EclMemory(profile: EclProfiles.Cotab13) { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange([caster, target]);
        memory.StoreRaw(FightSpells.CotabOutdoorCell, 0); // outdoors (Entangle takes only there)
        var fx = new EffectHandlers(rng.Next, kit.Names) { Cotab = true, CotabClassLevels = kit.CotabClassLevels };
        var fight = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(), new GridGeometry(), fx)
        {
            Program = FightProgram.Cotab,
        };
        var spells = new FightSpells(kit.Spells, fx, rng.Next) { Cotab = true, Globals = memory.SpellGlobals, CotabAsProgram = asProgram };
        fight.Spells = spells;
        spells.Range(fight, caster, 1);
        fight.State.Current = caster;
        fx.List = () => [caster, target];
        fx.Cells.Spell = (byte)spell;
        spells.Targets.Add(target);
        spells.Routine(spell, caster);
        return (caster, target, spells);
    }

    /// <summary>Neutralize Poison (tpov_00c2:41da, docs/re/original-bugs.md): the program removes one record of each
    /// poison effect under a lock handler 0x16 clears, so a second poison record stays; fixed, every record goes.</summary>
    [OracleFact]
    public void Neutralize_poison_removes_every_poison_record_with_the_fix()
    {
        foreach (bool asProgram in new[] { true, false })
        {
            var (_, t, _) = HighCast(67, asProgram, (_, t) =>
            {
                foreach (byte id in new byte[] { 0x37, 0x16, 0x37, 0x0F, 0x16 })
                    EffectHandlers.AddEffect(t, id, 10, 0xFF, true);
            });
            var left = t.Effects.Select(e => e[0]).Where(id => id is 0x37 or 0x16 or 0x0F).ToList();
            if (asProgram)
                Assert.NotEmpty(left);
            else
            {
                Assert.Empty(left);
                Assert.Equal(0, t[CreatureField.Status]);
                Assert.Equal(1, t[CreatureField.InPlay]);
            }
        }
    }

    /// <summary>Entangle (tpov_00c2:46bb, docs/re/original-bugs.md): the program takes the duration of "spell" 0x88 past
    /// the table's end (24 minutes for a caster without a casting class); fixed, Entangle's own (10 minutes).</summary>
    [OracleFact]
    public void Entangle_lasts_its_own_duration_with_the_fix()
    {
        foreach (bool asProgram in new[] { true, false })
        {
            var (_, t, _) = HighCast(78, asProgram, (_, _) => { });
            var e = Assert.Single(t.Effects, x => x[0] == 0x88);
            Assert.Equal(asProgram ? 24 : 10, e[1] | e[2] << 8);
        }
    }

    /// <summary>Cure Disease (tpov_00c2:30dc → :3037, docs/re/original-bugs.md): the program's copy of PoR's routine
    /// still removes effect 0x32, PoR's rot, which in Curse is the hot Fire Shield; fixed, the shield stays and the
    /// disease goes.</summary>
    [OracleFact]
    public void Cure_disease_leaves_a_hot_fire_shield_with_the_fix()
    {
        foreach (bool asProgram in new[] { true, false })
        {
            var (_, t, _) = HighCast(39, asProgram, (_, t) =>
            {
                foreach (byte id in new byte[] { 0x32, 0x8F, 0x22 })
                    EffectHandlers.AddEffect(t, id, 10, 0, false);
            });
            var left = t.Effects.Select(e => e[0]).Where(id => id is 0x32 or 0x8F or 0x22).ToList();
            Assert.Equal(asProgram ? [0x8F] : [0x32, 0x8F], left);
        }
    }

    /// <summary>Raise Dead the spell (tpov_00c2:451a) lowers the permanent Constitution and rebuilds max HP by the
    /// recalculation: neither of the temple's Raise Dead bugs is in it (cotab-spells.md section 14).</summary>
    [OracleFact]
    public void Raise_dead_spell_lowers_the_permanent_constitution()
    {
        var (_, t, _) = HighCast(75, true, (_, t) =>
        {
            t[CreatureField.Status] = 6;
            t[CreatureField.InPlay] = 0;
            t[CreatureField.Hp] = 0;
            t[CreatureField.AbilitiesPermanent + 4] = 16;
            t[CreatureField.Abilities + 4] = 16;
            t[CreatureField.Race] = 1;
        });
        Assert.Equal(15, t[CreatureField.AbilitiesPermanent + 4]);
        Assert.Equal(15, t[CreatureField.Abilities + 4]);
        Assert.Equal(1, t[CreatureField.Hp]);
        Assert.Equal(0, t[CreatureField.Status]);
    }

    /// <summary>The cone (tpov_00c2:17cf, docs/re/original-bugs.md): on its middle line the program stops listing
    /// creatures once a big creature has been met on two cells; fixed, the creature behind it is listed too.</summary>
    [OracleFact]
    public void Cone_lists_the_creature_behind_a_big_one_with_the_fix()
    {
        foreach (bool asProgram in new[] { true, false })
        {
            var kit = Kit.Value;
            var all = Enumerable.Range(0, 3).Select(_ => new EclCharacter(null, 0x1A6, CreatureLayout.Cotab)).ToList();
            var map = new CombatMap(kit.Tables);
            for (int i = CombatArena.HeaderSize; i < CombatArena.Size; i++)
                map.Arena.Bytes[i] = 23; // open ground
            (int X, int Y, int Size)[] places = [(5, 5, 1), (5, 6, 2), (5, 8, 1)]; // the big icon covers (5, 6) and (5, 7)
            for (int i = 0; i < 3; i++)
            {
                map.SetSlotCreature(i + 1, all[i]);
                map.SetSlotPosition(i + 1, places[i].X, places[i].Y);
                map.SetSlotSize(i + 1, places[i].Size);
            }
            map.SlotCount = 4;
            map.Rebuild();
            var rng = new TurboPascalRandom(3);
            var memory = new EclMemory(profile: EclProfiles.Cotab13) { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.AddRange(all);
            var fx = new EffectHandlers(rng.Next, kit.Names) { Cotab = true, CotabClassLevels = kit.CotabClassLevels };
            var fight = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(), map, fx)
            {
                Program = FightProgram.Cotab,
            };
            var spells = new FightSpells(kit.Spells, fx, rng.Next) { Cotab = true, Globals = memory.SpellGlobals, CotabAsProgram = asProgram };
            fight.Spells = spells;
            spells.Range(fight, all[0], 1);
            fight.State.Current = all[0];
            fx.List = () => all;
            fx.Cells.Spell = 98;
            spells.Aim = (5, 8);
            spells.Routine(98, all[0]); // item power 98: the cone of length 3, width 1 (no side lines)
            Assert.Contains(all[1], spells.Targets);
            Assert.Equal(!asProgram, spells.Targets.Contains(all[2]));
        }
    }
}
