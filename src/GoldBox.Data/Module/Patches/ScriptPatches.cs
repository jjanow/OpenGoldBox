using GoldBox.Data.Module.Por;

namespace GoldBox.Data.Module.Patches;

/// <summary>
/// The table of script and map repairs for every game, and how they are applied. A module keeps the game's own bytes;
/// <see cref="GameModule"/> hands the engine the repaired copy each time it loads a script or map. So the round trip
/// compares originals, a module imported by an older build is repaired too, and content hashes (which saves name) stay.
/// A save that holds its script's bytes (Pool of Radiance, Curse) is repaired as it loads. A game folder read directly
/// (<see cref="Games.IGameContent"/> without a module: the trace replays) is never patched.
/// </summary>
public static partial class ScriptPatches
{
    public static IReadOnlyList<ScriptPatch> All { get; } = [.. Dqk, .. Por, .. Pod, .. Cok, .. Gtsf];

    private static PatchEdit At(int address, string old, string bytes, string? oldHash = null) => new(address, old, bytes, oldHash);

    public static IEnumerable<ScriptPatch> For(string game, PatchTarget target, int block) =>
        All.Where(p => p.Game == game && p.Target == target && p.Block == block);

    /// <summary>
    /// The state of <paramref name="patch"/> in <paramref name="data"/>, whose first byte is at <paramref name="origin"/>.
    /// Bytes past the end count as zeros. In <paramref name="savedArea"/>, a save's copy of the area, the room behind the
    /// script may hold the end of a longer script that was there before, so it isn't asked to be empty.
    /// </summary>
    public static PatchState Check(ScriptPatch patch, ReadOnlySpan<byte> data, int origin, bool savedArea = false)
    {
        bool old = true, done = true;
        foreach (var e in patch.Edits)
        {
            old &= e.Adds
                ? patch.Target == PatchTarget.Script && (savedArea || Same(data, e.At - origin, e.OldBytes))
                : Same(data, e.At - origin, e.OldBytes) && (e.OldHash is null || Hash(data, e.At - origin, e.NewBytes.Length) == e.OldHash);
            done &= Same(data, e.At - origin, e.NewBytes);
        }
        return done ? PatchState.AlreadyThere : old ? PatchState.Applied : PatchState.OtherBytes;
    }

    /// <summary>The first 8 hex digits of a stretch's SHA-256, or "" when it isn't all there.</summary>
    private static string Hash(ReadOnlySpan<byte> data, int at, int length) =>
        at < 0 || at + length > data.Length ? "" : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data.Slice(at, length)))[..8];

    private static bool Same(ReadOnlySpan<byte> data, int at, byte[] want)
    {
        if (at < 0)
            return false;
        for (int i = 0; i < want.Length; i++)
            if ((at + i < data.Length ? data[at + i] : 0) != want[i])
                return false;
        return true;
    }

    /// <summary>
    /// <paramref name="block"/> with the patches that fit, or the same array when none does. <paramref name="head"/> is
    /// the bytes before the one at <paramref name="origin"/> (a script block's prefix).
    /// </summary>
    public static byte[] Apply(IEnumerable<ScriptPatch> patches, byte[] block, int head, int origin, int areaSize)
    {
        var result = block;
        foreach (var p in patches)
        {
            if (Check(p, result.AsSpan(head), origin) != PatchState.Applied)
                continue;
            int end = p.Edits.Max(e => e.At - origin + e.NewBytes.Length);
            if (end > areaSize)
                throw new InvalidOperationException($"script patch {p.Id} runs past the {areaSize}-byte area");
            if (ReferenceEquals(result, block))
                result = [.. block];
            if (result.Length < head + end)
                Array.Resize(ref result, head + end);
            foreach (var e in p.Edits)
                e.NewBytes.CopyTo(result, head + e.At - origin);
        }
        return result;
    }

    /// <summary>Repairs a script area in place (a save's own copy of its script).</summary>
    public static void ApplyToArea(IEnumerable<ScriptPatch> patches, Span<byte> area, int origin)
    {
        foreach (var p in patches)
            if (Check(p, area, origin, savedArea: true) == PatchState.Applied)
                foreach (var e in p.Edits)
                    e.NewBytes.CopyTo(area[(e.At - origin)..]);
    }

    /// <summary>What becomes of every patch of the module's game.</summary>
    public static List<PatchResult> Results(GameModule module)
    {
        var results = new List<PatchResult>();
        foreach (var p in All.Where(p => p.Game == module.Game.Id))
        {
            byte[]? data = p.Target == PatchTarget.Map
                ? module.OriginalMapDocument(p.Block) is { } m ? PorModuleCodec.GeoBlock(m) : null
                : module.ScriptDisk(p.Block) is { } disk && module.OriginalBlock(disk, p.Block) is { } b ? b[module.VmProfile.ScriptPrefix..] : null;
            results.Add(new PatchResult(p, data is null ? PatchState.Missing
                : Check(p, data, p.Target == PatchTarget.Map ? 0 : module.VmProfile.ScriptBase)));
        }
        return results;
    }

    /// <summary>
    /// Puts the patches' results into an import's report: a line for each that applies, and one for each that should fit
    /// this release (or a release not known) and doesn't. Repairs of another release's faults are only counted.
    /// </summary>
    public static void Report(PorImportReport report, string moduleDir, string? release)
    {
        var results = Results(GameModule.OpenContent(moduleDir));
        report.Patches.AddRange(results);
        int others = 0;
        foreach (var (p, state) in results)
        {
            string what = $"{(p.Target == PatchTarget.Map ? "map" : "script")} {p.Block}: {p.Reason} ({p.Id})";
            if (state == PatchState.Applied)
                report.Notes.Add($"repaired in play, {what}");
            else if (state == PatchState.AlreadyThere)
                continue;
            else if (release is not null && !p.Releases.Contains(release))
                others++;
            else
                report.Notes.Add($"NOT repaired, {what}: {(state == PatchState.Missing ? "the module has no such block" : "its bytes are not the ones the repair knows")}");
        }
        if (others > 0)
            report.Notes.Add($"{others} repairs are for other releases of the game and are not needed");
    }
}
