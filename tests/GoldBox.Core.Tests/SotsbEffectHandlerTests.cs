using System.Text.Json;
using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// SotSB's effect engine against the program (<c>tools/scripts/sotsb_handler_oracle.py</c>, private fixture
/// <c>sotsb/program-v1.30/handlers.json</c>, docs/re/sotsb-party.md §6): the trigger classes of tpov_0145:0466, the aura
/// set of tpov_0145:0287, the empty table entries, and every class-12 handler called directly on made-up creatures.
/// </summary>
public class SotsbEffectHandlerTests
{
    private const int Rec = 0x1B7;
    private static readonly string? File_ = Find();

    private static string? Find()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "tests", "fixtures-private", "sotsb", "program-v1.30", "handlers.json");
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
                Skip = "needs the private fixture sotsb/program-v1.30/handlers.json";
        }
    }

    private static JsonElement Root() => JsonDocument.Parse(File.ReadAllText(File_!)).RootElement;

    [OracleFact]
    public void Classes_match_tpov_0145_0466()
    {
        var classes = Root().GetProperty("classes");
        for (int cls = 0; cls < 256; cls++)
        {
            string want = "";
            if (classes.TryGetProperty(cls.ToString(), out var ids))
            {
                var all = ids.EnumerateArray().Select(x => x.GetInt32()).ToList();
                Assert.Equal(EffectHandlers.SotsbResistClasses.Contains(cls), all.Count > 0 && all[0] == -1);
                want = string.Join(",", all.Where(x => x >= 0));
            }
            var got = EffectHandlers.SotsbClasses.TryGetValue(cls, out var g) ? string.Join(",", g) : "";
            Assert.True(want == got, $"class {cls}: want {want}, got {got}");
        }
    }

    [OracleFact]
    public void Aura_set_and_empty_entries_match_the_table()
    {
        var root = Root();
        Assert.Equal(root.GetProperty("auraSet").EnumerateArray().Select(x => (byte)x.GetInt32()),
            EffectHandlers.SotsbAuraEffects.Order());
        var table = root.GetProperty("table");
        string[] empty = ["tpov_00a4:38ff", "tpov_00a4:05a3", "tpov_00a4:05cc", "tpov_00a4:065c", "tpov_00a4:16b3",
            "tpov_00a4:1927", "tpov_00a4:243b", "tpov_00a4:24f7"];
        var emptyIds = table.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.String &&
            empty.Contains(p.Value.GetString())).Select(p => byte.Parse(p.Name)).Order();
        Assert.Equal(EffectHandlers.SotsbEmptyHandlers, emptyIds);
        // ids 1..113 and 120 are set; the class lists only name set ids
        var unset = table.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Null).Select(p => int.Parse(p.Name));
        Assert.Equal(Enumerable.Range(114, 6).Concat(Enumerable.Range(121, 20)), unset);
        Assert.Equal("tpov_00a4:3908", root.GetProperty("override").GetString());
    }

    [OracleFact]
    public void Class_12_handlers_match_the_program()
    {
        var cases = Root().GetProperty("cases").EnumerateArray().ToList();
        Assert.NotEmpty(cases);
        int n = 0, residue = 0, conBonus = 0, doubled = 0;
        foreach (var k in cases)
        {
            byte id = (byte)k.GetProperty("id").GetInt32();
            var c = new EclCharacter(Convert.FromHexString(k.GetProperty("creature").GetString()!), Rec);
            var cur = new EclCharacter(Convert.FromHexString(k.GetProperty("current").GetString()!), Rec);
            var node = Convert.FromHexString(k.GetProperty("record").GetString()!);
            var cells = k.GetProperty("cells").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            var want = k.GetProperty("cellsAfter").EnumerateArray().Select(x => (byte)x.GetInt32()).ToArray();
            // Constitution outside 4..20 with save type 0, 2 or 4: handler 0x5E adds stack residue in the program [?]
            if (id == 94 && cells[9] is 0 or 2 or 4 && c[0x19] is < 4 or > 20)
            {
                residue++;
                continue;
            }
            var fx = new EffectHandlers(_ => 0) { Sotsb = true, CurrentCharacter = () => cur, List = () => [c, cur] };
            var f = new FightState();
            fx.Trigger(0, c, f); // class 0 runs nothing: attaches the cells
            fx.Cells.SaveRoll = cells[0];
            fx.Cells.PendingEffect = cells[1];
            f.PendingDamage = cells[2];
            f.DamageFlags = cells[3];
            f.RateX2 = cells[4];
            fx.Cells.Spell = cells[6];
            f.DamageDice = cells[7];
            f.AttackRoll = (sbyte)cells[8];
            fx.Cells.SaveType = cells[9];
            fx.Cells.SaveSucceeded = cells[10];
            var before = (byte[])c.Record.Clone();
            fx.CallHandler(id, c, node, false);
            byte[] got = [fx.Cells.SaveRoll, fx.Cells.PendingEffect, f.PendingDamage, f.DamageFlags, f.RateX2, cells[5],
                fx.Cells.Spell, f.DamageDice, (byte)f.AttackRoll, fx.Cells.SaveType, fx.Cells.SaveSucceeded];
            Assert.True(want.SequenceEqual(got), $"handler {id}: cells want {string.Join(",", want)} got {string.Join(",", got)}");
            var changed = k.GetProperty("changed").EnumerateArray().ToDictionary(x => x[0].GetInt32(), x => (byte)x[1].GetInt32());
            for (int i = 0; i < Rec; i++)
                Assert.True((changed.TryGetValue(i, out var v) ? v : before[i]) == c[i], $"handler {id}: byte 0x{i:X}");
            Assert.Empty(fx.Diagnostics);
            if (id == 94 && want[0] != cells[0])
                conBonus++;
            if (id is 50 or 54 && want[2] != cells[2])
                doubled++;
            n++;
        }
        Assert.True(n >= 900, $"{n} cases ({residue} residue cases skipped)");
        // the branches the cases must reach: 0x5E's Constitution bands, 0x32 / 0x36's doubling after a failed save
        Assert.True(conBonus >= 10 && doubled >= 10, $"0x5E bonus {conBonus}, 0x32 / 0x36 doubled {doubled}");
    }

    [Fact]
    public void Damage_save_runs_the_sotsb_class_12_handlers_through_the_vm()
    {
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Sotsb13), new ScriptedEclHost());
        Assert.True(vm.Effects.Sotsb);
        var c = new EclCharacter(new byte[Rec], Rec);
        EffectHandlers.AddEffect(c, 78, 10, 0, false); // tpov_00a4:2674: save + 1
        Assert.Equal(8, vm.PartyRules.SotsbEffectTrigger!(c, 12, 7));
        Assert.Equal(7, vm.PartyRules.SotsbEffectTrigger!(new EclCharacter(new byte[Rec], Rec), 12, 7));
    }
}
