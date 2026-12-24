using GoldBox.Core.Ecl;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Por;

/// <summary>
/// Secret of the Silver Blades on the game host (PLAN step 2): a save loaded with SotSB's own loader
/// (<see cref="SotsbSaveGame"/>, <c>tpov_00f8:2813</c>) and the new game's start (<c>tpov_00a1:07c2</c>), then the area
/// loop's entry on the VM's SotSB handlers (<c>tpov_0050:3db9</c>; script $4BF2 reloaded by id, no script bytes are
/// saved). The chain is PoR's (VM → encounter host → area host → the player's host), as for Curse; what SotSB's screens
/// draw (the entry's redraws, the pictures) is the Client's (rule (b): this host keeps state, the Client draws it from
/// that state, <c>SotsbPictures</c>); the monsters come through <c>SotsbNpcLoader</c> (<see cref="PorGame"/>'s
/// encounter loader).
/// </summary>
public sealed partial class PorGame
{
    /// <summary>SotSB's difficulty level: the globals word $4CF4 (docs/re/sotsb-difficulty.md section 1), set by the camp's
    /// Alter > Level and read by LOADMON's scaling.</summary>
    public const int SotsbLevelCell = 0x4CF4;

    /// <summary>On SotSB, LOADMON's level is the game's own word $4CF4 (<c>tpov_0050:046f</c>), not the DIFFICULTY option;
    /// null for the other games.</summary>
    private static Func<Core.Game.DifficultyLevel>? SotsbDifficulty(IGameContent content, EclMemory memory) =>
        content.Game == GameProfiles.Sotsb || content.Game == GameProfiles.Gtsf // Gateway tpov_0040:0469: the same cell
            ? () => Module.ModuleFeatures.Of(content).Level((Core.Game.DifficultyLevel)SotsbSaveGame.Stored(memory, SotsbLevelCell))
            : null;

    /// <summary>With no player level (a front end without one, the tests): the module's <c>difficulty.default</c>
    /// (VETERAN unless the module says otherwise; s207).</summary>
    private static Func<Core.Game.DifficultyLevel> DefaultDifficulty(IGameContent content)
    {
        var level = Module.ModuleFeatures.Of(content).DefaultLevel;
        return () => level;
    }

    /// <summary>The level word $4CF4 as the camp's Alter > Level reads and writes it (<c>tpov_00e1:1db0</c>).</summary>
    public Core.Game.DifficultyLevel SotsbLevel
    {
        get => (Core.Game.DifficultyLevel)SotsbSaveGame.Stored(Memory, SotsbLevelCell);
        set => SotsbSaveGame.Store(Memory, SotsbLevelCell, (ushort)value);
    }

    /// <summary>
    /// The camp menu's S on SotSB (<c>tpov_00e1:30df</c>) before the writer: the save word $4C3C + 1, back to 0 above 29
    /// (where the program asks its copy-protection question, left out). Counted on the key, so a slot menu left with
    /// Escape still counts, as the program's.
    /// </summary>
    public void SotsbCampSaveCount()
    {
        ushort count = (ushort)(SotsbSaveGame.Stored(Memory, 0x4C3C) + 1);
        SotsbSaveGame.Store(Memory, 0x4C3C, count > 29 ? (ushort)0 : count);
    }

    /// <summary>What SotSB's loader read after the memory, for a game started by <see cref="LoadSotsbSave"/>; null otherwise.</summary>
    public SotsbLoadResult? SotsbLoad { get; private set; }

    /// <summary>A SotSB game loaded by <see cref="LoadSotsbSave"/>: Begin enters the area loop as a load
    /// (<see cref="EclVm.RunLoadedGame"/>), not as a new game.</summary>
    public bool SotsbLoaded { get; private set; }

    /// <summary>True when <paramref name="savePath"/> is a SotSB save: a 5,469-byte <c>SAVGAMx.DAT</c>, or an engine
    /// save for <c>ecl-sotsb-1.3</c>.</summary>
    public static bool IsSotsbSave(string savePath)
    {
        if (Module.Por.PorEngineSave.IsEngineSave(savePath))
            return SotsbEngineSave.IsSotsb(Module.Por.PorEngineSave.Read(savePath));
        return new FileInfo(savePath).Length == SotsbSaveGame.Size;
    }

