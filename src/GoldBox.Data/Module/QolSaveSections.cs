using System.Text.Json.Nodes;

namespace GoldBox.Data.Module;

/// <summary>
/// The QoL state an engine save carries beside the original game's (docs/module-format.md section 15,
/// <see cref="EngineSaveDocument.Qol"/>): one JSON section per feature (the automap's squares and notes, stored spell
/// sets, save notes…), keyed by the feature's name. Each feature registers how to write and read its section; a game
/// Save attaches every section (<see cref="Attach"/>) and a Load hands each feature its section back
/// (<see cref="Restore"/>, null when the save has none: an older save, or one converted from an original file).
/// The original formats never see these sections: exporting to the DOS game's own files drops them.
/// </summary>
public sealed class QolSaveSections
{
    private readonly SortedDictionary<string, (Func<JsonNode?> Write, Action<JsonNode?> Read, Action? Reset, Action<string, string>? Renamed)> _sections = new(StringComparer.Ordinal);

    /// <summary>
    /// Registers (or replaces) the section <paramref name="key"/> (lower-case, e.g. <c>"automap"</c>):
    /// <paramref name="write"/> gives its JSON at a Save (null = nothing to keep), <paramref name="read"/> takes it at a Load.
    /// <paramref name="reset"/> runs for a game with no save behind it (<see cref="Reset"/>); null = <paramref name="read"/>
    /// with null, as a save without the section (a feature whose state is a setting the player chose, such as the
    /// difficulty level, passes a reset that keeps it).
    /// </summary>
    /// <param name="renamed">What a feature that keeps something by member name does when a member gets another
    /// (<see cref="MemberRenamed"/>: old, new).</param>
    public void Register(string key, Func<JsonNode?> write, Action<JsonNode?> read, Action? reset = null,
        Action<string, string>? renamed = null) =>
        _sections[key] = (write, read, reset, renamed);

    /// <summary>A member's name changed (<see cref="GoldBox.Core.Shell.ShellRename"/>): what is kept by name follows.</summary>
    public void MemberRenamed(string old, string now)
    {
        foreach (var (_, s) in _sections)
            s.Renamed?.Invoke(old, now);
    }

    public IEnumerable<string> Keys => _sections.Keys;

    /// <summary>The save with every registered section written into <see cref="EngineSaveDocument.Qol"/>; sections
    /// of the save that no feature registered (another build's) are kept.</summary>
    public EngineSaveDocument Attach(EngineSaveDocument save)
    {
        var qol = save.Qol is null ? new SortedDictionary<string, JsonNode?>(StringComparer.Ordinal)
            : new SortedDictionary<string, JsonNode?>(save.Qol.ToDictionary(p => p.Key, p => p.Value?.DeepClone()), StringComparer.Ordinal);
        foreach (var (key, s) in _sections)
        {
            if (s.Write() is { } node)
                qol[key] = node;
            else
                qol.Remove(key);
        }
        return save with { Qol = qol.Count == 0 ? null : qol };
    }

    /// <summary>A game with no save behind it (a new game, an area jump): every registered feature gets null, as from a
    /// save without its section, so nothing of the session's earlier game carries over.</summary>
    public void Reset()
    {
        foreach (var (_, s) in _sections)
        {
            if (s.Reset is { } reset)
                reset();
            else
                s.Read(null);
        }
    }

    /// <summary>Runs on a new game only (after <see cref="Reset"/>), never on a load or an area jump: what a new game
    /// sets that a load keeps (the Client's difficulty choice goes back to the module's <c>difficulty.default</c>).</summary>
    public Action? NewGameStarted { get; set; }

    /// <summary>A new game (the party menu's Begin on a new game, Curse's and SotSB's start): <see cref="Reset"/>, then
    /// <see cref="NewGameStarted"/>.</summary>
    public void NewGame()
    {
        Reset();
        NewGameStarted?.Invoke();
    }

    /// <summary>Hands each registered feature its section of <paramref name="save"/> (null where the save has none).</summary>
    public void Restore(EngineSaveDocument save)
    {
        foreach (var (key, s) in _sections)
            s.Read(save.Qol is { } q && q.TryGetValue(key, out var node) ? node?.DeepClone() : null);
    }
}
