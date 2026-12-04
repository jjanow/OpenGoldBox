using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>
/// Curse's spell questions the Client answers for the player (<see cref="FightSpells.CotabMenu"/>), on the usual menu
/// line (<see cref="ChoiceRequest"/>: keys, mouse and pad alike).
/// </summary>
internal static class CotabSpellMenus
{
    /// <summary>
    /// Fire Shield's letter menus (<c>tpov_00c2:4c42</c> → <c>tpov_0104:03d8</c>). Question 0, the flame: its words
    /// (Hot, Cold) answer H / C; Cancel answers no letter, so the second menu follows as for any other key. Question 1,
    /// give up the spell: Yes answers Y (no shield), No or Cancel N (the first menu again).
    /// <paramref name="choose"/> shows (prompt, words, cancel index) and returns the index picked.
    /// </summary>
    public static char FireShield(int question, CombatText t, Func<string, IReadOnlyList<string>, int, int> choose)
    {
        if (question == 0)
        {
            var words = Words(t, EffectTexts.CotabHotCold, ["HOT", "COLD"]);
            int i = choose(t.Effect(EffectTexts.CotabFlameType).TrimEnd(), words, words.Count);
            return i switch { 0 => 'H', 1 => 'C', _ => '\0' };
        }
        var yn = Words(t, EffectTexts.CotabAbortYesNo, ["YES", "NO"]);
        return choose(t.Effect(EffectTexts.CotabAbortSpell).TrimEnd(), yn, 1) == 0 ? 'Y' : 'N';
    }

    private static IReadOnlyList<string> Words(CombatText t, string key, string[] fallback)
    {
        var w = t.Effect(key).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return w.Length >= 2 ? w : fallback;
    }
}
