namespace GoldBox.Client;

/// <summary>Phase 6 lanes C and D (docs/info-panels.md): the read-only information panels. GBC only, no original has them.</summary>
public sealed partial class ClientSettings
{
    /// <summary>
    /// QoL, off = original (the program's own combat screens only): in a fight the info key (<see
    /// cref="Input.GameAction.CombatInfo"/>, Tab / pad Y) or a click on the status panel's name opens the combat
    /// information page (<see cref="Screens.CombatInfoScreen"/>): any creature's live numbers, its effects, and a map of
    /// both sides. Read-only. Changed on the OPTIONS page's COMBAT INFO row.
    /// (No command-line flag: the settings file keeps it.)
    /// </summary>
    public bool CombatInfo { get; set; }

    /// <summary>
    /// QoL, off = original: the party strip (<see cref="Screens.PartyHud"/>) beside the frame: per member an HP bar,
    /// the experience still needed for the next level and the race's limit, good / bad effects and a level-drain mark.
    /// Shown when the window has room beside the frame (the Client opens wider while it is on); the party info key
    /// (<see cref="Input.GameAction.PartyInfo"/>: Tab, pad Guide) or a right click on the party list opens it as a page.
    /// Read-only. Changed on the OPTIONS page's PARTY HUD row.
    /// </summary>
    public bool PartyHud { get; set; }
}
