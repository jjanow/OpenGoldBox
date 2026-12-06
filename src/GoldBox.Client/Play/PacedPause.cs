using System.Diagnostics;

namespace GoldBox.Client.Play;

/// <summary>
/// A run of short program delays (the typing delay after each character: Curse's Delay(speed × 3 ms) is 12 ms at
/// speed 4, less than one 60 Hz frame). A pause ends on one of the Client's frames, later than asked; what it ran
/// over is taken off the next ones, so the run keeps the program's pace on average instead of a whole frame per
/// delay (measured s125, the end game's pages at speed 4: DOSBox-X 12.0 ms a character, the Client 16.5 ms before
/// this). The same book-keeping as <see cref="CotabFireworksSurface"/>'s pauses. No more than
/// <see cref="MaxCredit"/> is carried, and nothing across a gap (<see cref="Gap"/>: another wait came between).
/// </summary>
public sealed class PacedPause
{
    public static readonly TimeSpan MaxCredit = TimeSpan.FromMilliseconds(50);

    public static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(100);

    private TimeSpan _owed;
    private long _last;

    /// <summary>Waits <paramref name="t"/> more: asks <paramref name="pause"/> for what is owed, or nothing while
    /// an earlier pause's overrun covers it. A <paramref name="pause"/> that returns early (the tests') counts as
    /// the time asked.</summary>
    public void Wait(TimeSpan t, Action<TimeSpan> pause)
    {
        long now = Stopwatch.GetTimestamp();
        if (_last == 0 || Stopwatch.GetElapsedTime(_last, now) > Gap)
            _owed = TimeSpan.Zero;
        _owed += t;
        if (_owed > TimeSpan.Zero)
        {
            var asked = _owed;
            pause(asked);
            var took = Stopwatch.GetElapsedTime(now);
            _owed -= took > asked ? took : asked;
            if (_owed < -MaxCredit)
                _owed = -MaxCredit;
        }
        _last = Stopwatch.GetTimestamp();
    }
}
