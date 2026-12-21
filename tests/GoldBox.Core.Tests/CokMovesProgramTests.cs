using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK v1.2's enemy count and one-square move against the program (tools/scripts/cok_c4_moves_oracle.py, fixture
/// cok/program-v1.2/c4_moves.json, s221 lane C4): the count <c>tpov_00e6:26e2</c> (<see cref="CombatMap.CountTargets"/>
/// with the yeller-first step, <see cref="CombatMap.CokYeller"/>) and the move <c>tpov_0088:077a</c> with its guards
/// <c>tpov_0088:068f</c> (<see cref="FightMoves.MoveOneCotab"/>, <see cref="FightMoves.GuardsAttack"/>); the guard's note
/// <c>:19b6</c> and attack <c>:1a45</c> are trapped on both sides.
/// </summary>
public class CokMovesProgramTests
{
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "cok", "program-v1.2", "c4_moves.json");
            if (File.Exists(p))
                return p;
        }
        return null;
    }

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || CokData.Dir is null)
                Skip = "needs the private fixture cok/program-v1.2/c4_moves.json and GOLDBOX_COK_DIR";
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    private sealed class Case
    {
        public required Fight Fight;
        public required CombatMap Map;
        public required List<EclCharacter> All;
        public required List<string> Log;
    }

    private static readonly EclCharacter Scribble = new(new byte[0x199], 0x199, CreatureLayout.Cok);

    private static Case Build(JsonElement k)
    {
        var kit = Kit.Value;
        var map = new CombatMap(kit.Tables) { Cok = true };
        Convert.FromHexString(k.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var all = k.GetProperty("records").EnumerateArray()
            .Select(r => new EclCharacter(Convert.FromHexString(r.GetString()!), 0x199, CreatureLayout.Cok)).ToList();
        var places = k.GetProperty("places").EnumerateArray().ToList();
        for (int i = 0; i < places.Count; i++)
        {
            map.SetSlotCreature(i + 1, all[i]);
            map.SetSlotPosition(i + 1, places[i][0].GetInt32(), places[i][1].GetInt32());
            map.SetSlotSize(i + 1, places[i][2].GetInt32());
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        var rng = new TurboPascalRandom(1);
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty() };
        memory.Party.Members.AddRange(all);
        var eh = new EffectHandlers(rng.Next) { Cotab = true, Cok = true };
        var fight = new Fight(memory, new EncounterState(), kit.Items, rng.Next, new EndActionsController(), map, eh)
        {
            Program = kit.Program,
            Cok = true,
        };
        eh.Attach(fight);
        var combats = k.GetProperty("combats").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
            Convert.FromHexString(combats[i].GetString()!).AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(all[i]).Bytes);
        var effs = k.GetProperty("effects").EnumerateArray().ToList();
        for (int i = 0; i < all.Count; i++)
            foreach (var e in effs[i].EnumerateArray())
            {
                var b = e.EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
                all[i].Effects.Add([b[0], b[1], b[2], b[3], b[4], 0, 0, 0, 0]);
            }
        int y = k.GetProperty("yeller").GetInt32();
        fight.CokYeller = y >= 0 ? all[y] : null;
        return new Case { Fight = fight, Map = map, All = all, Log = [] };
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

    [OracleFact]
    public void Kit_costs_are_the_programs()
    {
        var want = Root.Value.GetProperty("costs").EnumerateArray().Select(x => x.GetInt32()).ToArray();
        Assert.Equal(want, Enumerable.Range(0, want.Length).Select(t => (int)Kit.Value.Tables.Cost(t)).ToArray());
    }

    [OracleFact]
    public void Count_matches_tpov_00e6_26e2()
    {
        var fails = new List<string>();
        int n = 0, swapped = 0;
        foreach (var c in Root.Value.GetProperty("count").EnumerateArray())
        {
            n++;
            var k = Build(c);
            int r = k.Map.CountTargets(k.All[0], c.GetProperty("range").GetInt32());
            var want = c.GetProperty("slots").EnumerateArray().Select(x => x.GetInt32()).ToList();
            Check(fails, n, "count", r, c.GetProperty("result").GetInt32());
            Check(fails, n, "slots", string.Join(",", k.Map.PotentialTargets.Take(r)), string.Join(",", want));
            int y = c.GetProperty("yeller").GetInt32();
            swapped += r > 1 && y > 0 && want[0] == y + 1 && k.All[0].HasEffect(Fight.CokYellEffect) ? 1 : 0;
        }
        Done(fails, n, 400);
        Assert.True(swapped > 5, $"only {swapped} counts with the yeller put first");
    }

    [OracleFact]
    public void Move_matches_tpov_0088_077a()
    {
        var fails = new List<string>();
        int n = 0, guarded = 0, attacks = 0;
        foreach (var c in Root.Value.GetProperty("move").EnumerateArray())
        {
            n++;
            var k = Build(c);
            var all = k.All;
            int kill = c.TryGetProperty("kill", out var kl) ? kl.GetInt32() : -1;
            k.Fight.NoteSeam = (a, d) => k.Log.Add($"note {all.IndexOf(a)} {all.IndexOf(d)}");
            k.Fight.MakeAttackSeam = (a, d, behind) =>
            {
                int i = all.IndexOf(a);
                k.Log.Add($"attack {i} {all.IndexOf(d)} {(behind ? 1 : 0)} {k.Fight.Record(a)[CombatRecord.AttackPhase]} " +
                          $"{a.Record[0x18F]} {a.Record[0x190]}");
                k.Fight.Record(a).Other = Scribble;
                if (kill == i)
                    all[0][FightRules.InPlay] = 0;
                return new FightRules.AttackOutcome(false, d[FightRules.InPlay] == 0, false, 0, 0);
            };
            k.Fight.Moves = new FightMoves(k.Map);
            ((FightMoves)k.Fight.Moves).MoveOneCotab(k.Fight, all[0], c.GetProperty("dir").GetInt32());
            guarded += k.Log.Count > 0 ? 1 : 0;
            attacks += k.Log.Count(l => l.StartsWith("attack"));
            string want = string.Join("; ", c.GetProperty("log").EnumerateArray()
                .Select(e => string.Join(' ', e.EnumerateArray().Select(x => x.ToString()))));
            Check(fails, n, "log", string.Join("; ", k.Log), want);
            Compare(fails, n, c, k);
        }
        Done(fails, n, 400);
        Assert.True(guarded > 10 && attacks > 10, $"only {guarded} guarded moves, {attacks} attacks");
    }

    [OracleFact]
    public void Free_attacks_match_tpov_0088_0986()
    {
        var fails = new List<string>();
        int n = 0, attacks = 0;
        foreach (var c in Root.Value.GetProperty("free").EnumerateArray())
        {
            n++;
            var k = Build(c);
            var all = k.All;
            foreach (var w in c.GetProperty("weapons").EnumerateObject())
                all[int.Parse(w.Name)].Items.Add(Convert.FromHexString(w.Value.GetString()!));
            int kill = c.TryGetProperty("kill", out var kl) ? kl.GetInt32() : -1;
            k.Fight.MakeAttackSeam = (a, d, behind) =>
            {
                int i = all.IndexOf(a);
                k.Log.Add($"attack {i} {all.IndexOf(d)} {(behind ? 1 : 0)} {k.Fight.Record(a)[CombatRecord.AttackPhase]} " +
                          $"{a.Record[0x18F]} {a.Record[0x190]}");
                k.Fight.Record(a).Other = Scribble;
                if (kill == i)
                    all[0][FightRules.InPlay] = 0;
                return new FightRules.AttackOutcome(false, d[FightRules.InPlay] == 0, false, 0, 0);
            };
            k.Fight.PanelShown = m => k.Log.Add($"panel {all.IndexOf(m)}");
            var moves = new FightMoves(k.Map);
            k.Fight.Moves = moves;
            moves.FreeAttacksCotab(k.Fight, all[0], c.GetProperty("dir").GetInt32());
            attacks += k.Log.Count(l => l.StartsWith("attack"));
            string want = string.Join("; ", c.GetProperty("log").EnumerateArray()
                .Select(e => string.Join(' ', e.EnumerateArray().Select(x => x.ToString()))));
            Check(fails, n, "log", string.Join("; ", k.Log), want);
            Compare(fails, n, c, k);
        }
        Done(fails, n, 400);
        Assert.True(attacks > 20, $"only {attacks} free attacks");
    }

    /// <summary>The CoK record's far pointers (effect list +0xE3, next +0x17F, items and combat record to +0x187) are the
    /// program's heap: left out.</summary>
    private static readonly (int From, int To)[] Pointers = [(0xE3, 0xE8), (0x17F, 0x188)];

    private static void Compare(List<string> fails, int n, JsonElement c, Case k)
    {
        var recs = c.GetProperty("records").EnumerateArray().ToList();
        var combats = c.GetProperty("combats").EnumerateArray().ToList();
        for (int i = 0; i < k.All.Count; i++)
        {
            var want = Convert.FromHexString(c.GetProperty("recordsAfter").TryGetProperty(i.ToString(), out var ra)
                ? ra.GetString()! : recs[i].GetString()!);
            var got = (byte[])k.All[i].Record.Clone();
            foreach (var (from, to) in Pointers)
                for (int b = from; b < to; b++)
                    got[b] = want[b];
            if (!got.AsSpan().SequenceEqual(want))
            {
                int at = Enumerable.Range(0, got.Length).First(j => got[j] != want[j]);
                fails.Add($"case {n} record {i}: first difference at +0x{at:X} ({got[at]:x2} vs {want[at]:x2})");
            }
            var wc = Convert.FromHexString(c.GetProperty("combatsAfter").TryGetProperty(i.ToString(), out var ca)
                ? ca.GetString()! : combats[i].GetString()!)[..CombatRecord.Size];
            var gc = (byte[])k.Fight.Record(k.All[i]).Bytes.Clone();
            bool scribbled = wc.AsSpan(0x0A, 4).SequenceEqual(new byte[] { 0x5A, 0xA5, 0x33, 0xCC });
            if (scribbled != ReferenceEquals(k.Fight.Record(k.All[i]).Other, Scribble))
                fails.Add($"case {n} combat {i}: +0x0A {(scribbled ? "scribbled" : "kept")} by the program, not here");
            for (int b = 0x0A; b < 0x0E; b++)
                gc[b] = wc[b] = 0;
            if (!gc.AsSpan().SequenceEqual(wc))
                fails.Add($"case {n} combat {i}: {Convert.ToHexString(gc)} vs {Convert.ToHexString(wc)}");
        }
        var places = c.GetProperty("placesAfter").EnumerateArray().ToList();
        for (int i = 0; i < k.All.Count; i++)
        {
            var (x, y) = k.Map.SlotPosition(i + 1);
            Check(fails, n, $"place {i}", $"{(byte)x},{(byte)y}", $"{places[i][0].GetInt32()},{places[i][1].GetInt32()}");
        }
    }
}
