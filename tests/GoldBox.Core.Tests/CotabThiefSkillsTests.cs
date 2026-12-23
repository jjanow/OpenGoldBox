using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>
/// Curse's thief-skill recalculation <c>tpov_00fe:0aea</c> (GoldBox.Characters <c>CotabPorImport.RecalcThiefSkills</c>) as
/// the item handler <c>tpov_00af:1b04</c> runs it for kinds 2 and 11 (docs/re/cotab-items.md "The item handler",
/// cotab-por-import.md): the seam (<see cref="EffectHandlers.CotabThiefSkills"/>, <see cref="EclVm.CotabThiefSkills"/>)
/// and every branch against the program's own tables DS:3EC0 / DS:3F20 / DS:3F33.
/// </summary>
public class CotabThiefSkillsTests
{
    private static EclCharacter Thief(int level, int race = 0, int dex = 16)
    {
        var c = new EclCharacter(null, 0x1A6, CreatureLayout.Cotab);
        c[0x10F] = (byte)level;
        c[0x74] = (byte)race;
        c[0x17] = (byte)dex;
        return c;
    }

    private static byte[] Item(byte kind, bool readied = true)
    {
        var item = new byte[0x3F];
        item[0x3E] = kind;
        item[0x34] = (byte)(readied ? 1 : 0);
        return item;
    }

    private static readonly SpellTable NoSpells = SpellTable.FromBytes(new byte[100 * 16], 100);

    [Fact]
    public void KindsTwoAndElevenRunTheSeam()
    {
        var effects = new EffectHandlers(_ => 0) { Cotab = true };
        var calls = new CotabItemCalls(effects);
        var c = Thief(5);
        CotabItemHandler.Run(c, Item(0x8B), true, calls, NoSpells, []);
        Assert.Contains(effects.Diagnostics, d => d.Contains("0aea"));
        int runs = 0;
        effects.CotabThiefSkills = _ => runs++;
        CotabItemHandler.Run(c, Item(0x8B), true, calls, NoSpells, []);
        CotabItemHandler.Run(c, Item(0x8B), false, calls, NoSpells, []);
        CotabItemHandler.Run(c, Item(0x82), true, calls, NoSpells, []);
        CotabItemHandler.Run(c, Item(0x8A), true, calls, NoSpells, []);   // kind 10: 18d9(3) only
        Assert.Equal(3, runs);
    }

    [Fact]
    public void WireLevelsSetsItForCurseOnly()
    {
        Action<EclCharacter> t = _ => { };
        var por = new EffectHandlers(_ => 0);
        FightKit.WireLevels(por, null, null, t);
        Assert.Null(por.CotabThiefSkills);
        var cotab = new EffectHandlers(_ => 0) { Cotab = true };
        FightKit.WireLevels(cotab, null, null, t);
        Assert.Same(t, cotab.CotabThiefSkills);
    }

    private static GoldBox.Characters.CotabProgram Ds() => GoldBox.Characters.CotabProgram.Open(CotabData.Dir!);

    /// <summary>The table sum for skill <paramref name="i"/> (1..8) with <paramref name="bonus"/>: 0 when the race
    /// adjustment is negative and the base is below |adjustment| + bonus; else bonus + base + race, plus Dexterity for
    /// skills 1..5 (bytes).</summary>
    private static byte Sum(GoldBox.Characters.CotabProgram ds, int level, int race, int dex, int i, int bonus)
    {
        int b = ds.At(GoldBox.Characters.CotabProgram.ThiefBase + level * 8 + i);
        int r = ds.S8(GoldBox.Characters.CotabProgram.ThiefRace + race * 8 + i);
        if (r < 0 && b < -r + bonus)
            return 0;
        int v = bonus + b + r;
        if (i < 6)
            v += ds.ThiefDexAdjustment(dex, i);
        return (byte)v;
    }

