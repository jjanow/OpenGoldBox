using System.Text.Json;
using GoldBox.Client.Play;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;

namespace GoldBox.Client.Screens;

/// <summary>
/// The character manager's export of a whole save game to its DOS game's files (docs/character-format.md section 9): the game (left
/// out when only one has saves), the save (A to J, K to Z, the autosaves), the folder, then, when files of that save are
/// there, a question. The files are <see cref="EngineSaveExport"/>'s, the importer tool's <c>save-export</c>. A save of A to J
/// keeps its letter; another takes the first letter free in the folder, as the DOS games have only those ten.
/// </summary>
public sealed partial class CharactersScreen
{
    private sealed record SaveRow(char Slot, string Path, EngineSaveDocument Save);

    /// <summary>The saves of one game's folder that can be read, in the save list's order.</summary>
    private static List<SaveRow> SavesIn(string folder)
    {
        var rows = new List<SaveRow>();
        for (int i = 0; i < 26 + 9; i++)
        {
            char slot = (char)(i < 26 ? 'A' + i : '1' + i - 26);
            var path = SaveBook.PathIn(folder, slot);
            if (!File.Exists(path))
                continue;
            try
            {
                rows.Add(new SaveRow(slot, path, PorEngineSave.Read(path)));
            }
            catch (Exception e) when (e is FormatException or IOException or JsonException or InvalidOperationException or UnauthorizedAccessException)
            {
                // not a save this Client reads: the save lists leave it out too
            }
        }
        return rows;
    }

    private static GameProfile? GameOf(EngineSaveDocument save) => GameProfiles.All.FirstOrDefault(g => g.Vm == save.Vm);

    private void ExportSaves()
    {
        var games = GameSaves.Prepend(_saves).Distinct().SelectMany(SavesIn).GroupBy(s => s.Save.Vm)
            .Select(g => (Game: GameOf(g.First().Save), Saves: g.ToList())).Where(g => g.Game is not null).ToList();
        if (games.Count == 0)
            _note = "NO SAVE GAMES YET.";
        else if (games.Count == 1)
            Open(SavesPage(games[0].Game!, games[0].Saves));
        else
            Open(new Page("EXPORT A SAVE GAME", ["OF WHICH GAME?"],
                [.. games.Select(g => (g.Game!.Title.ToUpperInvariant(), (Action)(() => Open(SavesPage(g.Game!, g.Saves))))), ("BACK", Back)]));
    }

    private Page SavesPage(GameProfile game, List<SaveRow> saves) =>
        new("EXPORT A SAVE GAME", [.. Wrap(game.Title.ToUpperInvariant()), "WRITE WHICH SAVE AS THE DOS GAME'S?"],
        [
            .. saves.Select(s => (SaveLabel(s), (Action)(() =>
                PickFolder("EXPORT TO WHICH FOLDER?", game.Id + "-dos", true, dir => PlanSave(s, dir, null), gameFirst: true)))),
            ("BACK", Back),
        ]);

    /// <summary>A save's row: its slot, the first member and how many more, the file's date.</summary>
    private static string SaveLabel(SaveRow s)
    {
        var party = s.Save.Party ?? [];
        string who = party.Count == 0 ? "NO PARTY" : NameOf(party[0].Raw) + (party.Count > 1 ? $" +{party.Count - 1}" : "");
        string slot = SaveBook.IsAutosave(s.Slot) ? "AUTO " + s.Slot : s.Slot.ToString();
        return $"{slot,-7}{Fit(who.ToUpperInvariant(), 18),-18} {File.GetLastWriteTime(s.Path):yyyy-MM-dd}";
    }

    /// <summary>The name every game's record starts with (a length, then the letters).</summary>
    private static string NameOf(byte[] raw) =>
        raw.Length > 0 ? System.Text.Encoding.ASCII.GetString(raw, 1, Math.Min((int)raw[0], Math.Min(15, raw.Length - 1))) : "";

    private void PlanSave(SaveRow s, string dir, char? letter)
    {
        SaveExportPlan plan;
        char slot;
        try
        {
            slot = letter ?? (SaveBook.IsOriginalSlot(s.Slot) ? s.Slot : EngineSaveExport.FreeLetter(dir) ?? 'A');
            plan = EngineSaveExport.Plan(s.Save, dir, slot);
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Open(new Page("EXPORT A SAVE GAME", [.. Wrap(e.Message.ToUpperInvariant())], [("BACK", Back)]));
            return;
        }
        if (!plan.Existing.Any())
        {
            WriteSave(plan, slot, false);
            return;
        }
        // up to 34 files: counted here, named on a page of their own
        var replaced = plan.Files.Select(f => f.Existing).OfType<string>().ToList();
        List<string> lines = ["FILES OF SAVE " + slot + " ARE THERE:", $"  {replaced.Count} REPLACED"];
        if (plan.Stale.Count > 0)
            lines.Add($"  {plan.Stale.Count} REMOVED (NOT IN THIS SAVE)");
        if (replaced.Any(f => string.Equals(Path.GetFileName(f), GoldBox.Data.Module.Sotsb.SotsbVault.FileName, StringComparison.OrdinalIgnoreCase)))
            lines.Add("VAULT.DAT IS SHARED BY EVERY SAVE THERE");
        lines.Add("IN " + FolderBrowser.Shorten(dir, 33));
        var rows = new List<(string, Action)> { ("YES, REPLACE THEM", () => WriteSave(plan, slot, true)) };
        if (EngineSaveExport.FreeLetter(dir) is { } free && free != slot)
            rows.Add(($"WRITE IT AS SAVE {free} INSTEAD", () => { Back(); PlanSave(s, dir, free); }));
        rows.Add(("NAME THE FILES", () => Open(new Page("FILES OF SAVE " + slot, [],
        [
            .. replaced.Select(f => (Fit(Path.GetFileName(f).ToUpperInvariant(), 20) + " REPLACED", (Action)(() => { }))),
            .. plan.Stale.Select(f => (Fit(Path.GetFileName(f).ToUpperInvariant(), 20) + " REMOVED", (Action)(() => { }))),
            ("BACK", Back),
        ]))));
        rows.Add(("NO", Back));
        Open(new Page("REPLACE THEM?", lines, rows));
    }

    private void WriteSave(SaveExportPlan plan, char slot, bool overwrite)
    {
        IReadOnlyList<string> written;
        try
        {
            written = EngineSaveExport.Write(plan, overwrite);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Open(new Page("NOT WRITTEN", [.. Wrap(e.Message.ToUpperInvariant())], [("BACK", Back)]));
            return;
        }
        Refresh(null); // back on the list: a second Confirm must not write again
        _selected = 0;
        List<string> lines = ["WRITTEN TO", FolderBrowser.Shorten(plan.Folder, 36), $"{written[0]} AND {written.Count - 1} MORE FILES.",
            $"LOAD IT IN THE DOS GAME AS SAVE {slot}."];
        // a party's cuts can be more than the page's lines: as rows, which scroll
        var cuts = plan.Cuts.SelectMany(c => Wrap(c.ToUpperInvariant())).ToList();
        Open(new Page("SAVE GAME EXPORTED", lines, [("BACK", Back), .. cuts.Select(c => (c, (Action)(() => { })))]));
    }
}
