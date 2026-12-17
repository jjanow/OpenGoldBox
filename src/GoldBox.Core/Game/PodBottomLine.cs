namespace GoldBox.Core.Game;

/// <summary>PoD's timed line on the bottom row (<c>root:54b0</c>): how long it stands.</summary>
public static class PodBottomLine
{
    /// <summary>PoD <c>root:550a</c>: the delay in milliseconds for the game speed (global byte 0x11, 0 fastest .. 9).</summary>
    public static int DelayMs(byte gameSpeed) => gameSpeed * 100;
}
