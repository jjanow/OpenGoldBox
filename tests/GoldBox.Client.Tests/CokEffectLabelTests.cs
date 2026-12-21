using GoldBox.Client.Play;
using GoldBox.Data.Module;

namespace GoldBox.Client.Tests;

public class CokEffectLabelTests
{
    [Fact]
    public void Coks_effect_labels_follow_the_curse_routine_each_id_runs()
    {
        SpellEntry S(int id, int effect, int offensive = 0) => new() { Id = id, Effect = effect, Offensive = offensive };
        var names = Enumerable.Repeat("", 100).ToList();
        names[0] = "Bless";
        names[40] = "Made Up Spell";
        names[78] = "Faerie Fire";
        var t = EffectLabels.CokTable([S(1, 1), S(41, 116, 1), S(79, 7, 1)], names);
        Assert.Equal("BLESSED", t[1].Name);
        Assert.Equal("MAGIC SV +CON", t[94].Name);                // CoK 94 runs Curse's 97 (the dwarves' and kender's)
        Assert.Equal("SLEEP/CHARM 30", t[18].Name);               // CoK 18 runs Curse's 124 (the half-elf's)
        Assert.Equal(("WEAPON BLOW", EffectKind.Neutral), (t[7].Name, t[7].Kind)); // s223: the kender's, not FAERIE FIRE
        Assert.Equal("POISON ATTACK", t[64].Name);                // CoK 64 runs Curse's 65
        Assert.Equal(("SPELL TURNING", EffectKind.Good), (t[71].Name, t[71].Kind)); // new in CoK, labelled by section 2
        Assert.Equal(("MADE UP SPELL", EffectKind.Bad), (t[116].Name, t[116].Kind)); // a new routine: the spell's name
        Assert.All(t.Values, v => Assert.True(v.Name.Length <= 14, v.Name));
    }
}
