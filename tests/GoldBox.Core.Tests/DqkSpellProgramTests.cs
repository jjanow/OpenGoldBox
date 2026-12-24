using System.IO.Compression;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;

namespace GoldBox.Core.Tests;

/// <summary>
/// The Dark Queen's spells against the program's own routines: the private fixture <c>dqk/program-v1.1/spells.json.gz</c> of
/// <c>tools/scripts/dqk_spell_oracle.py</c> (its notes say what both sides leave out). Compared: every record and effect list, the arena,
/// the draws, and the calls and her own lines in order. The spell table, map tables and texts are the game folder's, as in play.
/// </summary>
public sealed class DqkSpellProgramTests
{
    private static string? Fixture()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Path.Combine(d.FullName, "tests", "fixtures-private", "dqk", "program-v1.1", "spells.json.gz") is var p && File.Exists(p))
                return p;
        return null;
    }

    private sealed class ProgramFactAttribute : FactAttribute
    {
        public ProgramFactAttribute() => Skip = Fixture() is null ? "needs the private fixture tests/fixtures-private/dqk/program-v1.1/spells.json.gz"
            : DqkData.Dir is null ? "needs GOLDBOX_DQK_DIR" : null;
    }

    private static readonly Lazy<JsonDocument> Doc = new(() =>
    {
        using var z = new GZipStream(File.OpenRead(Fixture()!), CompressionMode.Decompress);
        return JsonDocument.Parse(z);
    });

    private static readonly Lazy<FightKit> Kit = new(() => DqkFight.Kit(new DqkGameDirectory(DqkData.Dir!))!);
    private static readonly Lazy<byte[]> Segment = new(() => DqkRules.SegmentOf(new DqkGameDirectory(DqkData.Dir!))!);
    private static readonly Lazy<Dictionary<string, string>> Texts = new(() => DqkTextCatalog.Read(DqkData.Open().Read("DQK.EXE")!, DqkRelease.All[0]));

    private static IEnumerable<JsonElement> Cases(string kind) =>
        Doc.Value.RootElement.GetProperty("cases").EnumerateArray().Where(k => k.GetProperty("kind").GetString() == kind);

    private static EclCharacter Load(JsonElement c)
    {
        var x = new EclCharacter(Convert.FromHexString(c.GetProperty("record").GetString()!), DqkRecord.Size, CreatureLayout.Dqk);
        foreach (var e in c.GetProperty("effects").EnumerateArray())
        {
            var node = new byte[EclCharacter.EffectRecordSize];
            Convert.FromHexString(e.GetString()!).CopyTo(node, 0);
            x.Effects.Add(node);
        }
        return x;
    }

    private sealed class Bench
    {
        public required List<EclCharacter> All;
        public required TurboPascalRandom Rng;
        public required FightSpells Spells;
        public required EffectHandlers Fx;
        public required EclCharacter Current;
        public CombatMap? Map;
        public Fight? Fight;
        public readonly List<string> Log = [];
    }

    private static Bench Set(JsonElement k)
    {
        var all = k.GetProperty("creatures").EnumerateArray().Select(Load).ToList();
        var rng = new TurboPascalRandom(k.GetProperty("seed").GetUInt32());
        var memory = new EclMemory(profile: EclProfiles.Dqk11) { Party = new EclParty { CurrentIndex = k.GetProperty("current").GetInt32() } };
        foreach (var g in k.GetProperty("globals").EnumerateArray())
            memory.PodGlobals[g[0].GetInt32() - 1] = g[1].GetByte();
        memory.Party.Members.AddRange(all);
        var cur = all[k.GetProperty("current").GetInt32()];
        var kit = Kit.Value;
        var fx = new EffectHandlers(rng.Next) { Cotab = true, Sotsb = true, PodRolls = true, Dqk = true, CurrentCharacter = () => cur, List = () => all, Session = memory };
        fx.UsePodEngine();
        var spells = new FightSpells(kit.Spells, fx, rng.Next) { Pod = true, Dqk = true, Cotab = true, PodMemory = memory };
        spells.UsingItem = k.GetProperty("item").GetInt32() != 0;
        var b = new Bench { All = all, Rng = rng, Spells = spells, Fx = fx, Current = cur };
        void Say(EclCharacter c, string? key)
        {
            if (key?.Contains("dqk:", StringComparison.Ordinal) == true)
                b.Log.Add($"say {all.IndexOf(c)} {string.Concat(key.Split('+').Select(p => Texts.Value[p]))}");
        }
        spells.PodRecalc = (flag, c) => b.Log.Add($"recalc {flag} {all.IndexOf(c)}");
        spells.PodHeal = (c, amount, flag) => PodRecalc.Heal(c, amount, flag != 0, fx.InCombat);
        if (k.GetProperty("spell").GetInt32() == 102)
            spells.PodWire(new PodRecalc(Segment.Value, PodTables.Dqk)); // as FightKit.PodWiring.cs does for a fight and PodHostScreens for the camp
        fx.Recalculate = c => b.Log.Add($"stat {all.IndexOf(c)}");
        fx.LeaveMap = c => b.Log.Add($"leave {all.IndexOf(c)}");
        fx.HandlersObservedOnly = true;
        fx.HandlerObserver = (id, c, _, removed) => b.Log.Add($"handler {id} {all.IndexOf(c)} {(removed ? 1 : 0)}");
        fx.Event += (c, _) => Say(c, fx.StatusText ?? fx.EffectText);
        spells.Event += (c, _, e) =>
        {
            if (e == EffectEvent.Healed && spells.PodLineText is null)
                b.Log.Add($"healed {all.IndexOf(c)}");
            Say(c, spells.PodLineText);
        };
        spells.CotabMenu = (_, n) => n == 0 ? k.GetProperty("menu").GetInt32() == 0 ? 'H' : 'C' : 'Y';
        spells.CotabAsProgram = true;
        foreach (var t in k.GetProperty("targets").EnumerateArray())
            spells.Targets.Add(all[t.GetInt32()]);
        fx.Cells.Spell = k.GetProperty("spell").GetByte();
        for (int kind = 0; kind < 3; kind++)
            foreach (var t in k.GetProperty("blasts")[kind].EnumerateArray())
                fx.DqkWaitingBlasts[kind].Add(all[t.GetInt32()]);
        if (!k.GetProperty("fight").GetBoolean() || !k.TryGetProperty("squares", out var sq))
        {
            fx.InCombat = k.GetProperty("fight").GetBoolean();
            return b;
        }
        var map = b.Map = new CombatMap(kit.Tables) { Sotsb = true, Pod = true };
        Array.Fill(map.Arena.Bytes, k.GetProperty("ground").GetByte(), CombatArena.HeaderSize, CombatArena.Size - CombatArena.HeaderSize);
        foreach (var c in k.GetProperty("cells").EnumerateArray())
            map.Arena[c[0].GetInt32(), c[1].GetInt32()] = c[2].GetByte();
        for (int i = 0; i < all.Count; i++)
        {
            map.SetSlotCreature(i + 1, all[i]);
            map.SetSlotPosition(i + 1, sq[i][0].GetInt32(), sq[i][1].GetInt32());
            map.SetSlotSize(i + 1, all[i].Record[DqkRecord.Status] == 9 ? 0 : 1); // one who waits outside the fight is on no square, as on the other side
        }
        map.SlotCount = all.Count;
        map.Rebuild();
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 256]), rng.Next, new EndActionsController(), map, fx)
            { Program = FightProgram.Cotab, Sotsb = true, Pod = true, Spells = spells };
        b.Fight = fight;
        map.State = fight.State;
        fight.State.Current = cur;
        fx.InCombat = true;
        spells.BindFight(fight);
        spells.Aim = (k.GetProperty("aim")[0].GetInt32(), k.GetProperty("aim")[1].GetInt32());
        for (int i = 0; i < all.Count; i++)
            if (k.GetProperty("creatures")[i].GetProperty("other") is { ValueKind: JsonValueKind.Number } o)
                fight.State.Record(all[i]).Other = all[o.GetInt32()];
        return b;
    }

    /// <summary>Lines of the shared engine, worded by the shell and so not compared.</summary>
    private static readonly HashSet<string> Shared = [];

    private static List<string>? Compare(JsonElement k)
    {
        var b = Set(k);
        int spell = k.GetProperty("spell").GetInt32();
        var arena = (byte[]?)b.Map?.Arena.Bytes.Clone();
        int facing = -1;
        var before = b.All.Select(c => (byte[])c.Record.Clone()).ToList();
        try
        {
            if (k.TryGetProperty("before", out var before34)) // a cloud for Dispel Magic, made by the spell itself
            {
                b.Spells.PodDispelCloudAsProgram = true;
                b.Fx.Cells.Spell = before34.GetByte();
                b.Spells.Routine(before34.GetInt32(), b.Current);
                b.Fx.Cells.Spell = (byte)spell;
            }
            if (k.GetProperty("kind").GetString() == "cast")
            {
                var fight = b.Fight!;
                b.Spells.CastNow(fight, b.Current, spell, () => k.GetProperty("pick").GetInt32() != 0);
                facing = fight.Record(b.Current)[CombatRecord.Facing];
            }
            else if (spell == 0)
                b.Spells.DqkBlasts();
            else
                b.Spells.Routine(spell, b.Current);
        }
        catch (Exception x) when (x is not OutOfMemoryException)
        {
            return [x.ToString()[..Math.Min(600, x.ToString().Length)]];
        }
        if (spell is 84 or 92 && b.Spells.Diagnostics.Any(d => d.Contains("stack residue", StringComparison.Ordinal)))
            return null; // the cone's second and third line start from an unset byte when nobody stands on the first (logged for Curse)
        if (spell is 51 or 129 && b.Map is { } bolt && bolt.Position(b.Current) is var own && own == ((byte)k.GetProperty("aim")[0].GetInt32(), (byte)k.GetProperty("aim")[1].GetInt32()))
            return null; // a bolt at the caster's own square: the program's first line reads an unset byte
        if (spell == 35 && b.Spells.Targets[0] is { } weak && Enumerable.Range(0, 7).All(j => (sbyte)weak[0xA5 + j] <= 0))
            return null; // one without a class gains as a fighter in ours (docs/re/original-bugs.md, Pools)
        var diffs = new List<string>();
        var r = k.GetProperty("result");
        for (int i = 0; i < b.All.Count; i++)
        {
            var want = before[i];
            var c = r.GetProperty("creatures")[i];
            foreach (var ch in c.GetProperty("changed").EnumerateArray())
                want[ch[0].GetInt32()] = ch[1].GetByte();
            bool mind = k.GetProperty("creatures")[i].GetProperty("effects").EnumerateArray().Any(e => e.GetString()!.StartsWith("44", StringComparison.Ordinal));
            if (mind) // a feeblemind that ends: ours recalculates abilities 1 and 2 on the spot
                (want[0x7B], want[0x7D]) = (b.All[i].Record[0x7B], b.All[i].Record[0x7D]);
            if (spell == 102 && b.All[i].Record[DqkRecord.KnightOrder] == 2 && b.All[i].Record[0xA6] != 0)
                want[0xCD] = b.All[i].Record[0xCD]; // the Sword knight's ready flag is mended (PodTraining.FaithfulReadyFlag)
            var bytes = Enumerable.Range(0x44, DqkRecord.Size - 0x44).Where(j => want[j] != b.All[i].Record[j]).ToList();
            if (bytes.Count > 0)
                diffs.Add($"creature {i} " + string.Join(" ", bytes.Take(6).Select(j => $"{j:X}:{b.All[i].Record[j]:X2}/{want[j]:X2}")));
            string ours = string.Join(" ", b.All[i].Effects.Select(e => Convert.ToHexStringLower(e, 0, 5)));
            string theirs = string.Join(" ", c.GetProperty("effects").EnumerateArray().Select(e => e.GetString()));
            if (ours != theirs)
                diffs.Add($"creature {i} effects {ours} | {theirs}");
        }
        if (spell == 126 && b.Map is { } gate)
            for (int i = 0; i < b.All.Count; i++)
            {
                var slot = r.GetProperty("slots")[i];
                if (gate.SlotPosition(i + 1) is var at && (at.X, at.Y) != (slot[0].GetInt32(), slot[1].GetInt32()))
                    diffs.Add($"creature {i} at {at} | {slot}");
            }
        if (b.Map is { } map)
        {
            var cells = Enumerable.Range(0, 1250).Where(i => map.Arena.Bytes[i + CombatArena.HeaderSize] != arena![i + CombatArena.HeaderSize])
                .Select(i => $"{i % 50},{i / 50},{map.Arena.Bytes[i + CombatArena.HeaderSize]}").ToList();
            var want = r.GetProperty("arena").EnumerateArray().Select(c => $"{c[0]},{c[1]},{c[2]}").ToList();
            if (!cells.SequenceEqual(want))
                diffs.Add($"arena {string.Join(" ", cells)} | {string.Join(" ", want)}");
        }
        bool feeble = k.GetProperty("creatures").EnumerateArray().Any(c => c.GetProperty("effects").EnumerateArray()
            .Any(e => e.GetString()!.StartsWith("44", StringComparison.Ordinal)));
        var log = r.GetProperty("log").EnumerateArray().Select(l => l.GetString()!).ToList();
        string Calls(IEnumerable<string> l) => string.Join(", ", l.Where(x => !(feeble && x.StartsWith("recalc", StringComparison.Ordinal)) && !x.StartsWith("say", StringComparison.Ordinal)));
        if (Calls(log) != Calls(b.Log))
            diffs.Add($"calls {Calls(b.Log)} | {Calls(log)}");
        var known = Lines.Value;
        string Says(IEnumerable<string> l) => string.Join(", ", l.Where(x => x.StartsWith("say", StringComparison.Ordinal))
            .Select(x => x.Split(' ', 3)[2]).Where(known.Contains));
        if (Says(log) != Says(b.Log))
            diffs.Add($"lines {Says(b.Log)} | {Says(log)}");
        // 124 turns the caster itself, by a direction its routine never set
        if (facing >= 0 && spell != 124 && facing != r.GetProperty("facing").GetInt32())
            diffs.Add($"facing {facing} | {r.GetProperty("facing")}");
        if (b.Rng.Seed != r.GetProperty("seed").GetUInt32())
            diffs.Add("draws");
        if (diffs.Count > 0)
            diffs.Add($"[case {k.GetProperty("n")}, fight {k.GetProperty("fight")}, item {k.GetProperty("item")}, targets {k.GetProperty("targets")}, "
                + $"{string.Join("; ", b.Fx.Diagnostics.Concat(b.Spells.Diagnostics).Take(3))}]");
        return diffs;
    }

    /// <summary>The lines her routines pass themselves (<see cref="FightSpells.DqkSpellLines"/> and its neighbours).</summary>
    private static readonly Lazy<HashSet<string>> Lines = new(() =>
        [.. FightSpells.DqkSpellLines.Values.Concat(FightSpells.DqkLines.Values).Concat(FightSpells.DqkOwnLines)
            .Select(v => string.Concat(v.Split('+').Select(p => Texts.Value[PodEffectTexts.Key("dqk:" + p)]))).Except(Shared)]);

    [ProgramFact]
    public void Routines_match_the_program()
    {
        var fails = new List<string>();
        var compared = new SortedDictionary<int, int>();
        foreach (var k in Cases("routine"))
        {
            int spell = k.GetProperty("spell").GetInt32();
            Assert.False(k.GetProperty("result").TryGetProperty("error", out var e), $"spell {spell}: {e}");
            if (Compare(k) is not { } diffs)
                continue;
            compared[spell] = compared.GetValueOrDefault(spell) + 1;
            if (diffs.Count > 0)
                fails.Add($"spell {spell}: " + string.Join("\n    ", diffs));
        }
        var by = fails.GroupBy(f => f[..f.IndexOf(':')]).Select(g => $"{g.Key[6..]}x{g.Count()}");
        Assert.True(fails.Count == 0, $"{fails.Count} differ ({string.Join(" ", by)})\n" + string.Join("\n",
            fails.GroupBy(f => f[..f.IndexOf(':')]).SelectMany(g => g.Take(2))));
        Assert.Equal(Enumerable.Range(0, 141).Except([65, 95, 97, 99]), compared.Keys);
        Assert.All(compared, c => Assert.True(c.Value >= (c.Key is 84 or 92 ? 6 : 12), $"spell {c.Key}: {c.Value} cases"));
    }

    /// <summary>0x5B73B in a fight, whole: who is refused (nobody, feebleminded ones cast too), the facing, the invisibility, the lost spell, the
    /// routine and the blasts; the pick is answered, and one that fails loses the spell.</summary>
    [ProgramFact]
    public void Casts_in_a_fight_match_the_program()
    {
        var fails = new List<string>();
        int compared = 0, mindless = 0;
        foreach (var k in Cases("cast"))
        {
            Assert.False(k.GetProperty("result").TryGetProperty("error", out var e), $"{k.GetProperty("spell")}: {e}");
            if (Compare(k) is not { } diffs)
                continue;
            compared++;
            if (k.GetProperty("creatures")[k.GetProperty("current").GetInt32()].GetProperty("effects").EnumerateArray().Any(x => x.GetString()!.StartsWith("44", StringComparison.Ordinal)))
                mindless++;
            if (diffs.Count > 0)
                fails.Add($"spell {k.GetProperty("spell")}: " + string.Join("\n    ", diffs));
        }
        Assert.True(fails.Count == 0, $"{fails.Count} of {compared} differ\n" + string.Join("\n", fails.Take(12)));
        Assert.True(compared > 500 && mindless > 100, $"{compared} cases, {mindless} feebleminded");
    }

    [ProgramFact]
    public void Level_range_duration_and_who_may_cast_match_the_program()
    {
        var fails = new List<string>();
        int cases = 0;
        foreach (string kind in (string[])["level", "can", "range", "duration"])
            foreach (var k in Cases(kind))
            {
                cases++;
                var b = Set(k);
                int spell = k.GetProperty("spell").GetInt32(), n = k.GetProperty("n").GetInt32();
                var r = k.GetProperty("result");
                int want = kind == "can" ? r.GetInt32() : r[0].GetInt32();
                int have = kind switch
                {
                    "level" => FightSpells.DqkCasterLevel(b.Current, Kit.Value.Spells[spell].CastClass, b.Spells.UsingItem, n % 2 == 1, b.Fx.Session),
                    "can" => b.Spells.PodCanCast(spell, b.Current, k.GetProperty("scroll").GetInt32() != 0, k.GetProperty("fight").GetBoolean()) ? 1 : 0,
                    "range" => b.Spells.Range(spell),
                    _ => b.Spells.Duration(spell),
                };
                if (kind == "can" && spell == 128)
                    continue; // the program looks up spell & 0x7F: no spell 0
                if (want != have || (kind != "can" && b.Rng.Seed != r[1].GetUInt32()))
                    fails.Add($"{kind} {spell} case {n}: {have} | {want}");
            }
        Assert.True(fails.Count == 0, $"{fails.Count} of {cases} differ\n" + string.Join("\n", fails.Take(40)));
        Assert.Equal(4 * 136 * 8, cases);
    }
}
