using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Module.Pod;
using GoldBox.Data.Module.Sotsb;

namespace GoldBox.Data.Por;

/// <summary>
/// Death Knights of Krynn v1.10 on the game host: Champions' wiring (<c>PorGame.Cok.cs</c>, picked by the kit's
/// <see cref="FightKit.Cok"/>) on the byte-cell memory, with its own save files (docs/re/dkk-save.md), four wall-set slots and
/// a vault. The new game is <see cref="DkkNewGame"/>, the load <see cref="LoadDkkSave"/>, the jump <see cref="EnterDkk"/>;
/// Begin is <see cref="RunSotsbBegin"/> as in the other games of the family.
/// </summary>
public sealed partial class PorGame
{
    /// <summary>True on Death Knights' content.</summary>
    public bool IsDkk => Content.Game == GameProfiles.Dkk;

    /// <summary>
    /// The party's vault now (<see cref="PodVault"/>'s file), or null while it has none. The program keeps one
    /// <c>VAULTx.DAT</c> a slot and <c>tmpvault.dat</c> as the working copy (<see cref="PodVault.SaveStep"/>); here it belongs to
    /// the game: a load brings its own, <see cref="SaveDkk"/> writes it, a new game has none. The vault screen reads it with
    /// <see cref="DkkVaultNow"/> and stores <see cref="PodVault.Write"/>'s bytes here.
    /// </summary>
    public byte[]? DkkVaultFile { get; set; }

    /// <summary>The vault as the reader <c>tpov_005a:2e1d</c> gives it: the file, else the money of Champions' bank (the byte
    /// cells $4C33 / $4C34, <see cref="DkkVault.Load"/>).</summary>
    public (uint[] Money, List<byte[]> Items, bool FromBank) DkkVaultNow() =>
        DkkVault.Load(DkkVaultFile, Memory.ReadWordAt(DkkVault.BankCell));

    /// <summary>What Death Knights adds to <see cref="WireCok"/>: nothing the program shares with Champions is wired here.</summary>
    private void WireDkk()
    {
        // LoadChar's and the join's recalculations are the kit's (FightKit.CokRecalc on KrynnTables.Dkk), wired by WireCok.
        // The off-map rule of CALL $C018 / $2DCB's reads: blocks 0 and 0x50 (DkkImporter.NoWrapScripts).
        Encounter.NoWrapOffMap = Content.NoWrapOffMap;
    }

    /// <summary>
    /// The new game's state (the start-up <c>tpov_0065:00e1</c>): Champions' (<see cref="CokNewGame"/>: the areas cleared,
    /// $4CF4 = 3, $4BE6 = 1, $4BF2 = 0, $4CF9-$4CFB = 2, the square 7, 13 facing 0, speed 4) with four wall-set slots
    /// (0, 1), (-1, -1) x 3. The disk is the area loop's: 1 with script 16, or 5 with script 2 for the demo
    /// (<see cref="EclAreaLoopRules.NewGameDisks"/>). Nothing runs: <see cref="RunSotsbBegin"/>.
    /// </summary>
    public static PorGame DkkNewGame(IGameContent content, PorViewArt art, EclParty party, PorPlayer player, uint seed, bool demo = false)
    {
        var g = CokNewGame(content, art, party, player, seed, demo);
        art.RestoreDkkSlots(DkkStartSlots);
        return g;
    }

    /// <summary>DS:C078 as the start-up and the reset leave it.</summary>
    public static IReadOnlyList<(short Id, short Slot)> DkkStartSlots { get; } = [(0, 1), (-1, -1), (-1, -1), (-1, -1)];

