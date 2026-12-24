using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;

namespace GoldBox.Core.Tests;

/// <summary>
/// Champions of Krynn v1.2's monster AI unit <c>tpov_005b</c> run whole on small fights (tools/scripts/cok_ai_oracle.py
/// <c>--rows</c>, s227 lane A) against <see cref="MonsterAi"/> with <see cref="Fight.Cok"/>: the finish <c>:118e</c>, the
/// key test <c>:1200</c>, the cast test <c>:03b9</c>, the item <c>:04b2</c>, the cast <c>:0613</c>, morale
/// <c>:1316</c>, the weapon <c>:1608</c>, the step <c>:095a</c>, move and attack <c>:0d49</c>, the turn <c>:004b</c>, and
/// the bandage <c>tpov_00e6:31e9</c>. The searches, lines, dice, readying and saves are the program's own; the attack,
/// the cast, the item's power, the walk, the flee and the triggers are scripted on both sides and compared as calls.
/// </summary>
public class CokAiProgramTests
{
    private static readonly string? Path_ = CokOracleTests.Find("ai_rows.json");

    public sealed class RowsTheoryAttribute : TheoryAttribute
    {
        public RowsTheoryAttribute()
        {
            if (Path_ is null || CokData.Dir is null)
                Skip = "needs GOLDBOX_COK_DIR and the private fixture cok/program-v1.2/ai_rows.json";
        }
    }

    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);
    private static readonly Lazy<List<JsonElement>> Cases = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path_!));
        return doc.RootElement.GetProperty("cases").EnumerateArray().Select(e => e.Clone()).ToList();
    });

    private static int Int(JsonElement c, string name) => c.GetProperty(name).GetInt32();
    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();

    /// <summary>Bytes stored as offset (3 hex digits) and value (2), the others <paramref name="fill"/>.</summary>
    private static byte[] Sparse(JsonElement e, int size, byte fill = 0)
    {
        var b = new byte[size];
        Array.Fill(b, fill);
        var v = e.GetString()!;
        for (int i = 0; i < v.Length; i += 5)
            b[Convert.ToInt32(v.Substring(i, 3), 16)] = Convert.ToByte(v.Substring(i + 3, 2), 16);
        return b;
    }

    private sealed class Script(JsonElement c, List<string> log) : IFightSpells, IFightMoves, IFightEffects
    {
        private readonly byte[] _table = Convert.FromHexString(c.GetProperty("table").GetString()!);
        private readonly byte[] _ranges = Convert.FromHexString(c.GetProperty("ranges").GetString()!);
        private readonly Queue<int> _morale = new(Ints(c.GetProperty("script")));

        public IReadOnlyList<int> Castable(Fight fight, EclCharacter caster) => [];
        bool IFightSpells.Cast(Fight fight, EclCharacter caster, int spell, EclCharacter? target, (int X, int Y)? square) => false;
        public (byte Priority, byte Targeted, byte Area) AiInfo(int spell) => (_table[5 * spell], _table[5 * spell + 1], _table[5 * spell + 2]);
        public (byte Save, byte SaveType) AiSaveInfo(int spell) => (_table[5 * spell + 3], _table[5 * spell + 4]);
        public int Range(Fight fight, EclCharacter caster, int spell) => _ranges[spell];
        public bool FindCureTarget(Fight fight, EclCharacter caster) => Int(c, "cure") != 0;
        public bool CastAuto(Fight fight, EclCharacter caster, int spell)
        {
            log.Add($"cast {spell}");
            return Int(c, "took") != 0;
        }
        public bool ContinueCastingAuto(Fight fight, EclCharacter caster)
        {
            log.Add($"cast {fight.Record(caster)[CombatRecord.SpellCast]}");
            return true;
        }
        public void UseItem(Fight fight, EclCharacter caster, byte[] item) =>
            log.Add($"use {caster.Items.FindIndex(i => ReferenceEquals(i, item))}");

        public StepResult Step(Fight fight, EclCharacter who, int direction) => throw new InvalidOperationException("PoR's step");
        public bool Flee(Fight fight, EclCharacter who)
        {
            log.Add("flee");
            return true;
        }
        /// <summary>Our own step (<see cref="FightMoves"/>) with its two parts scripted as the oracle traps them: the free
        /// attacks <c>tpov_0088:0986</c> and the one-square move <c>:077a</c>, each of which may leave the walker out of
        /// play (1) or helpless (2).</summary>
        public void StepCotab(Fight fight, EclCharacter who, int direction)
        {
            log.Add($"face {direction}");
            var rec = fight.Record(who);
            FightMoves.StepCotab(fight, who, () =>
            {
                log.Add("free");
                Down(who, Int(c, "free"));
            }, () =>
            {
                log.Add("walk");
                rec[CombatRecord.Movement] = (byte)Math.Max(0, rec[CombatRecord.Movement] - Int(c, "cost"));
                Down(who, Int(c, "walk"));
            });
        }

        private static void Down(EclCharacter who, int how)
        {
            if (how == 1)
                (who[FightRules.Status], who[FightRules.InPlay]) = (6, 0);
            else if (how == 2 && who.Effects.FirstOrDefault(e => e[0] is not (0x4A or 0x4B)) is { } effect)
                effect[0] = FightRules.HelplessEffects[0];
        }

        public void TerrainCotab(EclCharacter who, FightState fight, bool step) => log.Add("terrain");

        public void Trigger(int trigger, EclCharacter who, FightState fight)
        {
            if (trigger is not (0x0E or 0x11))
                return;
            log.Add($"trigger {trigger}");
            if (trigger == 0x11 && _morale.TryDequeue(out int m) && m >= 0)
                fight.Morale = (byte)m;
        }
        public void Removed(EclCharacter who, byte[] effect) { }
    }

    private static string Entry(JsonElement e) => string.Join(" ", e.EnumerateArray().Select(x => x.ToString()));

    [RowsTheory]
    [InlineData("finish", 1)]
    [InlineData("key", 20)]
    [InlineData("bandage", 20)]
    [InlineData("decide", 40)]
    [InlineData("item", 5)]
    [InlineData("cast", 10)]
    [InlineData("morale", 5)]
    [InlineData("equip", 0)]
    [InlineData("move", 0)]
    [InlineData("attack", 20)]
    [InlineData("turn", 0)]
    public void The_routine_matches_the_program(string kind, int yes)
    {
        int n = 0, answered = 0, hangs = 0;
        var fails = new List<string>();
        foreach (var c in Cases.Value.Where(c => c.GetProperty("kind").GetString() == kind))
        {
            n++;
            void Check(string what, object got, object want)
            {
                if (!Equals(got, want))
                    fails.Add($"case {n} {what}: {got} vs {want}");
            }
            var log = new List<string>();
            var kit = Kit.Value;
            var map = new CombatMap(kit.Tables) { Cok = true };
            Sparse(c.GetProperty("cells"), 1250, 23).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
            var all = c.GetProperty("records").EnumerateArray().Select(r => new EclCharacter(Sparse(r, 0x199), 0x199, CreatureLayout.Cok)).ToList();
            var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
            for (int i = 0; i < all.Count; i++)
            {
                memory.Party.Members.Add(all[i]);
                all[i].Items.AddRange(c.GetProperty("items")[i].EnumerateArray().Select(x => Convert.FromHexString(x.GetString()!)));
                all[i].Effects.AddRange(Ints(c.GetProperty("effects")[i]).Select(id => new byte[] { (byte)id, 0, 0, 0xFF, 0, 0, 0, 0, 0 }));
                var p = Ints(c.GetProperty("places")[i]);
                map.SetSlotCreature(i + 1, all[i]);
                map.SetSlotPosition(i + 1, p[0], p[1]);
                map.SetSlotSize(i + 1, p[2]);
            }
            map.SlotCount = all.Count + 1;
            map.Rebuild();
            memory.Write(MonsterAi.NoItemUseCellCotab, (ushort)Int(c, "noUse"));
            EncounterHost.WriteCell(memory, EncounterHost.MoraleThreshold, (ushort)Int(c, "limit"));
            memory.Position.Facing = (byte)Int(c, "facing");
            var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
            var script = new Script(c, log);
            var f = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(), map, script)
            {
                Cok = true, Program = FightProgram.Cotab, Moves = script, Spells = script,
            };
            memory.Write(f.PartyMoveCell, (ushort)Int(c, "modifier"));
            f.Recalculate = kit.Recalculate!;
            f.CokYeller = Int(c, "yeller") is >= 0 and var y ? all[y] : null;
            for (int i = 0; i < all.Count; i++)
                Sparse(c.GetProperty("combats")[i], 0x20).AsSpan(0, CombatRecord.Size).CopyTo(f.Record(all[i]).Bytes);
            var me = all[0];
            f.Record(me).Other = Int(c, "target") is >= 0 and var t ? all[t] : null;
            var s = f.State;
            s.Current = me;
            (s.TeamCount[0], s.TeamCount[1]) = ((byte)Int(c, "teams", 0), (byte)Int(c, "teams", 1));
            s.QuickMagic = Int(c, "quick") != 0;
            s.HostileHpPercent = (byte)Int(c, "hp");
            f.CokUndeadLoaded = Int(c, "undeadLoaded");
            s.Morale = (byte)Int(c, "morale");
            var keys = new Queue<int>(Ints(c.GetProperty("keys")).Where(k => k != 0));
            int notices = 0;
            var ai = new MonsterAi(kit.AiSteps)
            {
                SpellListAsProgram = true,
                ReadyNotice = (_, _, _) => notices++,
                ReadKey = () => keys.TryDequeue(out int k) ? (byte)k : (byte)0,
                AltX = () => { log.Add("gods"); return false; },
                ItemHandler = (_, _, _) => { },
                CokTurnTarget = (_, _) => Int(c, "undead") != 0,
                CokTurn = (_, _) => log.Add("undead"),
                Message = (_, m) => { if (m == AiMessage.Surrenders) log.Add("out"); },
                StepCounters = ((byte)Int(c, "last"), (byte)Int(c, "blocks")),
            };
            var outcomes = new Queue<int[]>(c.GetProperty("outcomes").EnumerateArray().Select(Ints));
            f.MakeAttackSeam = (_, defender, behind) =>
            {
                log.Add($"attack {all.IndexOf(defender)} {(behind ? 1 : 0)}");
                var o = outcomes.TryDequeue(out var q) ? q : [1, 0];
                if (o[1] != 0)
                    (defender[FightRules.Status], defender[FightRules.InPlay]) = (6, 0);
                return new FightRules.AttackOutcome(true, o[1] != 0, o[0] != 0, 0, 0);
            };
            int? got = null;
            switch (kind)
            {
                case "finish": got = MonsterAi.FinishRound(f, me) ? 1 : 0; break;
                case "key": got = ai.CheckKeystroke(f, me) ? 1 : 0; break;
                case "bandage": got = FightMenu.Bandage(f, Int(c, "flag") != 0) is null ? 0 : 1; break;
                case "decide": got = MonsterAi.DecideCast(f, me, Int(c, "spell"), Int(c, "least")) ? 1 : 0; break;
                case "item": got = ai.UseItem(f, me) ? 1 : 0; break;
                case "cast": got = ai.CastSpell(f, me) ? 1 : 0; break;
                case "morale": got = ai.CheckMorale(f, me) ? 1 : 0; break;
                case "equip": ai.EquipWeapon(f, me); break;
                case "move": ai.MoveStep(f, me); break;
                case "attack": got = ai.MoveAttack(f, me) ? 1 : 0; break;
                case "turn": ai.Turn(f, me); break;
            }
            bool stuck = f.Diagnostics.Any(d => d.Contains("did not end"));
            Check("endless turn", stuck, c.TryGetProperty("hang", out _));
            if (c.TryGetProperty("hang", out _))
            {
                hangs++;
                // The program never leaves this turn; ours ends it (original-bugs.md).
                Check("initiative", (int)f.Record(me).InitiativeValue, 0);
                Check($"notices {notices} once", notices <= 2, true); // the first readying's, and the loop's first
                continue;
            }
            if (got is { } g)
            {
                Check("result", g, Int(c, "result"));
                answered += g;
            }
            var program = c.GetProperty("log").EnumerateArray().ToList();
            bool left = program.Any(e => e[0].GetString() == "out");
            // The attack's fourth word is the ammunition (the seam does not carry it: compared in the archery test).
            var want = program.Where(e => e[0].GetString() is not "gone")
                .Select(e => e[0].GetString() == "attack" ? $"attack {e[1]} {e[2]}" : Entry(e)).ToList();
            Check("calls", string.Join("; ", log), string.Join("; ", want));
            Check("seed", rng.Seed, c.GetProperty("seedAfter").GetUInt32());
            Check("quick magic", s.QuickMagic ? 1 : 0, Int(c, "quickAfter"));
            if (kind != "finish")
                Check("morale", (int)s.Morale, Int(c, "moraleAfter"));
            if (kind is "move" or "attack" or "turn")
                Check("step counters", ai.StepCounters, ((byte)Int(c, "lastAfter"), (byte)Int(c, "blocksAfter")));
            var removed = program.Where(e => e[0].GetString() == "gone").Select(e => e[1].GetInt32()).ToHashSet();
            if (!left) // the drop on surrendering is inside the trapped removal tpov_00db:133c
                Check("effects", string.Join(",", me.Effects.Select(e => (int)e[0])),
                string.Join(",", Ints(c.GetProperty("effectsAfter")).Where(id => !removed.Contains(id))));
            for (int i = 0; i < all.Count; i++)
            {
                // The removal tpov_00db:133c is trapped (its own row): its three writes are checked here, all the rest below.
                bool surrendered = i == 0 && left;
                if (surrendered)
                    Check("surrendered", (me[FightRules.Status], me[FightRules.InPlay], me[FightRules.Hp]), ((byte)4, (byte)0, (byte)0));
                var after = Sparse(c.GetProperty("recordsAfter")[i], 0x199);
                for (int o = 0; o < 0x199; o++)
                    if (all[i][o] != after[o] && !(surrendered && o is (0x188 or 0x189 or 0x197)) && o is not (>= 0x143 and < 0x17B or >= 0xE3 and < 0xE7 or >= 0x17F and < 0x187))
                        Check($"record {i} +{o:X}", all[i][o], after[o]);
                var combat = Sparse(c.GetProperty("combatsAfter")[i], 0x20);
                for (int o = 0; o < CombatRecord.Size; o++)
                    if (o is < 0xA or >= 0xE && o != 9)
                        Check($"combat {i} +{o:X}", f.Record(all[i])[o], combat[o]);
                Check($"readied {i}", string.Join(",", all[i].Items.Select(x => (int)x[0x34])),
                    string.Join(",", Ints(c.GetProperty("readied")[i])));
            }
            Check("target", f.Record(me).Other is { } other ? all.IndexOf(other) : -1, Int(c, "targetAfter"));
        }
        Assert.True(fails.Count == 0, $"{fails.Count} differ in {fails.Select(x => x.Split(' ')[1]).Distinct().Count()} of {n}:\n" + string.Join("\n", fails.Take(12)));
        Assert.True(n >= 200 && answered >= yes, $"{n} cases, {answered} answered 1");
        Assert.True(kind != "turn" || hangs > 0, "no endless turn among the cases");
    }

    private static int Int(JsonElement c, string name, int index) => c.GetProperty(name)[index].GetInt32();
}
