using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Cok;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Por;

/// <summary>
/// Champions of Krynn v1.2 on the game host (s220 lane X): what the encounter host and the VM need from the game. The
/// encounter opcodes pick CoK's bodies by themselves (<see cref="EncounterHost.LoadMonster"/> → <see cref="CokEclMonsters"/>,
/// <see cref="EncounterHost.Treasure"/> → <see cref="CokEclTreasure"/>, CoK's monster loader <c>tpov_009e:161b</c>);
/// wired here: the level word and the program's stat recalculation.
/// </summary>
public sealed partial class PorGame
{
    /// <summary>CoK's level word $4CF4 (globals +0x3E8; <c>tpov_009a:2272</c>'s menu writes 1–5), read by LOADMON.</summary>
    public const ushort CokDifficultyCell = 0x4CF4;

    /// <summary>The level word a new game starts with (<c>tpov_0061:005b</c> / <c>:0843</c> store 3: the menu's middle).</summary>
    public const ushort CokStartLevel = 3;

    /// <summary>
    /// The level word $4CF4 as the camp's Alter > Level reads and writes it (<c>tpov_009a:2272</c>: N S V A C store 1–5;
    /// Escape or a member key keeps it). LOADMON reads the same word (<see cref="CokEclMonsters.Level"/>); a stored value
    /// outside 1–5 (which scales nothing) reads as the nearest level.
    /// </summary>
    public DifficultyLevel CokLevel
    {
        get => (DifficultyLevel)Math.Clamp(SotsbSaveGame.Stored(Memory, CokDifficultyCell) - 1, 0, 4);
        set => SotsbSaveGame.Store(Memory, CokDifficultyCell, (ushort)((int)value + 1));
    }

    /// <summary>
    /// CoK's new-game cells on top of Curse's (<see cref="CotabNewGame"/>): start-up <c>tpov_0061:005b</c> and the reset
    /// after the area loop <c>tpov_0061:0843</c> both clear the 0x800-byte globals and then store the level word
    /// $4CF4 := 3 and the three moon phases := 2 (<c>:0413</c>, <c>:0980</c>; <see cref="CokMoons.Start"/>); the day
    /// counters stay 0 from the clear. $4BE6 = 1, $4BF2 = 0 and the square 7, 13 are Curse's.
    /// </summary>
    public static void CokStartCells(EclMemory m)
    {
        m.Write(CokDifficultyCell, CokStartLevel);
        CokMoons.Start(m);
    }

    /// <summary>
    /// The new game's state on CoK (the start-up <c>tpov_0061:005b</c>, before the start menu <c>tpov_00a4:01b4</c>;
    /// START's loop <c>root:01f8</c> then sets the disk DS:5782 := 1, or 2 and the speed DS:4B38 := 9 for the demo): the
    /// 0x800-byte globals cleared, then $4BE6 = 1, $4BF2 = 0 (so Begin's area loop starts script 36, or the demo's 57),
    /// the level word $4CF4 = 3 (the module's default level + 1, <see cref="CokEclMonsters.Level"/>; 3 = VETERAN for the
    /// shipped game) and the moons $4CF9-$4CFB = 2 (<see cref="CokStartCells"/>); the square DS:6D85 = 7, 13 facing 0;
    /// the wall-set slots (0, 1), (−1, −1), (−1, −1); speed 4, game mode DS:4B49 = 4, DS:4B4A = 0. SotSB's routine
    /// (<see cref="SotsbNewGame"/>) with CoK's level word, facing, moons and demo disk. The shipped <c>SAVGAMA.DAT</c>
    /// holds this state with six members (<c>CokNewGameTests</c>). Nothing runs: <see cref="RunSotsbBegin"/>.
    /// </summary>
    public static PorGame CokNewGame(IGameContent content, PorViewArt art, EclParty party, PorPlayer player, uint seed,
        bool demo = false)
    {
        var g = SotsbNewGame(content, art, party, player, seed, demo);
        var m = g.Memory;
        m.Position.Facing = 0; // DS:6D87 := 0 (SotSB's start-up stores 2)
        m.Disk = demo ? (byte)2 : (byte)1; // root:01f8: DS:5782 := 2 with the demo flag DS:4B4B
        CokStartCells(m);
        SotsbSaveGame.Store(m, CokDifficultyCell, (ushort)((int)Module.ModuleFeatures.Of(content).DefaultLevel + 1));
        return g;
    }

    /// <summary>CoK's camp-save count limit:<c>tpov_009a:2c31</c> asks its question once $4C3C passes 9 (SotSB's 29).</summary>
    public const int CokCampSaveLimit = 9;

