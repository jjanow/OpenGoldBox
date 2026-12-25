using System.Buffers.Binary;
using GoldBox.Data.Cotab;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Data.Gtsf;

/// <summary>
/// Gateway to the Savage Frontier DOS v1.2's program (<c>GAME.EXE</c>, EXEPACKed, with <c>GAME.OVR</c>): where its tables lie in
/// the data segment (docs/re/gtsf-tables.md). Curse's own places are in <see cref="CotabProgram"/>. The offsets are only used
/// for a program whose code reads each table there (<see cref="Matches"/>); v1.00 is laid out as v1.2 first (<see cref="GtsfRelease"/>).
/// Nothing of the program is in our code.
/// </summary>
public sealed class GtsfProgram
{
    public const int Spells = 0x435E, SpellNames = 0x3341, SpellCount = 100, AiSteps = 0x0390, RandomItems = 0x1056,
        TurnUndead = 0x0441, ItemWords = 0x1B51, Experience = 0x4E34, RaceLimits = 0x4B28, ClassesByRace = 0x4B9A,
        ClassMinimums = 0x4D14, AlignmentsByClass = 0x4D7A, Thac0 = 0x49BC, ClassBits = 0x4A24, ClassLevels = 0x4A3E,
        ThiefBase = 0x4A43, ThiefRace = 0x4AA3, ThiefDex = 0x4AB6, Saves = 0x515F, SlotGain = 0x4E5D, MageSlotRows = 0x504C,
        ClassNames = 0x17C4, Sky = 0x14B0, Layout = 0x1500, ExploreLine = 0x04B0;

    /// <summary>Experience for each level above 12, a longint per class 0..6 (<c>tpov_010f:14e9</c>).</summary>
    public const int ExperienceIncrements = 0x4B1C, IncrementRows = 7;

    /// <summary>The training hall's limits: a level per class 0..6 at which the class trains no further (<c>tpov_010f:1580</c> tests
    /// level ≥ byte; its caller is the hall in <c>tpov_00b6</c>, which then tests the race limits).</summary>
    public const int TrainingLimits = 0x1498;

    /// <summary>Bytes per type in <c>ITEMS.1</c> (after its 2-byte header) and in the table DS:6BA8; the first 16 are Curse's.</summary>
    public const int ItemTypeSize = 24;

    public PorProgram Program { get; }

    private GtsfProgram(PorProgram program) => Program = program;

    /// <summary>The program in <paramref name="dir"/>, or null when a file is missing or it is neither v1.2 nor v1.00.</summary>
    public static GtsfProgram? Open(GtsfGameDirectory dir) =>
        dir.Find("GAME.EXE") is { } exe && dir.Find("GAME.OVR") is { } ovr ? From(File.ReadAllBytes(exe), File.ReadAllBytes(ovr)) : null;

