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
    public void CommandPrompt(GoldBox.Data.Por.PorGame game) => Autosaves?.Prompt(this, game);

    /// <summary>Save anywhere (<see cref="ClientSettings.SaveAnywhere"/>) is on.</summary>
    public bool SaveAnywhereOn => Saves?.Settings.SaveAnywhere == true;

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
    /// QoL SAVE ANYWHERE (off by default; PoR saves only in camp and in the training hall): the camp's Save (0x1FD3E,
    /// <see cref="CampScreens.Save"/>: its slot menu, or the save page, then the save written as the camp writes it,
    /// interface state 2) from the area's command line, without the camp: vector 2 (the pre-camp check) does not run.
    /// The wall sets go into $4AFA–$4AFF and the game speed into $49FC as at a camp Save, which the program's Save does
    /// to memory too. The command line's redraw (START 0x3379 for the state) follows, as after View.
    /// </summary>
    public void SaveAnywhere()
    {
        if (!SaveAnywhereOn || Trade(Game()?.Encounter.State) is not { } t)
            return;
        var camp = CampContextFor(t, DrawInterface);
        // The camp's E is a command read, which writes $49F2 = the current block (0x40DB): without it a save at the
        // first prompt of a new area would hold the old block, and its Load would take that as the current one (0x4070).
        if (Game() is { } g)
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
        if (g.Content.Game == GoldBox.Data.Games.GameProfiles.Cotab)
            return null; // no Curse save writer yet (SaveGame)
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
            foreach (var r in c.Items)
                m.Items.Add([.. r]);
            foreach (var r in c.Effects)
                m.Effects.Add([.. r]);
            if (AmigaView.On)
                m.Name = AmigaView.SavedName(m.Name);
            copy.Members.Add(m);
        }
        copy.CurrentIndex = party.CurrentIndex;
        return (bytes, copy);
    }

    /// <summary>Writes a snapshot (<see cref="SaveSnapshot"/>) into autosave slot <paramref name="slot"/> (1–9) with the
    /// session's qol sections; no roster deletes (<see cref="GameSaved"/>), since the player saved nothing.</summary>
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
