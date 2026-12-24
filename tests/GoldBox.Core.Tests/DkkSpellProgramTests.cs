using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>
/// Death Knights of Krynn v1.10's spell unit <c>tpov_00a3</c> (<c>FightSpells.DkkE2.cs</c>) against the program under emulation
/// (private fixture <c>dkk/program-v1.10/spells.json</c>, <c>tools/scripts/dkk_spells_oracle.py</c>): every routine that asks
/// no map and no player run whole on the same random records with the same seed, and the records, the effects and the seed
/// after it compared; the castable test, casting level, duration, range and the routine table.
/// </summary>
public partial class DkkSpellProgramTests
{
    private static readonly string? File_ = Find("spells.json");

    private static string? Find(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "dkk", "program-v1.10", name);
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
                Skip = "needs the private fixture dkk/program-v1.10/spells.json";
            else if (!DkkData.Present)
                Skip = DkkData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => DkkFight.Kit(DkkData.Open())!);
    private const int Rec = 0x1B4;

    /// <summary>The kit's class recalculation with the two thief-table bugs play fixes left as the program has them.</summary>
    private static readonly Lazy<CokRecalc> Recalc = new(() => new CokRecalc(DkkProgram.Open(DkkData.Open())!.Program.Ds.ToArray(), KrynnTables.Dkk)
    {
        FaithfulThiefRaceRows = true, FaithfulThiefWrap = true, ThiefDexAsProgram = true,
    });

    private static void SetLastTarget(Fight? fight, EclCharacter caster, EclCharacter target)
    {
        if (fight is not null)
            fight.State.Record(caster).Other = target;
    }

    private static EclCharacter Character(JsonElement bytes, JsonElement? chain = null)
    {
        var c = new EclCharacter(new byte[Rec], Rec, CreatureLayout.Dkk);
        foreach (var b in bytes.EnumerateArray())
            c.Record[b[0].GetInt32()] = (byte)b[1].GetInt32();
        DkkRecord.SetCaster(c.Record, true); // every record of the oracle has its caster part
        if (chain is { } fx)
            foreach (var n in fx.EnumerateArray())
                EffectHandlers.AddEffect(c, (byte)n[0].GetInt32(), (ushort)n[1].GetInt32(), (byte)n[2].GetInt32(), n[3].GetInt32() != 0);
        return c;
    }

    private static (FightSpells Spells, TurboPascalRandom Random, Fight? Fight) Spells(
        List<EclCharacter> list, uint seed, bool fight, JsonElement? ground = null)
    {
        var random = new TurboPascalRandom(seed);
        var fx = new EffectHandlers(random.Next)
        {
            Cotab = true, Cok = true, Dkk = true, InCombat = fight, List = () => list, CurrentCharacter = () => list[0],
            CotabClassLevels = Kit.Value.CotabClassLevels, SpellTable = Kit.Value.Spells,
            DkkTraining = Kit.Value.CokTraining, DkkClassRecalc = Recalc.Value.Class,
            HealWrapsAsProgram = true, // the maximum HP rebuilt from the rolled ones, as the program
            DkkFeeblemindAsProgram = true, // the draining touch
        };
        var spells = new FightSpells(Kit.Value.Spells, fx, random.Next)
        {
            Cotab = true, Cok = true, Dkk = true, DkkProgramByte = Kit.Value.DkkProgramByte,
            PodDispelCloudAsProgram = true, // and the cloud roll against the last effect's level
            CotabAsProgram = true, // the fixed original bugs (Dispel Magic's first target, Power Word Stun) as the program has them
        };
        spells.Globals.Ds4845 = 0; // DS:8954, as the oracle sets it
        Fight? bound = null;
        if (fight) // the hit rolls and the damage need one; every creature on its own square, none beside another
        {
            var memory = new EclMemory(profile: EclProfiles.Dkk110) { Party = new EclParty { CurrentIndex = 0 } };
            for (int robe = 1; robe <= 3; robe++)
                memory.Write((ushort)(CokMoons.PhaseCellBase + robe), 1); // waxing: the moons do nothing, as in the oracle
            var map = new CombatMap(Kit.Value.Tables) { Cok = true, Dkk = true };
            var cells = ground is { } g ? Convert.FromHexString(g.GetProperty("arena").GetString()!) : Enumerable.Repeat((byte)23, 1250).ToArray();
            cells.CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
            if (ground is { } o)
                memory.Write(FightSpells.CotabOutdoorCell, (ushort)o.GetProperty("outdoor").GetInt32());
            for (int i = 0; i < list.Count; i++)
            {
                memory.Party.Members.Add(list[i]);
                map.SetSlotCreature(i + 1, list[i]);
                map.SetSlotPosition(i + 1, 5 + 8 * i, 10);
                map.SetSlotSize(i + 1, 1);
                if (ground is { } at)
                {
                    var slot = at.GetProperty("slots")[i];
                    map.SetSlotPosition(i + 1, slot[0].GetInt32(), slot[1].GetInt32());
                    map.SetSlotSize(i + 1, slot[2].GetInt32());
                }
            }
            map.SlotCount = list.Count + 1;
            map.Rebuild();
            var f = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), random.Next,
                new EndActionsController(), map, fx) { Program = FightProgram.Cotab, Cok = true, Dkk = true, Spells = spells };
            map.State = f.State;
            f.State.Current = list[0];
            bound = f;
            fx.LeaveMap = c => map.Remove(c, shown: true); // as FightKit.Create
            fx.CokEquipment = _ => new byte[]?[13];
            fx.Attach(f);
            spells.Range(f, list[0], 1); // binds the fight: the hit rolls of the resolution
        }
        return (spells, random, bound);
    }

    private static string Chain(EclCharacter c) =>
        string.Join(" ", c.Effects.Select(e => $"{e[0]}:{e[1] | e[2] << 8}:{e[3]}:{e[4]}"));

    [OracleFact]
    public void The_routine_table_is_the_programs()
    {
        var table = Root.Value.GetProperty("table").EnumerateArray().Select(t => t[1].GetInt32()).ToList();
        Assert.Equal(FightSpells.DkkLastSpell + 1, table.Count);
        Assert.Equal(table, Enumerable.Range(0, table.Count).Select(i => (int)FightSpells.DkkRoutines[i]));
    }

    [OracleFact]
    public void The_routines_leave_what_the_program_leaves()
    {
        var bad = new SortedDictionary<int, (int Bad, int All, string First)>();
        int checkedCases = 0;
        foreach (var t in Root.Value.GetProperty("routine").EnumerateArray())
        {
            int spell = t.GetProperty("spell").GetInt32();
            Assert.False(t.TryGetProperty("error", out var err), $"{spell}: {err}");
            var chains = t.GetProperty("chains").EnumerateArray().ToList();
            var list = t.GetProperty("recs").EnumerateArray().Select((r, i) => Character(r, chains[i])).ToList();
            var (spells, random, fight) = Spells(list, t.GetProperty("seed").GetUInt32(), t.GetProperty("fight").GetBoolean());
            foreach (var k in t.GetProperty("targets").EnumerateArray())
                spells.Targets.Add(list[k.GetInt32()]);
            if (spells.Targets.Count > 0) // the caster's last target, as the oracle sets it
                SetLastTarget(fight, list[0], spells.Targets[0]);
            spells.Effects.Cells.Spell = (byte)spell;
            spells.Routine(spell, list[0]);
            var diff = Differences(t, list, random);
            var e = bad.GetValueOrDefault(spell);
            bad[spell] = (e.Bad + (diff.Count > 0 ? 1 : 0), e.All + 1, e.First ?? (diff.Count > 0 ? string.Join("; ", diff.Take(6)) : null)!);
            checkedCases++;
        }
        var wrong = bad.Where(b => b.Value.Bad > 0).Select(b => $"{b.Key}: {b.Value.Bad}/{b.Value.All} {b.Value.First}").ToList();
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        Assert.True(checkedCases >= 2000, $"{checkedCases} cases");
    }

    /// <summary>What differs from the program after a case: the record bytes, the effect chains, the seed.</summary>
    private static List<string> Differences(JsonElement t, List<EclCharacter> list, TurboPascalRandom random)
    {
        var diff = new List<string>();
        var after = t.GetProperty("after").EnumerateArray().ToList();
        var outs = t.GetProperty("out").EnumerateArray().ToList();
        for (int i = 0; i < list.Count; i++)
        {
            var want = Character(t.GetProperty("recs")[i]);
            foreach (var b in outs[i].EnumerateArray())
                want.Record[b[0].GetInt32()] = (byte)b[1].GetInt32();
            for (int k = 0; k < Rec; k++)
                if (want.Record[k] != list[i].Record[k])
                    diff.Add($"[{i}]+{k:X2} {list[i].Record[k]} program {want.Record[k]}");
            string fx = string.Join(" ", after[i].EnumerateArray().Select(n => $"{n[0]}:{n[1]}:{n[2]}:{n[3]}"));
            if (fx != Chain(list[i]))
                diff.Add($"[{i}] effects '{Chain(list[i])}' program '{fx}'");
        }
        if (random.Seed != t.GetProperty("end").GetUInt32())
            diff.Add($"seed after {random.Draws} draws, program {TurboPascalRandom.StepsBetween(t.GetProperty("seed").GetUInt32(), t.GetProperty("end").GetUInt32(), 1000)}");
        return diff;
    }

    /// <summary>The clouds, the area spells, the bolt, the cones, Dimension Door, Fire Shield and the unit's monster specials on random
    /// ground with the program's own map unit: also the ground, the slots and the turned flag afterwards.</summary>
    [OracleFact]
    public void The_map_routines_and_monster_specials_leave_what_the_program_leaves()
    {
        var bad = new SortedDictionary<string, (int Bad, int All, string? First)>();
        int number = 0;
        foreach (var t in Root.Value.GetProperty("map").EnumerateArray())
        {
            int spell = t.GetProperty("spell").GetInt32(), special = t.GetProperty("special").GetInt32(), before = t.GetProperty("before").GetInt32();
            string name = special != 0 ? $"handler {special}" : before != 0 ? $"{before} then {spell}" : $"{spell}";
            Assert.False(t.TryGetProperty("error", out var err), $"{name}: {err}");
            var chains = t.GetProperty("chains").EnumerateArray().ToList();
            var list = t.GetProperty("recs").EnumerateArray().Select((r, i) => Character(r, chains[i])).ToList();
            var (spells, random, fight) = Spells(list, t.GetProperty("seed").GetUInt32(), true, t);
            var map = (CombatMap)fight!.Geometry!;
            fight.State.RoundCounter = (byte)t.GetProperty("round").GetInt32();
            var targets = t.GetProperty("targets").EnumerateArray().Select(k => list[k.GetInt32()]).ToList();
            if (targets.Count > 0)
                SetLastTarget(fight, list[0], targets[0]);
            spells.CotabMenu = (_, _) => t.GetProperty("menu").GetInt32() == 0 ? 'H' : 'C';
            void Aimed()
            {
                spells.Targets.Clear();
                spells.Targets.AddRange(targets);
                spells.Aim = ((byte)t.GetProperty("aim")[0].GetInt32(), (byte)t.GetProperty("aim")[1].GetInt32());
            }
            foreach (int id in new[] { before, spell })
                if (id != 0)
                {
                    Aimed();
                    spells.Effects.Cells.Spell = (byte)id;
                    spells.Routine(id, list[0]);
                }
            if (special != 0)
            {
                Aimed();
                spells.Effects.CokBreathPick = (_, _) => t.GetProperty("picked").GetInt32() != 0;
                spells.Effects.CallHandler((byte)special, list[0], EffectHandlers.FindEffect(list[0], (byte)special), false);
            }
            var diff = Differences(t, list, random);
            var arena = Convert.FromHexString(t.GetProperty("arena").GetString()!);
            foreach (var g in t.GetProperty("ground").EnumerateArray())
                arena[g[0].GetInt32()] = (byte)g[1].GetInt32();
            for (int i = 0; i < arena.Length; i++)
                if (map.Arena[i % 50, i / 50] != arena[i])
                    diff.Add($"ground {i % 50},{i / 50} {map.Arena[i % 50, i / 50]:X2} program {arena[i]:X2}");
            for (int i = 0; i < list.Count; i++)
            {
                var (x, y) = map.SlotPosition(i + 1);
                var slot = (x, y, map.SlotSize(i + 1));
                var want = t.GetProperty("ends")[i];
                var program = ((int)(sbyte)want[0].GetInt32(), (int)(sbyte)want[1].GetInt32(), want[2].GetInt32());
                if (slot != program)
                    diff.Add($"slot {i} {slot} program {program}");
                int turned = fight.State.Record(list[i])[CombatRecord.Turned];
                if (turned != t.GetProperty("turned")[i].GetInt32())
                    diff.Add($"[{i}] turned {turned} program {t.GetProperty("turned")[i]}");
            }
            var e = bad.GetValueOrDefault(name);
            bad[name] = (e.Bad + (diff.Count > 0 ? 1 : 0), e.All + 1, e.First ?? (diff.Count > 0 ? $"#{number}: " + string.Join("; ", diff.Take(6)) : null));
            number++;
        }
        var wrong = bad.Where(b => b.Value.Bad > 0).Select(b => $"{b.Key}: {b.Value.Bad}/{b.Value.All} {b.Value.First}").ToList();
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        Assert.True(number >= 1000, $"{number} cases");
    }

    /// <summary>A caster and two creatures with these hit points in a fight, the original bugs as play has them (fixed) or as the
    /// program has them.</summary>
    private static (FightSpells Spells, List<EclCharacter> List) Play(uint seed, int hp, bool asProgram)
    {
        var none = JsonDocument.Parse("[]").RootElement;
        var list = Enumerable.Range(0, 3).Select(_ => Character(none)).ToList();
        foreach (var c in list)
        {
            c.Hp = hp;
            c[CreatureField.InPlay] = 1;
        }
        var (spells, _, _) = Spells(list, seed, true);
        spells.CotabAsProgram = spells.PodDispelCloudAsProgram = asProgram;
        spells.Targets.Add(list[1]);
        return (spells, list);
    }

    [OracleFact]
    public void Play_fixes_harm_on_a_creature_with_few_hit_points()
    {
        int Killed(bool asProgram) => Enumerable.Range(1, 60).Count(seed =>
        {
            var (spells, list) = Play((uint)seed * 7919, 2, asProgram);
            spells.Effects.Cells.Spell = 40;
            spells.Routine(40, list[0]);
            return list[1].Hp == 0;
        });
        Assert.Equal(0, Killed(false));
        Assert.True(Killed(true) > 0);
    }

    /// <summary>Spell 80's table row names effect 0x45, here the paralysing touch: play shows the line and adds nothing.</summary>
    [OracleFact]
    public void Play_gives_no_paralysing_touch_with_invisibility_to_animals()
    {
        Assert.Equal(0x45, Kit.Value.Spells[80].Effect);
        foreach (bool asProgram in new[] { false, true })
        {
            var (spells, list) = Play(232, 20, asProgram);
            var lines = new List<string?>();
            spells.Effects.Event += (c, e) =>
            {
                if (e == EffectEvent.EffectGained && c == list[1])
                    lines.Add(spells.Effects.EffectText);
            };
            spells.Effects.Cells.Spell = 80;
            spells.Routine(80, list[0]);
            Assert.Equal([EffectTexts.Invisible], lines);
            Assert.Equal(asProgram ? [0x45] : [], list[1].Effects.Select(e => (int)e[0]));
        }
    }

    /// <summary>Feeblemind's table row names effect 0x44, here the two-level drain by touch (handler 68), and its own id 0x3D has an
    /// empty handler: in the program Intelligence and Wisdom never go down, so no save of this game has any to give back; ours: DkkFeeblemindTests
    /// (docs/re/original-bugs.md).</summary>
    [OracleFact]
    public void Feeblemind_leaves_the_mind_alone()
    {
        Assert.Equal(0x44, Kit.Value.Spells[93].Effect);
        int taken = 0;
        for (uint seed = 1; seed <= 20; seed++) // the target saves against some of them
        {
            var (spells, list) = Play(seed * 7919, 20, false);
            var t = list[1];
            for (int i = 1; i <= 2; i++)
                t[CreatureField.Abilities + i] = t[CreatureField.AbilitiesPermanent + i] = 17;
            spells.Effects.Cells.Spell = 93;
            spells.Routine(93, list[0]);
            taken += t.HasEffect(0x44) ? 1 : 0;
            Assert.False(t.HasEffect(0x3D));
            EffectHandlers.AddEffect(t, 0x3D, 0, 9, true);
            spells.Effects.CallHandler(0x3D, t, t.Effects[^1], false);
            Assert.Equal((17, 17), (t[CreatureField.Abilities + 1], t[CreatureField.Abilities + 2]));
        }
        Assert.True(taken > 0);
    }

    [OracleFact]
    public void Play_fixes_power_word_stun_above_90_hit_points()
    {
        int Effects(bool asProgram)
        {
            var (spells, list) = Play(231, 100, asProgram);
            spells.Effects.Cells.Spell = 110;
            spells.Routine(110, list[0]);
            return list[1].Effects.Count();
        }
        Assert.Equal(0, Effects(false));
        Assert.Equal(1, Effects(true));
    }

    [OracleFact]
    public void Play_fixes_dispel_magic_on_the_second_target()
    {
        int Stripped(bool asProgram) => Enumerable.Range(1, 60).Count(seed =>
        {
            var (spells, list) = Play((uint)seed * 7919, 20, asProgram);
            spells.Targets.Add(list[2]);
            EffectHandlers.AddEffect(list[2], 1, 100, 1, false);
            spells.Effects.Cells.Spell = 41;
            spells.Routine(41, list[0]);
            return !list[2].Effects.Any();
        });
        Assert.True(Stripped(false) > 0);
        Assert.Equal(0, Stripped(true));
    }

    [OracleFact]
    public void The_castable_test_is_the_programs()
    {
        foreach (var t in Root.Value.GetProperty("castable").EnumerateArray())
        {
            var c = Character(t[0]);
            int spell = t[1].GetInt32();
            Assert.True(CokSpellLists.CanCast(Kit.Value.Spells[spell].CastClass, c, t[2].GetInt32() == 5) == (t[3].GetInt32() != 0),
                $"spell {spell} mode {t[2]}: program {t[3]}, record {t[0]}");
        }
    }

    [OracleFact]
    public void Casting_level_duration_and_range_are_the_programs()
    {
        foreach (var t in Root.Value.GetProperty("level").EnumerateArray())
        {
            var c = Character(t[0]);
            if (t[3].GetBoolean())
                EffectHandlers.AddEffect(c, 0x4E, 0, 0, false);
            int spell = t[1].GetInt32();
            Assert.Equal((spell, t[4].GetInt32()),
                (spell, FightSpells.DkkCasterLevel(c, spell, Kit.Value.Spells[spell].CastClass, t[2].GetInt32() != 0, null)));
        }
        foreach (var t in Root.Value.GetProperty("duration").EnumerateArray())
        {
            var c = Character(t[0]);
            if (t[3].GetBoolean())
                EffectHandlers.AddEffect(c, 0x4E, 0, 0, false);
            int spell = t[1].GetInt32();
            var (spells, _, _) = Spells([c], t[4].GetUInt32(), true);
            spells.UsingItem = t[2].GetInt32() != 0;
            Assert.Equal((spell, t[5].GetInt32()), (spell, spells.Duration(spell)));
            Assert.Equal((spell, t[6].GetInt32()), (spell, (byte)spells.Range(spell)));
        }
    }

    /// <summary>Every line a routine passes stands in the program's texts, so no module shows our wording by accident.</summary>
    [DkkFact]
    public void Every_spell_line_is_in_the_catalogue()
    {
        var texts = DkkProgram.Open(DkkData.Open())!.Texts();
        Assert.All(DkkSpellTexts.All, k => Assert.False(string.IsNullOrWhiteSpace(texts.GetValueOrDefault(k)), k));
        var missing = Enumerable.Range(1, FightSpells.DkkLastSpell).Select(s => (s, Key: FightSpells.DkkSpellText(s))).Where(x => x.Key is not null)
            .SelectMany(x => x.Key!.Split('+').Select(k => (x.s, k))).Where(x => !texts.ContainsKey(x.k)).ToList();
        Assert.True(missing.Count == 0, string.Join(", ", missing));
    }
}
