namespace GoldBox.Client.Input;

/// <summary>
/// Which actions are read on the same screen, so one key or button for two of them is a clash (the controls screen
/// warns, it never refuses). The defaults share keys on purpose (the arrows move and steer menus, Home / End pick a
/// member and step a fight diagonally, the shoulders are Look / Encamp on the command line and the member pick in the
/// camp): a pair that shares a binding in the defaults is never reported.
/// </summary>
public static class BindingConflicts
{
    private static readonly GameAction[][] Screens =
    [
        // The command line (3D view and overland).
        [GameAction.Forward, GameAction.TurnLeft, GameAction.TurnRight, GameAction.TurnAround, GameAction.AreaMap,
         GameAction.Search, GameAction.Look, GameAction.Encamp, GameAction.View, GameAction.Cast, GameAction.Controls,
         GameAction.PreviousMember, GameAction.NextMember, GameAction.Journal, GameAction.Automap, GameAction.SaveAnywhere,
         GameAction.ShareCoins],
        // Menus and pages.
        [GameAction.MenuUp, GameAction.MenuDown, GameAction.MenuLeft, GameAction.MenuRight, GameAction.Confirm,
         GameAction.Cancel, GameAction.PreviousMember, GameAction.NextMember, GameAction.Controls, GameAction.ShareCoins],
        // The fight.
        [GameAction.MenuUp, GameAction.MenuDown, GameAction.MenuLeft, GameAction.MenuRight, GameAction.Confirm,
         GameAction.Cancel, GameAction.Controls, GameAction.StepUpLeft, GameAction.StepUpRight, GameAction.StepDownLeft,
         GameAction.StepDownRight, GameAction.FightManual, GameAction.FightQuickMagic, GameAction.FightAllQuick,
         GameAction.FightAltX, GameAction.FightFire, GameAction.CombatInfo, GameAction.CombatLog],
        // The training hall's menu.
        [GameAction.MenuUp, GameAction.MenuDown, GameAction.MenuLeft, GameAction.MenuRight, GameAction.Confirm,
         GameAction.Cancel, GameAction.Controls, GameAction.HallJ],
    ];

    private static readonly InputBindings Defaults = InputBindings.Defaults();

    private static IReadOnlyList<string> Of(InputBindings b, GameAction a, InputDevice d) =>
        d == InputDevice.Keyboard ? b.Keys(a) : b.Buttons(a);

    /// <summary>
    /// The other actions on a screen with <paramref name="action"/> that <paramref name="name"/> (a key or a pad button
    /// of <paramref name="device"/>) also triggers in <paramref name="bindings"/>, leaving out pairs the defaults share.
    /// </summary>
    public static IReadOnlyList<GameAction> With(InputBindings bindings, GameAction action, InputDevice device, string name) =>
    [
        .. Screens.Where(s => s.Contains(action)).SelectMany(s => s).Distinct()
            .Where(o => o != action && Of(bindings, o, device).Contains(name))
            .Where(o => !(Of(Defaults, o, device).Contains(name) && Of(Defaults, action, device).Contains(name)))
            .Order(),
    ];
}
