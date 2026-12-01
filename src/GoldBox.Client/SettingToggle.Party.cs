namespace GoldBox.Client;

/// <summary>The OPTIONS page's ITEMS and CHEATS rows (docs/party-tools.md). Off (the first word) is the original.</summary>
public sealed partial class SettingToggle
{
    private static SettingToggle OnOff(string label, Func<bool> get, Action<bool> set, ClientSettings settings, Action? saved,
        IReadOnlyList<string> help, string explanation = "", string padExplanation = "") =>
        new(label, ["OFF", "ON"], () => get() ? 1 : 0, i =>
        {
            set(i != 0);
            (saved ?? settings.Save)();
        }, help)
        {
            Explanation = explanation,
            PadExplanation = padExplanation,
        };

    /// <summary>ITEMS: the item details page (ours).</summary>
    public static SettingToggle ItemDetails(ClientSettings s, Action? saved = null) =>
        OnOff("ITEM DETAILS", () => s.ItemDetails, v => s.ItemDetails = v, s, saved,
            ["ITEMS PAGE: L, PAD X OR CLICK DETAILS", "SHOWS THE ITEM'S NUMBERS (OURS)"],
            "THE ITEMS PAGE GETS A DETAILS MARK: L OR A CLICK ON IT SHOWS EVERY NUMBER OF THE CHOSEN ITEM (PLUS, " +
                "WEIGHT, VALUE, DAMAGE, RANGE, WHICH CLASSES MAY USE IT), EVEN IF NOT IDENTIFIED. READ ONLY. OFF IS " +
                "THE ORIGINAL GAME. OURS: NO GOLD BOX GAME HAS IT.",
            "THE ITEMS PAGE GETS A DETAILS MARK: X OR A CLICK ON IT SHOWS EVERY NUMBER OF THE CHOSEN ITEM (PLUS, " +
                "WEIGHT, VALUE, DAMAGE, RANGE, WHICH CLASSES MAY USE IT), EVEN IF NOT IDENTIFIED. READ ONLY. OFF IS " +
                "THE ORIGINAL GAME. OURS: NO GOLD BOX GAME HAS IT.");

    /// <summary>ITEMS: sorted Items pages (ours).</summary>
    public static SettingToggle SortItems(ClientSettings s, Action? saved = null) =>
        OnOff("SORT ITEMS", () => s.SortItems, v => s.SortItems = v, s, saved,
            ["ITEMS PAGE: READIED FIRST, BY KIND,", "PLUS (OURS: NO GOLD BOX GAME SORTS)"],
            "EACH TIME THE ITEMS PAGE IS SHOWN, THE MEMBER'S ITEMS ARE SORTED: READIED FIRST, THEN BY KIND (WEAPONS, " +
                "ARMOR ... SCROLLS), BY TYPE, HIGHER PLUS FIRST. OFF: THE PACK'S OWN ORDER, AS THE ORIGINAL GAME. " +
                "OURS: NO GOLD BOX GAME AND NOT THE GOLD BOX COMPANION SORTS.");

    /// <summary>The auto-ammo amounts offered (0 = off; GBC's default 50).</summary>
    public static readonly int[] AmmoAmounts = [0, 20, 50, 99];

    /// <summary>CHEATS: auto-identify (GBC).</summary>
    public static SettingToggle AutoIdentify(ClientSettings s, Action? saved = null) =>
        OnOff("AUTO-IDENTIFY", () => s.AutoIdentify, v => s.AutoIdentify = v, s, saved,
            ["CHEAT (GBC): ITEMS IN THE PACKS ARE", "IDENTIFIED WHEN A PACK CHANGES"],
            "A CHEAT. WHEN A MEMBER'S ITEM COUNT CHANGES, EVERY ITEM IN THAT MEMBER'S PACK IS IDENTIFIED, AS THE " +
                "SHOP'S ID WOULD. LOOT NOT YET TAKEN STILL NEEDS DETECT MAGIC. OFF IS THE ORIGINAL GAME. FROM THE " +
                "GOLD BOX COMPANION (GBC).");

