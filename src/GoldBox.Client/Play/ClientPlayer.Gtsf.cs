using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

// Gateway to the Savage Frontier on the Client (docs/re/gtsf-town.md).
public sealed partial class ClientPlayer
{
    /// <summary>The page of Gateway's ending on the screen, or null.</summary>
    public GtsfEndPage? GtsfEnd { get; private set; }

    /// <summary>Gateway's texts by catalogue key (its module's <c>text/en.json</c>).</summary>
    public IReadOnlyDictionary<string, string>? GtsfTexts { get; set; }

    /// <summary>PROGRAM 8: Gateway's ending (<see cref="GtsfEnding"/>), a key after each page; then the script goes on.</summary>
    private void GtsfEndPages()
    {
        try
        {
            foreach (var page in GtsfEnding.Pages)
            {
                GtsfEnd = page;
                runner.Ask(new KeyRequest { PagePrompt = true });
            }
        }
        finally
        {
            GtsfEnd = null;
            Text.Clear();
        }
    }

    /// <summary>
    /// Gateway's vault (COMBAT with $4CFC = 1, <c>tpov_0044:0076</c>): the pool and the treasure list loaded from the running
    /// game's vault, the shell's vault (<see cref="VenueScreens.DkkVault"/>), then what is left kept in the game, which a save
    /// writes. The pool is emptied after: the program leaves the vault's money in it, which every other screen clears on entry.
    /// </summary>
    public bool GtsfVault(EncounterState state)
    {
        if (Trade(state) is not { } t || Game() is not { } game)
            return false;
        var (money, items) = GoldBox.Data.Module.Gtsf.GtsfVault.Read(game.GtsfVaultFile);
        Array.Clear(t.Pool);
        Array.Copy(money, t.Pool, Math.Min(money.Length, t.Pool.Length));
        t.Treasure.Clear();
        t.Treasure.AddRange(items);
        OtherLayout();
        Interface = Venue.Shop;
        VenueDrawn();
        try
        {
            VenueScreens.DkkVault(t);
        }
        finally
        {
            Interface = null;
            VenuePictureOver = false;
            ViewOverlay = null;
            // on every way out, an interrupted one too: what was moved is then in the party or in the vault, never in both
            game.GtsfVaultFile = GoldBox.Data.Module.Gtsf.GtsfVault.Write(t.Pool, t.Treasure);
            Log.Add($"vault: {t.Treasure.Count} items kept");
            Array.Clear(t.Pool);
            t.Treasure.Clear();
        }
        return true;
    }
}
