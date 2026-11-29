namespace GoldBox.Client.Input;

/// <summary>
/// A button that means one thing tapped and another held (the pad's Back, user s77 decision 4: a tap is
/// <see cref="GameAction.Controls"/>, a hold opens the quick menu, <c>docs/qol-plan.md</c> "Quick menu"). Nothing
/// happens on the press. Once the button has been down <see cref="Delay"/> (<see cref="ActionInput.RepeatDelay"/>, the
/// Client's only other hold time: a held key's first repeat) <see cref="LongPress"/> is set until the button is let go
/// or a screen takes it (<see cref="Take"/>). Let go without the hold taken (short or long), it was a tap. No MonoGame
/// types, so the rule is tested without a window.
/// </summary>
public sealed class TapHold
{
    /// <summary>How long the button must be down to be a hold.</summary>
    public static TimeSpan Delay => ActionInput.RepeatDelay;

    private TimeSpan? _since;
    private bool _taken;

    /// <summary>The button is down.</summary>
    public bool Down => _since is not null;

    /// <summary>The button has been down at least <see cref="Delay"/> and no screen has taken the hold yet.</summary>
    public bool LongPress { get; private set; }

    /// <summary>One frame: the button's state now. True on the frame it is let go as a tap.</summary>
    public bool Update(bool down, TimeSpan now)
    {
        if (down)
        {
            if (_since is null)
            {
                _since = now;
                _taken = false;
            }
            LongPress = !_taken && now - _since >= Delay;
            return false;
        }
        bool tap = _since is not null && !_taken;
        _since = null;
        _taken = false;
        LongPress = false;
        return tap;
    }

    /// <summary>A screen acts on the hold: true once (while <see cref="LongPress"/>); the release then does nothing.</summary>
    public bool Take()
    {
        if (!LongPress)
            return false;
        _taken = true;
        LongPress = false;
        return true;
    }
}
