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
                Assert.False(string.IsNullOrEmpty(Read(key)), $"spell {spell}");
        Assert.Equal("is cold-resistant", Read(FightSpells.PodSpellTexts[8]!));
        Assert.Equal("is fire resistant", Read(FightSpells.PodSpellTexts[24]!));
        Assert.Equal("is held", Read(FightSpells.PodSpellTexts[23]!));
        Assert.Null(FightSpells.PodSpellTexts[4]); // Cause Light Wounds: CS:1E11, empty
    }
}