    /// <summary>
    /// The reset <c>tpov_0065:08ad</c> of the running game: PROGRAM 0's start menu runs it when Drop or Remove took the last
    /// member away (<c>tpov_0061:010b</c>, the end of its loop). The three areas and the script area cleared, then the new
    /// game's cells, the square 7, 13 facing 2 (the start-up has 0), the slots, speed 4, disk 1, no vault; DS:8C5B := 1
    /// (<see cref="EclVm.RestartArea"/>), so the area loop starts over as a new game when the menu ends. The menu sets the game
    /// mode to 0 and the previous one to 4 right after it.
    /// </summary>
    public void DkkReset()
    {
        var m = Memory;
        m.Cells4900.Clear();
        m.Cells6B00.Clear();
        m.Cells9700.Clear();
        m.LoadScriptBlock(new byte[2]);
        SotsbSaveGame.Store(m, 0x4BE6, 1);
        CokStartCells(m);
        SotsbSaveGame.Store(m, CokDifficultyCell, (ushort)((int)Module.ModuleFeatures.Of(Content).DefaultLevel + 1));
        m.Position.X = 7;
        m.Position.Y = 13;
        m.Position.Facing = 2;
        m.Position.WallAhead = m.Position.EventByte = 0;
        m.GameSpeed = 4;
        m.Disk = 1;
        m.PreviousGameMode = 4;
        m.GameMode = 0;
        m.BigPicture = 0xFF;    // DS:C0E8
        m.LoadedPicture = 0xFF; // DS:C0E9
        m.PictureShown = false; // DS:DB6E-DB70
        m.BigPictureCovers = false; // DS:8C53
        Encounter.State.SpriteShown = false; // DS:DB72
        Encounter.State.Duel = false; // DS:DB64
        Vm.LeaveArea = false; // DS:8C5A; the redraw flags DS:DB74-DB77 keep their values
        m.BigPictureShown = null;
        m.Party ??= new EclParty();
        m.Party.CurrentIndex = -1;
        Art.RestoreDkkSlots(DkkStartSlots);
        DkkVaultFile = null;
        SotsbLoaded = false;
        Qol?.NewGame();
        Vm.RestartArea = true;
    }

    /// <summary>
    /// The save writer <c>tpov_005a:2808</c> on this game (<see cref="DkkSaveGame.Build"/>), and the slot's vault file, which the
    /// program brings along with every save (<see cref="PodVault.SaveStep"/>). <paramref name="gameMode"/> is the DS:8C4E the file
    /// holds: the camp's 2 (<c>tpov_0057</c>), the start menu's 0.
    /// </summary>
    public DkkSaveFiles SaveDkk(char letter, byte? gameMode = null)
    {
        var (mode, previous) = (Memory.GameMode, Memory.PreviousGameMode);
        if (gameMode is { } gm && gm != mode)
        {
            // the start menu tpov_0061:010b: DS:8C4F := 8C4E, 8C4E := 0; the camp tpov_0057 sets 8C4E := 2 and leaves 8C4F
            if (gm == 0)
                Memory.PreviousGameMode = mode;
            Memory.GameMode = gm;
        }
        try
        {
            var files = DkkSaveGame.Build(Memory, Memory.Party ?? new EclParty(), letter, Memory.CotabPicturesOn, Memory.CotabAnimationOn,
                [.. Art.DkkWallSlots.Select(s => ((short)s.Set, (short)s.Slot))]);
            var (money, items, _) = DkkVaultNow();
            return files with { Files = [.. files.Files, (PodVault.FileName(letter), DkkVaultFile ?? PodVault.Write(money, items))] };
        }
        finally
        {
            (Memory.GameMode, Memory.PreviousGameMode) = (mode, previous);
        }
    }

    /// <summary><see cref="SaveDkk"/> as an engine save, with the hit points above 255 beside the records.</summary>
    public Module.EngineSaveDocument SaveDkkDocument(char letter, byte? gameMode = null)
    {
        var files = SaveDkk(letter, gameMode);
        return Module.SavedHitPoints.Attach(DkkEngineSave.FromOriginal(files.Pty, files.Read, Module.Por.PorEngineSave.Identity(Content),
            letter, new Module.SourceRef { Container = files.SaveName }), Memory.Party?.Members);
    }

