using System.Text.Json;
using System.Text.Json.Serialization;

namespace GoldBox.Client.Input;

/// <summary>
/// Everything the player can do, whatever the device. Screens ask for actions, never for keys or buttons, so every
/// action works from the keyboard, the mouse and the pad (PLAN.md section 3, decided s6).
/// </summary>
public enum GameAction
{
    /// <summary>Step forward (the original's Up key).</summary>
    Forward,
    /// <summary>Turn left (Left key).</summary>
    TurnLeft,
    /// <summary>Turn right (Right key).</summary>
    TurnRight,
    /// <summary>About-face (Down key).</summary>
    TurnAround,
    /// <summary>Toggle the area map (the original's A command).</summary>
    AreaMap,
    /// <summary>Open the controls screen (rebinding, quit).</summary>
    Controls,
    /// <summary>Search mode on/off (the original's S command: steps take 10 minutes).</summary>
    Search,
    /// <summary>Look around this square (L: 10 minutes, the square's search event).</summary>
    Look,
    /// <summary>Encamp (E).</summary>
    Encamp,
    /// <summary>Menus: move the selection up.</summary>
    MenuUp,
    /// <summary>Menus: move the selection down.</summary>
    MenuDown,
    /// <summary>Menus: move the selection left (menus on the bottom line; text entry: delete).</summary>
    MenuLeft,
    /// <summary>Menus: move the selection right (text entry: add the picked character).</summary>
    MenuRight,
    /// <summary>Menus: choose.</summary>
    Confirm,
    /// <summary>Menus: back out.</summary>
    Cancel,
    /// <summary>Shop, temple, loot, camp and view: the previous party member (the original's Home key).</summary>
    PreviousMember,
    /// <summary>Shop, temple, loot, camp and view: the next party member (the original's End key).</summary>
    NextMember,
    /// <summary>Combat: step or move the cursor up-left (the original's keypad Home / 7).</summary>
    StepUpLeft,
    /// <summary>Combat: up-right (keypad PgUp / 9).</summary>
    StepUpRight,
    /// <summary>Combat: down-left (keypad End / 1).</summary>
    StepDownLeft,
    /// <summary>Combat: down-right (keypad PgDn / 3).</summary>
    StepDownRight,
    /// <summary>The training hall's hidden J key (the program's debugging word, docs/re/training.md).</summary>
    HallJ,
    /// <summary>Combat: during a monster's turn, the party back under the player's control (the original's space, read
    /// by the AI's key check 0xBB81).</summary>
    FightManual,
    /// <summary>Combat: quick fighters use magic or not (the original's Alt-M, in the menu 0x9B21 and the AI's key check
    /// 0xBB81).</summary>
    FightQuickMagic,
    /// <summary>Combat: every fighter to Quick, initiative 20 (the original's Alt-Q, menu only).</summary>
    FightAllQuick,
    /// <summary>Combat: the program's Alt-X debugging switch (0x1638E): works only with the start word (as the hall's J).</summary>
    FightAltX,
    /// <summary>The command line's View (V, 0x21AED): the current member's page.</summary>
    View,
    /// <summary>The command line's Cast (C, 0x17CD2): the current member's memorised spells.</summary>
    Cast,
    /// <summary>QoL (COMBAT INFO on, docs/info-panels.md): in a fight, the combat information page. No original key.</summary>
    CombatInfo,
    /// <summary>QoL (PARTY HUD on, docs/info-panels.md): outside a fight, the party strip as a page. No original key.</summary>
    PartyInfo,
    /// <summary>QoL (lane B, docs/automap.md): the automap screen from the command line; nothing while the option is off.</summary>
    Automap,
    /// <summary>QoL SAVE ANYWHERE (off by default, docs/saves-qol.md): Save from the command line.</summary>
    SaveAnywhere,
    /// <summary>Ours: the party's coins changed to the best kind and shared (<see cref="Screens.CoinsScreen"/>), on the
    /// command line and in any menu outside a fight (camp, shops).</summary>
    ShareCoins,
    /// <summary>QoL JOURNAL (ours, off = original): on the command line, the list of the journal entries the party was
    /// sent to (<see cref="Screens.JournalScreen"/>). Does nothing with the option off.</summary>
    Journal,
    /// <summary>Debug (lane J, docs/debug-tools.md; read only with DEBUG TOOLS on): the live ECL monitor, from any screen.</summary>
    DebugMonitor,
    /// <summary>Debug: every enemy in the fight to 1 HP (GBC's Ctrl+W), read only during a fight.</summary>
    DebugEnemiesOneHp,
    /// <summary>Debug, on the automap: the party to the cursor square.</summary>
    DebugTeleport,
    /// <summary>Debug, on the automap: set the cursor square's event byte.</summary>
    DebugSetEvent,
    /// <summary>Debug, on the automap: the teleport's facing to the next one (N, E, S, W).</summary>
    DebugFacing,
    /// <summary>QoL WEAPON SETS (ours, off = original; user s86): the fight menu's FIRE (its hotkey F works anyway, as
    /// every menu letter); read only on the main fight menu while FIRE is shown.</summary>
    FightFire,
    /// <summary>Ours, in a fight: the messages so far (<see cref="Screens.CombatLogScreen"/>).</summary>
    CombatLog,
}

