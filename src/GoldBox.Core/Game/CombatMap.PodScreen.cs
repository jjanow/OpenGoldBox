using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// PoD's downed and place routines on the map (docs/re/pod-combat.md "Hosting"): on a PoD map <see cref="Downed"/> runs
/// PoD <c>tpov_0135:0f14</c> and <see cref="TryPlace"/> PoD <c>tpov_0135:122b</c> (lane D3's <see cref="PodCombatScreen"/>)
/// instead of SotSB's <c>tpov_018b</c> routines, whose body square types (0x1C / 0x1E) PoD reads as Cloudkill.
/// </summary>
public sealed partial class CombatMap
{
    /// <summary>The drawing calls of PoD's view (the Client's); null: none (headless).</summary>
    public IPodScreenHost? PodScreenHost { get; set; }

    private PodCombatScreen? _podScreen;

    /// <summary>PoD's view routines on this map (records from <see cref="State"/>).</summary>
    public PodCombatScreen PodScreen =>
        _podScreen ??= new PodCombatScreen(this, c => (State ??= new FightState()).Record(c), new HostOrNone(this));

    /// <summary>Forwards to <see cref="PodScreenHost"/> as it is when called (the Client sets it after the kit).</summary>
    private sealed class HostOrNone(CombatMap m) : IPodScreenHost
    {
        public void Blit(int picture, byte mode, byte index, int row3, int col3) => m.PodScreenHost?.Blit(picture, mode, index, row3, col3);
        public void BlitOver(int picture, byte mode, byte index, int row3, int col3) => m.PodScreenHost?.BlitOver(picture, mode, index, row3, col3);
        public void Icon(byte icon, byte mode, byte facing, byte row, byte col) => m.PodScreenHost?.Icon(icon, mode, facing, row, col);
        public void Flush() => m.PodScreenHost?.Flush();
        public void Delay(int n) => m.PodScreenHost?.Delay(n);
        public void DownedSound()
        {
            m.State?.Sound.PodEffect(Sound.PodSoundWords.Downed); // root:5a00(DS:3DF4)
            m.PodScreenHost?.DownedSound();
        }
        public void SoundEnd() => m.PodScreenHost?.SoundEnd();
    }

    /// <summary>PoD <c>tpov_0135:0f14</c> for <see cref="Downed"/> (the shared sound bracket stays the caller's).</summary>
    private void DownedPod(EclCharacter c, FightState fight)
    {
        State ??= fight;
        PodScreen.Down(c);
    }

    /// <summary>PoD <c>tpov_0135:122b</c>(moving, y, x, creature) for <see cref="TryPlace"/>.</summary>
    private bool TryPlacePod(EclCharacter c, int x, int y, bool moving, FightState fight)
    {
        State ??= fight;
        return PodScreen.Place(moving, (byte)y, (byte)x, c);
    }
}
