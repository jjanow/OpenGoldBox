using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

// Secret of the Silver Blades: the camp, the shop, the temple, the treasure page, the vault and the training hall on the
// Client (docs/re/sotsb-town.md).
public sealed partial class ClientPlayer
{
    /// <summary>SotSB's camp-care answers: Alter > Level on the game's own level word $4CF4 (<c>tpov_00e1:1db0</c>);
    /// SPELL SETS as on the other games (s160: it was left off here, so seTs never showed); no CAMP FIX (SotSB's Fix is its own camp entry).</summary>
    private CampCareOptions SotsbCampCare() => new()
    {
        SpellSets = CampCare.SpellSets,
        Sets = CampCare.Sets,
        Level = () => Game() is { } g ? g.SotsbLevel : null,
        SetLevel = l =>
        {
            if (Game() is { } g)
                g.SotsbLevel = l;
        },
    };

    /// <summary>CoK's camp-care answers: Alter > Level on its level word $4CF4 (<c>tpov_009a:2272</c>,
    /// <see cref="GoldBox.Data.Por.PorGame.CokLevel"/>), which its LOADMON reads; the rest as on the other games.</summary>
    private CampCareOptions CokCampCare() => new()
    {
        SpellSets = CampCare.SpellSets,
        Sets = CampCare.Sets,
        Level = () => Game() is { } g ? g.CokLevel : null,
        SetLevel = l =>
        {
            if (Game() is { } g)
                g.CokLevel = l;
        },
    };

    /// <summary>
    /// SotSB's vault (COMBAT with $4CFC = 1, <c>tpov_0066:0060</c>): the pool and the treasure list loaded from
    /// <c>vault.dat</c> in the save folder (none: an empty vault, the pool cleared), the vault's menu
    /// (<see cref="VenueScreens.SotsbVault"/>), then the file written back with what is left. The program's disk-room
    /// test and its "insert another disk" message are machine artifacts and not copied; a write that fails is logged.
    /// </summary>
    public void SotsbVault(EncounterState state)
    {
        string? path = SaveFolder is { } f ? Path.Combine(f, GoldBox.Data.Module.Sotsb.SotsbVault.FileName) : null;
        if (Trade(state) is not { } t)
            return;
        // The Amiga port enters the vault from its area loop (h0:1f51e: ECL $4CFC, its word 0x99F8 = 1) with word 255
        // first (h0:1f564), then the vault h0:3d8aa: a playing track stops.
        CotabAmigaCommand?.Invoke(255);
        byte[]? bytes = null;
        try
        {
            if (path is not null && File.Exists(path))
                bytes = File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Add($"vault: {path} not read: {e.Message}");
        }
        var (pool, items) = GoldBox.Data.Module.Sotsb.SotsbVault.Read(bytes);
        Array.Copy(pool, t.Pool, Math.Min(pool.Length, t.Pool.Length));
        t.Treasure.Clear();
        t.Treasure.AddRange(items);
        OtherLayout();
        // DS:67E7 = 8: the interface redraw tpov_0151:3031 draws the loaded PIC set's first frame at (3, 3), the party
        // list and the position line, as the shop's mode 1 (DOSBox-X s156: the keeper's picture and "7,9 N 00:01" under
        // the vault's menu), not the loot's PIC 0x3C.
        Interface = Venue.Shop;
        VenueDrawn();
        try
        {
            VenueScreens.SotsbVault(t);
        }
        finally
        {
            Interface = null;
            VenuePictureOver = false;
            ViewOverlay = null;
        }
        if (path is null)
        {
            Log.Add("vault: no save folder; the vault is not kept");
            t.Treasure.Clear();
            return;
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, GoldBox.Data.Module.Sotsb.SotsbVault.Write(t.Pool, t.Treasure));
            Log.Add($"vault: {t.Treasure.Count} items kept in {path}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Log.Add($"vault: {path} not written: {e.Message}");
        }
        t.Treasure.Clear(); // the list freed (DS:87C8 := 0); the pool stays as the program leaves DS:87AC
    }
}
