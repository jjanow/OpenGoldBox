using GoldBox.Core.Ecl;
using GoldBox.Core.Explore;
using GoldBox.Core.Game;
using GoldBox.Core.Ecl.Profiles;
using GoldBox.Data.Dax;
using GoldBox.Data.Games;

namespace GoldBox.Data.Por;

/// <summary>
/// A Gold Box game's DOS folder: the DAX files, <c>ITEMS</c> and the shipped saves, read the same way for every game
/// (docs/re/survey-cotab.md §1: the DAX container, GEO, the record lists and the item table are unchanged from PoR).
/// File names are matched case-insensitively. Each game's class adds what its program holds (<see cref="PorGameDirectory"/>:
/// the PoR program's tables and sound).
/// </summary>
public abstract class DaxGameDirectory : IGameContent
{
    private readonly Dictionary<string, string> _files;
    private readonly Dictionary<int, DaxFile?> _ecl = [];

    public string Root { get; }

    public string Origin => Root;

    /// <summary>The game the folder is read as (its disks, its VM profile).</summary>
    public GameProfile Game { get; }

    public virtual EclProfile VmProfile => Game.VmProfile;

    protected DaxGameDirectory(string root, GameProfile game)
    {
        Root = root;
        Game = game;
        _files = Directory.EnumerateFiles(root)
            .GroupBy(f => System.IO.Path.GetFileName(f).ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.First());
    }

    /// <summary>Full path of a file by name (any case), or null.</summary>
    public string? Find(string name) => _files.TryGetValue(name.ToUpperInvariant(), out var p) ? p : null;

    private readonly Dictionary<string, DaxFile?> _dax = [];

    /// <summary>A DAX file by name (any case), read once and kept; null when the folder has no such file.</summary>
    public DaxFile? Dax(string name)
    {
        name = name.ToUpperInvariant();
        if (!_dax.TryGetValue(name, out var f))
        {
            var path = Find(name);
            f = path is null ? null : DaxFile.Open(path);
            _dax[name] = f;
        }
        return f;
    }

    /// <summary>ECL1.DAX .. ECL&lt;disks&gt;.DAX that exist, as (disk, file).</summary>
    public IEnumerable<(int Disk, DaxFile File)> EclFiles()
    {
        for (int d = 1; d <= Game.Disks; d++)
            if (Ecl(d) is { } f)
                yield return (d, f);
    }

    public DaxFile? Ecl(int disk)
    {
        if (!_ecl.TryGetValue(disk, out var f))
        {
            var path = Find($"ECL{disk}.DAX");
            f = path is null ? null : DaxFile.Open(path);
            _ecl[disk] = f;
        }
        return f;
    }

    /// <inheritdoc />
    public byte[]? LoadBlock(int disk, int script) => Ecl(disk)?.Block(script);

    /// <summary>Disk whose ECL file holds <paramref name="script"/> (block ids are unique over the disks' files).</summary>
    public int? DiskOf(int script) => EclFiles().Where(x => x.File.Contains(script)).Select(x => (int?)x.Disk).FirstOrDefault();

    public int? ScriptDisk(int script) => DiskOf(script);

    /// <summary>GEO&lt;disk&gt; block <paramref name="id"/>, or null when absent or not a 1026-byte map. PoD's loader reads
    /// the planes from offset 2 with the prefix ignored (its blocks' first word is not 0x0400, nor are Death Knights', <c>tpov_00f7:111b</c>; the importer's
    /// <c>MapFromGeo</c> ignores it too).</summary>
    public AreaMap? LoadMap(int disk, int id) =>
        Dax($"GEO{disk}.DAX")?.Block(id) is { Length: PorGeo.BlockSize } b
            ? Game == Games.GameProfiles.Pod || Game == Games.GameProfiles.Dkk ? new AreaMap(b.AsSpan(2), id) : PorGeo.Parse(b, id)
            : null;

    public int? MapDisk(int id) => PorGeo.DiskOf(this, id);

    /// <summary>The item record of the DAX item lists (PoR's 63 bytes; PoD's 17, <see cref="PodGameDirectory"/>).</summary>
    protected virtual int ItemRecordSize => EclCharacter.ItemRecordSize;