    /// <summary>
    /// SotSB's main-menu Load of <paramref name="savePath"/> (an original <c>SAVGAMx.DAT</c>, its member files looked up
    /// beside it, then in the content's save folder; or an engine save, its original files rebuilt by
    /// <see cref="SotsbEngineSave.ToOriginalFiles"/>), <paramref name="started"/>, then the area loop's entry
    /// (<see cref="RunSotsbBegin"/>).
    /// </summary>
    /// <exception cref="FormatException">The save is not a SotSB save.</exception>
    public static PorGame FromSotsbSave(IGameContent content, PorViewArt art, string savePath, PorPlayer player, uint seed,
        Action<PorGame>? started = null)
    {
        var g = LoadSotsbSave(content, art, savePath, player, seed);
        started?.Invoke(g);
        g.RunSotsbBegin();
        return g;
    }

    /// <summary>
    /// The loader <c>tpov_00f8:2813</c> up to the area loop: the memory, the party (LoadChar and the join per member),
    /// the wall-set slots as saved, then the map and wall sets it reads (<see cref="SotsbSaveGame.Load"/>; BIGPIC 121 for
    /// $4BE6 = 0 is display, the Client's draw, not this loader's: rule (b)). The roster files it erases are in <see cref="SotsbLoad"/> (the
    /// caller's, under ROSTER DELETES). Nothing runs.
    /// </summary>
    public static PorGame LoadSotsbSave(IGameContent content, PorViewArt art, string savePath, PorPlayer player, uint seed)
    {
        var (savgam, read, problem) = ReadSotsbSave(content, savePath);
        var sg = new SotsbSaveGame(savgam);
        var g = new PorGame(content, art, player, seed);
        RestoreQol(player, savePath); // an engine save hands its QoL sections back; an original file has none
        if (problem is not null)
            g.Vm.Diagnostics.Add(problem);
        var load = g.SotsbLoad = sg.ApplyTo(g.Vm, read);
        RestoreWideHp(g, savePath);
        g.SotsbLoaded = true;
        g.FindSotsbVault(read, savePath, player.OwnSaves);
        if (g.Memory.Party?.Members.Count is var n && n < sg.PartyFileStems.Count)
            g.Vm.Diagnostics.Add($"load: {sg.PartyFileStems.Count - n} of the save's {sg.PartyFileStems.Count} members not found " +
                                 "(their .SAV files are not beside the save or in the content's save folder)");
        art.WallCache.StoresTenAsZero = false;
        art.WallCache.Restore([.. sg.WallSets]);
        if (load.ReadsMap)
            g.Loop.LoadMap(sg.MapId); // tpov_017e:130a: GEO<disk> block $4BC5
        foreach (var (id, slot) in load.WallSetLoads)
            g.AreaHost.LoadWallSet(slot, id); // tpov_017e:101b(id, slot), slot order
        return g;
    }

