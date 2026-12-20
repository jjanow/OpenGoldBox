using System.Text;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Dax;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// CoK's title music (step 4 G5; docs/re/sound.md section 13): the SOUND.DAX song walk and header, the MIDI.DAX driver
/// jump tables, and the import of both into <c>audio/dos/</c> (real data via <c>GOLDBOX_COK_DIR</c>; skipped without).
/// </summary>
public sealed class CokSoundTests
{
    private static readonly Lazy<(string Dir, PorImportReport Report)> Module =
        new(() => TestImportCache.Import("cok-module", CokData.Dir!, importer: (g, o) => CokImporter.Import(g, o)));

    private static byte[] Song(params byte[] events)
    {
        var b = new byte[CokSong.HeaderBytes + events.Length];
        b[0] = CokSong.HeaderBytes;
        events.CopyTo(b, CokSong.HeaderBytes);
        return b;
    }

    [Fact]
    public void Song_walk_counts_events_ticks_and_the_end_mark()
    {
        byte[] list = [0xC2, 0x00, 0x00, 0x92, 0x48, 0x55, 0x03, 0x4F, 0x55, 0x00, 0x82, 0x48, 0x40, 0x02];
        var stop = Song([.. list, 0xFC, 0x81]);
        Assert.Equal((4, 5, false, stop.Length), CokSong.Walk(stop));
        var loop = Song([.. list, 0xFC, 0x80]);
        Assert.Equal((4, 5, true, loop.Length), CokSong.Walk(loop));
        Assert.Equal(CokSong.HeaderBytes, CokSong.Header(stop).Start);
    }

    [Fact]
    public void Song_walk_refuses_a_data_byte_first_and_a_list_past_the_block()
    {
        Assert.Throws<FormatException>(() => CokSong.Walk(Song(0x48, 0x55, 0x00)));
        Assert.Throws<FormatException>(() => CokSong.Walk(Song(0x92, 0x48)));
        Assert.Throws<FormatException>(() => CokSong.Header(new byte[10]));
    }

    [Fact]
    public void Driver_entries_follow_the_six_near_jumps()
    {
        byte[] t = [0xE9, 0xCB, 0x02, 0xE9, 0xE3, 0x02, 0xE9, 0xDA, 0x03, 0xE9, 0xD7, 0x03, 0xE9, 0xD4, 0x03, 0xE9, 0xD1, 0x03];
        Assert.Equal([0x2CE, 0x2E9, 0x3E3, 0x3E3, 0x3E3, 0x3E3], CokSound.Entries(t));
        t[0] = 0x90;
        Assert.Null(CokSound.Entries(t));
        Assert.Null(CokSound.Entries(new byte[10]));
    }

    [CokFact]
    public void CoK_imports_the_music_drivers_and_the_title_song()
    {
        var (dir, report) = Module.Value;
        Assert.True(report.Sound);
        var doc = ModuleJson.Read<CokSoundDocument>(Path.Combine(dir, CokSoundDocument.RelativePath));
        Assert.Equal(0x5555, doc.TimerDivisor);

        Assert.Equal([1, 2, 3, 4, 5], doc.Drivers.Select(d => d.Block));
        Assert.Equal([2045, 889, 2151, 1617, 1066], doc.Drivers.Select(d => d.Bytes));
        Assert.Equal(["C", "R", "A", "T", "P"], doc.Drivers.Select(d => d.Letter));
        Assert.Equal([0, 1, 2, 3, 4], doc.Drivers.Select(d => d.SoundByte));
        Assert.All(doc.Drivers, d =>
        {
            Assert.Equal(6, d.Entries.Count);
            Assert.Single(d.Entries.Skip(2).Distinct());
        });

        var midi = DaxFile.Open(Find("MIDI.DAX"));
        var sound = DaxFile.Open(Find("SOUND.DAX"));
        foreach (var d in doc.Drivers)
            Assert.Equal(midi.Block(d.Block), File.ReadAllBytes(Path.Combine(dir, d.File)));
        var roland = File.ReadAllBytes(Path.Combine(dir, doc.Drivers[1].File));
        Assert.Contains("*ELECTRONIC ARTS*", Encoding.ASCII.GetString(roland));

        var s = Assert.Single(doc.Songs);
        Assert.Equal(sound.Block(s.Block), File.ReadAllBytes(Path.Combine(dir, s.File)));
        Assert.Equal((1, 14064, "cok-song", 3699, 7860, false), (s.Block, s.Bytes, s.Format, s.Events, s.Ticks, s.Loops));
        var h = s.Header;
        Assert.Equal(0x7D, h.Start);
        Assert.Equal([0, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], h.RolandChannels);
        Assert.Equal([0, 120, 114, 119, 118, 127, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], h.RolandVolumes);
        Assert.Equal([1, 2, 2, 3, 3, 4, 4, 5, 9], h.AdLibVoices);
        Assert.Equal([1, 2, 9, 2, 3, 9, 4, 5, 9, 6, 255, 255], h.CmsVoices);
        Assert.Equal([-1, -1, 0, -1, -1, 0, -1, -1, 0, -1, -1, 1], h.CmsOctaves);
        Assert.Equal([1, 3, 2, 9], h.TandyVoices);
        Assert.Equal([-48, -60, -48, 0], h.TandyTranspose);
        Assert.Equal((1, -24), (h.SpeakerChannel, h.SpeakerTranspose));
    }

    private static string Find(string name) =>
        Directory.EnumerateFiles(CokData.Dir!).First(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase));
}
