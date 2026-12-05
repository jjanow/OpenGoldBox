using System.Buffers.Binary;
using GoldBox.Data.Por;

namespace GoldBox.Data.Cotab;

/// <summary>DS offsets of Curse's program tables, each found through the code that reads it (null when not found).</summary>
public sealed record CotabProgramOffsets
{
    /// <summary>The spell table: 16-byte entries, spell id × 16 (v1.3: DS:37DC).</summary>
    public int? Spells { get; init; }
    /// <summary>The spell names: string[40] array, id × 41 (v1.3: DS:27BF), and the number of ids it holds (v1.3: 100).</summary>
    public int? SpellNames { get; init; }
    public int SpellCount { get; init; }
    public int? AiSteps { get; init; }
    public int? RandomItems { get; init; }
    public int? TurnUndead { get; init; }
    public int? ItemWords { get; init; }
    public int? CampMenu { get; init; }
    /// <summary>The experience table (class 0's level 0; v1.3: DS:4293) and its bytes per class (v1.3: 0x63).</summary>
    public int? Experience { get; init; }
    public int ExperienceStride { get; init; }
    /// <summary>The race / class list (<see cref="CotabProgram.ClassesByRaceBase"/>; v1.3: DS:3FFA), or null.</summary>
    public int? ClassesByRace { get; init; }
    /// <summary>The level-stats routine's tables (<see cref="CotabProgram.LevelTables"/>), or null.</summary>
    public CotabLevelTables? LevelTables { get; init; }
    /// <summary>The combat map's tables (<see cref="CotabProgram.CombatMap"/>), or null.</summary>
    public CombatMapOffsets? CombatMap { get; init; }
}

/// <summary>
/// DS offsets of the tables Curse's level-stats routine <c>tpov_00fe:000f</c> (OVR 0x3AC6F) and its helpers
/// <c>:07fb</c>, <c>:0aea</c> read. The four spell-slot increment tables (5 per level) are the tails of the experience rows of
/// classes 0, 3, 4, 5 (<see cref="Module.Cotab.CotabProgramImport.SlotGainTables"/>, docs/re/cotab-program-tables.md §4).
/// </summary>
public sealed record CotabLevelTables(int Thac0, int Saves, int ThiefBase, int ThiefRace, int ThiefDex, int[] SlotTables);

/// <summary>
/// Curse of the Azure Bonds DOS v1.3's program tables and texts (docs/re/cotab-program-tables.md): a locator over the
/// shared program reader <see cref="PorProgram"/> (EXEPACK, data segment, overlay strings). Each table is found through
/// the code that reads it, in START.EXE or GAME.OVR (several PoR START routines moved into Curse's overlay). The texts
/// come from <see cref="CotabTextCatalog"/>. Nothing of the program is in our code.
/// </summary>
public sealed class CotabProgram
{
    public PorProgram Program { get; }
    public CotabProgramOffsets Offsets { get; }

    public CotabProgram(PorProgram program)
    {
        Program = program;
        int? spells = SpellTableBase(program);
        var (names, count) = spells is { } s ? SpellNamesBase(program, s) : (null, 0);
        var exp = ExperienceBase(program);
        Offsets = new CotabProgramOffsets
        {
            Spells = spells,
            SpellNames = names,
            SpellCount = count,
            AiSteps = program.AiStepOffsetsBase(),
            RandomItems = program.RandomItemBase(),
            TurnUndead = TurnUndeadBase(program),
            ItemWords = program.ItemWordsBase(),
            CampMenu = CampMenuDs(program),
            Experience = exp?.Base,
            ExperienceStride = exp?.Stride ?? 0,
            LevelTables = LevelTables(program),
            ClassesByRace = ClassesByRaceBase(program),
            CombatMap = CombatMap(program),
        };
    }

    /// <summary>The program in <paramref name="dir"/>, or null without START.EXE.</summary>
    public static CotabProgram? Open(Games.CotabGameDirectory dir) =>
        dir.Find("START.EXE") is { } exe
            ? new CotabProgram(new PorProgram(File.ReadAllBytes(exe), dir.Find("GAME.OVR") is { } o ? File.ReadAllBytes(o) : null))
            : null;

