using GoldBox.Characters;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Cok;
using GoldBox.Data.Dkk;
using GoldBox.Data.Dqk;
using GoldBox.Data.Games;
using GoldBox.Data.Pod;
using GoldBox.Data.Sotsb;

namespace GoldBox.Core.Tests;

/// <summary>
/// The two typing errors of the thieves' Dexterity table (docs/re/original-bugs.md) in the games after Pool of Radiance:
/// each program's own table has them (Dexterity 10 Pick Pockets -19, Dexterity 16 Open Locks -5), and each game's thief
/// skills use -10 and +5, with every other entry as the program has it. Pool of Radiance: <see cref="LevelStatsProgramTests"/>.
/// </summary>
public class ThiefDexterityTableTests
{
    /// <summary>The table bytes, then the skills of a thief with each Dexterity 9..18, mended against as the program.</summary>
    /// <param name="skills">The eight skills at a Dexterity; true = as the program.</param>
    private static void Check(byte[] ds, int table, Func<byte, bool, byte[]> skills)
    {
        Assert.Equal(-19, (sbyte)ds[table + 10 * 5 + 1]);
        Assert.Equal(-5, (sbyte)ds[table + 16 * 5 + 2]);
        for (byte dex = 9; dex <= 18; dex++)
        {
            byte[] program = skills(dex, true), play = skills(dex, false);
            for (int skill = 1; skill <= 8; skill++)
            {
                int more = (dex, skill) switch { (10, 1) => 9, (16, 2) => 10, _ => 0 };
                Assert.Equal((dex, skill, program[skill - 1] + more), (dex, skill, play[skill - 1]));
            }
        }
    }

    [CotabFact]
    public void Curse()
    {
        var ds = CotabProgram.Open(CotabData.Dir!);
        var bytes = Enumerable.Range(0, 0x5000).Select(ds.At).ToArray();
        Check(bytes, CotabProgram.ThiefDex, (dex, asProgram) =>
        {
            var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
            c[0x10F] = 9;
            c[0x74] = 7; // human
            c[0x17] = dex;
            var vm = new EclVm(new EclMemory(), new ScriptedEclHost());
            CotabVmHooks.Attach(vm, ds, faithful: asProgram);
            vm.CotabThiefSkills!(c);
            return c.Record[0xEA..0xF2];
        });
    }

    [SotsbFact]
    public void Silver_Blades()
    {
        var ds = SotsbProgram.StartMenuSegment(new SotsbContent(SotsbData.Dir!))!;
        Check(ds, SotsbRecalc.ThiefDex, (dex, asProgram) =>
        {
            var r = new byte[0x1B7];
            r[0x6B] = SotsbRecalc.HumanRace;
            r[0x117] = 9;
            r[0x17] = dex;
            new SotsbRecalc(ds) { ThiefDexAsProgram = asProgram }.ThiefSkills(r);
            return r[0xF3..0xFB];
        });
    }

    [PodFact]
    public void Pools_of_Darkness()
    {
        var ds = PodProgram.SegmentFor(new PodGameDirectory(PodData.Dir!))!;
        Check(ds, PodRecalc.ThiefDex, (dex, asProgram) =>
        {
            var r = new byte[0x200];
            r[0xAD] = 0; // elf
            r[0x157] = 9;
            r[0x17] = dex;
            new PodRecalc(ds) { ThiefDexAsProgram = asProgram }.ThiefSkills(r);
            return r[0x13B..0x143];
        });
    }

    [CokFact]
    public void Champions() => Krynn(CokProgram.Open(CokData.Open())!.Program.Ds.ToArray(), KrynnTables.Cok, CreatureLayout.Cok);

    [Support.DkkFact]
    public void Death_Knights() => Krynn(DkkRecalcRules.SegmentOf(DkkData.Open())!, KrynnTables.Dkk, CreatureLayout.Dkk);

    /// <summary>Dark Queen's own table (DS:64ED, read by 0x627E3 at 0x6291D) has the two errors at the same places, so the same mending fits.
    /// Its thief skills are not ported yet: this holds the table, the port has to go through <see cref="LevelStatsTables.MendThiefDex"/>.</summary>
    [DqkFact]
    public void Dark_Queen_table()
    {
        const int table = 0x64ED - 9 * 5 - 1; // 5 bytes a Dexterity from 9 on, skills from 1
        var ds = DqkProgram.Open(DqkData.Open())!.Ds.ToArray();
        Check(ds, table, (dex, asProgram) => [.. Enumerable.Range(1, 8).Select(skill =>
        {
            sbyte v = skill <= 5 ? (sbyte)ds[table + dex * 5 + skill] : (sbyte)0;
            return (byte)(60 + (asProgram ? v : LevelStatsTables.MendThiefDex(dex, skill, v)));
        })]);
    }

    private static void Krynn(byte[] ds, KrynnTables tables, CreatureLayout layout) =>
        Check(ds, tables.ThiefDex, (dex, asProgram) =>
        {
            KrynnRecord r = new byte[layout.RecordSize];
            r[CreatureField.Race] = 6; // human
            r[CreatureField.Levels + 6] = 9;
            r[CreatureField.Abilities + 3] = dex;
            new CokRecalc(ds, tables) { ThiefDexAsProgram = asProgram }.ThiefSkills(r, []);
            return r.Bytes.AsSpan(layout.Offset(CreatureField.ThiefSkills), 8).ToArray();
        });
}
