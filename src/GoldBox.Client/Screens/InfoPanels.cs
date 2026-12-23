using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;

namespace GoldBox.Client.Screens;

/// <summary>
/// The explore screen's hook for the read-only info pages (phase 6 lanes C and D, docs/info-panels.md): the combat
/// information page (<see cref="CombatInfoScreen"/>, standard since backlog step 18b merge step 10: the 1992 shell's aim
/// shows any combatant's details) and the party HUD page (<see cref="PartyHudScreen"/>, option PARTY HUD).
/// <para>
/// The screen asks it right after its own Controls check and before the combat screen or its own logic reads the frame's
/// input (<see cref="ActionInput.ReadingKeys"/>): a press it takes opens a page and the frame ends there, so the press
/// never reaches the program's key buffer, its menus or the AI's key check. While a page is up nothing answers the
/// logic's request, so the game waits; closing the page goes back to the same request.
/// </para>
/// </summary>
public sealed class InfoPanels(TextFont font, IScreenHost host, ClientResources resources, Func<bool> partyHud)
{
    /// <summary>The fight's state (the combat screen's <see cref="CombatView"/>).</summary>
    public required CombatView Fight { get; init; }

    /// <summary>The party list (the game's memory), for the party HUD page.</summary>
    public required Func<EclParty?> Party { get; init; }

    /// <summary>The page last opened (tests), or null.</summary>
    public IScreen? Opened { get; private set; }

    /// <summary>An info key was pressed with its option on: the page is open and the frame must end.</summary>
    public bool Open(ActionInput input)
    {
        if (_clicked)
        {
            // A click asked for the page (MapClick runs inside the window's click loop, where no screen may be pushed).
            _clicked = false;
            if (Fight.Active || partyHud())
            {
                if (Fight.Active)
                    OpenCombat();
                else
                    return OpenParty();
                return true;
            }
        }
        if (_logClicked)
        {
            _logClicked = false;
            if (Fight.Active)
                return OpenLog();
        }
        if (Fight.Active)
        {
            if (input.Pressed(GameAction.CombatLog))
                return OpenLog();
            if (!input.Pressed(GameAction.CombatInfo))
                return false;
            OpenCombat();
            return true;
        }
        if (!partyHud() || !input.Pressed(GameAction.PartyInfo))
            return false;
        return OpenParty();
    }

    /// <summary>
    /// A click that opens a page (at the screen's next update, <see cref="Open"/>): in a fight, a left click on the status panel's name row (columns
    /// 23–38 of row 1, the creature the panel shows) while the combat screen is up (no list or page over it); outside a
    /// fight with PARTY HUD on, a right click on the party list (columns 17–39, rows 4–11) while no request waits (on
    /// the command line a right click does nothing in the program's screen).
    /// </summary>
    public bool Click(ScreenClick click, PlayerRequest? pending)
    {
        int col = click.X / 8, row = click.Y / 8;
        if (Fight.Active)
        {
            if (click.Right || col < CombatScreen.PanelCol || Fight.Page is not null
                || Fight.KeptList is not null || pending is ListRequest)
                return false;
            // The message rows down to the Alt keys' rows, while the fight asks for a command (else a click goes on)
            if (row is >= CombatView.MessageTop and < CombatScreen.AltTop && pending is ChoiceRequest or CombatMoveRequest or CombatCursorRequest)
                return _logClicked = true;
            if (row != 1)
                return false;
            return _clicked = true;
        }
        if (!partyHud() || !click.Right || pending is not null || col < 17 || row is < 4 or > 11
            || PartyHud.PartySide(Party(), null).Count == 0)
            return false;
        return _clicked = true;
    }

    /// <summary>A click asked for a page; the next <see cref="Open"/> opens it.</summary>
    private bool _clicked;

    /// <summary>A click asked for the combat log; the next <see cref="Open"/> opens it.</summary>
    private bool _logClicked;

    private bool OpenLog()
    {
        host.Push(LogPage()!);
        return true;
    }

    /// <summary>The fight's messages so far (<see cref="CombatLogScreen"/>), not yet pushed; null outside a fight.</summary>
    public IScreen? LogPage() => Fight.Active ? Opened = new CombatLogScreen(font, host, Fight.Log) : null;

    private void OpenCombat()
    {
        var page = new CombatInfoScreen(font, host, Fight, resources, CombatInfoScreen.Opening(Fight));
        Opened = page;
        host.Push(page);
    }

    private bool OpenParty()
    {
        if (PartyPage() is not { } page)
            return false;
        host.Push(page);
        return true;
    }

    /// <summary>The party HUD page's key would open it now (<see cref="PartyPage"/>).</summary>
    public bool CanOpenParty => !Fight.Active && partyHud() && PartyHud.PartySide(Party(), null).Count > 0;

    /// <summary>
    /// The party HUD page as its key would open it now (outside a fight, PARTY HUD on, someone in the party), not yet
    /// pushed; null where the key does nothing. The quick menu's PARTY entry (<see cref="QuickMenuScreen"/>).
    /// </summary>
    public IScreen? PartyPage()
    {
        if (!CanOpenParty)
            return null;
        var members = PartyHud.PartySide(Party(), null);
        var page = new PartyHudScreen(font, host, members, resources);
        Opened = page;
        return page;
    }
}
