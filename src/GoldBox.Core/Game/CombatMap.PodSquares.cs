using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// PoD's downed and place routines on the map (docs/re/pod-combat.md "Hosting"): on a PoD map <see cref="Downed"/> runs
/// PoD <c>tpov_0135:0f14</c> and <see cref="TryPlace"/> PoD <c>tpov_0135:122b</c> (<see cref="PodCombatSquares"/>)
/// instead of SotSB's <c>tpov_018b</c> routines, whose body square types (0x1C / 0x1E) PoD reads as Cloudkill.
/// </summary>
public sealed partial class CombatMap
{
    private PodCombatSquares? _podSquares;

    /// <summary>PoD's square routines on this map (records from <see cref="State"/>; the downed sound root:5a00(DS:3DF4)
    /// through the fight's sound).</summary>
    public PodCombatSquares PodSquares =>
        _podSquares ??= new PodCombatSquares(this, c => (State ??= new FightState()).Record(c),
            () => State?.Sound.PodEffect(Sound.PodSoundWords.Downed));

    /// <summary>PoD <c>tpov_0135:0f14</c> for <see cref="Downed"/> (the shared sound bracket stays the caller's).</summary>
    private void DownedPod(EclCharacter c, FightState fight)
    {
        State ??= fight;
        PodSquares.Down(c);
    }

    /// <summary>PoD <c>tpov_0135:122b</c>(moving, y, x, creature) for <see cref="TryPlace"/>.</summary>
    private bool TryPlacePod(EclCharacter c, int x, int y, bool moving, FightState fight)
    {
        State ??= fight;
        return PodSquares.Place(moving, (byte)y, (byte)x, c);
    }
}