/// <summary>The input device a binding or an input event belongs to.</summary>
public enum InputDevice
{
    Keyboard,
    Mouse,
    Gamepad,
}

/// <summary>
/// The rebindable bindings: per action, the keys and pad buttons that trigger it, by name (MonoGame's <c>Keys</c> and
/// <c>Buttons</c> member names, e.g. "Up", "NumPad8", "DPadUp", "LeftThumbstickUp", "Y"). This type holds no MonoGame
/// types so the rules can be tested without a window; <see cref="ActionInput"/> maps the names. Saved as JSON.
/// </summary>
public sealed class InputBindings
{
    public sealed class Binding
    {
        public List<string> Keys { get; set; } = [];
        public List<string> Buttons { get; set; } = [];
    }

    [JsonInclude]
    public Dictionary<GameAction, Binding> Actions { get; private set; } = [];

    /// <summary>
    /// The key remap (decided s105, a baseline Client feature in every game): a physical key's name (MonoGame
    /// <c>Keys</c>) to the name of the key it gives. It sits in front of every key read (<see cref="ActionInput"/>
    /// remaps the keyboard state before anything looks at it), so the actions, the menu letters, Shift + extended keys,
    /// the keypad digits, ',' / '.', the Amiga keys, Ctrl-S, typed text and the DOS key buffer all see the key it gives.
    /// Modifiers (Shift, Alt, Ctrl) are keys like any other. Empty = the original keys.
    /// </summary>
    [JsonInclude]
    public Dictionary<string, string> Remap { get; private set; } = [];

    /// <summary>Remaps <paramref name="from"/> to give <paramref name="to"/>; a key mapped to itself drops its remap.</summary>
    public void SetRemap(string from, string to)
    {
        if (from == to)
            Remap.Remove(from);
        else
            Remap[from] = to;
    }

    /// <summary>Drops <paramref name="from"/>'s remap (the key gives itself again).</summary>
    public void ClearRemap(string from) => Remap.Remove(from);