    /// <summary>
    /// The new game's state on SotSB (<c>tpov_00a1:07c2</c>): fresh VM memory with $4CF4 = 2 (the difficulty, VETERAN),
    /// $4BE6 = 1 and $4BF2 = 0 (so the area loop starts script 17 on disk 2, or the demo's script 3 on disk 1), the party
    /// square DS:89D7 = 7, 13 facing 2, the wall-set slots (0, 1), (−1, −1), (−1, −1), the game speed DS:67D6 = 4, the
    /// disk DS:7420 = 1, DS:67E7 = 4, DS:67E8 = 0; then the menu's party with $7F3E. <paramref name="demo"/> sets the demo
    /// flag DS:67E9 (<see cref="EclVm.NewGameAlternate"/>; START also sets the speed 9 then, sotsb-party.md section 4). The
    /// other globals the routine clears are the program's screens and lists (rule (b): the Client builds its own). Nothing runs:
    /// <see cref="RunSotsbBegin"/>.
    /// </summary>
    public static PorGame SotsbNewGame(IGameContent content, PorViewArt art, EclParty party, PorPlayer player, uint seed,
        bool demo = false)
    {
        var g = new PorGame(content, art, player, seed);
        player.Qol?.NewGame();
        g.SotsbVaultFile = SotsbVault.Write([], []); // a new game has an empty vault of its own
        var m = g.Memory;
        // raw stores, as tpov_00a1:07c2 makes them; the level word $4CF4 (the program's 2, VETERAN) is the module's
        // difficulty.default (s207; VETERAN for the shipped game), the word being the level's own number 0-4
        SotsbSaveGame.Store(m, SotsbLevelCell, (ushort)Module.ModuleFeatures.Of(content).DefaultLevel);
        SotsbSaveGame.Store(m, 0x4BE6, 1);
        SotsbSaveGame.Store(m, 0x4BF2, 0);
        m.Position.X = 7;
        m.Position.Y = 13;
        m.Position.Facing = 2;
        m.GameSpeed = demo ? (byte)9 : (byte)4;
        m.Disk = 1;
        m.GameMode = 4;
        m.PreviousGameMode = 0;
        art.WallCache.StoresTenAsZero = false;
        art.WallCache.Restore([((short)0, (short)1), ((short)-1, (short)-1), ((short)-1, (short)-1)]);
        g.Vm.NewGameAlternate = demo;
        g.Memory.Party = party;
        SotsbSaveGame.Store(g.Memory, 0x7F3E, (ushort)party.Members.Count);
        return g;
    }

    /// <summary>
    /// The developer's <c>--area</c> jump on SotSB (no original path): a new game (<see cref="SotsbNewGame"/>) with
    /// <paramref name="party"/> (none: empty; the area loop's entry then leaves at once, as the program's
    /// <c>tpov_0050:3d56</c> does with nobody in play, so the Client hands it save A's party) with script <paramref name="script"/> in $4BF2 on the disk that holds its ECL block, the party square and facing
    /// set; <paramref name="started"/>, then the area loop's entry as a new game (<see cref="RunSotsbBegin"/>: $4BF2 ≠ 0
    /// starts that script, as Curse's <see cref="EnterCotab"/>).
    /// </summary>
    public static PorGame EnterSotsb(IGameContent content, PorViewArt art, int script, int x, int y, int facing, PorPlayer player,
        uint seed, Action<PorGame>? started = null, EclParty? party = null)
    {
        int disk = content.ScriptDisk(script) ?? throw new ArgumentException($"no ECL block {script} in {content.Origin}");
        var g = SotsbNewGame(content, art, party ?? new EclParty(), player, seed);
        g.Memory.Disk = (byte)disk;
        g.Memory.Position.X = (byte)x;
        g.Memory.Position.Y = (byte)y;
        g.Memory.Position.Facing = (byte)facing;
        SotsbSaveGame.Store(g.Memory, 0x4BF2, (ushort)script);
        started?.Invoke(g);
        g.RunSotsbBegin();
        return g;
    }

    /// <summary>
    /// START's main loop into the area loop <c>tpov_0050:3db9</c>: after a Load as a load (<see cref="EclVm.RunLoadedGame"/>),
    /// else as a new game (<see cref="EclVm.RunAreaEntry"/>: $4BF2 = 0 starts script 17, or 3 in the demo). The entry's
    /// redraws are SotSB's screens, drawn by the Client from the state (rule (b)).
    /// </summary>
    public void RunSotsbBegin()
    {
        EntryRun = SotsbLoaded ? Vm.RunLoadedGame() : Vm.RunAreaEntry();
        if (Loop.Map is { } m)
        {
            m.Bounded = Content.NoWrapOffMap(Vm.CurrentScript);
            var p = Memory.Position;
            p.WallAhead = (byte)m.Wall(p.X, p.Y, p.Facing);
            // The square's event byte, read from the map before the first command: DOSBox-X s171 (a test save with
            // event byte 0 at block 64's hole, 0,12): the trace's P: line shows the map's 0x81 after the init's EXIT and
            // before vector 0's first instruction, and vector 0 takes the hole (event 1). A save written by the program
            // holds the byte already.
            p.EventByte = (byte)m.Event(p.X, p.Y);
        }
    }

