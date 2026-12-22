using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Game;

// Champions of Krynn's after-combat step (docs/re/cok-combat.md section 7): Curse's tpov_0045:17a2 shape, SotSB's award
// and removal, its own share, ended-effect list and held-item hand-back. Oracle: tools/scripts/cok_after_oracle.py.
public sealed partial class AfterCombat
{
    /// <summary>The effects CoK's results <c>tpov_0047:0574</c> end on every creature (the list at DS:038F, entries
    /// 1..0x0B): SotSB's eleven, 0x1F last as Curse.</summary>
    public static readonly byte[] CokEndedEffects = [0x03, 0x0B, 0x15, 0x17, 0x1B, 0x23, 0x28, 0x33, 0x34, 0x35, 0x1F];

    /// <summary>
    /// Original bug, fixed (docs/re/original-bugs.md "Fear after the fight"): fear (0x6F) and berserk (0x4D) make a party
    /// member computer-run (NPC byte 0xB3) until they end, and neither CoK's list (DS:038F) nor SotSB's has them (Curse's
    /// has its fear 0x8E, PoD's again both). So the frightened counted as nobody left standing and took an NPC's share of
    /// the coins. Here they end before the results are read.
    /// </summary>
    public static readonly byte[] MindEffects = [0x6F, 0x4D];

    /// <summary>False in the program comparisons only: the original's behaviour, without <see cref="MindEffects"/>.</summary>
    public bool EndMindEffects { get; init; } = true;

    /// <summary>CoK record +0xEB: seven coin words (silver first; <see cref="CreatureField.Money"/> is not mapped for CoK,
    /// its coin kinds differ).</summary>
    public const int CokCoins = 0xEB;

    /// <summary>DS:43C4 after <see cref="ShareCok"/>: a hostile creature that did not flee was in the list (oracle tests).</summary>
    internal bool CokHostileFound => _hostileFound;

    private bool IsCok => EclProfiles.IsKrynn(_memory.Profile); // Death Knights too; DkkAfterCombat holds its own steps

    /// <summary>
    /// CoK's summary <c>tpov_0047:0b23</c> (read s221 F2; oracle <c>cok_after_oracle.py --summary</c>): Curse's
    /// <c>tpov_0045:0abc</c> lines and state (<see cref="CotabSummary"/>: a hostile found or a duel picks fled / won /
    /// won the duel / lost, else found treasure), with SotSB's $4CF5 (globals +0x3EA, <see cref="SotsbNoExperienceCell"/>)
    /// on top: while set, the found-treasure line gives way to the bank's two lines on rows 5 and 7
    /// (<see cref="AfterCombatSummary.BankFee"/>) and the experience lines (rows 5, 7) are left out.
    /// </summary>
    public AfterCombatOutcome CokSummary(AfterCombatOutcome outcome)
    {
        var shown = CotabSummary(outcome);
        var (line, experience) = CokSummaryLines(shown.Summary ?? AfterCombatSummary.None,
            _memory.Read(SotsbNoExperienceCell));
        return shown with { Summary = line, ExperienceShown = experience };
    }

    /// <summary><c>tpov_0047:0b23</c>'s use of $4CF5 (<paramref name="noExperience"/>) on Curse's pick
    /// <paramref name="line"/>: the line shown and whether the experience lines are.</summary>
    public static (AfterCombatSummary Line, bool ExperienceShown) CokSummaryLines(AfterCombatSummary line,
        ushort noExperience) =>
        (line == AfterCombatSummary.FoundTreasure && noExperience != 0 ? AfterCombatSummary.BankFee : line,
            noExperience == 0);

    /// <summary>CoK's carry check <c>tpov_00a8:32b0</c> for the hand-back <c>tpov_004a:034c</c>: false loses the item.
    /// Null: every item fits.</summary>
    public Func<EclCharacter, byte[], bool>? CokCanCarry { get; init; }

