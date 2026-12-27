namespace GoldBox.Client;

/// <summary>The OPTIONS page's ITEMS and CHEATS rows (docs/party-tools.md). SORT ITEMS is on by default, the cheats off.</summary>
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

    /// <summary>ITEMS: sorted Items pages (ours).</summary>
    public static SettingToggle SortItems(ClientSettings s, Action? saved = null) =>
        OnOff("SORT ITEMS", () => s.SortItems, v => s.SortItems = v, s, saved,
            ["ITEMS PAGE: READIED FIRST, BY KIND,", "PLUS (OURS: NO GOLD BOX GAME SORTS)"],
            "EACH TIME THE ITEMS PAGE IS SHOWN, THE MEMBER'S ITEMS ARE SORTED: READIED FIRST, THEN BY KIND (WEAPONS, " +
                "ARMOR ... SCROLLS), BY TYPE, HIGHER PLUS FIRST. OFF: THE PACK'S OWN ORDER. ON BY DEFAULT. " +
                "OURS: NO GOLD BOX GAME AND NOT THE GOLD BOX COMPANION SORTS.");

    /// <summary>TRAINING: the experience above one level is kept (ours).</summary>
    public static SettingToggle KeepTrainingExperience(ClientSettings s, Action? saved = null) =>
        OnOff("KEEP XP WHEN TRAINING", () => s.KeepTrainingExperience, v => s.KeepTrainingExperience = v, s, saved,
            ["TRAINING KEEPS THE XP ABOVE ONE LEVEL", "(OFF: THE HALL CUTS IT, AS THE GAMES)"],
            "ON: A CHARACTER WHO TRAINS KEEPS ALL XP, ALSO THE TOTAL A MULTI-CLASS CHARACTER SHARES. ONE VISIT TO A " +
                "HALL STILL GIVES NO MORE LEVELS THAN THE GAME ALLOWS; COME BACK FOR THE NEXT. OFF: AS THE GAMES, XP " +
                "ABOVE ONE LEVEL IS LOST WHEN TRAINING. ON BY DEFAULT. OURS.");

    /// <summary>The auto-ammo amounts offered (0 = off; GBC's default 50).</summary>
    public static readonly int[] AmmoAmounts = [0, 20, 50, 99];

    /// <summary>CHEATS: auto-identify (GBC).</summary>
    public static SettingToggle AutoIdentify(ClientSettings s, Action? saved = null) =>
        OnOff("AUTO-IDENTIFY", () => s.AutoIdentify, v => s.AutoIdentify = v, s, saved,
            ["CHEAT (GBC): ITEMS IN THE PACKS ARE", "IDENTIFIED WHEN A PACK CHANGES"],
            "A CHEAT. WHEN A MEMBER'S ITEM COUNT CHANGES, EVERY ITEM IN THAT MEMBER'S PACK IS IDENTIFIED, AS THE " +
                "SHOP'S ID WOULD. LOOT NOT YET TAKEN STILL NEEDS DETECT MAGIC. FROM THE " +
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
                "FROM THE GOLD BOX COMPANION (GBC). GBC'S DEFAULT IS 50.",
        };

    /// <summary>CHEATS: Quick off after each fight (GBC).</summary>
    public static SettingToggle QuickOff(ClientSettings s, Action? saved = null) =>
        OnOff("QUICK OFF AFTER FIGHTS", () => s.QuickOffAfterFight, v => s.QuickOffAfterFight = v, s, saved,
            ["GBC: EVERY FIGHT ENDS WITH THE PARTY", "OFF QUICK (BACK UNDER YOUR CONTROL)"],
            "WHEN A FIGHT ENDS, QUICK (THE COMPUTER FIGHTS FOR THE MEMBER) IS TURNED OFF FOR THE PARTY'S OWN " +
                "MEMBERS, SO EACH FIGHT STARTS UNDER YOUR CONTROL. FROM THE GOLD BOX " +
                "COMPANION (GBC).");

    /// <summary>CHEATS: no race limits in Create and training (ours).</summary>
    public static SettingToggle IgnoreRaceLimits(ClientSettings s, Action? saved = null) =>
        OnOff("IGNORE RACE LIMITS", () => s.IgnoreRaceLimits, v => s.IgnoreRaceLimits = v, s, saved,
            ["CHEAT: ANY RACE MAY TAKE ANY CLASS AND", "TRAIN AS FAR AS A HUMAN"],
            "A CHEAT. A NEW CHARACTER OF ANY RACE MAY TAKE ANY CLASS OF THE GAME (A HUMAN ONLY ONE), AND TRAINING IS NOT " +
                "STOPPED BY THE RACE'S HIGHEST LEVEL. THE GAME'S OWN HIGHEST LEVELS STAY, AND SO DO ABILITY LIMITS. " +
                "TURNED OFF AGAIN, CHARACTERS KEEP THE CLASSES AND LEVELS THEY HAVE. OFF BY DEFAULT. OURS.");

    /// <summary>TRAINING: paladins and rangers in Pool of Radiance (ours).</summary>
    public static SettingToggle PaladinsAndRangers(ClientSettings s, Action? saved = null) =>
        OnOff("PALADINS AND RANGERS", () => s.PaladinsAndRangers, v => s.PaladinsAndRangers = v, s, saved,
            ["POOL OF RADIANCE: NEW CHARACTERS MAY BE", "PALADINS OR RANGERS"],
            "POOL OF RADIANCE ONLY. A NEW HUMAN MAY BE A PALADIN OR A RANGER, A NEW HALF-ELF A RANGER, WITH THE RULES THEY " +
                "HAVE IN CURSE OF THE AZURE BONDS. THEY TRAIN UP TO LEVEL 8 AND CAN GO ON TO CURSE. " +
                "TURNED OFF AGAIN, THE ONES YOU HAVE STAY AS THEY ARE. OFF BY DEFAULT. OURS.");

    /// <summary>CHEATS: the party tools (GBC), each on the controls screen's PARTY TOOLS page when on.</summary>
    public static SettingToggle[] PartyTools(ClientSettings s, Action? saved = null) =>
    [
        OnOff("LEVEL UP ANYWHERE", () => s.ToolLevelUp, v => s.ToolLevelUp = v, s, saved,
            ["CHEAT (GBC): PARTY TOOLS TRAINS WITH", "NO HALL AND NO GOLD (F1, PARTY TOOLS)"],
            "A CHEAT. ADDS LEVEL UP TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): AN OKAY MEMBER " +
                "WITH THE XP TRAINS AT ONCE, NO HALL, NO GOLD, SEVERAL LEVELS IF EARNED, BY THE GAME'S OWN RULES. " +
                "RACE LIMITS STAY (SEE IGNORE RACE LIMITS). FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS LEVEL UP TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): AN OKAY MEMBER " +
                "WITH THE XP TRAINS AT ONCE, NO HALL, NO GOLD, SEVERAL LEVELS IF EARNED, BY THE GAME'S OWN RULES. " +
                "RACE LIMITS STAY (SEE IGNORE RACE LIMITS). FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("FIX STATS", () => s.ToolFixStats, v => s.ToolFixStats = v, s, saved,
            ["CHEAT (GBC): THAC0, SAVES AND SLOTS", "FROM THE LEVELS (F1, PARTY TOOLS)"],
            "A CHEAT. ADDS FIX STATS TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): THAC0, SAVING " +
                "THROWS, SPELL SLOTS AND THIEF SKILLS OF THE WHOLE PARTY ARE SET AGAIN FROM THEIR LEVELS, BY THE " +
                "GAME'S OWN ROUTINE. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS FIX STATS TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): THAC0, SAVING " +
                "THROWS, SPELL SLOTS AND THIEF SKILLS OF THE WHOLE PARTY ARE SET AGAIN FROM THEIR LEVELS, BY THE " +
                "GAME'S OWN ROUTINE. FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("ENCAMP-FIX", () => s.ToolEncampFix, v => s.ToolEncampFix = v, s, saved,
            ["CHEAT (GBC): HEAL THE PARTY AT ONCE,", "NO TIME PASSES (F1, PARTY TOOLS)"],
            "A CHEAT. ADDS ENCAMP-FIX TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): THE WHOLE PARTY " +
                "IS HEALED AT ONCE, AS BY RESTING, BUT NO TIME PASSES. THE DEAD, PETRIFIED AND THOSE WITH MUMMY ROT " +
                "ARE NOT HEALED. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS ENCAMP-FIX TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): THE WHOLE " +
                "PARTY IS HEALED AT ONCE, AS BY RESTING, BUT NO TIME PASSES. THE DEAD, PETRIFIED AND THOSE WITH " +
                "MUMMY ROT ARE NOT HEALED. FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("FIX DRAIN", () => s.ToolFixDrain, v => s.ToolFixDrain = v, s, saved,
            ["CHEAT (GBC): ENCAMP-FIX ALSO RESTORES", "DRAINED LEVELS (AS RESTORATION)"],
            "A CHEAT FOR ENCAMP-FIX ON THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): BEFORE HEALING, " +
                "EACH DRAINED LEVEL IS GIVEN BACK AS THE RESTORATION SPELL DOES. NEEDS ENCAMP-FIX ON." +
                " FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT FOR ENCAMP-FIX ON THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): BEFORE HEALING, " +
                "EACH DRAINED LEVEL IS GIVEN BACK AS THE RESTORATION SPELL DOES. NEEDS ENCAMP-FIX ON." +
                " FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("RACE HACK", () => s.ToolRaceHack, v => s.ToolRaceHack = v, s, saved,
            ["CHEAT (GBC): DEMI-HUMANS BECOME HUMAN", "(NO LIMIT); RESTORE RACES UNDOES IT"],
            "A CHEAT. ADDS RACE HACK TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): EVERY DEMI-HUMAN " +
                "BECOMES HUMAN, SO NO RACE LIMIT STOPS TRAINING. RESTORE RACES PUTS THE RACES BACK, ALSO AFTER A " +
                "SAVE AND LOAD. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS RACE HACK TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): EVERY " +
                "DEMI-HUMAN BECOMES HUMAN, SO NO RACE LIMIT STOPS TRAINING. RESTORE RACES PUTS THE RACES BACK, ALSO " +
                "AFTER A SAVE AND LOAD. FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("CLASS CONVERSIONS", () => s.ToolClassConversion, v => s.ToolClassConversion = v, s, saved,
            ["CHEAT (GBC): FIGHTER 1 TO PALADIN OR", "RANGER (SWEEPS), THIEF 1 TO MONK"],
            "A CHEAT. ADDS CLASS CONVERSION TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): A " +
                "SINGLE-CLASS LEVEL 1 FIGHTER BECOMES A PALADIN OR RANGER (SWEEPING AS FIGHTERS), SUCH A THIEF A MONK, IF " +
                "ABILITIES AND ALIGNMENT ALLOW. FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS CLASS CONVERSION TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): A " +
                "SINGLE-CLASS LEVEL 1 FIGHTER BECOMES A PALADIN OR RANGER (SWEEPING AS FIGHTERS), SUCH A THIEF A MONK, IF " +
                "ABILITIES AND ALIGNMENT ALLOW. FROM THE GOLD BOX COMPANION (GBC)."),
        OnOff("INVENTORY COPY", () => s.ToolInventoryCopy, v => s.ToolInventoryCopy = v, s, saved,
            ["CHEAT (GBC): COPY ONE MEMBER'S ITEMS", "TO ANOTHER, UNREADIED"],
            "A CHEAT. ADDS INVENTORY COPY TO THE PARTY TOOLS PAGE (F1 WHILE EXPLORING, NOT IN A FIGHT): EVERY ITEM " +
                "OF ONE MEMBER IS COPIED TO ANOTHER, UNREADIED, UNTIL THAT MEMBER CARRIES 16 ITEMS." +
                " FROM THE GOLD BOX COMPANION (GBC).",
            "A CHEAT. ADDS INVENTORY COPY TO THE PARTY TOOLS PAGE (BACK WHILE EXPLORING, NOT IN A FIGHT): EVERY ITEM " +
                "OF ONE MEMBER IS COPIED TO ANOTHER, UNREADIED, UNTIL THAT MEMBER CARRIES 16 ITEMS." +
                " FROM THE GOLD BOX COMPANION (GBC)."),
    ];
}