    /// <summary>The defaults: the original's keys first (arrows, A), then common alternatives; the pad's D-pad and left stick move.</summary>
    public static InputBindings Defaults()
    {
        var b = new InputBindings();
        b.Set(GameAction.Forward, ["Up", "NumPad8"], ["DPadUp", "LeftThumbstickUp"]);
        b.Set(GameAction.TurnLeft, ["Left", "NumPad4"], ["DPadLeft", "LeftThumbstickLeft"]);
        b.Set(GameAction.TurnRight, ["Right", "NumPad6"], ["DPadRight", "LeftThumbstickRight"]);
        b.Set(GameAction.TurnAround, ["Down", "NumPad2"], ["DPadDown", "LeftThumbstickDown"]);
        b.Set(GameAction.AreaMap, ["A"], ["Y"]);
        b.Set(GameAction.Controls, ["F1"], ["Back"]);
        b.Set(GameAction.Search, ["S"], ["X"]);
        b.Set(GameAction.Look, ["L"], ["RightShoulder"]);
        b.Set(GameAction.Encamp, ["E"], ["LeftShoulder"]);
        b.Set(GameAction.MenuLeft, ["Left"], ["DPadLeft", "LeftThumbstickLeft"]);
        b.Set(GameAction.MenuRight, ["Right"], ["DPadRight", "LeftThumbstickRight"]);
        b.Set(GameAction.MenuUp, ["Up"], ["DPadUp", "LeftThumbstickUp"]);
        b.Set(GameAction.MenuDown, ["Down"], ["DPadDown", "LeftThumbstickDown"]);
        b.Set(GameAction.Confirm, ["Enter"], ["A"]);
        b.Set(GameAction.Cancel, ["Escape"], ["B"]);
        // The shoulders are Look / Encamp while exploring; those screens never ask for both at once.
        // On the explore line the shoulders stay Look / Encamp; the triggers pick the member there (in a fight they are
        // Alt-M / Alt-Q, which the menu checks first).
        b.Set(GameAction.PreviousMember, ["Home"], ["LeftShoulder", "LeftTrigger"]);
        b.Set(GameAction.NextMember, ["End"], ["RightShoulder", "RightTrigger"]);
        // Combat diagonals: the original's keypad (Home, PgUp, End, PgDn; the digits 7, 9, 1, 3). The pad steps
        // diagonally with the left stick or D-pad held between two directions, or with the right stick turned 45°
        // (up = up-right, right = down-right, down = down-left, left = up-left). Home / End double as the member keys,
        // which combat does not read.
        b.Set(GameAction.StepUpLeft, ["Home", "NumPad7"], ["RightThumbstickLeft"]);
        b.Set(GameAction.StepUpRight, ["PageUp", "NumPad9"], ["RightThumbstickUp"]);
        b.Set(GameAction.StepDownLeft, ["End", "NumPad1"], ["RightThumbstickDown"]);
        b.Set(GameAction.StepDownRight, ["PageDown", "NumPad3"], ["RightThumbstickRight"]);
        // The hall's J has no entry on screen: the pad presses the left stick (the mouse clicks the prompt).
        b.Set(GameAction.HallJ, ["J"], ["LeftStick"]);
        b.Set(GameAction.FightManual, ["Space"], ["RightStick"]);
        // The fight's Alt keys: the triggers for Alt-M / Alt-Q; Alt-X shares the hall's J button (both test the start word).
        b.Set(GameAction.FightQuickMagic, ["Alt+M"], ["LeftTrigger"]);
        b.Set(GameAction.FightAllQuick, ["Alt+Q"], ["RightTrigger"]);
        b.Set(GameAction.FightAltX, ["Alt+X"], ["LeftStick"]);
        // The command line's V and C: Start and the right stick's click are not read on the explore line (R3 is the
        // fight's space, which the fight reads only during the AI's turns).
        b.Set(GameAction.View, ["V"], ["Start"]);
        b.Set(GameAction.Cast, ["C"], ["RightStick"]);
        // The info pages (QoL, read only while their option is on): Tab, which no menu of the program takes as a hotkey;
        // in a fight the pad's Y (the area map's button, not read there), outside it Guide (every other button is taken).
        b.Set(GameAction.CombatInfo, ["Tab"], ["Y"]);
        b.Set(GameAction.PartyInfo, ["Tab"], ["BigButton"]);
        // The automap (QoL): M is no command word and no extended key (so not the s50 member pick); the left stick's
        // click is the hall's J and the fight's Alt-X, neither read on the command line.
        b.Set(GameAction.Automap, ["M"], ["LeftStick"]);
        // SAVE on the adventure menu: F5 (S is Search's, decided s77) and the right stick up (the fight's up-right diagonal, not read on the command line);
        // also the controls screen's SAVE GAME row and, for the mouse, the SAVE word.
        b.Set(GameAction.SaveAnywhere, ["F5"], ["RightThumbstickUp"]);
        // SHARE COINS: F3 and the right stick left (a fight's diagonal, read nowhere else); also the controls screen's and
        // the quick menu's rows.
        b.Set(GameAction.ShareCoins, ["F3"], ["RightThumbstickLeft"]);
        // QoL JOURNAL: F2 and the right stick down, which the command line does not read (F1 is Controls; the right
        // stick's directions are the fight's diagonals; J is the hall's).
        b.Set(GameAction.Journal, ["F2"], ["RightThumbstickDown"]);
        // The debug keys (docs/debug-tools.md), read only with DEBUG TOOLS on: GBC's Ctrl+D (debug) and Ctrl+W (enemies to
        // 1 HP); the pad's Guide button is read nowhere else, and Y is the Area command, which no fight screen reads. On
        // the automap T / Y, E / R3 and F / the right stick, none of which that screen reads otherwise.
        b.Set(GameAction.DebugMonitor, ["Ctrl+D"], ["BigButton"]);
        b.Set(GameAction.DebugEnemiesOneHp, ["Ctrl+W"], ["Y"]);
        b.Set(GameAction.DebugTeleport, ["T"], ["Y"]);
        b.Set(GameAction.DebugSetEvent, ["E"], ["RightStick"]);
        b.Set(GameAction.DebugFacing, ["F"], ["RightThumbstickRight"]);
        // QoL WEAPON SETS: FIRE on the fight menu. F is its menu letter (free in the program's menu); the pad's X is read
        // by no fight screen (the party Items page's X, ITEM DETAILS, is outside the fight menu).
        b.Set(GameAction.FightFire, ["F"], ["X"]);
        // COMBAT LOG: F4, no key of any fight menu, and Start (the command line's View), which no fight screen reads.
        b.Set(GameAction.CombatLog, ["F4"], ["Start"]);
        return b;
    }

