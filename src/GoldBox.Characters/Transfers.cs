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
        new Dictionary<string, Func<TransferDocument>>
        {
            [CotabCharacterCodec.FormatId] = PorToCotab,
            [PorAmigaCharacterCodec.FormatId] = ToPorAmiga,
            [PorCharacterCodec.FormatId] = ToPorDos,
            [SotsbCharacterCodec.FormatId] = CotabToSotsb,
            [PodCharacterCodec.FormatId] = SotsbToPod,
            [DkkCharacterCodec.FormatId] = CokToDkk,
            [DqkCharacterCodec.FormatId] = DkkToDqk,
        };

    /// <summary>Whether the built-in target takes a character of this native format (null: built here).</summary>
    public static bool Takes(string target, string? from) =>
        BuiltIn.TryGetValue(target, out var make) && target != from
        && make().Accepts.Any(e => e.From == (from ?? "built") || e.From == "*");

    /// <summary>Whether the manager shows a transfer: every one there is (<see cref="Takes"/>).</summary>
    public static bool Offered(string target, string? from) => Takes(target, from);

    /// <summary>What the manager says of Champions of Krynn, the first Krynn game.</summary>
    public const string NoneToCok = "Champions of Krynn takes no characters from other games",
        NoneFromCok = "only Death Knights of Krynn takes Champions of Krynn characters",
        NoneToDkk = "Death Knights of Krynn takes only Champions of Krynn characters",
        NoneFromDkk = "only The Dark Queen of Krynn takes Death Knights of Krynn characters",
        NoneToDqk = "The Dark Queen of Krynn takes only Death Knights of Krynn characters",
        NoneFromDqk = "no game takes The Dark Queen of Krynn's characters",
        NoneToGtsf = "Gateway to the Savage Frontier takes no characters from other games",
        NoneFromGtsf = "only Treasures of the Savage Frontier takes Gateway to the Savage Frontier characters";

    /// <summary>
    /// Why no transfer exists between two games, or null. Champions of Krynn's Add (GAME.OVR <c>tpov_00a4:37a2</c>) asks for
    /// no source game and lists only its own 409-byte <c>*.who</c> files (<c>tpov_009e:0453</c>, the size word DS:086F[0]),
    /// so nothing goes in; its characters go on to Death Knights of Krynn only. Death Knights' Add asks "load from where?" and
    /// knows itself and Champions (DS:3337), and The Dark Queen of Krynn takes from it
    /// (its set-up file names the Death Knights save path), and from no other.
    /// Gateway's Add (<c>tpov_00b6:39bf</c>) lists its own roster and asks for no source either.
    /// </summary>
    public static string? NoneBetween(string? from, string to) =>
        from == to || (from, to) is (CokCharacterCodec.FormatId, DkkCharacterCodec.FormatId)
            or (DkkCharacterCodec.FormatId, DqkCharacterCodec.FormatId) ? null
        : to == CokCharacterCodec.FormatId ? NoneToCok : to == DkkCharacterCodec.FormatId ? NoneToDkk
        : from == CokCharacterCodec.FormatId ? NoneFromCok : from == DkkCharacterCodec.FormatId ? NoneFromDkk
        : to == DqkCharacterCodec.FormatId ? NoneToDqk : from == DqkCharacterCodec.FormatId ? NoneFromDqk
        : to == GtsfCharacterCodec.FormatId ? NoneToGtsf : from == GtsfCharacterCodec.FormatId ? NoneFromGtsf : null;

    /// <summary>
    /// PoR DOS → PoR Amiga (no original program moves characters between the two): the same fields, moved to the
    /// Amiga record's places (docs/re/save-format.md "Amiga character record"): the name as the Amiga's Save stores
    /// it, the icon colours moved to the Amiga's pens (needs the player's Amiga program), stale pointers cleared.
    /// </summary>
    public static TransferDocument ToPorAmiga() => new()
    {
        Target = PorAmigaCharacterCodec.FormatId,
        Accepts =
        [
            new()
            {
                From = PorCharacterCodec.FormatId, Source = "the DOS record's fields at the Amiga record's places",
                Steps = [new() { Op = "encode", Codec = PorAmigaCharacterCodec.FormatId, Note = "same game, Amiga record" }],
            },
            new()
            {
                From = "built", Source = "PoR's template with Amiga Create's colours",
                Steps = [new() { Op = "encode", Codec = PorAmigaCharacterCodec.FormatId, Note = "Amiga record" }],
            },
        ],
    };

    /// <summary>PoR Amiga → PoR DOS: the reverse move (the pens back to EGA colours, docs/re/save-format.md).</summary>
    public static TransferDocument ToPorDos() => new()
    {
        Target = PorCharacterCodec.FormatId,
        Accepts =
        [
            new()
            {
                From = PorAmigaCharacterCodec.FormatId, Source = "the Amiga record's fields at the DOS record's places",
                Steps = [new() { Op = "encode", Codec = PorCharacterCodec.FormatId, Note = "same game, DOS record" }],
            },
        ],
    };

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

    /// <summary>
    /// Curse → SotSB (the original chain): SotSB's own import, Add > Curse (GAME.OVR LoadChar tpov_00f8:1ceb with
    /// DS:8DBA = 0, the import tpov_00f8:13c3; docs/re/sotsb-start-menu.md section 3): no items, no money, the ranger's and
    /// paladin's effects, the recalculations when the program is given.
    /// </summary>
    public static TransferDocument CotabToSotsb() => new()
    {
        Target = SotsbCharacterCodec.FormatId,
        Accepts =
        [
            new()
            {
                From = CotabCharacterCodec.FormatId,
                Source = "Secret of the Silver Blades v1.30, start menu Add > Curse (GAME.OVR tpov_00f8:1ceb, import tpov_00f8:13c3)",
                Steps = [new() { Op = "sotsbCurseImport", Note = "SotSB's import" }],
            },
        ],
    };

    /// <summary>
    /// SotSB → PoD (the original chain): PoD's own import, Add from a Silver Blades roster (PoD tpov_006e:10ba with
    /// DS:AE83 = 0; docs/re/pod-characters.md section 2): the record mapped, items kept, a scroll bundle as its single scrolls, effects kept,
    /// PoD's recalculations when given.
    /// </summary>
    public static TransferDocument SotsbToPod() => new()
    {
        Target = PodCharacterCodec.FormatId,
        Accepts =
        [
            new()
            {
                From = SotsbCharacterCodec.FormatId,
                Source = "Pools of Darkness v1.10, Add from Silver Blades (GAME.OVR tpov_006e:10ba)",
                Steps = [new() { Op = "podSotsbImport", Note = "PoD's import" }],
            },
        ],
    };

    /// <summary>
    /// Champions -> Death Knights (the original chain): Death Knights' own import, Add > CHAMPIONS (GAME.OVR <c>tpov_005a:10d7</c> with
    /// DS:C468 = 0; docs/re/dkk-cok-import.md): the record mapped, seven item types left behind, the age capped by race, spells by the
    /// same ids, the recalculations when the program is given.
    /// </summary>
    public static TransferDocument CokToDkk() => new()
    {
        Target = DkkCharacterCodec.FormatId,
        Accepts =
        [
            new()
            {
                From = CokCharacterCodec.FormatId,
                Source = "Death Knights of Krynn v1.10, Add from Champions (GAME.OVR tpov_005a:10d7)",
                Steps = [new() { Op = "dkkCokImport", Note = "Death Knights' import" }],
            },
        ],
    };

    /// <summary>
    /// Death Knights -> The Dark Queen: Dark Queen's own import (DQK.EXE 0x33E37 and the three readers after it; docs/re/dqk-dkk-import.md):
    /// the record rearranged, name words, effects and spells renumbered, item type 0x36 left behind; no hit points capped.
    /// </summary>
    public static TransferDocument DkkToDqk() => new()
    {
        Target = DqkCharacterCodec.FormatId,
        Accepts =
        [
            new()
            {
                From = DkkCharacterCodec.FormatId,
                Source = "The Dark Queen of Krynn v1.1, import from Death Knights (DQK.EXE 0x33E37)",
                Steps = [new() { Op = "dqkDkkImport", Note = "The Dark Queen's import" }],
            },
        ],
    };

    public static TransferResult Apply(CharacterDocument c, string target, TransferContext? context = null)
    {
        void Refuse(string to)
        {
            if (NoneBetween(c.Native?.Format, to) is { } none)
                throw new ArgumentException($"{c.Name}: {none}");
        }
        TransferDocument doc;
        if (!File.Exists(target))
            Refuse(target);
        if (File.Exists(target))
            doc = TransferDocument.Read(target);
        else if (BuiltIn.TryGetValue(target, out var make))
            doc = make();
        else
            throw new ArgumentException($"no transfer rules for '{target}' (built in: {string.Join(", ", BuiltIn.Keys)}; or a transfer.json path)");
        // a rules file too: by the target it names, and by the record its steps make
        Refuse(doc.Target);
        var result = doc.Apply(c, context);
        if (result.Character.Native is { } made)
            Refuse(made.Format);
        return result;
    }
}
