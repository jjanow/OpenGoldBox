using System.Buffers.Binary;
using GoldBox.Data.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Data.Sotsb;

/// <summary>DS offsets of SotSB's program tables, each found through the code that reads it (null when not found).</summary>
public sealed record SotsbProgramOffsets
{
    /// <summary>The spell table: 16-byte entries, spell id × 16 (v1.3: DS:449D).</summary>
    public int? Spells { get; init; }
    /// <summary>The spell names: string[34] array, id × 35 (v1.3: DS:348B), and the ids it holds (v1.3: 117).</summary>
    public int? SpellNames { get; init; }
    public int SpellCount { get; init; }
    /// <summary>The item name words: string[20] array, word × 21 (v1.3: DS:0F0D), and the words it holds (v1.3: 125).</summary>
    public int? ItemWords { get; init; }
    public int ItemWordCount { get; init; }
    public int? RandomItems { get; init; }
    /// <summary>The experience table (class 0's level 0; v1.3: DS:5064) and its bytes per class (v1.3: 0xBB).</summary>
    public int? Experience { get; init; }
    public int ExperienceStride { get; init; }
    /// <summary>The level-stats tables (<see cref="SotsbProgram.LevelTables"/>), or null.</summary>
    public SotsbLevelTables? LevelTables { get; init; }
    /// <summary>The race / class list (race × 14: count, class ids; v1.3: DS:4DFF), located, not decoded (its races
    /// are SotSB's codes 1..6: docs/re/sotsb-program-tables.md §3).</summary>
    public int? ClassesByRace { get; init; }
}

/// <summary>
/// DS offsets of the tables SotSB's level-stats unit <c>tpov_0164</c> reads (docs/re/sotsb-program-tables.md §4): THAC0
/// (class × 19 + level), saves (class × 0x5A + level × 5 + save), thief base (level × 8 + skill), thief race (race ×
/// 8 + skill), thief Dexterity (Dexterity × 5 + skill), and the spell-slot gain tables of classes 0, 3, 4, 5 (level ×
/// 7 + spell level; the tails of the experience rows, as Curse's, located, not decoded).
/// </summary>
public sealed record SotsbLevelTables(int Thac0, int Saves, int ThiefBase, int ThiefRace, int ThiefDex, int[] SlotTables);

/// <summary>
/// Secret of the Silver Blades DOS v1.3's program tables and texts (docs/re/sotsb-program-tables.md): a locator over the
/// shared program reader <see cref="PorProgram"/> (EXEPACK, data segment, overlay strings). Each table is found through
/// the code that reads it; the texts come from <see cref="SotsbTextCatalog"/>. Nothing of the program is in our code.
/// </summary>
public sealed class SotsbProgram
{
    /// <summary>SotSB's record offset of the race byte (Curse 0x74), read by the name and table readers.</summary>
    public const int RecordRace = 0x6B;

    public PorProgram Program { get; }
    public SotsbProgramOffsets Offsets { get; }

    public SotsbProgram(PorProgram program)
    {
        Program = program;
        int? spells = CotabProgram.SpellTableBase(program);
        var (names, count) = spells is { } s ? SpellNamesBase(program, s) : (null, 0);
        var words = ItemWordsBase(program);
        var exp = CotabProgram.ExperienceBase(program);
        Offsets = new SotsbProgramOffsets
        {
            Spells = spells,
            SpellNames = names,
            SpellCount = count,
            ItemWords = words?.Base,
            ItemWordCount = words?.Count ?? 0,
            RandomItems = program.RandomItemBase(),
            Experience = exp?.Base,
            ExperienceStride = exp?.Stride ?? 0,
            LevelTables = LevelTables(program),
            ClassesByRace = ClassesByRaceBase(program),
        };
    }

    /// <summary>The program in <paramref name="dir"/>, or null without START.EXE.</summary>
    public static SotsbProgram? Open(DaxGameDirectory dir) =>
        dir.Find("START.EXE") is { } exe
            ? new SotsbProgram(new PorProgram(File.ReadAllBytes(exe), dir.Find("GAME.OVR") is { } o ? File.ReadAllBytes(o) : null))
            : null;