    /// <summary>The program's texts by key (<see cref="CotabTextCatalog"/>; none unless GAME.OVR is v1.3's).</summary>
    /// <remarks>With the item name words (<see cref="ItemWords"/>) when the catalogue's texts are there.</remarks>
    public Dictionary<string, string> Texts()
    {
        var texts = CotabTextCatalog.Cotab13.Read(Program);
        if (texts.Count > 0)
            foreach (var (key, word) in ItemWords())
                texts[key] = word;
        return texts;
    }

    /// <summary>
    /// The item name words as text keys <c>Item.Word1</c> … <c>255</c> (<see cref="CotabTextCatalog.ItemWordKey"/>): the
    /// string[20] array found by PoR's locator (v1.3: DS:1042 + 21·w; the item records' three name bytes index it,
    /// <see cref="Core.Game.ItemNames"/>). Empty words are left out (they read as no word); none when not found.
    /// </summary>
    public Dictionary<string, string> ItemWords()
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        if (Offsets.ItemWords is { } b)
            for (int w = 1; w <= 255; w++)
                if (PorDsTables.ItemWord(Program.Ds, b, w) is { Length: > 0 } s)
                    words[CotabTextCatalog.ItemWordKey + w] = s;
        return words;
    }

    /// <summary>Spell names 1..<see cref="CotabProgramOffsets.SpellCount"/>, an unused id as "" (v1.3: 57, 59–65, 95–99), or null.</summary>
    public List<string>? SpellNames()
    {
        if (Offsets.SpellNames is not { } b)
            return null;
        var names = new List<string>();
        for (int id = 1; id <= Offsets.SpellCount; id++)
            names.Add(Program.PascalString(b + 41 * id, 40) ?? "");
        return names;
    }

    /// <summary>The text window's page prompt (Curse root:5178, PoR START 0x77F8's partner), or null.</summary>
    public string? PagePrompt() => Program.PagePrompt();

    /// <summary>
    /// The overland marker's two tables (column, row; 32 bytes each): the immediates of <c>les di,[imm] / mov
    /// di,es:[di+0x342] / mov al,[di+imm]</c> twice in a row (<c>tpov_0109:0005</c>, OVR 0x3D471: DS:0A4A, DS:0A6A in
    /// v1.3). Null unless found once.
    /// </summary>
    public static (int Columns, int Rows)? OverlandMarkerTables(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0x26, 0x8B, 0xBD, 0x42, 0x03, 0x8A, 0x85];
        var hits = All(o, pat).ToList();
        var found = new List<(int, int)>();
        for (int k = 0; k + 1 < hits.Count; k++)
            if (hits[k + 1] - hits[k] == 18 && hits[k] >= 4 && o[hits[k] - 4] == 0xC4 && o[hits[k] - 3] == 0x3E)
                found.Add((BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(hits[k] + 7)),
                           BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(hits[k + 1] + 7))));
        return found.Count == 1 ? found[0] : null;
    }

    /// <summary>
    /// <c>rules/overlandPicture.json</c> from the program (<see cref="OverlandMarkerTables"/>), or null when the tables
    /// are not found or a place falls outside the big picture's cells (columns 1–38, rows 1–15).
    /// </summary>
    public Module.OverlandPictureDocument? OverlandPicture()
    {
        if (OverlandMarkerTables(Program) is not var (c, r))
            return null;
        var ds = Program.Ds;
        if (c + 32 > ds.Length || r + 32 > ds.Length)
            return null;
        int[] cols = [.. ds.Slice(c, 32).ToArray().Select(b => (int)b)];
        int[] rows = [.. ds.Slice(r, 32).ToArray().Select(b => (int)b)];
        if (cols.Any(v => v is < 1 or > 38) || rows.Any(v => v is < 1 or > 15))
            return null;
        return new Module.OverlandPictureDocument
        {
            Columns = cols, Rows = rows,
            Source = new Module.OverlandPictureSource { Container = "START.EXE", Columns = c, Rows = r },
        };
    }

    // ---- locators ----------------------------------------------------------------------------------------------------

    private static IEnumerable<int> All(ReadOnlyMemory<byte> code, byte[] pat)
    {
        for (int i = code.Span.IndexOf(pat); i >= 0;)
        {
            yield return i;
            int next = code.Span[(i + 1)..].IndexOf(pat);
            i = next < 0 ? -1 : i + 1 + next;
        }
    }

    /// <summary>
    /// The spell table: the immediate of <c>mov cl,4 / shl di,cl / mov al,[di+imm] / cmp al,0 / jne</c> (the casting
    /// class test, field 0; PoR START 0x3262), searched in START.EXE and then GAME.OVR (Curse: <c>tpov_00ed:286f</c>,
    /// OVR 0x39F5E, and OVR 0x2DFF2). Null unless every hit gives one offset.
    /// </summary>
    public static int? SpellTableBase(PorProgram p)
    {
        byte[] pat = [0xB1, 0x04, 0xD3, 0xE7, 0x8A, 0x85];
        var found = new HashSet<int>();
        foreach (var code in new[] { p.Image, p.Overlay ?? [] })
            foreach (int i in All(code, pat))
            {
                int at = i + pat.Length;
                if (at + 5 <= code.Length && code[at + 2] == 0x3C && code[at + 3] == 0x00 && code[at + 4] == 0x75)
                    found.Add(BinaryPrimitives.ReadUInt16LittleEndian(code.AsSpan(at)));
            }
        return found.Count == 1 ? found.Single() : null;
    }

    /// <summary>
    /// The spell names: the base of a <c>mov dx,41 / mul dx / mov di,ax / add di,imm</c> string-array index in GAME.OVR
    /// whose array ends where spell 1's entry starts (names 1..n, then the table; PoR has the same order, its table one
    /// entry later). n = the ids between them. (null, 0) when no reader fits.
    /// </summary>
    public static (int? Base, int Count) SpellNamesBase(PorProgram p, int spells)
    {
        if (p.Overlay is not { } o)
            return (null, 0);
        byte[] pat = [0xBA, 41, 0, 0xF7, 0xE2, 0x8B, 0xF8, 0x81, 0xC7];
        foreach (int i in All(o, pat))
        {
            int b = BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + pat.Length));
            int span = spells + 16 - b;
            if (span > 0 && span % 41 == 0 && span / 41 - 1 is var n and >= 50 and <= 255 && p.PascalString(b + 41, 40) is { Length: > 0 })
                return (b, n);
        }
        return (null, 0);
    }

    /// <summary>
    /// The turn-undead table: the immediate of <c>cbw / mov dx,10 / mul dx / mov di,ax / add di,cx / mov al,[di+imm]</c>
    /// (row × 10 + column). PoR (GAME.OVR 0x13A2B) takes the row from the record (<c>mov al,es:[di+76h]</c>); Curse
    /// (<c>tpov_008d:1228</c>, OVR 0x14678, the partner of PoR's 0x13965) from a DS table (<c>mov al,[di+imm]</c>), and
    /// its other three hits of the pattern index another table from the record. Null unless that form is found once.
    /// </summary>
    public static int? TurnUndeadBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0x98, 0xBA, 0x0A, 0x00, 0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x8A, 0x85];
        var hits = All(o, pat).Where(i => i >= 4 && o[i - 4] == 0x8A && o[i - 3] == 0x85).ToList();
        return hits.Count == 1 ? BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(hits[0] + pat.Length)) : null;
    }

    /// <summary>
    /// The camp menu line: the DS string passed as <c>mov di,imm / push ds / push di</c> before the menu colours 13, 10,
    /// 15, within 0x60 bytes after the camp loop's opening <c>mov byte es:[di],0 / mov byte [bp-2],20h / les di,[bp+6] /
    /// cmp byte es:[di],0</c> (PoR GAME.OVR 0x19701 in 0x196A0, Curse OVR 0x1B417 in <c>tpov_009d:242b</c>). Null
    /// unless found once.
    /// </summary>
    public static int? CampMenuDs(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] open = [0x26, 0xC6, 0x05, 0x00, 0xC6, 0x46, 0xFE, 0x20, 0xC4, 0x7E, 0x06, 0x26, 0x80, 0x3D, 0x00];
        byte[] tail = [0x1E, 0x57, 0xB0, 0x0D, 0x50, 0xB0, 0x0A, 0x50, 0xB0, 0x0F, 0x50];
        var found = new List<int>();
        foreach (int x in All(o, open))
        {
            var w = o.AsSpan(x, Math.Min(0x60, o.Length - x));
            int t = w.IndexOf(tail);
            if (t >= 3 && w[t - 3] == 0xBF)
                found.Add(BinaryPrimitives.ReadUInt16LittleEndian(w[(t - 2)..]));
        }
        return found.Count == 1 ? found[0] : null;
    }

    /// <summary>
    /// The experience table: the immediate − 2 of <c>mov dx,stride / mul dx / mov di,ax / add di,cx / cmp word
    /// [di+imm],0</c> (class × stride + 4 × level, the high word of level's longint), with the stride read from the
    /// same code (PoR 0x38 at GAME.OVR 0x1C55C and 0x29D12; Curse 0x63 at OVR 0x24FB2 in <c>tpov_00a7</c> and 0x31DD9 in
    /// <c>tpov_00c2</c>). Null unless every hit gives the same stride and base.
    /// </summary>
    public static (int Base, int Stride)? ExperienceBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0xF7, 0xE2, 0x8B, 0xF8, 0x03, 0xF9, 0x83, 0xBD];
        var found = new HashSet<(int, int)>();
        foreach (int i in All(o, pat))
            if (i >= 3 && o[i - 3] == 0xBA && o[i - 1] == 0 && i + pat.Length + 3 <= o.Length && o[i + pat.Length + 2] == 0)
                found.Add((BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + pat.Length)) - 2, o[i - 2]));
        return found.Count == 1 ? found.Single() : null;
    }

    /// <summary>
    /// The race / class list's DS offset (v1.3: DS:3FFA): the immediate of <c>mov al,[di+imm]</c> after <c>mov al,es:[di+74h]
    /// / cbw / mov dx,0Eh / mul dx / mov di,ax</c> (the record's race × 14; with <c>add di,cx</c> for an id), read by
    /// Create's class list and the training hall (GAME.OVR 0x20C12, 0x3B9D2 … in v1.3). Null unless at least two readers
    /// are found and all agree.
    /// </summary>
    public static int? ClassesByRaceBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0x26, 0x8A, 0x45, 0x74, 0x98, 0xBA, 0x0E, 0x00, 0xF7, 0xE2, 0x8B, 0xF8];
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
    /// The level-stats tables: the routine <c>tpov_00fe:000f</c> is found by its opening (<c>push bp / mov bp,sp / sub
    /// sp,12h / les di,[bp+6] / mov [bp-0Eh],di / mov [bp-0Ch],es / les di,[bp-0Eh]</c>, once in GAME.OVR), and each DS
    /// offset is the immediate of the instruction that reads the table, at its place in v1.3's routine and its two
    /// helpers (as PoR's <see cref="PorSpellData.LevelTableOffsets"/>); every opcode is checked. THAC0 at +0x3F2 (class
    /// × 13 + level), saves at +0x8B9 (class × 0x3C + level × 5 + save), thief race at +0xC26 (race × 8), thief base at
    /// +0xC47 (level × 8), thief Dexterity at +0xCD9 (× 5), the slot tables at +0xBF, +0x18A, +0x245, +0x31B (level × 5).
    /// Null when not found.
    /// </summary>
    public static CotabLevelTables? LevelTables(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] open = [0x55, 0x89, 0xE5, 0x83, 0xEC, 0x12, 0xC4, 0x7E, 0x06, 0x89, 0x7E, 0xF2, 0x8C, 0x46, 0xF4, 0xC4, 0x7E, 0xF2];
        var hits = All(o, open).ToList();
        if (hits.Count != 1)
            return null;
        int r = hits[0];
        int? Imm(int at, byte op1, byte op2)
        {
            int i = r + at;
            return i + 4 <= o.Length && o[i] == op1 && o[i + 1] == op2 ? BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + 2)) : null;
        }
        if (Imm(0x3F2, 0x8A, 0x85) is not { } thac0 || Imm(0x8B9, 0x8A, 0x95) is not { } saves
            || Imm(0xC26, 0x8A, 0x85) is not { } race || Imm(0xC47, 0x8A, 0x85) is not { } thief
            || Imm(0xCD9, 0x8A, 0x85) is not { } dex
            || Imm(0xBF, 0x8A, 0x95) is not { } s1 || Imm(0x18A, 0x8A, 0x95) is not { } s2
            || Imm(0x245, 0x8A, 0x95) is not { } s3 || Imm(0x31B, 0x8A, 0x95) is not { } s4)
            return null;
        return new CotabLevelTables(thac0, saves, thief, race, dex, [s1, s2, s3, s4]);
    }

    /// <summary>
    /// The combat map's tables (cotab-program-tables.md §3): each DS offset is the immediate of a <c>mov al,[di+imm]</c>
    /// that reads the table, at its place in v1.3's GAME.OVR (only that overlay, by its size), opcode checked, and the
    /// readers of a table's other bytes must agree. Directions: <c>tpov_005d:03bb</c> (x) and <c>:03d0</c> (y = x + 9);
    /// terrain: <c>tpov_0057:0dbf</c> (byte 0), <c>tpov_011c:0455</c> / <c>:04d2</c> (bytes 1, 2),
    /// <c>tpov_0121:0245</c> (byte 3); icon cells: <c>tpov_0121:0037</c> / <c>:0057</c> (dx, dy); placement in the fight
    /// start's unit <c>tpov_005d</c>: ring direction <c>:1682</c>, ring start <c>:13ce</c>, arena direction
    /// <c>:1162</c>, start x / y <c>:1449</c> / <c>:147b</c>, row bands <c>:1941</c>; the arena's feature steps
    /// <c>:0259</c> / <c>:0270</c> (x base 034B, y base 034F = x + 4, both read with index 1..4) and the wilderness classes
    /// <c>:099e</c>. No wilderness map (the arena builder <c>:0fc8</c> reads none). Null when an opcode or an agreement
    /// fails.
    /// </summary>
    public static CombatMapOffsets? CombatMap(PorProgram p)
    {
        if (p.Overlay is not { Length: CotabTextCatalog.V13OverlaySize } o)
            return null;
        int? Imm(int at) => o[at] == 0x8A && o[at + 1] == 0x85 ? BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(at + 2)) : null;
        if (Imm(0xDADC) is not { } dir || Imm(0xDAF1) != dir + 9
            || Imm(0xB317) is not { } terrain || Imm(0x3F8DA) != terrain + 1 || Imm(0x3F957) != terrain + 2 || Imm(0x40281) != terrain + 3
            || Imm(0x40073) is not { } icon || Imm(0x40093) != icon + 1
            || Imm(0xEDA3) is not { } ringDir || Imm(0xEAEF) is not { } ringStart || Imm(0xE883) is not { } quad
            || Imm(0xEB6A) is not { } sx || Imm(0xEB9C) is not { } sy || Imm(0xF062) is not { } band
            || Imm(0xD97A) is not { } steps || Imm(0xD991) != steps + 4 || Imm(0xE0BF) is not { } wildClass)
            return null;
        return new CombatMapOffsets(dir, terrain, icon, ringDir, ringStart, quad, sx, sy, band, null)
        {
            TerrainCount = CombatMapOffsets.Cotab13.TerrainCount, FeatureSteps = steps + 1, WildClass = wildClass,
        };
    }
}
