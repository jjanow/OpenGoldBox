namespace GoldBox.Client;

/// <summary>The journal entry from the player's own PDF (docs/journal.md "The entry from the PDF").</summary>
public sealed partial class ClientSettings
{
    /// <summary>
    /// Option JOURNAL PAGES, on by default (without a PDF nothing is different): a journal entry the game names is offered as the page of the
    /// player's own PDF (<see cref="LibraryGame.JournalPdf"/>), and the journal list opens each entry so.
    /// </summary>
    public bool JournalPages { get; set; } = true;
}
