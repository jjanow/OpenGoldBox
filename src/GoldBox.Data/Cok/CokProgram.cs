using System.Buffers.Binary;
using GoldBox.Data.Cotab;
using GoldBox.Data.Por;
using GoldBox.Data.Sotsb;

namespace GoldBox.Data.Cok;

/// <summary>
/// DS offsets of CoK's program tables (docs/re/cok-program-tables.md), each found through the code in GAME.OVR that
/// reads it (null when not found). v1.2's offsets in the comments.
/// </summary>
public sealed record CokProgramOffsets
{
    /// <summary>The spell table: 16-byte entries, spell id × 16 (DS:31B3).</summary>
    public int? Spells { get; init; }
    /// <summary>The spell names: string[40] array, id × 41 (DS:2077, Curse's shape), and the ids it holds (107).</summary>
    public int? SpellNames { get; init; }
    public int SpellCount { get; init; }
    /// <summary>The item name words: string[20] array, word × 21 (DS:1390), and the words it holds (125).</summary>
    public int? ItemWords { get; init; }
    public int ItemWordCount { get; init; }
    public int? RandomItems { get; init; }
    /// <summary>The experience table (row 0's level 0; DS:3C65) and its bytes per row (0x63): ten rows, not classes.</summary>
    public int? Experience { get; init; }
    public int ExperienceStride { get; init; }
    /// <summary>The level-stats tables (<see cref="CokProgram.LevelTables"/>), or null.</summary>
    public CokLevelTables? LevelTables { get; init; }
    /// <summary>The race / class list (race × 15: count, class ids; DS:3A50), races 0..6 in CoK's codes.</summary>
    public int? ClassesByRace { get; init; }
    /// <summary>The AI's step pattern table (5 × row + attempt, as PoR's; DS:0396).</summary>
    public int? AiSteps { get; init; }
    /// <summary>The combat map's tables other than the placement ones (SotSB's readers: directions DS:1ED6, terrain
    /// DS:1EE4, icon cells DS:1FE4, feature steps DS:042A), or null. Not written yet: the placement tables are not
    /// located (<c>[?]</c>).</summary>
    public SotsbCombatMapTables? CombatMapTables { get; init; }
    /// <summary>The cleric's known-spell lists (spell level × 10 + i, i 1..10, spell levels 1..4, ids, 0 ends; DS:4230).
    /// Not written to a rules file (no document has the shape yet).</summary>
    public int? ClericSpellLists { get; init; }
    /// <summary>The Constitution hit-point class table (8 bytes by class 0..7, knight last; DS:3903, v1.2: 10 15 10 10
    /// 11 12 11 10): the level from which a class gains no more Constitution hit points, Curse's DS:3EBB
    /// (<c>FightKit.CotabClassLevels</c>) with the knight's byte. Its reader is the ability recalculation
    /// <c>tpov_00db:1743</c>'s Constitution branch and its nested <c>:1628</c> (Curse's <c>tpov_00e3:17be</c>), which
    /// differs from Curse's (the fighter-type rows are classes 2, 4, 7, not 2, 3, 4; the ranger's extra level tests rec
    /// 0x105): Curse's <c>CotabAbilities.ConstitutionHitPoints</c> does not fit, so a CoK kit leaves
    /// <c>CotabClassLevels</c> null until that routine is ported (docs/re/cok-program-tables.md section 2).</summary>
    public int? ClassLevels { get; init; }
}

/// <summary>
/// DS offsets of the tables CoK's level-stats unit <c>tpov_00f7</c> reads (docs/re/cok-program-tables.md section 2):
/// THAC0 (class × 13 + level), saves (class × 0x3C + level × 5 + save), thief base (level × 8 + skill), thief race
/// (race × 8 + skill), thief Dexterity (Dexterity × 5 + skill), and the slot gains (experience row × 0x63 + level × 5 +
/// spell level: the tails of the experience rows, as Curse's, indexed by the row, not the class).
/// </summary>
public sealed record CokLevelTables(int Thac0, int Saves, int ThiefBase, int ThiefRace, int ThiefDex, int SlotGains);

/// <summary>
/// Champions of Krynn DOS v1.2's program tables and texts (docs/re/cok-program-tables.md): a locator over the shared
/// program reader <see cref="PorProgram"/> (EXEPACK, data segment, overlay strings). Each table is found through the
/// code that reads it. Nothing of the program is in our code.
/// </summary>
public sealed class CokProgram
{
    /// <summary>CoK's record offset of the race byte (Curse 0x74, SotSB 0x6B; docs/re/cok-records.md).</summary>
    public const int RecordRace = 0x5A;

    /// <summary>The experience rows that carry spell-slot gains (<c>tpov_00e6:371e</c>'s rows: 0 / 1 the cleric by deity,
    /// 3..5 the knight by order, 6 the ranger, 7 / 8 the mage by robe; 2 fighter and 9 thief have none).</summary>
    public static readonly IReadOnlyList<int> SlotGainRows = [0, 1, 3, 4, 5, 6, 7, 8];

