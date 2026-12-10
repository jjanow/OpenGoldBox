using GoldBox.Core.Game;
using GoldBox.Core.Tests.Support;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Core.Tests;

/// <summary>
/// CALL $8000's copy is named by the program's string (PoR GAME.OVR 0x8F3D, Curse 0x9C6D; text key
/// <see cref="EncounterHost.DuelCopyNameKey"/>): the game folders give it through the encounter data.
/// </summary>
public class DuelCopyNameTests
{
    [PorFact]
    public void Pool_of_radiance_gives_the_copys_name()
    {
        var name = new PorEncounterData(PorData.Open()).ProgramText(EncounterHost.DuelCopyNameKey);
        Assert.False(string.IsNullOrEmpty(name));
        Assert.True(name!.Length <= 15);
    }

    [CotabFact]
    public void Curse_gives_the_same_name_as_pool_of_radiance()
    {
        var curse = new PorEncounterData(new CotabGameDirectory(CotabData.Dir!)).ProgramText(EncounterHost.DuelCopyNameKey);
        Assert.False(string.IsNullOrEmpty(curse));
        if (PorData.Present)
            Assert.Equal(new PorEncounterData(PorData.Open()).ProgramText(EncounterHost.DuelCopyNameKey), curse);
    }
}
