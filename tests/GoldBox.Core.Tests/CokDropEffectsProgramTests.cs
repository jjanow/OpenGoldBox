using System.Linq;
using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's effects a dropping creature loses, <c>tpov_00db:1440</c> (<see cref="EffectHandlers.RemoveEffectsHp0"/> with
/// <see cref="EffectHandlers.CokDroppedEffects"/>), against the program: tools/scripts/cok_drop_oracle.py runs the routine
/// on random records with the removal <c>tpov_00db:01e9</c> and the search <c>tpov_00e6:2447</c> trapped (fixture
/// cok/program-v1.2/drop.json, 60 trials).
/// </summary>
public class CokDropEffectsProgramTests
{
    private static readonly string? File_ = CokOracleTests.Find("drop.json");

    public sealed class OracleFactAttribute : FactAttribute
    {
        public OracleFactAttribute()
        {
            if (File_ is null)
                Skip = "needs the private fixture cok/program-v1.2/drop.json";
        }
    }

    [OracleFact]
    public void Dropped_creatures_lose_the_programs_effects()
    {
        var trials = JsonDocument.Parse(File.ReadAllText(File_!)).RootElement.GetProperty("trials").EnumerateArray().ToList();
        Assert.Equal(60, trials.Count);
        foreach (var t in trials)
        {
            var calls = t.GetProperty("calls").EnumerateArray().ToList();
            var removed = calls.Where(x => x[0].GetString() == "remove").Select(x => (byte)x[1].GetInt32()).ToArray();
            Assert.Equal(EffectHandlers.CokDroppedEffects, removed);
            Assert.Equal(["find", "77"], calls[^1].EnumerateArray().Select(x => x.ToString()).ToArray());

            // Core: one record of every id 1..255 (0x4D only when the trial's search finds it); the dropped ones leave.
            byte[] rec = Convert.FromHexString(t.GetProperty("rec").GetString()!);
            var c = new EclCharacter((byte[])rec.Clone(), 0x199, CreatureLayout.Cok);
            bool found = t.GetProperty("found").GetInt32() == 1;
            for (int id = 1; id < 256; id++)
                if (id != 0x4D || found)
                    c.Effects.Add([(byte)id, 0, 0, 0, 0, 0, 0, 0, 0]);
            var fx = new EffectHandlers(_ => 0) { Cotab = true, Cok = true, HandlersObservedOnly = true };
            fx.RemoveEffectsHp0(c);
            var left = c.Effects.Select(e => e[0]).ToHashSet();
            for (int id = 1; id < 256; id++)
                Assert.Equal(removed.Contains((byte)id) || (id == 0x4D && !found), !left.Contains((byte)id));

            byte[] want = (byte[])rec.Clone();
            foreach (var p in t.GetProperty("out").EnumerateArray())
                want[p[0].GetInt32()] = (byte)p[1].GetInt32();
            Assert.Equal(Convert.ToHexString(want), Convert.ToHexString(c.Record));

            // s222: the fight's own drop (the attack and the flee/surrender path) runs the same list on CoK.
            var c2 = new EclCharacter((byte[])rec.Clone(), 0x199, CreatureLayout.Cok);
            for (int id = 1; id < 256; id++)
                if (id != 0x4D || found)
                    c2.Effects.Add([(byte)id, 0, 0, 0, 0, 0, 0, 0, 0]);
            Fight.CokDropEffects(c2, new EffectHandlers(_ => 0) { Cotab = true, Cok = true, HandlersObservedOnly = true });
            var left2 = c2.Effects.Select(e => e[0]).ToHashSet();
            for (int id = 1; id < 256; id++)
                Assert.Equal(removed.Contains((byte)id) || (id == 0x4D && !found), !left2.Contains((byte)id));
            Assert.Equal(Convert.ToHexString(want), Convert.ToHexString(c2.Record));
        }
    }
}
