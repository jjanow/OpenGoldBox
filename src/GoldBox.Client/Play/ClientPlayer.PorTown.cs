using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Module.Por;

namespace GoldBox.Client.Play;

// Pool of Radiance's vault in New Phlan's temples, ours (docs/community-issues.md POR-Q2).
public sealed partial class ClientPlayer
{
    /// <summary>The running game's vault, part of its save (<see cref="PorVault"/>); null: not Pool of Radiance.</summary>
    public PorVault? PorVault { get; private set; }

    /// <summary>Pool of Radiance gets its vault and the save's section for it; another game none.</summary>
    public void RegisterPorVault(EclProfile profile)
    {
        if (profile.Name != EclProfiles.Por13Name)
            return;
        PorVault = new PorVault();
        PorVault.Register(Qol);
    }

    /// <summary>The temple's VAULT: the shell's vault on this game's (<see cref="VenueScreens.PorVault"/>) while New Phlan's
    /// script runs; null elsewhere and in the other games.</summary>
    private Action? PorVaultOf(TradeContext t) =>
        PorVault is { } vault && Game()?.Vm.CurrentScript == PorVault.NewPhlan
            ? () =>
            {
                vault.Open(t.Pool, t.Treasure, () => VenueScreens.PorVault(t));
                Log.Add($"vault: {vault.Items.Count} items kept");
            }
            : null;
}