    /// <summary>CHEATS: auto-ammo (GBC), OFF / 20 / 50 / 99.</summary>
    public static SettingToggle AutoAmmo(ClientSettings s, Action? saved = null) =>
        new("AUTO-AMMO", [.. AmmoAmounts.Select(a => a == 0 ? "OFF" : a.ToString(System.Globalization.CultureInfo.InvariantCulture))],
            () => Math.Max(0, Array.IndexOf(AmmoAmounts, s.AutoAmmoAmount)), i =>
            {
                s.AutoAmmoAmount = AmmoAmounts[i];
                (saved ?? s.Save)();
            },
            ["CHEAT (GBC): ARROWS, BOLTS AND DARTS", "KEPT AT THIS COUNT OUTSIDE FIGHTS"])
        {
            Explanation = "A CHEAT. OUTSIDE FIGHTS, EACH STACK OF ARROWS, BOLTS OR DARTS IS RAISED TO THIS COUNT " +
                "(20, 50 OR 99), NEVER LOWERED; ONLY AMMUNITION WITH NO PLUS, UNLESS THE SETTINGS FILE ALLOWS MORE. " +
                "OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC). GBC'S DEFAULT IS 50.",
        };

    /// <summary>CHEATS: Quick off after each fight (GBC).</summary>
    public static SettingToggle QuickOff(ClientSettings s, Action? saved = null) =>
        OnOff("QUICK OFF AFTER FIGHTS", () => s.QuickOffAfterFight, v => s.QuickOffAfterFight = v, s, saved,
            ["GBC: EVERY FIGHT ENDS WITH THE PARTY", "OFF QUICK (BACK UNDER YOUR CONTROL)"],
            "WHEN A FIGHT ENDS, QUICK (THE COMPUTER FIGHTS FOR THE MEMBER) IS TURNED OFF FOR THE PARTY'S OWN " +
                "MEMBERS, SO EACH FIGHT STARTS UNDER YOUR CONTROL. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX " +
                "COMPANION (GBC).");

