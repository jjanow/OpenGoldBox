using GoldBox.Core.Ecl;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Data.Dax;
using GoldBox.Data.Dqk;
using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Dark Queen of Krynn (DOS) folder as game content: the HLIB libraries through <see cref="DqkFiles"/>. One
/// library per kind, so every id is on "disk" 1 and the disk asked for is ignored, as in Pools of Darkness. Items come back
/// as 17-byte records in Pools' order (<see cref="DqkRecord.TemplateFromFile"/>), effects as 9-byte ones. The program's
/// tables, the art and the sound are not read yet: those members answer null.
/// </summary>
public sealed class DqkGameDirectory(string root) : IGameContent
{
    public DqkFiles Files { get; } = new(root);

    public GameProfile Game => GameProfiles.Dqk;

    public string Origin => Files.Root;

    public EclProfile VmProfile => EclProfiles.Dqk11;

    public byte[]? LoadBlock(int disk, int script) => Files.LoadBlock(disk, script);

    public int? ScriptDisk(int script) => Files.ScriptIds.Contains(script) ? 1 : null;

    public AreaMap? LoadMap(int disk, int id) => Files.Map(id)?.ToAreaMap();

    public int? MapDisk(int id) => Files.MapIds.Contains(id) ? 1 : null;

    /// <summary>MONCHA.GLB's monster: the record as stored, its items and effects as the module holds them.</summary>
    public MonsterData? Monster(int disk, int id) =>
        Files.MonsterBlock(id) is { } b && DqkRecord.MonsterFromFile(b) is { } m
            ? new MonsterData(b[..DqkRecord.Size],
                [.. m.Items.Select(i => i.AsSpan(PodRecord.ItemType, DqkRecord.FileItemSize).ToArray())], [.. m.Effects])
            : null;

    /// <summary>The game has no placed-treasure files (TREASURESET makes its lists).</summary>
    public IReadOnlyList<byte[]>? TreasureList(int disk, int id) => null;

    /// <summary>ITEMS.DAT, 128 × 16 bytes without a header, as Pools' ITEMS.</summary>
    public BaseItemTable? ItemTypes() => Files.Read("ITEMS.DAT") is { } f ? new BaseItemTable(f).WithPodTypes() : null;

    public PorProgramData? Program() => null;

    public IReadOnlyList<DaxPicture>? Picture(string file, int id) => null;

    public byte[]? ArtData(string file, int id) => null;

    /// <summary>No script is marked here: the off-map rule is <c>PodExplore.Bounded</c> at play (scripts 0 and 80).</summary>
    public bool NoWrapOffMap(int script) => false;

    /// <summary>Null: the shipped save (SAVGAMA.QSV) is read by <see cref="DqkSave"/>, not as PoR's save files.</summary>
    public string? SaveFolder => null;
}
