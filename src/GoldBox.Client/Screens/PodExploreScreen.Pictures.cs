using GoldBox.Client.Input;
using GoldBox.Client.Play;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Screens;

/// <summary>A VACE animation (<c>art/dos/vace/ID.acf|bma</c>) shown full screen until it ends (lane W2).</summary>
public sealed record PodVaceRequest(string Id) : PlayerRequest;

/// <summary>PoD's introduction pages (<see cref="PodIntro"/>, TITLE blocks 1–3) shown full screen until done (lane W2).</summary>
public sealed record PodIntroRequest(PodIntro Intro) : PlayerRequest;

/// <summary>
/// The full-screen pictures of Pools of Darkness's start and end (s176 lane W2, docs/re/pod-explore.md section 6a): the VACE
/// intro and ending (K2's <see cref="PodVacePlayer"/> on the module's <c>art/dos/vace/</c>, its DAC on the Client's palette,
/// keys to <see cref="PodVacePlayer.Key"/>: the intro ends on a key only after its op 13, the ending never) and the
/// introduction's TITLE pages (A2's <see cref="PodIntro"/>, a key ends a page's wait). The palette goes back to the view's
/// DAC afterwards.
/// </summary>
public sealed partial class PodExploreScreen
{
    private PodVacePlayer? _vace;
    private PlayerRequest? _pictureFor;
    private TimeSpan _pictureClock;
    private (byte[] Pixels, VgaPalette Dac)? _title;
    private int _titleBlock;
    private VgaPalette? _pictureDac;

    /// <summary>The palette the pictures load their DAC into (<see cref="PodClientWiring.Palette"/>).</summary>
    private static ScreenPalette? Palette => PodClientWiring.Palette;

    /// <summary>A picture request on the logic thread: stepped here; true when the request was one.</summary>
    private bool UpdatePicture(PlayerRequest pending, ActionInput input)
    {
        if (pending is not (PodVaceRequest or PodIntroRequest))
            return false;
        bool key = input.NewInput is not null || input.Pressed(GameAction.Confirm) || input.Pressed(GameAction.Cancel);
        var now = _clock.Elapsed;
        if (!ReferenceEquals(_pictureFor, pending))
        {
            _pictureFor = pending;
            _pictureClock = now;
            _vace = pending is PodVaceRequest v ? OpenVace(v.Id) : null;
            _title = null;
            _titleBlock = 0;
            if (pending is PodVaceRequest && _vace is null)
            {
                EndPicture();
                return true;
            }
        }
        if (_vace is { } player)
        {
            player.Advance((now - _pictureClock).TotalSeconds);
            _pictureClock = now;
            if (key)
                player.Key();
            ShowDac(player.Palette);
            if (player.Done)
                EndPicture();
            return true;
        }
        var intro = ((PodIntroRequest)pending).Intro;
        var t = now - _pictureClock;
        if (key)
            intro.Key(t);
        else
            intro.Advance(t);
        if (intro.Step == PodIntroStep.Done)
        {
            EndPicture();
            return true;
        }
        int block = PodIntro.Block(intro.Step);
        if (block != _titleBlock)
        {
            _titleBlock = block;
            _title = OpenTitle(block);
            if (_title is { } tp)
                ShowDac(tp.Dac);
        }
        return true;
    }

    private void EndPicture()
    {
        _vace = null;
        _title = null;
        _pictureFor = null;
        if (PodClientWiring.View is { } view)
            Palette?.LoadVga(view.Screen.Palette);
        _runner.Answer(null);
    }

    private void ShowDac(byte[] rgb6)
    {
        _pictureDac ??= new VgaPalette();
        _pictureDac.Load(0, rgb6);
        ShowDac(_pictureDac);
    }

    private static void ShowDac(VgaPalette dac) => Palette?.LoadVga(dac);

    /// <summary>The picture now (true when a picture request is shown).</summary>
    private bool DrawPicture(IndexedFrame frame)
    {
        if (_runner.Pending is not (PodVaceRequest or PodIntroRequest))
            return false;
        frame.Clear(0);
        if (_vace is { } v)
            v.Screen.AsSpan(0, Math.Min(v.Screen.Length, frame.Pixels.Length)).CopyTo(frame.Pixels);
        else if (_title is { } t)
            t.Pixels.AsSpan(0, Math.Min(t.Pixels.Length, frame.Pixels.Length)).CopyTo(frame.Pixels);
        return true;
    }

    private PodVacePlayer? OpenVace(string id)
    {
        string dir = _client.ModuleDirectory;
        string acf = Path.Combine(dir, "art", "dos", "vace", id + ".acf"), bma = Path.Combine(dir, "art", "dos", "vace", id + ".bma");
        if (!File.Exists(acf) || !File.Exists(bma))
            return null;
        // Sound: the music setting is off in the Client's VACE for now (the song through PodMusic not wired [?]): the
        // timing of the no-sound run (18.2 Hz), as VACE with sound off.
        return new PodVacePlayer(PodVaceScript.Parse(File.ReadAllBytes(acf)).Commands, new PodVaceBitmaps(File.ReadAllBytes(bma)), false);
    }

    private (byte[] Pixels, VgaPalette Dac)? OpenTitle(int block)
    {
        var png = Path.Combine(_client.ModuleDirectory, "art", "dos", "title", "0", block + ".png");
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