    /// <summary>
    /// CoK's save writer <c>tpov_009e:22de</c> on this game (<see cref="CokSaveGame.Build"/>); <paramref name="gameMode"/>
    /// is the DS:4B49 the file holds (the camp menu <c>tpov_009a:2c3e</c> sets 2 while it runs).
    /// </summary>
    public SotsbSaveFiles SaveCok(char letter, byte? gameMode = null)
    {
        byte mode = Memory.GameMode;
        if (gameMode is { } gm)
            Memory.GameMode = gm;
        try
        {
            return CokSaveGame.Build(Memory, Memory.Party ?? new EclParty(), letter, Memory.CotabPicturesOn,
                Memory.CotabAnimationOn, Art.WallCache.Slots);
        }
        finally
        {
            Memory.GameMode = mode;
        }
    }

    /// <summary>
    /// The camp menu's Save (<c>tpov_009a:2c31</c>, key S): the save count $4C3C + 1; past 9 the program asks its
    /// copy-protection question (<c>FUN_31d1_0376</c>, left out as Curse's PROTECT and SotSB's), redraws the screen
    /// (<c>tpov_00e6:2c17</c>, display) and sets $4C3C back to 0; then the writer (<see cref="SaveCok"/>) with game mode 2,
    /// so the file holds the new count. The quit question after it is the shell's.
    /// </summary>
    public SotsbSaveFiles CampSaveCok(char letter)
    {
        CokCampSaveCount(Memory);
        return SaveCok(letter, 2);
    }

    /// <summary><c>tpov_009a:2c31</c>'s count before the writer: $4C3C + 1, 0 once past <see cref="CokCampSaveLimit"/>
    /// (straight into the cells, not the ECL writer). Returns the new count.</summary>
    public static ushort CokCampSaveCount(EclMemory m)
    {
        ushort count = (ushort)(SotsbSaveGame.Stored(m, 0x4C3C) + 1);
        if (count > CokCampSaveLimit)
            count = 0;
        SotsbSaveGame.Store(m, 0x4C3C, count);
        return count;
    }

    /// <summary>
    /// CoK's host parts, the one entry point (s220 lanes X and W, joined by Z1): the level word LOADMON reads; LoadChar's /
    /// ADDNPC's recalculations <c>tpov_00e6:0d20</c> / <c>tpov_00f7:0433</c> (<see cref="CokRecalc.Attach"/>, a game
    /// folder's data segment or a module's, <c>CokRecalcRules</c>; a module imported before s227 has none: the records
    /// stay as stored, with a diagnostic), the outside engine's recalculation, and the item handler <c>tpov_00a8:1d96</c> that ROB's and
    /// DESTROY ITEMS' unready runs (<see cref="EclVm.CokItemHandler"/>, <see cref="CokItems.Handler"/>).
    /// </summary>
    private void WireCok(FightKit? kit)
    {
        // tpov_003e:0465: a hostile record's HP and maximum scaled for the word 1-5 (CokEclMonsters.Level); a module
        // that forbids the level choice plays at its default. Anything else scales nothing, as the program.
        var features = Module.ModuleFeatures.Of(Content);
        Encounter.Difficulty = () => features.Level(CokEclMonsters.Level(Memory.Read(CokDifficultyCell)));
        if (kit?.CokRecalc is { } recalc)
        {
            recalc.Attach(Vm);
            OutsideEffects.Recalculate = c => Vm.CokStatRecalc?.Invoke(c);
            if (kit.Dkk)
                foreach (var fx in (EffectHandlers[])[OutsideEffects, Vm.Effects]) // DKoK's level drain tpov_0068:14c7 outside fights
                    (fx.DkkTraining, fx.DkkClassRecalc) = (kit.CokTraining, recalc.Class);
        }
        if (kit is { Dkk: true, CokTraining: { } training })
            Encounter.DkkCanTrain = c => DkkTempleSpells.SetCanTrain(c, training); // tpov_003b:02fa
        // The magic resistance tpov_00db:04f3 (classes 6 and 9) reads the casting level tpov_00e6:29fe of spell DS:6B33,
        // through the spell table: the explore engine has no FightSpells, so it is given the kit's (FightSpells.CokCasterLevel).
        if (kit?.Spells is { } spells)
            OutsideEffects.SpellTable ??= spells;
        Vm.CokItemHandler = (c, readied, item) => CokItems.Handler(c, readied, item,
            new CokItemCalls(OutsideEffects, m => Vm.Diagnostics.Add("(b) " + m)));
        if (kit is { Dkk: true, CokTraining: { } trains })
            Vm.DkkCanTrain = c => trains.AbleToTrain(c.Record) ? (byte)1 : (byte)0; // a script's experience: tpov_00cf:38c7
    }

