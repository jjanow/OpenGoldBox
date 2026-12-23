namespace GoldBox.Core.Game;

/// <summary>
/// Where the level and thief tables that <see cref="PodRecalc"/> and <see cref="PodTraining"/> read lie in the data segment: Pools of Darkness'
/// (docs/re/pod-program-tables.md section 4) or The Dark Queen of Krynn's (docs/re/dqk-program-tables.md section 1). The spell table (16 bytes an id at
/// <see cref="PodRecalc.Spells"/>) and ITEMS (<see cref="PodRecalc.ItemTable"/>) are at Pools' places in both: the Dark Queen segment the engine
/// rebuilds (GoldBox.Data's <c>DqkRules</c>) puts them there, the spells in Pools' form.
/// </summary>
/// <param name="Thac0">22 x class + level.</param>
/// <param name="ClassItemBits">The item usability bit of class 0..6.</param>
/// <param name="ClassBits">The training hall's class bits.</param>
/// <param name="NameLevels">Per class the level from which the hit dice stop.</param>
/// <param name="ThiefBase">8 x level + skill (1..8).</param>
/// <param name="ThiefRace">8 x race + skill.</param>
/// <param name="ThiefDex">5 x Dexterity + skill.</param>
/// <param name="ConHp">The Constitution hit-point bonus, by Constitution.</param>
/// <param name="RaceLimits">7 x race + class.</param>
/// <param name="Saves"><paramref name="SaveStride"/> x class + 5 x level + save.</param>
public sealed record PodTables(int Thac0, int ClassItemBits, int ClassBits, int NameLevels, int HpDiceCount, int HpDiceSides, int ThiefBase,
    int ThiefRace, int ThiefDex, int ConHp, int RaceLimits, int Saves, int SaveStride)
{
    public static PodTables Pod { get; } = new(PodRecalc.Thac0, PodRecalc.ClassItemBits, PodTraining.ClassBits, PodTraining.NameLevels,
        PodTraining.HpDiceCount, PodTraining.HpDiceSides, PodRecalc.ThiefBase, PodRecalc.ThiefRace, PodRecalc.ThiefDex, PodTraining.ConHp,
        PodTraining.RaceLimits, PodRecalc.Saves, 0x69);

    /// <summary>v1.1. The program is written in C, so the thief tables start at level 1, skill 1 and Dexterity 9: the bases here are Pools' way, one row and
    /// one cell before.</summary>
    public static PodTables Dqk { get; } = new(0x6359, 0x63F3, 0x63FA, 0x640A, 0x6411, 0x6418, 0x6425 - 9, 0x64B5 - 1, 0x64ED - 5 * 9 - 1, 0x082D,
        0x17DC, 0x13CC, 0x6E);
}
