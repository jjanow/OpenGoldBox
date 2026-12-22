using GoldBox.Core.Sound;

namespace GoldBox.Client.Audio;

/// <summary>Death Knights of Krynn's songs (docs/re/sound.md section 15): Pools of Darkness's driver, beside the effects of the
/// PoR family's.</summary>
public sealed partial class ClientAudio
{
    /// <summary>The song from its beginning on the setting's device (<see cref="StartPodSong"/>); false when none plays.</summary>
    public bool StartDkkSong(SotsbMusicImage? image)
    {
        SetPodDevice(Device); // this output is not opened by OpenPod
        return StartPodSong(image);
    }
}
