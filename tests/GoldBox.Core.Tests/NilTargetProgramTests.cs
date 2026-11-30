using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Por;
using GoldBox.Data.Por.Dosbox;

namespace GoldBox.Core.Tests;

/// <summary>
/// 0x14E38 with a nil target (0xB3B2 for a creature neither fleeing nor targeting; combat-ai.md "One step") against the program:
/// the private fixture <c>program-v1.3/nil_target.json</c> (<c>tools/scripts/por_niltarget_oracle.py</c>). The nil
/// pointer is only compared in the slot search, never read through: the direction is the same with two interrupt
/// table patterns and nothing below 0400h is read. Core's <see cref="CombatMap.DirectionToward(EclCharacter, EclCharacter?)"/>
/// with null must give the program's direction (the first slot holding nil, else slot 0's entry).
/// </summary>
public class NilTargetProgramTests
{
    private static readonly string? File_ = PorGoldenCaptures.FindFixtures(AppContext.BaseDirectory) is { } d
        ? Path.Combine(d, "..", "program-v1.3", "nil_target.json") : null;

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null || !File.Exists(File_))
                Skip = "needs the private fixture program-v1.3/nil_target.json";
            else if (!PorData.Present)
                Skip = PorData.SkipReason;
        }
    }

    [OracleFact]
    public void A_nil_target_aims_at_the_first_nil_slot_or_slot_0()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(File_!));
        int n = 0;
        var tables = PorCombatTables.Open(PorData.Open())!;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            Assert.Equal(0, c.GetProperty("ivtReads").GetInt32());
            Assert.Equal(c.GetProperty("dir").GetInt32(), c.GetProperty("dirPatterned").GetInt32());
            var map = new CombatMap(tables);
            var people = Enumerable.Range(0, 8).Select(i => new EclCharacter { Name = $"C{i}" }).ToArray();
            int count = c.GetProperty("count").GetInt32();
            map.SlotCount = count;
            var entries = c.GetProperty("entries").EnumerateArray().Select(e => (e[0].GetInt32(), e[1].GetInt32())).ToArray();
            for (int k = 0; k < entries.Length; k++)
                map.SetSlotPosition(k, entries[k].Item1, entries[k].Item2);
            int slot = 1;
            foreach (var i in c.GetProperty("slots").EnumerateArray().Select(e => e.GetInt32()))
                map.SetSlotCreature(slot++, i >= 0 ? people[i] : null);
            var me = map.SlotCreature(c.GetProperty("me").GetInt32())!;
            Assert.Equal(c.GetProperty("dir").GetInt32(), map.DirectionToward(me, null));
            n++;
        }
        Assert.Equal(300, n);
    }
}
