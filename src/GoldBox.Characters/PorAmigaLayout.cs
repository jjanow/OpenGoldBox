using System.Text;
using GoldBox.Data.Module.Por;

namespace GoldBox.Characters;

/// <summary>
/// Pool of Radiance Amiga v1.0's character records against DOS's (docs/re/save-format.md "Amiga character record"):
/// the program keeps DOS's fields in DOS's order with the 68000 compiler's alignment, so each word, long and pointer
/// moves to an even offset (a pad byte before it) and words and longs are big-endian. Creature 288 bytes (DOS 285),
/// item 65 (63), effect 10 (9).
/// <para>Two moves: <b>raw</b> (every field byte for byte, the endianness turned, pointers kept) gives the DOS view
/// the PoR codec reads and writes the canonical fields through; <b>transfer</b> (a DOS character for the Amiga game or
/// back) also clears the stale pointers and the pads, turns the name between DOS's Pascal string and the Amiga's
/// C string and moves the icon colours between EGA colours and the Amiga's pens.</para>
/// </summary>
public static class PorAmigaLayout
{
    public const int RecordSize = 0x120, ItemSize = 65, EffectSize = 10, NameField = 16, NameMax = 15;

    private enum Kind { Bytes, Word, Long, Pointer }

    private readonly record struct Field(int Dos, int Amiga, int Size, Kind Kind);

    /// <summary>The creature record: DOS offset, Amiga offset, size. Amiga 0x7F and 0x89 are pads, 0x11F lies past
    /// the program's 0x11F-byte record (the file's 0x120th byte is a heap byte); the name (0x00, 16) is moved apart.</summary>
    private static readonly Field[] Creature =
    [
        new(0x10, 0x10, 0x20, Kind.Bytes),     // abilities, memorised spells, camp code, THAC0, race, class
        new(0x30, 0x30, 2, Kind.Word),         // age
        new(0x32, 0x32, 0x4D, Kind.Bytes),     // HP max, spell book, sweep, size, saves, movement … thief skills
        new(0x7F, 0x80, 4, Kind.Pointer),      // effect list
        new(0x83, 0x84, 3, Kind.Bytes),        // reserved, NPC/morale, treasure share
        new(0x86, 0x87, 2, Kind.Bytes),        // reserved (0 everywhere; no reader on either side), byte for byte
        new(0x88, 0x8A, 2, Kind.Word), new(0x8A, 0x8C, 2, Kind.Word), new(0x8C, 0x8E, 2, Kind.Word),
        new(0x8E, 0x90, 2, Kind.Word), new(0x90, 0x92, 2, Kind.Word), new(0x92, 0x94, 2, Kind.Word),
        new(0x94, 0x96, 2, Kind.Word),         // money
        new(0x96, 0x98, 0x16, Kind.Bytes),     // levels, gender, creature type, alignment, attacks, AC, flags, random byte
        new(0xAC, 0xAE, 4, Kind.Long),         // experience
        new(0xB0, 0xB2, 8, Kind.Bytes),        // usability mask, rolled HP, spell slots
        new(0xB8, 0xBA, 2, Kind.Word),         // monster XP
        new(0xBA, 0xBC, 7, Kind.Bytes),        // XP per HP, portrait, icon parts, order, size
        new(0xC1, 0xC3, 6, Kind.Bytes),        // icon colours (EGA on DOS, pens on the Amiga: moved apart on transfer)
        new(0xC7, 0xC9, 1, Kind.Bytes),        // item count
        new(0xC8, 0xCA, 4, Kind.Pointer),      // item list
        new(0xCC, 0xCE, 52, Kind.Pointer),     // 13 readied-item pointers
        new(0x100, 0x102, 2, Kind.Bytes),      // hands, save bonus
        new(0x102, 0x104, 2, Kind.Word),       // encumbrance
        new(0x104, 0x106, 4, Kind.Pointer),    // next creature
        new(0x108, 0x10A, 4, Kind.Pointer),    // combat record
        new(0x10C, 0x10E, 0x11, Kind.Bytes),   // status … current HP, current movement
    ];

    private static readonly Field[] Item =
    [
        new(0x29, 0x29, 1, Kind.Bytes), new(0x2A, 0x2A, 4, Kind.Pointer), new(0x2E, 0x2E, 9, Kind.Bytes),
        new(0x37, 0x38, 2, Kind.Word), new(0x39, 0x3A, 1, Kind.Bytes), new(0x3A, 0x3C, 2, Kind.Word),
        new(0x3C, 0x3E, 3, Kind.Bytes),
    ];

