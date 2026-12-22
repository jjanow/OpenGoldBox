using GoldBox.Characters;

namespace GoldBox.Client.Screens;

/// <summary>
/// The character manager's Hillsfar import (docs/character-format.md section 7 "Hillsfar → Curse", docs/re/hillsfar-import.md):
/// after TAKE IN A GAME FOLDER, a folder holding Hillsfar characters (<c>.HIL</c>) lists them; each can be taken in
/// as Curse does it (merged into the Curse or PoR character of the same name in that folder, or new) or merged into a
/// library character of Curse or PoR. A preview shows the result first; refusals (no Curse program, a character that
/// is not okay, a damaged file) are shown as messages.
/// </summary>
public sealed partial class CharactersScreen
{
    private static List<(string File, string Name)> HillsfarFiles(string dir)
    {
        try
        {
            return CotabHillsfarImport.FolderFiles(dir);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private Page HillsfarList(List<(string File, string Name)> hils)
    {
        var rows = new List<(string, Action)>();
        foreach (var (file, name) in hils)
            rows.Add((Fit(name.ToUpperInvariant(), 15).PadRight(16) + Fit(Path.GetFileName(file).ToUpperInvariant(), 12),
                () => Open(HillsfarChoice(file, name))));
        rows.Add(("BACK", Back));
        return new Page("HILLSFAR CHARACTERS", ["TAKEN IN AS CURSE OF THE AZURE", "BONDS TAKES THEM IN."], rows);
    }

    private Page HillsfarChoice(string file, string name)
    {
        var rows = new List<(string, Action)> { ("AS CURSE DOES IT", () => Open(HillsfarPreview(file, null))) };
        foreach (var c in _lib.List().Where(c => c.Native?.Format is CotabCharacterCodec.FormatId or PorCharacterCodec.FormatId))
        {
            var id = c.Id;
            rows.Add(("INTO " + Fit(c.Name.ToUpperInvariant(), 15) + (c.Native!.Format == PorCharacterCodec.FormatId ? " (POR)" : " (CURSE)"),
                () => Open(HillsfarPreview(file, id))));
        }
        rows.Add(("BACK", Back));
        return new Page(name.ToUpperInvariant(),
            [.. Wrap("AS CURSE DOES IT: MERGED INTO THE CURSE OR POR CHARACTER OF THE SAME NAME IN THAT FOLDER, OR NEW. " +
                     "OR MERGED INTO ONE OF THESE:")], rows);
    }

    private Page HillsfarPreview(string file, string? intoId)
    {
        Page Refusal(string why) => new("HILLSFAR", [.. Wrap(why.ToUpperInvariant())], [("BACK", Back)]);
        if (Context.Cotab is not { } prog)
            return Refusal("The Hillsfar import needs the player's Curse of the Azure Bonds program: start the Client " +
                           "with --cotab and Curse's folder.");
        CharacterDocument? target = intoId is null ? null : _lib.Get(intoId);
        CotabHillsfarImport.Result result;
        try
        {
            if (target is null)
                result = CotabHillsfarImport.FromFolder(file, prog);
            else
            {
                var native = CharacterFormats.Get(target.Native!.Format).Encode(target);
                result = target.Native.Format == CotabCharacterCodec.FormatId
                    ? CotabHillsfarImport.Import(File.ReadAllBytes(file), prog, cotab: native)
                    : CotabHillsfarImport.Import(File.ReadAllBytes(file), prog, por: native);
            }
        }
        catch (Exception e) when (e is ArgumentException or FormatException or IOException or UnauthorizedAccessException
                                      or NotSupportedException or InvalidOperationException)
        {
            return Refusal(e.Message);
        }
        var after = new CotabCharacterCodec().Decode(result.Character, target?.Id);
        if (target is not null)
            after = TransferRules.KeepWideHillsfarHp(target, after with { History = target.History, Edited = target.Edited }); // HP above 255
        var lines = new List<string>
        {
            result.Path switch
            {
                CotabHillsfarImport.ImportPath.Guy => "MERGED INTO THE CURSE CHARACTER.",
                CotabHillsfarImport.ImportPath.Cha => "MERGED INTO THE POR CHARACTER.",
                _ => "A NEW CHARACTER.",
            },
        };
        foreach (var n in result.Notes)
            lines.AddRange(Wrap(n.ToUpperInvariant()));
        if (target is not null)
            foreach (var d in TransferRules.Differences(target, after))
                lines.AddRange(Wrap(d.ToUpperInvariant()));
        else
            lines.AddRange(Details(after));
        return new Page("HILLSFAR: " + after.Name.ToUpperInvariant(), lines,
        [
            ("APPLY", () =>
            {
                _lib.Put(after, "import", CotabCharacterCodec.FormatId, "hillsfar " + Path.GetFileName(file));
                _pages.Clear();
                _pages.Push(Main());
                _selected = 0;
                _top = 0;
                _note = $"{after.Name.TrimEnd().ToUpperInvariant()} TAKEN IN FROM HILLSFAR.";
            }),
            ("CANCEL", Back),
        ]);
    }
}
