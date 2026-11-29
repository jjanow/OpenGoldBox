using GoldBox.Data.Module;

namespace GoldBox.Characters;

/// <summary>A transfer's outcome: the character as the target receives it and each change, in words, for the preview.</summary>
public sealed record TransferResult(CharacterDocument Character, List<string> Changes);

/// <summary>
/// Moves a character between games by the target's transfer rules (docs/character-format.md "Transfer";
/// docs/module-format.md <c>transfer.json</c>). The rules of the original chains are data the target ships, read from
/// the sequel's own import routine; the manager shows every change before it is stored.
/// </summary>
public static class Transfers
{
    /// <summary>The transfer sets built in, by target id.</summary>
    public static IReadOnlyDictionary<string, Func<TransferDocument>> BuiltIn { get; } =
        new Dictionary<string, Func<TransferDocument>> { [CotabCharacterCodec.FormatId] = PorToCotab };

    /// <summary>
    /// PoR → Curse (the original chain): Curse's own import, read from its program and matched in DOSBox-X
    /// (docs/re/cotab-por-import.md), with its two original bugs fixed (docs/re/original-bugs.md).
    /// </summary>
    public static TransferDocument PorToCotab() => new()
    {
        Target = CotabCharacterCodec.FormatId,
        Accepts =
        [
            new()
            {
                From = PorCharacterCodec.FormatId,
                Source = "Curse of the Azure Bonds v1.3, party menu Add > Pool (GAME.OVR tpov_00a1:22a0, conversion tpov_00a1:14b3)",
                Steps =
                [
                    new()
                    {
                        Op = "cotabPorImport", Fixes = [CotabPorImport.StrengthFix, CotabPorImport.ThiefResidueFix],
                        Note = "Curse's import",
                    },
                ],
            },
        ],
    };

    public static TransferResult Apply(CharacterDocument c, string target, TransferContext? context = null)
    {
        TransferDocument doc;
        if (File.Exists(target))
            doc = TransferDocument.Read(target);
        else if (BuiltIn.TryGetValue(target, out var make))
            doc = make();
        else
            throw new ArgumentException($"no transfer rules for '{target}' (built in: {string.Join(", ", BuiltIn.Keys)}; or a transfer.json path)");
        return doc.Apply(c, context);
    }
}
