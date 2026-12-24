namespace GoldBox.Characters;

/// <summary>
/// Gateway to the Savage Frontier DOS v1.2: Curse's 422-byte record, items and effects with the same fields (docs/re/gtsf-party.md),
/// but item types and spells of its own game, so its characters carry their own format and table ids. The size cannot tell the
/// two games' files apart: the folder does (<see cref="CharacterImport.IsGatewayFile"/>).
/// </summary>
public sealed class GtsfCharacterCodec : ICharacterCodec
{
    public const string FormatId = "gtsf-dos", TableId = "gtsf";

    private static readonly CotabCharacterCodec Record = new();

    public string Format => FormatId;
    public string Table => TableId;

    public CharacterDocument Decode(NativeCharacter native, string? id = null) =>
        Retold(Record.Decode(native, id), CotabCharacterCodec.TableId, TableId, FormatId);

    public NativeCharacter Encode(CharacterDocument c)
    {
        if (c.Items.FirstOrDefault(i => i.Table != TableId) is { } other)
            throw new FormatException($"{c.Name}: an item of table {other.Table}; Gateway's item ids are not mapped from it");
        if (c.Spells is { } s && s.Table != TableId)
            throw new FormatException($"{c.Name}: spell ids of table {s.Table}, not Gateway's");
        return Record.Encode(AsCurse(c));
    }

    /// <summary>The same character with Curse's ids, for the rules that work on Curse's record.</summary>
    internal static CharacterDocument AsCurse(CharacterDocument c) =>
        Retold(c, TableId, CotabCharacterCodec.TableId, CotabCharacterCodec.FormatId);

    private static CharacterDocument Retold(CharacterDocument c, string from, string to, string format) => c with
    {
        Spells = c.Spells is { } s && s.Table == from ? s with { Table = to } : c.Spells,
        Items = [.. c.Items.Select(i => i.Table == from ? i with { Table = to } : i)],
        Effects = [.. c.Effects.Select(e => e.Table == from ? e with { Table = to } : e)],
        Native = c.Native is { } n ? n with { Format = format } : null,
    };
}
