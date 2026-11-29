namespace GoldBox.Characters;

/// <summary>
/// Pool of Radiance Amiga v1.0: the 288-byte creature record, 65-byte items, 10-byte effects (docs/re/save-format.md
/// "Amiga character record", item-format.md "Amiga item record"). The fields are DOS's, moved by
/// <see cref="PorAmigaLayout"/>; the canonical fields are read and written through the DOS view of the record with the
/// PoR codec's own rules, then laid back over the Amiga bytes, so a round trip is byte-exact (pads, the tail byte, the
/// name's left-overs and the stale pointers stay as they were). Differences by design: the name (a C string, upper
/// case after a Save, a space stored as 0xFF, at most 15 bytes) and the icon colours (the Amiga's pens).
/// <para>A document from <c>por-dos</c> (a transfer) starts from its DOS record moved over (<see
/// cref="PorAmigaLayout.FromDos"/>), its items and effects likewise; that and a document built here need the icon pair
/// bytes of the player's Amiga program (<see cref="GoldBox.Data.Module.Por.PorAmigaArt.IconPairs"/>).</para>
/// </summary>
public sealed class PorAmigaCharacterCodec(byte[]? iconPairs = null) : ICharacterCodec
{
    public const int RecordSize = PorAmigaLayout.RecordSize, ItemSize = PorAmigaLayout.ItemSize,
        EffectSize = PorAmigaLayout.EffectSize;
    public const string FormatId = "por-amiga";

    private readonly PorCharacterCodec _dos = new(iconPairs);

    public string Format => FormatId;
    public string Table => PorCharacterCodec.TableId;

    /// <summary>The pair bytes given, or null.</summary>
    public byte[]? IconPairs => iconPairs;

    /// <summary>The bytes a new character starts from: PoR's template (treasure share 1, in play, short icon) with the
    /// colours Amiga Create gives (colour byte k := pair byte k, hunk 10 +0xA98).</summary>
    public byte[] Template()
    {
        var a = PorAmigaLayout.FromDosView(PorCharacterCodec.Template(), new byte[RecordSize]);
        Pairs().CopyTo(a, PorAmigaLayout.AmigaColours);
        return a;
    }

    private byte[] Pairs() => iconPairs ?? throw new FormatException(
        "a character for the Amiga game needs the player's Pool of Radiance Amiga program (its icon colours): give its folder");

    public CharacterDocument Decode(NativeCharacter native, string? id = null)
    {
        var r = native.Record;
        if (r.Length != RecordSize)
            throw new FormatException($"a PoR Amiga character record is {RecordSize} bytes, this one {r.Length}");
        var dos = _dos.Decode(new NativeCharacter(PorAmigaLayout.DosView(r),
            [.. native.Items.Select(PorAmigaLayout.ItemDosView)], [.. native.Effects.Select(PorAmigaLayout.EffectDosView)]), id);
        return dos with
        {
            Name = PorAmigaLayout.AmigaName(r),
            Items = [.. dos.Items.Zip(native.Items, (it, raw) => it with { Raw = [.. raw] })],
            Effects = [.. dos.Effects.Zip(native.Effects, (e, raw) => e with { Raw = [.. raw] })],
            Native = new NativeRecord { Format = FormatId, Record = [.. r] },
        };
    }

    public NativeCharacter Encode(CharacterDocument c)
    {
        byte[] a;
        if (c.Native is { Format: FormatId, Record.Length: RecordSize } n)
            a = [.. n.Record];
        else if (c.Native is { Format: PorCharacterCodec.FormatId, Record.Length: PorCharacterCodec.RecordSize } d)
        {
            a = PorAmigaLayout.FromDos(d.Record, Pairs());
            // the document's colours are EGA colours of the DOS record: moved to pens with it
            if (c.Appearance is { IconColors.Count: 6 } ap)
                c = c with { Appearance = ap with { IconColors = [.. PorAmigaLayout.AmigaColoursOf([.. ap.IconColors.Select(x => (byte)x)], Pairs()).Select(x => (int)x)] } };
        }
        else
            a = Template();
        var view = PorAmigaLayout.DosView(a);
        var viaDos = _dos.Encode(c with
        {
            Name = PorCharacterCodec.Name(view),
            Native = new NativeRecord { Format = PorCharacterCodec.FormatId, Record = view },
            Items = [], Effects = [],
        });
        var r = PorAmigaLayout.FromDosView(viaDos.Record, a);
        r[0xC9] = checked((byte)c.Items.Count);
        PorAmigaLayout.WriteAmigaName(r, c.Name);
        return new NativeCharacter(r, [.. c.Items.Select(EncodeItem)], [.. c.Effects.Select(EncodeEffect)]);
    }

    /// <summary>The item over its raw bytes: an Amiga record kept, a DOS one moved over, else a blank record.</summary>
    public static byte[] EncodeItem(CharacterItem item)
    {
        byte[] a = item.Raw switch
        {
            { Length: ItemSize } raw when item.Table == PorCharacterCodec.TableId => [.. raw],
            { Length: PorCharacterCodec.ItemSize } raw when item.Table == PorCharacterCodec.TableId => PorAmigaLayout.ItemFromDos(raw),
            _ => new byte[ItemSize],
        };
        var dos = PorCharacterCodec.EncodeItem(item with { Raw = PorAmigaLayout.ItemDosView(a) });
        return PorAmigaLayout.ItemFromDosView(dos, a);
    }

    public static byte[] EncodeEffect(CharacterEffect effect)
    {
        byte[] a = effect.Raw switch
        {
            { Length: EffectSize } raw when effect.Table == PorCharacterCodec.TableId => [.. raw],
            { Length: PorCharacterCodec.EffectSize } raw when effect.Table == PorCharacterCodec.TableId => PorAmigaLayout.EffectFromDos(raw),
            _ => new byte[EffectSize],
        };
        var dos = PorCharacterCodec.EncodeEffect(effect with { Raw = PorAmigaLayout.EffectDosView(a) });
        return PorAmigaLayout.EffectFromDosView(dos, a);
    }
}
