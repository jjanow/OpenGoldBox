using GoldBox.Core.Ecl;

namespace GoldBox.Characters;

/// <summary>
/// Death Knights of Krynn DOS v1.10 (docs/re/dkk-records.md): the 436-byte joined record (<see cref="DkkRecord"/>: the 216 bytes of
/// <c>.GAM</c> / <c>.PC</c>, then the caster part of <c>.WIZ</c>), 63-byte items (<c>.JNK</c>) and 9-byte effects (<c>.EFF</c>).
/// Champions' codec by field (<see cref="KrynnCharacterCodec"/>): steel, gems and jewelry are the only money, 74 memorised spells,
/// ids up to 0x72, eight spell levels; no drain, treasure share or portraits.
/// </summary>
public sealed class DkkCharacterCodec() : KrynnCharacterCodec(CreatureLayout.Dkk, "Death Knights of Krynn")
{
    public const int RecordSize = DkkRecord.Size, SpellCount = 0x72;
    public const string FormatId = "dkk-dos", TableId = "dkk";

    /// <summary>The money words the record has.</summary>
    public static IReadOnlyList<string> MoneyKinds { get; } = ["steel", "gems", "jewelry"];

    public override string Format => FormatId;
    public override string Table => TableId;

    protected override byte[] NewRecord()
    {
        var r = new byte[RecordSize];
        r[CreatureLayout.Dkk.Offset(CreatureField.InPlay)] = 1;
        r[CreatureLayout.Dkk.Offset(CreatureField.IconSize)] = 1;
        return r;
    }

    /// <summary>A record whose spell bytes were filled in has a caster part from then on, a new one also by its class (all but fighter, thief and
    /// fighter / thief, as the import <c>tpov_005a:13bd</c> decides).</summary>
    protected override void Finish(byte[] record, CharacterDocument character)
    {
        if (!DkkRecord.HasCaster(record) && (character.Native is null && record[CreatureLayout.Dkk.Offset(CreatureField.Class)] is not (2 or 6 or 0x0E)
            || record.AsSpan(DkkRecord.CharacterSize).ContainsAnyExcept((byte)0)))
            DkkRecord.SetCaster(record, true);
    }
}