    /// <summary>
    /// The party's vault now (<see cref="SotsbVault"/>'s file). The program keeps one <c>vault.dat</c> for every save, so a reload
    /// lost or doubled what was moved since; here it belongs to the game: a load brings its save's, <see cref="SaveSotsb"/>
    /// writes it, a new game starts with an empty one. Null only while a <c>vault.dat</c> is there and cannot be read: a save
    /// then holds no vault, so a later load looks for the file again.
    /// </summary>
    public byte[]? SotsbVaultFile { get; set; }

    private string[] _sotsbVaultFolders = [];

    /// <summary>
    /// The vault of a load: the one the save holds (<paramref name="read"/>; for an original save the <c>vault.dat</c> beside
    /// it), else, for a save made before the vault was part of it, the <c>vault.dat</c> in the save's folder or the player's
    /// save folder. That file is never changed or removed: each old save picks it up on its first load and keeps its own
    /// vault from its next save on.
    /// </summary>
    private void FindSotsbVault(Func<string, byte[]?> read, string savePath, string? ownSaves)
    {
        SotsbVaultFile = read(SotsbVault.FileName);
        if (SotsbVaultFile is not null)
            return;
        _sotsbVaultFolders = [.. new[] { Path.GetDirectoryName(Path.GetFullPath(savePath)), ownSaves }.OfType<string>().Distinct()];
        SotsbVaultNow();
    }

