using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness v1.10: the ageing test at a fight's end, PoD <c>tpov_005f:03e1</c> (docs/re/pod-combat.md section 5),
/// run by the fight loop after the last round when DS:9CFE ("an age changed": PoD <c>tpov_007c:0eb6</c> and the clock's
/// year carry PoD <c>tpov_00b2:02a1</c> set it; the engine's <see cref="EffectHandlers.SotsbCell7D44"/>) is set, which it
/// clears. SotSB's <see cref="SotsbAging"/> with PoD's test: only party members (combat raw +0x12 not 1), status below 6
/// (signed), the limit a word per race (+0xAD, signed) from DS:08E2 (<see cref="Limits"/>): age (+0xB0) above the limit
/// dies, above the limit − 10 warns. The pages, the status 8 (PoD <c>tpov_00e2:0000</c>) and the witnesses are SotSB's
/// (the witness count's missing start, original-bugs.md, fixed here too). When it dies the program also tests the
/// warning flag it did not set (stack residue): no warning here (rule (b)).
/// </summary>
public static class PodAging
{
    /// <summary>DS:08E2: the age limit per race 0..7 (PoD's numbering, 5 = human).</summary>
    public static readonly ushort[] Limits = [0x640, 0x145, 0x20D, 0x20D, 0xC7, 0x78, 0x708, 0x106];

    /// <summary>The Dark Queen of Krynn's (DS:58D8, 0x2252F), by her races 0..6.</summary>
    public static readonly ushort[] DqkLimits = [0x640, 0x640, 0x145, 0x20D, 0x20D, 0xC7, 0x78];

    /// <summary>The ageing test of one creature (PoD <c>tpov_005f:03e1</c>); a race outside 0..7 reads past the table
    /// in the program (machine artifact by rule, s193: no race is outside 0..7 in play).</summary>
    public static SotsbAging.Verdict Test(EclCharacter c, CombatRecord rec)
    {
        if ((sbyte)c[CreatureField.Status] >= 6 || rec[CombatRecord.NotParty] == 1)
            return SotsbAging.Verdict.None;
        int race = (sbyte)c[CreatureField.Race];
        var limits = ReferenceEquals(c.Layout, CreatureLayout.Dqk) ? DqkLimits : Limits;
        if (race < 0 || race >= limits.Length)
            return SotsbAging.Verdict.None;
        ushort age = c.Word(CreatureField.Age), limit = limits[race];
        return limit < age ? SotsbAging.Verdict.Dies : (ushort)(limit - 10) < age ? SotsbAging.Verdict.Warning : SotsbAging.Verdict.None;
    }

    /// <summary>PoD <c>tpov_005f:03e1</c> on <paramref name="list"/>: <see cref="SotsbAging.AfterFight"/>'s pages and calls
    /// with <see cref="Test"/>.</summary>
    public static void AfterFight(IReadOnlyList<EclCharacter> list, Func<EclCharacter, CombatRecord> record, ISotsbEffectCalls x,
        Action<IReadOnlyList<object>>? page) =>
        SotsbAging.AfterFight(list, x, page, c => Test(c, record(c)));
}
