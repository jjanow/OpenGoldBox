namespace GoldBox.Core.Shell.Rules1992;

/// <summary>
/// The camp's 1992 rules (docs/re/rules-1992.md section 5): LOAD from camp (DQK file 0x476AE) and when REST and FIX are
/// offered (DQK file 0x4759B, TotSF <c>tpov_0074:11c2</c>, PoD's camp menu).
/// </summary>
public static class CampRules1992
{
    /// <summary>DQK's question before a load from camp (DS:7D7A).</summary>
    public const string LoadUnsaved = "Game not saved. Load anyway?";

    /// <summary>
    /// LOAD from camp: the question <see cref="LoadUnsaved"/> is asked only when a party exists and the game has not been
    /// saved since its last change; No goes back to the camp menu. Otherwise (or on Yes) the load runs, the script stops
    /// and the camp ends. DQK sets the flag on save and clears it where the camp ends (0x47B9F, DS:AE5B): one camp's save answers for that camp.
    /// </summary>
    public static bool AskBeforeLoad(bool partyExists, bool saved) => partyExists && !saved;

    /// <summary>
    /// REST (and DQK's FIX) are left out of the camp and Magic lines when the area's rest is never safe: the rest roll's
    /// percent (TotSF global byte 0x2B, DQK game byte 0x2C) at 100 or more and the safe ticks byte (TotSF 0x2A, DQK
    /// 0x2B) = 1. PoR, Curse and SotSB, whose own camp lines always hold REST, get it on their own cells
    /// (<see cref="Game.CampRest.RestOffered"/>; docs/re/rules-1992.md section 5).
    /// </summary>
    public static bool RestOffered(int restPercent, int safeTicks) => !(restPercent >= 100 && safeTicks == 1);
}
