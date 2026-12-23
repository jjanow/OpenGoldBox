namespace GoldBox.Data.Module.Patches;

/// <summary>What a <see cref="ScriptPatch"/> edits: a script by VM address, or a map by offset in its GEO block (header included).</summary>
public enum PatchTarget
{
    Script,
    Map,
}

/// <summary>
/// One edit: at <paramref name="At"/> the bytes <paramref name="Old"/> become <paramref name="New"/> (hex). Same length,
/// or an <paramref name="Old"/> that only names the first bytes of a longer stretch the edit takes over (a text, which we
/// don't copy here): then <paramref name="OldHash"/> is the start of the whole stretch's SHA-256.
/// An empty <paramref name="Old"/> puts code of ours behind the script's last byte, where the program's area holds zeros.
/// </summary>
public readonly record struct PatchEdit(int At, string Old, string New, string? OldHash = null)
{
    public byte[] OldBytes => Old.Length == 0 ? new byte[NewBytes.Length] : Bytes(Old);

    public byte[] NewBytes => Bytes(New);

    /// <summary>The edit adds code behind the script.</summary>
    public bool Adds => Old.Length == 0;

    private static byte[] Bytes(string hex) => Convert.FromHexString(hex.Replace(" ", "", StringComparison.Ordinal));
}

/// <summary>
/// A small repair of a fault in a game's own script or map (docs/module-format.md "Script patches"). The edits go
/// together: all of them when every old byte matches, else none.
/// </summary>
public sealed record ScriptPatch
{
    /// <summary>A short name of ours, unique over the table.</summary>
    public required string Id { get; init; }

    /// <summary>The game (<see cref="Games.GameProfile.Id"/>).</summary>
    public required string Game { get; init; }

    /// <summary>The releases with the fault (<see cref="Games.GameProfile.KnownReleases"/>).</summary>
    public required IReadOnlyList<string> Releases { get; init; }

    public PatchTarget Target { get; init; } = PatchTarget.Script;

    /// <summary>The script's or map's id.</summary>
    public required int Block { get; init; }

    /// <summary>The fault and its repair in one line, for the import report.</summary>
    public required string Reason { get; init; }

    public required IReadOnlyList<PatchEdit> Edits { get; init; }
}

public enum PatchState
{
    /// <summary>Every old byte is there: the patch applies.</summary>
    Applied,
    /// <summary>The new bytes are there already.</summary>
    AlreadyThere,
    /// <summary>The bytes are neither: another release, or a script someone changed.</summary>
    OtherBytes,
    /// <summary>The module has no such script or map.</summary>
    Missing,
}

/// <summary>A patch and what became of it in one module.</summary>
public sealed record PatchResult(ScriptPatch Patch, PatchState State);
