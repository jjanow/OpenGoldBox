using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Cotab;

namespace GoldBox.Data.Por;

/// <summary>
/// Curse of the Azure Bonds on the game host (docs/multi-game.md, PLAN step 1 G6): a save loaded into play with Curse's
/// own loader and its ADDNPC loader. The host chain is PoR's (VM → <see cref="Core.Game.EncounterHost"/> →
/// <see cref="Core.Explore.AreaHost"/> → the player's host); what differs is wired here, and the PoR-cell routines of
/// the load (<see cref="ReloadSavedMap"/>, <see cref="LoadRecovery"/>, <see cref="RunLoadedEntry"/>) are not run on
/// Curse memory, whose cells there hold other values.
/// </summary>
public sealed partial class PorGame
{
    /// <summary>What Curse's loader read after the memory (map, wall sets, the files to erase), for a game started by
    /// <see cref="FromCotabSave"/>; null otherwise.</summary>
    public CotabLoadResult? CotabLoad { get; private set; }

    /// <summary>
    /// Curse's parts of the chain: LOADMON's and ADDNPC's records come from Curse's monster loader <c>tpov_00a1:329c</c>
    /// (<see cref="CotabNpcLoader"/>, the current disk's MON block, 422 bytes; no rolls, no icon colours, no portrait),
    /// not PoR's 0x1EEAA / 0x1F248. A missing
    /// block gives no record: the program shows its message and halts, the VM notes it. The recalculations ADDNPC and
    /// the loader call (GoldBox.Characters <c>CotabVmHooks.Attach</c>) come through <see cref="PorPlayer.ConfigureVm"/>.
    /// </summary>
    private void WireCotab()
    {
        Encounter.MonsterLoader = id => CotabNpcLoader.Load(Content.Monster(Memory.Disk, (byte)id));
    }

    /// <summary>True when <paramref name="savePath"/> is a Curse save: a 13,149-byte <c>SAVGAMx.DAT</c>, or an engine
    /// save for <c>ecl-cotab-1.3</c>.</summary>
    public static bool IsCotabSave(string savePath)
    {
        if (Module.Por.PorEngineSave.IsEngineSave(savePath))
            return CotabEngineSave.IsCotab(Module.Por.PorEngineSave.Read(savePath));
        return new FileInfo(savePath).Length == CotabSaveGame.Size;
    }

    /// <summary>
    /// Curse's main-menu Load (<c>tpov_00a1:37b5</c>, then the area loop's entry <c>tpov_003c:3758</c>; cotab-ecl.md
    /// "Loading a save") of <paramref name="savePath"/>: an original <c>SAVGAMx.DAT</c> (its member files looked up beside
    /// it, then in the content's save folder) or an engine save (<c>x.json</c>, its original files rebuilt by
    /// <see cref="CotabEngineSave.ToOriginalFiles"/>).
    /// <list type="number">
    /// <item>The memory, the party and the script (<see cref="CotabSaveGame.ApplyTo(EclVm, Func{string, byte[]?})"/>;
    /// each member through LoadChar <c>tpov_00a1:22a0</c>, whose recalculations need Curse's program:
    /// <see cref="EclVm.CotabLoadRecalc"/>, attached with the other hooks through <see cref="PorPlayer.ConfigureVm"/>).</item>
    /// <item>What the loader reads after it (<see cref="CotabSaveGame.Load"/>): the map $4BC5 from the current disk, then
    /// each wall-set slot, or BIGPIC 121 (the big-picture load, <see cref="GoldBox.Core.Explore.CotabPictures.Load"/>).</item>
    /// <item><paramref name="started"/>, then the area loop's entry (<see cref="EclVm.RunLoadedGame"/>: DS:4FDB = 1,
    /// vector 4, a pending switch, the first command read).</item>
    /// </list>
    /// The roster files the loader erases are in <see cref="CotabLoad"/>; none is erased (the roster keeps every
    /// character, user s193). Load's clock words are the saved $4B00
    /// cells as they are ((b): their order is not read for Curse, and nothing reads them, so no play depends on it).
    /// </summary>
    /// <exception cref="FormatException">The save is not a Curse save (another game's engine save, another size).</exception>
    public static PorGame FromCotabSave(IGameContent content, PorViewArt art, string savePath, PorPlayer player, uint seed,
        Action<PorGame>? started = null)
    {
        var g = LoadCotabSave(content, art, savePath, player, seed);
        started?.Invoke(g);
        g.RunCotabBegin();
        return g;
    }

