using System.Buffers.Binary;
using GoldBox.Data.Cotab;
using GoldBox.Data.Por;

namespace GoldBox.Data.Pod;

/// <summary>
/// DS offsets of the tables the level-stats unit <c>tpov_0102</c> reads (docs/re/pod-program-tables.md section 4): THAC0
/// (class × 0x16 + level, levels capped at 21; <c>:02f5</c> keeps the classes' highest), saves (class × 0x69 + level × 5
/// + save, capped at 21; <c>:0738</c> keeps the lowest), thief base (level × 8 + skill, capped at 18), thief race (race
/// × 8 + skill) and thief Dexterity (Dexterity × 5 + skill, skills 1..5; <c>:0970</c>), and the spell-slot tables by
/// class (level × 9 + spell level, levels capped at 29; <c>:0594</c> cleric, <c>:0000</c> paladin, ranger, magic-user):
/// whole slot counts, each 0x26 bytes into its class's experience row.
/// </summary>
public sealed record PodLevelTables(int Thac0, int Saves, int ThiefBase, int ThiefRace, int ThiefDex,
    IReadOnlyList<(int Class, int DsOffset)> SlotTables);

/// <summary>DS offsets of PoD's program tables, each found through the code that reads it (null when not found).</summary>
public sealed record PodProgramOffsets
{
    /// <summary>The spell table: 16-byte entries, id × 16 (v1.10: DS:651A).</summary>
    public int? Spells { get; init; }
    /// <summary>The spell names: string[34], id × 35 (v1.10: DS:53CD), ids 1..<see cref="SpellCount"/> (126: the array ends
    /// where spell 1's table entry starts).</summary>
    public int? SpellNames { get; init; }
    public int SpellCount { get; init; }
    /// <summary>The item name words: string[20], word × 21 (v1.10: DS:333F), words 1..<see cref="ItemWordCount"/>.</summary>
    public int? ItemWords { get; init; }
    public int ItemWordCount { get; init; }
    /// <summary>The experience table (class 0's level 0; v1.10: DS:71AE), its bytes per class (0x12D) and the per-level
    /// increments past level 11 (class × 4; v1.10: DS:6EDB).</summary>
    public int? Experience { get; init; }
    public int ExperienceStride { get; init; }
    public int? ExperienceIncrements { get; init; }
    public PodLevelTables? LevelTables { get; init; }
    /// <summary>The race / class list (race × 14: count, class ids; v1.10: DS:6F57), races 0..5 in PoD's codes.</summary>
    public int? ClassesByRace { get; init; }
    /// <summary>The AI's step pattern table (5 × combat record +0x14 + attempt; v1.10: DS:08E8, the same bytes as
    /// SotSB's DS:032C).</summary>
    public int? AiSteps { get; init; }
    /// <summary>The combat map's tables (<see cref="CombatMapOffsets.Pod110"/> in v1.10), read from their readers'
    /// immediates (<see cref="PodProgram.CombatMapAt"/>).</summary>
    public CombatMapOffsets? CombatMap { get; init; }
    /// <summary>The turn-undead table (row × 11 + level, signed; v1.10: DS:09FB), from its reader <c>tpov_00a1:11ef</c>
    /// (<see cref="PodProgram.TurnUndeadBase"/>).</summary>
    public int? TurnUndead { get; init; }
}

/// <summary>
/// Pools of Darkness DOS v1.10's program tables and texts (docs/re/pod-program-tables.md): a locator over the shared
/// program reader <see cref="PorProgram"/> (GAME.EXE, EXEPACK; its data segment, paragraph 0x9E7; GAME.OVR). Each table
/// is found through the code that reads it; the texts come from <see cref="PodTextCatalog"/>. Nothing of the program is
/// in our code.
/// </summary>
public sealed class PodProgram
{
    /// <summary>PoD's record offset of the race byte (read by the race / class list's and the thief tables' readers).</summary>
    public const int RecordRace = 0xAD;

    /// <summary>v1.10's data segment in the unpacked GAME.EXE image (paragraph 0x9E7).</summary>
    public const int DataSegmentImage = 0x9E70;

    public PorProgram Program { get; }
    public PodProgramOffsets Offsets { get; }

