using GoldBox.Data.Por;

namespace GoldBox.Characters;

/// <summary>
/// Curse of the Azure Bonds DOS v1.3's data segment, read from the player's <c>START.EXE</c> (EXEPACK expanded, the
/// Turbo Pascal DS found from the entry point, as for PoR). The rules tables the character manager uses are read from
/// it at their v1.3 offsets (docs/re/cotab-por-import.md "CotAB legality"); nothing of the game is in our code.
/// </summary>
public sealed class CotabProgram
{
    public const int RaceLimits = 0x3F88, ClassesByRace = 0x3FFA, ClassMinimums = 0x4174, AlignmentsByClass = 0x41DA,
        Experience = 0x4293, Thac0 = 0x3E3A, ClassItemMask = 0x3EA2, ThiefBase = 0x3EC0, ThiefRace = 0x3F20,
        ThiefDex = 0x3F33, Spells = 0x37DC, SlotGain = 0x42BC, Saves = 0x45BE;

    private readonly byte[] _ds;

    /// <summary>The base item table DS:5D10 (16 bytes per item type), or null when the game's <c>ITEMS</c> file was
    /// not given. The start-up routine <c>tpov_0060:0054</c> fills it from <c>ITEMS</c>: Reset with record size 1,
    /// Seek 2, BlockRead 0x810 bytes (the file's 2048 bytes after its 2-byte header).</summary>
    public byte[]? BaseItems { get; }

    /// <summary>
    /// True when the segment holds the character manager's tables (the race limits check; a program read from
    /// <c>START.EXE</c> always does). False for <see cref="FromContent"/>'s segment: Create, Modify, the training hall
    /// and the transfers read tables a module does not carry, so they stay off for it (PartyToolsScreen's hall).
    /// </summary>
    public bool HasCreationTables { get; } = true;

    private CotabProgram(byte[] ds, byte[]? baseItems, bool creationTables)
    {
        _ds = ds;
        BaseItems = baseItems;
        HasCreationTables = creationTables;
    }

    /// <summary>
    /// The record recalculations' tables (<see cref="CotabVmHooks"/>: THAC0, saves, the thief tables, the spell table,
    /// the slot gains, the class usability bits DS:3EA2 and the base items) from a module's decoded files, encoded at
    /// Curse's offsets into an empty segment (<see cref="GoldBox.Data.Cotab.CotabFight.DataSegment"/>; cells no file
    /// owns read 0). Null unless the content is Curse's with <c>rules/spells.json</c>, a <c>rules/levelStats.json</c>
    /// with slot gains (s117 imports), the eight class bits of <c>records/itemTypes.json</c> and the item types, all at
    /// the offsets the recalculations read.
    /// </summary>
    public static CotabProgram? FromContent(GoldBox.Data.Games.IGameContent content)
    {
        if (content.Game == GoldBox.Data.Games.GameProfiles.Gtsf)
            return GatewayFromContent(content);
        var classItemBits = content.ItemClassBits();
        if (content.Game != GoldBox.Data.Games.GameProfiles.Cotab || content.RulesTables() is not { } rules
            || content.ItemTypes() is not { } items || classItemBits is not { Count: 8 }
            || rules.Spells is not { DsOffset: Spells } || rules.LevelStats is not { SlotGains: { Count: > 0 } gains } stats
            || stats.Thac0.DsOffset != Thac0 || stats.Saves.DsOffset != Saves || stats.ThiefBase.DsOffset != ThiefBase
            || stats.ThiefRace.DsOffset != ThiefRace || stats.ThiefDex.DsOffset != ThiefDex
            || gains.Any(g => g.DsOffset != SlotGain + 99 * g.Class))
            return null;
        var ds = GoldBox.Data.Cotab.CotabFight.DataSegment(rules);
        for (int c = 0; c < 8; c++)
            ds[ClassItemMask + c] = (byte)classItemBits[c];
        var table = new byte[0x810];
        for (int t = 0; t < GoldBox.Core.Game.BaseItemTable.Count; t++)
            for (int k = 0; k < GoldBox.Core.Game.BaseItemTable.EntrySize; k++)
                table[t * 16 + k] = items[t, k];
        return new CotabProgram(ds, table, creationTables: false);
    }

    /// <summary>
    /// Gateway to the Savage Frontier's tables for the same rules: each copied from its place in Gateway's data segment to
    /// Curse's (<see cref="GoldBox.Data.Gtsf.GtsfProgram.CharacterTables"/>), so every reader keeps Curse's offsets; the rest reads
    /// 0. <paramref name="items"/>: <c>ITEMS.1</c>'s table. What Gateway's own routines do differently is not here.
    /// </summary>
    public static CotabProgram FromGateway(GoldBox.Data.Gtsf.GtsfProgram gateway, GoldBox.Core.Game.BaseItemTable? items = null)
    {
        var from = gateway.Program.Ds;
        var ds = new byte[0x4800];
        foreach (var (curse, at, length) in GoldBox.Data.Gtsf.GtsfProgram.CharacterTables)
            from.Slice(at, length).CopyTo(ds.AsSpan(curse));
        byte[]? table = null;
        if (items is not null)
        {
            table = new byte[0x810];
            items.Raw.CopyTo(table);
        }
        return new CotabProgram(ds, table, creationTables: true)
        {
            IsGateway = true, TrainingLimits = from.Slice(GoldBox.Data.Gtsf.GtsfProgram.TrainingLimits, 8).ToArray(),
        };
    }

