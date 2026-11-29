namespace GoldBox.Client;

/// <summary>The OPTIONS page's ITEMS and CHEATS rows (docs/party-tools.md). Off (the first word) is the original.</summary>
public sealed partial class SettingToggle
{
    private static SettingToggle OnOff(string label, Func<bool> get, Action<bool> set, ClientSettings settings, Action? saved,
        IReadOnlyList<string> help) =>
        new(label, ["OFF", "ON"], () => get() ? 1 : 0, i =>
        {
            set(i != 0);
            (saved ?? settings.Save)();
        }, help);

    /// <summary>ITEMS: the item details page (ours).</summary>
    public static SettingToggle ItemDetails(ClientSettings s, Action? saved = null) =>
        OnOff("ITEM DETAILS", () => s.ItemDetails, v => s.ItemDetails = v, s, saved,
            ["ITEMS PAGE: L, PAD X OR CLICK DETAILS", "SHOWS THE ITEM'S NUMBERS (OURS)"]);

    /// <summary>ITEMS: sorted Items pages (ours).</summary>
    public static SettingToggle SortItems(ClientSettings s, Action? saved = null) =>
        OnOff("SORT ITEMS", () => s.SortItems, v => s.SortItems = v, s, saved,
            ["ITEMS PAGE: READIED FIRST, BY KIND,", "PLUS (OURS: NO GOLD BOX GAME SORTS)"]);

    /// <summary>The auto-ammo amounts offered (0 = off; GBC's default 50).</summary>
    public static readonly int[] AmmoAmounts = [0, 20, 50, 99];

    /// <summary>CHEATS: auto-identify (GBC).</summary>
    public static SettingToggle AutoIdentify(ClientSettings s, Action? saved = null) =>
        OnOff("AUTO-IDENTIFY", () => s.AutoIdentify, v => s.AutoIdentify = v, s, saved,
            ["CHEAT (GBC): ITEMS IN THE PACKS ARE", "IDENTIFIED WHEN A PACK CHANGES"]);

    /// <summary>CHEATS: auto-ammo (GBC), OFF / 20 / 50 / 99.</summary>
    public static SettingToggle AutoAmmo(ClientSettings s, Action? saved = null) =>
        new("AUTO-AMMO", [.. AmmoAmounts.Select(a => a == 0 ? "OFF" : a.ToString(System.Globalization.CultureInfo.InvariantCulture))],
            () => Math.Max(0, Array.IndexOf(AmmoAmounts, s.AutoAmmoAmount)), i =>
            {
                s.AutoAmmoAmount = AmmoAmounts[i];
                (saved ?? s.Save)();
            },
            ["CHEAT (GBC): ARROWS, BOLTS AND DARTS", "KEPT AT THIS COUNT OUTSIDE FIGHTS"]);

    /// <summary>CHEATS: Quick off after each fight (GBC).</summary>
    public static SettingToggle QuickOff(ClientSettings s, Action? saved = null) =>
        OnOff("QUICK OFF AFTER FIGHTS", () => s.QuickOffAfterFight, v => s.QuickOffAfterFight = v, s, saved,
            ["GBC: EVERY FIGHT ENDS WITH THE PARTY", "OFF QUICK (BACK UNDER YOUR CONTROL)"]);

    /// <summary>CHEATS: the party tools (GBC), each on the controls screen's PARTY TOOLS page when on.</summary>
    public static SettingToggle[] PartyTools(ClientSettings s, Action? saved = null) =>
    [
        OnOff("LEVEL UP ANYWHERE", () => s.ToolLevelUp, v => s.ToolLevelUp = v, s, saved,
            ["CHEAT (GBC): PARTY TOOLS TRAINS WITH", "NO HALL AND NO GOLD (F1, PARTY TOOLS)"]),
        OnOff("FIX STATS", () => s.ToolFixStats, v => s.ToolFixStats = v, s, saved,
            ["CHEAT (GBC): THAC0, SAVES AND SLOTS", "FROM THE LEVELS (F1, PARTY TOOLS)"]),
        OnOff("ENCAMP-FIX", () => s.ToolEncampFix, v => s.ToolEncampFix = v, s, saved,
            ["CHEAT (GBC): HEAL THE PARTY AT ONCE,", "NO TIME PASSES (F1, PARTY TOOLS)"]),
        OnOff("FIX DRAIN", () => s.ToolFixDrain, v => s.ToolFixDrain = v, s, saved,
            ["CHEAT (GBC): ENCAMP-FIX ALSO RESTORES", "DRAINED LEVELS (AS RESTORATION)"]),
        OnOff("RACE HACK", () => s.ToolRaceHack, v => s.ToolRaceHack = v, s, saved,
            ["CHEAT (GBC): DEMI-HUMANS BECOME HUMAN", "(NO LIMIT); RESTORE RACES UNDOES IT"]),
        OnOff("CLASS CONVERSIONS", () => s.ToolClassConversion, v => s.ToolClassConversion = v, s, saved,
            ["CHEAT (GBC): FIGHTER 1 TO PALADIN OR", "RANGER (SWEEPS), THIEF 1 TO MONK"]),
        OnOff("INVENTORY COPY", () => s.ToolInventoryCopy, v => s.ToolInventoryCopy = v, s, saved,
            ["CHEAT (GBC): COPY ONE MEMBER'S ITEMS", "TO ANOTHER, UNREADIED"]),
    ];
}
