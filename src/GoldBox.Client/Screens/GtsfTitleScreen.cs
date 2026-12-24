using System.Diagnostics;
using GoldBox.Client.Input;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Client.Screens;

/// <summary>Gateway to the Savage Frontier's title (<see cref="GtsfTitle"/>), then the start menu.</summary>
public sealed class GtsfTitleScreen : IScreen
{
    private readonly GtsfTitle _title = new();
    private readonly PorArtImage?[] _blocks;
    private readonly Func<byte[], int> _ownRun;
    private readonly Action _startSong, _done;
    private readonly Func<bool> _songPlaying;
    private readonly Func<TimeSpan> _clock;
    private bool _clicked, _left, _song;

    /// <param name="blocks">TITLE blocks 1–5 (index 0–4), null where missing.</param>
    /// <param name="ownRun">The run for the shown picture's own colours (<see cref="ScreenPalette.PictureRun"/>), asked at each draw.</param>
    /// <param name="startSong">With the second picture.</param>
    /// <param name="songPlaying">Whether the song still sounds.</param>
    /// <param name="done">At the end: the caller stops the song and leaves the screen.</param>
    public GtsfTitleScreen(IReadOnlyList<PorArtImage?> blocks, Func<byte[], int> ownRun, Action startSong, Func<bool> songPlaying,
        Action done, Func<TimeSpan>? clock = null)
    {
        _blocks = [.. blocks.Select(b => b is { Frames: [{ Items.Count: > 0 }, ..] } ? b : null)];
        _ownRun = ownRun;
        _startSong = startSong;
        _songPlaying = songPlaying;
        _done = done;
        if (clock is null)
        {
            var sw = Stopwatch.StartNew();
            clock = () => sw.Elapsed;
        }
        _clock = clock;
    }

    /// <summary>The picture on the screen (0–4), 5 at the end.</summary>
    public int Picture => _title.Picture;

    /// <summary>True when the module lacks a picture: the caller opens the menu directly.</summary>
    public bool Empty => _blocks.Length < GtsfTitle.Pictures || _blocks.Take(GtsfTitle.Pictures).Any(b => b is null);

    public GameAction? MapClick(ScreenClick click)
    {
        _clicked = true;
        return null;
    }

    public void Update(ActionInput input)
    {
        var now = _clock();
        _title.Advance(now, _song && _songPlaying());
        if (input.NewInput is not null || input.Clicks.Count > 0 || _clicked)
            _title.Key(now);
        _clicked = false;
        if (!_song && !_title.Done && _title.Picture >= GtsfTitle.SongPicture)
        {
            _song = true;
            _startSong();
        }
        if (_title.Done && !_left)
        {
            _left = true;
            _done();
        }
    }

    public void Draw(IndexedFrame f, ActionInput input)
    {
        f.Clear(0);
        int k = Math.Min(_title.Picture, GtsfTitle.Pictures - 1); // the last one until the menu's screen is up
        if (_blocks[k] is not { } picture)
            return;
        int run = picture.OwnRgb is { } own ? _ownRun(own) : 16;
        var (p, px) = (picture.Frames[0], picture.Frames[0].Items[0]);
        for (int y = 0; y < Math.Min(p.Height, f.Height); y++)
            for (int x = 0; x < Math.Min(p.Width, f.Width); x++)
                f[x, y] = PorArtImage.OnScreen(px[y * p.Width + x], run);
    }
}
