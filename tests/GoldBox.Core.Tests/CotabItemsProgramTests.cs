using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's View / Items screens and what they run (unit <c>tpov_00af</c>) against the program itself: the private
/// fixture <c>cotab/items-oracle.json</c> (<c>tools/scripts/cotab_items_oracle.py</c>, docs/re/cotab-items.md) holds
/// made-up records and items run under emulation through the View screen <c>:0b70</c> and the Items screen
/// <c>:1583</c> (their menu lines), the item use <c>:2478</c>, the item handler <c>:1b04</c> and the paladin's Heal
/// <c>:36d7</c> and Cure <c>:37ec</c>, with the calls out of the unit trapped and logged.
/// </summary>
public class CotabItemsProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "items-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/items-oracle.json";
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

    /// <summary>Record bytes the oracle sets itself (the pointers): item list +0x14D, links +0x189, combat +0x18D, effects +0xF2.</summary>
    private static bool RecordPointer(int i) => i is >= 0x14D and < 0x151 or >= 0x189 and < 0x191 or >= 0xF2 and < 0xF6;

    private static bool ItemPointer(int i) => i is >= 0x2A and < 0x2E;

    private static byte[] Sparse(JsonElement e, int size)
    {
        var b = new byte[size];
        foreach (var p in e.EnumerateArray())
            b[p[0].GetInt32()] = (byte)p[1].GetInt32();
        return b;
    }

    private static string Diff(byte[] before, byte[] after, Func<int, bool> skip) =>
        string.Join(",", Enumerable.Range(0, before.Length).Where(i => before[i] != after[i] && !skip(i)).Select(i => $"{i}:{after[i]}"));

    private static string WantDiff(JsonElement k, string prop, int i) =>
        k.GetProperty(prop).TryGetProperty(i.ToString(), out var d)
            ? string.Join(",", d.EnumerateArray().Select(p => $"{p[0].GetInt32()}:{p[1].GetInt32()}"))
            : "";

    private static string Log(IEnumerable<string> log) => string.Join(" | ", log);

    private static string WantLog(JsonElement k, params string[] skip) =>
        Log(k.GetProperty("log").EnumerateArray()
            .Where(e => !skip.Contains(e[0].GetString()))
            .Select(e => string.Join(" ", e.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString()))));

    private sealed class Case
    {
        public required List<EclCharacter> All;
        public required List<byte[]> Before;
        public required List<byte[]> Items;
        public required List<byte[]> ItemsBefore;
    }

    private static Case Build(JsonElement k)
    {
        var before = k.GetProperty("records").EnumerateArray().Select(r => Sparse(r, 0x1A6)).ToList();
        var all = before.Select(b => new EclCharacter((byte[])b.Clone(), 0x1A6, CreatureLayout.Cotab)).ToList();
        var itemsBefore = k.GetProperty("items").EnumerateArray().Select(r => Sparse(r, 0x3F)).ToList();
        var items = itemsBefore.Select(b => (byte[])b.Clone()).ToList();
        all[0].Items.AddRange(items);
        if (k.TryGetProperty("effects", out var effs))
        {
            if (effs.ValueKind == JsonValueKind.Array)
                foreach (var id in effs.EnumerateArray())
                    all[0].Effects.Add([(byte)id.GetInt32(), 0, 0, 0xFF, 0, 0, 0, 0, 0]);
            else
                foreach (var p in effs.EnumerateObject())
                    foreach (var id in p.Value.EnumerateArray())
                        all[int.Parse(p.Name)].Effects.Add([(byte)id.GetInt32(), 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        }
        return new Case { All = all, Before = before, Items = items, ItemsBefore = itemsBefore };
    }

    private static void CheckBytes(List<string> fails, int n, JsonElement k, Case c)
    {
        for (int i = 0; i < c.All.Count; i++)
        {
            string got = Diff(c.Before[i], c.All[i].Record, RecordPointer), want = WantDiff(k, "recordsAfter", i);
            if (got != want)
                fails.Add($"case {n} record {i}: {got} vs {want}");
        }
        for (int i = 0; i < c.Items.Count; i++)
        {
            string got = Diff(c.ItemsBefore[i], c.Items[i], ItemPointer), want = WantDiff(k, "itemsAfter", i);
            if (got != want)
                fails.Add($"case {n} item {i}: {got} vs {want}");
        }
    }

    private static void Done(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    private static string Word(ViewEntry e) => e.ToString();

    [OracleFact]
    public void View_entries_match_tpov_00af_0b70()
    {
        int n = 0, heal = 0;
        var fails = new List<string>();
        foreach (var k in Of("view"))
        {
            var c = Build(k);
            var entries = FightItemScreens.ViewEntriesCotab(c.All[0], (byte)k.GetProperty("mode").GetInt32());
            heal += entries.Contains(ViewEntry.Heal) || entries.Contains(ViewEntry.Cure) ? 1 : 0;
            string got = "menu " + string.Join(" ", entries.Select(Word)), want = WantLog(k, "has");
            if (got != want)
                fails.Add($"case {n} (mode {k.GetProperty("mode").GetInt32()}): {got} vs {want}");
            CheckBytes(fails, n, k, c);
            n++;
        }
        Assert.True(heal > 20, $"only {heal} cases show Heal or Cure");
        Done(fails, n, 300);
    }

    [OracleFact]
    public void Items_entries_match_tpov_00af_1583()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var k in Of("items"))
        {
            var c = Build(k);
            var me = c.All[0];
            var memory = new EclMemory();
            memory.Write(FightItemScreens.CotabNoMagicCell, (ushort)k.GetProperty("zone").GetInt32());
            var record = new CombatRecord();
            record[CombatRecord.ItemUseAllowed] = (byte)k.GetProperty("combat2").GetInt32();
            string got = "";
            if (me[0x14C] != 0 && me.Items.Count > 0)
            {
                var entries = FightItemScreens.ItemsEntriesCotab(me, (byte)k.GetProperty("mode").GetInt32(), record, memory);
                got = "list " + string.Join(" ", entries.Where(e => e != ItemsEntry.Exit).Select(e => e.ToString()));
            }
            string want = WantLog(k, "has");
            if (got != want)
                fails.Add($"case {n} (mode {k.GetProperty("mode").GetInt32()}): {got} vs {want}");
            CheckBytes(fails, n, k, c);
            n++;
        }
        Done(fails, n, 300);
    }

    [OracleFact]
    public void Item_use_matches_tpov_00af_2478()
    {
        int n = 0, casts = 0, fails_ = 0;
        var fails = new List<string>();
        var kit = Kit.Value;
        foreach (var k in Of("use"))
        {
            var c = Build(k);
            var me = c.All[0];
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var fight = new Fight(new EclMemory(), new EncounterState(), kit.Items, rng.Next, new EndActionsController(),
                new GridGeometry()) { Program = FightProgram.Cotab };
            var spells = new FightSpells(kit.Spells, new EffectHandlers(rng.Next), rng.Next);
            fight.Spells = spells;
            fight.State.Current = me;
            var rec = fight.Record(me);
            Convert.FromHexString(k.GetProperty("combat").GetString()!).CopyTo(rec.Bytes, 0);
            var log = new List<string>();
            spells.ItemUsed = (_, _) => log.Add("msg 0");
            spells.ScrollFailed = _ => { log.Add("msg 1"); fails_++; };
            var item = c.Items[k.GetProperty("which").GetInt32()];
            int scrollSpell = 0;
            if (FightSpells.IsScroll(kit.Items, item))
            {
                log.Add("scrollSpell");
                scrollSpell = k.GetProperty("scrollSpell").GetInt32();
            }
            int castDone = k.GetProperty("castDone").GetInt32();
            bool done = spells.UseItemNow(fight, me, item, scrollSpell, cast: (spell, ai) =>
            {
                log.Add($"cast {spell} {(ai ? 1 : 0)} 0");
                casts++;
                return castDone != 0;
            });
            foreach (var it in c.Items)
                if (!me.Items.Contains(it))
                    log.Add($"removeItem {c.Items.IndexOf(it)}");
            string got = Log(log), want = WantLog(k);
            if (got != want)
                fails.Add($"case {n} log: {got} vs {want}");
            if ((done ? 1 : 0) != k.GetProperty("done").GetInt32())
                fails.Add($"case {n} done {done}");
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n} seed");
            string gotC = Convert.ToHexString(rec.Bytes).ToLowerInvariant();
            if (gotC != k.GetProperty("combatAfter").GetString())
                fails.Add($"case {n} combat {gotC} vs {k.GetProperty("combatAfter").GetString()}");
            CheckBytes(fails, n, k, c);
            n++;
        }
        Assert.True(casts > 50 && fails_ > 3, $"{casts} casts, {fails_} failed scrolls");
        Done(fails, n, 300);
    }

    private sealed class Calls(List<string> log) : ICotabItemCalls
    {
        public void CallHandler(byte kind, EclCharacter c, byte[] item, bool removed) => log.Add($"handler {kind} {(removed ? 1 : 0)}");
        public void Recalc18d9(int which, EclCharacter c) => log.Add($"recalc {which}");
        public void ThiefSkills(EclCharacter c) => log.Add("thief");
        public void Damage(EclCharacter c, byte damage) => log.Add($"damage {damage}");
        public void RemoveEffect(EclCharacter c, byte id) => log.Add($"remove 0 {id}");
    }

    [OracleFact]
    public void Item_handler_matches_tpov_00af_1b04()
    {
        int n = 0, rebuilt = 0;
        var fails = new List<string>();
        var kit = Kit.Value;
        Assert.NotNull(kit.CotabMageSlotRows);
        foreach (var k in Of("handler"))
        {
            var c = Build(k);
            var log = new List<string>();
            bool readied = k.GetProperty("readied").GetInt32() != 0;
            var flags = CotabItemHandler.Run(c.All[0], c.Items[0], readied, new Calls(log), kit.Spells, kit.CotabMageSlotRows, asProgram: true);
            string got = Log(log), want = WantLog(k);
            if (got != want)
                fails.Add($"case {n} log: {got} vs {want}");
            var cells = k.GetProperty("cells").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            var gotCells = new[] { flags.Ds759C ? 1 : 0, flags.Redraw ? 1 : 0, log.Any(l => l.StartsWith("damage", StringComparison.Ordinal)) ? 8 : 0 };
            if (!gotCells.SequenceEqual(cells))
                fails.Add($"case {n} cells {string.Join(",", gotCells)} vs {string.Join(",", cells)}");
            rebuilt += (c.Items[0][0x3E] & 0x7F) == 1 && !readied ? 1 : 0;
            CheckBytes(fails, n, k, c);
            n++;
        }
        Assert.True(rebuilt > 20, $"only {rebuilt} slot rebuilds");
        Done(fails, n, 300);
    }

    /// <summary>The thief skills <c>tpov_00fe:0aea</c> called directly, its unset bonus local [bp-2] set by the oracle
    /// to the case's value.</summary>
    [OracleFact]
    public void Thief_skills_match_tpov_00fe_0aea()
    {
        int n = 0, special = 0;
        var fails = new List<string>();
        var ds = GoldBox.Characters.CotabProgram.Open(CotabData.Dir!);
        foreach (var k in Of("thief"))
        {
            var c = Build(k);
            GoldBox.Characters.CotabVmHooks.ThiefSkillsAsProgram(c.All[0], ds, k.GetProperty("local").GetInt32());
            special += c.Items.Any(i => i[0x34] != 0 && i[0x3E] is 0x8B or 0x82) ? 1 : 0;
            CheckBytes(fails, n, k, c);
            n++;
        }
        Assert.True(special > 100, $"only {special} cases with a special item");
        Done(fails, n, 600);
    }

    /// <summary>
    /// What <c>tpov_00fe:0aea</c>'s bonus local holds when the item handler <c>tpov_00af:1b04</c> calls it, run at
    /// many stack depths: on kind 2 the low byte of the handler's frame pointer (pushed by <c>tpov_00e3:18d9</c>'s
    /// entry, the call before), on kind 11 a stack byte nothing in the handler wrote (the emulator's fill 0xEE). The
    /// skills after are the routine's with that value: no rule value, so the engine starts from 0 (original-bugs.md).
    /// </summary>
    [OracleFact]
    public void The_item_handlers_thief_skills_start_from_a_stack_byte()
    {
        int n = 0, two = 0, eleven = 0;
        var fails = new List<string>();
        var ds = GoldBox.Characters.CotabProgram.Open(CotabData.Dir!);
        foreach (var k in Of("thiefsite"))
        {
            var c = Build(k);
            int kind = c.Items[0][0x3E] & 0x7F, local = k.GetProperty("local").GetInt32();
            int bp = k.GetProperty("handlerBp").GetInt32();
            var writer = k.GetProperty("writer");
            if (bp != k.GetProperty("sp").GetInt32() - 12)
                fails.Add($"case {n}: the handler's frame pointer {bp:X}");
            if (kind == 2)
            {
                two++;
                if (writer.ValueKind != JsonValueKind.Array || writer[0].GetString() != "00e3" || writer[1].GetInt32() != 0x18D9)
                    fails.Add($"case {n}: kind 2 written by {writer}");
                if (local != (bp & 0xFF))
                    fails.Add($"case {n}: kind 2 local {local:X} with the frame pointer {bp:X}");
            }
            else
            {
                eleven++;
                if (writer.ValueKind != JsonValueKind.Null || local != 0xEE)
                    fails.Add($"case {n}: kind 11 local {local:X} written by {writer}");
            }
            c.All[0].Record[0x17] = (byte)k.GetProperty("dex").GetInt32(); // 18d9(3) ran before (kind 2)
            GoldBox.Characters.CotabVmHooks.ThiefSkillsAsProgram(c.All[0], ds, local);
            string got = string.Join(",", c.All[0].Record.AsSpan(0xEA, 8).ToArray());
            string want = string.Join(",", k.GetProperty("skills").EnumerateArray().Select(x => x.GetInt32()));
            if (got != want)
                fails.Add($"case {n} skills: {got} vs {want}");
            n++;
        }
        Assert.True(two > 80 && eleven > 80, $"{two} kind 2, {eleven} kind 11");
        Done(fails, n, 300);
    }

    /// <summary>The item handler's calls with the engine's own ability recalculation and thief skills (the rest logged).</summary>
    private sealed class EngineCalls(EffectHandlers effects, GoldBox.Characters.CotabProgram ds, List<string> log) : ICotabItemCalls
    {
        public void CallHandler(byte kind, EclCharacter c, byte[] item, bool removed) => log.Add($"handler {kind} {(removed ? 1 : 0)}");
        public void Recalc18d9(int which, EclCharacter c) => effects.CotabRecalculate(which, c);
        public void ThiefSkills(EclCharacter c) => GoldBox.Characters.CotabVmHooks.ThiefSkillsAsProgram(c, ds, 0);
        public void Damage(EclCharacter c, byte damage) => log.Add($"damage {damage}");
        public void RemoveEffect(EclCharacter c, byte id) => log.Add($"remove 0 {id}");
    }

    /// <summary>
    /// The item handler <c>tpov_00af:1b04</c> as the item screens run it, with the ability recalculation
    /// <c>tpov_00e3:18d9</c> (<see cref="EffectHandlers.CotabRecalculate"/>) and the thief skills run for real on both
    /// sides (the thief skills' local 0).
    /// </summary>
    [OracleFact]
    public void Item_handler_with_its_recalculations_matches_the_program()
    {
        int n = 0, changed = 0;
        var fails = new List<string>();
        var kit = Kit.Value;
        var ds = GoldBox.Characters.CotabProgram.Open(CotabData.Dir!);
        foreach (var k in Of("handlerfull"))
        {
            var c = Build(k);
            var log = new List<string>();
            var effects = new EffectHandlers(_ => 0) { Cotab = true, CotabClassLevels = kit.CotabClassLevels, HealWrapsAsProgram = true };
            bool readied = k.GetProperty("readied").GetInt32() != 0;
            var flags = CotabItemHandler.Run(c.All[0], c.Items[0], readied, new EngineCalls(effects, ds, log), kit.Spells,
                kit.CotabMageSlotRows, asProgram: true);
            // 18d9's own removal of effect 0x3E (Constitution below 20) is trapped and logged by the oracle; the
            // engine's recalculation does it inside (no such effect in these cases)
            string got = Log(log), want = WantLog(k).Replace("remove 62", "").Trim(' ', '|');
            if (got != want)
                fails.Add($"case {n} log: {got} vs {want}");
            var cells = k.GetProperty("cells").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            var gotCells = new[] { flags.Ds759C ? 1 : 0, flags.Redraw ? 1 : 0, log.Any(l => l.StartsWith("damage", StringComparison.Ordinal)) ? 8 : 0 };
            if (!gotCells.SequenceEqual(cells))
                fails.Add($"case {n} cells {string.Join(",", gotCells)} vs {string.Join(",", cells)}");
            changed += k.GetProperty("recordsAfter").TryGetProperty("0", out _) ? 1 : 0;
            string gotFx = string.Join(" ", c.All[0].Effects.Select(e => Convert.ToHexString(e.AsSpan(0, 5))));
            string wantFx = string.Join(" ", k.GetProperty("effectsAfter").EnumerateArray().Select(e =>
                Convert.ToHexString(e.EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray())));
            if (gotFx != wantFx)
                fails.Add($"case {n} effects: {gotFx} vs {wantFx}");
            CheckBytes(fails, n, k, c);
            n++;
        }
        Assert.True(changed > 200, $"only {changed} cases with a changed record");
        Done(fails, n, 600);
    }

    /// <summary>
    /// The item handler's kind 1 unreadied (<c>tpov_00af:1b04</c>) with pending spells (bit 7): the program reads their
    /// entries past the 100-entry table; two of those say class 2: 0x89 at level 20, whose count is the low byte of the
    /// routine's return address (it returns to the wrong place), and 0xAA at level 3, forgotten without third-level
    /// slots. Fixed: no pending spell is counted (as the program does for every other pending id).
    /// </summary>
    [Fact]
    public void Handler_kind_1_does_not_count_pending_spells()
    {
        var table = new byte[100 * 16];
        table[(9 - 1) * 16] = 2;        // spell 9: class 2, level 1
        table[(9 - 1) * 16 + 1] = 1;
        var spells = SpellTable.FromBytes(table, 100);
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
        c[0x10E] = 1;                   // magic-user level 1: one first-level slot
        c[0x1E] = 9;
        c[0x1F] = 0x89;
        c[0x20] = 0xAA;
        c[0x21] = 9;
        var item = new byte[0x3F];
        item[0x3E] = 0x81;
        CotabItemHandler.Run(c, item, false, new Calls([]), spells, new byte[CotabItemHandler.MageSlotRowsLength]);
        Assert.Equal(1, c[0x137]);
        Assert.Equal([9, 0x89, 0xAA, 0], c.Record.AsSpan(0x1E, 4).ToArray());
    }

    /// <summary>Ready's call (tpov_00af:1ed6, the same in a fight and outside one): kind 1 without the slot rows (a
    /// module) is reported and runs in neither direction; with the rows, readied doubles the slots.</summary>
    [Fact]
    public void Ready_runs_kind_1_only_with_the_slot_rows()
    {
        var spells = SpellTable.FromBytes(new byte[100 * 16], 100);
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
        c[0x137] = 2;
        var item = new byte[0x3F];
        item[0x3E] = 0x81;
        var fx = new EffectHandlers(_ => 0) { Cotab = true };
        Assert.Null(CotabItemHandler.Ready(fx, c, item, removed: false, spells, null));
        Assert.Equal(2, c[0x137]);
        Assert.Contains(fx.Diagnostics, d => d.Contains("DS:44AB"));
        Assert.NotNull(CotabItemHandler.Ready(fx, c, item, removed: false, spells, new byte[CotabItemHandler.MageSlotRowsLength]));
        Assert.Equal(4, c[0x137]);
    }

    [OracleFact]
    public void Heal_matches_tpov_00af_36d7()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var k in Of("heal"))
        {
            var c = Build(k);
            var log = new List<string> { "pick" };
            int pick = k.GetProperty("pick").GetInt32();
            int healed = k.GetProperty("healed").GetInt32();
            var paladin = c.All[0];
            int effects = paladin.Effects.Count;
            CotabPaladin.Heal(paladin, pick < 0 ? null : c.All[pick], (t, amount) =>
            {
                log.Add($"heal {c.All.IndexOf(t)} {amount} 0");
                return healed != 0;
            });
            foreach (var e in paladin.Effects.Skip(effects))
                log.Add($"add 0 {e[0]} {e[1] | e[2] << 8} {e[3]} {e[4]}");
            string got = Log(log), want = WantLog(k, "has");
            if (got != want)
                fails.Add($"case {n}: {got} vs {want}");
            CheckBytes(fails, n, k, c);
            n++;
        }
        Done(fails, n, 300);
    }

    [OracleFact]
    public void Cure_matches_tpov_00af_37ec()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var k in Of("cure"))
        {
            var c = Build(k);
            var log = new List<string> { "pick" };
            int pick = k.GetProperty("pick").GetInt32();
            int answer = k.GetProperty("answer").GetInt32();
            var paladin = c.All[0];
            int effects = paladin.Effects.Count;
            var added = new List<byte[]>();
            CotabPaladin.Cure(paladin, pick < 0 ? null : c.All[pick], _ =>
            {
                log.Add("msg 0");
                log.Add("ask");
                return answer == 'Y';
            }, (t, id) => log.Add($"remove {c.All.IndexOf(t)} {id}"));
            foreach (var e in paladin.Effects.Skip(effects))
                log.Add($"add 0 {e[0]} {e[1] | e[2] << 8} {e[3]} {e[4]}");
            string got = Log(log), want = WantLog(k, "has");
            if (got != want)
                fails.Add($"case {n}: {got} vs {want}");
            CheckBytes(fails, n, k, c);
            n++;
        }
        Done(fails, n, 300);
    }
}
