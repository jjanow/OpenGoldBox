using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// The fight's top level and its small units against the program itself (combat-menu.md): fixtures made by running the v1.3
/// routines under emulation (<c>tools/scripts/por_fight_oracle.py</c>, private fixture <c>program-v1.3/fight.json</c>).
/// The fight 0x9881 with the turn 0x99FD and the end of round 0xA087 (the controllers 0xABCF / 0x9B21 scripted), Quick
/// 0xAA32, the dying check 0xA806, the to-hit 0x2BB39 and the camp's target pick 0x27AA9.
/// </summary>
public class FightProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "fight.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/fight.json";
            else if (!PorData.Present)
                Skip = PorData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<BaseItemTable> Items =
        new(() => new BaseItemTable(Convert.FromHexString(Root.Value.GetProperty("items_5582").GetString()!)));
    private static readonly Lazy<CombatTables> Tables = new(() => PorCombatTables.Open(PorData.Open())!);

    /// <summary>Record bytes the program keeps pointers in (effects, items, slots, list link, combat record).</summary>
    private static bool PointerByte(int b) => b is >= 0x7F and < 0x83 or >= 0xC8 and < 0x10C;

    private static EclCharacter Load(JsonElement c)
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

    private static string EffectsOf(EclCharacter x) => string.Join(" ", x.Effects.Select(e => Convert.ToHexString(e, 0, 5)));

    private static void CompareCreatures(string what, List<EclCharacter> list, JsonElement after, List<string> fails)
    {
        int ci = 0;
        foreach (var a in after.EnumerateArray())
        {
            var c = list[ci];
            var want = Load(a);
            for (int b = 0; b < EclCharacter.RecordSize; b++)
                if (!PointerByte(b) && want[b] != c[b])
                    fails.Add($"{what} creature {ci} +{b:X2}: {c[b]} vs {want[b]}");
            if (EffectsOf(want) != EffectsOf(c))
                fails.Add($"{what} creature {ci} effects: {EffectsOf(c)} vs {EffectsOf(want)}");
            ci++;
        }
    }

    /// <summary>The effect engine with every trigger class logged (0x2B1E4's entry), the rest passed through.</summary>
    private sealed class LoggedEffects(EffectHandlers inner, List<string> log, List<EclCharacter> list) : IFightEffects
    {
        public void Trigger(int trigger, EclCharacter c, FightState fight)
        {
            log.Add($"trigger {trigger} {list.IndexOf(c)}");
            inner.Trigger(trigger, c, fight);
        }

        public void Removed(EclCharacter c, byte[] effect) => inner.Removed(c, effect);
        public void Terrain(EclCharacter c, FightState fight) => inner.Terrain(c, fight);
    }

    /// <summary>The AI 0xABCF and the menu 0x9B21 as the oracle's traps: each turn replays the logged action.</summary>
    private sealed class ScriptedController(Queue<JsonElement> actions, Queue<int> answers, List<string> log,
        List<EclCharacter> list, string what, List<string> fails) : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto)
        {
            int i = list.IndexOf(creature);
            string kind = auto ? "ai" : "menu";
            if (actions.Count == 0)
            {
                fails.Add($"{what}: a turn of creature {i} ({kind}) the program did not give");
                fight.EndActions(creature);
                return;
            }
            var a = actions.Dequeue();
            string act = a[2].GetString()!;
            log.Add($"{kind} {i} {act}");
            var rec = fight.Record(creature);
            if (a[3].ValueKind == JsonValueKind.Number)
            {
                var t = list[a[3].GetInt32()];
                t[FightRules.InPlay] = 0;
                if (act == "kill")
                    t[FightRules.Status] = a.GetArrayLength() > 4 ? (byte)a[4].GetInt32() : (byte)6;
                else
                {
                    t[FightRules.Status] = 5;
                    t[FightRules.Hp] = 0;
                }
            }
            switch (act)
            {
                case "delay":
                    fight.Delay(creature);
                    break;
                case "alt20":
                    rec.InitiativeValue = 20;
                    break;
                case "guard":
                    rec.InitiativeValue = 0;
                    rec[CombatRecord.Guarding] = 1;
                    break;
                default:
                    rec.InitiativeValue = 0;
                    break;
            }
        }

        public bool ContinueBattle()
        {
            int a = answers.Count > 0 ? answers.Dequeue() : 'N';
            log.Add($"continue {a}");
            return a == 'Y';
        }
    }

    [OracleFact]
    public void The_fight_matches_0x9881_with_its_turns_and_round_ends()
    {
        var fails = new List<string>();
        int n = 0, rounds = 0;
        foreach (var k in Root.Value.GetProperty("fight").EnumerateArray())
        {
            string what = $"fight {n}";
            var list = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.AddRange(list);
            var log = new List<string>();
            var fx = new EffectHandlers(rng.Next);
            var map = new CombatMap(Tables.Value);
            Array.Fill(map.Arena.Bytes, (byte)23, CombatArena.HeaderSize, 1250);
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
            var progLog = k.GetProperty("log").EnumerateArray().ToList();
            var actions = new Queue<JsonElement>(progLog.Where(e => e[0].GetString() is "ai" or "menu"));
            var answers = new Queue<int>(progLog.Where(e => e[0].GetString() == "continue").Select(e => e[1].GetInt32()));
            var controller = new ScriptedController(actions, answers, log, list, what, fails);
            var fight = new Fight(memory, new EncounterState(), Items.Value, rng.Next, controller, map,
                new LoggedEffects(fx, log, list));
            fx.Attach(fight);
            fx.InCombat = true; // DS:49F3 = 5 (0x9887)
            void Recalc(EclCharacter c) => log.Add($"recalc {list.IndexOf(c)}");
            fx.Recalculate = Recalc;
            fight.Recalculate = Recalc;
            fight.TurnStarted = c => log.Add($"view {list.IndexOf(c)}");
            fight.MinutePassed = () => log.Add("clock 1 1");
            fight.PartyMemberDying = () => log.Add("dying");
            fight.NoContinueQuestion = k.GetProperty("noQuestion").GetInt32() != 0;
            int ci = 0;
            foreach (var cb in k.GetProperty("combat").EnumerateArray())
                Convert.FromHexString(cb.GetString()!).CopyTo(fight.Record(list[ci++]).Bytes, 0);
            fight.State.RoundCounter = (byte)k.GetProperty("roundCounter").GetInt32();
            memory.Write(FightRules.SurpriseCell, (ushort)k.GetProperty("surprise").GetInt32());
            memory.Write(FightRules.PartyMoveCell, (ushort)k.GetProperty("partyMove").GetInt32());

            int got = fight.Run(200);
            rounds += got;

            // The program's log, without the fight start / end markers (0xE402 and 0x9807 are the caller's here), and
            // the view 0x319D2 / START 0x1758 pair in Core's order (the view draws only, the recalculation draws nothing).
            var want = new List<string>();
            foreach (var e in progLog)
            {
                string tag = e[0].GetString()!;
                switch (tag)
                {
                    case "fightStart" or "fightEnd":
                        break;
                    case "ai" or "menu":
                        want.Add($"{tag} {e[1].GetInt32()} {e[2].GetString()}");
                        break;
                    case "dying":
                        want.Add("dying");
                        break;
                    default:
                        want.Add(string.Join(" ", e.EnumerateArray().Select(v => v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText())));
                        break;
                }
            }
            for (int i = 0; i + 1 < want.Count; i++)
                if (want[i].StartsWith("view ") && want[i + 1].StartsWith("recalc "))
                    (want[i], want[i + 1]) = (want[i + 1], want[i]);
            if (!log.SequenceEqual(want))
            {
                int at = 0;
                while (at < log.Count && at < want.Count && log[at] == want[at])
                    at++;
                fails.Add($"{what}: log differs at {at}: here [{string.Join(", ", log.Skip(at).Take(6))}] vs program [{string.Join(", ", want.Skip(at).Take(6))}]");
                n++;
                continue;
            }
            if (got != k.GetProperty("rounds").GetInt32())
                fails.Add($"{what}: {got} rounds vs {k.GetProperty("rounds").GetInt32()}");
            CompareCreatures(what, list, k.GetProperty("after"), fails);
            ci = 0;
            foreach (var cb in k.GetProperty("afterCombat").EnumerateArray())
            {
                var w = Convert.FromHexString(cb.GetString()!);
                var g = fight.Record(list[ci]).Bytes;
                for (int b = 0; b < CombatRecord.Size; b++)
                    if (b is < 0x0A or > 0x0D && w[b] != g[b])
                        fails.Add($"{what} creature {ci} combat +{b:X2}: {g[b]:X2} vs {w[b]:X2}");
                ci++;
            }
            if (fight.State.RoundCounter != k.GetProperty("roundCounterAfter").GetInt32())
                fails.Add($"{what}: DS:6DE3 {fight.State.RoundCounter} vs {k.GetProperty("roundCounterAfter").GetInt32()}");
            var teams = k.GetProperty("teams");
            if (fight.State.TeamCount[0] != teams[0].GetInt32() || fight.State.TeamCount[1] != teams[1].GetInt32())
                fails.Add($"{what}: teams {fight.State.TeamCount[0]}/{fight.State.TeamCount[1]} vs {teams[0]}/{teams[1]}");
            if (fight.State.HostileHpPercent != k.GetProperty("hpPercent").GetInt32() && got > 0)
                fails.Add($"{what}: DS:6E2F {fight.State.HostileHpPercent} vs {k.GetProperty("hpPercent").GetInt32()}");
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{what}: RandSeed {TurboPascalRandom.StepsBetween(k.GetProperty("seed").GetUInt32(), k.GetProperty("seedAfter").GetUInt32())} draws in the program, {rng.Draws} here");
            if (actions.Count > 0)
                fails.Add($"{what}: {actions.Count} program turns not taken here");
            if (fight.Diagnostics.Count > 0)
                fails.Add($"{what}: diagnostics {string.Join("; ", fight.Diagnostics)}");
            n++;
        }
        Assert.True(n >= 100 && rounds >= 200, $"{n} fights, {rounds} rounds");
        Assert.True(fails.Count == 0, $"{fails.Count} differences:\n" + string.Join("\n", fails.Take(40)));
    }

    private static List<EclCharacter> List(JsonElement k) => k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();

    private static Fight PlainFight(List<EclCharacter> list, TurboPascalRandom rng, out EffectHandlers fx)
    {
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange(list);
        fx = new EffectHandlers(rng.Next) { Recalculate = _ => { } };
        var fight = new Fight(memory, new EncounterState(), Items.Value, rng.Next, new EndActionsController(), new GridGeometry(), fx);
        fx.Attach(fight);
        return fight;
    }

    [OracleFact]
    public void Quick_matches_0xAA32()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("quick").EnumerateArray())
        {
            var list = List(k);
            var fight = PlainFight(list, new TurboPascalRandom(1), out _);
            var o = k.GetProperty("other");
            fight.Record(list[0]).Other = o.ValueKind == JsonValueKind.Null ? null : list[o.GetInt32()];
            FightMenu.MakeQuick(fight, list[0]);
            var want = Convert.FromHexString(k.GetProperty("after").GetString()!);
            for (int b = 0; b < EclCharacter.RecordSize; b++)
                if (!PointerByte(b) && want[b] != list[0][b])
                    fails.Add($"quick {n} +{b:X2}");
            var wo = k.GetProperty("otherAfter");
            int got = fight.Record(list[0]).Other is { } x ? list.IndexOf(x) : -1;
            if (got != (wo.ValueKind == JsonValueKind.Null ? -1 : wo.GetInt32()))
                fails.Add($"quick {n}: +0A creature {got} vs {wo}");
            n++;
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void The_dying_check_matches_0xA806()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("bandage").EnumerateArray())
        {
            var list = List(k);
            var fight = PlainFight(list, new TurboPascalRandom(1), out _);
            int ci = 0;
            foreach (var cb in k.GetProperty("combat").EnumerateArray())
                Convert.FromHexString(cb.GetString()!).CopyTo(fight.Record(list[ci++]).Bytes, 0);
            bool flag = k.GetProperty("flag").GetInt32() != 0;
            var first = FightMenu.Bandage(fight, flag);
            int result = first is null ? 0 : 1;
            int messages = flag && first is not null ? 1 : 0; // 0xA888: START 0x16EC for the bandaged one
            if (result != k.GetProperty("result").GetInt32() || messages != k.GetProperty("log").GetArrayLength())
                fails.Add($"bandage {n}: result {result} / {messages} messages vs {k.GetProperty("result")} / {k.GetProperty("log").GetArrayLength()}");
            ci = 0;
            foreach (var a in k.GetProperty("after").EnumerateArray())
            {
                var w = Convert.FromHexString(a.GetString()!);
                for (int b = 0; b < EclCharacter.RecordSize; b++)
                    if (!PointerByte(b) && w[b] != list[ci][b])
                        fails.Add($"bandage {n} creature {ci} +{b:X2}");
                ci++;
            }
            ci = 0;
            foreach (var cb in k.GetProperty("afterCombat").EnumerateArray())
            {
                var w = Convert.FromHexString(cb.GetString()!);
                var g = fight.Record(list[ci]).Bytes;
                for (int b = 0; b < CombatRecord.Size; b++)
                    if (b is < 0x0A or > 0x0D && w[b] != g[b])
                        fails.Add($"bandage {n} creature {ci} combat +{b:X2}");
                ci++;
            }
            n++;
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void The_to_hit_matches_0x2BB39()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("hits").EnumerateArray())
        {
            var list = List(k);
            var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
            var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
            memory.Party.Members.AddRange(list);
            var rules = new EclPartyRules(memory, x => rng.Next((ushort)x));
            var fx = new EffectHandlers(rng.Next) { Recalculate = _ => { } };
            fx.AttachTo(rules);
            bool hit = rules.Hits(list[0], k.GetProperty("bonus").GetInt32());
            string what = $"hits {n}";
            if ((hit ? 1 : 0) != k.GetProperty("result").GetInt32())
                fails.Add($"{what}: {hit} vs {k.GetProperty("result")}");
            CompareCreatures(what, list, k.GetProperty("after"), fails);
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"{what}: RandSeed {TurboPascalRandom.StepsBetween(k.GetProperty("seed").GetUInt32(), k.GetProperty("seedAfter").GetUInt32())} draws in the program, {rng.Draws} here");
            n++;
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    [OracleFact]
    public void The_camp_target_pick_matches_0x27AA9()
    {
        var program = PorProgram.Open(PorData.Open())!;
        var table = PorSpellData.Spells(program)!;
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("campPick").EnumerateArray())
        {
            var list = Enumerable.Range(0, k.GetProperty("size").GetInt32()).Select(_ => new EclCharacter(new byte[EclCharacter.RecordSize])).ToList();
            var party = new EclParty { CurrentIndex = k.GetProperty("current").GetInt32() };
            party.Members.AddRange(list);
            var fx = new EffectHandlers(_ => 0);
            var cast = new CampCast(new FightSpells(table, fx, _ => 0), party);
            var rem = k.GetProperty("remembered");
            cast.Remembered = rem.ValueKind == JsonValueKind.Null ? null : list[rem.GetInt32()];
            var ans = k.GetProperty("answer");
            int asked = -2;
            bool done = cast.Pick(k.GetProperty("spell").GetInt32(), list[k.GetProperty("current").GetInt32()], r =>
            {
                asked = r is null ? -1 : list.IndexOf(r);
                return ans.ValueKind == JsonValueKind.Null ? null : list[ans.GetInt32()];
            });
            var wantAsked = k.GetProperty("asked");
            int wa = wantAsked.ValueKind == JsonValueKind.Null ? -2 : wantAsked.GetInt32();
            var targets = cast.Spells.Targets.Select(t => t is null ? -1 : list.IndexOf(t)).ToList();
            var wt = k.GetProperty("targets").EnumerateArray().Select(t => t.GetInt32()).ToList();
            var wr = k.GetProperty("rememberedAfter");
            int gr = cast.Remembered is { } x ? list.IndexOf(x) : -1;
            if ((done ? 1 : 0) != k.GetProperty("done").GetInt32() || asked != wa || !targets.SequenceEqual(wt) ||
                targets.Count != k.GetProperty("count").GetInt32() || gr != (wr.ValueKind == JsonValueKind.Null ? -1 : wr.GetInt32()))
                fails.Add($"pick {n} spell {k.GetProperty("spell")}: done {done}, asked {asked}, targets [{string.Join(",", targets)}], DS:6DB5 {gr} vs {k.GetProperty("done")}, {wa}, [{string.Join(",", wt)}] of {k.GetProperty("count")}, {wr}");
            n++;
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(20)));
    }

    /// <summary>The menu routine 0x2CC8C as the oracle scripted it: each call takes the next logged (line, key, speed).</summary>
    private sealed class LoggedChooser(Queue<JsonElement> calls, string what, List<string> fails) : IFightMenuChooser
    {
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries) => FightCommand.End;
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => MoveInput.Escape;
        public AimKey ChooseAim(FightMenu menu, AimView view) => default;
        public bool ConfirmFlee(FightMenu menu) => false;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => false;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;

        private (string Letters, int Key, int Speed) Next(string entries)
        {
            if (calls.Count == 0)
            {
                fails.Add($"{what}: a menu the program did not show ({entries})");
                return ("", 'E', 0);
            }
            var c = calls.Dequeue();
            string letters = string.Concat(c[0].GetString()!.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => char.IsLetter(w[0])).Select(w => char.ToUpperInvariant(w[0])));
            return (letters, c[1].GetInt32(), c[2].GetInt32());
        }

        /// <summary>The program's Done menu 0xA64C read (its words off the shell's line, ProgramFightLine.Done); the key
        /// as the shell's command, null for Exit.</summary>
        public FightCommand? NextDone(IReadOnlyList<FightCommand> entries)
        {
            string mine = string.Concat(ProgramFightLine.Done(entries).Select(w => w[0]));
            var (letters, key, _) = Next(mine);
            if (letters != mine)
                fails.Add($"{what}: Done line {letters} vs entries {mine}");
            return ProgramFightLine.DoneKey(key);
        }

        public SpeedCommand ChooseSpeed(FightMenu menu, byte speed, IReadOnlyList<SpeedCommand> entries)
        {
            string mine = string.Concat(entries.Select(e => e.ToString()[0]));
            var (letters, key, shown) = Next(mine);
            if (!letters.EndsWith(mine) || shown != speed)
                fails.Add($"{what}: Speed line {letters} at {shown} vs entries {mine} at {speed}");
            return entries.FirstOrDefault(e => e.ToString()[0] == key, SpeedCommand.Exit);
        }
    }

    [OracleFact]
    public void The_Done_words_and_Speed_match_0xA64C_and_0xA8FD()
    {
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("done").EnumerateArray())
        {
            string what = $"done {n++}";
            var list = List(k);
            var fight = PlainFight(list, new TurboPascalRandom(1), out _);
            int ci = 0;
            foreach (var cb in k.GetProperty("combat").EnumerateArray())
                Convert.FromHexString(cb.GetString()!).CopyTo(fight.Record(list[ci++]).Bytes, 0);
            var calls = new Queue<JsonElement>(k.GetProperty("log").EnumerateArray());
            var chooser = new LoggedChooser(calls, what, fails);
            var menu = new FightMenu(fight, list[0], chooser)
            {
                GameSpeed = (byte)k.GetProperty("speed").GetInt32(),
            };
            // the program's Done menu on the shell's line: each word it chose is that word on the line, until a word
            // ends the turn or Exit (nothing on the line)
            bool done = false;
            while (!done && chooser.NextDone(menu.Entries()) is { } cmd)
                done = menu.Perform(cmd);
            if ((done ? 1 : 0) != k.GetProperty("done").GetInt32() || menu.GameSpeed != k.GetProperty("speedAfter").GetInt32())
                fails.Add($"{what}: done {done}, speed {menu.GameSpeed} vs {k.GetProperty("done")}, {k.GetProperty("speedAfter")}");
            if (calls.Count > 0)
                fails.Add($"{what}: {calls.Count} program menus not shown here");
            ci = 0;
            foreach (var a in k.GetProperty("after").EnumerateArray())
            {
                var w = Convert.FromHexString(a.GetString()!);
                for (int b = 0; b < EclCharacter.RecordSize; b++)
                    if (!PointerByte(b) && w[b] != list[ci][b])
                        fails.Add($"{what} creature {ci} +{b:X2}");
                ci++;
            }
            ci = 0;
            foreach (var cb in k.GetProperty("afterCombat").EnumerateArray())
            {
                var w = Convert.FromHexString(cb.GetString()!);
                var g = fight.Record(list[ci]).Bytes;
                for (int b = 0; b < CombatRecord.Size; b++)
                    if (b is < 0x0A or > 0x0D && w[b] != g[b])
                        fails.Add($"{what} creature {ci} combat +{b:X2}: {g[b]:X2} vs {w[b]:X2}");
                ci++;
            }
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(30)));
    }

    /// <summary>0x9B21's main menu 0x9E6D as the oracle scripted it, and its traps on the sub-routines and the AI.</summary>
    private sealed class MenuScript(Queue<JsonElement> log, string what, List<string> fails) : IFightMenuChooser, IFightController
    {
        public FightCommand Choose(FightMenu menu, IReadOnlyList<FightCommand> entries)
        {
            // the program's line (Move View Aim Use Cast Turn Quick Done) read off the shell's
            string mine = string.Concat(ProgramFightLine.Main(entries).Select(w => w[0]));
            string line = "";
            while (log.Count > 0 && log.Peek()[0].GetString() == "menu")
                line = log.Dequeue()[1].GetString()!;
            if (log.Count == 0 || log.Peek()[0].GetString() != "key")
            {
                fails.Add($"{what}: the menu asked here, the program went on ({mine})");
                return FightCommand.Quick;
            }
            int key = log.Dequeue()[1].GetInt32();
            string letters = string.Concat(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(w => char.IsLetter(w[0])).Select(w => char.ToUpperInvariant(w[0])));
            if (letters != mine)
                fails.Add($"{what}: menu line {letters} vs entries {mine}");
            return key switch
            {
                0x32 => FightCommand.ToggleQuickMagic,
                0x20 => FightCommand.PartyToManual,
                0x10 => FightCommand.AllQuick,
                // the program's Done (its sub-routine 0xA64C, trapped) stands for the Done words on the shell's line: End
                'D' => FightCommand.End,
                _ => entries.FirstOrDefault(e => e.ToString()[0] == key && e < FightCommand.Fire, (FightCommand)(-1)),
            };
        }

        public string Expect(string tag)
        {
            if (log.Count == 0)
            {
                fails.Add($"{what}: {tag} here, nothing more in the program");
                return "";
            }
            var e = log.Dequeue();
            string got = e[0].GetString() + " " + e[1].GetString();
            if (got != tag)
                fails.Add($"{what}: {tag} here vs {got} in the program");
            return e.GetArrayLength() > 2 ? e[2].GetRawText() : "";
        }

        public bool Sub(FightCommand cmd)
        {
            if (cmd == FightCommand.Turn)
            {
                Expect("call turn");
                return true;
            }
            return Expect("sub " + (cmd == FightCommand.End ? "done" : cmd.ToString().ToLowerInvariant())) == "1";
        }

        public void Act(Fight fight, EclCharacter creature, bool auto) => Expect("call ai");
        public MoveInput ChooseMove(FightMenu menu, int movementLeft) => MoveInput.Escape;
        public AimKey ChooseAim(FightMenu menu, AimView view) => default;
        public bool ConfirmFlee(FightMenu menu) => false;
        public bool ConfirmAttackAlly(FightMenu menu, EclCharacter ally) => false;
        public int? ChooseSpell(FightMenu menu, IReadOnlyList<int> castable) => null;
    }

    [OracleFact]
    public void The_player_menu_matches_0x9B21_and_0x9E6D()
    {
        using var asProgram = PorKnights.AsProgram();
        var fails = new List<string>();
        int n = 0;
        foreach (var k in Root.Value.GetProperty("menu").EnumerateArray())
        {
            string what = $"menu {n++}";
            var list = List(k);
            var fight = PlainFight(list, new TurboPascalRandom(1), out _);
            int ci = 0;
            foreach (var cb in k.GetProperty("combat").EnumerateArray())
                Convert.FromHexString(cb.GetString()!).CopyTo(fight.Record(list[ci++]).Bytes, 0);
            fight.Memory.Write(FightMenu.NoMagicCell, (ushort)k.GetProperty("noMagic").GetInt32());
            fight.State.QuickMagic = k.GetProperty("quickMagic").GetInt32() != 0;
            // The program's redraw START 0x3728 after View / Use is drawing: left out of the log.
            var log = new Queue<JsonElement>(k.GetProperty("log").EnumerateArray()
                .Where(e => !(e[0].GetString() == "call" && e[1].GetString() == "redraw")));
            var script = new MenuScript(log, what, fails);
            var menu = new FightMenu(fight, list[0], script, script) { SubRoutine = script.Sub };
            menu.Run();
            if (log.Count > 0)
                fails.Add($"{what}: {log.Count} program steps left ({log.Peek()})");
            if ((fight.State.QuickMagic ? 1 : 0) != k.GetProperty("quickMagicAfter").GetInt32())
                fails.Add($"{what}: DS:6E30 {fight.State.QuickMagic}");
            ci = 0;
            foreach (var a in k.GetProperty("after").EnumerateArray())
            {
                var w = Convert.FromHexString(a.GetString()!);
                for (int b = 0; b < EclCharacter.RecordSize; b++)
                    if (!PointerByte(b) && w[b] != list[ci][b])
                        fails.Add($"{what} creature {ci} +{b:X2}: {list[ci][b]} vs {w[b]}");
                ci++;
            }
            ci = 0;
            foreach (var cb in k.GetProperty("afterCombat").EnumerateArray())
            {
                var w = Convert.FromHexString(cb.GetString()!);
                var g = fight.Record(list[ci]).Bytes;
                for (int b = 0; b < CombatRecord.Size; b++)
                    if (b is < 0x0A or > 0x0D && w[b] != g[b])
                        fails.Add($"{what} creature {ci} combat +{b:X2}: {g[b]:X2} vs {w[b]:X2}");
                ci++;
            }
        }
        Assert.True(n >= 100);
        Assert.True(fails.Count == 0, string.Join("\n", fails.Take(30)));
    }
}