    private void Set(GameAction a, List<string> keys, List<string> buttons) => Actions[a] = new Binding { Keys = keys, Buttons = buttons };

    public IReadOnlyList<string> Keys(GameAction a) => Actions.TryGetValue(a, out var b) ? b.Keys : [];
    public IReadOnlyList<string> Buttons(GameAction a) => Actions.TryGetValue(a, out var b) ? b.Buttons : [];

    /// <summary>
    /// Rebinds the action's first key (keyboard) or first button (pad) to <paramref name="name"/>. Other actions keep
    /// their bindings: menu actions and movement share keys on purpose (each screen asks only for its own actions).
    /// </summary>
    public void Rebind(GameAction a, InputDevice device, string name)
    {
        if (!Actions.TryGetValue(a, out var b))
            Actions[a] = b = new Binding();
        var list = device switch
        {
            InputDevice.Keyboard => b.Keys,
            InputDevice.Gamepad => b.Buttons,
            _ => throw new ArgumentException("the mouse has no rebindable bindings", nameof(device)),
        };
        list.Remove(name);
        if (list.Count == 0)
            list.Add(name);
        else
            list[0] = name;
    }

    /// <summary>
    /// Adds <paramref name="name"/> to the action's keys (keyboard) or buttons (pad) after the ones it has (the first,
    /// which the prompts show, stays first). A name it already has stays where it is.
    /// </summary>
    public void Add(GameAction a, InputDevice device, string name)
    {
        if (!Actions.TryGetValue(a, out var b))
            Actions[a] = b = new Binding();
        var list = device switch
        {
            InputDevice.Keyboard => b.Keys,
            InputDevice.Gamepad => b.Buttons,
            _ => throw new ArgumentException("the mouse has no rebindable bindings", nameof(device)),
        };
        if (!list.Contains(name))
            list.Add(name);
    }

    /// <summary>Drops every key and button of the action but its first key and first button.</summary>
    public void DropExtras(GameAction a)
    {
        if (!Actions.TryGetValue(a, out var b))
            return;
        if (b.Keys.Count > 1)
            b.Keys.RemoveRange(1, b.Keys.Count - 1);
        if (b.Buttons.Count > 1)
            b.Buttons.RemoveRange(1, b.Buttons.Count - 1);
    }

    /// <summary>The actions whose bindings for <paramref name="device"/> include <paramref name="name"/>.</summary>
    public IEnumerable<GameAction> ActionsFor(InputDevice device, string name) =>
        Actions.Where(kv => (device == InputDevice.Keyboard ? kv.Value.Keys : kv.Value.Buttons).Contains(name)).Select(kv => kv.Key);

    /// <summary>Fills actions missing from a saved file with their defaults (a newer Client may add actions),
    /// less the keys and buttons the file already has on an action of the same screen: the player's own choice stands.</summary>
    private void CompleteFrom(InputBindings defaults)
    {
        Remap ??= [];
        foreach (var (a, b) in defaults.Actions)
            if (!Actions.ContainsKey(a))
                Actions[a] = new Binding
                {
                    Keys = [.. b.Keys.Where(k => BindingConflicts.With(this, a, InputDevice.Keyboard, k).Count == 0)],
                    Buttons = [.. b.Buttons.Where(k => BindingConflicts.With(this, a, InputDevice.Gamepad, k).Count == 0)],
                };
    }

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Reads saved bindings; a broken or empty file gives the defaults.</summary>
    public static InputBindings FromJson(string? json)
    {
        var defaults = Defaults();
        if (string.IsNullOrWhiteSpace(json))
            return defaults;
        try
        {
            var b = JsonSerializer.Deserialize<InputBindings>(json, Json) ?? defaults;
            b.CompleteFrom(defaults);
            return b;
        }
        catch (JsonException)
        {
            return defaults;
        }
    }
}
