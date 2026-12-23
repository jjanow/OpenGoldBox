namespace GoldBox.Client;

/// <summary>The OPTIONS page's JOURNAL group (docs/journal.md "The entry from the PDF").</summary>
public sealed partial class SettingToggle
{
    /// <summary>JOURNAL PAGES, and for the running game (none at the main menu) JOURNAL PDF.</summary>
    public static IReadOnlyList<SettingToggle> JournalGroup(ClientSettings settings, Action? saved = null) =>
        settings.CurrentGame is null ? [JournalPages(settings, saved)] : [JournalPages(settings, saved), JournalPdf(settings, saved)];

    /// <summary><see cref="ClientSettings.JournalPages"/>: OFF or ON.</summary>
    public static SettingToggle JournalPages(ClientSettings settings, Action? saved = null) =>
        new("JOURNAL PAGES", ["OFF", "ON"], () => settings.JournalPages ? 1 : 0, i =>
        {
            settings.JournalPages = i != 0;
            (saved ?? settings.Save)();
        },
            ["SHOWS A JOURNAL ENTRY FROM YOUR", "OWN PDF WHEN THE GAME NAMES ONE"])
        {
            Explanation = "WHEN THE GAME NAMES A JOURNAL ENTRY, THE TOP LINE OFFERS IT: F2 OR A CLICK THERE SHOWS " +
                "IT, CUT FROM YOUR OWN PDF OF THE JOURNAL. IN THE JOURNAL LIST (F2) ENTER OR A CLICK SHOWS AN ENTRY. " +
                "NEEDS JOURNAL PDF (BELOW); WITHOUT ONE THE LIST GIVES THE NUMBERS ONLY. OFF: NUMBERS ONLY. " +
                "ON BY DEFAULT. OURS.",
            PadExplanation = "WHEN THE GAME NAMES A JOURNAL ENTRY, THE TOP LINE OFFERS IT: RIGHT STICK DOWN SHOWS " +
                "IT, CUT FROM YOUR OWN PDF OF THE JOURNAL. IN THE JOURNAL LIST (RIGHT STICK DOWN) A SHOWS AN ENTRY. " +
                "NEEDS JOURNAL PDF (BELOW); WITHOUT ONE THE LIST GIVES THE NUMBERS ONLY. OFF: NUMBERS ONLY. " +
                "ON BY DEFAULT. OURS.",
        };

    /// <summary>The running game's <see cref="LibraryGame.JournalPdf"/>, named with the folder picker (which lists PDFs too).</summary>
    public static SettingToggle JournalPdf(ClientSettings settings, Action? saved = null)
    {
        string? Named() => settings.CurrentGame is { } id && settings.Games.TryGetValue(id, out var e) && e.JournalPdf is { Length: > 0 } p ? p : null;
        return new("JOURNAL PDF", w => Named() is { } p ? FolderBrowser.Shorten(Path.GetFileName(p), w) : "AUTO",
            (font, host) => new Screens.FolderPickerScreen(font, host,
                Named() is { } p && Path.GetDirectoryName(p) is { } d ? d : settings.CurrentGameDirectory ?? "",
                chosen =>
                {
                    if (settings.CurrentGame is { } id)
                        settings.Entry(id).JournalPdf = chosen is null ? null : Path.GetFullPath(chosen);
                    (saved ?? settings.Save)();
                },
                title: "JOURNAL PDF", defaultLabel: "AUTO (LOOK BESIDE THE GAME)", writable: false, newFolder: false, files: ".pdf"),
            ["THE PDF OF THIS GAME'S JOURNAL", "(AUTO: LOOKED FOR BESIDE THE GAME)"])
        {
            Explanation = "YOUR PDF OF THIS GAME'S JOURNAL, FOR JOURNAL PAGES. THE PICKER LISTS FOLDERS AND PDFS. SCANS OF " +
                "THE BOOKLET AND THE 1994 REPRINT SHOW JUST THE ENTRY; ANOTHER PDF IS SEARCHED FOR ITS HEADINGS AND " +
                "SHOWN BY THE PAGE. AUTO (DEFAULT): A KNOWN ONE IN OR BESIDE THE GAME'S FOLDER. OURS.",
        };
    }
}
