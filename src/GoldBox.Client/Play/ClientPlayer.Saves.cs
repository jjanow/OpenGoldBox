using GoldBox.Core.Ecl;

namespace GoldBox.Client.Play;

/// <summary>The SAVES options' side of the player (phase 6 lane F, docs/saves-qol.md).</summary>
public sealed partial class ClientPlayer
{
    /// <summary>The player's save files and the SAVES options; null: the original's slots only (tests, no save folder).</summary>
    public SaveBook? Saves { get; set; }

    /// <summary>The autosaves (<see cref="Autosave"/>); null: none.</summary>
    public Autosave? Autosaves { get; set; }

    /// <summary>A fight is about to be shown (<see cref="Fight(GoldBox.Core.Game.EncounterState, GoldBox.Core.Game.Fight)"/>).</summary>
    public Action? FightStarting { get; set; }

    /// <summary>The area's command line is waiting for a command (the explore screen, once per prompt).</summary>
    public void CommandPrompt(GoldBox.Data.Games.IGameSession game)
    {
        SidePanels = true;
        Autosaves?.Prompt(this, game);
    }

    /// <summary>The adventure menu's SAVE can write (the shell's SAVE, standard on every game): the player has a save book
    /// and the module allows saving anywhere (<see cref="GoldBox.Data.Module.ModuleFeatures.SaveAnywhere"/>; forbidden, the
    /// party saves in camp only).</summary>
    public bool CanSave => (Saves is not null || ModuleSave is not null) && Features.SaveAnywhere;

    /// <summary>The SAVE of a module with its own slot menu and writer (Pools of Darkness), or null.</summary>
    public Action? ModuleSave { get; set; }

    private void BeginSave(char letter, string kind)
    {
        if (Saves is { } book)
            book.Writing = (letter, book.Anywhere ? "anywhere" : kind);
    }

    /// <summary>Writes a game Save: through <see cref="Saves"/> (backups, extra slots), else as the original's slots.</summary>
    private string WriteSave(char letter, GoldBox.Data.Module.EngineSaveDocument save)
    {
        if (Saves is { } book)
            return book.Write(letter, save);
        Directory.CreateDirectory(SaveFolder!);
        var path = Path.Combine(SaveFolder!, GoldBox.Data.Module.Por.PorEngineSave.FileName(letter));
        GoldBox.Data.Module.Por.PorEngineSave.Write(path, save);
        return path;
    }

    /// <summary>
    /// The adventure menu's SAVE (the 1992 shell's, MC; PoR saves only in camp and in the training hall): the camp's Save (0x1FD3E,
    /// <see cref="CampScreens.Save"/>: its slot menu, or the save page, then the save written as the camp writes it,
    /// interface state 2) from the area's command line, without the camp: vector 2 (the pre-camp check) does not run.
    /// The wall sets go into $4AFA–$4AFF and the game speed into $49FC as at a camp Save, which the program's Save does
    /// to memory too. The command line's redraw (START 0x3379 for the state) follows, as after View.
    /// </summary>
    public void SaveAnywhere()
    {
        if (!CanSave)
            return;
        if (ModuleSave is { } save)
        {
            if (Saves is { } own)
                own.Anywhere = true;
            try
            {
                save();
            }
            finally
            {
                if (Saves is { } done)
                    done.Anywhere = false;
            }
            return;
        }
        if (!CanSave || Trade(Game()?.Encounter.State) is not { } t)
            return;
        var camp = CampContextFor(t, DrawInterface);
        // The camp's E is a command read, which writes $49F2 = the current block (0x40DB): without it a save at the
        // first prompt of a new area would hold the old block, and its Load would take that as the current one (0x4070).
        // (Curse's command read writes $4BF2 itself: no PoR cell is written on its memory.)
        // (SotSB: its command read tpov_00d6:08c3 writes no PoR cell either; PoR's cell is not written on its memory.)
        if (Game() is { } g && !ModuleShell.Of(g.Content.Game).CurseFlows)
            g.Memory.Write(GoldBox.Core.Explore.AreaLoop.PreviousScript, g.Loop.PreviousScriptAtRead);
        Saves!.Anywhere = true;
        try
        {
            CampScreens.Save(camp);
        }
        finally
        {
            Saves.Anywhere = false;
        }
        DrawInterface();
    }

