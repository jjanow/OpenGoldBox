using GoldBox.Client.Audio;
using GoldBox.Client.Play;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Sound;
using GoldBox.Client.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace GoldBox.Client.Tests;

/// <summary>The sound setting (<c>--sound</c>, settings key <c>Sound</c>) and the Client's own sound calls.</summary>
public class SoundSettingTests
{
    [Fact]
    public void The_sound_option_parses_and_refuses_unknown_words()
    {
        Assert.Equal("tandy", ClientOptions.Parse(["--sound", "Tandy"]).Sound);
        Assert.Equal("amiga", ClientOptions.Parse(["--sound", "Amiga"]).Sound);
        Assert.Equal("tandy-early", ClientOptions.Parse(["--sound", "Tandy-Early"]).Sound);
        Assert.Equal("tandy-early", ClientOptions.Parse(["--sound", "pcjr"]).Sound);
        Assert.Equal("off", ClientOptions.Parse(["--sound", "off"]).Sound);
        Assert.Null(ClientOptions.Parse([]).Sound);
        Assert.Equal("adlib", ClientOptions.Parse(["--sound", "AdLib"]).Sound);
        Assert.Equal("cms", ClientOptions.Parse(["--sound", "CMS"]).Sound);
        Assert.Equal("innovation", ClientOptions.Parse(["--sound", "innov"]).Sound);
        Assert.Equal("covox", ClientOptions.Parse(["--sound", "Covox"]).Sound);
        Assert.Throws<ArgumentException>(() => ClientOptions.Parse(["--sound", "gus"]));
    }

    [Fact]
    public void The_title_music_plays_on_the_settings_device()
    {
        Assert.Equal(SotsbMusicDevice.Speaker, ClientAudio.TitleMusicDevice(ClientSoundDevice.Speaker));
        Assert.Equal(SotsbMusicDevice.Tandy, ClientAudio.TitleMusicDevice(ClientSoundDevice.TandyEarly));
        Assert.Equal(SotsbMusicDevice.AdLib, ClientAudio.TitleMusicDevice(ClientSoundDevice.AdLib));
        Assert.Equal(SotsbMusicDevice.Cms, ClientAudio.TitleMusicDevice(ClientSoundDevice.Cms));
        Assert.Equal(SotsbMusicDevice.Innovation, ClientAudio.TitleMusicDevice(ClientSoundDevice.Innovation));
        Assert.Equal(SotsbMusicDevice.Covox, ClientAudio.TitleMusicDevice(ClientSoundDevice.Covox));
        Assert.Null(ClientAudio.TitleMusicDevice(ClientSoundDevice.Amiga));
        Assert.Null(ClientAudio.TitleMusicDevice(null));
    }

    [Fact]
    public void The_setting_names_a_device_or_off()
    {
        Assert.Equal(ClientSoundDevice.Speaker, ClientAudio.Parse("speaker"));
        Assert.Equal(ClientSoundDevice.Tandy, ClientAudio.Parse("tandy"));
        Assert.Equal(ClientSoundDevice.Amiga, ClientAudio.Parse("amiga"));
        Assert.Equal(ClientSoundDevice.TandyEarly, ClientAudio.Parse("tandy-early"));
        Assert.Equal(ClientSoundDevice.AdLib, ClientAudio.Parse("adlib"));
        foreach (var d in Enum.GetValues<ClientSoundDevice>())
            Assert.Equal(d, ClientAudio.Parse(ClientAudio.Word(d)));
        Assert.Equal("off", ClientAudio.Word(null));
        Assert.Null(ClientAudio.Parse("off"));
        Assert.Null(ClientAudio.Parse(null));
        Assert.Equal("speaker", new ClientSettings().Sound);
    }