    /// <summary>The camp menu's Save (<c>tpov_0057:3106</c>, key 0): the count <see cref="DkkCampSaveCount"/>, then the writer with
    /// game mode 2, so the file holds the new count. The word question past 9 is left out, as in the other games.</summary>
    public Module.EngineSaveDocument CampSaveDkkDocument(char letter)
    {
        DkkCampSaveCount(Memory);
        return SaveDkkDocument(letter, 2);
    }

    /// <summary>The camp Save's count, byte 0x1F6 of the first area (cell $4CF6): + 1, 0 once past 9 (Champions' is $4C3C,
    /// <see cref="CokCampSaveCount"/>). Returns the new count.</summary>
    public static byte DkkCampSaveCount(EclMemory m)
    {
        byte count = (byte)(SotsbSaveGame.Stored(m, 0x4CF6) + 1);
        if (count > CokCampSaveLimit)
            count = 0;
        SotsbSaveGame.Store(m, 0x4CF6, count);
        return count;
    }

    /// <summary>True when <paramref name="savePath"/> is a Death Knights save: an engine save for <c>ecl-dkk-1.10</c>, or a
    /// 2,913-byte <c>SAVGAMx.PTY</c>.</summary>
    public static bool IsDkkSave(string savePath) =>
        Module.Por.PorEngineSave.IsEngineSave(savePath) ? DkkEngineSave.IsDkk(Module.Por.PorEngineSave.Read(savePath))
            : new FileInfo(savePath).Length == DkkSaveGame.Size;

    /// <summary>The start menu's Load of <paramref name="savePath"/>, <paramref name="started"/>, then the area loop's entry as a
    /// load (<see cref="RunSotsbBegin"/>).</summary>
    public static PorGame FromDkkSave(IGameContent content, PorViewArt art, string savePath, PorPlayer player, uint seed,
        Action<PorGame>? started = null)
    {
        var g = LoadDkkSave(content, art, savePath, player, seed);
        started?.Invoke(g);
        g.RunSotsbBegin();
        return g;
    }

    /// <summary>
    /// The loader <c>tpov_005a:1ef0</c> up to the area loop (docs/re/dkk-save.md section 3): the memory
    /// (<see cref="DkkSaveGame.ApplyTo"/>), per stem whose <c>.GAM</c> is found LoadChar and the join
    /// (<see cref="DkkSaveGame.LoadChar"/>, <see cref="DkkSaveGame.Join"/>), the disk from $7F12, the four slots as saved, then
    /// the map $4BC5 and slot 0's wall set alone (<see cref="DkkSaveGame.Load"/>), and the slot's vault. Nothing runs.
    /// </summary>
    /// <exception cref="FormatException">The save is not a Death Knights save.</exception>
    public static PorGame LoadDkkSave(IGameContent content, PorViewArt art, string savePath, PorPlayer player, uint seed)
    {
        var (pty, letter, read, problem) = ReadDkkSave(content, savePath);
        var sg = new DkkSaveGame(pty);
        var g = new PorGame(content, art, player, seed);
        RestoreQol(player, savePath);
        if (problem is not null)
            g.Vm.Diagnostics.Add(problem);
        sg.ApplyTo(g.Memory);
        g.Memory.CotabPicturesOn = (byte)(sg.Cell(0x4BFF) >> 1); // DS:8C52
        g.Memory.CotabAnimationOn = (byte)(sg.Cell(0x4BFF) & 1); // DS:8C54
        var party = new EclParty();
        bool recalcMissing = false;
        // tpov_00c5:16d8(0, record) between the two recalculations, which Champions' LoadChar does not have.
        Action<EclCharacter>? strength = g.Vm.CokStatRecalc is null ? null : c => CokAbilities.Recalculate(0, c);
        foreach (var stem in sg.PartyFileStems)
        {
            if (read(stem + DkkSaveGame.RecordExtension) is not { } gam)
                continue;
            var c = DkkSaveGame.LoadChar(g.Vm, gam, read(stem + DkkSaveGame.CasterExtension), read(stem + DkkSaveGame.ItemExtension),
                read(stem + DkkSaveGame.EffectExtension), strength, ref recalcMissing);
            DkkSaveGame.Join(g.Vm, party, c, ref recalcMissing);
        }
        if (recalcMissing)
            g.Vm.Diagnostics.Add("load: members not recalculated (tpov_00cf:0e46 / tpov_00c5:16d8 / tpov_00e5:050b not attached)");
        party.CurrentIndex = party.Members.Count > 0 ? 0 : -1;
        g.Memory.Party = party;
        RestoreWideHp(g, savePath);
        if (party.Members.Count < sg.PartyFileStems.Count)
            g.Vm.Diagnostics.Add($"load: {sg.PartyFileStems.Count - party.Members.Count} of the save's {sg.PartyFileStems.Count} members not found");
        g.Vm.SetCurrentScript(sg.ScriptId, g.Memory.Disk);
        g.SotsbLoaded = true; // Begin enters as a load
        g.DkkVaultFile = letter is { } l ? read(PodVault.FileName(l)) : null;
        var load = sg.Load();
        art.RestoreDkkSlots(sg.WallSets);
        if (load.ReadsMap)
            g.Loop.LoadMap(sg.MapId); // tpov_00f7:111b
        if (load.WallSetLoad is { } w)
            g.AreaHost.LoadWallSet(w.Slot, w.Id); // tpov_00f7:0ec5: slot 0's entry, into the slot it names
        return g;
    }