    /// <summary>
    /// The same from an imported Gateway module or its folder: <c>rules/startMenu.json</c>'s tables
    /// (<see cref="GoldBox.Data.Module.Gtsf.GtsfStartMenu"/>) under the module's own rules files, so an edited rule counts. Null for a
    /// module without them.
    /// </summary>
    private static CotabProgram? GatewayFromContent(GoldBox.Data.Games.IGameContent content)
    {
        if (GoldBox.Data.Module.Gtsf.GtsfStartMenu.Segment(content) is not { } from)
            return null;
        var ds = new byte[0x4800];
        foreach (var (curse, at, length) in GoldBox.Data.Gtsf.GtsfProgram.CharacterTables)
            from.AsSpan(at, length).CopyTo(ds.AsSpan(curse));
        if (content.ItemClassBits() is { Count: 8 } bits)
            for (int c = 0; c < 8; c++)
                ds[ClassItemMask + c] = (byte)bits[c];
        byte[]? table = null;
        if (content.ItemTypes() is { } items)
        {
            table = new byte[0x810];
            items.Raw.CopyTo(table);
        }
        return new CotabProgram(ds, table, creationTables: true)
        {
            IsGateway = true, TrainingLimits = from[GoldBox.Data.Gtsf.GtsfProgram.TrainingLimits..][..8],
        };
    }

    /// <summary>Gateway's level per class at which training stops (DS:1498, read by <c>tpov_010f:1580</c>); null: Curse, no such limit.</summary>
    public byte[]? TrainingLimits { get; private init; }

    /// <summary>Gateway to the Savage Frontier's tables (<see cref="FromGateway"/>): its own routines apply where they differ.</summary>
    public bool IsGateway { get; private init; }

    public CotabProgram(byte[] startExe, byte[]? itemsFile = null)
    {
        if (itemsFile is { Length: > 2 })
        {
            BaseItems = new byte[0x810];
            itemsFile.AsSpan(2, Math.Min(0x810, itemsFile.Length - 2)).CopyTo(BaseItems);
        }
        var (img, cs, ip) = PorProgram.LoadImage(startExe);
        int ds = PorProgram.FindDataSegment(img, cs, ip) ?? throw new FormatException("START.EXE: no data segment found");
        _ds = img[ds..];
        // the human row of the race limits holds Str 3..18 for both genders
        if (!(At(RaceLimits + 7 * 16) == 3 && At(RaceLimits + 7 * 16 + 1) == 3 && At(RaceLimits + 7 * 16 + 2) == 18
              && At(RaceLimits + 7 * 16 + 3) == 18))
            throw new FormatException("START.EXE is not Curse of the Azure Bonds DOS v1.3 (no race limits at DS:3F88)");
    }

    /// <summary>The program in the game folder <paramref name="dir"/> (START.EXE, any case).</summary>
    public static CotabProgram Open(string dir) =>
        new(File.ReadAllBytes(PorCharacterFiles.Find(dir, "START.EXE") ?? throw new FileNotFoundException($"{dir}: no START.EXE")),
            PorCharacterFiles.Find(dir, "ITEMS") is { } items ? File.ReadAllBytes(items) : null);

    /// <summary>Base item table byte <paramref name="k"/> of item type <paramref name="type"/> (0 without the table).</summary>
    public byte Item(int type, int k) => BaseItems is { } t ? t[(type & 0xFF) * 16 + k] : (byte)0;

    public byte At(int offset) => offset >= 0 && offset < _ds.Length ? _ds[offset] : (byte)0;

    public sbyte S8(int offset) => (sbyte)At(offset);

    /// <summary>True: the thieves' Dexterity table's two typing errors as the program has them (<see cref="AsProgram"/>);
    /// false (the default): mended (<see cref="GoldBox.Core.Game.LevelStatsTables.MendThiefDex"/>).</summary>
    public bool ThiefDexAsProgram { get; private init; }

    /// <summary>The same tables without the mended thief entries, for comparisons with the program's own records.</summary>
    public CotabProgram AsProgram() => new(_ds, BaseItems, HasCreationTables) 
        { ThiefDexAsProgram = true, IsGateway = IsGateway, TrainingLimits = TrainingLimits };

    /// <summary>The adjustment of thief skill <paramref name="skill"/> (1..5) for <paramref name="dexterity"/>, DS:3F33.</summary>
    public sbyte ThiefDexAdjustment(int dexterity, int skill)
    {
        sbyte v = S8(ThiefDex + dexterity * 5 + skill);
        return ThiefDexAsProgram ? v : GoldBox.Core.Game.LevelStatsTables.MendThiefDex(dexterity, skill, v);
    }
}
