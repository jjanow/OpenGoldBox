using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;

namespace GoldBox.Core.Game;

// Secret of the Silver Blades' after-combat summary (docs/re/sotsb-town.md §9 Y1).
public sealed partial class AfterCombat
{
    /// <summary>SotSB's $4CF5 (globals +0x3EA): while set, the summary leaves out the experience lines (rows 5, 7) and the
    /// award <c>tpov_0072:032b</c> gives nothing.</summary>
    public const ushort SotsbNoExperienceCell = 0x4CF5;

    /// <summary>SotSB's $4CF8 (globals +0x3F0): set by the removal <c>tpov_0072:12b1</c> when the first creature it removes
    /// is out of play. Nothing reads it: that store is its only access in the program and no shipped script names it
    /// (s160, docs/re/sotsb-town.md §3).</summary>
    public const ushort SotsbFirstOutCell = 0x4CF8;

    private bool IsSotsb => _memory.Profile.Name == EclProfiles.Sotsb13Name;

    /// <summary>
    /// <c>tpov_0072:0000</c>, SotSB's share: Curse's <c>tpov_0045:0037</c> but for the coins. A duel (DS:A4BA): 100 × the
    /// current creature's highest level (+0xEE). Else every hostile creature (+0x1A8 = 1) that is neither okay nor fled
    /// sets DS:59C0; **only a creature that is not a party member** (combat record +0x13 = 1) adds its coins, and only
    /// the six words +0x105..+0x10F to the pool's dwords 1..6 (the word +0x103 and pool dword 0 are skipped); every one
    /// adds its experience (+0x14E + +0x131 × +0x150) and, unless $7EE3 = 1, its items to the treasure list's head (+0x34
    /// cleared). Then the pool's and the items' experience (to the last thrown item DS:7D40) as Curse's, divided by
    /// ($7F3E − DS:A4BB) as an unsigned word (0: the original halts; fixed as Curse's, share 0).
    /// </summary>
    private int ShareSotsb(byte notInPlay)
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
                for (int k = 1; k < 7; k++)
                    _state.Money[k] += c.Word(CombatRules.Money + k * 2);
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
        total = unchecked(total + CombatRules.PoolExperience(_state.Money));
        foreach (var item in _state.TreasureItems)
        {
            if (ReferenceEquals(item, _state.LastThrownItem)) // DS:7D40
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

    /// <summary>What one creature gets of a share in SotSB (<c>tpov_0072:032b</c>, class +0x6C): Curse's rule but a cleric
    /// needs Wisdom above 14 (Curse 15).</summary>
    public static int ExperienceForSotsb(EclCharacter c, int share) =>
        (sbyte)c[CombatRules.Class] == 0
            ? (c[CombatRules.Wis] > 14 ? share / 10 + share : share)
            : ExperienceForCotab(c, share);

    /// <summary><c>tpov_0072:032b</c>: only while $4CF5 = 0, every creature in play and not animated gets its part
    /// (+0x12C).</summary>
    internal void AwardSotsb(List<EclCharacter> list, int share)
    {
        if (_memory.Read(SotsbNoExperienceCell) != 0)
            return;
        foreach (var c in list)
        {
            if (c[CombatRules.InPlay] == 0 || c[CombatRules.Status] == (byte)CreatureStatus.Animated)
                continue;
            c.SetDWord(CombatRules.Experience, unchecked(c.DWord(CombatRules.Experience) + (uint)ExperienceForSotsb(c, share)));
            CanTrain?.Invoke(c);
        }
    }

    /// <summary>
    /// <c>tpov_0072:13e9</c>, run before the NPC share on the loot path: every item of type 0x37, 0x38 or 0x39 leaves the
    /// treasure list: the giants' boulders (ITEMS rows 0x37–0x39, item word "Boulder"; read s160).
    /// </summary>
    public void SotsbSweepAmmunition() =>
        _state.TreasureItems.RemoveAll(it => it.Length > 0x2E && it[0x2E] is 0x37 or 0x38 or 0x39);

    /// <summary>
    /// The state part of SotSB's summary <c>tpov_0072:09d7</c> (the screen is the caller's): a result line only while a
    /// monster was removed or counted (DS:59C0, Curse's DS:4804: set by the results <c>tpov_0072:0000</c> for a hostile
    /// +0x1A8 = 1 with status +0x1A6 not 0 or 3, and by the removal <c>:12b1</c> for a combat record +0x13 = 1 or a
    /// hostile; cleared by <c>:17b8</c>) or in a duel (DS:A4BA, PoR's duel flag: SotSB only ever clears it and has no
    /// duel CALL, so <c>_state.Duel</c> stays false on SotSB; read s157): not fled (DS:59C1) "the party has won", fled "the party has fled" with the treasure list freed, the pool
    /// DS:87AC cleared and the share 0. SotSB has no lost or duel-won line. The experience lines only while $4CF5 = 0.
    /// Row 10 (found treasure or not) is read from the pool and the list afterwards (<c>tpov_013c:105c</c>).
    /// </summary>
    public AfterCombatOutcome SotsbSummary(AfterCombatOutcome outcome)
    {
        int share = _state.CotabLastShare;
        AfterCombatSummary line = AfterCombatSummary.None;
        if (Flags.HostileFound || _state.Duel)
        {
            if (!Flags.Fled)
                line = AfterCombatSummary.PartyWon;
            else
            {
                line = AfterCombatSummary.PartyFled;
                share = 0;
                _state.TreasureItems.Clear();
                Array.Clear(_state.Money);
            }
        }
        return outcome with
        {
            ExperienceShare = share,
            Summary = line,
            SotsbSummary = true,
            ExperienceShown = _memory.Read(SotsbNoExperienceCell) == 0,
        };
    }
}
