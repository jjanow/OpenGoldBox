using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

public static partial class VenueScreens
{
    /// <summary>The line on entering Pool of Radiance's vault, ours.</summary>
    internal static string PorVaultGreeting(TradeContext t) =>
        t.PoolHasMoney || t.Treasure.Count > 0
            ? $"THE TEMPLE KEEPS YOUR VAULT. {t.Treasure.Count} ITEM{(t.Treasure.Count == 1 ? "" : "S")}{(t.PoolHasMoney ? " AND MONEY" : "")} INSIDE."
            : "THE TEMPLE KEEPS A VAULT FOR YOU. IT IS EMPTY.";

    /// <summary>Pool of Radiance's vault, ours (<see cref="GoldBox.Data.Module.Por.PorVault"/>): the shell's vault with the same
    /// line as Death Knights' (<see cref="DkkVault"/>), the pool and the treasure list holding the vault.</summary>
    public static void PorVault(TradeContext t) => ShellVault.Run(t.Dialog, VaultVenueOf(t) with
    {
        Enter = () =>
        {
            t.VenueRedrawn();
            ((IShellUi)t.Dialog).Print(PorVaultGreeting(t), true);
            return true;
        },
        Leave = () => ((IShellUi)t.Dialog).Print("", true),
    });
}
