namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn v1.2's turn menu where it is not Curse's (s219 lane B2; docs/re/cok-combat.md section 7).</summary>
public sealed partial class FightMenu
{
    /// <summary>CoK <c>tpov_0058:08d5</c>: the memorised-spell scan runs over bytes 0x1E..0x57 (slots 0..0x39; Curse
    /// 0..0x53).</summary>
    private int CokSpellSlotsLast => CokSpellLists.Slots(KrynnRecord.LayoutOf(Creature)) - 1;

    /// <summary>
    /// CoK <c>tpov_0058:08d5</c>'s Turn test past the cleric levels (the same as Curse's): combat record +0x11 below
    /// DS:8859 (<see cref="Fight.CokUndeadLoaded"/>; Curse: +0x11 = 0), as in the AI's gate <c>tpov_005b:024b</c>.
    /// </summary>
    public static bool CokTurnOffered(Fight fight, CombatRecord rec) => rec[CombatRecord.TriedTurning] < fight.CokUndeadLoaded;

    /// <summary>CoK <c>tpov_0058:08d5</c>'s "Yell " entry: a kender (race +0x5A = 5) while nobody has yelled this fight
    /// (the far pointer DS:71A7 nil, <see cref="Fight.CokYeller"/>).</summary>
    public static bool CokYellOffered(Fight fight, Ecl.EclCharacter c) =>
        c[Ecl.CreatureField.Race] == Fight.CokKenderRace && fight.CokYeller is null;

    /// <summary>
    /// CoK's menu keys (<c>tpov_0058:0573</c>: the key <c>:08d5</c> returns, then the dispatch on the extended-key flag
    /// DS:6E10): what the key does, or null when the program does nothing and shows the menu again. Not extended: the
    /// hotkey of a shown entry or space (every creature with +0xE7 &lt; 0x80 gets +0x18B = 0). Extended: Alt-M (0x32)
    /// toggles quick magic (DS:7198), Alt-Q (0x10) and Alt-A (0x1E) both make everyone quick, Alt-X (0x2D) asks the gods.
    /// The letters :0573 dispatches are M V A U C T Y and D; any other plain key is read again.
    /// Unlike Curse's <see cref="CotabMenuKey"/> there are no cursor-key steps (Move is the M entry only) and no Alt-R.
    /// </summary>
    public static FightCommand? CokMenuKey(byte key, bool extended, IReadOnlyList<FightCommand> entries) =>
        !extended ? key switch
        {
            0x20 => FightCommand.PartyToManual,
            (byte)'D' => FightCommand.End, // :121c, the Done menu (the shell's words are on the line)
            _ => CokLetters.Where(p => p.Key == key && entries.Contains(p.Cmd)).Select(p => (FightCommand?)p.Cmd).FirstOrDefault(),
        }
        : key switch
        {
            0x32 => FightCommand.ToggleQuickMagic,
            0x10 or 0x1E => FightCommand.AllQuick,
            0x2D => FightCommand.GodsIntervene,
            _ => null,
        };

    private static readonly (byte Key, FightCommand Cmd)[] CokLetters =
    [
        ((byte)'M', FightCommand.Move), ((byte)'V', FightCommand.View), ((byte)'A', FightCommand.Aim),
        ((byte)'U', FightCommand.Use), ((byte)'C', FightCommand.Cast), ((byte)'T', FightCommand.Turn),
        ((byte)'Y', FightCommand.Yell),
    ];
}