    [Fact]
    public void Sound_control_saves_the_device_and_Ctrl_S_restores_it_without_saving()
    {
        var settings = new ClientSettings();
        var modes = new List<ClientSoundDevice?>();
        int saves = 0;
        var sound = new SoundSetting(settings, modes.Add, () => saves++);
        Assert.Equal("SOUND: PC SPEAKER", sound.Row);

        sound.Step(forward: true);
        Assert.Equal("tandy", settings.Sound);
        Assert.Equal("SOUND: TANDY", sound.Row);
        sound.ToggleMute();
        Assert.Equal("SOUND: OFF", sound.Row);
        sound.ToggleMute();
        Assert.Equal("SOUND: TANDY", sound.Row);
        Assert.Equal("tandy", settings.Sound);
        Assert.Equal(1, saves);

        sound.Step(forward: true);
        Assert.Equal("tandy-early", settings.Sound);
        Assert.Equal("SOUND: TANDY (EARLY)", sound.Row);
        sound.Step(forward: true);
        Assert.Equal("adlib", settings.Sound);
        Assert.Equal("SOUND: ADLIB", sound.Row);
        Assert.Equal(("TITLE MUSIC OF SILVER BLADES AND", "KRYNN ON ADLIB, EFFECTS: PC SPEAKER."), sound.Explanation);
        sound.Step(forward: true);
        Assert.Equal("cms", settings.Sound);
        Assert.Equal("SOUND: CMS (GAME BLASTER)", sound.Row);
        sound.Step(forward: true);
        Assert.Equal("innovation", settings.Sound);
        sound.Step(forward: true);
        Assert.Equal("covox", settings.Sound);
        Assert.Equal("SOUND: COVOX SOUND MASTER", sound.Row);
        sound.Step(forward: true);
        Assert.Equal("off", settings.Sound);
        sound.ToggleMute();
        Assert.Equal("SOUND: OFF", sound.Row);
        sound.Step(forward: false);
        Assert.Equal("covox", settings.Sound);
        sound.Step(forward: false);
        sound.Step(forward: false);
        sound.Step(forward: false);
        Assert.Equal("adlib", settings.Sound);
        sound.Step(forward: false);
        Assert.Equal("tandy-early", settings.Sound);
        sound.Step(forward: false);
        Assert.Equal("tandy", settings.Sound);
        Assert.Equal(13, saves);
        Assert.Equal([ClientSoundDevice.Tandy, null, ClientSoundDevice.Tandy, ClientSoundDevice.TandyEarly,
            ClientSoundDevice.AdLib, ClientSoundDevice.Cms, ClientSoundDevice.Innovation, ClientSoundDevice.Covox, null,
            ClientSoundDevice.Covox, ClientSoundDevice.Innovation, ClientSoundDevice.Cms, ClientSoundDevice.AdLib,
            ClientSoundDevice.TandyEarly, ClientSoundDevice.Tandy], modes);
        foreach (var d in Enum.GetValues<ClientSoundDevice>())
        {
            settings.Sound = ClientAudio.Word(d);
            var (a, b) = new SoundSetting(settings, _ => { }, () => { }).Explanation;
            Assert.InRange(a.Length, 1, 37);
            Assert.InRange(b.Length, 1, 37);
        }
    }

    [Fact]
    public void Ctrl_S_toggles_at_the_first_key_read_of_the_buffer()
    {
        var input = new ActionInput(InputBindings.FromJson("{}"));
        int toggles = 0;
        input.ToggleSound = () => toggles++;

        void Frame(bool read, params Keys[] keys)
        {
            input.Update(new KeyboardState(keys), default, default, TimeSpan.Zero, (Point _) => null);
            input.ReadingKeys(read);
        }

        Frame(false, Keys.LeftControl, Keys.S);
        Assert.Equal(0, toggles);
        Frame(false);
        Frame(true, Keys.Enter);
        Assert.Equal(1, toggles);
        Assert.True(input.Pressed(GameAction.Confirm));

        Frame(false, Keys.A);
        Frame(false);
        Frame(true, Keys.LeftControl, Keys.S);
        Assert.Equal(1, toggles); // later queued keys are read directly by the DOS drain loop
        Frame(true);
        Frame(true, Keys.LeftControl, Keys.S);
        Assert.Equal(2, toggles);
        Assert.False(input.Pressed(GameAction.Search));
    }

