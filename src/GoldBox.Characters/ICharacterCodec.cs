namespace GoldBox.Characters;

/// <summary>A game's character as its own records: the creature record, the item records and the effect records.</summary>
public sealed record NativeCharacter(byte[] Record, IReadOnlyList<byte[]> Items, IReadOnlyList<byte[]> Effects);

/// <summary>
/// Reads and writes one game's character records. <see cref="Decode"/> keeps every native record in the document
/// (<see cref="CharacterDocument.Native"/>, <see cref="CharacterItem.Raw"/>, <see cref="CharacterEffect.Raw"/>), and
/// <see cref="Encode"/> lays the canonical fields over those bytes, so Encode(Decode(x)) == x byte for byte and an
/// edited field changes only its own bytes. A document from another format is encoded over the codec's template.
/// </summary>
public interface ICharacterCodec
{
    /// <summary>Format id, e.g. <c>por-dos</c>.</summary>
    string Format { get; }
    /// <summary>Spell / item / effect table id the document's numbers refer to (e.g. <c>por</c>).</summary>
    string Table { get; }
    CharacterDocument Decode(NativeCharacter native, string? id = null);
    NativeCharacter Encode(CharacterDocument character);
}
