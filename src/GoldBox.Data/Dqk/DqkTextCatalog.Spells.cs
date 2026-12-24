using GoldBox.Core.Game;

namespace GoldBox.Data.Dqk;

// The lines of the spell routines, named by their place in the data segment (FightSpells.DqkSpellLines and its neighbours).
public static partial class DqkTextCatalog
{
    private static void ReadSpellLines(byte[] exe, DqkRelease release, Dictionary<string, string> texts)
    {
        foreach (var place in FightSpells.DqkSpellLines.Values.Concat(FightSpells.DqkLines.Values).Concat(FightSpells.DqkOwnLines)
            .SelectMany(p => p.Split('+')).Distinct())
        {
            string text = LineAt(exe, release, Convert.ToInt32(place, 16));
            int hole = text.IndexOf("%s", StringComparison.Ordinal); // "is %s": the name is the next piece of the key
            texts[PodEffectTexts.Key("dqk:" + place)] = hole < 0 ? text : text[..hole];
        }
    }
}
