namespace GoldBox.Client;

/// <summary>The OPTIONS page's INFO group (phase 6 lanes C and D, docs/info-panels.md): a layout preference, on by default (s207).</summary>
public sealed partial class SettingToggle
{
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
                "LIST SHOWS IT AS A PAGE. ON BY DEFAULT. FROM THE GOLD BOX COMPANION (GBC).",
            PadExplanation = "A STRIP BESIDE THE GAME WHEN THE WINDOW HAS ROOM: EACH MEMBER'S HP, DRAINED LEVELS, " +
                "EFFECTS, XP TO THE NEXT LEVEL AND RACE LIMIT. OUTSIDE A FIGHT, GUIDE (OR HOLD BACK: QUICK MENU) " +
                "SHOWS IT AS A PAGE. ON BY DEFAULT. FROM THE GOLD BOX COMPANION (GBC).",
        };
}
