using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>CoK's Dimension Door <c>tpov_00ba:4446</c> (id 83) with its placement <c>tpov_0116:10f3</c> against the
/// program on made-up combat maps (tools/scripts/cok_dimdoor_oracle.py): the slot table afterwards and the line.</summary>
public class CokDimensionDoorProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("dimdoor.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/dimdoor.json";
            else if (!CokData.Present)
                Skip = CokData.SkipReason;
        }
    }

    private static readonly Lazy<JsonElement> Root = new(() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement);
    private static readonly Lazy<FightKit> Kit = new(() => CokFight.Kit(CokData.Open())!);

    private static int[] Ints(JsonElement e) => e.EnumerateArray().Select(x => x.GetInt32()).ToArray();

    /// <summary>A caster icon size past the cell table's eight sizes (+0xCF AND 0x7F above 7, a random byte the oracle
    /// draws; no record holds one): the program's probe reads on past DS's table into other data, the engine finds no
    /// cell (CombatTables.IconCell). A machine artifact (rule (b)); those cases are skipped.</summary>
    private static bool PastTable(JsonElement c) => (Ints(c.GetProperty("sizes"))[0] & 0x7F) > 7;

    /// <summary>One case through <see cref="FightSpells.Routine"/>(83): the slot table (x, y, size) afterwards and the
    /// events.</summary>
    private static (List<int[]> Slots, List<string> Events) Run(JsonElement c, bool asProgram)
    {
        var places = c.GetProperty("places").EnumerateArray().Select(Ints).ToList();
        var sizes = Ints(c.GetProperty("sizes"));
        var recs = places.Select(_ => new EclCharacter(new byte[0x199], 0x199, CreatureLayout.Cok)).ToArray();
        var map = new CombatMap(Kit.Value.Tables) { Cok = true };
        Convert.FromHexString(c.GetProperty("cells").GetString()!).CopyTo(map.Arena.Bytes, CombatArena.HeaderSize);
        var memory = new EclMemory(profile: EclProfiles.Cok12) { Party = new EclParty { CurrentIndex = 0 } };
        for (int i = 0; i < places.Count; i++)
        {
            recs[i][CreatureField.Size] = (byte)sizes[i];
            memory.Party.Members.Add(recs[i]);
            map.SetSlotCreature(i + 1, recs[i]);
            map.SetSlotPosition(i + 1, places[i][0], places[i][1]);
            map.SetSlotSize(i + 1, places[i][2]);
        }
        map.SlotCount = places.Count + 1;
        map.Rebuild();
        Func<ushort, ushort> rng = _ => 0;
        var fx = new EffectHandlers(rng) { Cotab = true, Cok = true };
        var spells = new FightSpells(Kit.Value.Spells, fx, rng) { Cotab = true, Cok = true, CotabAsProgram = asProgram };
        var fight = new Fight(memory, new EncounterState(), new BaseItemTable(new byte[16 * 128]), rng,
            new EndActionsController(), map, fx) { Program = FightProgram.Cotab, Cok = true };
        fight.Spells = spells;
        map.State = fight.State;
        fight.State.Current = recs[0];
        var aim = Ints(c.GetProperty("aim"));
        spells.Aim = (aim[0], aim[1]);
        spells.BindFight(fight);
        var events = new List<string>();
        spells.Event += (who, _, ev) => events.Add($"{Array.IndexOf(recs, who)} {ev}");

        spells.Routine(83, recs[0]);

        var slots = Enumerable.Range(1, places.Count)
            .Select(k => new[] { map.SlotPosition(k).X & 0xFF, map.SlotPosition(k).Y & 0xFF, map.SlotSize(k) }).ToList();
        return (slots, events);
    }

    [OracleFact]
    public void Dimension_door_4446_matches_the_program()
    {
        int n = 0, placed = 0;
        var fails = new List<string>();
        foreach (var c in Root.Value.GetProperty("cases").EnumerateArray())
        {
            if (PastTable(c))
                continue;
            var (slots, events) = Run(c, asProgram: true);
            var outObj = c.GetProperty("out");
            var want = outObj.GetProperty("slots").EnumerateArray().Select(Ints).ToList();
            var lines = outObj.GetProperty("calls").EnumerateArray().Where(x => x[0].GetString() == "line")
                .Select(x => $"{x[1].GetInt32()} {x[2].GetString()} {x[3].GetInt32()} {x[4].GetInt32()}").ToList();
            string got = string.Join(" ", slots.Select(s => string.Join(",", s)));
            string exp = string.Join(" ", want.Select(s => string.Join(",", s)));
            bool lineOk = lines.SequenceEqual(new[] { "0 teleports 10 1" }) && events.SequenceEqual(new[] { $"0 {EffectEvent.SpellTeleported}" });
            if (got != exp || !lineOk)
                fails.Add($"case {n} aim {string.Join(",", Ints(c.GetProperty("aim")))} sizes {string.Join(",", Ints(c.GetProperty("sizes")))}: {got} vs {exp}; {string.Join("|", events)} vs {string.Join("|", lines)}");
            placed += want[0][2] != 0 ? 1 : 0;
            n++;
        }
        Assert.True(n >= 250 && placed > 50 && n - placed > 50, $"only {n} cases, {placed} placed");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(15)));
    }

    /// <summary>The fix (docs/re/original-bugs.md "Curse: Dimension Door onto a taken square"): where the program
    /// leaves the caster with icon size 0, the engine keeps it on the square it left; every other slot as the
    /// program.</summary>
    [OracleFact]
    public void Dimension_door_onto_a_taken_square_keeps_the_caster()
    {
        int n = 0;
        var fails = new List<string>();
        foreach (var c in Root.Value.GetProperty("cases").EnumerateArray())
        {
            var want = c.GetProperty("out").GetProperty("slots").EnumerateArray().Select(Ints).ToList();
            if (want[0][2] != 0 || PastTable(c) || (Ints(c.GetProperty("sizes"))[0] & 0x7F) == 0)
                continue; // placed; or past the table; or a record size 0 (no cell to probe: placed with size 0)
            var place = Ints(c.GetProperty("places")[0]);
            var (slots, _) = Run(c, asProgram: false);
            if (!slots[0].SequenceEqual(place) || !slots.Skip(1).Zip(want.Skip(1)).All(p => p.First.SequenceEqual(p.Second)))
                fails.Add($"case {n}: {string.Join(" ", slots.Select(s => string.Join(",", s)))}");
            n++;
        }
        Assert.True(n > 50, $"only {n} blocked cases");
        Assert.True(fails.Count == 0, $"{fails.Count} of {n} differ:\n" + string.Join("\n", fails.Take(15)));
    }
}