    /// <summary>
    /// The save a camp Save would write now (interface state 2), for an autosave: built as <see cref="SaveGame(char, byte)"/>
    /// builds it (the wall sets in $4AFA–$4AFF, the speed in $49FC, the disk in $6E12), with every cell, the disk bytes
    /// and the menu flag the build touches put back afterwards, so play goes on as if nothing was saved; the party's
    /// records are copied (the Amiga's saved names on the copies only). Null with no game or party.
    /// </summary>
    public (byte[] Bytes, EclParty Party)? SaveSnapshot(char slot)
    {
        if (Game() is not { } g || g.Memory is not { Party: { } party } mem)
            return null;
        if (ModuleShell.Of(g.Content.Game).CurseFlows)
            return null; // Curse: CotabSnapshot; SotSB: SotsbSnapshot; CoK: CokSnapshot
        var c4900 = mem.Cells4900.ToArray();
        var c6b00 = mem.Cells6B00.ToArray();
        byte disk = mem.Disk, previous = mem.PreviousDisk;
        bool animates = mem.MenuAnimates;
        byte[] bytes;
        try
        {
            mem.Write(GoldBox.Core.Explore.AreaLoop.PreviousScript, g.Loop.PreviousScriptAtRead); // as at SaveAnywhere
            g.Art.WallCache.WriteTo(mem);
            bytes = GoldBox.Data.Por.PorSaveGame.Build(mem, party.Members.Count, SaveBook.BuildLetter(slot), 2);
        }
        finally
        {
            c4900.CopyTo(mem.Cells4900);
            c6b00.CopyTo(mem.Cells6B00);
            mem.Disk = disk;
            mem.PreviousDisk = previous;
            mem.MenuAnimates = animates;
        }
        var copy = new EclParty();
        foreach (var c in party.Members)
        {
            var m = new EclCharacter([.. c.Record], c.Record.Length);
            m.CopyHpFrom(c);
            foreach (var r in c.Items)
                m.Items.Add([.. r]);
            foreach (var r in c.Effects)
                m.Effects.Add([.. r]);
            copy.Members.Add(m);
        }
        copy.CurrentIndex = party.CurrentIndex;
        return (bytes, copy);
    }

    /// <summary>
    /// The engine save a camp Save would write now on Curse (<see cref="SaveCotab"/>'s build, DS:4FD3 = 2), for an
    /// autosave: the cells the writer stores ($4BFC, $4BFF, $7F12) put back afterwards, so play goes on as if nothing
    /// was saved. Null with no Curse game or party.
    /// </summary>
    public GoldBox.Data.Module.EngineSaveDocument? CotabSnapshot(char slot)
    {
        if (Game() is not { } g || g.Content.Game != GoldBox.Data.Games.GameProfiles.Cotab || g.Memory.Party is null)
            return null;
        var mem = g.Memory;
        ushort speed = mem.Read(0x4BFC), flags = mem.Read(0x4BFF), disk = mem.Read(0x7F12);
        try
        {
            var files = g.SaveCotab(SaveBook.BuildLetter(slot), 2);
            return GoldBox.Data.Module.SavedHitPoints.Attach(GoldBox.Data.Module.Cotab.CotabEngineSave.FromOriginal(files.Savgam,
                files.Read, GoldBox.Data.Module.Por.PorEngineSave.Identity(g.Content), g.Content.LoadBlock,
                new GoldBox.Data.Module.SourceRef { Container = files.SaveName }), g.Memory.Party.Members);
        }
        finally
        {
            mem.Write(0x4BFC, speed);
            mem.Write(0x4BFF, flags);
            mem.Write(0x7F12, disk);
        }
    }

    /// <summary>
    /// The engine save a camp Save would write now on SotSB (<see cref="SaveSotsb"/>'s build), for an autosave: the cells
    /// the writer stores ($4BFC, $4BFF, $7F12, raw) put back afterwards. Null with no SotSB game or party.
    /// </summary>
    public GoldBox.Data.Module.EngineSaveDocument? SotsbSnapshot(char slot)
    {
        if (Game() is not { } g || g.Content.Game != GoldBox.Data.Games.GameProfiles.Sotsb || g.Memory.Party is null)
            return null;
        var mem = g.Memory;
        const int Speed = 0x4BFC, Flags = 0x4BFF, Disk = 0x7F12;
        ushort speed = GoldBox.Data.Module.Sotsb.SotsbSaveGame.Stored(mem, Speed),
            flags = GoldBox.Data.Module.Sotsb.SotsbSaveGame.Stored(mem, Flags),
            disk = GoldBox.Data.Module.Sotsb.SotsbSaveGame.Stored(mem, Disk);
        try
        {
            var files = g.SaveSotsb(SaveBook.BuildLetter(slot));
            return GoldBox.Data.Module.SavedHitPoints.Attach(GoldBox.Data.Module.Sotsb.SotsbEngineSave.FromOriginal(files.Savgam,
                files.Read, GoldBox.Data.Module.Por.PorEngineSave.Identity(g.Content),
                new GoldBox.Data.Module.SourceRef { Container = files.SaveName }), g.Memory.Party.Members);
        }
        finally
        {
            GoldBox.Data.Module.Sotsb.SotsbSaveGame.Store(mem, Speed, speed);
            GoldBox.Data.Module.Sotsb.SotsbSaveGame.Store(mem, Flags, flags);
            GoldBox.Data.Module.Sotsb.SotsbSaveGame.Store(mem, Disk, disk);
        }
    }