    private static EclVm Vm(GoldBox.Characters.CotabProgram ds, bool faithful)
    {
        var vm = new EclVm(new EclMemory(), new ScriptedEclHost());
        GoldBox.Characters.CotabVmHooks.Attach(vm, ds, faithful);
        return vm;
    }

    [CotabFact]
    public void PlainSumsAndTheStaleLocal()
    {
        var ds = Ds();
        foreach (int race in new[] { 0, 1, 2, 3, 4, 5, 6, 7 })
        {
            var fixedC = Thief(6, race);
            Vm(ds, false).CotabThiefSkills!(fixedC);
            var faithfulC = Thief(6, race);
            Vm(ds, true).CotabThiefSkills!(faithfulC);
            for (int i = 1; i <= 8; i++)
            {
                Assert.Equal(Sum(ds, 6, race, 16, i, 0), fixedC[0xE9 + i]);
                // the item handler's call: the program's local is no rule value there (stack depth / unset), 0 in both
                Assert.Equal(Sum(ds.AsProgram(), 6, race, 16, i, 0), faithfulC[0xE9 + i]);
            }
        }
    }

    [CotabFact]
    public void SpecialElevenThroughTheItemHandler()
    {
        var ds = Ds();
        foreach (bool faithful in new[] { false, true })
        {
            // level 8: skills 1 and 2 get bonus 5; the program keeps it for skills 3..8, the fix does not
            var effects = new EffectHandlers(_ => 0) { Cotab = true, CotabThiefSkills = Vm(ds, faithful).CotabThiefSkills };
            var c = Thief(8);
            var item = Item(0x8B);
            c.Items.Add(item);
            CotabItemHandler.Run(c, item, true, new CotabItemCalls(effects), NoSpells, []);
            int rest = faithful ? 5 : 0;
            var by = faithful ? ds.AsProgram() : ds;
            Assert.Equal(Sum(by, 8, 0, 16, 1, 5), c[0xEA]);
            Assert.Equal(Sum(by, 8, 0, 16, 2, 5), c[0xEB]);
            for (int i = 3; i <= 8; i++)
                Assert.Equal(Sum(by, 8, 0, 16, i, rest), c[0xE9 + i]);
            Assert.Empty(effects.Diagnostics);
        }
        // level 3: skill 1 at level 5, skill 2 at level 7, bonus 0 (the residue is then 0 for both runs)
        var low = Thief(3);
        low.Items.Add(Item(0x8B));
        Vm(ds, true).CotabThiefSkills!(low);
        Assert.Equal(Sum(ds, 5, 0, 16, 1, 0), low[0xEA]);
        Assert.Equal(Sum(ds.AsProgram(), 7, 0, 16, 2, 0), low[0xEB]);
        for (int i = 3; i <= 8; i++)
            Assert.Equal(Sum(ds, 3, 0, 16, i, 0), low[0xE9 + i]);
    }

    [CotabFact]
    public void SpecialTwoAndTheFirstReadiedItemDecides()
    {
        var ds = Ds();
        var vm = Vm(ds, false);
        var high = Thief(8);
        high.Items.Add(Item(0x82));
        vm.CotabThiefSkills!(high);
        for (int i = 1; i <= 8; i++)
            Assert.Equal((byte)(Sum(ds, 8, 0, 16, i, 0) + 10), high[0xE9 + i]);
        // below level 4: counted as level 4, no +10
        var low = Thief(2);
        low.Items.Add(Item(0x82));
        vm.CotabThiefSkills!(low);
        for (int i = 1; i <= 8; i++)
            Assert.Equal(Sum(ds, 4, 0, 16, i, 0), low[0xE9 + i]);
        // an unreadied item counts for nothing; the first readied special-2 / 0xB item stops the scan
        var first = Thief(8);
        first.Items.Add(Item(0x82, readied: false));
        first.Items.Add(Item(0x82));
        first.Items.Add(Item(0x8B));
        vm.CotabThiefSkills!(first);
        Assert.Equal((byte)(Sum(ds, 8, 0, 16, 1, 0) + 10), first[0xEA]);
    }
}
