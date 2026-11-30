using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The AI's turn and its units against the program itself (combat-ai.md): fixtures made by running the v1.3 routines
/// under emulation (<c>tools/scripts/por_aiturn_oracle.py</c>, private fixture <c>program-v1.3/aiturn.json</c>): the
/// key check 0xBB81 and ready the best weapon 0xBF8A (with START 0x1758, 0x2250A and 0x1351E run).
/// </summary>
public class AiTurnProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "aiturn.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/aiturn.json";
            else if (!PorData.Present)
                Skip = PorData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<BaseItemTable> Items =
        new(() => new BaseItemTable(Convert.FromHexString(Root.Value.GetProperty("items_5582").GetString()!)));
    private static readonly Lazy<CombatTables> Tables = new(() => PorCombatTables.Open(PorData.Open())!);
    private static readonly Lazy<byte[]> Steps = new(() => PorProgram.Open(PorData.Open())!.AiStepOffsets(41)!);

    /// <summary>Record bytes the program keeps pointers in (effects, items, slots, list link, combat record).</summary>
    private static bool PointerByte(int b) => b is >= 0x7F and < 0x83 or >= 0xC8 and < 0x10C;

    internal static EclCharacter Load(JsonElement c)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!));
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

    private static void CompareRecord(string what, EclCharacter c, byte[] want, List<string> fails)
    {
        for (int b = 0; b < EclCharacter.RecordSize; b++)
            if (!PointerByte(b) && want[b] != c[b])
                fails.Add($"{what} +{b:X2}: {c[b]:X2} vs {want[b]:X2}");
    }

    private static Fight Plain(List<EclCharacter> list, TurboPascalRandom rng, CombatMap? map = null)
    {
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange(list);
        var fx = new EffectHandlers(rng.Next) { Recalculate = _ => { }, InCombat = true }; // DS:49F3 = 5
        var fight = map is null
            ? new Fight(memory, new EncounterState(), Items.Value, rng.Next, new EndActionsController(), new GridGeometry(), fx)
            : new Fight(memory, new EncounterState(), Items.Value, rng.Next, new EndActionsController(), map, fx);
        fx.Attach(fight);
        return fight;
    }

    private static CombatMap Map(List<EclCharacter> list, JsonElement places)
    {
        var map = new CombatMap(Tables.Value);
        Array.Fill(map.Arena.Bytes, (byte)23, CombatArena.HeaderSize, 1250);
        int slot = 0;
        foreach (var pl in places.EnumerateArray())
        {
            slot++;
            map.SetSlotCreature(slot, list[slot - 1]);
            map.SetSlotPosition(slot, pl[0].GetInt32(), pl[1].GetInt32());
            map.SetSlotSize(slot, pl[2].GetInt32());
        }
        map.SlotCount = slot + 1;
        map.Rebuild();
        return map;
    }

    [OracleFact]
    public void The_key_check_matches_0xBB81()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("keys").EnumerateArray())
        {
            var list = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
            var fight = Plain(list, new TurboPascalRandom(1));
            int ci = 0;
            foreach (var cb in k.GetProperty("combat").EnumerateArray())
                Convert.FromHexString(cb.GetString()!).CopyTo(fight.Record(list[ci++]).Bytes, 0);
            fight.State.QuickMagic = k.GetProperty("quick").GetInt32() != 0;
            // START 0xA6FD / 0x89E9 as the oracle scripts them: no key (null), a key, or a 0 then the extended key
            var keys = k.GetProperty("keys").EnumerateArray().ToList();
            byte key = keys[0].ValueKind == JsonValueKind.Null ? (byte)0
                : keys[0].GetInt32() != 0 ? (byte)keys[0].GetInt32() : (byte)keys[1].GetInt32();
            var log = new List<string>();
            var ai = new MonsterAi(Steps.Value)
            {
                ReadKey = () => key,
                AltX = () => { log.Add("altx"); return false; },
                Message = (_, m) => log.Add("message"),
            };
            var me = list[k.GetProperty("current").GetInt32()];
            bool r = ai.CheckKeystroke(fight, me);
            string what = $"keys {n}";
            var want = k.GetProperty("log").EnumerateArray().Select(e => e[0].GetString()!).ToList();
            if ((r ? 1 : 0) != k.GetProperty("result").GetInt32() || !log.SequenceEqual(want))
                fails.Add($"{what}: {r} [{string.Join(",", log)}] vs {k.GetProperty("result")} [{string.Join(",", want)}]");
            if ((fight.State.QuickMagic ? 1 : 0) != k.GetProperty("quickAfter").GetInt32())
                fails.Add($"{what}: DS:6E30");
            ci = 0;
            foreach (var a in k.GetProperty("after").EnumerateArray())
                CompareRecord($"{what} creature {ci}", list[ci++], Convert.FromHexString(a.GetString()!), fails);
            ci = 0;
            foreach (var a in k.GetProperty("afterCombat").EnumerateArray())
            {
                var w = Convert.FromHexString(a.GetString()!);
                var g = fight.Record(list[ci]).Bytes;
                for (int b = 0; b < CombatRecord.Size; b++)
                    if (b is < 0x0A or > 0x0D && w[b] != g[b])
                        fails.Add($"{what} creature {ci} combat +{b:X2}: {g[b]:X2} vs {w[b]:X2}");
                ci++;
            }
            n++;
        }
        Assert.True(n >= 200);
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
    }

    [OracleFact]
    public void Ready_the_best_weapon_matches_0xBF8A()
    {
        var fails = new List<string>();
        int n = 0, changed = 0;
        foreach (var k in Root.Value.GetProperty("weapon").EnumerateArray())
        {
            string what = $"weapon {n}";
            var list = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
            var map = Map(list, k.GetProperty("places"));
            var fight = Plain(list, new TurboPascalRandom(1), map);
            fight.Recalculate = x => StatRecalc.Recalculate(x, Items.Value);
            var me = list[0];
            Convert.FromHexString(k.GetProperty("combat").GetString()!).CopyTo(fight.Record(me).Bytes, 0);
            var log = new List<string>();
            int handlers = 0;
            var ai = new MonsterAi(Steps.Value)
            {
                PanelRedrawn = _ => log.Add("panel"),
                ReadyNotice = (_, _, _) => log.Add("message"),
                ItemHandler = (_, _, _) => handlers++,
            };
            ai.EquipWeapon(fight, me);
            var want = k.GetProperty("log").EnumerateArray().Select(e => e[0].GetString()!).Where(t => t != "toggleNil").ToList();
            if (!log.SequenceEqual(want))
                fails.Add($"{what}: [{string.Join(",", log)}] vs [{string.Join(",", want)}]");
            if (handlers != k.GetProperty("handlers").GetArrayLength())
                fails.Add($"{what}: {handlers} item handlers vs {k.GetProperty("handlers").GetArrayLength()}");
            var after = Load(k.GetProperty("after"));
            CompareRecord(what, me, after.Record, fails);
            if (after.Items.Count != me.Items.Count)
                fails.Add($"{what}: {me.Items.Count} items vs {after.Items.Count}");
            else
                for (int i = 0; i < after.Items.Count; i++)
                    for (int b = 0; b < after.Items[i].Length; b++)
                        // bytes 0-0x29 hold the name the refusal message builds (text only); 0x2A-0x2D the link
                        if (b is >= (0x2E) && after.Items[i][b] != me.Items[i][b] || b < 0x2A && !want.Contains("message") && after.Items[i][b] != me.Items[i][b])
                            fails.Add($"{what} item {i} +{b:X2}: {me.Items[i][b]:X2} vs {after.Items[i][b]:X2}");
            var w = Convert.FromHexString(k.GetProperty("afterCombat").GetString()!);
            var g = fight.Record(me).Bytes;
            for (int b = 0; b < CombatRecord.Size; b++)
                if (b is < 0x0A or > 0x0D && w[b] != g[b])
                    fails.Add($"{what} combat +{b:X2}: {g[b]:X2} vs {w[b]:X2}");
            if (k.GetProperty("creatures")[0].GetProperty("items").ToString() != k.GetProperty("after").GetProperty("items").ToString())
                changed++;
            n++;
        }
        Assert.True(n >= 300 && changed >= 100, $"{n} cases, {changed} with a change");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(30)));
    }

    /// <summary>The real spell code for what the AI asks; the casts and the item use logged (trapped in the oracle).</summary>
    private sealed class LoggedSpells(FightSpells inner, bool scripted, List<string> log, List<EclCharacter> list) : IFightSpells
    {
        public IReadOnlyList<int> Castable(Fight fight, EclCharacter caster) => inner.Castable(fight, caster);
        bool IFightSpells.Cast(Fight fight, EclCharacter caster, int spell, EclCharacter? target, (int X, int Y)? square) => false;
        public (byte Priority, byte Targeted, byte Area) AiInfo(int spell) => inner.AiInfo(spell);
        public int Range(Fight fight, EclCharacter caster, int spell) => inner.Range(fight, caster, spell);
        public bool FindCureTarget(Fight fight, EclCharacter caster) => inner.FindCureTarget(fight, caster);
        public bool CastAuto(Fight fight, EclCharacter caster, int spell)
        {
            log.Add($"cast {spell}");
            return scripted;
        }
        public void UseItem(Fight fight, EclCharacter user, byte[] item) => log.Add($"use {list[0].Items.IndexOf(item)}");
        public bool ContinueCastingAuto(Fight fight, EclCharacter caster)
        {
            log.Add("castBegun");
            return true;
        }
    }

    private static readonly Lazy<TurnUndeadTable> TurnUndead = new(() => PorProgram.Open(PorData.Open())!.TurnUndeadTable()!);
    private static readonly Lazy<SpellTable> SpellData = new(() => PorSpellData.Spells(PorProgram.Open(PorData.Open())!)!);

    [OracleFact]
    public void The_AI_turn_matches_0xABCF_with_its_moves_and_attacks()
    {
        var fails = new List<string>();
        int n = 0, moved = 0, attacked = 0;
        foreach (var k in Root.Value.GetProperty("turn").EnumerateArray())
        {
            string what = $"turn {n}";
            var list = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var log = new List<string>();
            var (fight, map, spells) = MapFight(k, list, rng, log);
            var memory = fight.Memory;
            fight.Spells = new LoggedSpells(spells, k.GetProperty("scripted").GetInt32() != 0, log, list);
            memory.Position.Facing = (byte)k.GetProperty("facing").GetInt32();
            memory.Write(FightRules.PartyMoveCell, (ushort)k.GetProperty("partyMove").GetInt32());
            var others = k.GetProperty("others").EnumerateArray().ToList();
            int ci = 0;
            foreach (var cb in k.GetProperty("combat").EnumerateArray())
            {
                var rec = fight.Record(list[ci]);
                Convert.FromHexString(cb.GetString()!).CopyTo(rec.Bytes, 0);
                rec.Other = others[ci].ValueKind == JsonValueKind.Null ? null : list[others[ci].GetInt32()];
                ci++;
            }
            var teams = k.GetProperty("teams");
            fight.State.TeamCount[0] = (byte)teams[0].GetInt32();
            fight.State.TeamCount[1] = (byte)teams[1].GetInt32();
            fight.State.HostileHpPercent = (byte)k.GetProperty("hpPercent").GetInt32();
            fight.State.QuickMagic = k.GetProperty("quick").GetInt32() != 0;
            fight.State.Current = list[0];
            var ai = new MonsterAi(Steps.Value, null, TurnUndead.Value);
            ai.Turn(fight, list[0]);

            var want = k.GetProperty("log").EnumerateArray()
                .Where(e => e[0].GetString() is "attack" or "cast" or "use" or "castBegun")
                .Select(e => string.Join(" ", e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText())))
                .ToList();
            if (!log.SequenceEqual(want))
            {
                int at = 0;
                while (at < log.Count && at < want.Count && log[at] == want[at])
                    at++;
                fails.Add($"{what}: log differs at {at}: here [{string.Join(", ", log.Skip(at).Take(5))}] vs program [{string.Join(", ", want.Skip(at).Take(5))}]");
            }
            if (want.Any(w => w.StartsWith("attack")))
                attacked++;
            if (CompareAfter(what, k, list, fight, map, rng, fails))
                moved++;
            n++;
        }
        Assert.True(n >= 200 && moved >= 50 && attacked >= 50, $"{n} turns, {moved} with a move, {attacked} with an attack");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }

    /// <summary>The state after a run against the program's: records, effects, combat records (+0x0A as a creature),
    /// map slots, the teams, the RandSeed. True when a creature moved.</summary>
    private static bool CompareAfter(string what, JsonElement k, List<EclCharacter> list, Fight fight, CombatMap map,
        TurboPascalRandom rng, List<string> fails)
    {
        int ci = 0;
        foreach (var a in k.GetProperty("after").EnumerateArray())
        {
            var w = Load(a);
            CompareRecord($"{what} creature {ci}", list[ci], w.Record, fails);
            string Fx(EclCharacter x) => string.Join(" ", x.Effects.Select(e => Convert.ToHexString(e, 0, 5)));
            if (Fx(w) != Fx(list[ci]))
                fails.Add($"{what} creature {ci} effects: {Fx(list[ci])} vs {Fx(w)}");
            ci++;
        }
        ci = 0;
        var oa = k.GetProperty("othersAfter").EnumerateArray().ToList();
        foreach (var cb in k.GetProperty("afterCombat").EnumerateArray())
        {
            var w = Convert.FromHexString(cb.GetString()!);
            var rec = fight.Record(list[ci]);
            for (int b = 0; b < CombatRecord.Size; b++)
                if (b is < 0x0A or > 0x0D && w[b] != rec.Bytes[b])
                    fails.Add($"{what} creature {ci} combat +{b:X2}: {rec.Bytes[b]:X2} vs {w[b]:X2}");
            int got = rec.Other is { } o ? list.IndexOf(o) : -1;
            int wo = oa[ci].ValueKind == JsonValueKind.Null ? -1 : oa[ci].GetInt32();
            if (got != wo)
                fails.Add($"{what} creature {ci} +0A: {got} vs {wo}");
            ci++;
        }
        int slot = 0;
        bool any = false;
        foreach (var s in k.GetProperty("slots").EnumerateArray())
        {
            slot++;
            var (x, y) = map.Position(list[slot - 1]);
            if (map.SlotSize(slot) != s[3].GetInt32() || (s[3].GetInt32() != 0 && (x, y) != (s[0].GetInt32(), s[1].GetInt32())))
                fails.Add($"{what} slot {slot}: ({x},{y}) size {map.SlotSize(slot)} vs ({s[0]},{s[1]}) size {s[3]}");
            any |= (s[0].GetInt32(), s[1].GetInt32()) != (k.GetProperty("places")[slot - 1][0].GetInt32(), k.GetProperty("places")[slot - 1][1].GetInt32());
        }
        var ta = k.GetProperty("teamsAfter");
        if (fight.State.TeamCount[0] != ta[0].GetInt32() || fight.State.TeamCount[1] != ta[1].GetInt32())
            fails.Add($"{what}: teams {fight.State.TeamCount[0]}/{fight.State.TeamCount[1]} vs {ta[0]}/{ta[1]}");
        if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
            fails.Add($"{what}: RandSeed {TurboPascalRandom.StepsBetween(k.GetProperty("seed").GetUInt32(), k.GetProperty("seedAfter").GetUInt32())} draws in the program, {rng.Draws} here");
        if (fight.Diagnostics.Count > 0)
            fails.Add($"{what}: diagnostics {string.Join("; ", fight.Diagnostics)}");
        return any;
    }

    /// <summary>A fight on the case's combat map with the engine's effects, moves, spells and stat recalculation (START
    /// 0x1758 runs in the oracle), as FightPlacement wires them; attacks logged.</summary>
    private static (Fight Fight, CombatMap Map, FightSpells Spells) MapFight(JsonElement k, List<EclCharacter> list,
        TurboPascalRandom rng, List<string> log)
    {
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange(list);
        var map = new CombatMap(Tables.Value);
        Convert.FromHexString(k.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        int slot = 0;
        foreach (var pl in k.GetProperty("places").EnumerateArray())
        {
            slot++;
            map.SetSlotCreature(slot, list[slot - 1]);
            map.SetSlotPosition(slot, pl[0].GetInt32(), pl[1].GetInt32());
            map.SetSlotSize(slot, pl[2].GetInt32());
        }
        map.SlotCount = slot + 1;
        map.Rebuild();
        var fx = new EffectHandlers(rng.Next) { InCombat = true, Recalculate = x => StatRecalc.Recalculate(x, Items.Value) };
        var fight = new Fight(memory, new EncounterState(), Items.Value, rng.Next, new EndActionsController(), map, fx)
        {
            Recalculate = x => StatRecalc.Recalculate(x, Items.Value),
        };
        fx.Attach(fight);
        map.State = fight.State; // as FightPlacement wires it: removals go through 0x3154B's map part (Downed)
        fight.Moves = new FightMoves(map);
        var spells = new FightSpells(SpellData.Value, fx, rng.Next);
        fight.Spells = spells;
        spells.Range(fight, list[0], 1); // binds the engine to the fight
        fight.AttackStarting = (a, d) => log.Add($"attack {list.IndexOf(a)} {list.IndexOf(d)}");
        return (fight, map, spells);
    }

    /// <summary>The move mode's keys and questions as the oracle scripted them (0x2CC8C, 0x2D9A0), in the program's order.</summary>
    private sealed class MoveScript(Queue<JsonElement> keys, Queue<JsonElement> answers, List<string> log) : IFightMenuChooser
    {
        private static readonly string Scans = "HIMQPOKG";
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => FightCommand.Done;
        public DoneCommand ChooseDone(FightMenu menu, IReadOnlyList<DoneCommand> entries) => DoneCommand.Exit;
        public AimKey ChooseAim(FightMenu menu, AimView view) => default;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;

        public MoveInput ChooseMove(FightMenu menu, int movementLeft)
        {
            int k = keys.Count > 0 ? keys.Dequeue()[1].GetInt32() : 13;
            log.Add($"key {k}");
            return k == 13 ? MoveInput.Return : k == 0 ? MoveInput.Escape
                : Scans.IndexOf((char)k) is var d and >= 0 ? new MoveInput(d) : new MoveInput(8);
        }

        private bool Answer()
        {
            int a = answers.Count > 0 ? answers.Dequeue()[1].GetInt32() : 'N';
            log.Add($"yesno {a}");
            return a == 'Y';
        }

        public bool ConfirmFlee(FightMenu menu) => Answer();
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => Answer();
        // the row-24 notices (START 0x2233); the sweep line is START 0x228C in the program, not compared here
        public void Notice(FightNotice notice, EclCharacter? who)
        {
            if (notice != FightNotice.Sweeps)
                log.Add("message");
        }
    }

    [OracleFact]
    public void The_move_matches_0xA1E6_and_the_attack_by_moving_0xA54C()
    {
        var fails = new List<string>();
        int n = 0, moved = 0, attacked = 0, fled = 0;
        foreach (var k in Root.Value.GetProperty("move").EnumerateArray())
        {
            string what = $"move {n}";
            var list = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var log = new List<string>();
            var (fight, map, _) = MapFight(k, list, rng, log);
            // 0x13465's failure text is START 0x2233 (00BA:1693), as the menu's notices; the flight's own goes by 0x2BDF0
            fight.State.FleeMessage = (_, away) =>
            {
                if (!away)
                    log.Add("message");
            };
            int ci = 0;
            foreach (var cb in k.GetProperty("combat").EnumerateArray())
                Convert.FromHexString(cb.GetString()!).CopyTo(fight.Record(list[ci++]).Bytes, 0);
            var teams = k.GetProperty("teams");
            fight.State.TeamCount[0] = (byte)teams[0].GetInt32();
            fight.State.TeamCount[1] = (byte)teams[1].GetInt32();
            fight.State.Current = list[0];
            var progLog = k.GetProperty("log").EnumerateArray().ToList();
            var script = new MoveScript(new Queue<JsonElement>(progLog.Where(e => e[0].GetString() == "key")),
                new Queue<JsonElement>(progLog.Where(e => e[0].GetString() == "yesno")), log);
            var menu = new FightMenu(fight, list[0], script);
            bool done = menu.Move();
            var want = progLog.Where(e => e[0].GetString() is "key" or "yesno" or "attack" or "message")
                .Select(e => e[0].GetString() == "message" ? "message"
                    : string.Join(" ", e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText())))
                .ToList();
            if (!log.SequenceEqual(want))
            {
                int at = 0;
                while (at < log.Count && at < want.Count && log[at] == want[at])
                    at++;
                fails.Add($"{what}: log differs at {at}: here [{string.Join(", ", log.Skip(at).Take(5))}] vs program [{string.Join(", ", want.Skip(at).Take(5))}]");
            }
            if ((done ? 1 : 0) != k.GetProperty("done").GetInt32())
                fails.Add($"{what}: done {done} vs {k.GetProperty("done")}");
            if (fight.Memory.Read(FightMenu.AttackedAlliesCell) != k.GetProperty("vm6e33").GetInt32())
                fails.Add($"{what}: VM $6E33 {fight.Memory.Read(FightMenu.AttackedAlliesCell)} vs {k.GetProperty("vm6e33")}");
            if (want.Any(w => w.StartsWith("attack")))
                attacked++;
            if (want.Any(w => w.StartsWith("yesno")))
                fled++;
            if (CompareAfter(what, k, list, fight, map, rng, fails))
                moved++;
            n++;
        }
        Assert.True(n >= 300 && moved >= 100 && attacked >= 50 && fled >= 5, $"{n} moves, {moved} moved, {attacked} with an attack, {fled} questions");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }

    [OracleFact]
    public void The_fight_start_matches_0xE402_with_0xD815_and_0xD8B2()
    {
        var fails = new List<string>();
        int n = 0, removed = 0, outdoors = 0;
        foreach (var k in Root.Value.GetProperty("start").EnumerateArray())
        {
            string what = $"start {n}";
            var list = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
            var all = list.ToList();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.AddRange(list);
            memory.Write(AfterCombat.PartySize, (ushort)k.GetProperty("partySize").GetInt32());
            memory.Write(EncounterHost.MoraleThreshold, (ushort)k.GetProperty("threshold").GetInt32());
            memory.Write(FightPlacement.DistanceCell, (ushort)k.GetProperty("distance").GetInt32());
            memory.Write(EncounterHost.AttackedAllies, 7);
            var map = new CombatMap(Tables.Value);
            var fx = new EffectHandlers(rng.Next) { InCombat = true, Recalculate = x => StatRecalc.Recalculate(x, Items.Value) };
            var encounter = new EncounterState();
            var fight = new Fight(memory, encounter, Items.Value, rng.Next, new EndActionsController(), map, fx)
            {
                Recalculate = x => StatRecalc.Recalculate(x, Items.Value),
                Moves = new FightMoves(map),
            };
            fx.Attach(fight);
            fight.State.QuickMagic = true;
            fight.State.RoundCounter = 9;
            fight.State.AttackRoll = 3;
            fight.State.HostileHpPercent = (byte)k.GetProperty("hpPercentIn").GetInt32();
            int mode = k.GetProperty("mode").GetInt32();
            var area = mode == 1
                ? new FightStartArea
                {
                    ViewMode = 1, Map = new AreaMap(Convert.FromHexString(k.GetProperty("planes").GetString()!)),
                    PartyX = k.GetProperty("x").GetInt32(), PartyY = k.GetProperty("y").GetInt32(),
                    PartyFacing = k.GetProperty("facing").GetInt32(), EclBlock = k.GetProperty("block").GetInt32(),
                    Duel = k.GetProperty("duel").GetInt32() != 0,
                }
                : new FightStartArea
                {
                    ViewMode = mode, WildX = k.GetProperty("wx").GetInt32(), WildY = k.GetProperty("wy").GetInt32(),
                    YarashDone = k.GetProperty("yarash").GetBoolean(), PartyFacing = k.GetProperty("facing").GetInt32(),
                    EclBlock = k.GetProperty("block").GetInt32(), Duel = k.GetProperty("duel").GetInt32() != 0,
                };
            if (mode != 1)
                outdoors++;
            EncounterHost.StartFight(memory, encounter);
            FightPlacement.Start(fight, map, area);

            var want = Convert.FromHexString(k.GetProperty("arena").GetString()!);
            for (int b = 0; b < want.Length; b++)
                if (want[b] != map.Arena.Bytes[b])
                {
                    fails.Add($"{what}: arena +{b:X3} {map.Arena.Bytes[b]:X2} vs {want[b]:X2}");
                    break;
                }
            if (map.SlotCount != k.GetProperty("slotCount").GetInt32())
                fails.Add($"{what}: slot count {map.SlotCount} vs {k.GetProperty("slotCount")}");
            var slots = k.GetProperty("slots").EnumerateArray().ToList();
            var who = k.GetProperty("slotCreatures").EnumerateArray().ToList();
            for (int s = 1; s < map.SlotCount; s++)
            {
                int w = who[s - 1].ValueKind == JsonValueKind.Null ? -1 : who[s - 1].GetInt32();
                int g = map.SlotCreature(s) is { } x ? all.IndexOf(x) : -1;
                if (w != g || map.SlotSize(s) != slots[s - 1][3].GetInt32()
                    || (w >= 0 && map.SlotPosition(s) != ((sbyte)slots[s - 1][0].GetInt32(), (sbyte)slots[s - 1][1].GetInt32())))
                    fails.Add($"{what} slot {s}: creature {g} at {map.SlotPosition(s)} size {map.SlotSize(s)} vs {w} at ({slots[s - 1][0]},{slots[s - 1][1]}) size {slots[s - 1][3]}");
            }
            var wantList = k.GetProperty("list").EnumerateArray().Select(e => e.GetInt32()).ToList();
            var gotList = fight.List.Select(x => all.IndexOf(x)).ToList();
            if (!gotList.SequenceEqual(wantList))
                fails.Add($"{what}: list {string.Join(",", gotList)} vs {string.Join(",", wantList)}");
            if (wantList.Count < all.Count)
                removed++;
            var bodies = k.GetProperty("bodies").EnumerateArray()
                .Select(b => $"{b[4].GetInt32()},{b[5].GetInt32()},{b[6].GetInt32()}").ToList();
            var gotBodies = map.Bodies.Select(b => b is null ? "-" : $"{b.X},{b.Y},{b.Terrain}").ToList();
            if (!gotBodies.SequenceEqual(bodies))
                fails.Add($"{what}: bodies [{string.Join(" ", gotBodies)}] vs [{string.Join(" ", bodies)}]");
            int ci = 0;
            foreach (var a in k.GetProperty("after").EnumerateArray())
            {
                if (wantList.Contains(ci))
                {
                    var w = Load(a);
                    CompareRecord($"{what} creature {ci}", all[ci], w.Record, fails);
                    string Fx(EclCharacter x) => string.Join(" ", x.Effects.Select(e => Convert.ToHexString(e, 0, 5)));
                    if (Fx(w) != Fx(all[ci]))
                        fails.Add($"{what} creature {ci} effects: {Fx(all[ci])} vs {Fx(w)}");
                }
                ci++;
            }
            ci = 0;
            foreach (var cb in k.GetProperty("afterCombat").EnumerateArray())
            {
                if (wantList.Contains(ci))
                {
                    var w = Convert.FromHexString(cb.GetString()!);
                    var rec = fight.Record(all[ci]).Bytes;
                    for (int b = 0; b < CombatRecord.Size; b++)
                        if (w[b] != rec[b])
                            fails.Add($"{what} creature {ci} combat +{b:X2}: {rec[b]:X2} vs {w[b]:X2}");
                }
                ci++;
            }
            var teams = k.GetProperty("teams");
            if (fight.State.TeamCount[0] != teams[0].GetInt32() || fight.State.TeamCount[1] != teams[1].GetInt32())
                fails.Add($"{what}: teams {fight.State.TeamCount[0]}/{fight.State.TeamCount[1]} vs {teams[0]}/{teams[1]}");
            if (fight.State.HostileHpPercent != k.GetProperty("hpPercent").GetInt32())
                fails.Add($"{what}: DS:6E2F {fight.State.HostileHpPercent} vs {k.GetProperty("hpPercent")}");
            var cells = k.GetProperty("cells");
            var got = (fight.State.QuickMagic ? 1 : 0, (int)fight.State.RoundCounter, (int)(byte)fight.State.AttackRoll,
                map.Bodies.Count, memory.Read(EncounterHost.AttackedAllies), memory.Read(EncounterHost.MoraleThreshold));
            var wnt = (cells.GetProperty("6E30").GetInt32(), cells.GetProperty("6DE3").GetInt32(), cells.GetProperty("6822").GetInt32(),
                cells.GetProperty("6715").GetInt32(), k.GetProperty("vm6e33").GetInt32(), k.GetProperty("vm6dc6").GetInt32());
            if (got != wnt)
                fails.Add($"{what}: cells {got} vs {wnt}");
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{what}: RandSeed {TurboPascalRandom.StepsBetween(k.GetProperty("seed").GetUInt32(), k.GetProperty("seedAfter").GetUInt32())} draws in the program, {rng.Draws} here");
            if (fight.Diagnostics.Count > 0)
                fails.Add($"{what}: diagnostics {string.Join("; ", fight.Diagnostics)}");
            n++;
        }
        Assert.True(n >= 200 && outdoors >= 30 && removed >= 5, $"{n} starts, {outdoors} outdoors, {removed} with a creature taken off the list");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }
}