    /// <summary>
    /// The start menu's Load (<c>tpov_00a1:37b5</c> from <c>tpov_00a7:01cc</c>): <see cref="FromCotabSave"/> up to the
    /// area loop: the memory, the party (LoadChar per member), the map and wall sets the loader reads. Nothing runs: the
    /// menu stays up with the loaded party and its Begin (<see cref="RunCotabBegin"/>) enters the area loop with DS:4FDB
    /// set. The roster files the loader erases are in <see cref="CotabLoad"/> (the caller's, under ROSTER DELETES).
    /// </summary>
    public static PorGame LoadCotabSave(IGameContent content, PorViewArt art, string savePath, PorPlayer player, uint seed)
    {
        var (savgam, read, problem) = ReadCotabSave(content, savePath);
        var sg = new CotabSaveGame(savgam);
        var g = new PorGame(content, art, player, seed);
        RestoreQol(player, savePath); // an engine save hands its QoL sections back; an original file has none
        if (problem is not null)
            g.Vm.Diagnostics.Add(problem);
        var load = g.CotabLoad = sg.ApplyTo(g.Vm, read);
        if (content.Game == GameProfiles.Gtsf)
            g.GtsfVaultFile = VaultLetter(sg, savePath) is { } letter ? read(Module.Gtsf.GtsfVault.FileName(letter)) : null;
        content.RepairSavedScript(g.Vm.CurrentScript, g.Memory.ScriptArea);
        RestoreWideHp(g, savePath);
        g.CotabPictures = load.Ds4FD7;
        g.CotabAnimation = load.Ds4FD8;
        g.CotabLoaded = true;
        if (g.Memory.Party?.Members.Count is var n && n < sg.PartyFileStems.Count)
            g.Vm.Diagnostics.Add($"load: {sg.PartyFileStems.Count - n} of the save's {sg.PartyFileStems.Count} members not found " +
                                 "(their .SAV files are not beside the save or in the content's save folder)");
        // DS:722E + 4(k-1) from the file (offset 12808), then the reloads (tpov_0116_1025 rewrites the slots it fills)
        art.WallCache.StoresTenAsZero = false;
        art.WallCache.Restore([.. sg.WallSets]);
        if (load.ReadsMap)
            g.Loop.LoadMap(sg.MapId); // tpov_0116_130d: GEO<disk> block $4BC5
        foreach (var (id, slot) in load.WallSetLoads)
            g.AreaHost.LoadWallSet(slot, id); // tpov_0116_1025(slot, id), slot order
        if (load.BigPicture121) // tpov_00a1:3d8d: the big-picture load (0x79); the entry's redraw draws it
            GoldBox.Core.Explore.CotabPictures.Load(g.Memory, GoldBox.Core.Explore.CotabPictures.Overland);
        return g;
    }

    /// <summary>DS:4FD7 (pictures on) and DS:4FD8 (animation on): the start-up sets both to 1 (<c>tpov_0060:0054</c>),
    /// a Load takes them from $4BFF, camp Alter changes them, the save writes them into $4BFF; the new-game reset
    /// <c>tpov_0060:06e5</c> keeps them.</summary>
    public byte CotabPictures { get => Memory.CotabPicturesOn; set => Memory.CotabPicturesOn = value; }
    public byte CotabAnimation { get => Memory.CotabAnimationOn; set => Memory.CotabAnimationOn = value; }

    /// <summary>A Curse game loaded by <see cref="LoadCotabSave"/> (the loader's DS:4FDB = 1): Begin enters the area loop
    /// as a load (<see cref="EclVm.RunLoadedGame"/>), not as a new game.</summary>
    public bool CotabLoaded { get; private set; }

