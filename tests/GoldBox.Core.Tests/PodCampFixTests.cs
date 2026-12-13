using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Game;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's own FIX (<see cref="PodCampFix"/>, PoD tpov_006b:26f2) with the program's faults fixed (docs/re/original-bugs.md
/// "Pools of Darkness (camp FIX)"): each fix against the program's behaviour (<see cref="PodCampFix.AsProgram"/>), which
/// PodCampRestOracleTests checks against the program itself.
/// </summary>
public class PodCampFixTests
{
    private sealed class QuietUi : ICampRestUi
    {
        public bool ChooseRestTime(RestTimeMenu menu) => true;
        public bool StopAsked() => false;
        public void ShowRestTime() { }
        public void PartyHealed(bool anyone) { }
        public void Memorised(EclCharacter c, int spell) { }
        public void Scribed(EclCharacter c, int spell) { }
        public void Interrupted() { }
    }

    private static EclCharacter Member(byte hp, byte max, byte status = 0)
    {
        var c = new EclCharacter(new byte[0x1FE], 0x1FE);
        c.Record[0xB2] = max;
        c.Record[0x1FC] = hp;
        c.Record[0x1ED] = status;
        c.Record[0xAD] = 5; // human
        c.Record[0x15] = 9; // Wisdom
        c.Record[0x19] = 12; // Constitution
        return c;
    }

    private static (PodCampFix Fix, List<string> Said) Make(bool asProgram, params EclCharacter[] party)
    {
        var m = new EclMemory(profile: EclProfiles.Pod110) { GameMode = 2 };
        var p = new EclParty();
        p.Members.AddRange(party);
        m.Party = p;
        m.PodGlobals[0x1F] = (byte)party.Length;
        var rest = new PodCampRest(m, new CampState(), _ => 1) { Dice = (_, _) => 1 };
        var said = new List<string>();
        var fix = new PodCampFix(rest)
        {
            AsProgram = asProgram,
            Dice = (_, _) => 1,
            HealHp = (c, n) =>
            {
                c.Record[0x1FC] = (byte)Math.Min(c.Record[0x1FC] + n, c.Record[0xB2]);
                return true;
            },
            Said = (c, msg) => said.Add($"{p.Members.IndexOf(c)} {msg}"),
            Current = () => p.Members[0],
        };
        return (fix, said);
    }

    private static EclCharacter Cleric(int level, byte slots, params byte[] known)
    {
        var c = Member(10, 10);
        c.Record[0x17C + level] = slots;
        foreach (var k in known)
            c.Record[0xB2 + k] = 1;
        return c;
    }

    [Fact]
    public void Pool_starts_at_zero_before_the_dice_PoD_tpov_006b_2737()
    {
        foreach (bool asProgram in new[] { false, true })
        {
            var cleric = Cleric(1, 2, PodCampFix.CureLight);
            var hurt = Member(10, 60);
            var (fix, _) = Make(asProgram, cleric, hurt);
            Assert.False(fix.Run(new QuietUi()));
            // two 1d8 dice of 1: the engine heals 2, the program its capacity 2 × 9 on top
            Assert.Equal(asProgram ? 30 : 12, hurt.Record[0x1FC]);
        }
    }

    [Fact]
    public void Cure_blindness_cures_and_names_the_blind_member_once_per_spell_PoD_tpov_006b_2542()
    {
        var cleric = Cleric(3, 1, PodCampFix.CureBlindness);
        cleric.Record[0x1FC] = 5; // something missing, or FIX does nothing
        var blind1 = Member(10, 10);
        var blind2 = Member(10, 10);
        blind1.Effects.Add([PodCampFix.Blind, 0, 0, 0, 0, 0, 0, 0, 0]);
        blind2.Effects.Add([PodCampFix.Blind, 0, 0, 0, 0, 0, 0, 0, 0]);
        var (fix, said) = Make(false, cleric, blind1, blind2);
        fix.Run(new QuietUi());
        Assert.False(blind1.HasEffect(PodCampFix.Blind));
        Assert.Equal("1 SightRestored", said[0]);
        // the second round adds the level 3 slot again (no known-spell test): the second member is cured there
        Assert.False(blind2.HasEffect(PodCampFix.Blind));
        Assert.Equal(2, said.Count(s => s.EndsWith("SightRestored", StringComparison.Ordinal)));
    }

    [Fact]
    public void Remove_curse_removes_the_curse_it_looked_for_PoD_tpov_006b_24eb()
    {
        var cleric = Cleric(3, 1, PodCampFix.RemoveCurse);
        cleric.Record[0x1FC] = 5;
        var cursed = Member(10, 10);
        cursed.Effects.Add([PodCampFix.Accursed, 0, 0, 0, 0, 0, 0, 0, 0]);
        var (fix, said) = Make(false, cleric, cursed);
        fix.Run(new QuietUi());
        Assert.False(cursed.HasEffect(PodCampFix.Accursed));
        Assert.Contains("1 CurseLifted", said);
    }

    [Fact]
    public void Second_round_raise_dead_keeps_its_count_PoD_tpov_006b_1eec()
    {
        foreach (bool asProgram in new[] { false, true })
        {
            var cleric = Cleric(5, 1); // a level 5 slot, Raise Dead not known: counted only in the second round
            var dead = Member(0, 20, status: 6);
            var (fix, said) = Make(asProgram, cleric, dead);
            fix.Run(new QuietUi());
            Assert.Equal(asProgram ? 6 : 0, dead.Record[0x1ED]);
            Assert.Equal(!asProgram, said.Contains("1 Raised"));
        }
    }

    /// <summary>
    /// The s80 DOSBox-X run of PoD's FIX (docs/re/cotab-fix.md "Checked in DOSBox-X"), as the program has it
    /// (<see cref="PodCampFix.AsProgram"/>; PoD tpov_006b:26f2): capacity 195, 29 HP missing, so the first rest is
    /// 45 ÷ (195 div 29) = 7 minutes (two 5-minute ticks: 00:04 → 00:14) and BINKY is healed in full; the second round
    /// rests 45 + 45 minutes for the blind and the cursed member (→ 01:44).
    /// </summary>
    [Fact]
    public void Dosbox_run_of_s80_as_the_program_PoD_tpov_006b_26f2()
    {
        var dominic = Cleric(1, 3, PodCampFix.CureLight);
        dominic.Record[0x15] = 18;
        var guy = Cleric(1, 2, PodCampFix.CureLight);
        var abagail = Cleric(1, 5, PodCampFix.CureLight, PodCampFix.CureSerious, PodCampFix.CureCritical,
            PodCampFix.CureBlindness, PodCampFix.RemoveCurse);
        abagail.Record[0x17C + 4] = 3;
        abagail.Record[0x17C + 5] = 2;
        abagail.Record[0x17C + 3] = 1;
        var binky = Member(60, 89);
        var clarissa = Member(10, 10);
        clarissa.Effects.Add([PodCampFix.Blind, 0, 0, 0, 0, 0, 0, 0, 0]);
        var paine = Member(10, 10);
        paine.Effects.Add([PodCampFix.Accursed, 0, 0, 0, 0, 0, 0, 0, 0]);
        foreach (var c in new[] { guy, abagail, binky, clarissa, paine })
            c.Record[0x15] = 3;
        var (fix, said) = Make(true, binky, dominic, guy, abagail, clarissa, paine); // BINKY current (first)
        var g = fix.Rest.Memory.PodGlobals;
        g[PodClock.FirstGlobal + 1] = 4; // 00:04
        var n = new PodCampFix.Counts();
        Assert.Equal(29, fix.Missing());
        fix.Capacity(n);
        Assert.Equal(195, n.Pool);
        Assert.False(fix.Run(new QuietUi()));
        Assert.Equal(89, binky.Record[0x1FC]);
        Assert.Equal([0, 4, 4, 1], g.Slice(PodClock.FirstGlobal, 4).ToArray().Select(x => (int)x).ToArray()); // 01:44
        Assert.True(clarissa.HasEffect(PodCampFix.Blind)); // the program cures DS:9CEE (BINKY)
        Assert.True(paine.HasEffect(PodCampFix.Accursed)); // and calls the remove-curse routine (0x2B)
        Assert.Equal(["0 SightRestored", "5 CurseLifted", "0 SightRestored", "5 CurseLifted"], said);
    }
}