    private static readonly Field[] Effect =
    [
        new(0, 0, 1, Kind.Bytes), new(1, 2, 2, Kind.Word), new(3, 4, 2, Kind.Bytes), new(5, 6, 4, Kind.Pointer),
    ];

    public const int AmigaColours = 0xC3, DosColours = 0xC1, ItemNameSize = 41;

    // -----------------------------------------------------------------------------------------------------------------
    // raw moves (the DOS view of an Amiga record and back)
    // -----------------------------------------------------------------------------------------------------------------

    /// <summary>The DOS view of an Amiga creature record: every field moved, the name as a Pascal string.</summary>
    public static byte[] DosView(byte[] amiga)
    {
        Check(amiga, RecordSize, "creature");
        var d = new byte[PorCharacterCodec.RecordSize];
        Move(Creature, amiga, d, toAmiga: false, pointers: true);
        WriteDosName(d, AmigaName(amiga));
        return d;
    }

    /// <summary>The DOS view's fields laid back over <paramref name="amiga"/> (its pads, tail byte and name kept).</summary>
    public static byte[] FromDosView(byte[] dos, byte[] amiga)
    {
        var a = (byte[])amiga.Clone();
        Move(Creature, dos, a, toAmiga: true, pointers: true);
        return a;
    }

    public static byte[] ItemDosView(byte[] amiga)
    {
        Check(amiga, ItemSize, "item");
        var d = new byte[PorCharacterCodec.ItemSize];
        Move(Item, amiga, d, toAmiga: false, pointers: true);
        WriteDosItemName(d, CString(amiga, 0, ItemNameSize));
        return d;
    }

    public static byte[] ItemFromDosView(byte[] dos, byte[] amiga)
    {
        var a = (byte[])amiga.Clone();
        Move(Item, dos, a, toAmiga: true, pointers: true);
        return a;
    }

    public static byte[] EffectDosView(byte[] amiga)
    {
        Check(amiga, EffectSize, "effect");
        var d = new byte[PorCharacterCodec.EffectSize];
        Move(Effect, amiga, d, toAmiga: false, pointers: true);
        return d;
    }

    public static byte[] EffectFromDosView(byte[] dos, byte[] amiga)
    {
        var a = (byte[])amiga.Clone();
        Move(Effect, dos, a, toAmiga: true, pointers: true);
        return a;
    }

    // -----------------------------------------------------------------------------------------------------------------
    // transfers (a DOS character for the Amiga game and back)
    // -----------------------------------------------------------------------------------------------------------------

    /// <summary>A DOS creature record as the Amiga game's: fields moved, pointers and pads 0, the name as the Amiga's
    /// Save stores it (<see cref="AmigaNameBytes"/>), the icon colours moved to pens (<paramref name="pairs"/>: the six
    /// pair bytes of the player's Amiga program, <see cref="PorAmigaArt.IconPairs"/>).</summary>
    public static byte[] FromDos(byte[] dos, byte[] pairs)
    {
        Check(dos, PorCharacterCodec.RecordSize, "DOS creature");
        var a = new byte[RecordSize];
        Move(Creature, dos, a, toAmiga: true, pointers: false);
        WriteAmigaName(a, PorCharacterCodec.Name(dos));
        var colours = AmigaColoursOf(dos.AsSpan(DosColours, 6), pairs);
        colours.CopyTo(a, AmigaColours);
        return a;
    }

    /// <summary>An Amiga creature record as DOS's: fields moved, pointers 0, the name as a Pascal string (0xFF, the
    /// Amiga's stored space, back to a space), the pens moved to EGA colours (<see cref="DosColoursOf"/>).</summary>
    public static byte[] ToDos(byte[] amiga, byte[] pairs)
    {
        Check(amiga, RecordSize, "Amiga creature");
        var d = new byte[PorCharacterCodec.RecordSize];
        Move(Creature, amiga, d, toAmiga: false, pointers: false);
        WriteDosName(d, AmigaName(amiga));
        DosColoursOf(amiga.AsSpan(AmigaColours, 6), pairs).CopyTo(d, DosColours);
        return d;
    }

