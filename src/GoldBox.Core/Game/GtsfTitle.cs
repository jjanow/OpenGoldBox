namespace GoldBox.Core.Game;

/// <summary>
/// Gateway to the Savage Frontier's title <c>tpov_003d:0085</c>: five whole-screen pictures (<c>TITLE</c> blocks 1–5) with their
/// waits (<c>:0022</c>, seconds). A key on the first ends the title; on a later one it shows the next. The song starts with the
/// second and stops at the end; the last picture stays until a key or the end of the song (<see cref="SilentWait"/> without music).
/// </summary>
public sealed class GtsfTitle
{
    public const int Pictures = 5;

    /// <summary>The seconds pictures 1–4 stay up.</summary>
    public static readonly IReadOnlyList<int> Waits = [3, 3, 10, 20];

    /// <summary>The seconds the last picture stays without music.</summary>
    public const int SilentWait = 20;

    /// <summary>The picture at which the song starts (index 1: block 2).</summary>
    public const int SongPicture = 1;

    private TimeSpan? _start;

    /// <summary>The picture on the screen (0–4), or 5 at the end.</summary>
    public int Picture { get; private set; }

    public bool Done => Picture >= Pictures;

    public void Key(TimeSpan now)
    {
        if (Done)
            return;
        Picture = Picture == 0 ? Pictures : Picture + 1;
        _start = now;
    }

    /// <param name="songPlaying">Whether the song still sounds: it holds the last picture.</param>
    public void Advance(TimeSpan now, bool songPlaying)
    {
        while (!Done)
        {
            _start ??= now;
            if (Picture == Pictures - 1 && songPlaying)
                return;
            var end = _start.Value + TimeSpan.FromSeconds(Picture < Waits.Count ? Waits[Picture] : SilentWait);
            if (now < end)
                return;
            Picture++;
            _start = end;
        }
    }
}
