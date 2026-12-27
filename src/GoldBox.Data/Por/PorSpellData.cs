using System.Buffers.Binary;
using GoldBox.Core.Game;

namespace GoldBox.Data.Por;

/// <summary>
/// The spell table and the monster-name lists of the effect handlers, read from the player's program (nothing from the
/// program is copied into our code). Located through code patterns (docs/re/spells-effects.md "Where the data is").
/// </summary>
public static class PorSpellData
{
    /// <summary>
    /// The spell table: its DS offset is the immediate of START 0x3262's <c>mov cl,4 / shl di,cl / mov al,[di+imm] /
    /// cmp al,0 / jne</c> (the casting-level routine reads the class byte, field 0). Null when not found.
    /// </summary>
    public static SpellTable? Spells(PorProgram p) => SpellTableBase(p) is { } b ? PorDsTables.Spells(p.Ds, b) : null;

    /// <summary>DS offset of the spell table (see <see cref="Spells"/>), or null.</summary>
    public static int? SpellTableBase(PorProgram p)
    {
        ReadOnlySpan<byte> pat = [0xB1, 0x04, 0xD3, 0xE7, 0x8A, 0x85];
        var img = p.Image.AsSpan();
        for (int i = img.IndexOf(pat); i >= 0;)
        {
            int at = i + pat.Length;
            if (at + 5 <= img.Length && img[at + 2] == 0x3C && img[at + 3] == 0x00 && img[at + 4] == 0x75)
                return BinaryPrimitives.ReadUInt16LittleEndian(img[at..]);
            int next = img[(i + 1)..].IndexOf(pat);
            i = next < 0 ? -1 : i + 1 + next;
        }
        return null;
    }

    /// <summary>
    /// The tables of the level-stats routine GAME.OVR 0x2AA87 (<see cref="LevelStats"/>): the routine is found by its
    /// opening (<c>les di,[bp+6] / mov byte es:[di+0x2D],0 / mov byte [bp-1],0</c>, after a frame of 8 bytes) and each
    /// DS offset is the immediate of the instruction that reads the table, at its place in the v1.3 routine and its two
    /// helpers (0x2ACDC, 0x2ADB0); every opcode is checked. Null when not found.
    /// </summary>
    public static LevelStatsTables? LevelTables(PorProgram p) =>
        LevelTableOffsets(p) is { } t && p.DataSegment < p.Image.Length ? t.Tables(p.Ds.ToArray()) : null;

