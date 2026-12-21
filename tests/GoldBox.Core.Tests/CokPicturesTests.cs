using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;

namespace GoldBox.Core.Tests;

/// <summary>CoK's picture rules are SotSB's (<see cref="SotsbPictures.Rules"/>, read s221): PICTURE
/// <c>tpov_003e:0914</c> sends ids from 0x70 to the big picture, the interface redraw <c>tpov_00e6:2c17</c> loads the
/// camp's PIC 0x3B and the loot's 0x3C.</summary>
public class CokPicturesTests
{
    private static EclMemory Memory() => new(profile: EclProfiles.Cok12) { Party = new EclParty() };

    private sealed class NoData : IEncounterData
    {
        public MonsterData? Monster(int disk, int id) => null;
        public IReadOnlyList<byte[]>? ItemList(int disk, int id) => null;
    }

    private static (EncounterHost Host, ScriptedEncounterUi Ui) Host(EclMemory m)
    {
        var ui = new ScriptedEncounterUi();
        m.Write(0x7EE1, 255); // no head
        return (new EncounterHost(m, new ScriptedEclHost(), ui, new RecordingCombatRunner(), new NoData()), ui);
    }

    [Fact]
    public void Cok_takes_sotsb_picture_rules_without_the_amiga_word()
    {
        var m = Memory();
        Assert.True(SotsbPictures.Rules(m));
        Assert.False(SotsbPictures.Applies(m));
        m.BigPicture = 0x75;
        Assert.Null(SotsbPictures.AmigaWord(m));
    }

    [Theory]
    [InlineData(0x3A, false)] // a PIC
    [InlineData(0x70, true)]  // BIGPIC 112, the new game's first picture (script 36)
    [InlineData(0x79, true)]  // BIGPIC 121, the overland (script 16)
    public void Picture_sends_ids_from_0x70_to_the_big_picture(byte v, bool big)
    {
        var m = Memory();
        var (host, _) = Host(m);
        host.Picture(v);
        Assert.Equal(big, m.BigPictureShown is { } b && b.Id == v);
        Assert.Equal(big ? 0xFF : v, m.LoadedPicture);
        Assert.Equal(big && v != SotsbPictures.Overland, m.BigPictureCovers); // DS:4B4E for ids other than 0x79
    }

    [Theory]
    [InlineData(2, 0x3B)]
    [InlineData(6, 0x3C)]
    public void Interface_redraw_loads_the_camp_and_loot_pictures(byte mode, byte pic)
    {
        var m = Memory();
        m.GameMode = mode;
        SotsbPictures.InterfaceRedraw(m, false);
        Assert.Equal(pic, m.LoadedPicture);
    }
}
