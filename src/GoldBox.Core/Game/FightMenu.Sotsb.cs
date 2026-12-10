namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.3's turn menu (<c>tpov_0089:0a05</c>, its line <c>:0d63</c>; docs/re/sotsb-party.md
/// §8), taken when <see cref="Fight.Sotsb"/> is set; otherwise Curse's (<c>tpov_0057:03ec</c> / <c>:0788</c>).
/// </summary>
public sealed partial class FightMenu
{
    /// <summary>SotSB's fight (<see cref="Fight.Sotsb"/>).</summary>
    private bool Sotsb => Fight.Sotsb;

    /// <summary><c>tpov_0089:0d63</c>'s Cast test reads the memorised bytes 0x1E + 0 .. 0x1E + 0x4A (slot 0 included,
    /// where the AI's cast skips it).</summary>
    public const int SotsbSpellSlotsLast = 0x4A;

    /// <summary>
    /// The words of SotSB's menu line (<c>tpov_0089:0d63</c>, Pascal strings at <c>tpov_0089:0cfa</c>): "Move " when +6
    /// ≠ 0, "View Aim ", "Use " when the item count 0x160 ≠ 0, "Cast " when a memorised byte of slots 0..0x4A is not 0,
    /// cast allowed (+1) ≠ 0 and the no-magic cell [DS:67C6] + 0x1CA ($4BE5) = 0, "Quick Done", and "*" while the debug
    /// flag DS:67EF is set (never in play; no key handles it). No Turn: SotSB has no turning. Shown by the menu routine
    /// <c>tpov_016b:03c9</c> (colours 13, 10, 15) as Curse's.
    /// </summary>
    public static readonly string[] SotsbWords = ["Move", "View", "Aim", "Use", "Cast", "Quick", "Done"];

    /// <summary>
    /// <c>tpov_0089:0a05</c>'s dispatch of a key its menu returns (the menu routine <c>tpov_016b:03c9</c> with extended
    /// keys allowed). The extended keys kept are the set CS:0x0D23 {0x10 Alt-Q, 0x13 Alt-R, 0x1E Alt-A, 0x2D Alt-X,
    /// 0x32 Alt-M}; any other extended key (the cursor keys too) is read again: <b>SotSB has no stepping from the menu
    /// line</b> (Curse's cursor keys step). The loop ends on a key of the set CS:0x0D43 (those five, space and A C D M Q T U
    /// V Y). Not extended: space puts every party member (0xFF &lt; 0x80) back under the player (0x1A9 = 0); an entry's
    /// hotkey runs it (Q makes the creature quick and runs its AI turn; M Move with 0x20; V View; A Aim; U Use; C Cast;
    /// D Done). Y ends the actions (<c>tpov_0151:2dec</c>) and T does nothing, but no entry has those letters
    /// (left out, dead branches: the menu routine returns only the shown entries' hotkeys). Extended: Alt-M toggles quick magic (DS:8E14,
    /// "Magic On" / "Magic Off"), Alt-Q and <b>Alt-A</b> make everyone quick (initiative 0x14, every creature
    /// <c>:19c1</c>; also DS:8F4A − 1, so the same slot runs again), Alt-X <c>tpov_00c9:3e2d</c> ("That doesn't work" when it fails), Alt-R
    /// nothing.
    /// </summary>
    public static FightCommand? SotsbMenuKey(byte key, bool extended, IReadOnlyList<FightCommand> entries)
    {
        if (!extended)
            return key == 0x20 ? FightCommand.PartyToManual
                : entries.Where(e => e < FightCommand.ToggleQuickMagic && e != FightCommand.Fire)
                    .Select(e => (FightCommand?)e).FirstOrDefault(e => e.ToString()![0] == key);
        return key switch
        {
            0x32 => FightCommand.ToggleQuickMagic,
            0x10 or 0x1E => FightCommand.AllQuick,
            0x2D => FightCommand.GodsIntervene,
            0x13 => FightCommand.AltR,
            _ => null,
        };
    }
}
