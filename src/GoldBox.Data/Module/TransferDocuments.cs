namespace GoldBox.Data.Module;

/// <summary>
/// <c>transfer.json</c> (docs/module-format.md §14): what a module lets characters bring in. Each entry of
/// <see cref="Accepts"/> names a source format and the steps that turn such a character into one the target plays; a
/// character from a source no entry names is refused. Steps run in order on the canonical document.
/// </summary>
public sealed record TransferDocument
{
    public const string CurrentFormat = "goldbox-transfer/1";
    public string Format { get; init; } = CurrentFormat;
    /// <summary>The target: a game format (<c>cotab-dos</c>) or a module id.</summary>
    public required string Target { get; init; }
    public List<TransferEntry> Accepts { get; init; } = [];

    public static TransferDocument Read(string path)
    {
        var d = ModuleJson.Read<TransferDocument>(path);
        if (d.Format != CurrentFormat)
            throw new FormatException($"{path}: format {d.Format}, expected {CurrentFormat}");
        return d;
    }
}

public sealed record TransferEntry
{
    /// <summary>Source format id (<c>por-dos</c>), or <c>*</c>.</summary>
    public required string From { get; init; }
    /// <summary>Where the rules come from (the program routine they were read from).</summary>
    public string? Source { get; init; }
    public List<TransferStep> Steps { get; init; } = [];
}

/// <summary>
/// One step. <see cref="Op"/> picks what it does; the other fields are its arguments:
/// <list type="bullet">
/// <item><c>capLevel</c>: every class (or <see cref="Class"/>) at most <see cref="Max"/>.</item>
/// <item><c>setMoney</c>: the money kinds in <see cref="Kinds"/> (all when empty) set to <see cref="Value"/>.</item>
/// <item><c>capMoney</c>: the kinds at most <see cref="Max"/>.</item>
/// <item><c>dropItems</c>: every item (or those of <see cref="Types"/>) removed.</item>
/// <item><c>clearEffects</c>: every effect removed.</item>
/// <item><c>setStatus</c>: status := <see cref="Status"/>.</item>
/// <item><c>healFull</c>: current HP := max HP.</item>
/// <item><c>mapSpells</c>: spell ids through <see cref="Map"/> into table <see cref="Table"/>; ids not mapped are dropped.</item>
/// <item><c>encode</c>: the document written by the codec <see cref="Codec"/> and read back (the target's record).</item>
/// <item><c>cotabPorImport</c>: Curse's own import of a PoR character (needs the player's Curse program), with the
/// original bugs in <see cref="Fixes"/> fixed.</item>
/// </list>
/// </summary>
public sealed record TransferStep
{
    public required string Op { get; init; }
    public string? Class { get; init; }
    public int? Max { get; init; }
    public int? Value { get; init; }
    public List<string> Kinds { get; init; } = [];
    public List<int> Types { get; init; } = [];
    public string? Status { get; init; }
    public string? Table { get; init; }
    public Dictionary<string, int>? Map { get; init; }
    public string? Codec { get; init; }
    /// <summary>Original bugs the step fixes (ids in docs/re/original-bugs.md); empty = as the program.</summary>
    public List<string> Fixes { get; init; } = [];
    /// <summary>What the step stands for, shown in the preview.</summary>
    public string? Note { get; init; }
}
