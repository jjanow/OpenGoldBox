using GoldBox.Core.Ecl;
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
    /// Curse's parts of the chain: ADDNPC's record comes from Curse's monster loader <c>tpov_00a1:329c</c>
    /// (<see cref="CotabNpcLoader"/>, the current disk's MON block; no rolls, no portrait), not PoR's 0x1F248. A missing
    /// block gives no record: the program shows its message and halts, the VM notes it. The recalculations ADDNPC and
    /// the loader call (GoldBox.Characters <c>CotabVmHooks.Attach</c>) come through <see cref="PorPlayer.ConfigureVm"/>.
    /// </summary>
    private void WireCotab()
    {
        Encounter.NpcLoader = id => CotabNpcLoader.Load(Content.Monster(Memory.Disk, (byte)id));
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
    /// each wall-set slot, or BIGPIC 121 (`[?]` not drawn: the Client's screens are PoR's until G8).</item>
    /// <item><paramref name="started"/>, then the area loop's entry (<see cref="EclVm.RunLoadedGame"/>: DS:4FDB = 1,
    /// vector 4, a pending switch, the first command read).</item>
    /// </list>
    /// The roster files the loader erases are in <see cref="CotabLoad"/>: the caller erases them only when the ROSTER
    /// DELETES option is on (decided s61; <see cref="CotabRosterFiles.Erase"/>). Load's clock words are the saved $4B00
    /// cells as they are (`[?]` their order is not read for Curse; nothing here reads them).
    /// </summary>
    /// <exception cref="FormatException">The save is not a Curse save (another game's engine save, another size).</exception>
    public static PorGame FromCotabSave(IGameContent content, PorViewArt art, string savePath, PorPlayer player, uint seed,
        Action<PorGame>? started = null)
    {
        var (savgam, read, problem) = ReadCotabSave(content, savePath);
        var sg = new CotabSaveGame(savgam);
        var g = new PorGame(content, art, player, seed);
        player.Qol?.Reset(); // no QoL sections in a Curse save
        if (problem is not null)
            g.Vm.Diagnostics.Add(problem);
        var load = g.CotabLoad = sg.ApplyTo(g.Vm, read);
        if (g.Memory.Party?.Members.Count is var n && n < sg.PartyFileStems.Count)
            g.Vm.Diagnostics.Add($"load: {sg.PartyFileStems.Count - n} of the save's {sg.PartyFileStems.Count} members not found " +
                                 "(their .SAV files are not beside the save or in the content's save folder)");
        if (load.ReadsMap)
            g.Loop.LoadMap(sg.MapId); // tpov_0116_130d: GEO<disk> block $4BC5
        foreach (var (id, slot) in load.WallSetLoads)
            g.AreaHost.LoadWallSet(slot, id); // tpov_0116_1025(slot, id), slot order
        if (load.BigPicture121)
            g.Vm.Diagnostics.Add("[?] load: BIGPIC 121 ($4BE6 = 0) is not drawn (Curse's screens: G8)");
        started?.Invoke(g);
        g.EntryRun = g.Vm.RunLoadedGame();
        if (g.Loop.Map is { } m)
        {
            m.Bounded = content.NoWrapOffMap(g.Vm.CurrentScript);
            var p = g.Memory.Position;
            p.WallAhead = (byte)m.Wall(p.X, p.Y, p.Facing);
        }
        return g;
    }

    /// <summary>The save's <c>SAVGAMx.DAT</c> bytes and a reader of its member files (name → bytes, any case).</summary>
    private static (byte[] Savgam, Func<string, byte[]?> Read, string? Problem) ReadCotabSave(IGameContent content, string savePath)
    {
        if (Module.Por.PorEngineSave.IsEngineSave(savePath))
        {
            var doc = Module.Por.PorEngineSave.Read(savePath);
            if (!CotabEngineSave.IsCotab(doc))
                throw new FormatException($"{Path.GetFileName(savePath)} is a save for {doc.Vm}, not Curse of the Azure Bonds");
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
            throw new FormatException($"{Path.GetFileName(savePath)} is {bytes.Length} bytes, not a Curse save ({CotabSaveGame.Size})");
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

/// <summary>
/// The roster erase of Curse's Load (<c>tpov_00a1:0c90</c>, <see cref="CotabLoadResult.ErasedFiles"/>): an option, off
/// by default (decided s61, ROSTER DELETES), and then only in the engine's roster folder, never the game's or a
/// module's.
/// </summary>
public static class CotabRosterFiles
{
    /// <summary>Erases each named file (<c>stem.GUY / .SWG / .FX</c>) found directly in <paramref name="rosterFolder"/>
    /// (any case), each only when present, as the program does. Returns the files removed.</summary>
    public static int Erase(string rosterFolder, IEnumerable<string> names)
    {
        if (!Directory.Exists(rosterFolder))
            return 0;
        var present = Directory.EnumerateFiles(rosterFolder)
            .GroupBy(f => Path.GetFileName(f).ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.First());
        int n = 0;
        foreach (var name in names)
        {
            // A name is a stem plus extension (the stem has no separators: root:61ea drops them); anything else is skipped.
            if (Path.GetFileName(name) != name || !present.TryGetValue(name.ToUpperInvariant(), out var path))
                continue;
            File.Delete(path);
            n++;
        }
        return n;
    }
}
