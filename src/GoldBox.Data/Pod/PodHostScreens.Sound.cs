using GoldBox.Core.Sound;

namespace GoldBox.Data.Pod;

public static partial class PodHostScreens
{
    /// <summary>The title's song (PoD <c>tpov_003d:00fc</c>: song 1); the ending (PROGRAM 1, exit 17h) plays song 3 until
    /// VACE is decoded (lane K).</summary>
    public const int TitleSong = 1, EndingSong = 3;

    /// <summary>
    /// The SOUND hook (ECL PARLEY 2Ch as PoD reads it, PoD <c>tpov_0040:24cd</c>, and the step's word DS:3DFE) on lane K's
    /// sound unit: music n → <see cref="PodSoundUnit.PlaySong"/> (PoD root:5a31), an effect → <see cref="PodSoundUnit.PlayEffect"/>
    /// (PoD root:5a00); the song stop (PoD root:5a98 / root:5a1b) on <see cref="PodSoundUnit.StopMusic"/>. A hook already set
    /// stays.
    /// </summary>
    public static void AttachSound(PodHooks hooks, PodSoundUnit unit)
    {
        hooks.Sound ??= (music, n) =>
        {
            if (music)
                unit.PlaySong(n);
            else
                unit.PlayEffect(n);
        };
        hooks.StopMusic ??= unit.StopMusic; // PoD root:5a98 / root:5a1b
        hooks.EffectOrAmiga ??= unit.PlayEffect; // the sites where PoD Amiga differs (docs/re/sound.md section 12)
        hooks.AmigaOnly ??= unit.AmigaOnly;
    }

    /// <summary>
    /// The title's music (PoD <c>tpov_003d:00fc</c>). The title screen is not hosted yet (start-up <c>root:0000</c> not
    /// reached: the Client enters from a save), so nothing calls this yet: the seam for the start-up lane.
    /// </summary>
    public static void TitleMusic(PodSoundUnit unit) => unit.PlaySong(TitleSong);
}

/// <summary>
/// A PoD fight's sound (<see cref="GoldBox.Core.Game.FightState.Sound"/>): the program's effects
/// (<see cref="ISoundSink.PodEffect"/>, <see cref="PodSoundWords"/>) on the SOUND hook, i.e. root:5a00 on the sound unit
/// (<see cref="PodHostScreens.AttachSound"/>). PoD has no cue table and no resident brackets (DigPak plays the samples on
/// its own), so the shared cues sound nothing: every fight sound of PoD's goes through <see cref="ISoundSink.PodEffect"/>
/// (docs/re/sound.md section 11.3; before s192 the fight had no sink and was silent).
/// </summary>
public sealed class PodFightSound(PodHooks hooks) : ISoundSink
{
    public void Cue(SoundCue cue) { }
    public void BeginResident() { }
    public void EndResident() { }
    public void PodEffect(int effect) => hooks.Sound?.Invoke(false, (byte)effect);
    public void PodEffect(int effect, int amigaWord)
    {
        if (hooks.EffectOrAmiga is { } h)
            h(effect, amigaWord);
        else
            PodEffect(effect);
    }
    public void AmigaWord(int word) => hooks.AmigaOnly?.Invoke(word);
}
