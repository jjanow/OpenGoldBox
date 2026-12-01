namespace GoldBox.Client;

/// <summary>The OPTIONS page's INFO group (phase 6 lanes C and D, docs/info-panels.md). Off = the original.</summary>
public sealed partial class SettingToggle
{
    /// <summary>
    /// QoL <see cref="ClientSettings.CombatInfo"/>: OFF (the program's own combat screens only) or ON (the info key or
    /// a click on the panel's name opens the combat information page). Each change is saved.
    /// </summary>
    public static SettingToggle CombatInfo(ClientSettings settings, Action? saved = null) =>
        new("COMBAT INFO", ["OFF", "ON"], () => settings.CombatInfo ? 1 : 0, i =>
        {
            settings.CombatInfo = i != 0;
            (saved ?? settings.Save)();
        },
            ["FIGHT: TAB / PAD Y OR A CLICK ON THE", "PANEL'S NAME SHOWS ANY CREATURE"])
        {
            Explanation = "IN A FIGHT, TAB OR A CLICK ON THE STATUS PANEL'S NAME OPENS A PAGE ON ANY CREATURE: HP, " +
                "AC, THAC0, DAMAGE, ABILITIES, SAVES, EFFECTS, AND A MAP OF THE WHOLE ARENA. READ ONLY; THE FIGHT " +
                "WAITS. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
            PadExplanation = "IN A FIGHT, Y OR A CLICK ON THE STATUS PANEL'S NAME OPENS A PAGE ON ANY CREATURE: HP, " +
                "AC, THAC0, DAMAGE, ABILITIES, SAVES, EFFECTS, AND A MAP OF THE WHOLE ARENA. READ ONLY; THE FIGHT " +
                "WAITS. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
        };

    /// <summary>
    /// QoL <see cref="ClientSettings.PartyHud"/>: OFF or ON (the party strip beside the frame, or as a page). Each change
    /// is saved and handed to <paramref name="apply"/> (the window makes room for the strip).
    /// </summary>
    public static SettingToggle PartyHud(ClientSettings settings, Action<bool>? apply = null, Action? saved = null) =>
        new("PARTY HUD", ["OFF", "ON"], () => settings.PartyHud ? 1 : 0, i =>
        {
            settings.PartyHud = i != 0;
            apply?.Invoke(settings.PartyHud);
            (saved ?? settings.Save)();
        },
            ["SIDE STRIP: HP, XP, EFFECTS, DRAIN", "(NO ROOM: TAB / PAD GUIDE SHOWS IT)"])
        {
            Explanation = "A STRIP BESIDE THE GAME WHEN THE WINDOW HAS ROOM: EACH MEMBER'S HP, DRAINED LEVELS, " +
                "EFFECTS, XP TO THE NEXT LEVEL AND RACE LIMIT. OUTSIDE A FIGHT, TAB OR A RIGHT CLICK ON THE PARTY " +
                "LIST SHOWS IT AS A PAGE. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
            PadExplanation = "A STRIP BESIDE THE GAME WHEN THE WINDOW HAS ROOM: EACH MEMBER'S HP, DRAINED LEVELS, " +
                "EFFECTS, XP TO THE NEXT LEVEL AND RACE LIMIT. OUTSIDE A FIGHT, GUIDE (OR HOLD BACK: QUICK MENU) " +
                "SHOWS IT AS A PAGE. OFF IS THE ORIGINAL GAME. FROM THE GOLD BOX COMPANION (GBC).",
        };
}
