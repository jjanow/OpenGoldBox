using GoldBox.Core.Shell;

namespace GoldBox.Core.Tests.Support;

/// <summary>
/// The shell's questions (<see cref="IShellUi"/>) answered by delegates, for tests that drive a shell flow with a
/// program's answers. A question without its delegate answers as the player leaving (null, false, nothing).
/// </summary>
public sealed class ScriptShell : IShellUi
{
    public Func<string?, IReadOnlyList<string>, ShellMenuKeys, int?>? OnMenuLine { get; init; }
    public Func<string?, IReadOnlyList<string>, IReadOnlyList<string>, ShellListAnswer?>? OnListPage { get; init; }
    public Func<string, bool>? OnYesNo { get; init; }
    public Func<string, long, long?>? OnAmount { get; init; }
    public Func<string, int?>? OnChooseMember { get; init; }
    public Func<string?, IReadOnlyList<string>, int?>? OnVerticalMenu { get; init; }
    public Func<string, IReadOnlyList<string>, int?>? OnPickPage { get; init; }

    /// <summary>Every text printed, in order.</summary>
    public List<string> Printed { get; } = [];

    public void Print(string text, bool clearFirst) => Printed.Add(text);
    public void WaitKey() { }
    public void Pause(int milliseconds) { }
    public int? MenuLine(string? prompt, IReadOnlyList<string> words) => MenuLine(prompt, words, new ShellMenuKeys());
    public int? MenuLine(string? prompt, IReadOnlyList<string> words, ShellMenuKeys keys) => OnMenuLine?.Invoke(prompt, words, keys);
    public int? VerticalMenu(string? prompt, IReadOnlyList<string> items) => OnVerticalMenu?.Invoke(prompt, items);
    public ShellListAnswer? ListPage(string? prompt, IReadOnlyList<string> rows, IReadOnlyList<string> words) =>
        OnListPage?.Invoke(prompt, rows, words);
    public int? PickPage(string title, IReadOnlyList<string> rows) => OnPickPage is { } pick ? pick(title, rows)
        : VerticalMenu(title, [.. rows, "EXIT"]) is int i && i < rows.Count ? i : null;
    public int? ChooseMember(string prompt) => OnChooseMember?.Invoke(prompt);
    public long? Amount(string prompt, long max) => OnAmount?.Invoke(prompt, max);
    public bool YesNo(string prompt) => OnYesNo?.Invoke(prompt) ?? false;
    public string InputText(string prompt, int maxLength) => "";
    public void TextPage(IReadOnlyList<string> lines) { }
}
