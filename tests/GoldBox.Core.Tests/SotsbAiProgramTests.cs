using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's fight AI, turn menu line and item handler against the program itself: the private fixture
/// <c>sotsb/program-v1.30/ai.json</c> (<c>tools/scripts/sotsb_ai_oracle.py</c>, docs/re/sotsb-party.md §8) holds made-up
/// records run under emulation through the AI's cast <c>tpov_0090:0544</c>, the weapon worth <c>:1439</c>, morale
/// <c>:12ac</c>, the item handler <c>tpov_0100:1a23</c>, Ready <c>:1c0f</c> and the menu line <c>tpov_0089:0d63</c>, with
/// the calls out trapped. The port on a SotSB fight (<see cref="Fight.Sotsb"/>) with the kit from the folder's rules must
/// give the same results, bytes and RandSeed.
/// </summary>
public class SotsbAiProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "ai.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (!SotsbData.Present)
                Skip = SotsbData.SkipReason;
            else if (File_ is null)
                Skip = "needs the private fixture sotsb/program-v1.30/ai.json";
        }
    }

    private static readonly Lazy<FightKit> Kit = new(() =>
    {
        var dir = new SotsbGameDirectory(SotsbData.Dir!);
        return SotsbFight.Kit(dir.RulesTables()!, dir.ItemTypes()!)!;
    });

    private static readonly Lazy<JsonElement> Root = new(() =>
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        return doc.RootElement.Clone();
    });

    private static IEnumerable<JsonElement> Of(string kind) =>
        Root.Value.GetProperty("cases").EnumerateArray().Where(c => c.GetProperty("kind").GetString() == kind);

    private static byte[] Hex(JsonElement e) => Convert.FromHexString(e.GetString()!);

    private static string Lower(ReadOnlySpan<byte> b) => Convert.ToHexString(b).ToLowerInvariant();

    private sealed class Case
    {
        public required Fight Fight;
        public required List<EclCharacter> All;
        public required TurboPascalRandom Rng;
        public required EclMemory Memory;
    }

    private static Case Build(JsonElement k, IFightSpells? spells = null, BaseItemTable? items = null)
    {
        var kit = Kit.Value;
        var all = k.GetProperty("records").EnumerateArray()
            .Select(r => new EclCharacter(Hex(r), EclCharacter.SotsbRecordSize, CreatureLayout.Sotsb)).ToList();
        var memory = new EclMemory(profile: EclProfiles.Sotsb13) { Party = new EclParty() };
        memory.Party.Members.AddRange(all);
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var fight = new Fight(memory, new EncounterState(), items ?? kit.Items, rng.Next, new EndActionsController(),
            new CombatMap(kit.Tables))
        {
            Program = FightProgram.Cotab,
            Sotsb = true,
        };
        if (spells is not null)
            fight.Spells = spells;
        var combats = k.GetProperty("combats").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
        {
            var cb = Hex(combats[i]);
            cb.AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(all[i]).Bytes);
            fight.Record(all[i])[CombatRecord.SotsbMayCast] = cb[CombatRecord.SotsbMayCast];
        }
        if (k.TryGetProperty("effects", out var effs))
            foreach (var id in effs.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number)) // "ability": whole nodes
                all[0].Effects.Add([(byte)id.GetInt32(), 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        fight.State.Current = all[0];
        return new Case { Fight = fight, All = all, Rng = rng, Memory = memory };
    }

    private static void Check(List<string> fails, int n, string what, object got, object want)
    {
        if (!Equals(got, want))
            fails.Add($"case {n} {what}: {got} vs {want}");
    }

    private static void Done(List<string> fails, int n, int min)
    {
        Assert.True(n >= min, $"only {n} cases");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }

    private static List<JsonElement> Log(JsonElement c) => c.GetProperty("log").EnumerateArray().ToList();

    private static string RecordAfter(JsonElement c, int i, string field = "recordsAfter") =>
        c.GetProperty(field).TryGetProperty(i.ToString(), out var a) ? a.GetString()!
            : c.GetProperty(field == "recordsAfter" ? "records" : "combats")[i].GetString()!;

    /// <summary>The spell table's AI bytes; a should-cast or cast logged and scripted.</summary>
    private sealed class Spells(IReadOnlySet<int>? accept = null, bool castResult = false) : IFightSpells
    {
        public List<int> Asked { get; } = [];
        public int Cast { get; private set; }
        public IReadOnlyList<int> Castable(Fight fight, EclCharacter caster) => [];
        bool IFightSpells.Cast(Fight fight, EclCharacter caster, int spell, EclCharacter? target, (int X, int Y)? square) => false;
        public (byte Priority, byte Targeted, byte Area) AiInfo(int spell)
        {
            Asked.Add(spell);
            return accept is not null && accept.Contains(spell) ? ((byte)7, (byte)0, (byte)0) : ((byte)0, (byte)0, (byte)0);
        }
        public bool CastAuto(Fight fight, EclCharacter caster, int spell)
        {
            Cast = spell;
            return castResult;
        }
    }

    [OracleFact]
    public void Spell_choice_matches_tpov_0090_0544()
    {
        int n = 0, cast = 0, cleared = 0;
        var fails = new List<string>();
        foreach (var c in Of("cast"))
        {
            var accept = c.GetProperty("accept").EnumerateArray().Select(e => e.GetInt32()).ToHashSet();
            var spells = new Spells(accept, c.GetProperty("castResult").GetInt32() != 0);
            var k = Build(c, spells);
            var teams = c.GetProperty("teams");
            k.Fight.State.TeamCount[0] = (byte)teams[0].GetInt32();
            k.Fight.State.TeamCount[1] = (byte)teams[1].GetInt32();
            k.Fight.State.QuickMagic = c.GetProperty("quick").GetInt32() != 0;
            bool r = new MonsterAi(Kit.Value.AiSteps).CastSpell(k.Fight, k.All[0]);
            var log = Log(c);
            var asked = log.Where(e => e[0].GetString() == "should").Select(e => e[1].GetInt32());
            int want = log.Where(e => e[0].GetString() == "cast").Select(e => e[1].GetInt32()).FirstOrDefault();
            Check(fails, n, "asked", string.Join(",", spells.Asked), string.Join(",", asked));
            Check(fails, n, "result/cast/seed", (r ? 1 : 0, spells.Cast, k.Rng.Seed),
                (c.GetProperty("result").GetInt32(), want, c.GetProperty("seedAfter").GetUInt32()));
            string combatWant = RecordAfter(c, 0, "combatsAfter");
            var rec = k.Fight.Record(k.All[0]);
            Check(fails, n, "combat", Lower([.. rec.Bytes, rec.Sotsb16]), combatWant);
            cast += want > 0 ? 1 : 0;
            cleared += c.GetProperty("combatsAfter").TryGetProperty("0", out _) ? 1 : 0;
            n++;
        }
        Assert.True(cast > 20 && cleared > 5, $"cast {cast}, cleared {cleared}");
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Weapon_worth_matches_tpov_0090_1439()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Of("worth"))
        {
            var item = Hex(c.GetProperty("item"));
            var entry = Hex(c.GetProperty("entry"));
            var items = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]).WithSotsbTypes();
            for (int b = 0; b < 16; b++)
                items.Set(item[0x2E], b, entry[b]);
            var k = Build(c, items: items);
            var w = MonsterAi.WeaponPriority(items, k.All[0], item, null, k.All[0][CreatureField.HandsUsed]);
            Check(fails, n, "worth", (int)w, c.GetProperty("result").GetInt32());
            n++;
        }
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Morale_matches_tpov_0090_12ac()
    {
        int n = 0, flee = 0, surrender = 0;
        var fails = new List<string>();
        foreach (var c in Of("morale"))
        {
            var k = Build(c);
            EncounterHost.WriteCell(k.Memory, MonsterAi.MoraleThresholdCell, (ushort)c.GetProperty("threshold").GetInt32());
            k.Memory.Write(FightRules.CotabPartyMoveCell, (ushort)c.GetProperty("partyMove").GetInt32());
            k.Fight.State.HostileHpPercent = (byte)c.GetProperty("hpPercent").GetInt32();
            var said = new List<string>();
            var ai = new MonsterAi(Kit.Value.AiSteps)
            {
                Message = (_, m) => said.Add(m == AiMessage.Surrenders ? "surrender" : m == AiMessage.ForcedToFlee ? "message" : m.ToString()),
            };
            bool done = ai.CheckMorale(k.Fight, k.All[0]);
            var want = Log(c).Select(e => e[0].GetString()).Where(s => s != "end").ToList();
            Check(fails, n, "said", string.Join(",", said), string.Join(",", want));
            byte fleeing = k.Fight.Record(k.All[0])[0x14];
            byte wantFleeing = Hex(c.GetProperty("combatsAfter").TryGetProperty("0", out var ca) ? ca : c.GetProperty("combats")[0])[0x14];
            Check(fails, n, "done/fleeing/seed", (done ? 1 : 0, fleeing, k.Rng.Seed),
                (c.GetProperty("result").GetInt32(), wantFleeing, c.GetProperty("seedAfter").GetUInt32()));
            flee += wantFleeing;
            surrender += want.Contains("surrender") ? 1 : 0;
            n++;
        }
        Assert.True(flee > 5 && surrender > 3, $"flee {flee}, surrender {surrender}");
        Done(fails, n, 200);
    }

    private sealed class Calls : ISotsbItemCalls
    {
        public List<string> Log { get; } = [];
        public void ItemEffect(EclCharacter c, byte[] item, bool removed) => Log.Add($"effect {(removed ? 1 : 0)} {item[0x3D]}");
        public void AbilityRecalc(int which, EclCharacter c) => Log.Add($"ability {which}");
        public void RemoveEffect(EclCharacter c, byte id) => Log.Add($"remove {id}");
    }

    [OracleFact]
    public void Item_handler_matches_tpov_0100_1a23()
    {
        int n = 0, rebuilt = 0;
        var fails = new List<string>();
        var gains = Hex(Root.Value.GetProperty("tables").GetProperty("gains"));
        foreach (var c in Of("handler"))
        {
            var k = Build(c);
            var item = Hex(c.GetProperty("item"));
            bool readied = c.GetProperty("readied").GetInt32() != 0;
            var calls = new Calls();
            bool f8db8 = SotsbItemHandler.Run(k.All[0], item, readied, calls, Kit.Value.Spells, gains);
            var want = Log(c).Select(e => string.Join(" ", e.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString())));
            Check(fails, n, "log", string.Join(",", calls.Log), string.Join(",", want));
            Check(fails, n, "record", Lower(k.All[0].Record.AsSpan(0, EclCharacter.SotsbRecordSize)), RecordAfter(c, 0));
            Check(fails, n, "item/8db8", (Lower(item), f8db8 ? 1 : 0), (c.GetProperty("itemAfter").GetString(), c.GetProperty("ds8db8").GetInt32()));
            rebuilt += (item[0x3E] & 0x7F) == 1 && !readied ? 1 : 0;
            n++;
        }
        Assert.True(rebuilt > 20, $"rebuilt {rebuilt}");
        Done(fails, n, 200);
    }

    /// <summary>The kit's magic-user gains (from <c>rules/levelStats.json</c>) are the program's DS:5448 rows.</summary>
    [OracleFact]
    public void The_kits_mage_gains_are_the_programs()
    {
        var gains = Hex(Root.Value.GetProperty("tables").GetProperty("gains"));
        var kit = Kit.Value.SotsbMageGains;
        Assert.NotNull(kit);
        // Levels 0..18 are the table; later rows are other data the program would read only past level 18.
        Assert.Equal(Lower(gains.AsSpan(0, 19 * 7)), Lower(kit.AsSpan(0, 19 * 7)));
    }

    [OracleFact]
    public void Ready_matches_tpov_0100_1c0f()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Of("ready"))
        {
            var k = Build(c);
            var me = k.All[0];
            var items = c.GetProperty("items").EnumerateArray().Select(Hex).ToList();
            me.Items.Clear();
            me.Items.AddRange(items);
            var log = new List<string>();
            var r = ItemCommands.Ready(Kit.Value.Items, me, items[c.GetProperty("pick").GetInt32()],
                (byte)c.GetProperty("context").GetInt32(), (_, _, removed) => log.Add($"handler {(removed ? 0 : 1)}"));
            if (r.Message)
                log.Add(r.Refusal switch
                {
                    ReadyRefusal.Cursed => "print It's Cursed!",
                    ReadyRefusal.WrongClass => "print Wrong Class",
                    ReadyRefusal.HandsFull => "print Your hands are full!",
                    ReadyRefusal.SlotTaken => "already using",
                    _ => r.Refusal.ToString(),
                });
            var want = Log(c).Select(e => e[0].GetString() switch
            {
                "handler" => $"handler {e[1].GetInt32()}",
                "print" when e[1].GetString()!.StartsWith("already using") => "already using",
                "print" => $"print {e[1].GetString()}",
                var s => s,
            }).Where(s => s != "printItem");
            Check(fails, n, "log", string.Join(",", log), string.Join(",", want));
            var after = c.GetProperty("itemsAfter").EnumerateArray().Select(e => e.GetString()).ToList();
            Check(fails, n, "items", string.Join(",", items.Select(i => Lower(i))), string.Join(",", after));
            n++;
        }
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Menu_line_matches_tpov_0089_0d63()
    {
        int n = 0, cast = 0;
        var fails = new List<string>();
        foreach (var c in Of("menu"))
        {
            var k = Build(c);
            k.Memory.Write(FightMenu.CotabNoMagicCell, (ushort)c.GetProperty("noMagic").GetInt32());
            var menu = new FightMenu(k.Fight, k.All[0], new ScriptedChooser());
            var words = string.Join(" ", menu.Entries().Select(e => e.ToString()));
            string line = Log(c)[0][1].GetString()!;
            bool debug = c.GetProperty("debug").GetInt32() != 0;
            Check(fails, n, "words", words + (debug ? "*" : ""), line);
            cast += line.Contains("Cast") ? 1 : 0;
            n++;
        }
        Assert.True(cast > 20, $"cast {cast}");
        Done(fails, n, 200);
    }

    [Fact]
    public void Menu_keys_have_no_steps_and_alt_a_makes_all_quick()
    {
        IReadOnlyList<FightCommand> entries = [FightCommand.Move, FightCommand.View, FightCommand.Aim, FightCommand.Quick, FightCommand.Done];
        Assert.Null(FightMenu.SotsbMenuKey(0x48, true, entries)); // Up: Curse steps north, SotSB reads again
        Assert.Equal(FightCommand.AllQuick, FightMenu.SotsbMenuKey(0x1E, true, entries));
        Assert.Equal(FightCommand.AllQuick, FightMenu.SotsbMenuKey(0x10, true, entries));
        Assert.Equal(FightCommand.ToggleQuickMagic, FightMenu.SotsbMenuKey(0x32, true, entries));
        Assert.Equal(FightCommand.GodsIntervene, FightMenu.SotsbMenuKey(0x2D, true, entries));
        Assert.Equal(FightCommand.Move, FightMenu.SotsbMenuKey((byte)'M', false, entries));
        Assert.Null(FightMenu.SotsbMenuKey((byte)'T', false, entries)); // no Turn
        Assert.Equal(FightCommand.PartyToManual, FightMenu.SotsbMenuKey(0x20, false, entries));
    }

    [Fact]
    public void Sotsb_item_types_slot_arrows_bolts_and_scrolls()
    {
        var t = new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]).WithSotsbTypes();
        Assert.Equal(0x1E, t.ArrowType);
        Assert.Equal(0x0C, t.BoltType);
        Assert.True(FightSpells.IsScroll(t, MakeItem(0x49)));
        Assert.True(FightSpells.IsScroll(t, MakeItem(0x27)));
        Assert.False(FightSpells.IsScroll(t, MakeItem(0x1C)));
        var c = new EclCharacter(null, EclCharacter.SotsbRecordSize, CreatureLayout.Sotsb);
        var arrows = MakeItem(0x1E);
        arrows[0x34] = 1;
        c.Items.Add(arrows);
        Assert.Same(arrows, FightRules.Equipment(c, t)[FightRules.SlotArrows]);
        Assert.Equal(7, SotsbItemHandler.ScrollListKind(MakeItem(0x49)));
        Assert.Equal(2, SotsbItemHandler.ScrollListKind(MakeItem(0x27)));
    }

    private static CombatMap Map(JsonElement c, List<EclCharacter> all)
    {
        var map = new CombatMap(Kit.Value.Tables);
        Hex(c.GetProperty("arena")).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var slots = c.GetProperty("slots").EnumerateArray().ToList();
        for (int k = 0; k < slots.Count; k++)
        {
            map.SetSlotCreature(k + 1, all[k]);
            map.SetSlotPosition(k + 1, slots[k][0].GetInt32(), slots[k][1].GetInt32());
            map.SetSlotSize(k + 1, 1);
        }
        map.SlotCount = slots.Count;
        map.Rebuild();
        return map;
    }

    [OracleFact]
    public void Cure_target_and_bodies_match_tpov_00c9_1b5d()
    {
        int n = 0, bodies = 0;
        var fails = new List<string>();
        foreach (var c in Of("body"))
        {
            var all = c.GetProperty("records").EnumerateArray()
                .Select(r => new EclCharacter(Hex(r), EclCharacter.SotsbRecordSize, CreatureLayout.Sotsb)).ToList();
            var map = Map(c, all);
            foreach (var b in c.GetProperty("bodies").EnumerateArray())
                map.Bodies.Add(new CombatMap.Body(all[b[0].GetInt32()], b[1].GetInt32(), b[2].GetInt32(), (byte)b[3].GetInt32()));
            var memory = new EclMemory(profile: EclProfiles.Sotsb13) { Party = new EclParty() };
            memory.Party.Members.AddRange(all);
            var rng = new TurboPascalRandom(c.GetProperty("seed").GetUInt32());
            var fight = new Fight(memory, new EncounterState(), Kit.Value.Items, rng.Next, new EndActionsController(), map)
            {
                Program = FightProgram.Cotab,
                Sotsb = true,
            };
            var fx = new EffectHandlers(rng.Next) { Cotab = true, Sotsb = true };
            var spells = new FightSpells(Kit.Value.Spells, fx, rng.Next);
            var t = spells.CureTarget(fight, all[0]);
            int got = t is null ? -1 : all.IndexOf(t);
            Check(fails, n, "target", got, c.GetProperty("target").GetInt32());
            bodies += c.GetProperty("bodies").GetArrayLength() > 0 && got >= c.GetProperty("slots").GetArrayLength() ? 1 : 0;
            n++;
        }
        Assert.True(bodies > 5, $"bodies {bodies}");
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Lure_order_matches_tpov_0151_2b70()
    {
        int n = 0, swapped = 0;
        var fails = new List<string>();
        foreach (var c in Of("lure"))
        {
            var k = Build(c);
            var me = k.All[0];
            int lure = c.GetProperty("lure").GetInt32();
            k.Fight.State.SotsbLure = lure >= 0 ? k.All[lure] : null;
            // tpov_0151:2b70's own filter: the slots whose creature has the side byte tpov_0151:2af8 gives.
            var list = c.GetProperty("slots").EnumerateArray().Select(s => s.GetInt32())
                .Where(s => k.All[s - 1][FightRules.Hostile] == MonsterAi.EnemySide(me)).Select(s => (EclCharacter?)k.All[s - 1]).ToList();
            var before = string.Join(",", list.Select(x => k.All.IndexOf(x!) + 1));
            MonsterAi.SotsbLureFirst(k.Fight, me, list);
            var got = string.Join(",", list.Select(x => k.All.IndexOf(x!) + 1));
            Check(fails, n, "order", got, string.Join(",", c.GetProperty("order").EnumerateArray().Select(e => e.GetInt32())));
            swapped += got != before ? 1 : 0;
            n++;
        }
        Assert.True(swapped > 10, $"swapped {swapped}");
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Readying_matches_tpov_0090_1544()
    {
        int n = 0, changed = 0;
        var fails = new List<string>();
        var items = Kit.Value.Items;
        foreach (var c in Of("equip"))
        {
            var k = Build(c);
            var me = k.All[0];
            var list = c.GetProperty("items").EnumerateArray().Select(Hex).ToList();
            me.Items.Clear();
            me.Items.AddRange(list);
            void Recount(EclCharacter x)
            {
                byte h = 0;
                foreach (var it in x.Items)
                    if (it[0x34] != 0)
                        h = (byte)(h + items[it[0x2E], 1]);
                x[CreatureField.HandsUsed] = h;
            }
            Recount(me);
            // "An enemy adjacent" (tpov_0151:2b70(1)): one placed next to the creature when the program's answer was not 0.
            var map = new CombatMap(Kit.Value.Tables);
            Array.Fill(map.Arena.Bytes, ArenaBuilder.Floor, CombatArena.HeaderSize, CombatArena.Width * CombatArena.Height);
            map.SetSlotCreature(1, me);
            map.SetSlotPosition(1, 10, 10);
            map.SetSlotSize(1, 1);
            map.SlotCount = 1;
            if (c.GetProperty("adjacent").GetInt32() != 0)
            {
                var foe = new EclCharacter(null, EclCharacter.SotsbRecordSize, CreatureLayout.Sotsb);
                foe[FightRules.Hostile] = (byte)MonsterAi.EnemySide(me);
                foe[FightRules.InPlay] = 1;
                k.Memory.Party!.Members.Add(foe);
                map.SetSlotCreature(2, foe);
                map.SetSlotPosition(2, 11, 10);
                map.SetSlotSize(2, 1);
                map.SlotCount = 2;
            }
            map.Rebuild();
            var fight = new Fight(k.Memory, new EncounterState(), items, k.Rng.Next, new EndActionsController(), map)
            {
                Program = FightProgram.Cotab,
                Sotsb = true,
                Recalculate = Recount,
            };
            fight.State.CotabPanelPending = c.GetProperty("pending").GetInt32() != 0;
            var log = new List<string>();
            var ai = new MonsterAi(Kit.Value.AiSteps)
            {
                ItemHandler = (_, _, removed) => log.Add($"handler {(removed ? 0 : 1)}"),
                PanelRedrawn = _ => log.Add("panel"),
            };
            ai.EquipWeapon(fight, me);
            var want = Log(c).Select(e => e[0].GetString() switch
            {
                "handler" => $"handler {e[1].GetInt32()}",
                "panel" => e[1].GetInt32() != 0 ? "panel" : null,
                _ => null,
            }).Where(x => x is not null);
            Check(fails, n, "log", string.Join(",", log), string.Join(",", want));
            var after = c.GetProperty("itemsAfter").EnumerateArray().Select(e => e.GetString()).ToList();
            string Flags(IEnumerable<byte[]> xs) => string.Join("", xs.Select(i => $"{i[0x2E]:X2}{(i[0x34] != 0 ? "+" : "-")}{(i[0x36] != 0 ? "c" : "")} "));
            Check(fails, n, "readied/hands", (Flags(list), (int)me[CreatureField.HandsUsed]),
                (Flags(after.Select(a => Convert.FromHexString(a!))), c.GetProperty("hands").GetInt32()));
            Check(fails, n, "items", string.Join(",", list.Select(i => Lower(i))), string.Join(",", after));
            changed += string.Join(",", after) != string.Join(",", c.GetProperty("items").EnumerateArray().Select(e => e.GetString())) ? 1 : 0;
            n++;
        }
        Assert.True(changed > 20, $"changed {changed}");
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Use_matches_tpov_0100_27b6()
    {
        int n = 0, casts = 0;
        var fails = new List<string>();
        foreach (var c in Of("use"))
        {
            bool inFight = c.GetProperty("context").GetInt32() == 5;
            var k = Build(c);
            var me = k.All[0];
            var item = Hex(c.GetProperty("item"));
            me.Items.Clear();
            me.Items.Add(item);
            var fx = new EffectHandlers(k.Rng.Next) { Cotab = true, Sotsb = true };
            var spells = new FightSpells(Kit.Value.Spells, fx, k.Rng.Next);
            k.Fight.Spells = spells;
            var log = new List<string>();
            spells.ItemUsed = (_, _) => log.Add("message");
            spells.ScrollFailed = _ => log.Add("message");
            bool scroll = FightSpells.IsScroll(Kit.Value.Items, item);
            if (scroll)
                log.Add($"scroll {SotsbItemHandler.ScrollListKind(item)}");
            int castResult = c.GetProperty("castResult").GetInt32();
            bool Cast(int sp, bool aiOn)
            {
                log.Add($"cast {sp} {(aiOn ? 1 : 0)}");
                return castResult != 0;
            }
            // outside a fight (DS:67E7 = 1): CampCast.UseItemSotsb, the scroll's spell answered as the oracle's pick
            bool done = inFight
                ? spells.UseItemNow(k.Fight, me, item, scroll ? c.GetProperty("spell").GetInt32() : 0, null, Cast)
                : new CampCast(spells, new EclParty { Members = { me } }).UseItemSotsb(me, item,
                    _ => c.GetProperty("spell").GetInt32(), (_, _) => log.Add("message"), _ => log.Add("message"),
                    new CampCast.Hooks(), Cast);
            var want = Log(c).Select(e => e[0].GetString() switch
            {
                "cast" => $"cast {e[1].GetInt32()} {(e[2].GetInt32() != 0 ? 1 : 0)}",
                "scroll" => $"scroll {e[1].GetInt32()}",
                "message" => "message",
                _ => null,
            }).Where(x => x is not null);
            Check(fails, n, "log", string.Join(",", log), string.Join(",", want));
            Check(fails, n, "done", done ? 1 : 0, c.GetProperty("done").GetInt32());
            bool lost = Log(c).Any(e => e[0].GetString() == "lose");
            if (!scroll)
            {
                Check(fails, n, "item", lost ? "gone" : Lower(item), lost ? "gone" : c.GetProperty("itemAfter").GetString());
                Check(fails, n, "lost", !me.Items.Contains(item), lost);
            }
            casts += log.Any(x => x.StartsWith("cast")) ? 1 : 0;
            n++;
        }
        Assert.True(casts > 20, $"casts {casts}");
        Done(fails, n, 100);
    }

    [OracleFact]
    public void Ability_recalculation_matches_tpov_0145_16c0()
    {
        int n = 0, changed = 0;
        var fails = new List<string>();
        var classLevels = Kit.Value.SotsbClassLevels;
        Assert.NotNull(classLevels);
        foreach (var c in Of("ability"))
        {
            var k = Build(c);
            var me = k.All[0];
            me.Items.Clear();
            foreach (var it in c.GetProperty("items").EnumerateArray())
                me.Items.Add(Hex(it));
            me.Effects.Clear();
            foreach (var node in c.GetProperty("effects").EnumerateArray())
                me.Effects.Add(Hex(node));
            bool had3E = EffectHandlers.FindEffect(me, 0x3E) is not null;
            var fx = new EffectHandlers(k.Rng.Next) { Cotab = true, Sotsb = true, SotsbClassLevels = classLevels };
            int before = me.Effects.Count(e => e[0] == 0x3E);
            SotsbAbilities.Recalculate(c.GetProperty("which").GetInt32(), me, classLevels, fx);
            int after = me.Effects.Count(e => e[0] == 0x3E);
            var log = new List<string>();
            if (after < before)
                log.Add("remove 62");
            if (after > before)
                log.Add("add 62");
            // the program adds 0x3E again when one is there (original bug, fixed): its add is expected only without one
            var want = Log(c).Select(e => $"{e[0].GetString()} {e[1].GetInt32()}")
                .Where(x => !(x == "add 62" && had3E) && !(x == "remove 62" && !had3E));
            Check(fails, n, "log", string.Join(",", log), string.Join(",", want));
            // abilities, the exceptional Strength, the maximum and current HP
            var got = me.Record;
            var wantRec = Hex(c.GetProperty("recordsAfter").TryGetProperty("0", out var ra) ? ra : c.GetProperty("records")[0]);
            foreach (int off in new[] { 0x11, 0x13, 0x15, 0x17, 0x19, 0x1B, 0x1C, 0x70, 0x1B5 })
                Check(fails, n, $"+{off:X}", got[off], wantRec[off]);
            changed += c.GetProperty("recordsAfter").TryGetProperty("0", out _) ? 1 : 0;
            n++;
        }
        Assert.True(changed > 50, $"changed {changed}");
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Item_effect_routine_matches_tpov_00a4_3908()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Of("effect"))
        {
            var k = Build(c);
            var me = k.All[0];
            var item = Hex(c.GetProperty("item"));
            bool removed = c.GetProperty("removed").GetInt32() != 0;
            var fx = new EffectHandlers(k.Rng.Next) { Cotab = true, Sotsb = true };
            var log = new List<string>();
            int before = me.Effects.Count;
            new SotsbItemCalls(fx).ItemEffect(me, item, removed);
            if (me.Effects.Count > before)
            {
                var e = me.Effects[^1];
                log.Add($"add {e[4]} {e[3]} {e[1] | e[2] << 8} {e[0]}");
            }
            else if (removed)
                log.Add($"remove {item[0x3D]}");
            var want = Log(c).Select(e => string.Join(" ", e.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetInt32().ToString())));
            Check(fails, n, "log", string.Join(",", log), string.Join(",", want));
            n++;
        }
        Done(fails, n, 200);
    }

    private static byte[] MakeItem(byte type)
    {
        var it = new byte[0x43];
        it[0x2E] = type;
        return it;
    }
}
