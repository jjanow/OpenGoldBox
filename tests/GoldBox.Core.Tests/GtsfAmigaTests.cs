using GoldBox.Core.Sound;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Gtsf;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>Gateway Amiga v1.00's art and sound in the module (docs/re/gtsf-art.md section 3, docs/re/sound.md section 17).</summary>
public class GtsfAmigaTests
{
    private static GameModule Module() => (GameModule)GameModule.OpenContent(
        TestImportCache.Import("gtsf-amiga-module", GtsfData.Dir!, importer: (g, o) => GtsfImporter.Import(g, o, GtsfAmigaData.Dir)).Dir);

    private static PorArtImage Amiga(GameModule m, string file, int id)
    {
        var img = m.Art(file, id, PorArtChoice.Amiga);
        Assert.NotNull(img);
        Assert.Equal("amiga", img.Variant);
        Assert.Equal(96, img.PaletteRgb.Length);
        return img;
    }

    private static byte[] Rgb(PorArtImage img, int pen) => img.PaletteRgb[(3 * pen)..(3 * pen + 3)];

    [GtsfAmigaFact]
    public void Every_kind_of_picture_is_there_in_the_size_of_the_DOS_one()
    {
        var m = Module();
        foreach (var (file, id) in new[] { ("8X8D2", 5), ("PIC1", 73), ("HEAD", 10), ("BIGPIC1", 126), ("SKY", 252), ("DUNGCOM", 1), ("WILDCOM", 1),
                     ("RANDCOM", 1), ("COMSPR", 2), ("CHEAD", 0), ("CBODY", 0), ("TITLE", 4) })
        {
            // on its own disk's file, or the first that has it
            var name = Enumerable.Range(1, 8).Select(d => file.TrimEnd('1', '2') + d).Prepend(file).FirstOrDefault(f => m.Picture(f, id) is { Count: > 0 });
            Assert.True(name is not null, $"{file} {id}");
            var dos = m.Picture(name, id)![0];
            if (m.Art(name, id, PorArtChoice.Amiga) is { Variant: "dos" })
            {
                Assert.Equal(("BIGPIC", 126), (file.TrimEnd('1'), id)); // two rows higher on the Amiga: DOS's is drawn
                continue;
            }
            var a = Amiga(m, name, id).Frames[0];
            Assert.Equal((name, dos.Width, dos.Height), (name, a.Width, a.Height));
            Assert.True(a.Items.Count >= dos.Items.Count, name);
        }
    }

    /// <summary>Best is DOS for every kind; the DOS art itself is what it was.</summary>
    [GtsfAmigaFact]
    public void Best_and_original_draw_the_DOS_art()
    {
        var m = Module();
        Assert.Equal("dos", m.Art("TITLE", 4, PorArtChoice.Best)!.Variant);
        Assert.Equal("dos", m.Art("TITLE", 4, PorArtChoice.Dos)!.Variant);
    }

    /// <summary>The fight's grounds: pen 0 the dungeon's grey, 13 the wild one's brown, one palette for the three sheets.</summary>
    [GtsfAmigaFact]
    public void The_fights_sheets_share_one_palette_with_both_grounds()
    {
        var m = Module();
        var dungeon = Amiga(m, "DUNGCOM", 1);
        Assert.Equal(new byte[] { 0x33, 0x33, 0x33 }, Rgb(dungeon, 0));
        Assert.Equal(new byte[] { 0xCC, 0x77, 0x33 }, Rgb(dungeon, GtsfAmigaArtImport.WildGroundColour));
        Assert.Equal(dungeon.PaletteRgb, Amiga(m, "WILDCOM", 1).PaletteRgb);
        Assert.Equal(dungeon.PaletteRgb, Amiga(m, "RANDCOM", 1).PaletteRgb);
        Assert.Contains(GtsfAmigaArtImport.WildGroundColour, Amiga(m, "WILDCOM", 1).Frames[0].Items.SelectMany(t => t));
    }

    [GtsfAmigaFact]
    public void The_sound_plays_the_title_song_and_the_samples()
    {
        var image = Module().CotabAmigaSound();
        Assert.NotNull(image);
        var sound = new CotabAmigaSound(image, 44100);
        sound.Command(13);
        Assert.True(sound.SongPlaying);
        var (l, r) = (new float[44100], new float[44100]);
        sound.Render(l, r);
        Assert.Contains(l, v => Math.Abs(v) > 0.01f);
        sound.Command(255);
        Assert.False(sound.SongPlaying);
        foreach (int word in new[] { 2, 4, 5, 7, 8, 9, 10, 11, 12 })
        {
            var s = new CotabAmigaSound(image, 44100);
            s.Command(word);
            Array.Clear(l);
            s.Render(l.AsSpan(0, 11025), r.AsSpan(0, 11025));
            Assert.True(l.Zip(r).Any(v => Math.Abs(v.First) + Math.Abs(v.Second) > 0.01f), $"word {word} is silent");
        }
    }
}
