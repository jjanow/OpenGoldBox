using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Core.Shell;

/// <summary>What Modify takes from a game: its rules on the record. The fields are the character page's
/// (<see cref="ShellSheetPage"/>: the abilities 0..5, <see cref="ShellSheetPage.HpField"/>,
/// <see cref="ShellSheetPage.NameField"/>).</summary>
public sealed record ModifyRules
{
    /// <summary>The field the cursor is on.</summary>
    public required Func<int> Field { get; init; }

    /// <summary>One key: the next or previous field, the value up or down, Keep, Exit (the old values back). True when
    /// Modify is over.</summary>
    public required Func<ModifyKey, bool> Press { get; init; }

    /// <summary>The character page as it stands.</summary>
    public required Func<ShellSheet> Sheet { get; init; }

    /// <summary>Sets the name (the games whose Modify has a name field), or null.</summary>
    public Action<string>? SetName { get; init; }
}

/// <summary>Modify's page: the character page with one field lit, and the words under it.</summary>
public sealed record ShellModifyPage(EclCharacter Character, ShellSheet Sheet, int Field)
{
    /// <summary>The word to light (the page has just opened, or its words have changed), or null: as it was.</summary>
    public int? Lit { get; init; }

    /// <summary>The cursor is on the name.</summary>
    public bool OnName => Field == ShellSheetPage.NameField;

    /// <summary>The bottom row's words: RAISE LOWER KEEP EXIT, on the name RENAME KEEP EXIT.</summary>
    public IReadOnlyList<string> Words => OnName ? ["RENAME", "KEEP", "EXIT"] : ["RAISE", "LOWER", "KEEP", "EXIT"];

    /// <summary>The answer of a word.</summary>
    public ShellModifyAnswer Answer(int word) => (OnName ? word + 1 : word) switch
    {
        0 => new(ModifyKey.Right),
        1 => OnName ? new(ModifyKey.Other, Rename: true) : new(ModifyKey.Left),
        2 => new(ModifyKey.Keep),
        _ => new(ModifyKey.Exit),
    };
}

/// <summary>An answer on Modify's page: a key, another field to move to (a click), or the name to type.</summary>
public readonly record struct ShellModifyAnswer(ModifyKey Key, int? Field = null, bool Rename = false);

/// <summary>
/// The shell's MODIFY (backlog step 18b): one screen for every game, each game's routine as its rules
/// (<see cref="CharacterModify"/>, Curse's <c>CotabModify</c>, <see cref="SotsbModify"/>, <see cref="PodModify"/>). Up and
/// Down move the field, Left and Right lower and raise it, RENAME asks the whole name on the bottom row.
/// </summary>
public static class ShellModify
{
    public const string NamePrompt = "CHARACTER NAME: ";

    public static void Run(IShellUi ui, EclCharacter c, ModifyRules rules)
    {
        bool? onName = null;
        while (true)
        {
            int field = rules.Field();
            var page = new ShellModifyPage(c, rules.Sheet(), field);
            var a = ui.ModifyPage(page with { Lit = page.OnName == onName ? null : 0 });
            onName = page.OnName;
            if (a.Rename)
            {
                if (field == ShellSheetPage.NameField && rules.SetName is { } set
                    && ui.InputText(NamePrompt, EclCharacter.MaxNameLength) is { Length: > 0 } name)
                    set(name);
                continue;
            }
            if (a.Field is { } want)
            {
                // a click on another field: Down until the cursor is there
                for (int n = 0; rules.Field() != want && n < 8; n++)
                    rules.Press(ModifyKey.Down);
                continue;
            }
            // Left and Right are not the name's
            if (field == ShellSheetPage.NameField && a.Key is ModifyKey.Left or ModifyKey.Right)
                continue;
            if (a.Key != ModifyKey.Other && rules.Press(a.Key))
                return;
        }
    }
}