    /// <summary>The vault's pool and items, or null when its old <c>vault.dat</c> is there but cannot be read (the vault must not
    /// open then: what is in the file would be lost).</summary>
    public (uint[] Pool, List<byte[]> Items)? SotsbVaultNow()
    {
        if (SotsbVaultFile is null)
            try
            {
                // the name in any case: a DOS folder copied to Linux has VAULT.DAT
                SotsbVaultFile = _sotsbVaultFolders.Where(Directory.Exists).SelectMany(d => Directory.EnumerateFiles(d))
                    .Where(f => Path.GetFileName(f).Equals(SotsbVault.FileName, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => Path.GetFileName(f) != SotsbVault.FileName) // ours, written last, before a copied one
                    .FirstOrDefault() is { } path
                    ? File.ReadAllBytes(path) : SotsbVault.Write([], []);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Vm.Diagnostics.Add("vault: " + e.Message);
                return null;
            }
        return SotsbVault.Read(SotsbVaultFile);
    }

    /// <summary>SotSB's save writer (<see cref="SotsbSaveGame.Build"/>) on this game: slot <paramref name="letter"/>,
    /// DS:67EB / 67ED, pictures and animation on (<see cref="EclMemory.CotabPicturesOn"/> / <see
    /// cref="EclMemory.CotabAnimationOn"/>: 1 from start-up, the load's $4BFF after one) and the wall-set slots as they
    /// are, with the vault (<see cref="SotsbVaultFile"/>) among the files.</summary>
    public SotsbSaveFiles SaveSotsb(char letter)
    {
        var files = SotsbSaveGame.Build(Memory, Memory.Party ?? new EclParty(), letter, Memory.CotabPicturesOn, Memory.CotabAnimationOn,
            Art.WallCache.Slots);
        return SotsbVaultFile is { } vault ? files with { Files = [.. files.Files, (SotsbVault.FileName, vault)] } : files;
    }

    /// <summary>
    /// The camp menu's Save (<c>tpov_00e1:30df</c>, key S): the save count $4C3C + 1; past 29 the program asks its
    /// copy-protection question (<c>tpov_00e1:039d</c>, left out as PoR's code wheel and Curse's PROTECT) and sets
    /// $4C3C back to 0; then the writer (<see cref="SaveSotsb"/>), so the file holds the new count. The other callers
    /// of the writer (the start menu <c>tpov_00ef:01a1</c>, <c>tpov_0044:0042</c>) do not count.
    /// </summary>
    public SotsbSaveFiles CampSaveSotsb(char letter)
    {
        ushort count = (ushort)(Memory.Cells4900[0x4C3C - 0x4B00] + 1); // straight into the array, not the ECL writer
        if (count > 29)
            count = 0;
        SotsbSaveGame.Store(Memory, 0x4C3C, count);
        return SaveSotsb(letter);
    }

    /// <summary>An engine save's <c>hitPoints</c> (HP above 255; the original files it was rebuilt into hold 255) back on
    /// the loaded members (Curse, SotSB, CoK).</summary>
    internal static void RestoreWideHp(PorGame g, string savePath)
    {
        if (Module.Por.PorEngineSave.IsEngineSave(savePath))
            Module.SavedHitPoints.Restore(Module.Por.PorEngineSave.Read(savePath), g.Memory.Party?.Members);
    }

    /// <summary>The save's <c>SAVGAMx.DAT</c> bytes and a reader of its member files (name → bytes, any case).</summary>
    /// <summary>
    /// The QoL sections of a Curse or SotSB load: an engine save's (the Client writes them into every Save and autosave,
    /// <see cref="Module.QolSaveSections.Attach"/>) go back to their features, as PoR's load does; an original
    /// <c>SAVGAMx.DAT</c> has none, so every feature starts empty. (Until s189 both were reset: a Load lost the automap.)
    /// </summary>
    internal static void RestoreQol(PorPlayer player, string savePath)
    {
        if (player.Qol is not { } qol)
            return;
        if (Module.Por.PorEngineSave.IsEngineSave(savePath))
            qol.Restore(Module.Por.PorEngineSave.Read(savePath));
        else
            qol.Reset();
    }

    private static (byte[] Savgam, Func<string, byte[]?> Read, string? Problem) ReadSotsbSave(IGameContent content, string savePath)
    {
        if (Module.Por.PorEngineSave.IsEngineSave(savePath))
        {
            var doc = Module.Por.PorEngineSave.Read(savePath);
            if (!SotsbEngineSave.IsSotsb(doc))
                throw new FormatException($"{Path.GetFileName(savePath)} is a save for {doc.Vm}, not Secret of the Silver Blades");
            var problem = doc.Module?.Id is { } id && id != Module.Por.PorEngineSave.Identity(content).Id
                ? $"save made with module {id}, playing {Module.Por.PorEngineSave.Identity(content).Id}" : null;
            var files = SotsbEngineSave.ToOriginalFiles(doc, letter: doc.Sotsb?.Slot is { Length: 1 } ? null : 'A')
                .ToDictionary(f => f.Name.ToUpperInvariant(), f => f.Bytes);
            var savgam = files.First(f => f.Key.StartsWith("SAVGAM", StringComparison.Ordinal)).Value;
            return (savgam, name => files.TryGetValue(name.ToUpperInvariant(), out var b) ? b : null, problem);
        }
        var bytes = File.ReadAllBytes(savePath);
        if (bytes.Length != SotsbSaveGame.Size)
            throw new FormatException($"{Path.GetFileName(savePath)} is {bytes.Length} bytes, not a SotSB save ({SotsbSaveGame.Size})");
        string dir = Path.GetDirectoryName(Path.GetFullPath(savePath))!;
        var folders = new[] { dir, content.SaveFolder }.OfType<string>().Where(Directory.Exists)
            .Select(d => Directory.EnumerateFiles(d).GroupBy(f => Path.GetFileName(f).ToUpperInvariant())
                .ToDictionary(x => x.Key, x => x.First()))
            .ToList();
        byte[]? Read(string name) =>
            folders.Select(m => m.TryGetValue(name.ToUpperInvariant(), out var p) ? p : null).FirstOrDefault(p => p is not null)
                is { } path ? File.ReadAllBytes(path) : null;
        return (bytes, Read, null);
    }
}
