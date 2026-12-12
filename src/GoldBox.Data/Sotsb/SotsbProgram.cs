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
    /// <summary>The race / class list (race × 14: count, class ids; v1.3: DS:4DFF), races 1..6 in SotSB's codes
    /// (docs/re/sotsb-program-tables.md section 3).</summary>
    public int? ClassesByRace { get; init; }
    /// <summary>The combat map's tables (<see cref="SotsbProgram.CombatMap"/>), or null.</summary>
    public CombatMapOffsets? CombatMap { get; init; }
    /// <summary>The AI's step pattern table (5 × row + attempt, as PoR's and Curse's; v1.3: DS:032C).</summary>
    public int? AiSteps { get; init; }
    /// <summary>The combat map's tables other than the placement ones (<see cref="SotsbProgram.CombatMapTables"/>), or
    /// null.</summary>
    public SotsbCombatMapTables? CombatMapTables { get; init; }
}

/// <summary>
/// DS offsets of SotSB's combat map tables other than the placement ones (docs/re/sotsb-program-tables.md section 3; the
/// placement offsets are found elsewhere): the direction steps (x at <see cref="Directions"/> + d, y at + 9 + d, as
/// Curse's; v1.3: DS:1A90), the terrain table (4 bytes per entry; v1.3: DS:1A9E; <see cref="IconCells"/> = terrain + 4·29,
/// so icon size 0's row holds terrain entries 29 and 30: the count is 31, s160: the program reads those bytes as the
/// stinking cloud's and the body's terrain, 0x1D / 0x1E, cost 1), the icon cells (8 bytes per size,
/// dx and dy; v1.3: DS:1B12; sizes 1..4 are Curse's) and the dungeon
/// arena's feature steps (dx at <see cref="FeatureSteps"/> + k − 1, dy at + 3 + k, k = 1..4, as Curse's DS:034C; v1.3:
/// DS:03C0). No wilderness class table (Curse's DS:0354): SotSB's overlay has no reader of one.
/// </summary>
public sealed record SotsbCombatMapTables(int Directions, int Terrain, int IconCells, int FeatureSteps);