    public PodProgram(PorProgram program)
    {
        Program = program;
        var exp = ExperienceBase(program);
        int? names = UniqueIndexed(program, 35, addDi: true);
        int? words = UniqueIndexed(program, 21, addDi: true);
        int? spells = CotabProgram.SpellTableBase(program);
        Offsets = new PodProgramOffsets
        {
            Spells = spells,
            SpellNames = names,
            // the names end where spell 1's table entry starts (names 1..n, then the table, as PoR's and Curse's)
            SpellCount = names is { } n && spells is { } sp && (sp + 16 - n) % 35 == 0 ? (sp + 16 - n) / 35 - 1 : 0,
            ItemWords = words,
            ItemWordCount = words is { } w ? StringCount(program, w, 21) : 0,
            Experience = exp?.Base,
            ExperienceStride = exp?.Stride ?? 0,
            ExperienceIncrements = exp is not null ? IncrementsBase(program) : null,
            LevelTables = exp is { } e ? LevelTables(program, e.Base, e.Stride) : null,
            ClassesByRace = UniqueIndexed(program, 14, addDi: false),
            AiSteps = AiStepsBase(program),
            CombatMap = CombatMapAt(program),
            TurnUndead = TurnUndeadBase(program),
        };
    }

    /// <summary>The program in <paramref name="gameDir"/> (GAME.EXE and GAME.OVR, any case), or null without GAME.EXE.</summary>
    public static PodProgram? Open(string gameDir)
    {
        string? Find(string name) => Directory.Exists(gameDir)
            ? Directory.EnumerateFiles(gameDir).FirstOrDefault(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase))
            : null;
        if (Find("GAME.EXE") is not { } exe)
            return null;
        return new PodProgram(new PorProgram(File.ReadAllBytes(exe), Find("GAME.OVR") is { } o ? File.ReadAllBytes(o) : null));
    }

    /// <summary>
    /// PoD's recalculations (<see cref="Core.Game.PodRecalc"/>: PoD <c>tpov_00e2:186e</c>, <c>tpov_00ec:0ebf</c>,
    /// <c>tpov_0102:02f5</c>, the heal <c>tpov_00e2:212c</c>) on this program's data segment with <paramref name="items"/>
    /// (the <c>ITEMS</c> file, 2048 bytes) at DS:94D6, or null when the level tables are not at v1.10's offsets.
    /// </summary>
    public Core.Game.PodRecalc? Recalc(ReadOnlySpan<byte> items) =>
        Offsets.LevelTables is { Thac0: Core.Game.PodRecalc.Thac0, Saves: Core.Game.PodRecalc.Saves,
            ThiefBase: Core.Game.PodRecalc.ThiefBase, ThiefRace: Core.Game.PodRecalc.ThiefRace,
            ThiefDex: Core.Game.PodRecalc.ThiefDex }
        && Offsets.Spells == Core.Game.PodRecalc.Spells
            ? Core.Game.PodRecalc.WithItems(Program.Ds, items)
            : null;

    /// <summary>The recalculations of the PoD game folder <paramref name="gameDir"/> (GAME.EXE, GAME.OVR, ITEMS), or
    /// null when one is missing or the tables are elsewhere.</summary>
    public static Core.Game.PodRecalc? RecalcFor(string gameDir)
    {
        if (Open(gameDir) is not { } p || !Directory.Exists(gameDir))
            return null;
        var items = Directory.EnumerateFiles(gameDir).FirstOrDefault(f => Path.GetFileName(f).Equals("ITEMS", StringComparison.OrdinalIgnoreCase));
        return items is null ? null : p.Recalc(File.ReadAllBytes(items));
    }

    /// <summary>The recalculations for <paramref name="content"/>: a PoD game folder's (<see cref="RecalcFor(string)"/>:
    /// GAME.EXE's data segment and ITEMS) or an imported module's (its rules files, <c>rules/recalc.json</c> and item
    /// types: <see cref="PodRecalcRules"/>); null for another game or when the tables are not there.</summary>
    public static Core.Game.PodRecalc? RecalcFor(Games.IGameContent content) =>
        SegmentFor(content) is { } ds ? new Core.Game.PodRecalc(ds, TablesOf(content)) : null;

    private static Core.Game.PodTables TablesOf(Games.IGameContent content) =>
        content.Game == Games.GameProfiles.Dqk ? Core.Game.PodTables.Dqk : Core.Game.PodTables.Pod;

    /// <summary>PoD's training (<see cref="Core.Game.PodTraining"/>, PoD <c>tpov_0075:4638</c>, the experience
    /// <c>tpov_0102:12d1</c>) on <paramref name="content"/>'s segment (<see cref="SegmentFor"/>), or null as there.</summary>
    public static Core.Game.PodTraining? TrainingFor(Games.IGameContent content, bool faithful = false) =>
        SegmentFor(content) is { } ds ? new Core.Game.PodTraining(ds, TablesOf(content)) { CutBeforeQuestion = faithful, FaithfulConDivision = faithful } : null;

    /// <summary>The data segment the recalculations and the training read: a PoD game folder's program DS with ITEMS
    /// at DS:94D6 (as PoD's start-up <c>tpov_0079:0837</c> loads it), or an imported module's rebuilt one
    /// (<see cref="PodRecalcRules"/>); null for another game, a folder without GAME.EXE or ITEMS, a module without
    /// the files, or tables not at v1.10's offsets.</summary>
    public static byte[]? SegmentFor(Games.IGameContent content)
    {
        if (content.Game == Games.GameProfiles.Dqk)
            return Dqk.DqkRules.SegmentOf(content);
        if (content.Game != Games.GameProfiles.Pod)
            return null;
        if (content is Module.GameModule m)
            return PodRecalcRules.SegmentOf(m);
        if (content is not DaxGameDirectory dir || Open(dir.Root) is not { } p || p.Recalc([]) is null
            || dir.Find("ITEMS") is not { } items)
            return null;
        var ds = new byte[0x10000];
        p.Program.Ds[..Math.Min(p.Program.Ds.Length, ds.Length)].CopyTo(ds);
        var b = File.ReadAllBytes(items);
        b.AsSpan(0, Math.Min(b.Length, Core.Game.PodRecalc.ItemTableSize)).CopyTo(ds.AsSpan(Core.Game.PodRecalc.ItemTable));
        return ds;
    }

    // ---- locators ------------------------------------------------------------------------------------------------

    /// <summary>
    /// The combat map's tables: the immediates of <c>mov al,[di+imm]</c> (8A 85) at their readers' places in v1.10's
    /// GAME.OVR (only that overlay, by its size), the readers of a table's other bytes agreeing: directions
    /// <c>tpov_0065:0142</c> (x) / <c>:0157</c> (y = x + 9); terrain <c>tpov_005f:13c3</c> (byte 0),
    /// <c>tpov_0130:0451</c> / <c>:04d1</c> (bytes 1, 2), <c>tpov_0135:0163</c> (byte 3); icon cells <c>tpov_0135:0029</c> /
    /// <c>:004a</c> (dx, dy); ring direction <c>tpov_0065:150b</c>, ring start <c>:1257</c>, arena direction <c>:0fe2</c>,
    /// start x / y <c>:12d2</c> / <c>:1304</c>, row bands <c>:178d</c> / <c>:17b0</c> (+1), the wilderness class
    /// <c>:0730</c> (PoD, docs/re/pod-combat.md section 2). Null when an opcode or an agreement fails.
    /// </summary>
    public static CombatMapOffsets? CombatMapAt(PorProgram p)
    {
        if (p.Overlay is not { Length: PodTextCatalog.V110OverlaySize } o)
            return null;
        int? Imm(int at) => o[at] == 0x8A && o[at + 1] == 0x85 ? BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(at + 2)) : null;
        if (Imm(0xB828) is not { } dir || Imm(0xB83D) != dir + 9
            || Imm(0x962D) is not { } terrain || Imm(0x3DD96) != terrain + 1 || Imm(0x3DE16) != terrain + 2 || Imm(0x3E658) != terrain + 3
            || Imm(0x3E51E) is not { } icon || Imm(0x3E53F) != icon + 1
            || Imm(0xCBF1) is not { } ringDir || Imm(0xC93D) is not { } ringStart || Imm(0xC6C8) is not { } quad
            || Imm(0xC9B8) is not { } sx || Imm(0xC9EA) is not { } sy || Imm(0xCE73) is not { } band || Imm(0xCE96) != band + 1
            || Imm(0xBE16) is not { } wildClass)
            return null;
        return new CombatMapOffsets(dir, terrain, icon, ringDir, ringStart, quad, sx, sy, band, null)
        {
            TerrainCount = CombatMapOffsets.Pod110.TerrainCount, WildClass = wildClass, IconCells = CombatMapOffsets.Pod110.IconCells,
        };
    }

    private static IEnumerable<int> All(byte[] code, ReadOnlyMemory<byte> pat)
    {
        int i = code.AsSpan().IndexOf(pat.Span);
        while (i >= 0)
        {
            yield return i;
            int next = code.AsSpan(i + 1).IndexOf(pat.Span);
            i = next < 0 ? -1 : i + 1 + next;
        }
    }

    /// <summary>
    /// The DS immediates of every <c>mov dx,stride / mul dx / mov di,ax</c> [up to two <c>add di,cx|bx|dx</c>] followed by a
    /// <c>[di+imm]</c> operand (<paramref name="addDi"/> false: an <c>mov/cmp/add r8|r16,[di+imm]</c>) or by <c>add di,imm</c>
    /// (<paramref name="addDi"/> true: a string array's base) in GAME.OVR, with the offset of each reader.
    /// </summary>
    public static List<(int At, int Imm)> IndexedReads(PorProgram p, int stride, bool addDi)
    {
        var found = new List<(int, int)>();
        if (p.Overlay is not { } o)
            return found;
        byte[] pat = [0xBA, (byte)stride, (byte)(stride >> 8), 0xF7, 0xE2, 0x8B, 0xF8];
        foreach (int h in All(o, pat))
        {
            int i = h + pat.Length;
            for (int k = 0; k < 2 && i + 2 <= o.Length && o[i] == 0x03 && o[i + 1] is 0xF9 or 0xFB or 0xFA; k++)
                i += 2;
            if (i + 4 > o.Length)
                continue;
            if (addDi)
            {
                if (o[i] == 0x81 && o[i + 1] == 0xC7)
                    found.Add((h, BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + 2))));
            }
            else if (o[i] is 0x8A or 0x8B or 0x80 or 0x88 or 0x02 or 0x3A && (o[i + 1] & 0xC7) == 0x85)
                found.Add((h, BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + 2))));
        }
        return found;
    }

    /// <summary>The one DS immediate <see cref="IndexedReads"/> gives for <paramref name="stride"/>, or null.</summary>
    private static int? UniqueIndexed(PorProgram p, int stride, bool addDi)
    {
        var imms = IndexedReads(p, stride, addDi).Select(r => r.Imm).Distinct().ToList();
        return imms.Count == 1 ? imms[0] : null;
    }

    /// <summary>The last id of the string array at <paramref name="b"/> that names something: the entries 1.. are read
    /// while they are strings of the entry size, and trailing empty ones are not counted (v1.10's item words: 125, before
    /// two empty entries and other data; the reader's own bound is not read: machine, s193).</summary>
    private static int StringCount(PorProgram p, int b, int size)
    {
        int last = 0;
        for (int id = 1; b + size * (id + 1) <= p.Ds.Length && p.PascalString(b + size * id, size - 1) is { } s; id++)
            if (s.Length > 0)
                last = id;
        return last;
    }

    /// <summary>The turn-undead table's base: the one <c>[di+imm]</c> read of the creature's row (+0x13A) × 11 + level
    /// in GAME.OVR (PoD <c>tpov_00a1:11ef</c>, v1.10 DS:09FB), or null unless exactly one is found.</summary>
    public static int? TurnUndeadBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        // PoD tpov_00a1:11e0: mov al,es:[di+13Ah] / cbw / mov dx,0Bh / mul dx / mov di,ax / add di,cx / mov al,[di+imm]
        // (the creature's row × 11 + the level, the turning tpov_00a1:10d8)
        byte[] pat = [0x26, 0x8A, 0x85, 0x3A, 0x01, 0x98, 0xBA, 0x0B, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x8A, 0x85];
        var found = All(o, pat).Where(h => h + pat.Length + 2 <= o.Length)
            .Select(h => (int)BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(h + pat.Length))).ToList();
        return found.Count == 1 ? found[0] : null;
    }

    /// <summary>
    /// The AI's step pattern table: the immediate of <c>mov al,es:[di+14h] / xor ah,ah / mov di,ax / mov si,di / shl
    /// di,1 / shl di,1 / add di,si / add di,dx / mov al,[di+imm]</c> (5 × combat record +0x14 + attempt: PoR's form with
    /// the record offset moved from +0x15; <c>tpov_0062:0602</c>, <c>:0a10</c>), at least two readers, all agreeing
    /// (v1.10: DS:08E8).
    /// </summary>
    public static int? AiStepsBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0x26, 0x8A, 0x45, 0x14, 0x30, 0xE4, 0x8B, 0xF8, 0x8B, 0xF7, 0xD1, 0xE7, 0xD1, 0xE7, 0x01, 0xF7, 0x03, 0xFA, 0x8A, 0x85];
        var found = All(o, pat).Where(h => h + pat.Length + 2 <= o.Length)
            .Select(h => (int)BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(h + pat.Length))).ToList();
        return found.Count >= 2 && found.Distinct().Count() == 1 ? found[0] : null;
    }

    /// <summary>
    /// The experience table: the <c>[di+imm]</c> reads of <c>mov dx,stride / mul dx / mov di,ax / add di,cx / mov
    /// ax,[di+imm]</c> with the stride whose reads are only the table (level × 4, <c>tpov_0102:12d1</c>,
    /// <c>tpov_007c:26bf</c>) and level 11's longint (<c>tpov_0102:1344</c>, the base for levels 12..40): v1.10 0x12D,
    /// DS:71AE and DS:71DA. Null unless exactly those two offsets, 0x2C apart, are read.
    /// </summary>
    public static (int Base, int Stride)? ExperienceBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        var found = new HashSet<(int Base, int Stride)>();
        byte[] pat = [0xF7, 0xE2, 0x8B, 0xF8];
        foreach (int h in All(o, pat))
        {
            if (h < 3 || o[h - 3] != 0xBA || o[h - 1] != 0x01)
                continue;
            int stride = o[h - 2] | 0x100;
            int i = h + pat.Length;
            if (i + 2 <= o.Length && o[i] == 0x03 && o[i + 1] == 0xF9)
                i += 2;
            if (i + 8 <= o.Length && o[i] == 0x8B && o[i + 1] == 0x85 && o[i + 4] == 0x8B && o[i + 5] == 0x95)
                found.Add((BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + 2)), stride));
        }
        if (found.Select(f => f.Stride).Distinct().Count() != 1 || found.Count != 2)
            return null;
        var lo = found.MinBy(f => f.Base);
        return found.Contains((lo.Base + 4 * 11, lo.Stride)) ? lo : null;
    }

    /// <summary>
    /// The per-level experience past level 11: the dword read <c>shl di,1 / shl di,1 / mov cx,[di+imm] / mov
    /// bx,[di+imm+2]</c> (class × 4) right before the <c>mov dx,stride</c> of the level-11 read (<c>tpov_0102:131f</c>;
    /// v1.10 DS:6EDB). Null unless found once.
    /// </summary>
    public static int? IncrementsBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0xD1, 0xE7, 0xD1, 0xE7, 0x8B, 0x8D];
        var found = new List<int>();
        foreach (int h in All(o, pat))
        {
            int i = h + pat.Length;
            if (i + 6 > o.Length || o[i + 2] != 0x8B || o[i + 3] != 0x9D)
                continue;
            int imm = BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i));
            if (BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + 4)) != imm + 2)
                continue;
            var tail = o.AsSpan(i, Math.Min(0x30, o.Length - i));
            if (tail.IndexOf((ReadOnlySpan<byte>)[0xBA, 0x2D, 0x01, 0xF7, 0xE2]) >= 0)
                found.Add(imm);
        }
        return found.Count == 1 ? found[0] : null;
    }

    /// <summary>
    /// The level-stats tables (<see cref="PodLevelTables"/>): THAC0 and saves as the one immediate of their strides' readers
    /// (0x16, 0x69); the thief tables from <c>tpov_0102:0970</c>: the race test <c>mov cl,3 / shl di,cl / add di,dx /
    /// cmp byte [di+imm],0</c> (found once) gives the race table, the other <c>mov al,[di+imm]</c> of that form the level
    /// table (the race table must follow level 18's row), and <c>mov si,di / shl di,1 / shl di,1 / add di,si / add di,dx /
    /// mov al,[di+imm]</c> after it the Dexterity table; the slot tables are the stride-9 reads that lie 0x26 bytes into a
    /// class's experience row. Null when one is not found.
    /// </summary>
    public static PodLevelTables? LevelTables(PorProgram p, int experience, int stride)
    {
        if (p.Overlay is not { } o || UniqueIndexed(p, 0x16, false) is not { } thac0 || UniqueIndexed(p, 0x69, false) is not { } saves)
            return null;
        byte[] shl3 = [0xB1, 0x03, 0xD3, 0xE7, 0x03, 0xFA];
        var raceTests = All(o, shl3).Where(h => h + 10 <= o.Length && o[h + 6] == 0x80 && o[h + 7] == 0xBD && o[h + 10] == 0).ToList();
        if (raceTests.Count != 1)
            return null;
        int race = BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(raceTests[0] + 8));
        var unit = raceTests[0];
        var levels = All(o, shl3).Where(h => Math.Abs(h - unit) < 0x200 && o[h + 6] == 0x8A && o[h + 7] == 0x85)
            .Select(h => (int)BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(h + 8))).Where(v => v != race).Distinct().ToList();
        if (levels.Count != 1 || levels[0] + 8 * 19 != race)
            return null;
        byte[] dexPat = [0x8B, 0xF7, 0xD1, 0xE7, 0xD1, 0xE7, 0x01, 0xF7, 0x03, 0xFA, 0x8A, 0x85];
        var dex = All(o, dexPat).Where(h => h > unit && h - unit < 0x200)
            .Select(h => (int)BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(h + dexPat.Length))).Distinct().ToList();
        if (dex.Count != 1)
            return null;
        var slots = IndexedReads(p, 9, false).Select(r => r.Imm).Distinct()
            .Where(v => v - experience - 0x26 >= 0 && (v - experience - 0x26) % stride == 0 && (v - experience - 0x26) / stride < 7)
            .Select(v => (Class: (v - experience - 0x26) / stride, DsOffset: v)).OrderBy(t => t.Class).ToList();
        return slots.Count == 0 ? null : new PodLevelTables(thac0, saves, levels[0], race, dex[0], slots);
    }

    // ---- texts ---------------------------------------------------------------------------------------------------

    /// <summary>The spell names, ids 1..<see cref="PodProgramOffsets.SpellCount"/>, or null.</summary>
    public List<string>? SpellNames()
    {
        if (Offsets.SpellNames is not { } b)
            return null;
        var names = new List<string>();
        for (int id = 1; id <= Offsets.SpellCount; id++)
            names.Add(Program.PascalString(b + 35 * id, 34) ?? "");
        return names;
    }

    /// <summary>The item name words as text keys <c>Item.Word1</c> … (empty words left out; none when not found).</summary>
    public Dictionary<string, string> ItemWords()
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        if (Offsets.ItemWords is { } b)
            for (int w = 1; w <= Offsets.ItemWordCount; w++)
                if (Program.PascalString(b + 21 * w, 20) is { Length: > 0 } s)
                    words[CotabTextCatalog.ItemWordKey + w] = s;
        return words;
    }

    /// <summary>The program's texts by key (<see cref="PodTextCatalog"/>; none unless GAME.OVR is v1.10's), with the item
    /// name words.</summary>
    public Dictionary<string, string> Texts()
    {
        var texts = PodTextCatalog.Pod110.Read(Program);
        if (texts.Count > 0)
            foreach (var (key, word) in ItemWords())
                texts[key] = word;
        return texts;
    }
}