    [Fact]
    public void Ctrl_T_toggles_the_music_as_ctrl_s_the_sound()
    {
        // SotSB Amiga's Ctrl-T (key 0x14, h0:31e56; s169): read where Ctrl-S is, the sound toggle left alone.
        var input = new ActionInput(InputBindings.FromJson("{}"));
        int sound = 0, music = 0;
        input.ToggleSound = () => sound++;
        input.ToggleMusic = () => music++;
        void Frame(bool read, params Keys[] keys)
        {
            input.Update(new KeyboardState(keys), default, default, TimeSpan.Zero, (Point _) => null);
            input.ReadingKeys(read);
        }
        Frame(true, Keys.LeftControl, Keys.T);
        Assert.Equal((0, 1), (sound, music));
        Frame(true);
        Frame(false, Keys.LeftControl, Keys.T); // buffered, then read
        Frame(false);
        Frame(true, Keys.Enter);
        Assert.Equal((0, 2), (sound, music));
    }

    [Fact]
    public void The_bump_and_ECL_CALL_BA03_play_their_cues()
    {
        var memory = new EclMemory();
        using var runner = new ScriptRunner();
        var player = new ClientPlayer(runner, () => memory);
        var log = new SoundLog();
        player.Sound = log;
        player.Bump();
        player.Call(0xBA03);                         // $03DE never written: no sound
        memory.SpecialWriteValues[0x03DE] = 8;
        player.Call(0xBA03);
        memory.SpecialWriteValues[0x03DE] = 10;
        player.Call(0xBA03);
        memory.SpecialWriteValues[0x03DE] = 3;
        player.Call(0xBA03);
        player.Call(0x2C90);
        Assert.Equal(["Impact", "Step", "Fireball"], log.Calls);
    }

    private sealed class Idle : IFightController
    {
        public void Act(Fight fight, EclCharacter creature, bool auto) { }
    }

    [Fact]
    public void A_damage_or_effect_message_in_a_fight_plays_its_cue_inside_a_resident_bracket()
    {
        // START 0x2B8B in a fight (docs/re/sound.md section 2.4; DOSBox-X s41: tune 2 with every spell damage line): set
        // auto-stop(0), the cue 261A (damage) / 261C (effect) before the text, set auto-stop(10) after the frames.
        var view = new CombatView { Speed = 1 };
        var chooser = new CombatChooser(_ => null, view) { Text = new CombatText() };
        view.Fight = new Fight(new EclMemory(), new EncounterState(),
            new BaseItemTable(new byte[BaseItemTable.EntrySize * BaseItemTable.Count]), _ => 0, new Idle(), new GridGeometry());
        var log = new SoundLog();
        view.Fight.State.Sound = log;
        var orc = new EclCharacter { Name = "Orc", [FightRules.Hp] = 20, [FightRules.HpMax] = 20, [FightRules.Size] = 1 };
        view.Fight.State.PendingDamage = 7;
        chooser.EffectMessage(orc, EffectEvent.NonWeaponDamage);
        chooser.EffectTextMessage(orc, EffectTexts.Asleep);
        Assert.Equal(["(", "Damage", ")", "(", "Effect", ")"], log.Calls);
    }

    [Fact]
    public void Curse_Amiga_takes_the_DOS_cue_words_and_drops_the_gate_words()
    {
        // docs/re/sound.md section 8.1: the Amiga dispatcher h0:2ed98 takes the DOS words (cast 2 … missile 12, the title 13).
        Assert.Equal(255, ClientAudio.CotabWord(SoundCue.Stop));
        Assert.Null(ClientAudio.CotabWord(SoundCue.GateOff));
        Assert.Null(ClientAudio.CotabWord(SoundCue.GateOn));
        Assert.Equal(2, ClientAudio.CotabWord(SoundCue.Cast));
        Assert.Equal(8, ClientAudio.CotabWord(SoundCue.LightningBolt));
        Assert.Equal(10, ClientAudio.CotabWord(SoundCue.Step));
        Assert.Equal(11, ClientAudio.CotabWord(SoundCue.Fireball));
        Assert.Equal(12, ClientAudio.CotabWord(SoundCue.MissileIn));
        Assert.Equal(13, ClientAudio.CotabWord(SoundCue.Title));
    }
}
