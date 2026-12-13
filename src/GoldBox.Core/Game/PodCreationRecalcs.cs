using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// The rules PoD's Create (<see cref="PodCharacterCreation"/>, PoD <c>tpov_0075:06df</c>) calls, on the recalculations
/// (<see cref="PodRecalc"/>): the thief skills PoD <c>tpov_0102:0970</c>, the saves <c>tpov_0102:0738</c>, the cleric
/// slots <c>tpov_0102:0594</c>, the class recalculation <c>tpov_0102:02f5</c> (inside Train) and, after the starting
/// items PoD <c>tpov_0075:5478</c>, the stat recalculation <c>tpov_00ec:0ebf</c> (a new character: party modifier 0,
/// the start menu's). The effect add PoD <c>tpov_00e2:13e5(record, id, 0, 0xFF, 0)</c> appends <c>[id, 0, 0, 0xFF, 0]</c>
/// (the node layout of the Constitution recount's add). The page <c>tpov_00aa:0041</c> and the ability line
/// <c>:0ae5</c> are the front end's (<see cref="Page"/>, <see cref="Rolled"/>).
/// </summary>
public sealed class PodCreationRecalcs(PodRecalc recalc) : IPodCreationRules
{
    /// <summary>The front end's page (PoD tpov_00aa:0041); null: nothing drawn.</summary>
    public Action<EclCharacter>? Page { get; init; }

    /// <summary>The front end's ability line (PoD tpov_00aa:0ae5); null: nothing drawn.</summary>
    public Action<EclCharacter, int>? Rolled { get; init; }

    public void AddEffect(EclCharacter c, byte id) => c.Effects.Add([id, 0, 0, 0xFF, 0, 0, 0, 0, 0]);
    public void ThiefSkills(EclCharacter c) => recalc.ThiefSkills(c);
    public void Saves(EclCharacter c) => recalc.SavesOf(c);
    public void ClericSlots(EclCharacter c) => recalc.ClericSlotsOf(c);
    public void ClassRecalc(EclCharacter c) => recalc.Class(c);
    void IPodCreationRules.Page(EclCharacter c) => Page?.Invoke(c);
    public void AbilityRolled(EclCharacter c, int ability) => Rolled?.Invoke(c, ability);
    public void ItemsGiven(EclCharacter c) => recalc.Stat(c, 0);
}
