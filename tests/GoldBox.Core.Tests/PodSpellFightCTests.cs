using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's spell routines tpov_00bb:2860 (34, 91, 101), :35bd (48, 55 through :36ec / :3aa1), :45ec (83), :5eb8 (124)
/// and :62b4 (126) run in a fight against the program: the private fixture <c>pod/program-v1.10/spell_fight-c.json</c>
/// made by <c>tools/scripts/pod_spell_fight_c_oracle.py</c> (s185 lane C), on PodSpellFightTests' made-up combat map.
/// Compared besides that test's records, effects, arena, RandSeed and calls: the cloud list DS:AE5D (each node's bytes
/// +7..+0x1E), the terrain checks tpov_00e2:0caf, each slot's square and size, the aim after, DS:A7D2 and DS:A7DC.
/// </summary>
public sealed class PodSpellFightCTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "spell_fight-c.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || PodRecalcTests.ProgramDs.Value is null)
                Skip = "needs the private fixtures pod/program-v1.10/spell_fight-c.json and recalc.json.gz";
        }
    }

    private const int Rec = 0x1FE;
    private const string Pinned = "34,48,55,83,91,101,124,126";
    private static readonly Lazy<JsonDocument> Doc = new(() => JsonDocument.Parse(File.ReadAllText(File_!)));

    private static readonly Lazy<SpellTable> Table = new(() => SpellTable.FromBytes(
        Convert.FromHexString(Doc.Value.RootElement.GetProperty("table").GetProperty("spells").GetString()!), FightSpells.PodLastId));

    private static readonly Lazy<CombatTables> Tables = new(() => PodFight.Tables(PodRecalcTests.ProgramDs.Value!, fromProgram: true));

    /// <summary>PoD's spell table from DS:6518 as the handlers read it (lane F's handler oracle fixture).</summary>
    private static readonly Lazy<byte[]?> SpellTableBytes = new(() =>
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "pod", "program-v1.10", "handlers.json");
            if (File.Exists(p))
                return Convert.FromHexString(JsonDocument.Parse(File.ReadAllText(p)).RootElement.GetProperty("spellTable").GetString()!);
        }
        return null;
    });

    private static EclCharacter Load(JsonElement c)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), Rec, CreatureLayout.Pod);
        if (c.TryGetProperty("effects", out var efs))
            foreach (var e in efs.EnumerateArray())
            {
                var r = new byte[EclCharacter.EffectRecordSize];
                Convert.FromHexString(e.GetString()!).CopyTo(r, 0);
                x.Effects.Add(r);
            }
        return x;
    }

    private static List<string> Run(JsonElement k, bool fixedWay = false)
    {
        int sp = k.GetProperty("spell").GetInt32();
        var all = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var memory = new EclMemory(profile: EclProfiles.Pod110) { Party = new EclParty { CurrentIndex = 0 } };
        Convert.FromHexString(k.GetProperty("area").GetString()!).CopyTo(memory.PodGlobals);
        int cur = k.GetProperty("current").GetInt32();
        var fx = new EffectHandlers(rng.Next) { Cotab = true, Sotsb = true, PodRolls = true, CurrentCharacter = () => all[cur] };
        fx.List = () => all;
        var spells = new FightSpells(Table.Value, fx, rng.Next) { Pod = true, Cotab = true, PodMemory = memory };
        spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
        var log = new List<string>();
        spells.PodRecalc = (flag, c) => log.Add($"e2:186e {all.IndexOf(c)} {flag}");
        spells.PodHeal = (c, amount, flag) =>
        {
            log.Add($"e2:212c {all.IndexOf(c)} {amount} {flag}");
            return true;
        };
        var map = new CombatMap(Tables.Value) { Sotsb = true, Pod = true };
        Array.Fill(map.Arena.Bytes, (byte)k.GetProperty("ground").GetInt32(), CombatArena.HeaderSize,
            CombatArena.Size - CombatArena.HeaderSize);
        foreach (var c in k.GetProperty("cells").EnumerateArray())
            map.Arena[c[0].GetInt32(), c[1].GetInt32()] = (byte)c[2].GetInt32();
        var sq = k.GetProperty("squares").EnumerateArray().ToList();
        var sizes = k.TryGetProperty("sizes", out var sz) ? sz.EnumerateArray().Select(s => s.GetInt32()).ToList() : null;
        for (int i = 0; i < all.Count; i++)
        {
            memory.Party.Members.Add(all[i]);
            map.SetSlotCreature(i + 1, all[i]);
            map.SetSlotPosition(i + 1, sq[i][0].GetInt32(), sq[i][1].GetInt32());
            map.SetSlotSize(i + 1, sizes?[i] ?? 1);
        }
        map.SlotCount = all.Count;
        map.Rebuild();
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 256]), rng.Next,
            new EndActionsController(), map, fx) { Program = FightProgram.Cotab, Sotsb = true, Pod = true };
        fight.Spells = spells;
        map.State = fight.State;
        fx.LeaveMap = c => log.Add($"leave {all.IndexOf(c)}");
        fight.State.Current = all[cur];
        fx.InCombat = true;
        var pod = fx.UsePodEngine();
        pod.Mode = 5;
        pod.SpellTable = SpellTableBytes.Value;
        var aim = k.GetProperty("aim");
        spells.Aim = (aim[0].GetInt32(), aim[1].GetInt32());
        spells.BindFight(fight);
        spells.CotabAsProgram = !fixedWay; // Dimension Door onto a taken square and the cone's listing flag as the program's
        spells.PodTerrainSeen = c => log.Add($"e2:0caf {all.IndexOf(c)} 1 0");
        foreach (var t in k.GetProperty("targets").EnumerateArray())
            spells.Targets.Add(all[t.GetInt32()]);
        fx.Cells.Spell = (byte)sp;
        var before = all.Select(c => (byte[])c.Record.Clone()).ToList();
        var arenaBefore = (byte[])map.Arena.Bytes.Clone();
        try
        {
            spells.Routine(sp, all[cur]);
            if (k.GetProperty("kind").GetString() == "fight2")
            {
                var a2 = k.GetProperty("aim2");
                spells.Aim = (a2[0].GetInt32(), a2[1].GetInt32());
                spells.Routine(sp, all[cur]);
            }
        }
        catch (Exception x)
        {
            return [$"{x.GetType().Name}: {x.Message}"];
        }
        if (fixedWay)
        {
            // the fixes: Dimension Door onto a taken square leaves the caster where it was; 126 at the map's edge ends
            var (fx0, fy0) = (sq[cur][0].GetInt32(), sq[cur][1].GetInt32());
            if (sp == 83 && map.SlotSize(cur + 1) == 0)
                return [$"83 fixed: the caster's slot has size 0"];
            if (sp == 83 && map.SlotPosition(cur + 1) != (fx0, fy0) && map.SlotPosition(cur + 1) != ((sbyte)(byte)aim[0].GetInt32(), (sbyte)(byte)aim[1].GetInt32()))
                return [$"83 fixed: the caster moved elsewhere"];
            return spells.Diagnostics.Any(d => d.Contains("never ends", StringComparison.Ordinal)) ? ["126 fixed: stopped"] : [];
        }
        var res = k.GetProperty("result");
        var diffs = new List<string>();
        var cs = res.GetProperty("creatures");
        for (int i = 0; i < all.Count; i++)
        {
            var want = (byte[])before[i].Clone();
            foreach (var ch in cs[i].GetProperty("changed").EnumerateArray())
                want[ch[0].GetInt32()] = (byte)ch[1].GetInt32();
            var have = all[i].Record;
            var diff = Enumerable.Range(0, Rec).Where(j => j is < 0x143 or >= 0x147 && j is < 0x1E3 or >= 0x1EB && have[j] != want[j]).ToList();
            if (diff.Count > 0)
                diffs.Add($"creature {i} bytes " + string.Join(" ", diff.Take(6).Select(j => $"{j:X}:{have[j]:X2}/{want[j]:X2}")));
            string effects = string.Join(" ", all[i].Effects.Select(e => Convert.ToHexString(e, 0, 5).ToLowerInvariant()));
            string wantEffects = string.Join(" ", cs[i].GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
            if (effects != wantEffects)
                diffs.Add($"creature {i} effects {effects} vs {wantEffects}");
        }
        var arena = map.Arena.Bytes;
        var changed = new List<string>();
        for (int i = CombatArena.HeaderSize; i < CombatArena.Size; i++)
            if (arena[i] != arenaBefore[i])
                changed.Add($"{(i - CombatArena.HeaderSize) % CombatArena.Width},{(i - CombatArena.HeaderSize) / CombatArena.Width},{arena[i]}");
        var wantArena = res.GetProperty("arena").EnumerateArray().Select(c => $"{c[0]},{c[1]},{c[2]}").ToList();
        if (!wantArena.SequenceEqual(changed))
            diffs.Add($"arena {string.Join(" ", changed)} vs {string.Join(" ", wantArena)}");
        var wantCalls = res.GetProperty("log").EnumerateArray().Select(x => x.GetString()!)
            .Where(x => x.StartsWith("e2:") || x.StartsWith("leave")).ToList();
        if (!log.SequenceEqual(wantCalls))
            diffs.Add($"calls [{string.Join(",", log)}] vs [{string.Join(",", wantCalls)}]");
        // the cloud list DS:AE5D: caster, then the node's bytes +7..+0x1E
        var clouds = map.PodClouds.Select(cl =>
        {
            var b = new List<int> { all.IndexOf(cl.Caster), 0 };
            b.AddRange(cl.Under.Skip(1).Select(x => (int)x));
            b.AddRange(cl.Used.Skip(1).Select(x => x ? 1 : 0));
            b.AddRange([(byte)cl.X, (byte)cl.Y, cl.PodRounds, cl.PodLevel, cl.PodTerrain]);
            return string.Join(" ", b);
        }).ToList();
        // the oracle's +7 is the next pointer's last byte (its segment's high byte): not compared
        var wantClouds = res.GetProperty("clouds").EnumerateArray()
            .Select(c => string.Join(" ", c.EnumerateArray().Select((v, i) => i == 1 ? 0 : v.GetInt32()))).ToList();
        if (!clouds.SequenceEqual(wantClouds))
            diffs.Add($"clouds [{string.Join("|", clouds)}] vs [{string.Join("|", wantClouds)}]");
        var slots = Enumerable.Range(1, all.Count).Select(s => $"{(byte)map.SlotPosition(s).X},{(byte)map.SlotPosition(s).Y},{map.SlotSize(s)}").ToList();
        var wantSlots = res.GetProperty("slots").EnumerateArray().Select(s => $"{s[0]},{s[1]},{s[2]}").ToList();
        if (!slots.SequenceEqual(wantSlots))
            diffs.Add($"slots {string.Join(" ", slots)} vs {string.Join(" ", wantSlots)}");
        var aimAfter = res.GetProperty("aimAfter");
        if ((byte)spells.Aim.X != aimAfter[0].GetInt32() || (byte)spells.Aim.Y != aimAfter[1].GetInt32())
            diffs.Add($"aim {(byte)spells.Aim.X},{(byte)spells.Aim.Y} vs {aimAfter[0]},{aimAfter[1]}");
        if (sp is 124 && (fight.State.DamageFlags != res.GetProperty("a7d2").GetInt32() || spells.PodA7DC != res.GetProperty("a7dc").GetInt32()))
            diffs.Add($"A7D2 {fight.State.DamageFlags} A7DC {spells.PodA7DC} vs {res.GetProperty("a7d2")} {res.GetProperty("a7dc")}");
        if (rng.Seed != res.GetProperty("seedAfter").GetUInt32())
            diffs.Add("seed");
        if (diffs.Count > 0)
            diffs.Add($"[T {string.Join(",", spells.Targets.Select(t => all.IndexOf(t!)))} D {string.Join(";", fx.Diagnostics.Concat(spells.Diagnostics).Take(3))}]");
        return diffs;
    }

    /// <summary>PoD: the routines of lane C in a fight against the program; each id compared on at least 8 cases, and
    /// the cases not vacuous (126 places none, one and two; 83 lands on free and taken squares; clouds over creatures and
    /// over an older cloud).</summary>
    [OracleFact]
    public void Lane_c_routines_in_a_fight_match_the_program()
    {
        var fails = new List<string>();
        var compared = new SortedDictionary<int, int>();
        var errors = new SortedDictionary<int, int>();
        foreach (var k in Doc.Value.RootElement.GetProperty("cases").EnumerateArray())
        {
            int sp = k.GetProperty("spell").GetInt32();
            if (k.GetProperty("result").TryGetProperty("error", out _))
            {
                errors[sp] = errors.GetValueOrDefault(sp) + 1; // 126 at the map's edge: the program never ends (fixed)
                continue;
            }
            compared[sp] = compared.GetValueOrDefault(sp) + 1;
            var diffs = Run(k);
            if (diffs.Count > 0)
                fails.Add($"spell {sp}: " + string.Join("; ", diffs));
        }
        string summary = $"compared {string.Join(",", compared.Select(x => $"{x.Key}:{x.Value}"))} errors {string.Join(",", errors.Select(x => $"{x.Key}:{x.Value}"))}";
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n{summary}\n" + string.Join("\n", fails.Take(40)));
        Assert.Equal(Pinned, string.Join(",", compared.Keys));
        Assert.True(compared.Values.All(n => n >= 8), summary);
        Assert.True(errors.Keys.All(k => k == 126), summary);
    }

    /// <summary>The fixed ways: Dimension Door onto a taken square keeps the caster on the map (where it was); 126 with a
    /// creature at the map's edge ends (the program's case never returns: kept in the fixture with its error).</summary>
    [OracleFact]
    public void Lane_c_fixes_end_and_keep_the_caster_on_the_map()
    {
        int blocked = 0, edge = 0;
        foreach (var k in Doc.Value.RootElement.GetProperty("cases").EnumerateArray())
        {
            int sp = k.GetProperty("spell").GetInt32();
            if (sp is not (83 or 126))
                continue;
            var res = k.GetProperty("result");
            if (res.TryGetProperty("error", out _))
                edge++;
            else if (sp == 83 && res.GetProperty("slots")[k.GetProperty("current").GetInt32()][2].GetInt32() == 0)
                blocked++;
            else
                continue;
            var d = Run(k, fixedWay: true);
            Assert.True(d.Count == 0, $"spell {sp}: {string.Join("; ", d)}");
        }
        Assert.True(blocked >= 3 && edge >= 1, $"blocked {blocked}, edge {edge}");
    }
}