    private static List<byte[]> Records(byte[]? block, int size)
    {
        var list = new List<byte[]>();
        if (block is null)
            return list;
        for (int k = 0; k + size <= block.Length; k += size)
            list.Add(block[k..(k + size)]);
        return list;
    }

    /// <summary>A monster's record as the engine holds it: the MON&lt;disk&gt;CHA block (Death Knights adds the caster part).</summary>
    public virtual byte[]? MonsterRecord(int disk, int id) => Dax($"MON{disk}CHA.DAX")?.Block(id);

    public MonsterData? Monster(int disk, int id)
    {
        // A profile that does not bank monsters reads MON1 whatever the disk (SotSB, OVR 0x25BDA).
        if (!VmProfile.BankedKinds.Contains("monster"))
            disk = 1;
        var cha = MonsterRecord(disk, id);
        if (cha is null)
            return null;
        return new MonsterData(cha,
            Records(Dax($"MON{disk}ITM.DAX")?.Block(id), ItemRecordSize),
            Records(Dax($"MON{disk}SPC.DAX")?.Block(id), EclCharacter.EffectRecordSize));
    }

    public IReadOnlyList<byte[]>? TreasureList(int disk, int id)
    {
        var b = Dax($"ITEM{disk}.DAX")?.Block(id);
        return b is null ? null : Records(b, ItemRecordSize);
    }

    public virtual BaseItemTable? ItemTypes() =>
        Find("ITEMS") is { } path && File.ReadAllBytes(path) is { Length: > 2 } bytes
            ? Game == Games.GameProfiles.Sotsb ? BaseItemTable.FromItemsFile(bytes).WithSotsbTypes()
            // PoD's ITEMS has no header: 2048 bytes, type 0 at offset 0, read whole into DS:94D6 (tpov_0079:0837)
            : Game == Games.GameProfiles.Pod ? new BaseItemTable(bytes).WithPodTypes()
            : Game == Games.GameProfiles.Cok || Game == Games.GameProfiles.Dkk ? BaseItemTable.FromItemsFile(bytes).WithCokTypes()
            : BaseItemTable.FromItemsFile(bytes)
            : null; // SotSB: its arrow, bolt and scroll types (sotsb-party.md section 8)

    public IReadOnlyList<DaxPicture>? Picture(string file, int id)
    {
        if (Dax(file + ".DAX")?.Block(id) is not { } b)
            return null;
        try
        {
            return Game == Games.GameProfiles.Gtsf ? DaxPicture.DecodePlaneFrames(b, out _) : DaxPicture.DecodeFrames(b);
        }
        catch (DaxFormatException)
        {
            return null;
        }
    }

    public byte[]? ArtData(string file, int id) => Dax(file + ".DAX")?.Block(id);

    public string? SaveFolder => Root;

    /// <summary>The program's tables and texts, or null where the game's are not located yet.</summary>
    public abstract PorProgramData? Program();

    /// <inheritdoc />
    public abstract bool NoWrapOffMap(int script);
}

/// <summary>
/// The player's Pool of Radiance (DOS) folder. It names <see cref="IGameContent"/> again so that its own
/// <see cref="Sound"/> answers for the interface's default.
/// </summary>
public sealed class PorGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Por), IGameContent
{
    /// <summary>PoR v1.3 (<see cref="EclProfiles.Default"/>), whatever the profile's name.</summary>
    public override EclProfile VmProfile => EclProfiles.Default;

    private PorProgramData? _program;
    private bool _programRead;

    public override PorProgramData? Program()
    {
        if (!_programRead)
        {
            _programRead = true;
            _program = PorProgramData.Open(this);
        }
        return _program;
    }

    private PorSound? _sound;
    private bool _soundRead;

    public PorSound? Sound()
    {
        if (!_soundRead)
        {
            _soundRead = true;
            _sound = Find("START.EXE") is { } exe ? PorSound.FromProgram(File.ReadAllBytes(exe)) : null;
        }
        return _sound;
    }

    /// <summary>The program's rule (GAME.OVR 0x2EC5D).</summary>
    public override bool NoWrapOffMap(int script) => script is 0 or 10;
}
