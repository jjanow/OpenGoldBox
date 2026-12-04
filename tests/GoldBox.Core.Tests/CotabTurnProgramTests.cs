using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's turn undead (<c>tpov_008d:1228</c> with its target test <c>:1433</c>) against the program itself: the private
/// fixture <c>cotab/turn-oracle.json</c> (<c>tools/scripts/cotab_turn_oracle.py</c>, docs/re/cotab-fight.md "Turn
/// undead") holds made-up records and combat maps run under emulation, the enemies-in-range count and the area search
/// run as they are. <see cref="TurnUndead.Run"/> on a <see cref="FightProgram.Cotab"/> fight with the module kit's
/// table must give the same records, combat records, messages and RandSeed.
/// </summary>
public class CotabTurnProgramTests
{
    private static readonly string? File_ = CotabData.Fixtures is { } d ? Path.Combine(d, "turn-oracle.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture cotab/turn-oracle.json";
            else if (CotabData.Dir is null)
                Skip = "needs GOLDBOX_COTAB_DIR";
        }
    }

    private static readonly Lazy<FightKit> Kit = new(() => PorFight.Kit(new CotabGameDirectory(CotabData.Dir!))!);

    private static EclCharacter Curse() => new(null, 0x1A6, CreatureLayout.Cotab);

    /// <summary>The column: the cleric level plus the old one when the second class passed it; a former cleric's
    /// level 1–8 is its column (the program takes +0x109 alone there: column 0, fixed).</summary>
    [Theory]
    [InlineData(5, 0, 0, 0, 5, 5)]
    [InlineData(9, 0, 0, 0, 9, 9)]
    [InlineData(14, 0, 0, 0, 10, 10)]
    [InlineData(0, 0, 0, 0, 10, 10)]
    [InlineData(0, 6, 3, 7, 6, 0)]      // human (0x74 = 7), fighter 7 past the old cleric 6 (+0xE6 = 3 < 7)
    [InlineData(3, 4, 2, 7, 7, 3)]
    [InlineData(5, 6, 3, 7, 9, 9)]
    [InlineData(0, 6, 9, 7, 10, 10)]    // the new class not past the level at the change: the old level does not count
    public void Column_counts_the_old_cleric_level(byte cleric, byte old, byte atChange, byte fighter, int fixedColumn,
        int programColumn)
    {
        var c = Curse();
        c[0x74] = 7;
        c[0x109] = cleric;
        c[0x111] = old;
        c[0xE6] = atChange;
        c[0x10B] = fighter;
        if (cleric == 0 && fighter == 0)
            c[0x10B] = 1;
        Assert.Equal(fixedColumn, TurnUndead.ColumnCotab(c));
        Assert.Equal(programColumn, TurnUndead.ColumnCotab(c, asProgram: true));
    }

    [OracleFact]
    public void Turning_matches_tpov_008d_1228()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0, skipped = 0, hits = 0;
        var fails = new List<string>();
        var kit = Kit.Value;
        foreach (var k in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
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
            var fight = new Fight(new EclMemory(), new EncounterState(), kit.Items, rng.Next, new EndActionsController(), map)
            {
                Program = FightProgram.Cotab,
            };
            map.State = fight.State;
            var combats = k.GetProperty("combats").EnumerateArray().ToList();
            for (int i = 0; i < all.Count; i++)
                Convert.FromHexString(combats[i].GetString()!).AsSpan(0, CombatRecord.Size).CopyTo(fight.Record(all[i]).Bytes);
            var me = all[0];
            fight.State.Current = me;
            // The program's column; one outside the bytes the table carries (a negative cleric level) is not run.
            int col = TurnUndead.ColumnCotab(me, asProgram: true);
            if (col < 0)
            {
                skipped++;
                continue;
            }
            var log = new List<string>();
            TurnUndead.Run(fight, me, kit.TurnUndead, (note, who) => log.Add(note switch
            {
                FightNotice.TurnsUndead or FightNotice.Destroyed => $"msg {all.IndexOf(who!)}",
                FightNotice.Turned => $"turned {all.IndexOf(who!)}",
                _ => "note",
            }), _ => col);
            var want = k.GetProperty("log").EnumerateArray()
                .Where(e => e[0].GetString() is "msg" or "turned" or "note")
                .Select(e => e.GetArrayLength() > 1 ? $"{e[0].GetString()} {e[1].GetInt32()}" : e[0].GetString()!).ToList();
            if (!log.SequenceEqual(want))
                fails.Add($"case {n} log: {string.Join(",", log)} vs {string.Join(",", want)}");
            var recs = k.GetProperty("recordsAfter");
            var cAfter = k.GetProperty("combatsAfter");
            for (int i = 0; i < all.Count; i++)
            {
                string wantRec = recs.TryGetProperty(i.ToString(), out var r) ? r.GetString()! : k.GetProperty("records")[i].GetString()!;
                string gotRec = Convert.ToHexString(all[i].Record).ToLowerInvariant();
                if (gotRec != wantRec)
                    fails.Add($"case {n} record {i}");
                string wantC = (cAfter.TryGetProperty(i.ToString(), out var cc) ? cc.GetString()! : combats[i].GetString()!)[..(CombatRecord.Size * 2)];
                string gotC = Convert.ToHexString(fight.Record(all[i]).Bytes.AsSpan(0, CombatRecord.Size)).ToLowerInvariant();
                if (gotC != wantC)
                    fails.Add($"case {n} combat {i}: {gotC} vs {wantC}");
            }
            if (rng.Seed != k.GetProperty("seedAfter").GetUInt32())
                fails.Add($"case {n} seed");
            hits += want.Any(w => w.StartsWith("turned", StringComparison.Ordinal)) ? 1 : 0;
            n++;
        }
        Assert.True(n >= 300, $"only {n} cases ({skipped} skipped)");
        Assert.True(hits > 10, $"only {hits} cases turned something");
        Assert.True(fails.Count == 0, $"{fails.Count} differ:\n" + string.Join("\n", fails.Take(20)));
    }
}
