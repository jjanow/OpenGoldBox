namespace GoldBox.Client.Play;

/// <summary>
/// The shell's message times, the same in every module (backlog step 18b merge step 15): they follow the game speed
/// (Alter &gt; SPEED, 0–9; 0 waits nothing) at the 1992 games' rate, 100 ms a step for a message and 3 ms a step for a typed
/// character. The programs' own rates (Pool of Radiance's 225 ms and 10 ms a step) are presentation and not kept.
/// </summary>
public static class ShellTiming
{
    /// <summary>A message's time on the screen at <paramref name="speed"/>.</summary>
    public static TimeSpan Message(int speed) => speed is <= 0 or > 9 ? TimeSpan.Zero : TimeSpan.FromMilliseconds(100 * speed);

    /// <summary>The pause after each typed character at <paramref name="speed"/>, in milliseconds.</summary>
    public static int TypedCharacterMs(int speed) => speed is <= 0 or > 9 ? 0 : 3 * speed;

    /// <summary>How long the shell's own row-24 notes stand (ADD's NO CHARACTERS THERE and THE PARTY IS FULL) and, at
    /// least, CoK's Train messages: the
    /// programs' message pause is 100 ms per speed step, too short to read a line they never showed.</summary>
    public static readonly TimeSpan ShellNote = TimeSpan.FromMilliseconds(1500);

    /// <summary>How long the party's end stands before the key prompt.</summary>
    public static readonly TimeSpan PartyKilled = TimeSpan.FromSeconds(3);
}