    /// <summary>
    /// <c>tpov_0047:0037</c>, CoK's share: Curse's <c>tpov_0045:0037</c> but only a creature that is not a party member
    /// (combat record +0x13 = 1) adds its coins, all seven words +0xEB.. to the pool (DS:6B0C), and the pool is worth
    /// <see cref="PoolExperienceCok"/>. A duel (DS:883E): 100 × the current creature's highest level (+0xD6). The divisor
    /// is ($7F3E − DS:883F) unsigned (0: the original halts; fixed as Curse's, share 0).
    /// </summary>
    internal int ShareCok(byte notInPlay)
    {
        if (_state.Duel)
        {
            var cur = _memory.Party?.Current;
            return cur is null ? 0 : (short)(ushort)((sbyte)cur[CombatRules.LevelHighest] * 100);
        }
        int total = 0;
        foreach (var c in List)
        {
            var s = StatusOf(c);
            if (c[CombatRules.Hostile] != 1 || s == CreatureStatus.Okay || s == CreatureStatus.Fled)
                continue;
            _hostileFound = true;
            if (NotParty(c))
                for (int k = 0; k < 7; k++)
                    _state.Money[k] += FightItemScreens.Coins(c, k);
            total = unchecked(total + CombatRules.CreatureExperience(c));
            if (Get(NoCombatItems) == 1)
                continue;
            foreach (var item in c.Items)
            {
                var copy = (byte[])item.Clone();
                copy[CombatRules.ItemEquipped] = 0;
                _state.TreasureItems.Insert(0, copy);
            }
        }
        total = unchecked(total + PoolExperienceCok(_state.Money));
        foreach (var item in _state.TreasureItems)
        {
            if (ReferenceEquals(item, _state.LastThrownItem)) // DS:60A2
                break;
            total = unchecked(total + CombatRules.ItemExperience(item));
        }
        int divisor = (ushort)(Get(PartySize) - notInPlay);
        if (divisor == 0)
        {
            _diagnostics.Add("after combat: the experience share divides by 0 (the original halts, run-time error 200); share 0");
            return 0;
        }
        return total / divisor;
    }

    /// <summary>CoK's pool experience (<c>tpov_0047:0037</c>, longints): pool 0 / 100 + pool 1 / 20 + pool 2 / 10 + pool 3 +
    /// pool 4 × 2 + pool 5 × 250 + pool 6 × 2200.</summary>
    public static int PoolExperienceCok(IReadOnlyList<uint> pool) => unchecked(
        (int)pool[0] / 100 + (int)pool[1] / 20 + (int)pool[2] / 10 + (int)pool[3] + (int)pool[4] * 2 +
        (int)pool[5] * 250 + (int)pool[6] * 2200);

    /// <summary>
    /// <c>tpov_0047:185f</c>, the first thing CoK's step <c>:1968</c> does: every item held away (DS:609E,
    /// <see cref="EncounterState.CokHeldItems"/>) goes back to its owner, bytes +0x2A..+0x2D cleared, through
    /// <c>tpov_004a:034c</c>: the carry check <see cref="CokCanCarry"/>, and when it fails the item is lost (the original
    /// first shows the shop's "OverLoaded" line, tpov_004a CS:0341 through tpov_00e6:007a: a diagnostic here, the step
    /// has no text sink); else it is added at the end of the owner's items and the owner recalculated.
    /// </summary>
    private void ReturnHeldCok()
    {
        foreach (var (owner, item) in _state.CokHeldItems)
        {
            var copy = (byte[])item.Clone();
            Array.Clear(copy, 0x2A, 4);
            if (CokCanCarry is { } can && !can(owner, copy))
            {
                _diagnostics.Add("after combat: OverLoaded: a held item does not fit its owner and is lost (tpov_004a:034c)");
                continue;
            }
            owner.Items.Add(copy);
            Recalculate?.Invoke(owner);
        }
        _state.CokHeldItems.Clear();
    }
}