    /// <summary>The program from its two files, or null when it is neither v1.2 nor v1.00.</summary>
    public static GtsfProgram? From(byte[] exe, byte[] overlay)
    {
        if (overlay.Length is not (GtsfTextCatalog.V12OverlaySize or GtsfRelease.V100OverlaySize))
            return null;
        try
        {
            var p = overlay.Length == GtsfRelease.V100OverlaySize ? GtsfRelease.Shape(exe, overlay) : new PorProgram(exe, overlay);
            return p.DataSegment == GtsfTextCatalog.DataSegmentImage && Matches(p) ? new GtsfProgram(p) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>The tables Curse's character rules read (<c>GoldBox.Characters.CotabProgram</c>), as runs of bytes: Curse's DS
    /// address, Gateway's, the length. Within a run the tables lie as in Curse; the runs were set from the paired readers, and the
    /// Constitution bonuses (Curse DS:4281, 26 bytes) end inside Curse's experience table but before Gateway's.</summary>
    public static readonly IReadOnlyList<(int Curse, int Gateway, int Length)> CharacterTables =
    [
        (0x051A, 0x0D08, 0x10),  // Hillsfar's classes
        (0x081A, 0x1032, 0x10),  // hit dice
        (0x0CA4, 0x17B0, 0x2E3), // coin values, class, race and alignment names
        (0x0F87, 0x1A94, 0x0E),  // gender names
        (0x37DC, Spells, 16 * (SpellCount + 1)),
        (0x3E3A, Thac0, 0x78),   // THAC0, class usability bits, class bits
        (0x3EBB, ClassLevels, 0xCD), // class table, icon colours, thief tables
        (0x3F88, RaceLimits, 0x313), // race limits to Constitution bonuses
        (0x429B, Experience + 8, 0x508), // experience from level 2, slot gains, starting gold, saves
    ];

    /// <summary>One instruction of GAME.OVR that reads each table: the file offset, its first two bytes and the DS address in it.</summary>
    private static readonly (int Ovr, ushort Op, int Ds)[] Readers =
    [
        (0x1EF6A, 0x8A85, Spells), (0x1FE74, 0x81C7, SpellNames), (0x0D7EC, 0x8A85, AiSteps), (0x33F58, 0x8B85, RandomItems),
        (0x1756D, 0x8A85, TurnUndead), (0x3F262, 0x81C7, ItemWords), (0x2B947, 0x8B85, Experience),
        (0x43DC6, 0x8B8D, ExperienceIncrements), (0x43E1C, 0x8A85, TrainingLimits), (0x27F6C, 0x8A95, RaceLimits),
        (0x2731C, 0x8A85, ClassesByRace), (0x2802B, 0x8A95, ClassMinimums), (0x2785C, 0x8A85, AlignmentsByClass),
        (0x42C8A, 0x8A85, Thac0), (0x42D91, 0x8A85, ClassBits), (0x29DD3, 0x8A85, ClassLevels), (0x434FD, 0x8A85, ThiefBase),
        (0x434DC, 0x8A85, ThiefRace), (0x4358F, 0x8A85, ThiefDex), (0x43165, 0x8A95, Saves),
        (0x4294F, 0x8A95, SlotGain), (0x42A1A, 0x8A95, SlotGain + 99 * 3), (0x42AD5, 0x8A95, SlotGain + 99 * 4),
        (0x42BAB, 0x8A95, SlotGain + 99 * 5), (0x2F2DD, 0x8A95, MageSlotRows), (0x273AF, 0x81C7, ClassNames),
        (0x4666A, 0x8A85, Sky), (0x477F7, 0x8A85, Layout), (0x1BE1A, 0x81C7, ExploreLine - 41),
        .. Map(CombatMapOffsets.Gtsf12),
    ];

    private static (int, ushort, int)[] Map(CombatMapOffsets at) =>
    [
        (0xF250, 0x8A85, at.DirDx), (0xF265, 0x8A85, at.DirDyAt), (0xCA7A, 0x8A85, at.Terrain), (0x48E0B, 0x8A85, at.Terrain + 1),
        (0x48E88, 0x8A85, at.Terrain + 2), (0xF07C, 0x80BD, at.Terrain + 3), (0x49651, 0x8A85, at.IconDelta),
        (0x49671, 0x8A85, at.IconDelta + 1), (0x1062F, 0x8A85, at.RingDir), (0x1037B, 0x8A85, at.RingStart),
        (0x100AC, 0x8A85, at.QuadDir), (0x103F6, 0x8A85, at.StartQuadX), (0x10428, 0x8A85, at.StartQuadY),
        (0x1090B, 0x8A85, at.RowBand), (0xF0DE, 0x8A85, at.FeatureSteps!.Value - 1), (0xF0F5, 0x8A85, at.FeatureSteps.Value + 3),
        (0xF88A, 0x8A85, at.WildClass!.Value),
    ];

    /// <summary>True when every reader in <paramref name="p"/>'s overlay has its opcode and its DS address.</summary>
    public static bool Matches(PorProgram p) =>
        p.Overlay is { Length: GtsfTextCatalog.V12OverlaySize } o
        && Readers.All(r => BinaryPrimitives.ReadUInt16BigEndian(o.AsSpan(r.Ovr)) == r.Op
                            && BinaryPrimitives.ReadUInt16LittleEndian(o.AsSpan(r.Ovr + 2)) == r.Ds);

    /// <summary>The program's texts by key (<see cref="GtsfTextCatalog"/>) with the item name words <c>Item.Word1</c> … <c>255</c>
    /// (an empty word has no key).</summary>
    public Dictionary<string, string> Texts()
    {
        var texts = GtsfTextCatalog.Gtsf12.Read(Program);
        for (int w = 1; w <= 255; w++)
            if (PorDsTables.ItemWord(Program.Ds, ItemWords, w) is { Length: > 0 } s)
                texts[CotabTextCatalog.ItemWordKey + w] = s;
        return texts;
    }

    /// <summary>Spell names 1..100, an unused id as "".</summary>
    public List<string> SpellNameList() =>
        [.. Enumerable.Range(1, SpellCount).Select(id => Program.PascalString(SpellNames + 41 * id, 40) ?? "")];

    /// <summary>The text window's page prompt.</summary>
    public string? PagePrompt() => Program.OverlayString(GtsfTextCatalog.PagePrompt);

    /// <summary>The 3D view's tables: the wall-piece layout, the sky list and the explore line with the area map
    /// (<c>tpov_00a3:0905</c>, line 1).</summary>
    public PorViewTables ViewTables() => new(
        PorStartExe.FindLayout(Program.Ds.Slice(Layout, PorStartExe.LayoutBytes)).Layout,
        Program.Ds.Slice(Sky, 16).ToArray(),
        Program.PascalString(ExploreLine, 40)?.Split(' '));
}
