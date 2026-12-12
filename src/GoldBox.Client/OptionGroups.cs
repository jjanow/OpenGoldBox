using GoldBox.Client.Input;
using GoldBox.Client.Screens;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client;

/// <summary>What the OPTIONS page's toggles hand their new values to in the running Client (all optional; null = the
/// setting is only saved).</summary>
public sealed class OptionHooks
{
    public Action<Play.AnimationSpeed>? Animation { get; init; }
    public Action<bool>? AmigaAltKeys { get; init; }
    public Action<bool>? AmigaGridOffText { get; init; }
    public string? RunningAmigaFolder { get; init; }
    public Func<Core.Explore.TextFont, IScreenHost, IScreen>? UpdateScreen { get; init; }
    public Action<FrameScaling>? Scaling { get; init; }
    public Action<bool>? ShrinkToFit { get; init; }
    public Action<bool>? Font { get; init; }
    public Action<bool>? Journal { get; init; }
    public Action<bool>? Debug { get; init; }
    public Func<IReadOnlyList<PadInfo>>? Pads { get; init; }
    public Func<int, GamePadState>? PadState { get; init; }
    public Func<int?>? ActivePad { get; init; }
    public Action<PadChoice?>? PadChoice { get; init; }
    /// <summary>Saves the settings after a change (null: <see cref="ClientSettings.Save"/>; tests pass a no-op).</summary>
    public Action? Saved { get; init; }
}

/// <summary>
/// The phase 6 QoL options (docs/qol-plan.md), one group per lane, on the controls screen's OPTIONS page; each lane adds
/// its group here (its toggles in SettingToggle.&lt;Lane&gt;.cs, its settings in ClientSettings.&lt;Lane&gt;.cs).
/// </summary>
public static class OptionGroups
{
    /// <summary>The GENERAL group: the older QoL settings (off = original) and the updater rows.</summary>
    public static IReadOnlyList<SettingToggle> General(ClientSettings settings, OptionHooks hooks) =>
    [
        SettingToggle.AfterDefeat(settings, hooks.Saved),
        SettingToggle.EndingPages(settings, hooks.Saved),
        SettingToggle.Animation(settings, hooks.Animation, hooks.Saved),
        SettingToggle.AmigaAltKeys(settings, hooks.AmigaAltKeys, hooks.Saved),
        SettingToggle.AmigaGridOffText(settings, hooks.AmigaGridOffText, hooks.Saved),
        SettingToggle.RosterDeletes(settings, hooks.Saved),
        // The running game's Amiga folder; at the main menu (no game) the library's ADD A GAME sets them.
        .. settings.CurrentGame is null ? Array.Empty<SettingToggle>() : [SettingToggle.AmigaFolder(settings, hooks.RunningAmigaFolder, hooks.Saved)],
        SettingToggle.CheckUpdates(settings, hooks.Saved),
        SettingToggle.UpdateNow(hooks.UpdateScreen ?? ((_, _) => throw new InvalidOperationException("no updater"))),
    ];

    /// <summary>Every group of the OPTIONS page, in page order.</summary>
    public static IReadOnlyList<OptionGroup> Build(ClientSettings settings, OptionHooks hooks) =>
    [
        new OptionGroup("GENERAL", General(settings, hooks)),
        new OptionGroup("DISPLAY", [
            SettingToggle.Scaling(settings, hooks.Scaling, hooks.Saved),
            SettingToggle.ShrinkToFit(settings, hooks.ShrinkToFit, hooks.Saved),
            SettingToggle.Font(settings, hooks.Font, hooks.Saved)]),
        new OptionGroup("JOURNAL", [SettingToggle.Journal(settings, hooks.Journal, hooks.Saved)]),
        new OptionGroup("CAMP", [SettingToggle.Fix(settings, hooks.Saved), SettingToggle.SpellSets(settings, hooks.Saved),
            SettingToggle.RestRememorise(settings, hooks.Saved)]),
        new OptionGroup("COMBAT", [SettingToggle.WeaponSets(settings, hooks.Saved)]),
        new OptionGroup("INFO", [SettingToggle.CombatInfo(settings, hooks.Saved), SettingToggle.PartyHud(settings, null, hooks.Saved)]),
        new OptionGroup("AUTOMAP", SettingToggle.AutomapGroup(settings, hooks.Saved)),
        new OptionGroup("DIFFICULTY", [SettingToggle.Difficulty(settings, hooks.Saved)]),
        new OptionGroup("ITEMS", [SettingToggle.ItemDetails(settings, hooks.Saved), SettingToggle.SortItems(settings, hooks.Saved)]),
        new OptionGroup("CHEATS", [SettingToggle.AutoIdentify(settings, hooks.Saved), SettingToggle.AutoAmmo(settings, hooks.Saved),
            SettingToggle.QuickOff(settings, hooks.Saved), .. SettingToggle.PartyTools(settings, hooks.Saved)]),
        new OptionGroup("SAVES", SettingToggle.SaveOptions(settings, hooks.Saved)),
        new OptionGroup("DEBUG", SettingToggle.DebugGroup(settings, hooks.Debug, hooks.Saved)),
        new OptionGroup("CONTROLLER", [SettingToggle.Pad(settings, hooks.Pads ?? (() => []), hooks.PadState ?? (_ => default),
            hooks.ActivePad ?? (() => null), hooks.PadChoice, hooks.Saved), SettingToggle.KeyHints(settings, hooks.Saved)]),
    ];
}
