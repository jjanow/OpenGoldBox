using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The loot menu's rules (GAME.OVR 0x644B, DS:49F3 = 6; docs/re/combat-format.md "Loot menu"), read whole s51 and run
/// under emulation (<c>tools/scripts/por_venue_oracle.py</c> "loot", test <c>VenueProgramTests</c>): Detect's spell and
/// its cast. The loop itself, Take 0x62B6 and the item take 0x6184 are the shell's Treasure since backlog step 18b merge
/// step 7 (<see cref="Shell.ShellTreasure"/>, the same shape: the line's entries <see cref="Shell.ShellTreasure.Offered"/>).
/// </summary>
public static class LootRules
{
    /// <summary>The spell ids the loot menu's D casts: Detect Magic, cleric (5) and magic-user (11).</summary>
    public const int ClericDetect = 5, MageDetect = 11;

    private static readonly CreatureRef Memorised = CreatureField.SpellsMemorised;
    private const int Slots = 21;

    /// <summary>Curse's third Detect Magic (id 0x4D, the spell table's casting class 1, ids 77–80).</summary>
    public const int CotabThirdDetect = 0x4D;

    /// <summary>Death Knights' fourth Detect Magic.</summary>
    public const int DkkFourthDetect = 0x67;

    /// <summary>
    /// 0x64A6–0x64FD: only when there are items, the memorised bytes 0x17 + k (k = 0..20) of the current character
    /// DS:5D92 are walked until the first one equal to 5 or 11 (a spell still to be memorised, id + 0x80, does not
    /// count); its id is the spell D casts ([bp−0x10B]). 0 = none: the line has no Detect and D is no hotkey.
    /// Curse (<c>tpov_0045:10c3</c>, the record's layout): the 84 slots at +0x1E, the ids 5, 11 and 0x4D (all three
    /// named Detect Magic), and only while the current character is in play (+0x196 ≠ 0).
    /// </summary>
    public static int DetectSpell(EclCharacter? current, bool items)
    {
        if (!items || current is null)
            return 0;
        // Curse tpov_0045:10c3 and SotSB tpov_0072:0fb0 (75 slots, in play 0x1A7): the same three ids, in play only
        bool cotab = ReferenceEquals(current.Layout, CreatureLayout.Cotab) || ReferenceEquals(current.Layout, CreatureLayout.Sotsb)
            || ReferenceEquals(current.Layout, CreatureLayout.Dkk); // tpov_003b:0eed (74 slots, 0x67 also)
        if (cotab && current[CombatRules.InPlay] == 0)
            return 0;
        int slots = cotab ? current.Layout!.Count(CreatureField.SpellsMemorised) : Slots;
        for (int k = 0; k < slots; k++)
            if (current[Memorised + k] is ClericDetect or MageDetect || cotab && current[Memorised + k] == CotabThirdDetect
                || current.Layout == CreatureLayout.Dkk && current[Memorised + k] == DkkFourthDetect)
                return current[Memorised + k];
        return 0;
    }

    /// <summary>
    /// D (0x65F0–0x6605): the cast 0x27C38(spell, ai 0, announce 0, var done) with the spell found by
    /// <see cref="DetectSpell"/>, done being the menu's extended cell [bp−0x106] (0 for a letter; nothing reads it
    /// after). Detect Magic's target mode is 1 (the caster), so no pick, no question and no combat-only branch: the
    /// caster's invisibility goes, the memorised copy is removed, and the spell's routine 0x28101 adds effect 5 (the
    /// naming routine's "* " marker on magical items) through 0x2C540 with its message. The loop then runs again
    /// (no redraw). Returns the cast's outcome.
    /// </summary>
    public static CampCast.Outcome Detect(CampCast cast, int spell, CampCast.Hooks? hooks = null)
    {
        bool done = false;
        return cast.Run(spell, announce: false, hooks ?? new CampCast.Hooks(), ref done);
    }
}
