namespace GoldBox.Client.Audio;

public enum ClientSoundDevice
{
    Speaker,
    /// <summary>The Tandy 1000 EX / HX / TX's NCR 8496 (setting word <c>"tandy"</c>).</summary>
    Tandy,
    /// <summary>
    /// The early Tandy 1000 / PCjr's SN76496 (setting word <c>"tandy-early"</c>, user s42): its noise differs, so misses
    /// become a 237 Hz buzz and steps are near silent (docs/re/sound.md section 3 "SN76496").
    /// </summary>
    TandyEarly,
    Amiga,
    /// <summary>
    /// The AdLib (setting word <c>"adlib"</c>, s169): Secret of the Silver Blades' and Champions' (s228) title music on its OPL2, as the
    /// original's music driver picks it when an AdLib is present; the effects on the PC speaker, as SotSB's AdLib mode
    /// sends them (docs/re/sound.md section 9.1). The other games have no AdLib sound: their effects on the speaker.
    /// </summary>
    AdLib,
    /// <summary>
    /// The Creative Music System / Game Blaster (setting word <c>"cms"</c>, s170): SotSB's and Champions' title music on its two SAA1099,
    /// as the original's music driver picks it when no AdLib is present; the effects on the PC speaker (SotSB's set-up
    /// offers AdLib, Tandy and speaker effects only; docs/re/sound.md section 9.1).
    /// </summary>
    Cms,
    /// <summary>The Innovation SSI-2001 (setting word <c>"innovation"</c>, s170): SotSB's title music on its SID, the
    /// effects on the PC speaker.</summary>
    Innovation,
    /// <summary>The Covox Sound Master (setting word <c>"covox"</c>, s170): SotSB's title music on its AY-3-8930, the
    /// effects on the PC speaker.</summary>
    Covox,
}

/// <summary>The configured sound device and the session-only mute used by Ctrl-S.</summary>
public sealed class SoundSetting(ClientSettings settings, Action<ClientSoundDevice?> apply, Action? save = null,
    Func<bool>? hasAmiga = null)
{
    private readonly object _lock = new();
    private ClientSoundDevice? _configured = ClientAudio.Parse(settings.Sound);
    private bool _muted;
    private bool AmigaAvailable => hasAmiga?.Invoke() == true;

    public string Row
    {
        get
        {
            lock (_lock)
                return "SOUND: " + (_muted ? "OFF" : _configured switch
                {
                    ClientSoundDevice.Speaker => "PC SPEAKER",
                    ClientSoundDevice.Tandy => "TANDY",
                    ClientSoundDevice.TandyEarly => "TANDY (EARLY)",
                    ClientSoundDevice.Amiga => AmigaAvailable ? "AMIGA" : "PC SPEAKER (AMIGA UNAVAILABLE)",
                    ClientSoundDevice.AdLib => "ADLIB",
                    ClientSoundDevice.Cms => "CMS (GAME BLASTER)",
                    ClientSoundDevice.Innovation => "INNOVATION (SID)",
                    ClientSoundDevice.Covox => "COVOX SOUND MASTER",
                    _ => "OFF",
                });
        }
    }

    /// <summary>Two lines (37 characters each) explaining the shown choice (the controls screen, s86).</summary>
    public (string, string) Explanation
    {
        get
        {
            lock (_lock)
                return (_muted ? null : _configured) switch
                {
                    ClientSoundDevice.Speaker => ("EFFECTS AND MUSIC ON THE PC SPEAKER,", "THE ORIGINAL GAMES' USUAL CHOICE."),
                    ClientSoundDevice.AdLib => ("TITLE MUSIC OF SILVER BLADES AND", "KRYNN ON ADLIB, EFFECTS: PC SPEAKER."),
                    ClientSoundDevice.Cms => ("TITLE MUSIC OF SILVER BLADES AND", "KRYNN ON THE CMS, EFFECTS: SPEAKER."),
                    ClientSoundDevice.Innovation => ("SILVER BLADES' TITLE MUSIC ON THE", "INNOVATION SID, EFFECTS: PC SPEAKER."),
                    ClientSoundDevice.Covox => ("SILVER BLADES' TITLE MUSIC ON THE", "COVOX SOUND MASTER, EFFECTS: SPEAKER."),
                    ClientSoundDevice.Tandy => ("THE TANDY 1000 EX/HX/TX'S SOUND", "(ITS NCR 8496 CHIP)."),
                    ClientSoundDevice.TandyEarly => ("THE EARLY TANDY 1000 / PCJR'S SOUND", "(SN76496: ITS NOISE DIFFERS)."),
                    ClientSoundDevice.Amiga => ("THE AMIGA VERSION'S SAMPLED SOUND", "AND MUSIC, FROM ITS OWN FILES."),
                    _ => ("NO SOUND. CTRL-S MUTES OR RESTORES", "THE SOUND FOR THIS SESSION ONLY."),
                };
        }
    }

    /// <summary>Changes and saves the configured device, or turns sound off.</summary>
    public void Step(bool forward)
    {
        lock (_lock)
        {
            ClientSoundDevice? current = _muted ? null : _configured;
            // the cycle: speaker, Tandy, early Tandy, Amiga (when imported), AdLib, CMS, Innovation, Covox, off
            var order = new List<ClientSoundDevice?> { ClientSoundDevice.Speaker, ClientSoundDevice.Tandy,
                ClientSoundDevice.TandyEarly };
            if (AmigaAvailable)
                order.Add(ClientSoundDevice.Amiga);
            order.AddRange([ClientSoundDevice.AdLib, ClientSoundDevice.Cms, ClientSoundDevice.Innovation,
                ClientSoundDevice.Covox, null]);
            int at = order.IndexOf(current);
            _configured = at < 0
                ? forward ? ClientSoundDevice.AdLib : ClientSoundDevice.TandyEarly // the Amiga, no longer imported
                : order[(at + (forward ? 1 : order.Count - 1)) % order.Count];
            _muted = false;
            settings.Sound = ClientAudio.Word(_configured);
            apply(_configured);
            (save ?? settings.Save)();
        }
    }

    /// <summary>Mutes or restores the configured device without changing the settings file.</summary>
    public void ToggleMute()
    {
        lock (_lock)
        {
            if (_configured is null)
                return;
            _muted = !_muted;
            apply(_muted ? null : _configured);
        }
    }
}