    /// <summary>A DOS item as the Amiga's: pointer and pads 0, the name cache as a C string (the DOS bytes after the
    /// length byte moved down one, the NUL at the length: the cache's left-overs past it come along, as the naming
    /// routine of either game leaves them).</summary>
    public static byte[] ItemFromDos(byte[] dos)
    {
        Check(dos, PorCharacterCodec.ItemSize, "DOS item");
        var a = new byte[ItemSize];
        Move(Item, dos, a, toAmiga: true, pointers: false);
        dos.AsSpan(1, ItemNameSize - 1).CopyTo(a);
        a[Math.Min((int)dos[0], ItemNameSize - 1)] = 0;
        return a;
    }

    /// <summary>An Amiga item as DOS's: the C string's length as the length byte, the bytes moved up one.</summary>
    public static byte[] ItemToDos(byte[] amiga)
    {
        Check(amiga, ItemSize, "Amiga item");
        var d = new byte[PorCharacterCodec.ItemSize];
        Move(Item, amiga, d, toAmiga: false, pointers: false);
        amiga.AsSpan(0, ItemNameSize - 1).CopyTo(d.AsSpan(1));
        d[0] = (byte)CString(amiga, 0, ItemNameSize - 1).Length;
        return d;
    }

    public static byte[] EffectFromDos(byte[] dos)
    {
        Check(dos, PorCharacterCodec.EffectSize, "DOS effect");
        var a = new byte[EffectSize];
        Move(Effect, dos, a, toAmiga: true, pointers: false);
        return a;
    }

    public static byte[] EffectToDos(byte[] amiga)
    {
        Check(amiga, EffectSize, "Amiga effect");
        var d = new byte[PorCharacterCodec.EffectSize];
        Move(Effect, amiga, d, toAmiga: false, pointers: false);
        return d;
    }

    // -----------------------------------------------------------------------------------------------------------------
    // names
    // -----------------------------------------------------------------------------------------------------------------

    /// <summary>The Amiga name: the C string at 0 (at most 15 bytes), 0xFF read as a space (creation stores a typed
    /// space as 0xFF, hunk 10 +0x2332, and draws it blank).</summary>
    public static string AmigaName(byte[] r)
    {
        var s = CString(r, 0, NameField);
        return s.Length > NameMax ? s[..NameMax].Replace('\u00FF', ' ') : s.Replace('\u00FF', ' ');
    }

    /// <summary>
    /// A name as the Amiga's Save stores it (hunk 16 +0x49C: strncpy(name, H10+0x1B8(H10+0xE8(name)), 40)): the nine
    /// bytes <c>" .*,?/:;|"</c> deleted and a–z upper-cased. A space becomes 0xFF first, as creation stores it
    /// (hunk 10 +0x2332), so the name keeps its space through the Save (decision: a DOS name's space survives the move).
    /// At most 15 bytes (Rename's limit; creation takes 14).
    /// </summary>
    public static byte[] AmigaNameBytes(string name)
    {
        var o = new List<byte>();
        foreach (var b in Encoding.Latin1.GetBytes(name))
        {
            byte x = b == (byte)' ' ? (byte)0xFF : b;
            if (".*,?/:;|".Contains((char)x))
                continue;
            if (x is >= (byte)'a' and <= (byte)'z')
                x -= 0x20;
            o.Add(x);
            if (o.Count == NameMax)
                break;
        }
        return [.. o];
    }

    /// <summary>Writes the name (as <see cref="AmigaNameBytes"/>) unless the record already holds it (as
    /// <see cref="AmigaName"/> reads it); the 16-byte field is cleared first (left-overs of a longer earlier name stay
    /// only while the name is not rewritten).</summary>
    public static void WriteAmigaName(byte[] r, string name)
    {
        if (AmigaName(r) == name)
            return;
        var b = AmigaNameBytes(name);
        r.AsSpan(0, NameField).Clear();
        b.CopyTo(r, 0);
    }

    /// <summary>The roster file name the Amiga's Save gives a character: its stored name, then <c>.cha</c>.</summary>
    public static string RosterStem(byte[] amiga) => CString(amiga, 0, NameField);

    private static void WriteDosName(byte[] d, string name)
    {
        var b = Encoding.Latin1.GetBytes(name.Length > NameMax ? name[..NameMax] : name);
        d.AsSpan(0, NameField).Clear();
        d[0] = (byte)b.Length;
        b.CopyTo(d, 1);
    }