    /// <summary>The DS offsets of the level-stats routine's tables (see <see cref="LevelTables"/>), or null.</summary>
    public static LevelStatsOffsets? LevelTableOffsets(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        ReadOnlySpan<byte> pat = [0x55, 0x89, 0xE5, 0x83, 0xEC, 0x08, 0xC4, 0x7E, 0x06, 0x26, 0xC6, 0x45, 0x2D, 0x00, 0xC6, 0x46, 0xFF, 0x00];
        int r = o.AsSpan().IndexOf(pat);
        if (r < 0)
            return null;
        int? Imm(int at, byte op1, byte op2)
        {
            int i = r + at;
            return i + 4 <= o.Length && o[i] == op1 && o[i + 1] == op2
                ? BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + 2)) : null;
        }
        if (Imm(0x3B, 0x8A, 0x85) is not { } thac0 || Imm(0xCD, 0x8A, 0x95) is not { } cleric ||
            Imm(0x103, 0x81, 0xC7) is not { } spells || Imm(0x169, 0x8A, 0x95) is not { } mage ||
            Imm(0x2BD, 0x8A, 0x95) is not { } saves || Imm(0x377, 0x8A, 0x85) is not { } thief ||
            Imm(0x396, 0x8A, 0x85) is not { } race || Imm(0x426, 0x8A, 0x85) is not { } dex)
            return null;
        return new LevelStatsOffsets
        {
            Thac0 = thac0, ClericSlots = cleric, SpellTable = spells, MageSlots = mage, Saves = saves,
            ThiefBase = thief, ThiefRace = race, ThiefDex = dex,
        };
    }

    /// <summary>
    /// The experience table DS:409B (8 classes × 14 levels of signed dwords at + 0x38·class + 4·level, plus one more
    /// dword, as the program can read level 14), flat. Its DS offset is the immediate − 2 of GAME.OVR's
    /// <c>mov dx,0x38 / mul dx / mov di,ax / add di,cx / cmp word [di+imm],0</c> (Restoration and level drain). Entries
    /// for levels 0 and 1 are other data; the program reads them only for levels above 1. Null when not found.
    /// </summary>
    public static int[]? ExperienceTable(PorProgram p) =>
        ExperienceBase(p) is { } b ? PorDsTables.Experience(p.Ds, b) : null;

    /// <summary>DS offset of the experience table (see <see cref="ExperienceTable"/>), or null.</summary>
    public static int? ExperienceBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        ReadOnlySpan<byte> pat = [0xBA, 0x38, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x83, 0xBD];
        int i = o.AsSpan().IndexOf(pat);
        if (i < 0 || i + pat.Length + 3 > o.Length || o[i + pat.Length + 2] != 0)
            return null;
        return BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + pat.Length)) - 2;
    }

    /// <summary>
    /// The name lists of handlers 18, 26, 47 (DS tables found through their <c>mov cl,4 / shl di,cl / add di,imm /
    /// push ds / push di / lcall</c> (the name compare) in GAME.OVR, in handler order) and 48 (two strings in the code segment right before the handler).
    /// Each slot is read as the program compares it: 16 bytes, the first the length.
    /// </summary>
    public static EffectNameTables? Names(PorProgram p) =>
        NameTableBases(p) is { } t ? PorDsTables.EffectNames(p.Ds, t, GnomeDefenseNames(p)) : null;

    /// <summary>Handler 48's two name slots from GAME.OVR's code segment, or null.</summary>
    public static List<byte[]>? GnomeDefenseNames(PorProgram p) => p.Overlay is { } o ? CodeNames(o) : null;

    /// <summary>The DS bases of handlers 18, 26 and 47's name lists (see <see cref="Names"/>), or null.</summary>
    public static int[]? NameTableBases(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        var ov = o.AsSpan();
        ReadOnlySpan<byte> pat = [0xB1, 0x04, 0xD3, 0xE7, 0x81, 0xC7];
        var tables = new List<int>();
        for (int i = ov.IndexOf(pat); i >= 0 && tables.Count < 3;)
        {
            int at = i + pat.Length;
            if (at + 5 <= ov.Length && ov[at + 2] == 0x1E && ov[at + 3] == 0x57 && ov[at + 4] == 0x9A)
            {
                int v = BinaryPrimitives.ReadUInt16LittleEndian(ov[at..]);
                if (!tables.Contains(v))
                    tables.Add(v);
            }
            int next = ov[(i + 1)..].IndexOf(pat);
            i = next < 0 ? -1 : i + 1 + next;
        }
        return tables.Count < 3 ? null : [.. tables];
    }

    /// <summary>Handler 48's two names: the Pascal strings right before its code (current character's type byte test).</summary>
    private static List<byte[]>? CodeNames(ReadOnlySpan<byte> ov)
    {
        ReadOnlySpan<byte> code = [0x55, 0x89, 0xE5, 0xC4, 0x3E, 0x92, 0x5D, 0x26, 0x80, 0xBD, 0x9F, 0x00, 0x01, 0x75];
        for (int x = ov.IndexOf(code); x >= 0;)
        {
            int imm1At = x + code.Length + 1 + 6 + 1;
            if (imm1At + 2 <= ov.Length && ov[imm1At - 1] == 0xBF)
            {
                int imm1 = BinaryPrimitives.ReadUInt16LittleEndian(ov[imm1At..]);
                int second = ov[imm1At..].IndexOf((byte)0xBF);
                if (second > 0 && imm1At + second + 3 <= ov.Length)
                {
                    int imm2 = BinaryPrimitives.ReadUInt16LittleEndian(ov[(imm1At + second + 1)..]);
                    int gap = imm2 - imm1;
                    for (int len2 = 0; len2 < 16 && gap > 0; len2++)
                    {
                        int s2 = x - 1 - len2;
                        int s1 = s2 - gap;
                        if (s1 >= 0 && ov[s2] == len2 && ov[s1] == gap - 1)
                            return [Slot(ov, s1), Slot(ov, s2)];
                    }
                }
            }
            int next = ov[(x + 1)..].IndexOf(code);
            x = next < 0 ? -1 : x + 1 + next;
        }
        return null;
    }

    private static byte[] Slot(ReadOnlySpan<byte> b, int at)
    {
        var s = new byte[16];
        int n = Math.Min(16, Math.Min(b[at] + 1, b.Length - at));
        b.Slice(at, n).CopyTo(s);
        return s;
    }
}

/// <summary>DS offsets of the level-stats routine's tables (<see cref="LevelStatsTables"/>).</summary>
public sealed record LevelStatsOffsets
{
    public required int Thac0 { get; init; }
    public required int ClericSlots { get; init; }
    public required int SpellTable { get; init; }
    public required int MageSlots { get; init; }
    public required int Saves { get; init; }
    public required int ThiefBase { get; init; }
    public required int ThiefRace { get; init; }
    public required int ThiefDex { get; init; }

    /// <summary>The tables over the data segment <paramref name="ds"/>.</summary>
    public LevelStatsTables Tables(byte[] ds, bool knights = false) => new()
    {
        Data = ds, Knights = knights,
        Thac0 = Thac0, ClericSlots = ClericSlots, SpellTable = SpellTable, MageSlots = MageSlots, Saves = Saves,
        ThiefBase = ThiefBase, ThiefRace = ThiefRace, ThiefDex = ThiefDex,
    };
}