/// <summary>
/// DS offsets of the tables SotSB's level-stats unit <c>tpov_0164</c> reads (docs/re/sotsb-program-tables.md section 4): THAC0
/// (class × 19 + level), saves (class × 0x5A + level × 5 + save), thief base (level × 8 + skill), thief race (race ×
/// 8 + skill), thief Dexterity (Dexterity × 5 + skill), and the spell-slot gain tables of classes 0, 3, 4, 5 in the
/// routine's order (level × 7 + spell level, levels 2..18; the tails of the experience rows, as Curse's).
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
        var tables = CombatMapTables(program);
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
            AiSteps = AiStepsBase(program),
            CombatMapTables = tables,
            // The placement offsets with the other tables; both locators must agree.
            CombatMap = CombatMap(program) is { } cm && (tables is null || (tables.Directions == cm.DirDx
                && tables.Terrain == cm.Terrain && tables.IconCells == cm.IconDelta && tables.FeatureSteps == cm.FeatureSteps))
                ? cm : null,
        };
    }

    /// <summary>The program in <paramref name="dir"/>, or null without START.EXE.</summary>
    public static SotsbProgram? Open(DaxGameDirectory dir) =>
        dir.Find("START.EXE") is { } exe
            ? new SotsbProgram(new PorProgram(File.ReadAllBytes(exe), dir.Find("GAME.OVR") is { } o ? File.ReadAllBytes(o) : null))
            : null;

    /// <summary>
    /// LoadChar's recalculations (<see cref="Core.Game.SotsbRecalc"/>, <c>tpov_0151:2141</c> / <c>tpov_0164:0366</c>) on
    /// this program's data segment with <paramref name="items"/> (the <c>ITEMS</c> table) at DS:7524, or null when the
    /// level tables are not at v1.30's offsets (the port reads them there).
    /// </summary>
    public Core.Game.SotsbRecalc? Recalc(Core.Game.BaseItemTable items) =>
        Offsets.LevelTables is { Thac0: Core.Game.SotsbRecalc.Thac0, Saves: Core.Game.SotsbRecalc.Saves,
            ThiefBase: Core.Game.SotsbRecalc.ThiefBase, ThiefRace: Core.Game.SotsbRecalc.ThiefRace,
            ThiefDex: Core.Game.SotsbRecalc.ThiefDex } t
        && t.SlotTables.SequenceEqual([Core.Game.SotsbRecalc.ClericGain, Core.Game.SotsbRecalc.PaladinGain,
            Core.Game.SotsbRecalc.RangerGain, Core.Game.SotsbRecalc.MageGain])
        && Offsets.Spells == Core.Game.SotsbRecalc.Spells
            ? Core.Game.SotsbRecalc.Segment(Program.Ds, items)
            : null;

    /// <summary>The recalculations for <paramref name="content"/>: a SotSB game folder's (START.EXE, GAME.OVR and
    /// ITEMS: the program's data segment), or an imported module's (its rules files and item types:
    /// <see cref="SotsbRecalcRules"/>); null for another game or when the tables are not there.</summary>
    public static Core.Game.SotsbRecalc? RecalcFor(Games.IGameContent content)
    {
        if (content.Game != Games.GameProfiles.Sotsb || content.ItemTypes() is not { } items)
            return null;
        if (content is DaxGameDirectory dir)
            return Open(dir) is { } p ? p.Recalc(items) : null;
        return content is Module.GameModule m && content.RulesTables() is { } rules
            && SotsbRecalcRules.ClassBits(m.ItemTypesDocument()?.ClassBits) is { } bits
            ? SotsbRecalcRules.From(rules, bits, items, m.Modules.File(Module.Sotsb.RecalcCellsDocument.RelativePath) is { } cellsPath
                ? Module.ModuleJson.Read<Module.Sotsb.RecalcCellsDocument>(cellsPath) : null) : null;
    }

    /// <summary>
    /// The data segment the start menu's routines read (Create, Train, Modify, H, the Curse import): a SotSB game
    /// folder's program DS (START.EXE), or an imported module's rebuilt one (<see cref="SotsbStartMenuRules"/>: the
    /// recalculations' files, <c>rules/recalc.json</c> and <c>rules/startMenu.json</c>); null for another game, a folder
    /// without START.EXE, or a module imported before those files existed (or with one that does not read).
    /// </summary>
    public static byte[]? StartMenuSegment(Games.IGameContent content)
    {
        if (content.Game != Games.GameProfiles.Sotsb)
            return null;
        if (content is DaxGameDirectory dir)
            return Open(dir)?.Program.Ds.ToArray();
        if (content is not Module.GameModule m || content.RulesTables() is not { } rules
            || SotsbRecalcRules.ClassBits(m.ItemTypesDocument()?.ClassBits) is not { } bits
            || m.Modules.File(Module.Sotsb.RecalcCellsDocument.RelativePath) is not { } cellsPath
            || m.Modules.File(Module.Sotsb.StartMenuCellsDocument.RelativePath) is not { } startPath)
            return null;
        try
        {
            return SotsbStartMenuRules.Segment(rules, bits, Module.ModuleJson.Read<Module.Sotsb.RecalcCellsDocument>(cellsPath),
                Module.ModuleJson.Read<Module.Sotsb.StartMenuCellsDocument>(startPath));
        }
        catch (Exception e) when (e is Module.Por.RulesTablesException or System.Text.Json.JsonException or IOException)
        {
            return null;
        }
    }

    /// <summary>The program's texts by key (<see cref="SotsbTextCatalog"/>; none unless GAME.OVR is v1.3's), with the
    /// item name words (<see cref="ItemWords"/>) when the catalogue's texts are there.</summary>
    public Dictionary<string, string> Texts()
    {
        var texts = SotsbTextCatalog.Sotsb13.Read(Program);
        if (texts.Count > 0)
        {
            foreach (var (key, word) in ItemWords())
                texts[key] = word;
            foreach (var (key, name) in EffectNames())
                texts[key] = name;
        }
        return texts;
    }

    /// <summary>
    /// The camp Display's effect names (<see cref="SotsbTextCatalog.EffectNameKey"/>: DS:2227 + 38·id, read s173 from
    /// <c>tpov_00e1:158d</c>) while the entries are string[37]s; empty names left out.
    /// </summary>
    public Dictionary<string, string> EffectNames()
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int id = 0; id < 256; id++)
        {
            if (Program.PascalString(SotsbTextCatalog.EffectNamesDs + SotsbTextCatalog.EffectNameSize * id,
                    SotsbTextCatalog.EffectNameSize - 1) is not { } s)
                break;
            if (s.Length > 0)
                names[SotsbTextCatalog.EffectNameKey + id] = s;
        }
        return names;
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

    /// <summary>
    /// Bytes from the piece table back to the sky list: DS:0AD8 − DS:0AA8 (sotsb-view3d.md section 2; the redraw
    /// <c>tpov_0174:0034</c> reads DS:0AA8[area word 0x1FA or 0x1FC]). PoR's list sits 102 bytes before, Curse's 80.
    /// </summary>
    public const int SkyListBefore = 0x0AD8 - 0x0AA8;

    /// <summary>
    /// GAME.OVR offset of the 3D area's command line (a Pascal string in <c>tpov_00d6</c>'s code segment, at
    /// <c>tpov_00d6:088e</c>; the explore loop <c>tpov_00d6:08c3</c> pushes it at OVR 0x1995E, <c>mov di,088e / push cs /
    /// push di</c>). PoR's structure search finds no such line in SotSB's image (its overland line does not follow), and
    /// on the image it would take an item name. v1.3's overlay only (<see cref="SotsbTextCatalog.V13OverlaySize"/>).
    /// </summary>
    public const int ExploreCommandLine = 0x198E2;

    /// <summary>
    /// The 3D view's tables (sotsb-view3d.md section 2): the wall-piece table found by PoR's structure in the <b>expanded</b>
    /// image (the file is EXEPACKed over it; DS:0AD8, read by the drawers <c>tpov_017e:0429</c> / <c>:0815</c>), the sky
    /// list <see cref="SkyListBefore"/> bytes before it, the explore command line at <see cref="ExploreCommandLine"/>
    /// (null on another overlay). Null when the table is missing or the sky list is not 16 EGA colours.
    /// </summary>
    public PorViewTables? ViewTables()
    {
        try
        {
            var (layout, at) = PorStartExe.FindLayout(Program.Image);
            if (at < SkyListBefore)
                return null;
            var sky = Program.Image.AsSpan(at - SkyListBefore, 16).ToArray();
            if (sky.Any(c => c > 15))
                return null;
            var line = Program.Overlay?.Length == SotsbTextCatalog.V13OverlaySize ? Program.OverlayString(ExploreCommandLine, 60) : null;
            var words = line?.Split(' ');
            if (words is not null && (words.Length < 3 || words.Any(w => w.Length == 0 || !char.IsUpper(w[0]))))
                words = null;
            return new PorViewTables(layout, sky, words);
        }
        catch (FormatException)
        {
            return null;
        }
    }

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
    /// The combat map's tables (docs/re/sotsb-party.md section 4b "The combat map's offsets"), Curse's reader
    /// (<see cref="CotabProgram.CombatMap"/>) at SotSB's places: each DS offset is the immediate of a <c>mov al,[di+imm]</c>
    /// at its place in v1.3's GAME.OVR (only that overlay, by its size), opcode checked, the readers of a table's other
    /// bytes agreeing. Directions <c>tpov_0097:0363</c> (x) and <c>:0378</c> (y = x + 9); terrain <c>tpov_0089:13b5</c>
    /// (byte 0), <c>tpov_0186:0447</c> / <c>:04c8</c> (bytes 1, 2), <c>tpov_018b:01c6</c> (byte 3); icon cells
    /// <c>tpov_018b:0028</c> / <c>:0048</c> (dx, dy); placement in the fight start's unit <c>tpov_0097</c> (Curse's
    /// <c>tpov_005d</c>): ring direction <c>:0f6e</c>, ring start <c>:0cae</c>, arena direction <c>:0a41</c>, start x / y
    /// <c>:0d32</c> / <c>:0d67</c>, row bands <c>:1256</c>, the arena's feature steps <c>:0201</c> / <c>:0218</c> (x base
    /// 03BF, y base 03C3, index 1..4). No wilderness map and no wilderness classes: the outdoor arena builder
    /// <c>tpov_0097:0939</c> is empty (Curse's <c>tpov_005d:0991</c>–<c>:0e4a</c> are not in SotSB). Null when an opcode
    /// or an agreement fails.
    /// </summary>
    public static CombatMapOffsets? CombatMap(PorProgram p)
    {
        if (p.Overlay is not { Length: SotsbTextCatalog.V13OverlaySize } o)
            return null;
        int? Imm(int at) => o[at] == 0x8A && o[at + 1] == 0x85 ? BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(at + 2)) : null;
        if (Imm(0xEE28) is not { } dir || Imm(0xEE3D) != dir + 9
            || Imm(0xC7A0) is not { } terrain || Imm(0x41068) != terrain + 1 || Imm(0x410E9) != terrain + 2 || Imm(0x41996) != terrain + 3
            || Imm(0x417F8) is not { } icon || Imm(0x41818) != icon + 1
            || Imm(0xFA33) is not { } ringDir || Imm(0xF773) is not { } ringStart || Imm(0xF506) is not { } quad
            || Imm(0xF7F7) is not { } sx || Imm(0xF82C) is not { } sy || Imm(0xFD1B) is not { } band
            || Imm(0xECC6) is not { } steps || Imm(0xECDD) != steps + 4)
            return null;
        return new CombatMapOffsets(dir, terrain, icon, ringDir, ringStart, quad, sx, sy, band, null)
        {
            TerrainCount = CombatMapOffsets.Sotsb13.TerrainCount, FeatureSteps = steps + 1,
        };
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
    /// The AI's step pattern table: the immediate of <c>les di,es:[di+1A1h] / mov al,es:[di+15h] / xor ah,ah / mov dx,5
    /// / mul dx / mov di,ax / add di,cx / mov al,[di+imm]</c> (5 × combat record +0x15 + attempt: PoR's index with a
    /// <c>mul</c> for PoR's shifts), at least two readers, all agreeing (v1.3: DS:032C, OVR 0xD663 and 0xDA93).
    /// </summary>
    public static int? AiStepsBase(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        byte[] pat = [0x26, 0xC4, 0xBD, 0xA1, 0x01, 0x26, 0x8A, 0x45, 0x15, 0x30, 0xE4, 0xBA, 0x05, 0x00, 0xF7, 0xE2, 0x8B, 0xF8,
            0x03, 0xF9, 0x8A, 0x85];
        return All(o, pat).Count() >= 2 ? Agreed(p, pat) : null;
    }

    /// <summary>
    /// The combat map's tables other than the placement ones, each from its readers' immediates in GAME.OVR (Curse's
    /// readers with SotSB's offsets): directions <c>mov al,[imm] / xor ah,ah / mov di,ax / mov al,[di+imm]</c> (and with
    /// <c>mov al,[bp+6]</c>), the one x with x + 9 read too (v1.3: DS:1A90, 1A99; OVR 0xFC04 …); terrain <c>xor ah,ah /
    /// mov di,ax / shl di,1 / shl di,1 / mov al,[di+imm]</c>, the one base whose bytes 0..3 are all read (DS:1A9E …
    /// 1AA1); icon cells <c>mov di,ax / mov cl,3 / shl di,cl / add di,dx / mov al,[di+imm]</c>, the one pair imm, imm + 1
    /// (DS:1B12, 1B13; the thief tables have the same form, one immediate each); feature steps <c>mov al,[bp-7] / xor
    /// ah,ah / mov di,ax / mov al,[di+imm]</c>, the one x with x + 4 (DS:03BF, 03C3; OVR 0xECBF, 0xECD6 in
    /// <c>tpov_0097:01fa</c>), kept as x + 1 (index 1..4, as Curse's). Null unless each is found once.
    /// </summary>
    public static SotsbCombatMapTables? CombatMapTables(PorProgram p)
    {
        if (p.Overlay is not { } o)
            return null;
        HashSet<int> Imms(byte[] pat, int prefix = 0, Func<int, bool>? at = null) =>
            [.. All(o, pat).Where(i => i >= prefix && i + pat.Length + 2 <= o.Length && (at is null || at(i)))
                .Select(i => (int)BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(i + pat.Length)))];
        static int? One(IEnumerable<int> xs) => xs.Distinct().ToList() is [var x] ? x : null;
        byte[] index = [0x30, 0xE4, 0x8B, 0xF8, 0x8A, 0x85];
        var dirs = Imms(index, 3, i => o[i - 3] == 0xA0);
        dirs.UnionWith(Imms(index, 3, i => o[i - 3] == 0x8A && o[i - 2] == 0x46 && o[i - 1] == 0x06));
        var terrain = Imms([0x30, 0xE4, 0x8B, 0xF8, 0xD1, 0xE7, 0xD1, 0xE7, 0x8A, 0x85]);
        var icon = Imms([0x8B, 0xF8, 0xB1, 0x03, 0xD3, 0xE7, 0x03, 0xFA, 0x8A, 0x85]);
        var steps = Imms(index, 3, i => o[i - 3] == 0x8A && o[i - 2] == 0x46 && o[i - 1] == 0xF9);
        if (One(dirs.Where(x => dirs.Contains(x + 9))) is not { } dir
            || One(terrain.Where(x => terrain.Contains(x + 1) && terrain.Contains(x + 2) && terrain.Contains(x + 3))) is not { } terr
            || One(icon.Where(x => icon.Contains(x + 1))) is not { } cells
            || One(steps.Where(x => steps.Contains(x + 4))) is not { } st)
            return null;
        return new SotsbCombatMapTables(dir, terr, cells, st + 1);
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