    /// <summary>True when <paramref name="savePath"/> is a CoK save: an engine save for <c>ecl-cok-1.2</c>. An original
    /// <c>SAVGAMx.DAT</c> is SotSB's size (5,469 bytes), so the caller's game picks it (the Client's CokModule).</summary>
    public static bool IsCokEngineSave(string savePath) =>
        Module.Por.PorEngineSave.IsEngineSave(savePath) && CokEngineSave.IsCok(Module.Por.PorEngineSave.Read(savePath));

    /// <summary>
    /// <c>--area</c> on CoK (a test start): the new game's state (<see cref="CokNewGame"/>) with <paramref name="party"/>, the square and the script's disk, then the block
    /// entered as a NEWECL from no area does it (tpov_003e:0c9a: $4BF2 := the old id, here 0; the loader; the init
    /// vector), not through the area loop's entry: CoK's inits skip their LOADFILES when $4BF2 already names the block
    /// (block 32: <c>COMPARE [$4BF2],#32 / IFEQ / EXIT</c>, the loaded-game case whose map the loader brings). Without a
    /// NEWECL $4BF2 := the block (the loop's store), then the first command read. A NEWECL in the init is left pending
    /// (PoR's <see cref="Enter"/>; CoK's area loop tpov_003e:3c28 is Curse's step for step, cok-ecl.md section 7.13).
    /// </summary>
    public static PorGame EnterCok(IGameContent content, PorViewArt art, int script, int x, int y, int facing, PorPlayer player,
        uint seed, Action<PorGame>? started = null, EclParty? party = null) =>
        EnterKrynn(CokNewGame(content, art, party ?? new EclParty(), player, seed), script, x, y, facing, started);

    /// <summary><see cref="EnterCok"/>'s steps on a new game of either Krynn program (Death Knights': <see cref="EnterDkk"/>).</summary>
    private static PorGame EnterKrynn(PorGame g, int script, int x, int y, int facing, Action<PorGame>? started)
    {
        var content = g.Content;
        int disk = content.ScriptDisk(script) ?? throw new ArgumentException($"no ECL block {script} in {content.Origin}");
        g.Memory.Disk = (byte)disk;
        g.Memory.Position.X = (byte)x;
        g.Memory.Position.Y = (byte)y;
        g.Memory.Position.Facing = (byte)facing;
        SotsbSaveGame.Store(g.Memory, 0x4BF2, 0);
        g.Vm.LoadScript(script, disk);
        started?.Invoke(g);
        g.EntryRun = g.Vm.RunVector(g.Vm.Profile.InitVector);
        if (!g.Vm.ScriptChanged)
            SotsbSaveGame.Store(g.Memory, 0x4BF2, (ushort)script);
        g.Vm.CommandRead();
        if (g.Loop.Map is { } m)
        {
            m.Bounded = content.NoWrapOffMap(script);
            var p = g.Memory.Position;
            p.WallAhead = (byte)m.Wall(p.X, p.Y, p.Facing);
            p.EventByte = (byte)m.Event(p.X, p.Y);
        }
        return g;
    }

    /// <summary>
    /// CoK's main-menu Load of <paramref name="savePath"/> (<see cref="LoadCokSave"/>), <paramref name="started"/>, then
    /// the area loop's entry as a load (<see cref="RunSotsbBegin"/>: <see cref="EclVm.RunLoadedGame"/>; CoK's area loop
    /// tpov_003e:3c28 is Curse's step for step, ledger).
    /// </summary>
    public static PorGame FromCokSave(IGameContent content, PorViewArt art, string savePath, PorPlayer player, uint seed,
        Action<PorGame>? started = null)
    {
        var g = LoadCokSave(content, art, savePath, player, seed);
        started?.Invoke(g);
        g.RunSotsbBegin();
        return g;
    }