    /// <summary>
    /// The new game's start state on Curse (<c>tpov_0060:0054</c> at start-up, <c>tpov_0060:06e5</c> after each area
    /// loop; then START's main loop sets the disk DS:5C08 = 2, or 1 and the game speed 9 for the demo): fresh VM memory
    /// with $4BE6 = 1 (and $4BF2 = 0, so the area loop starts script 1), the party square DS:7229 = 7, 13 facing
    /// <paramref name="start"/>'s (0 at start-up, 2 east after a reset: the two routines differ there), the game speed
    /// DS:4FC2 = 4, DS:4FD3 = 4, DS:4FD4 = 0, the wall-set slots (0, 1), (−1, −1), (−1, −1), and the menu's party with
    /// $7F3E. Nothing runs: <see cref="RunCotabBegin"/>.
    /// </summary>
    public static PorGame CotabNewGame(IGameContent content, PorViewArt art, EclParty party, PorPlayer player, uint seed,
        CotabStartState start)
    {
        var g = new PorGame(content, art, player, seed);
        player.Qol?.NewGame(); // no save: the QoL sections start empty, the new game's settings at their defaults
        var m = g.Memory;
        m.Write(0x4BE6, 1); // DGROUP_4fb2 + 0x1cc
        m.Write(CotabStartMenu.ScriptCell, 0); // + 0x1e4
        m.Position.X = 7;
        m.Position.Y = 13;
        m.Position.Facing = content.Game == GameProfiles.Gtsf ? (byte)2 : start.Facing; // tpov_0067:0a24 sets 2 every time
        m.GameSpeed = start.Demo ? (byte)9 : (byte)4;
        m.Disk = start.Demo ? (byte)1 : (byte)2;
        m.GameMode = 4;
        m.PreviousGameMode = 0;
        art.WallCache.StoresTenAsZero = false;
        art.WallCache.Reset();
        g.CotabPictures = start.Pictures;
        g.CotabAnimation = start.Animation;
        g.Vm.NewGameAlternate = start.Demo;
        if (content.Game == GameProfiles.Cok)
            CokStartCells(m);
        if (content.Game == GameProfiles.Gtsf)
            m.Write(GtsfDifficultyCell, 2); // tpov_0067:010f
        g.SetCotabParty(party);
        return g;
    }

    /// <summary>
    /// <c>--area</c> on Curse (a test start, as PoR's <see cref="Enter"/>): the new game's state
    /// (<see cref="CotabNewGame"/>, no party), the square, $4BF2 = <paramref name="script"/> and its disk, then the area
    /// loop's entry as for a script switch (the block loaded by id, its init and vector 4).
    /// </summary>
    public static PorGame EnterCotab(IGameContent content, PorViewArt art, int script, int x, int y, int facing, PorPlayer player,
        uint seed, Action<PorGame>? started = null)
    {
        int disk = content.ScriptDisk(script) ?? throw new ArgumentException($"no ECL block {script} in {content.Origin}");
        var g = CotabNewGame(content, art, new EclParty(), player, seed, CotabStartState.StartUp);
        g.Memory.Disk = (byte)disk;
        g.Memory.Position.X = (byte)x;
        g.Memory.Position.Y = (byte)y;
        g.Memory.Position.Facing = (byte)facing;
        g.Memory.Write(CotabStartMenu.ScriptCell, (ushort)script);
        started?.Invoke(g);
        g.RunCotabBegin();
        return g;
    }

    /// <summary>The menu's party into the game: the list, the first member current, $7F3E = the count.</summary>
    public void SetCotabParty(EclParty party)
    {
        Memory.Party = party;
        Memory.Write(Vm.Profile.Cells.PartySize, (ushort)party.Members.Count);
    }

    /// <summary>
    /// Begin (OVR 0x2056A): DS:4FD3 back to its value at the menu's entry (<paramref name="modeAtEntry"/>, the menu sets
    /// it to 0 while it runs), $7EA8 = 0; then START's main loop runs the area loop <c>tpov_003c:3758</c>: after a Load
    /// as a load (DS:4FDB = 1, <see cref="EclVm.RunLoadedGame"/>), else as a new game (<see cref="EclVm.RunAreaEntry"/>:
    /// $4BF2 = 0 starts script 1).
    /// </summary>
    public void RunCotabBegin(byte? modeAtEntry = null)
    {
        if (modeAtEntry is { } mode)
            Memory.GameMode = mode;
        Memory.Write(CotabStartMenu.HallCell, 0);
        // The loop's redraw after a loaded game's vector 4 (tpov_003c:3852, EclVm.EntryRedraw): the redraw
        // tpov_00ed:2a29 while DS:8B88 = 1 (mode 4: the 3D layout with its text window cleared, the view, the party list
        // and the position line), then the view redraw tpov_010d:00ba: the picture vector 4 left up comes down.
        void Interface() => Loop.DrawInterface();
        void View()
        {
            if (Core.Explore.CotabPictures.ViewRedraw(Memory, Memory.Read(Vm.Profile.Cells.ViewFlag) == 0, Vm.LeaveArea, null))
                Loop.Redraw();
        }
        // The LOADFILES / LOADPIECES handler's end (tpov_003c:0d8d): the layout, party list and position line, no view.
        void Layout() => Loop.DrawLayout();
        Vm.EntryInterfaceDue += Interface;
        Vm.EntryViewRedraw += View;
        Vm.EntryLayoutDrawn += Layout;
        try
        {
            EntryRun = CotabLoaded ? Vm.RunLoadedGame() : Vm.RunAreaEntry();
        }
        finally
        {
            Vm.EntryInterfaceDue -= Interface;
            Vm.EntryViewRedraw -= View;
            Vm.EntryLayoutDrawn -= Layout;
        }
        if (Loop.Map is { } m)
        {
            m.Bounded = Content.NoWrapOffMap(Vm.CurrentScript);
            var p = Memory.Position;
            p.WallAhead = (byte)m.Wall(p.X, p.Y, p.Facing);
        }
    }

