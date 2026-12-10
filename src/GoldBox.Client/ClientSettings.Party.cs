namespace GoldBox.Client;

/// <summary>
/// The item options and the Gold Box Companion's party tools and cheats (phase 6 lanes E and H, docs/party-tools.md).
/// Every one is off by default (off = the original game). The OPTIONS page shows them under ITEMS and CHEATS
/// (<see cref="SettingToggle.ItemDetails"/> …).
/// </summary>
public sealed partial class ClientSettings
{
    /// <summary>ITEMS: the item details page (the record's numbers, read-only) on the Items page. Ours.</summary>
    public bool ItemDetails { get; set; }

    /// <summary>ITEMS: the Items page shows a member's items sorted (readied, slot, type, plus). Ours: no original or
    /// GBC sorts.</summary>
    public bool SortItems { get; set; }

    /// <summary>CHEATS (GBC): identify every item in a member's pack when the pack's item count changes.</summary>
    public bool AutoIdentify { get; set; }

    /// <summary>CHEATS (GBC): keep stacks of arrows, bolts and darts at <see cref="AutoAmmoAmount"/>; 0 = off.</summary>
    public int AutoAmmoAmount { get; set; }

    /// <summary>The highest plus auto-ammo tops up; 0 (plain ammunition only) is GBC's own default for PoR
    /// (GBC 2.65 Data/Configuration.txt, docs/party-tools.md §3).</summary>
    public int AutoAmmoMaxPlus { get; set; }

    /// <summary>The highest plus auto-ammo tops up on a Secret of the Silver Blades game: 1, GBC's own default for SotSB
    /// (GBC 2.65 Data/Configuration.txt, docs/party-tools.md §3 and "On SotSB").</summary>
    public int AutoAmmoMaxPlusSotsb { get; set; } = 1;

    /// <summary>CHEATS (GBC): Quick off for the party after each fight.</summary>
    public bool QuickOffAfterFight { get; set; }

    /// <summary>CHEATS (GBC): the PARTY TOOLS page's level up without a training hall.</summary>
    public bool ToolLevelUp { get; set; }

    /// <summary>CHEATS (GBC): the PARTY TOOLS page's fix stats.</summary>
    public bool ToolFixStats { get; set; }

    /// <summary>CHEATS (GBC): the PARTY TOOLS page's encamp-fix (heal the party at once).</summary>
    public bool ToolEncampFix { get; set; }

    /// <summary>CHEATS (GBC): encamp-fix also restores drained levels.</summary>
    public bool ToolFixDrain { get; set; }

    /// <summary>CHEATS (GBC): the PARTY TOOLS page's race hack and restore races.</summary>
    public bool ToolRaceHack { get; set; }

    /// <summary>CHEATS (GBC): the PARTY TOOLS page's PoR class conversions.</summary>
    public bool ToolClassConversion { get; set; }

    /// <summary>CHEATS (GBC): the PARTY TOOLS page's inventory copy between members.</summary>
    public bool ToolInventoryCopy { get; set; }

    /// <summary>Any party tool is on: the controls screen shows the PARTY TOOLS row.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool AnyPartyTool => ToolLevelUp || ToolFixStats || ToolEncampFix || ToolRaceHack || ToolClassConversion || ToolInventoryCopy;
}