    public PorProgram Program { get; }
    public CokProgramOffsets Offsets { get; }

    public CokProgram(PorProgram program)
    {
        Program = program;
        int? spells = SpellTableBase(program);
        var (names, count) = spells is { } s ? CotabProgram.SpellNamesBase(program, s) : (null, 0);
        var words = SotsbProgram.ItemWordsBase(program);
        var exp = CotabProgram.ExperienceBase(program);
        Offsets = new CokProgramOffsets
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
            AiSteps = AiStepsBase(program),
            CombatMapTables = SotsbProgram.CombatMapTables(program),
            ClericSpellLists = Agreed(program, [0x98, 0xBA, 0x0A, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x8A, 0x85],
                (b, i) => i >= 3 && b[i - 3] == 0x8A && b[i - 2] == 0x46),
            ClassLevels = ClassLevelsBase(program),
        };
    }

    /// <summary>The program in <paramref name="dir"/>, or null without START.EXE.</summary>
    public static CokProgram? Open(DaxGameDirectory dir) =>
        dir.Find("START.EXE") is { } exe
            ? new CokProgram(new PorProgram(File.ReadAllBytes(exe), dir.Find("GAME.OVR") is { } o ? File.ReadAllBytes(o) : null))
            : null;

    /// <summary>The item name words, keyed as Curse's and SotSB's (<see cref="CotabTextCatalog.ItemWordKey"/> + word).</summary>
    public Dictionary<string, string> ItemWords()
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        if (Offsets.ItemWords is { } b)
            for (int w = 1; w <= Offsets.ItemWordCount; w++)
                if (Program.PascalString(b + 21 * w, 20) is { Length: > 0 } s)
                    words[CotabTextCatalog.ItemWordKey + w] = s;
        return words;
    }

    /// <summary>Spell names 1..<see cref="CokProgramOffsets.SpellCount"/> (empty for the ids without one), or null.</summary>
    public List<string>? SpellNames()
    {
        if (Offsets.SpellNames is not { } b)
            return null;
        var names = new List<string>();
        for (int id = 1; id <= Offsets.SpellCount; id++)
            names.Add(Program.PascalString(b + 41 * id, 40) ?? "");
        return names;
    }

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

    /// <summary>The DS immediates read right after <paramref name="pat"/> in GAME.OVR, or null unless there are at least
    /// <paramref name="min"/> readers and all agree.</summary>
    private static int? Agreed(PorProgram p, byte[] pat, Func<byte[], int, bool>? before = null, int min = 1)
    {
        if (p.Overlay is not { } o)
            return null;
        var hits = All(o, pat).Where(i => i + pat.Length + 2 <= o.Length && (before is null || before(o, i))).ToList();
        var found = hits.Select(i => (int)BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + pat.Length))).Distinct().ToList();
        return hits.Count >= min && found.Count == 1 ? found[0] : null;
    }

    /// <summary>
    /// The spell table: the field readers <c>xor ah,ah / mov di,ax / mov cl,4 / shl di,cl / mov al,[di+imm]</c> (or
    /// <c>cmp byte [di+imm],n</c>) in GAME.OVR (<c>tpov_008e</c>, <c>tpov_00a3</c> …): their immediates inside the data
    /// segment (the ITEMS table's readers have the same form with BSS offsets) are fields 0..15 of one table; the
    /// lowest is field 0 (DS:31B3). Null unless all lie within 16 bytes of it.
    /// </summary>
    public static int? SpellTableBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        var imms = new HashSet<int>();
        foreach (var pat in new byte[][]
                 {
                     [0x30, 0xE4, 0x8B, 0xF8, 0xB1, 0x04, 0xD3, 0xE7, 0x8A, 0x85],
                     [0x30, 0xE4, 0x8B, 0xF8, 0xB1, 0x04, 0xD3, 0xE7, 0x80, 0xBD],
                 })
            foreach (int i in All(o, pat))
                if (i + pat.Length + 2 <= o.Length && BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + pat.Length)) is var v
                    && v < p.Ds.Length)
                    imms.Add(v);
        if (imms.Count == 0)
            return null;
        int b = imms.Min();
        return imms.All(v => v < b + 16) && imms.Contains(b) ? b : null;
    }

    /// <summary>
    /// The race / class list: the immediate of <c>mov al,[di+imm]</c> after <c>mov al,es:[di+5Ah] / cbw / mov dx,0Fh /
    /// mul dx / mov di,ax</c> (with <c>add di,cx</c> for an id; Curse's reader with CoK's race byte and 15-byte rows),
    /// at least two readers, all agreeing (DS:3A50; OVR 0x20CF1, 0x20D76, 0x20E5E in the creation routine
    /// <c>tpov_00a4:06dd</c>).
    /// </summary>
    public static int? ClassesByRaceBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0x26, 0x8A, 0x45, RecordRace, 0x98, 0xBA, 0x0F, 0x00, 0xF7, 0xE2, 0x8B, 0xF8];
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
    /// The AI's step pattern table: the immediate of <c>mov al,es:[di+15h] / xor ah,ah / mov di,ax / mov si,di / shl
    /// di,1 / shl di,1 / add di,si / add di,dx / mov al,[di+imm]</c> (5 × combat record +0x15 + attempt, PoR's index),
    /// at least two readers, all agreeing (DS:0396; OVR 0xCC92, 0xD0AA).
    /// </summary>
    public static int? AiStepsBase(PorProgram p) =>
        Agreed(p, [0x26, 0x8A, 0x45, 0x15, 0x30, 0xE4, 0x8B, 0xF8, 0x8B, 0xF7, 0xD1, 0xE7, 0xD1, 0xE7, 0x01, 0xF7, 0x03, 0xFA,
            0x8A, 0x85], min: 2);

    /// <summary>
    /// The Constitution hit-point class table: the immediate of <c>mov al,[bp+0Ah] / cbw / mov di,ax / mov al,[di+imm] /
    /// cmp al,[bp+8]</c> (the class argument's row against the level argument), the only reader being
    /// <c>tpov_00db:1628</c> (OVR: DS:3903).
    /// </summary>
    public static int? ClassLevelsBase(PorProgram p) =>
        Agreed(p, [0x8A, 0x46, 0x0A, 0x98, 0x8B, 0xF8, 0x8A, 0x85],
            (b, i) => i + 13 <= b.Length && b[i + 10] == 0x3A && b[i + 11] == 0x46 && b[i + 12] == 0x08);

    /// <summary>
    /// The level-stats tables, each the agreed immediate of its readers in GAME.OVR (unit <c>tpov_00f7</c>, Curse's
    /// readers with CoK's record offsets): THAC0 <c>cbw / mov dx,0Dh / mul dx / mov di,ax / add di,cx / mov al,[di+imm]</c>
    /// (OVR 0x3A380 …: DS:3882); saves <c>cbw / mov dx,3Ch / mul dx / mov di,ax / add di,cx / add di,bx / mov
    /// dl,[di+imm]</c> (OVR 0x3A885 …: DS:4056); thief race <c>mov al,es:[di+5Ah] / cbw / mov di,ax / mov cl,3 / shl
    /// di,cl / add di,dx / mov al,[di+imm]</c> (OVR 0x3ABFC, 0x3AC51: DS:3970); thief base the same index from a local
    /// (DS:3908); thief Dexterity <c>mov al,es:[di+17h] / xor ah,ah / mov di,ax / mov si,di / shl di,1 / shl di,1 / add
    /// di,si / add di,dx / mov al,[di+imm]</c> (OVR 0x3ACAF: DS:397B); the slot gains <c>cbw / mov dx,63h / mul dx / mov
    /// di,ax / add di,cx / add di,bx / mov dl,[di+imm]</c> (row × 0x63 + level × 5 + spell level; OVR 0x39FCF …:
    /// DS:3C8E). Null when one is not found.
    /// </summary>
    public static CokLevelTables? LevelTables(PorProgram p)
    {
        byte[] shl = [0x98, 0x8B, 0xF8, 0xB1, 0x03, 0xD3, 0xE7, 0x03, 0xFA, 0x8A, 0x85];
        bool fromRecord(byte[] b, int i) => i >= 4 && b[i - 4] == 0x26 && b[i - 3] == 0x8A && b[i - 2] == 0x45 && b[i - 1] == RecordRace;
        bool fromLocal(byte[] b, int i) => i >= 3 && b[i - 3] == 0x8A && b[i - 2] == 0x46;
        // THAC0: the class comes from a local (mov al,[bp-n]); OVR 0x160F7 multiplies another byte by 13 (DS:0444).
        if (Agreed(p, [0x98, 0xBA, 0x0D, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x8A, 0x85], fromLocal, min: 2) is not { } thac0
            || Agreed(p, [0x98, 0xBA, 0x3C, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x03, 0xFB, 0x8A, 0x95]) is not { } saves
            || Agreed(p, shl, fromRecord) is not { } race
            || Agreed(p, shl, fromLocal) is not { } thief
            || Agreed(p, [0x26, 0x8A, 0x45, 0x17, 0x30, 0xE4, 0x8B, 0xF8, 0x8B, 0xF7, 0xD1, 0xE7, 0xD1, 0xE7, 0x01, 0xF7, 0x03,
                0xFA, 0x8A, 0x85]) is not { } dex
            || Agreed(p, [0x98, 0xBA, 0x63, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x03, 0xFB, 0x8A, 0x95]) is not { } slots)
            return null;
        return new CokLevelTables(thac0, saves, thief, race, dex, slots);
    }
}