    /// <summary>
    /// Curse's save writer (<c>tpov_00a1:3f5e</c>, <see cref="CotabSaveGame.Build"/>) on this game: slot
    /// <paramref name="letter"/>, the pictures / animation flags and the wall-set slots as they are. The cells it stores
    /// ($4BFC, $4BFF, $7F12) stay written, as in the program.
    /// </summary>
    /// <param name="gameMode">DS:4FD3 while the caller's screen is up, when the engine does not keep it in
    /// <see cref="EclMemory.GameMode"/>: the camp menu <c>tpov_009d:242b</c> sets 2 and restores it when it leaves.</param>
    public CotabSaveFiles SaveCotab(char letter, byte? gameMode = null)
    {
        byte mode = Memory.GameMode;
        if (gameMode is { } g)
            Memory.GameMode = g;
        try
        {
            var files = CotabSaveGame.Build(Memory, Memory.Party ?? new EclParty(), letter, CotabPictures, CotabAnimation, Art.WallCache.Slots);
            return GtsfVaultFile is { } vault ? files with { Files = [.. files.Files, (Module.Gtsf.GtsfVault.FileName(letter), vault)] } : files;
        }
        finally
        {
            Memory.GameMode = mode;
        }
    }

    /// <summary>Gateway's difficulty cell $4CF4, 0 to 4.</summary>
    public const ushort GtsfDifficultyCell = 0x4CF4;

    /// <summary>Gateway's vault now (<see cref="Module.Gtsf.GtsfVault"/>'s file), or null while the party has none. A load brings its
    /// slot's, <see cref="SaveCotab"/> writes it with the save, a new game has none.</summary>
    public byte[]? GtsfVaultFile { get; set; }

    /// <summary>The slot letter of a save: the members' stems, else the file's own name.</summary>
    private static char? VaultLetter(CotabSaveGame sg, string savePath) =>
        sg.PartyFileStems.FirstOrDefault() is { Length: >= 7 } s && s.StartsWith("CHRDAT", StringComparison.OrdinalIgnoreCase) ? s[6]
        : Path.GetFileNameWithoutExtension(savePath) is { Length: 7 } n && n.StartsWith("SAVGAM", StringComparison.OrdinalIgnoreCase) ? n[6]
        : null;