    /// <summary>
    /// CoK's loader <c>tpov_009e:1b34</c> up to the area loop (docs/re/cok-save.md section 1, "SotSB's order step for
    /// step"): the memory as SotSB's (<see cref="SotsbSaveGame.ApplyTo(EclMemory)"/>: the three word areas, the position,
    /// the modes, DS:4B4D / 4B4F from $4BFF, the speed from $4BFC, $7F3E := 0, the disk from $7F12, the same offsets in
    /// the 5,469-byte file); per name slot whose <c>.sav</c> is found, LoadChar <c>tpov_009e:11e5</c>
    /// (<see cref="CokSaveGame.LoadRecord"/>, <see cref="CokSaveGame.ReadItems"/>, <see cref="CokSaveGame.ReadEffects"/>,
    /// the stat recalculation <c>tpov_00e6:0d20</c> and the class step <c>tpov_00f7:0433</c>: <see cref="CokSaveGame.LoadChar"/>)
    /// and the join <c>tpov_009e:1989</c> (<see cref="CokSaveGame.Join"/>: +0x137 the lowest free icon slot, appended, made
    /// current, $7F3E + 1); then the map $4BC5 and the wall
    /// sets (<see cref="CokSaveGame.Load"/>). Nothing runs.
    /// </summary>
    public static PorGame LoadCokSave(IGameContent content, PorViewArt art, string savePath, PorPlayer player, uint seed)
    {
        var (savgam, read, problem) = ReadCokSave(content, savePath);
        var cg = new CokSaveGame(savgam);
        var g = new PorGame(content, art, player, seed);
        RestoreQol(player, savePath);
        if (problem is not null)
            g.Vm.Diagnostics.Add(problem);
        new SotsbSaveGame(savgam).ApplyTo(g.Memory); // the same file layout and cells (cok-save.md section 1)
        var party = new EclParty();
        bool recalcMissing = false;
        SotsbSaveGame.Store(g.Memory, CokSaveGame.PartySizeCell, 0); // the loader zeroes $7F3E; each join adds 1
        foreach (var stem in cg.PartyFileStems)
        {
            if (read(stem + CokSaveGame.RecordExtension) is not { } sav)
                continue;
            var c = CokSaveGame.LoadChar(g.Vm, sav, read(stem + CokSaveGame.ItemExtension),
                read(stem + CokSaveGame.EffectExtension), ref recalcMissing);
            CokSaveGame.Join(g.Vm, party, c, ref recalcMissing);
        }
        if (recalcMissing)
            g.Vm.Diagnostics.Add("load: members not recalculated (tpov_00e6:0d20 / tpov_00f7:0433 not attached)");
        party.CurrentIndex = party.Members.Count > 0 ? 0 : -1;
        g.Memory.Party = party;
        RestoreWideHp(g, savePath); // an engine save's hitPoints (HP above 255; the rebuilt files hold 255)
        if (party.Members.Count < cg.PartyFileStems.Count)
            g.Vm.Diagnostics.Add($"load: {cg.PartyFileStems.Count - party.Members.Count} of the save's {cg.PartyFileStems.Count} members not found");
        g.Vm.SetCurrentScript(cg.ScriptId, g.Memory.Disk);
        g.SotsbLoaded = true; // Begin enters as a load
        var load = cg.Load();
        art.WallCache.StoresTenAsZero = false;
        art.WallCache.Restore([.. cg.WallSets]);
        if (load.ReadsMap)
            g.Loop.LoadMap(cg.MapId); // tpov_010b:130d
        foreach (var (id, slot) in load.WallSetLoads)
            g.AreaHost.LoadWallSet(slot, id); // tpov_010b:1025
        return g;
    }

    private static (byte[] Savgam, Func<string, byte[]?> Read, string? Problem) ReadCokSave(IGameContent content, string savePath)
    {
        if (Module.Por.PorEngineSave.IsEngineSave(savePath))
        {
            var doc = Module.Por.PorEngineSave.Read(savePath);
            if (!CokEngineSave.IsCok(doc))
                throw new FormatException($"{Path.GetFileName(savePath)} is a save for {doc.Vm}, not Champions of Krynn");
            var problem = doc.Module?.Id is { } id && id != Module.Por.PorEngineSave.Identity(content).Id
                ? $"save made with module {id}, playing {Module.Por.PorEngineSave.Identity(content).Id}" : null;
            var files = CokEngineSave.ToOriginalFiles(doc, letter: doc.Cok?.Slot is { Length: 1 } ? null : 'A')
                .ToDictionary(f => f.Name.ToUpperInvariant(), f => f.Bytes);
            var savgam = files.First(f => f.Key.StartsWith("SAVGAM", StringComparison.Ordinal)).Value;
            return (savgam, name => files.TryGetValue(name.ToUpperInvariant(), out var b) ? b : null, problem);
        }
        var bytes = File.ReadAllBytes(savePath);
        if (bytes.Length != CokSaveGame.Size)
            throw new FormatException($"{Path.GetFileName(savePath)} is {bytes.Length} bytes, not a CoK save ({CokSaveGame.Size})");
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