    private static void WriteDosItemName(byte[] d, string name)
    {
        var b = Encoding.Latin1.GetBytes(name.Length > ItemNameSize - 1 ? name[..(ItemNameSize - 1)] : name);
        d[0] = (byte)b.Length;
        b.CopyTo(d, 1);
    }

    private static string CString(byte[] b, int at, int max)
    {
        int n = 0;
        while (n < max && at + n < b.Length && b[at + n] != 0)
            n++;
        return Encoding.Latin1.GetString(b, at, n);
    }

    // -----------------------------------------------------------------------------------------------------------------
    // icon colours
    // -----------------------------------------------------------------------------------------------------------------

    /// <summary>DOS's six colour bytes (EGA nibbles) as the Amiga's (pens): <see cref="PorAmigaArt.AmigaIconColours"/>.</summary>
    public static byte[] AmigaColoursOf(ReadOnlySpan<byte> dos, byte[] pairs) =>
        PorAmigaArt.AmigaIconColours(dos, pairs)
        ?? throw new FormatException("the Amiga program's icon pairs do not match DOS's: not PoR Amiga v1.0");

    /// <summary>
    /// The EGA colour for an Amiga icon pen: the inverse of <see cref="PorAmigaArt.IconPen"/> where the art gives it
    /// (pen 6 ← EGA 4, pen 7 ← EGA 12: the art's own pairs, not the decided 5 and 13). Pens 12 and 13 (greys 555, 777)
    /// have no EGA colour in the art: the nearest EGA colour by RGB, the user's s28 rule applied the other way
    /// (decided s80): dark grey 8 for both, so the round trip is lossy for them. Not in the program (neither game
    /// reads the other's records).
    /// </summary>
    public static byte DosColour(int pen) => pen switch
    {
        0 => 0, 1 => 1, 2 => 2, 3 => 3, 4 => 8, 5 => 6, 6 => 4, 7 => 12, 8 => 14, 9 => 9, 10 => 10, 11 => 11,
        12 => 8, 13 => 8, 14 => 7, 15 => 15,
        _ => throw new ArgumentOutOfRangeException(nameof(pen)),
    };

    /// <summary>The Amiga's six colour bytes as DOS's: per pair, the nibble at the pen of DOS's low index gives the DOS
    /// low nibble, the other the high one (the inverse of <see cref="PorAmigaArt.AmigaIconColours"/>).</summary>
    public static byte[] DosColoursOf(ReadOnlySpan<byte> amiga, byte[] pairs)
    {
        if (!PorAmigaArt.IconPairsAgree(pairs))
            throw new FormatException("the Amiga program's icon pairs do not match DOS's: not PoR Amiga v1.0");
        var o = new byte[6];
        for (int k = 0; k < 6; k++)
        {
            bool lowIsDark = (pairs[k] & 15) == PorAmigaArt.IconPen(PorAmigaArt.DosIconPairs[k]);
            int lo = amiga[k] & 15, hi = amiga[k] >> 4;
            int dark = lowIsDark ? lo : hi, light = lowIsDark ? hi : lo;
            o[k] = (byte)(DosColour(light) << 4 | DosColour(dark));
        }
        return o;
    }

    // -----------------------------------------------------------------------------------------------------------------

    private static void Move(Field[] fields, byte[] src, byte[] dst, bool toAmiga, bool pointers)
    {
        foreach (var f in fields)
        {
            int s = toAmiga ? f.Dos : f.Amiga, t = toAmiga ? f.Amiga : f.Dos;
            switch (f.Kind)
            {
                case Kind.Bytes:
                    src.AsSpan(s, f.Size).CopyTo(dst.AsSpan(t));
                    break;
                case Kind.Pointer:
                    if (pointers)
                        src.AsSpan(s, f.Size).CopyTo(dst.AsSpan(t));
                    else
                        dst.AsSpan(t, f.Size).Clear();
                    break;
                case Kind.Word or Kind.Long:
                    for (int i = 0; i < f.Size; i++)
                        dst[t + i] = src[s + f.Size - 1 - i];
                    break;
            }
        }
    }

    private static void Check(byte[] b, int size, string what)
    {
        if (b.Length != size)
            throw new FormatException($"a PoR {what} record is {size} bytes, this one {b.Length}");
    }
}