    /// <summary>The save's <c>SAVGAMx.DAT</c> bytes and a reader of its member files (name → bytes, any case).</summary>
    private static (byte[] Savgam, Func<string, byte[]?> Read, string? Problem) ReadCotabSave(IGameContent content, string savePath)
    {
        if (Module.Por.PorEngineSave.IsEngineSave(savePath))
        {
            var doc = Module.Por.PorEngineSave.Read(savePath);
            if (!CotabEngineSave.IsCotab(doc) || doc.Vm != content.Game.Vm)
                throw new FormatException($"{Path.GetFileName(savePath)} is a save for {doc.Vm}, not {content.Game.Title}");
            var problem = doc.Module?.Id is { } id && id != Module.Por.PorEngineSave.Identity(content).Id
                ? $"save made with module {id}, playing {Module.Por.PorEngineSave.Identity(content).Id}" : null;
            // The stored stems are kept, so the loader finds the members by the names the save names.
            var files = CotabEngineSave.ToOriginalFiles(doc, letter: doc.Cotab?.Slot is { Length: 1 } ? null : 'A')
                .ToDictionary(f => f.Name.ToUpperInvariant(), f => f.Bytes);
            var savgam = files.First(f => f.Key.StartsWith("SAVGAM", StringComparison.Ordinal)).Value;
            return (savgam, name => files.TryGetValue(name.ToUpperInvariant(), out var b) ? b : null, problem);
        }
        var bytes = File.ReadAllBytes(savePath);
        if (bytes.Length != CotabSaveGame.Size)
            throw new FormatException($"{Path.GetFileName(savePath)} is {bytes.Length} bytes, not a {content.Game.Title} save ({CotabSaveGame.Size})");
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

/// <summary>How a Curse new game starts (<see cref="PorGame.CotabNewGame"/>).</summary>
/// <param name="Facing">DS:722B: 0 at start-up (<c>tpov_0060:0054</c>), 2 after the reset <c>tpov_0060:06e5</c>.</param>
/// <param name="Pictures">DS:4FD7 (1 at start-up; kept by the reset).</param>
/// <param name="Animation">DS:4FD8 (1 at start-up; kept by the reset).</param>
/// <param name="Demo">DS:4FD5: the demo (disk 1, speed 9, script 82).</param>
public sealed record CotabStartState(byte Facing = 0, byte Pictures = 1, byte Animation = 1, bool Demo = false)
{
    public static CotabStartState StartUp { get; } = new();
}

/// <summary>
/// Curse's roster folder: Add's list, a character's files, the roster writer. The program's roster erase
/// (<c>tpov_00a1:0c90</c>, <see cref="CotabLoadResult.ErasedFiles"/>) is not followed: the roster keeps every
/// character (ROSTER DELETES removed, user s193).
/// </summary>
public static class CotabRosterFiles
{
    /// <summary>
    /// Add's list for the source Curse (<c>tpov_00a1:0465</c> with DS:759E = 0: the save folder's <c>*.guy</c> through
    /// <c>tpov_00a1:008b</c>): each roster file's stem and the character's name, by file name.
    /// </summary>
    public static List<(string Stem, string Name)> List(string rosterFolder)
    {
        if (!Directory.Exists(rosterFolder))
            return [];
        return [.. Directory.EnumerateFiles(rosterFolder)
            .Where(f => Path.GetExtension(f).Equals(".GUY", StringComparison.OrdinalIgnoreCase))
            .Select(f => (Path.GetFileNameWithoutExtension(f).ToUpperInvariant(), File.ReadAllBytes(f)))
            .Where(x => x.Item2.Length == CotabSaveGame.RecordFileSize)
            .Select(x => (x.Item1, new EclCharacter(x.Item2, CotabSaveGame.RecordFileSize).Name))
            .OrderBy(x => x.Item1, StringComparer.Ordinal)];
    }

    /// <summary>A roster character's files (<c>STEM.GUY</c>, <c>.SWG</c>, <c>.FX</c>; any case), or null without the record.</summary>
    public static (byte[] Record, byte[]? Items, byte[]? Effects)? Read(string rosterFolder, string stem)
    {
        byte[]? F(string ext) => Directory.Exists(rosterFolder)
            ? Directory.EnumerateFiles(rosterFolder).FirstOrDefault(f => Path.GetFileName(f).Equals(stem + ext, StringComparison.OrdinalIgnoreCase))
                is { } p ? File.ReadAllBytes(p) : null
            : null;
        return F(".GUY") is { } r ? (r, F(".SWG"), F(".FX")) : null;
    }

    /// <summary>True when the roster holds <paramref name="stem"/><c>.GUY</c> (the writer's overwrite question).</summary>
    public static bool Exists(string rosterFolder, string stem) => Read(rosterFolder, stem) is not null;

    /// <summary>
    /// The roster writer <c>tpov_00a1:0dfc</c> without a stem: <c>STEM.GUY</c> written, then <c>.SWG</c> and <c>.FX</c>
    /// erased and written again when the lists are not empty (<see cref="CotabSaveGame.RosterFiles"/>, renamed to
    /// <paramref name="stem"/> when the player gave a new file name).
    /// </summary>
    public static void Write(string rosterFolder, EclCharacter c, string? stem = null)
    {
        Directory.CreateDirectory(rosterFolder);
        string s = stem ?? CotabSaveGame.RosterStem(c.Name);
        var present = Directory.EnumerateFiles(rosterFolder).ToList();
        foreach (var ext in (string[])[".GUY", ".SWG", ".FX"])
            foreach (var f in present.Where(f => Path.GetFileName(f).Equals(s + ext, StringComparison.OrdinalIgnoreCase)))
                File.Delete(f);
        foreach (var (name, bytes) in CotabSaveGame.RosterFiles(c))
            File.WriteAllBytes(Path.Combine(rosterFolder, s + Path.GetExtension(name)), bytes);
    }
}
