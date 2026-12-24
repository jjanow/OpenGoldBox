using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's monster AI (unit <c>tpov_005a</c>) against the program itself: the private fixture <c>cotab/ai-oracle.json</c>
/// (<c>tools/scripts/cotab_ai_oracle.py</c>, docs/re/cotab-fight.md "The monster AI") holds made-up records and combat
/// maps run under emulation through Curse's probe <c>tpov_0121:0d04</c>, the step test <c>:073b</c>, the spell area
/// test <c>:02af</c>, turn undead's test <c>:024b</c>, one AI step <c>:09d1</c> and the spell choice <c>:060b</c>, with
/// the calls out of the unit trapped. <see cref="MonsterAi"/> on a <see cref="FightProgram.Cotab"/> fight, with the
/// module kit's tables, must give the same results and RandSeed.
/// </summary>
public class CotabAiProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "ai-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/ai-oracle.json";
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

    private sealed class Case
    {
        public required Fight Fight;
        public required CombatMap Map;
        public required List<EclCharacter> All;
        public required TurboPascalRandom Rng;
    }

    private static Case Build(JsonElement k, IFightMoves? moves = null, IFightSpells? spells = null, EclMemory? memory = null)
    {
        var kit = Kit.Value;
        var map = new CombatMap(kit.Tables);
        Convert.FromHexString(k.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var all = k.GetProperty("records").EnumerateArray()
            .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x1A6, CreatureLayout.Cotab)).ToList();
        var places = k.GetProperty("places").EnumerateArray().ToList();
        for (int i = 0; i < places.Count; i++)
        {
            map.SetSlotCreature(i + 1, all[i]);
            map.SetSlotPosition(i + 1, places[i][0].GetInt32(), places[i][1].GetInt32());
            map.SetSlotSize(i + 1, places[i][2].GetInt32());
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var fight = new Fight(memory ?? new EclMemory(), new EncounterState(), kit.Items, rng.Next, new EndActionsController(), map)
        {
            Program = FightProgram.Cotab,
        };
        if (moves is not null)
            fight.Moves = moves;
        if (spells is not null)
            fight.Spells = spells;
        var combats = k.GetProperty("combats").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
            Convert.FromHexString(combats[i].GetString()!).AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(all[i]).Bytes);
        if (k.TryGetProperty("effects", out var effs))
            foreach (var id in effs.EnumerateArray())
                all[0].Effects.Add([(byte)id.GetInt32(), 0, 0, 0xFF, 0, 0, 0, 0, 0]);
        fight.State.Current = all[0];
        return new Case { Fight = fight, Map = map, All = all, Rng = rng };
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

    private static EclCharacter Curse(byte hostile, byte status = 0)
    {
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
        c[FightRules.Hostile] = hostile;
        c[FightRules.Status] = status;
        c[FightRules.InPlay] = (byte)(status == 0 ? 1 : 0);
        return c;
    }

    /// <summary><c>tpov_005a:0db1</c> after trigger 0x0E: a party-side AI creature bandages the first dying party member
    /// (<c>tpov_00ed:335f(1)</c>) and its move and attack end (initiative 0); a hostile one does not.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Party_side_ai_bandages_a_dying_member(byte hostile, bool bandages)
    {
        var me = Curse(hostile);
        var dying = Curse(0, (byte)CreatureStatus.Dying);
        var memory = new EclMemory { Party = new EclParty { CurrentIndex = 0 } };
        memory.Party.Members.AddRange([me, dying]);
        var f = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), _ => 0, new EndActionsController(),
            new GridGeometry()) { Program = FightProgram.Cotab };
        f.Record(me).InitiativeValue = 5;
        f.Record(me)[CombatRecord.Movement] = 6;
        f.Record(dying)[CombatRecord.Dying] = 3;
        var said = new List<(EclCharacter, AiMessage)>();
        var ai = new MonsterAi(new byte[40]) { Message = (c, m) => said.Add((c, m)) };
        if (bandages)
        {
            Assert.True(ai.MoveAttack(f, me));
            Assert.Equal(0, f.Record(me).InitiativeValue);
            Assert.Equal((byte)CreatureStatus.Unconscious, dying[FightRules.Status]);
            Assert.Equal(0, f.Record(dying)[CombatRecord.Dying]);
            Assert.Equal([(dying, AiMessage.Bandaged)], said);
        }
        else
        {
            Assert.Equal((byte)CreatureStatus.Dying, dying[FightRules.Status]);
            Assert.Empty(said);
        }
    }

    /// <summary><c>tpov_005a:024b</c>'s cleric test: a cleric level above 0, or the level at the class change (+0xE6)
    /// below the old cleric level (+0x111), both signed.</summary>
    [Theory]
    [InlineData(1, 0, 0, true)]
    [InlineData(0, 0, 0, false)]
    [InlineData(0, 5, 7, true)]
    [InlineData(0, 7, 7, false)]
    [InlineData(0x80, 0, 0, false)]
    [InlineData(0, 0x80, 0, true)]
    [InlineData(0, 3, 0x90, false)]
    public void Old_cleric_level_counts_for_turning(byte cleric, byte atChange, byte oldCleric, bool want)
    {
        var c = Curse(1);
        c[CreatureField.Levels] = cleric;
        c[CreatureField.LevelAtChange] = atChange;
        c[CreatureField.LevelsOld] = oldCleric;
        Assert.Equal(want, MonsterAi.IsClericCotab(c));
    }

    [OracleFact]
    public void Probe_matches_tpov_0121_0d04()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Of("probe"))
        {
            var k = Build(c);
            var p = k.Map.ProbeCotab(k.All[0], c.GetProperty("dir").GetInt32());
            var want = string.Join(",", c.GetProperty("result").EnumerateArray().Select(e => e.GetInt32()));
            Check(fails, n, "probe", $"{p.Slot},{p.Terrain},{(p.Has1E ? 1 : 0)},{(p.Has1C ? 1 : 0)}", want);
            n++;
        }
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Direction_matches_tpov_008d_29bc()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Of("dir"))
        {
            var k = Build(c);
            int t = c.GetProperty("target").GetInt32();
            Check(fails, n, "dir", k.Map.DirectionTowardCotab(k.All[0], t < 0 ? null : k.All[t]), c.GetProperty("result").GetInt32());
            n++;
        }
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Step_test_matches_tpov_005a_073b()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Of("step"))
        {
            var k = Build(c);
            var ai = new MonsterAi(Kit.Value.AiSteps);
            bool ok = ai.CanStepCotab(k.Fight, k.All[0], c.GetProperty("attempt").GetInt32(), c.GetProperty("base").GetInt32(), out bool edge);
            Check(fails, n, "result/edge/seed", (ok ? 1 : 0, edge ? 1 : 0, k.Rng.Seed),
                (c.GetProperty("result").GetInt32(), c.GetProperty("edge").GetInt32(), c.GetProperty("seedAfter").GetUInt32()));
            n++;
        }
        Done(fails, n, 200);
    }

    /// <summary>The spell table's bytes the AI reads, from the kit; a cast or should-cast logged and scripted.</summary>
    private sealed class Spells(IReadOnlySet<int>? accept = null, bool castResult = false) : IFightSpells
    {
        public List<int> Asked { get; } = [];
        public int Cast { get; private set; }
        public IReadOnlyList<int> Castable(Fight fight, EclCharacter caster) => [];
        bool IFightSpells.Cast(Fight fight, EclCharacter caster, int spell, EclCharacter? target, (int X, int Y)? square) => false;
        public (byte Save, byte SaveType) AiSaveInfo(int spell) => (Kit.Value.Spells[spell].Save, Kit.Value.Spells[spell].SaveType);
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
    public void Area_test_matches_tpov_005a_02af()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Of("area"))
        {
            var k = Build(c, spells: new Spells());
            k.Fight.State.Current = k.All[c.GetProperty("current").GetInt32()];
            var list = c.GetProperty("list").EnumerateArray().Select(s => k.Map.SlotCreature(s.GetInt32())!).ToList();
            bool blocked = MonsterAi.AreaBlockedCotab(k.Fight, c.GetProperty("spell").GetInt32(), list);
            Check(fails, n, "result/seed", (blocked ? 1 : 0, k.Rng.Seed), (c.GetProperty("result").GetInt32(), c.GetProperty("seedAfter").GetUInt32()));
            n++;
        }
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Turn_undead_test_matches_tpov_005a_024b()
    {
        int n = 0, yes = 0;
        var fails = new List<string>();
        foreach (var c in Of("undead"))
        {
            var k = Build(c);
            var me = k.All[0];
            bool asks = k.Fight.Record(me)[MonsterAi.NoTurning] == 0 && MonsterAi.IsClericCotab(me);
            bool turns = asks && c.GetProperty("target").GetInt32() != 0;
            var log = c.GetProperty("log").EnumerateArray().Select(e => e[0].GetString()).ToList();
            Check(fails, n, "result/asked/turned", (turns ? 1 : 0, asks, turns),
                (c.GetProperty("result").GetInt32(), log.Contains("undeadTarget"), log.Contains("turn")));
            yes += turns ? 1 : 0;
            n++;
        }
        Assert.True(yes > 10);
        Done(fails, n, 200);
    }

    /// <summary>The step's seams: the flee and the step after the facing, logged.</summary>
    private sealed class Moves : IFightMoves
    {
        public List<string> Log { get; } = [];
        public StepResult Step(Fight fight, EclCharacter c, int direction) => throw new InvalidOperationException("PoR's step");
        public bool Flee(Fight fight, EclCharacter c)
        {
            Log.Add("flee");
            return true;
        }
        public void StepCotab(Fight fight, EclCharacter c, int direction) => Log.Add($"step {direction}");
    }

    private static Case BuildMove(JsonElement c, Moves? moves = null)
    {
        var memory = new EclMemory();
        memory.Position.Facing = (byte)c.GetProperty("facing").GetInt32();
        var k = Build(c, moves ?? new Moves(), memory: memory);
        var me = k.All[0];
        int t = c.GetProperty("target").GetInt32();
        k.Fight.Record(me).Other = t < 0 ? null : k.All[t];
        if (c.GetProperty("armour").GetInt32() is var armour and > 0)
        {
            var item = new byte[0x3F];
            item[0x2E] = (byte)armour;
            item[CombatRules.ItemEquipped] = 1;
            me.Items.Add(item);
        }
        k.Fight.State.Morale = (byte)c.GetProperty("morale").GetInt32();
        k.Fight.State.HostileHpPercent = (byte)c.GetProperty("hpPct").GetInt32();
        return k;
    }

    [OracleFact]
    public void Ai_step_matches_tpov_005a_09d1()
    {
        int n = 0, stays = 0, steps = 0, flees = 0;
        var fails = new List<string>();
        foreach (var c in Of("move"))
        {
            var log = c.GetProperty("log").EnumerateArray().ToList();
            bool programStays = log.Count > 0 && log[0][0].GetString() == "finish";
            var k1 = BuildMove(c);
            bool stay = MonsterAi.StaysCotab(k1.Fight, k1.All[0]);
            Check(fails, n, "stays", stay, programStays);
            if (stay)
            {
                stays++;
                Check(fails, n, "seed (stay)", k1.Rng.Seed, c.GetProperty("seedAfter").GetUInt32());
                n++;
                continue;
            }
            var moves = new Moves();
            var k = BuildMove(c, moves);
            var me = k.All[0];
            var ai = new MonsterAi(Kit.Value.AiSteps) { StepCounters = ((byte)c.GetProperty("last").GetInt32(), (byte)c.GetProperty("blocks").GetInt32()) };
            // s131: the store of DS:7600 (tpov_005a:0cd4) comes right before the facing, on every path that faces.
            k.Fight.State.CotabStepFaced = (_, _) => moves.Log.Add("show");
            ai.MoveStep(k.Fight, me);
            var want = new List<string>();
            foreach (var e in log)
                switch (e[0].GetString())
                {
                    case "flee": want.Add("flee"); break;
                    case "face": want.Add("show"); want.Add($"step {e[1].GetInt32()}"); break;
                }
            Check(fails, n, "calls", string.Join(";", moves.Log), string.Join(";", want));
            flees += want.Contains("flee") ? 1 : 0;
            steps += want.Any(w => w.StartsWith("step")) ? 1 : 0;
            var rec = k.Fight.Record(me).Bytes;
            var wantRec = c.GetProperty("combatsAfter").TryGetProperty("0", out var ca) ? Convert.FromHexString(ca.GetString()!)
                : Convert.FromHexString(c.GetProperty("combats")[0].GetString()!);
            bool ended = log.Any(e => e[0].GetString() == "end");
            // The program's end of actions (tpov_00ed:27e4) and facing (tpov_0121:0b3f) are trapped: bytes 0, 3, 7 after an
            // end and the facing +9 are not compared; the target pointer +0x0A is compared as nil or not.
            foreach (int o in new[] { 1, 2, 4, 5, 6, 8, 0x0E, 0x0F, 0x10, 0x11, 0x12, 0x13, 0x14, 0x15 })
                if (!(ended && o == 6))
                    Check(fails, n, $"combat +{o:X}", rec[o], wantRec[o]);
            bool wantOther = wantRec.AsSpan(0x0A, 4).ToArray().Any(b => b != 0);
            Check(fails, n, "target kept", k.Fight.Record(me).Other is not null, wantOther);
            var (last, blocks) = ai.StepCounters;
            Check(fails, n, "counters/seed", (last, blocks, k.Rng.Seed),
                ((byte)c.GetProperty("lastAfter").GetInt32(), (byte)c.GetProperty("blocksAfter").GetInt32(), c.GetProperty("seedAfter").GetUInt32()));
            n++;
        }
        Assert.True(stays > 20 && steps > 20, $"stays {stays}, steps {steps}, flees {flees}");
        Done(fails, n, 200);
    }

    [OracleFact]
    public void Spell_choice_matches_tpov_005a_060b()
    {
        int n = 0, cast = 0;
        var fails = new List<string>();
        foreach (var c in Of("cast"))
        {
            var accept = c.GetProperty("accept").EnumerateArray().Select(e => e.GetInt32()).ToHashSet();
            var spells = new Spells(accept, c.GetProperty("castResult").GetInt32() != 0);
            var k = Build(c, spells: spells);
            var teams = c.GetProperty("teams");
            k.Fight.State.TeamCount[0] = (byte)teams[0].GetInt32();
            k.Fight.State.TeamCount[1] = (byte)teams[1].GetInt32();
            k.Fight.State.QuickMagic = c.GetProperty("quick").GetInt32() != 0;
            bool r = new MonsterAi(Kit.Value.AiSteps) { SpellListAsProgram = true }.CastSpell(k.Fight, k.All[0]);
            var log = c.GetProperty("log").EnumerateArray().ToList();
            var asked = log.Where(e => e[0].GetString() == "should").Select(e => e[1].GetInt32());
            int want = log.Where(e => e[0].GetString() == "cast").Select(e => e[1].GetInt32()).FirstOrDefault();
            Check(fails, n, "asked", string.Join(",", spells.Asked), string.Join(",", asked));
            Check(fails, n, "result/cast/seed", (r ? 1 : 0, spells.Cast, k.Rng.Seed),
                (c.GetProperty("result").GetInt32(), want, c.GetProperty("seedAfter").GetUInt32()));
            cast += want > 0 ? 1 : 0;
            n++;
        }
        Assert.True(cast > 20);
        Done(fails, n, 200);
    }
}