    /// <summary>
    /// The engine save a camp Save would write now on Champions of Krynn (<see cref="SaveKrynn"/>'s build, game mode 2), for
    /// an autosave: the cells the writer stores ($4BFC, $4BFF, $7F12, raw) put back afterwards, the camp's save count
    /// left alone. Null with no CoK game or party.
    /// </summary>
    public GoldBox.Data.Module.EngineSaveDocument? CokSnapshot(char slot)
    {
        if (Game() is not { } g || g.Memory.Party is null || !g.IsDkk && g.Content.Game != GoldBox.Data.Games.GameProfiles.Cok)
            return null;
        var mem = g.Memory;
        int[] cells = [0x4BFC, 0x4BFF, 0x7F12];
        var before = cells.Select(a => GoldBox.Data.Module.Sotsb.SotsbSaveGame.Stored(mem, a)).ToArray();
        try
        {
            if (g.IsDkk) // tpov_005a:2808 stores the same cells
                return g.SaveDkkDocument(SaveBook.BuildLetter(slot), 2);
            var files = g.SaveCok(SaveBook.BuildLetter(slot), 2);
            return GoldBox.Data.Module.SavedHitPoints.Attach(GoldBox.Data.Module.Cok.CokEngineSave.FromOriginal(files.Savgam,
                files.Read, GoldBox.Data.Module.Por.PorEngineSave.Identity(g.Content),
                new GoldBox.Data.Module.SourceRef { Container = files.SaveName }), g.Memory.Party.Members);
        }
        finally
        {
            for (int i = 0; i < cells.Length; i++)
                GoldBox.Data.Module.Sotsb.SotsbSaveGame.Store(mem, cells[i], before[i]);
        }
    }

    /// <summary>Writes a Curse, SotSB, CoK or Pools of Darkness snapshot (<see cref="CotabSnapshot"/>, <see cref="SotsbSnapshot"/>, <see cref="CokSnapshot"/>,
    /// <see cref="GoldBox.Data.Pod.PodGame.Save"/>) into autosave slot <paramref name="slot"/>.</summary>
    public string? WriteAutosave(GoldBox.Data.Module.EngineSaveDocument snapshot, char slot, string kind)
    {
        if (Saves is not { } book)
            return null;
        try
        {
            var save = SaveBook.Finish(snapshot, slot);
            book.Writing = (slot, kind);
            save = (Game() is { } g ? g.Qol : Qol)?.Attach(save) ?? save;
            var path = book.Write(slot, save);
            Log.Add($"autosave {slot} ({kind}) to {path}");
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("autosave: " + e.Message);
            return null;
        }
    }

    /// <summary>Writes a snapshot (<see cref="SaveSnapshot"/>) into autosave slot <paramref name="slot"/> (1–9) with the
    /// session's qol sections.</summary>
    public string? WriteAutosave((byte[] Bytes, EclParty Party) snapshot, char slot, string kind)
    {
        if (Saves is not { } book || Game() is not { } g)
            return null;
        try
        {
            var content = g.Content;
            var save = SaveBook.Finish(GoldBox.Data.Module.Por.PorEngineSave.FromOriginal(snapshot.Bytes, snapshot.Party,
                GoldBox.Data.Module.Por.PorEngineSave.Identity(content), content.LoadBlock, content.VmProfile), slot);
            book.Writing = (slot, kind);
            if (g.Qol is { } qol)
                save = qol.Attach(save);
            var path = book.Write(slot, save);
            Log.Add($"autosave {slot} ({kind}) to {path}");
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("autosave: " + e.Message);
            return null;
        }
    }
}
