namespace GoldBox.Client.Play;

/// <summary>
/// The save list pages (phase 6 lane F, docs/saves-qol.md), run on the logic thread through the screen's requests:
/// a <see cref="ListRequest"/> page (keyboard, mouse and pad as every list page) and a <see cref="TextRequest"/> for a
/// backup's note (typed, or picked from the letter grid with the pad or mouse). Used in place of the program's slot
/// menus while <see cref="SaveBook.PageOn"/>; with it off the callers ask the program's menus as before.
/// </summary>
public static class SavePages
{
    public const string LoadWord = "LOAD", SaveWord = "SAVE", BackupsWord = "BACKUPS", RestoreWord = "RESTORE", ExitWord = "EXIT";

    /// <summary>The note's longest length (the text line's room after its prompt).</summary>
    public const int NoteLength = 24;

    public const string NotePrompt = "NOTE: ";

    private static List<ListLine> Header(string title) =>
    [
        new(title, 15, 1),
        new($"   {"AREA",-SaveAreaNames.Width} GAME TIME", 11, 1),
    ];

    /// <summary>
    /// Load: every save present (A–Z, then the autosaves under their heading); LOAD picks one, BACKUPS (with BACKUPS
    /// on) lists the highlighted slot's backups to restore, EXIT or Cancel gives up. The slot, or null.
    /// </summary>
    public static char? PickLoad(SaveBook book, Func<PlayerRequest, object?> ask)
    {
        int row = 0;
        while (true)
        {
            var entries = book.LoadEntries();
            if (entries.Count == 0)
                return null;
            var rows = new List<string>();
            var labels = new HashSet<int>();
            var at = new List<SaveEntry?>();
            foreach (var e in entries)
            {
                if (SaveBook.IsAutosave(e.Slot) && (at.Count == 0 || at[^1] is { } prev && !SaveBook.IsAutosave(prev.Slot)))
                {
                    labels.Add(rows.Count);
                    rows.Add("AUTOSAVES");
                    at.Add(null);
                }
                rows.Add(e.Row);
                at.Add(e);
            }
            var actions = new List<string> { LoadWord };
            if (book.Settings.SaveBackups)
                actions.Add(BackupsWord);
            actions.Add(ExitWord);
            int exit = actions.Count - 1;
            var a = ask(new ListRequest(Header("LOAD WHICH GAME?"), rows, actions, exit)
            {
                Labels = labels,
                RowActions = new HashSet<int>(Enumerable.Range(0, exit)),
                Selected = Math.Clamp(row, 0, rows.Count - 1) is var r && labels.Contains(r) ? Math.Min(r + 1, rows.Count - 1) : r,
            }) as ListAnswer ?? new ListAnswer(exit, 0);
            if (a.Action < 0 || a.Action >= exit || a.Row < 0 || a.Row >= at.Count || at[a.Row] is not { } picked)
                return null;
            row = a.Row;
            if (actions[a.Action] == LoadWord)
                return picked.Slot;
            if (actions[a.Action] == BackupsWord && !SaveBook.IsAutosave(picked.Slot)) // autosaves keep no backups
                BackupsPage(book, picked.Slot, ask);
        }
    }

    /// <summary>
    /// Save: every slot (A–J, K–Z with MORE SLOTS on) with the save it holds or EMPTY; SAVE picks one. Over a save with
    /// BACKUPS on, the note for the backup is asked (Enter alone: none) and left in <see cref="SaveBook.PendingNote"/>.
    /// The slot, or null (EXIT, Cancel).
    /// </summary>
    public static char? PickSave(SaveBook book, Func<PlayerRequest, object?> ask)
    {
        var slots = book.SaveSlots().ToList();
        var rows = slots.Select(s => book.Entry(s)?.Row ?? $"{SaveBook.Label(s),-2} EMPTY").ToList();
        var a = ask(new ListRequest(Header("SAVE WHICH GAME?"), rows, [SaveWord, ExitWord], 1)
        {
            RowActions = new HashSet<int> { 0 },
        }) as ListAnswer ?? new ListAnswer(1, 0);
        if (a.Action != 0 || a.Row < 0 || a.Row >= slots.Count)
            return null;
        char slot = slots[a.Row];
        book.PendingNote = null;
        if (book.Settings.SaveBackups && book.PathOf(slot) is not null
            && ask(new TextRequest(NotePrompt, false, NoteLength) { KeepsCase = false }) is string note)
            book.PendingNote = note.Trim() is { Length: > 0 } t ? t : null;
        return slot;
    }

    /// <summary>A slot's backups, newest first, each with its note; RESTORE puts the highlighted one back (the slot's
    /// save becomes a backup first), EXIT goes back.</summary>
    private static void BackupsPage(SaveBook book, char slot, Func<PlayerRequest, object?> ask)
    {
        var backups = book.Backups(slot);
        var rows = new List<string>();
        var labels = new HashSet<int>();
        var at = new List<SaveEntry?>();
        foreach (var b in backups)
        {
            rows.Add(b.Row);
            at.Add(b);
            labels.Add(rows.Count);
            // when the backed-up save was written (the file's time; the year left out to keep the row), then the note
            rows.Add("  " + b.Written.ToString("MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                + (b.Note is { } note ? " " + note : ""));
            at.Add(null);
        }
        if (rows.Count == 0)
        {
            labels.Add(0);
            rows.Add("NO BACKUPS.");
            at.Add(null);
        }
        var a = ask(new ListRequest(Header($"BACKUPS OF {SaveBook.Label(slot)}"), rows, [RestoreWord, ExitWord], 1)
        {
            Labels = labels,
            RowActions = new HashSet<int> { 0 },
        }) as ListAnswer ?? new ListAnswer(1, 0);
        if (a.Action == 0 && a.Row >= 0 && a.Row < at.Count && at[a.Row] is { } picked)
            book.Restore(picked);
    }
}
