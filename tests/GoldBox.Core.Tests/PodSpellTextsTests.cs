using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Pod;
using Xunit;

namespace GoldBox.Core.Tests;

/// <summary>
/// PoD's own texts the spell routines pass to the resolution <c>tpov_00bb:0ed6</c> / <c>:1ae5</c>
/// (<see cref="FightSpells.PodSpellTexts"/>, read s189): each key is in the catalogue at the routine's CS string
/// (GAME.OVR 0x29D34 + the offset, a length byte then the text), and Resist Cold's reads "is cold-resistant" (seen in
/// DOSBox-X s189: "DOMINIC / IS COLD-RESISTANT"; the Client showed SotSB's composition before).
/// </summary>
public sealed class PodSpellTextsTests
{
    [PodFact]
    public void Each_routine_text_is_the_programs_own_string()
    {
        var ovr = File.ReadAllBytes(Directory.GetFiles(PodData.Dir!).First(f => Path.GetFileName(f).Equals("GAME.OVR", StringComparison.OrdinalIgnoreCase)));
        string Read(string key)
        {
            int at = PodTextCatalog.Overlay[key];
            Assert.Equal(0x29D34 + Convert.ToInt32(key[^4..], 16), at);
            return System.Text.Encoding.ASCII.GetString(ovr, at + 1, ovr[at]);
        }
        foreach (var (spell, key) in FightSpells.PodSpellTexts)
            if (key is not null)
                foreach (var part in key.Split('+')) // two-piece texts (s190): only the CS piece reads from GAME.OVR
                    if (part.StartsWith("PodFx.tpov_00bb:", StringComparison.Ordinal))
                        Assert.False(string.IsNullOrEmpty(Read(part)), $"spell {spell}");
        Assert.Equal("is cold-resistant", Read(FightSpells.PodSpellTexts[8]!));
        Assert.Equal("is fire resistant", Read(FightSpells.PodSpellTexts[24]!));
        Assert.Equal("is held", Read(FightSpells.PodSpellTexts[23]!));
        Assert.Equal("protected", Read("PodFx.tpov_00bb:55b6"));
        Assert.Null(FightSpells.PodSpellTexts[4]); // Cause Light Wounds: CS:1E11, empty
    }

    /// <summary>s190: the eight spells whose texts are not a single CS string: five join DS:4025 with a second piece
    /// (no game data: the keys are in the catalogue at the program's own offsets).</summary>
    [Fact]
    public void Two_piece_texts_join_DS_4025_with_their_word()
    {
        Assert.Equal("PodFx.ds:4025+PodFx.ds:4087", FightSpells.PodSpellTexts[1]); // Bless, :1d6c → :1cb4
        Assert.Equal("PodFx.ds:4025+PodFx.ds:40ad", FightSpells.PodSpellTexts[2]); // Curse, :1d9f → :1cb4
        Assert.Equal("PodFx.ds:4025+PodFx.ds:4203", FightSpells.PodSpellTexts[27]);
        Assert.Equal("PodFx.ds:4025+PodFx.ds:4203", FightSpells.PodSpellTexts[96]);
        Assert.Equal("PodFx.ds:4025+PodFx.ds:456d", FightSpells.PodSpellTexts[40]);
        Assert.Equal("PodFx.ds:4025+PodFx.tpov_00bb:55b6", FightSpells.PodSpellTexts[112]);
        Assert.Equal("PodFx.ds:4025+PodFx.ds:4417", FightSpells.PodSpellTexts[116]);
        Assert.True(FightSpells.PodSpellTexts.ContainsKey(47));
        Assert.Null(FightSpells.PodSpellTexts[47]);
        Assert.True(FightSpells.PodSpellTexts.ContainsKey(64));
        Assert.Null(FightSpells.PodSpellTexts[64]);
        Assert.True(FightSpells.PodSpellTexts.ContainsKey(115));
        Assert.Null(FightSpells.PodSpellTexts[115]);
        foreach (var (spell, text) in FightSpells.PodSpellTexts)
            if (text is not null)
                foreach (var part in text.Split('+'))
                    Assert.True(PodTextCatalog.Overlay.ContainsKey(part) || PodTextCatalog.Image.ContainsKey(part),
                        $"spell {spell}: {part}");
        Assert.Equal(PodTextCatalog.DataSegmentImage + 0x4203, PodTextCatalog.Image["PodFx.ds:4203"]);
        Assert.Equal(PodTextCatalog.DataSegmentImage + 0x4417, PodTextCatalog.Image["PodFx.ds:4417"]);
        Assert.Equal(PodTextCatalog.DataSegmentImage + 0x4087, PodTextCatalog.Image["PodFx.ds:4087"]);
        Assert.Equal(PodTextCatalog.DataSegmentImage + 0x40AD, PodTextCatalog.Image["PodFx.ds:40ad"]);
        Assert.Equal(0x29D34 + 0x55B6, PodTextCatalog.Overlay["PodFx.tpov_00bb:55b6"]);
        Assert.Equal(0x29D34 + 0x4CD9, PodTextCatalog.Overlay["PodFx.tpov_00bb:4cd9"]);
    }

    /// <summary>s190: Bless's line is the program's DS pieces (DOSBox-X: "NAME / IS BLESSED"; the Client showed
    /// "GAINS A BLESSING" before, the PoR fallback).</summary>
    [PodFact]
    public void Bless_and_Curse_read_the_programs_pieces()
    {
        var texts = PodProgram.Open(PodData.Dir!)!.Texts();
        string Line(int spell) => string.Concat(FightSpells.PodSpellTexts[spell]!.Split('+').Select(k => texts[k]));
        Assert.Equal("is blessed", Line(1).ToLowerInvariant());
        Assert.StartsWith("is ", Line(2));
        Assert.Equal("is ", texts["PodFx.ds:4025"]);
    }
}