    /// <summary>The program's texts by key (<see cref="SotsbTextCatalog"/>; none unless GAME.OVR is v1.3's), with the
    /// item name words (<see cref="ItemWords"/>) when the catalogue's texts are there.</summary>
    public Dictionary<string, string> Texts()
    {
        var texts = SotsbTextCatalog.Sotsb13.Read(Program);
        if (texts.Count > 0)
            foreach (var (key, word) in ItemWords())
                texts[key] = word;
        return texts;
    }

    /// <summary>The item name words as text keys <c>Item.Word1</c> … (empty words left out; none when not found).</summary>
    public Dictionary<string, string> ItemWords()
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        if (Offsets.ItemWords is { } b)
            for (int w = 1; w <= Offsets.ItemWordCount; w++)
                if (Program.PascalString(b + 21 * w, 20) is { Length: > 0 } s)
                    words[SotsbTextCatalog.ItemWordKey + w] = s;
        return words;
    }

    /// <summary>Spell names 1..<see cref="SotsbProgramOffsets.SpellCount"/> as the program holds them, or null.</summary>
    public List<string>? SpellNames()
    {
        if (Offsets.SpellNames is not { } b)
            return null;
        var names = new List<string>();
        for (int id = 1; id <= Offsets.SpellCount; id++)
            names.Add(Program.PascalString(b + 35 * id, 34) ?? "");
        return names;
    }

    /// <summary>The text window's page prompt (<see cref="PorProgram.PagePrompt"/>), or null.</summary>
    public string? PagePrompt() => Program.PagePrompt();

    // ---- locators ----------------------------------------------------------------------------------------------------

    private static IEnumerable<int> All(byte[] code, byte[] pat)
    {
        for (int i = code.AsSpan().IndexOf(pat); i >= 0;)
        {
            yield return i;
            int next = code.AsSpan(i + 1).IndexOf(pat);
            i = next < 0 ? -1 : i + 1 + next;
        }
    }

    /// <summary>
    /// The DS immediates read right after <paramref name="pat"/> in GAME.OVR (<paramref name="pat"/> ends with the
    /// opcode bytes of the reading instruction), or null unless there is at least one and all agree.
    /// </summary>
    private static int? Agreed(PorProgram p, byte[] pat, Func<byte[], int, bool>? before = null)
    {
        if (p.Overlay is not { } o)
            return null;
        var found = All(o, pat).Where(i => i + pat.Length + 2 <= o.Length && (before is null || before(o, i)))
            .Select(i => (int)BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + pat.Length))).Distinct().ToList();
        return found.Count == 1 ? found[0] : null;
    }

    /// <summary>
    /// The spell names: the base of a <c>mov dx,35 / mul dx / mov di,ax / add di,imm</c> string-array index in GAME.OVR
    /// whose array ends where spell 1's entry starts (names 1..n, then the table, as Curse's with 41-byte names). n =
    /// the ids between them (v1.3: 117, the same bound the slot routine <c>tpov_0164:0000</c> loops to).
    /// </summary>
    public static (int? Base, int Count) SpellNamesBase(PorProgram p, int spells)
    {
        if (p.Overlay is not { } o)
            return (null, 0);
        byte[] pat = [0xBA, 35, 0, 0xF7, 0xE2, 0x8B, 0xF8, 0x81, 0xC7];
        foreach (int i in All(o, pat))
        {
            int b = BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + pat.Length));
            int span = spells + 16 - b;
            if (span > 0 && span % 35 == 0 && span / 35 - 1 is var n and >= 50 and <= 255 && p.PascalString(b + 35, 34) is { Length: > 0 })
                return (b, n);
        }
        return (null, 0);
    }

    /// <summary>
    /// The item name words: the base of the one <c>mov dx,21 / mul dx / mov di,ax / add di,imm / push ds / push di</c>
    /// reader in GAME.OVR, and the words it holds: entries 1..n are string[20]s (empty allowed) and entry n + 1 is not
    /// one (v1.3: 125; the next table follows). Null unless one reader and n ≥ 50.
    /// </summary>
    public static (int Base, int Count)? ItemWordsBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0xBA, 21, 0, 0xF7, 0xE2, 0x8B, 0xF8, 0x81, 0xC7];
        var bases = All(o, pat).Where(i => i + 13 <= o.Length && o[i + 11] == 0x1E && o[i + 12] == 0x57)
            .Select(i => (int)BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + pat.Length))).Distinct().ToList();
        if (bases.Count != 1)
            return null;
        int n = 0;
        while (n < 255 && p.PascalString(bases[0] + 21 * (n + 1), 20) is not null)
            n++;
        return n >= 50 ? (bases[0], n) : null;
    }

    /// <summary>
    /// The race / class list: the immediate of <c>mov al,[di+imm]</c> after <c>mov al,es:[di+6Bh] / cbw / mov dx,0Eh /
    /// mul dx / mov di,ax</c> (with <c>add di,cx</c> for an id; Curse's reader with SotSB's race byte), at least two
    /// readers, all agreeing (v1.3: DS:4DFF, OVR 0x1E1B8, 0x1E23F …).
    /// </summary>
    public static int? ClassesByRaceBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0x26, 0x8A, 0x45, RecordRace, 0x98, 0xBA, 0x0E, 0x00, 0xF7, 0xE2, 0x8B, 0xF8];
        var found = new List<int>();
        foreach (int h in All(o, pat))
        {
            int i = h + pat.Length;
            if (i + 6 <= o.Length && o[i] == 0x03 && o[i + 1] == 0xF9)
                i += 2;
            if (i + 4 <= o.Length && o[i] == 0x8A && o[i + 1] == 0x85)
                found.Add(BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + 2)));
        }
        return found.Count >= 2 && found.Distinct().Count() == 1 ? found[0] : null;
    }

    /// <summary>
    /// The level-stats tables, each the agreed immediate of its readers in GAME.OVR (v1.3 unit <c>tpov_0164</c>):
    /// THAC0 <c>cbw / mov dx,13h / mul dx / mov di,ax / add di,cx / mov al,[di+imm]</c> (OVR 0x3C1E2 …: DS:4C0C);
    /// saves <c>cbw / mov dx,5Ah / mul dx / mov di,ax / add di,cx / add di,bx / mov dl,[di+imm]</c> (OVR 0x3C700 …:
    /// DS:5592); thief race <c>mov al,es:[di+6Bh] / cbw / mov di,ax / mov cl,3 / shl di,cl / add di,dx / mov
    /// al,[di+imm]</c> (OVR 0x3C99A: DS:4D3D); thief base the same index from a local, not the record (DS:4CAD);
    /// thief Dexterity <c>mov al,es:[di+17h] / xor ah,ah / mov dx,5 / mul dx / mov di,ax / add di,cx / mov
    /// al,[di+imm]</c> (OVR 0x3CA5A: DS:4D48); the slot gains <c>cbw / mov dx,7 / mul dx / mov di,ax / add di,cx / mov
    /// dl,[di+imm]</c>, four tables (DS:50A1, 52D2, 538D, 5448). Null when one is not found.
    /// </summary>
    public static SotsbLevelTables? LevelTables(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] shl = [0x98, 0x8B, 0xF8, 0xB1, 0x03, 0xD3, 0xE7, 0x03, 0xFA, 0x8A, 0x85];
        bool fromRecord(byte[] b, int i) => i >= 4 && b[i - 4] == 0x26 && b[i - 3] == 0x8A && b[i - 2] == 0x45 && b[i - 1] == RecordRace;
        if (Agreed(p, [0x98, 0xBA, 0x13, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x8A, 0x85]) is not { } thac0
            || Agreed(p, [0x98, 0xBA, 0x5A, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x03, 0xFB, 0x8A, 0x95]) is not { } saves
            || Agreed(p, shl, fromRecord) is not { } race
            || Agreed(p, shl, (b, i) => !fromRecord(b, i) && i >= 3 && b[i - 3] == 0x8A && b[i - 2] == 0x46) is not { } thief
            || Agreed(p, [0x26, 0x8A, 0x45, 0x17, 0x30, 0xE4, 0xBA, 0x05, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x8A, 0x85]) is not { } dex)
            return null;
        byte[] slot = [0x98, 0xBA, 0x07, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x8A, 0x95];
        var slots = All(o, slot).Select(i => (int)BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + slot.Length)))
            .Distinct().Order().ToArray();
        return new SotsbLevelTables(thac0, saves, thief, race, dex, slots);
    }
}
