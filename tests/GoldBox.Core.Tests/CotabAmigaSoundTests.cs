using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Core.Tests;

/// <summary>Curse of the Azure Bonds Amiga v1.0's sound (docs/re/sound.md §8): the import and the player.</summary>
public class CotabAmigaSoundTests
{
    private static readonly Lazy<CotabAmigaSoundImage> Image = new(() => CotabAmigaSoundImport.Read(CotabAmigaData.Dir!));

    [CotabAmigaFact]
    public void The_import_reads_the_eleven_sounds_the_three_songs_and_the_program_tables()
    {
        var im = Image.Value;
        // SOUNDS.GLB: eleven DIG8 entries, each at rate word 7418 (the dispatcher's words 2..12).
        Assert.Equal([6760, 7120, 10560, 5824, 8960, 2240, 4032, 2272, 185, 7264, 460], im.Samples.Select(s => s.Data.Length));
        Assert.All(im.Samples, s => Assert.Equal(7418, s.Rate));
        // CURSE.SLB: three songs, three voices each; song 0's tempo word 0x4800 and velocity 0x70.
        Assert.Equal(3, im.SongCount);
        for (int n = 0; n < 3; n++)
            Assert.Equal(3, im.Songs[im.SongOffset(n) + 3]);
        int s0 = im.SongOffset(0);
        Assert.Equal((0x48, 0x00, 0x70), (im.Songs[s0], im.Songs[s0 + 1], im.Songs[s0 + 2]));
        // The program's period table (octave 5) and its three sawtooth waveforms.
        Assert.Equal([760, 717, 677, 639, 603, 569, 537, 507, 479, 452, 427, 403], im.Periods.Select(p => (int)p));
        Assert.Equal((sbyte)-127, im.Waves[1][0]);
        Assert.Equal((sbyte)127, im.Waves[1][^1]);
        Assert.True(im.Waves[2].Zip(im.Waves[2].Skip(1)).All(p => p.First < p.Second)); // a rising ramp
        // The module document carries the image unchanged.
        var back = CotabAmigaSoundDocument.From(im).ToImage();
        Assert.Equal(im.Songs, back.Songs);
        Assert.Equal(im.Samples[8].Data, back.Samples[8].Data);
    }

    [CotabAmigaFact]
    public void Another_program_is_refused()
    {
        var program = File.ReadAllBytes(CotabAmigaSoundImport.Find(CotabAmigaData.Dir!, "Curse")!);
        program[program.Length / 2] ^= 0; // unchanged: accepted
        CotabAmigaSoundImport.ProgramTables(program);
        // The A4 load is hunk 0 +0x43C50; the code hunk's data starts after the header (40 bytes here).
        var bad = (byte[])program.Clone();
        bad[40 + 0x422C6 + 3] ^= 1; // pea -$50e0(a4) → another offset
        Assert.Throws<FormatException>(() => CotabAmigaSoundImport.ProgramTables(bad));
    }

    [Fact]
    public void Durations_and_tempo_are_the_programs_integer_steps()
    {
        // h0:3a962: 0x6900 >> (code & 7); bit 3 ×1.5 (halved first); bits 4–5 × k / (k + 1), quotient first.
        Assert.Equal(0x6900, CotabAmigaSound.Duration(0));
        Assert.Equal(3360, CotabAmigaSound.Duration(3));
        Assert.Equal(3360 / 2 * 3, CotabAmigaSound.Duration(0x0B));
        Assert.Equal(3360 / 3 * 2, CotabAmigaSound.Duration(0x13));
        Assert.Equal(3360 / 2 * 3 / 7 * 6, CotabAmigaSound.Duration(0x3B));
        Assert.Equal(CotabAmigaSound.Duration(3), CotabAmigaSound.Duration(0x43)); // bit 6 is the tie, not a length
        // h0:3a93a: 105·w / 24 000.
        Assert.Equal(80, CotabAmigaSound.TempoDivisor(0x4800));
    }

    private static (float[] L, float[] R) Render(CotabAmigaSound s, double seconds)
    {
        int n = (int)(seconds * 44100);
        var l = new float[n];
        var r = new float[n];
        s.Render(l, r);
        return (l, r);
    }

    [CotabAmigaFact]
    public void A_sample_sounds_on_both_sides_once_and_the_sound_flag_gates_it()
    {
        var s = new CotabAmigaSound(Image.Value, 44100) { Filter = false };
        s.Command(2); // word 2: sample 0 (6760 bytes at period 483: 0.92 s)
        var (l, r) = Render(s, 1.5);
        Assert.Contains(l.Take(44100 / 2), x => x != 0);
        Assert.Equal(l, r); // channels 0 (left) and 1 (right) play the same sample
        Assert.All(l.Skip(44100 * 13 / 10), x => Assert.Equal(0f, x)); // one cycle, then audio.device stops it
        s.Command(0); // sound off
        Assert.False(s.SoundOn);
        s.Command(2);
        Assert.All(Render(s, 0.2).L, x => Assert.Equal(0f, x));
        s.Command(1);
        Assert.True(s.SoundOn);
    }

    [CotabAmigaFact]
    public void Songs_play_once_on_the_sawtooth_voices_and_the_fanfare_times_its_chords()
    {
        var s = new CotabAmigaSound(Image.Value, 44100) { Filter = false };
        for (int song = 0; song < 3; song++)
        {
            s.Command(song switch { 0 => 13, 1 => 16, _ => 17 });
            Assert.True(s.SongPlaying);
            var (l, _) = Render(s, 0.5);
            Assert.Contains(l, x => x != 0);
            double t = 0.5;
            while (s.SongPlaying && t < 300)
            {
                Render(s, 1);
                t++;
            }
            Assert.False(s.SongPlaying); // no loop: every command leaves the loop song at −1
            Assert.Equal(-1, s.LoopSong);
        }
        s.Command(16);
        s.Command(255); // stop
        Assert.False(s.SongPlaying);
        // Word 14: five chords, 4 × 14 + 56 ticks of the 72 Hz clock (1.56 s), then silence.
        s.Command(14);
        Assert.True(s.FanfareBusy);
        Render(s, 1.5);
        Assert.True(s.FanfareBusy);
        Render(s, 0.1);
        Assert.False(s.FanfareBusy);
    }

    [CotabAmigaFact]
    public void The_key_beep_sounds_channel_two_for_five_ticks_with_the_music_flag_off()
    {
        var s = new CotabAmigaSound(Image.Value, 44100) { Filter = false };
        s.Beep();
        Assert.False(s.MusicOn);
        Assert.False(s.FanfareBusy); // the beep is not the fanfare: command 14's wait does not see it
        var (_, r) = Render(s, 5 / 72.0 - 0.005);
        Assert.Contains(r, x => x != 0); // channel 2 is on the right
        Render(s, 1.0 / 72.0);
        Assert.False(s.MusicOn); // silent for one more tick
        Render(s, 1.0 / 72.0);
        Assert.True(s.MusicOn);
        var (l2, r2) = Render(s, 0.05);
        Assert.DoesNotContain(l2, x => Math.Abs(x) > 1e-3);
        Assert.DoesNotContain(r2, x => Math.Abs(x) > 1e-3);
    }
}
