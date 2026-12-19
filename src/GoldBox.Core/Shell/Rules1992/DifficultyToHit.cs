using GoldBox.Core.Game;

namespace GoldBox.Core.Shell.Rules1992;

/// <summary>
/// What the 1992 programs do with the difficulty LEVEL besides monster HP (docs/re/rules-1992.md section 3): the party's
/// to-hit. TotSF <c>tpov_00fb:1605</c>, DQK file 0x84E8 and MC <c>tpov_0092:05f2</c> (and PoD <c>tpov_00e2:123e</c>) add
/// to an attacker on the party side +2 at Novice, +1 at Squire, 0 at Veteran, −1 at Adept, −2 at Champion, on top of the
/// party's to-hit modifier byte (signed byte arithmetic); a hostile attacker gets the monsters' modifier, no level term.
/// <para><b>Experience is not scaled by the level</b> in any of the three programs (every read of the level was found:
/// the menu, the new-game reset, the monster HP and this term); the after-combat share and award never read it. So
/// there is no experience factor: PoR and Curse, which already scale monster HP as SotSB does
/// (<see cref="DifficultyRules.ScaleMonster"/>), get this to-hit term to have the whole 1992 rule.</para>
/// </summary>
public static class DifficultyToHit
{
    /// <summary>The level's term for a party-side attacker: Novice +2, Squire +1, Veteran 0, Adept −1, Champion −2.</summary>
    public static int PartyTerm(DifficultyLevel level) => level switch
    {
        DifficultyLevel.Novice => 2,
        DifficultyLevel.Squire => 1,
        DifficultyLevel.Adept => -1,
        DifficultyLevel.Champion => -2,
        _ => 0,
    };

    /// <summary>
    /// The attacker's to-hit modifier as the programs build it: a party-side attacker the party's modifier byte plus
    /// <see cref="PartyTerm"/> (as a signed byte: the sum is kept in a byte), a hostile attacker the monsters' byte. The
    /// level is always set (s207; VETERAN adds nothing, as PoR's and Curse's own fights).
    /// </summary>
    public static int Modifier(bool partySide, byte partyModifier, byte monsterModifier, DifficultyLevel level) =>
        partySide
            ? (sbyte)(byte)(partyModifier + PartyTerm(level))
            : (sbyte)monsterModifier;
}
