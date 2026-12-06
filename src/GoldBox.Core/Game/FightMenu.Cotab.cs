using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What Curse's Aim does with a key its Aim menu returns (<see cref="FightMenu.CotabAimKey"/>).</summary>
public enum CotabAimCommand { None, Next, Prev, Manual, Target, Center, Exit }

/// <summary>
/// Curse of the Azure Bonds v1.3's Aim (<c>tpov_008d:3b25</c>, docs/re/cotab-fight.md "Aim"), taken when
/// <see cref="Fight.Program"/> is <see cref="FightProgram.Cotab"/>; PoR's 0x15D53 path is unchanged.
/// </summary>
public sealed partial class FightMenu
{
    /// <summary>
    /// Curse's Aim takes one byte more than PoR's 0x15D53 (its third argument; the Aim menu <c>tpov_008d:3027</c> and
    /// the cursor walk <c>:3395</c> read it): when 0, a creature is never offered as the target outside attack mode
    /// (the candidate list's Target and the walk's Target on a creature; a bare square in square mode still is). The
    /// turn menu passes 1 (with attack mode 1, where the byte is not read by the menu); the cast's aim
    /// <c>tpov_008d:201c</c> passes "spell ≠ <see cref="CotabAimNoCreatureSpell"/>".
    /// </summary>
    private bool _cotabAimTakesCreature = true;

    /// <summary><c>tpov_008d:3b25</c> with all its arguments (creature = this menu's; range, attack mode, square mode,
    /// creature target): the turn menu's Aim is (0xFF, 1, 0, 1), the cast's aim attack mode 0.</summary>
    internal bool CotabAim(int range, bool attack, bool squareMode, bool takesCreature, out EclCharacter? result, out (int X, int Y)? square)
    {
        _cotabAimTakesCreature = takesCreature;
        try { return AimAt(range, attack, squareMode, out result, out square); }
        finally { _cotabAimTakesCreature = true; }
    }

    /// <summary><c>tpov_008d:3395</c>, the cursor walk, with all its arguments (see <see cref="Manual"/>).</summary>
    internal bool CotabManual(EclCharacter start, int range, bool attack, bool squareMode, bool takesCreature, out EclCharacter? result, out (int X, int Y)? square)
    {
        _cotabAimTakesCreature = takesCreature;
        try { return Manual(start, range, attack, squareMode, out result, out square); }
        finally { _cotabAimTakesCreature = true; }
    }

    /// <summary>The spell whose aim (<c>tpov_008d:201c</c>) passes 0 as Aim's third argument: 0x53 = 83, Dimension Door
    /// (its square must be free: docs/re/cotab-spells.md §15).</summary>
    public const int CotabAimNoCreatureSpell = 0x53;

    /// <summary>
    /// <c>tpov_008d:3b25</c>'s dispatch of the key its Aim menu (<c>:3027</c>, the menu routine <c>tpov_0104:03d8</c> with
    /// extended keys allowed: <see cref="CotabMenuRead"/>) returns. Not extended: N next, P previous, M the cursor walk
    /// (Manual), T Target, C centre (the letters H, K, G, O, Q, I also reach the walk, but the menu returns only the
    /// hotkeys of its entries). Extended (DS:72AF ≠ 0): a key in the set CS:0x3B05 (0x47 Home, 0x48 Up, 0x49 PgUp, 0x4B
    /// Left, 0x4D Right, 0x4F End, 0x50 Down, 0x51 PgDn; through DS:279F the digits 1–4 and 6–9 too) goes to the walk;
    /// it is not a step there: the walk starts on the candidate and reads its own keys (PoR's Aim menu has no extended
    /// keys). The loop ends on a key in the set CS:0x3AE5 (0 Escape, E), extended or not.
    /// </summary>
    public static CotabAimCommand CotabAimKey(byte key, bool extended)
    {
        if (key is 0 or (byte)'E')
            return CotabAimCommand.Exit;
        if (extended)
            return key is 0x47 or 0x48 or 0x49 or 0x4B or 0x4D or 0x4F or 0x50 or 0x51 ? CotabAimCommand.Manual : CotabAimCommand.None;
        return key switch
        {
            (byte)'N' => CotabAimCommand.Next,
            (byte)'P' => CotabAimCommand.Prev,
            (byte)'M' or (byte)'H' or (byte)'K' or (byte)'G' or (byte)'O' or (byte)'Q' or (byte)'I' => CotabAimCommand.Manual,
            (byte)'T' => CotabAimCommand.Target,
            (byte)'C' => CotabAimCommand.Center,
            _ => CotabAimCommand.None,
        };
    }
}
