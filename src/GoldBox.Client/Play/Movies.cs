using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Sound;
using GoldBox.Data.Module;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>A full-screen film of a module (its introduction, title pages, ending), stepped on the screen's clock.</summary>
public interface IMovie
{
    bool Done { get; }
    void Advance(TimeSpan elapsed);

    /// <summary>A key, click or button: the film decides what it skips.</summary>
    void Key();

    void Draw(IndexedFrame frame);

    /// <summary>The film has left the screen: the module's own colours come back.</summary>
    void Closed();
}

/// <summary>A film shown until it ends (<see cref="Open"/> null: the module has none, nothing is shown).</summary>
public sealed record MovieRequest(string Name, Func<IMovie?> Open) : PlayerRequest;

/// <summary>One raw key: answered with (ASCII, scan code), the scan code where the ASCII byte is 0.</summary>
public sealed record RawKeyRequest : PlayerRequest;

/// <summary>A VACE film (<c>art/dos/vace/ID.acf</c> and <c>.bma</c>): the introduction ends on a key from its own point on,
/// the ending never. Its song (ops 8 to 10: P1 / P3 = MUSIC.DAX blocks 1 / 3, docs/re/pod-vace.md section 2) plays on
/// <paramref name="sound"/> and stops with the film.</summary>
public sealed class VaceMovie(PodVacePlayer player, ScreenPalette? palette, Action closed, PodSoundUnit? sound = null) : IMovie
{
    private readonly VgaPalette _dac = new();
    private int? _song;

    public bool Done => player.Done;

    public void Advance(TimeSpan elapsed)
    {
        player.Advance(elapsed.TotalSeconds);
        Music();
    }

    public void Key()
    {
        player.Key();
        Music();
    }

    public void Closed()
    {
        if (_song is not null)
            sound?.StopMusic();
        _song = null;
        closed();
    }

    private void Music()
    {
        if (player.SongPlaying == _song)
            return;
        _song = player.SongPlaying;
        if (_song is { } song)
            sound?.PlaySong(song);
        else
            sound?.StopMusic(); // op 10, the end or a key: VACE stops the song (vace:27bd)
    }

    public void Draw(IndexedFrame frame)
    {
        _dac.Load(0, player.Palette);
        palette?.LoadVga(_dac);
        player.Screen.AsSpan(0, Math.Min(player.Screen.Length, frame.Pixels.Length)).CopyTo(frame.Pixels);
    }

    /// <summary>The film <paramref name="id"/> of the module in <paramref name="moduleDir"/>, or null. CONTROL.EXE starts
    /// VACE with sound unless the set-up says silent (docs/re/pod-end-game.md section 1): so with a sound unit that is on
    /// the film has its music and runs on the timing of the program with sound.</summary>
    public static VaceMovie? Open(string moduleDir, string id, ScreenPalette? palette, Action closed, PodSoundUnit? sound = null)
    {
        string acf = Path.Combine(moduleDir, "art", "dos", "vace", id + ".acf"), bma = Path.ChangeExtension(acf, ".bma");
        return File.Exists(acf) && File.Exists(bma)
            ? new VaceMovie(new PodVacePlayer(PodVaceScript.Parse(File.ReadAllBytes(acf)).Commands,
                new PodVaceBitmaps(File.ReadAllBytes(bma)), sound is { Mode: not 5 }), palette, closed, sound)
            : null;
    }
}

/// <summary>The title pages (<see cref="PodIntro"/>: TITLE blocks 1–3 on their waits; a key ends a page's wait).</summary>
public sealed class TitlePagesMovie(string moduleDir, PodIntro intro, ScreenPalette? palette, Action closed) : IMovie
{
    private TimeSpan _clock;
    private int _block;
    private (byte[] Pixels, VgaPalette Dac)? _page;

    public bool Done => intro.Step == PodIntroStep.Done;

    public void Advance(TimeSpan elapsed)
    {
        _clock += elapsed;
        intro.Advance(_clock);
    }

    public void Key() => intro.Key(_clock);
    public void Closed() => closed();

    public void Draw(IndexedFrame frame)
    {
        if (Done)
            return;
        if (PodIntro.Block(intro.Step) is var block && block != _block)
            (_block, _page) = (block, Load(moduleDir, block));
        if (_page is not { } p)
            return;
        palette?.LoadVga(p.Dac);
        p.Pixels.AsSpan(0, Math.Min(p.Pixels.Length, frame.Pixels.Length)).CopyTo(frame.Pixels);
    }

    /// <summary>TITLE part <paramref name="block"/> of a module with its colours, or null.</summary>
    internal static (byte[] Pixels, VgaPalette Dac)? Load(string moduleDir, int block)
    {
        var png = Path.Combine(moduleDir, "art", "dos", "title", "0", block + ".png");
        if (!File.Exists(png))
            return null;
        var bytes = File.ReadAllBytes(png);
        var (w, h, px) = IndexedPng.Decode(bytes);
        var rgb = IndexedPng.Palette(bytes) ?? new byte[768];
        var six = new byte[768];
        for (int i = 0; i < Math.Min(768, rgb.Length); i++)
            six[i] = (byte)(rgb[i] >> 2);
        var dac = new VgaPalette();
        dac.Load(0, six);
        var pixels = new byte[320 * 200];
        for (int y = 0; y < Math.Min(h, 200); y++)
            for (int x = 0; x < Math.Min(w, 320); x++)
                pixels[y * 320 + x] = px[y * w + x];
        return (pixels, dac);
    }
}
