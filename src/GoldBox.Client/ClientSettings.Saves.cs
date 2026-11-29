namespace GoldBox.Client;

/// <summary>
/// The SAVES options (phase 6 lane F, docs/saves-qol.md), each off by default = the original's Save and Load (A–J, the
/// program's slot menus). Shown on the OPTIONS page's SAVES group (<see cref="SettingToggle.SaveOptions"/>).
/// </summary>
public sealed partial class ClientSettings
{
    /// <summary>
    /// QoL, off = original: Load (the party menu's and the training hall's) shows the save list page, a row per save
    /// with its area and game time, instead of the program's letter menu; the Save menus show the same page.
    /// </summary>
    public bool SaveList { get; set; }

    /// <summary>QoL, off = original: slots K–Z besides A–J (engine saves only; an export to the DOS game names an A–J slot).</summary>
    public bool MoreSaveSlots { get; set; }

    /// <summary>QoL, off = original: a Save over a slot keeps the old file as a numbered backup with an optional note.</summary>
    public bool SaveBackups { get; set; }

    /// <summary>
    /// QoL, off = original (0): the number of rotating autosave files, written on an area change and before a fight
    /// (<see cref="Play.SaveBook.AutosaveCounts"/>: 0, 3, 5 or 9).
    /// </summary>
    public int Autosaves { get; set; }

    /// <summary>QoL, off = original: Save from the area's command line outside a fight (PoR saves only in camp and the hall).</summary>
    public bool SaveAnywhere { get; set; }

    /// <summary>The save list page is in use: asked for, or needed by another SAVES option (slots K–Z, backups, autosaves).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool SavePageOn => SaveList || MoreSaveSlots || SaveBackups || Autosaves > 0;
}
