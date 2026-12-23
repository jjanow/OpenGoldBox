using GoldBox.Client.Audio;
using GoldBox.Core.Sound;
using GoldBox.Data.Module.Dqk;
using GoldBox.Data.Pod;

namespace GoldBox.Client.Play;

/// <summary>
/// The Dark Queen's sound in the Client (docs/re/sound.md section 16): her unit (<see cref="DqkSoundUnit"/>) on the module's drivers, songs
/// and digitized effects. Pools' rules name an effect by their own number, which is her word less one; where Pools' Amiga program
/// differs from its DOS one she has the Amiga program's word.
/// </summary>
public sealed class DqkClientSound : IDqkSoundOutput
{
    /// <summary>The longest wait for an effect or a song, should the output stop taking samples.</summary>
    private static readonly TimeSpan LongestEffect = TimeSpan.FromSeconds(3), LongestSong = TimeSpan.FromSeconds(25);

    private readonly ClientAudio? _audio;
    private readonly string _moduleDir;
    private readonly ClientSoundDevice? _testDevice;
    private readonly Dictionary<AilMusicDevice, AilMusicImage?> _images = [];
    private readonly Lazy<List<DqkSong>> _songs;
    private readonly Lazy<IReadOnlyDictionary<int, DigitizedEffect>> _effects;

    public DqkClientSound(ClientAudio? audio, string moduleDir, ClientSoundDevice? testDevice = null)
    {
        (_audio, _moduleDir, _testDevice) = (audio, moduleDir, testDevice);
        _songs = new(() => DqkSound.Document(moduleDir)?.Songs ?? []);
        _effects = new(() => DqkSound.Effects(moduleDir));
        Unit = new DqkSoundUnit(this);
    }

    public DqkSoundUnit Unit { get; }

    /// <summary>The script cell that picks the step's sound (<see cref="DqkSoundUnit.StepCell"/>).</summary>
    public Func<int>? Ground { get; set; }

    /// <summary>Sees every call to the drivers, as "song N DEVICE", "stop", "volume N" or "effect N" (tests).</summary>
    internal Action<string>? Sent { get; set; }

    /// <summary>Her sound on the hooks of Pools' host.</summary>
    public void Attach(PodHooks hooks)
    {
        hooks.Sound ??= (word, n) => Play(word ? n : n + 1);
        hooks.EffectOrAmiga ??= (_, word) => Play(word);
        hooks.StopMusic ??= () => Play(DqkSoundUnit.Silence);
    }

    public void Play(int word) => Unit.Play(word, Ground?.Invoke() ?? 0);

    private ClientSoundDevice? Device => _audio is null ? _testDevice : _audio.PodDevice;

    bool IDqkSoundOutput.Silent => Device is null;
    bool IDqkSoundOutput.SpeakerMusic => Device == ClientSoundDevice.Speaker;
    bool IDqkSoundOutput.SharedDevice => ClientAudio.DqkMusicDevice(Device) is AilMusicDevice.Speaker or AilMusicDevice.Tandy;

    bool IDqkSoundOutput.StartSong(int song, int volume)
    {
        if (ClientAudio.DqkMusicDevice(Device) is not { } device
            || _songs.Value.FirstOrDefault(s => s.Word == DqkSoundUnit.FirstSong + song) is not { } entry)
            return false;
        if (!_images.TryGetValue(device, out var image))
            _images[device] = image = DqkSound.Music(_moduleDir, device);
        if (image is null)
            return false;
        Sent?.Invoke($"song {song} {device}");
        if (_audio is null)
            return true;
        var player = new AilMusicPlayer(image, device, ClientAudio.SampleRate,
            Device == ClientSoundDevice.TandyEarly ? TandyChip.Sn76496 : TandyChip.Ncr8496);
        if (!player.Play(entry.File, entry.Sequence, volume))
            return false;
        _audio.PlayDqkSong(player);
        return true;
    }

    void IDqkSoundOutput.StopSong()
    {
        Sent?.Invoke("stop");
        _audio?.StopDqkSong();
    }

    void IDqkSoundOutput.MusicVolume(int percent)
    {
        Sent?.Invoke($"volume {percent}");
        _audio?.DqkSongVolume(percent);
    }

    void IDqkSoundOutput.WaitForEffect() => Wait(() => _audio?.PodEffectPlaying == true, LongestEffect);
    void IDqkSoundOutput.WaitForSong() => Wait(() => _audio?.DqkSongPlaying == true, LongestSong);

    private static void Wait(Func<bool> playing, TimeSpan longest)
    {
        var until = DateTime.UtcNow + longest;
        while (playing() && DateTime.UtcNow < until)
            Thread.Sleep(5);
    }

    void IDqkSoundOutput.PlayEffect(int effect)
    {
        if (!_effects.Value.TryGetValue(DqkSoundUnit.FirstEffect + effect, out var e))
            return;
        Sent?.Invoke($"effect {effect}");
        _audio?.PlayDqkEffect(e);
    }
}