    /// <summary>
    /// <c>--area</c> on Death Knights (a test start): <see cref="EnterCok"/>'s steps on <see cref="DkkNewGame"/> (the area loop
    /// <c>tpov_002f:2e06</c> and its switch <c>:2d28</c> are Champions').
    /// </summary>
    public static PorGame EnterDkk(IGameContent content, PorViewArt art, int script, int x, int y, int facing, PorPlayer player,
        uint seed, Action<PorGame>? started = null, EclParty? party = null) =>
        EnterKrynn(DkkNewGame(content, art, party ?? new EclParty(), player, seed), script, x, y, facing, started);

    private static (byte[] Pty, char? Letter, Func<string, byte[]?> Read, string? Problem) ReadDkkSave(IGameContent content, string savePath)
    {
        string file = Path.GetFileName(savePath);
        if (Module.Por.PorEngineSave.IsEngineSave(savePath))
        {
            var doc = Module.Por.PorEngineSave.Read(savePath);
            if (!DkkEngineSave.IsDkk(doc))
                throw new FormatException($"{file} is a save for {doc.Vm}, not Death Knights of Krynn");
            var own = Module.Por.PorEngineSave.Identity(content).Id;
            var problem = doc.Module?.Id is { } id && id != own ? $"save made with module {id}, playing {own}" : null;
            char slot = doc.Dkk?.Slot is { Length: 1 } s ? s[0] : 'A';
            var files = DkkEngineSave.ToOriginalFiles(doc, slot).ToDictionary(f => f.Name.ToUpperInvariant(), f => f.Bytes);
            return (files[DkkSaveGame.FileName(slot)], slot, name => files.GetValueOrDefault(name.ToUpperInvariant()), problem);
        }
        var bytes = File.ReadAllBytes(savePath);
        if (bytes.Length != DkkSaveGame.Size)
            throw new FormatException($"{file} is {bytes.Length} bytes, not a Death Knights save ({DkkSaveGame.Size})");
        var folders = new[] { Path.GetDirectoryName(Path.GetFullPath(savePath))!, content.SaveFolder }.OfType<string>().Where(Directory.Exists)
            .Select(d => Directory.EnumerateFiles(d).GroupBy(f => Path.GetFileName(f).ToUpperInvariant()).ToDictionary(x => x.Key, x => x.First()))
            .ToList();
        byte[]? Read(string name) =>
            folders.Select(m => m.GetValueOrDefault(name.ToUpperInvariant())).FirstOrDefault(p => p is not null)
                is { } path ? File.ReadAllBytes(path) : null;
        return (bytes, DkkSaveGame.SlotOfFile(file.ToUpperInvariant()), Read, null);
    }
}