    /// <summary>CHEATS: the party tools (GBC), each on the controls screen's PARTY TOOLS page when on.</summary>
    public static SettingToggle[] PartyTools(ClientSettings s, Action? saved = null) =>
    [
        OnOff("LEVEL UP ANYWHERE", () => s.ToolLevelUp, v => s.ToolLevelUp = v, s, saved,
            ["CHEAT (GBC): PARTY TOOLS TRAINS WITH", "NO HALL AND NO GOLD (F1, PARTY TOOLS)"],
            "A CHEAT. ADDS LEVEL UP TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): AN OKAY MEMBER " +
                "WITH THE XP TRAINS AT ONCE, NO HALL, NO GOLD, SEVERAL LEVELS IF EARNED, BY THE GAME'S OWN RULES. " +
                "RACE LIMITS STAY. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS LEVEL UP TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): AN OKAY MEMBER " +
                "WITH THE XP TRAINS AT ONCE, NO HALL, NO GOLD, SEVERAL LEVELS IF EARNED, BY THE GAME'S OWN RULES. " +
                "RACE LIMITS STAY. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("FIX STATS", () => s.ToolFixStats, v => s.ToolFixStats = v, s, saved,
            ["CHEAT (GBC): THAC0, SAVES AND SLOTS", "FROM THE LEVELS (F1, PARTY TOOLS)"],
            "A CHEAT. ADDS FIX STATS TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): THAC0, SAVING " +
                "THROWS, SPELL SLOTS AND THIEF SKILLS OF THE WHOLE PARTY ARE SET AGAIN FROM THEIR LEVELS, BY THE " +
                "GAME'S OWN ROUTINE. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS FIX STATS TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): THAC0, SAVING " +
                "THROWS, SPELL SLOTS AND THIEF SKILLS OF THE WHOLE PARTY ARE SET AGAIN FROM THEIR LEVELS, BY THE " +
                "GAME'S OWN ROUTINE. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("ENCAMP-FIX", () => s.ToolEncampFix, v => s.ToolEncampFix = v, s, saved,
            ["CHEAT (GBC): HEAL THE PARTY AT ONCE,", "NO TIME PASSES (F1, PARTY TOOLS)"],
            "A CHEAT. ADDS ENCAMP-FIX TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): THE WHOLE PARTY " +
                "IS HEALED AT ONCE, AS BY RESTING, BUT NO TIME PASSES. THE DEAD, PETRIFIED AND THOSE WITH MUMMY ROT " +
                "ARE NOT HEALED. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS ENCAMP-FIX TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): THE WHOLE " +
                "PARTY IS HEALED AT ONCE, AS BY RESTING, BUT NO TIME PASSES. THE DEAD, PETRIFIED AND THOSE WITH " +
                "MUMMY ROT ARE NOT HEALED. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("FIX DRAIN", () => s.ToolFixDrain, v => s.ToolFixDrain = v, s, saved,
            ["CHEAT (GBC): ENCAMP-FIX ALSO RESTORES", "DRAINED LEVELS (AS RESTORATION)"],
            "A CHEAT FOR ENCAMP-FIX ON THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): BEFORE HEALING, " +
                "EACH DRAINED LEVEL IS GIVEN BACK AS THE RESTORATION SPELL DOES. NEEDS ENCAMP-FIX ON. OFF IS THE " +
                "ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT FOR ENCAMP-FIX ON THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): BEFORE HEALING, " +
                "EACH DRAINED LEVEL IS GIVEN BACK AS THE RESTORATION SPELL DOES. NEEDS ENCAMP-FIX ON. OFF IS THE " +
                "ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("RACE HACK", () => s.ToolRaceHack, v => s.ToolRaceHack = v, s, saved,
            ["CHEAT (GBC): DEMI-HUMANS BECOME HUMAN", "(NO LIMIT); RESTORE RACES UNDOES IT"],
            "A CHEAT. ADDS RACE HACK TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): EVERY DEMI-HUMAN " +
                "BECOMES HUMAN, SO NO RACE LIMIT STOPS TRAINING. RESTORE RACES PUTS THE RACES BACK, ALSO AFTER A " +
                "SAVE AND LOAD. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS RACE HACK TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): EVERY " +
                "DEMI-HUMAN BECOMES HUMAN, SO NO RACE LIMIT STOPS TRAINING. RESTORE RACES PUTS THE RACES BACK, ALSO " +
                "AFTER A SAVE AND LOAD. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("CLASS CONVERSIONS", () => s.ToolClassConversion, v => s.ToolClassConversion = v, s, saved,
            ["CHEAT (GBC): FIGHTER 1 TO PALADIN OR", "RANGER (SWEEPS), THIEF 1 TO MONK"],
            "A CHEAT. ADDS CLASS CONVERSION TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): A " +
                "SINGLE-CLASS LEVEL 1 FIGHTER BECOMES A PALADIN OR RANGER (SWEEPING AS FIGHTERS), SUCH A THIEF A MONK, IF " +
                "ABILITIES AND ALIGNMENT ALLOW. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS CLASS CONVERSION TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): A " +
                "SINGLE-CLASS LEVEL 1 FIGHTER BECOMES A PALADIN OR RANGER (SWEEPING AS FIGHTERS), SUCH A THIEF A MONK, IF " +
                "ABILITIES AND ALIGNMENT ALLOW. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("INVENTORY COPY", () => s.ToolInventoryCopy, v => s.ToolInventoryCopy = v, s, saved,
            ["CHEAT (GBC): COPY ONE MEMBER'S ITEMS", "TO ANOTHER, UNREADIED"],
            "A CHEAT. ADDS INVENTORY COPY TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): EVERY ITEM " +
                "OF ONE MEMBER IS COPIED TO ANOTHER, UNREADIED, UNTIL THAT MEMBER CARRIES 16 ITEMS. OFF IS THE " +
                "ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS INVENTORY COPY TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): EVERY ITEM " +
                "OF ONE MEMBER IS COPIED TO ANOTHER, UNREADIED, UNTIL THAT MEMBER CARRIES 16 ITEMS. OFF IS THE " +
                "ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC)."),
    ];
}
