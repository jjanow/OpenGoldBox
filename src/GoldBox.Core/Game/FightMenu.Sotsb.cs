namespace GoldBox.Core.Game;

/// <summary>
/// Secret of the Silver Blades v1.3's turn menu rules (<c>tpov_0089:0a05</c>, its line <c>:0d63</c>; docs/re/sotsb-party.md
/// section 8), taken when <see cref="Fight.Sotsb"/> is set; otherwise Curse's (<c>tpov_0057:03ec</c> / <c>:0788</c>).
/// The line itself is the shell's (<see cref="FightMenu.Entries"/>): no Turn in SotSB.
/// </summary>
public sealed partial class FightMenu
{
    /// <summary>SotSB's fight (<see cref="Fight.Sotsb"/>).</summary>
    private bool Sotsb => Fight.Sotsb;

    /// <summary><c>tpov_0089:0d63</c>'s Cast test reads the memorised bytes 0x1E + 0 .. 0x1E + 0x4A (slot 0 included,
    /// where the AI's cast skips it).</summary>
    public const int SotsbSpellSlotsLast = 0x4A;
}
