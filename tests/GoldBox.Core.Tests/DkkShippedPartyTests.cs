using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dkk;
using GoldBox.Data.Module.Dkk;

namespace GoldBox.Core.Tests;

/// <summary>The shipped party (<c>CHRDATA1-6</c>) through LoadChar's three recalculations (docs/re/dkk-party.md section 1): with the
/// program's thief race rows every stored value comes out again; ours changes only the kender's skills (the race row fix,
/// docs/re/original-bugs.md "CoK thief race rows").</summary>
public sealed class DkkShippedPartyTests
{
    [DkkTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_recalculations_give_the_shipped_partys_stored_values(bool program)
    {
        var dir = DkkData.Open();
        var kit = DkkFight.Kit(dir);
        Assert.NotNull(kit?.CokRecalc);
        var vm = new EclVm(new EclMemory(profile: EclProfiles.Dkk110), new ScriptedEclHost());
        var recalc = program
            ? CokRecalc.Segment(DkkRecalcRules.SegmentOf(dir)!, kit!.Items, KrynnTables.Dkk, programThief: true)
            : kit!.CokRecalc!;
        recalc.Attach(vm);
        byte[]? file(string name) => dir.Find(name) is { } p ? File.ReadAllBytes(p) : null;
        var wrong = new List<string>();
        for (int n = 1; n <= 6; n++)
        {
            string stem = "CHRDATA" + n;
            byte[] stored = file(stem + ".GAM")!;
            byte[]? caster = file(stem + ".WIZ");
            bool missing = false;
            var c = DkkSaveGame.LoadChar(vm, stored, caster, file(stem + ".JNK"), file(stem + ".EFF"),
                x => CokAbilities.Recalculate(0, x), ref missing);
            Assert.False(missing);
            byte[] want = DkkSaveGame.LoadRecord(stored, caster);
            for (int o = 0; o < want.Length; o++)
                if (want[o] != c.Record[o] && (program || n != 5 || o is < 0x32 or > 0x39))
                    wrong.Add($"{n} {c.Name} 0x{o:X}: {want[o]} -> {c.Record[o]}");
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }
}
