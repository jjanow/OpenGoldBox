namespace GoldBox.Client;

/// <summary>
/// The item options and the Gold Box Companion's party tools and cheats (phase 6 lanes E and H, docs/party-tools.md).
/// SORT ITEMS is a preference, on by default; the cheats are off by default. The OPTIONS page shows them under ITEMS
/// and CHEATS (<see cref="SettingToggle.SortItems"/> …). The item details page is standard since s207 (no switch).
/// </summary>
public sealed partial class ClientSettings
{
    /// <summary>ITEMS: the Items page shows a member's items sorted (readied, slot, type, plus). Ours: no original or
    /// GBC sorts. A preference, on by default (s207).</summary>
    public bool SortItems { get; set; } = true;

    /// <summary>TRAINING: a character who trains keeps the experience above one level, in every game (the programs cut it).
    /// Ours, a preference, on by default (user, s234).</summary>
    public bool KeepTrainingExperience { get; set; } = true;

    /// <summary>CHEATS (GBC): identify every item in a member's pack when the pack's item count changes.</summary>
    public bool AutoIdentify { get; set; }

    /// <summary>CHEATS (GBC): keep stacks of arrows, bolts and darts at <see cref="AutoAmmoAmount"/>; 0 = off.</summary>
    public int AutoAmmoAmount { get; set; }

    /// <summary>The highest plus auto-ammo tops up, one value for every game (s207; GBC kept one per game, 0 for PoR and
    /// 1 for SotSB, GBC 2.65 Data/Configuration.txt, docs/party-tools.md section 3); default 0, plain ammunition only.
    /// An old file's <c>AutoAmmoMaxPlusSotsb</c> is ignored.</summary>
    public int AutoAmmoMaxPlus { get; set; }

    /// <summary>CHEATS (GBC): Quick off for the party after each fight.</summary>
    public bool QuickOffAfterFight { get; set; }

    /// <summary>CHEATS (ours): no race's level limit in training and no race's class list in Create
    /// (<see cref="GoldBox.Core.Game.RaceLimitCheat"/>, docs/party-tools.md section 3).</summary>
    public bool IgnoreRaceLimits { get; set; }

    /// <summary>TRAINING (ours): Pool of Radiance's Create offers paladins and rangers
    /// (<see cref="GoldBox.Core.Game.PorKnights"/>, docs/party-tools.md section 3).</summary>
    public bool PaladinsAndRangers { get; set; }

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
