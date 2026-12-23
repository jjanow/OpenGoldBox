using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>One save on the save list: its slot, file, area, game time and when the file was written.</summary>
/// <param name="Slot">A–J (the original's), K–Z (the Client's own), 1–9 (autosaves).</param>
/// <param name="Note">A backup's note (<see cref="SaveBook.Backups"/>), else null.</param>
/// <param name="Number">A backup's number, else 0.</param>
public sealed record SaveEntry(char Slot, string Path, string Area, string Time, DateTime Written, string? Note = null, int Number = 0)
{
    /// <summary>The list row: slot, area, game time (37 columns at most).</summary>
    public string Row => $"{SaveBook.Label(Slot, Number),-2} {Area,-SaveBook.AreaWidth} {Time}".TrimEnd();
}

/// <summary>
/// The player's save files for the SAVES options (phase 6 lane F, docs/saves-qol.md): where each slot's engine save
/// lives, the save list's rows, the numbered backups with their notes, the rotating autosaves, and the qol section
/// <c>saves</c>. With every SAVES option off nothing here changes a file the original slots use: slots A–J are written
/// where they always were (<c>x.json</c> in the save folder), and the extra slots, autosaves and backups live in
/// subfolders the program's slot menus never look at.
/// </summary>
public sealed class SaveBook
{
    /// <summary>The AUTOSAVE row's values: off, or the number of rotating files.</summary>
    public static readonly int[] AutosaveCounts = [0, 3, 5, 9];

    /// <summary>Subfolders of the save folder: slots K–Z, the autosaves, the backups (with their notes file).</summary>
    public const string MoreFolder = "more", AutoFolder = "auto", BackupFolder = "backups", NotesFile = "notes.json";

    /// <summary>The qol section key (<see cref="QolSaveSections"/>).</summary>
    public const string QolKey = "saves";

    private readonly ClientSettings _settings;

    public SaveBook(ClientSettings settings, string folder)
    {
        _settings = settings;
        Folder = folder;
    }

    /// <summary>The player's save folder (<see cref="ClientSettings.SavesFolder"/>).</summary>
    public string Folder { get; }

    public ClientSettings Settings => _settings;

    /// <summary>Slots A–J: the file the program's Load would read (the player's, then the module's shipped saves), or null.</summary>
    public Func<char, string?>? OriginalSlot { get; init; }

    /// <summary>The module's area document of a script (<c>areas/&lt;id&gt;.json</c>), or null: the names come from it.</summary>
    public Func<int, AreaDocument?>? ModuleArea { get; init; }

    /// <summary>The longest area name the list shows (the row's area column).</summary>
    public const int AreaWidth = 19;

    /// <summary>
    /// The name of a save's place, from the module only (docs/saves-qol.md "Area names"): the area of the save's
    /// script <paramref name="block"/> ($49F2) names it; on the overland (location type 2–4, the map cell is stale
    /// there) its <c>overland.name</c>, else its <c>mapNames</c> entry for <paramref name="map"/> ($49C5); then its
    /// <c>name</c> (not the importer's placeholder "Script n"); else <c>AREA n</c>. Upper case, cut to <see cref="AreaWidth"/>.
    /// </summary>
    public static string AreaName(int locationType, int map, int block, Func<int, AreaDocument?>? area)
    {
        var a = area?.Invoke(block);
        string? n = locationType is >= 2 and <= 4 ? a?.Overland?.Name : a?.MapNames?.GetValueOrDefault(map);
        string name = (n is { Length: > 0 } ? n : AreaDocument.PlaceName(a?.Name) is { } own ? own : $"AREA {block}").ToUpperInvariant();
        return name.Length > AreaWidth ? name[..AreaWidth] : name;
    }


    public static bool IsOriginalSlot(char c) => char.ToUpperInvariant(c) is >= 'A' and <= 'J';
    public static bool IsMoreSlot(char c) => char.ToUpperInvariant(c) is >= 'K' and <= 'Z';
    public static bool IsAutosave(char c) => c is >= '1' and <= '9';

    /// <summary>A slot's label on the page: the letter, an autosave's digit (under its heading), a backup by its number.</summary>
    public static string Label(char slot, int number = 0) =>
        number > 0 ? $"{number}" : char.ToUpperInvariant(slot).ToString();

    /// <summary>The slot letter <see cref="PorSaveGame.Build(GoldBox.Core.Ecl.EclMemory, int, char, byte)"/> takes: the
    /// slot itself for A–J, else A (the stems of an extra slot's save are never used: see <see cref="Finish"/>).</summary>
    public static char BuildLetter(char slot) => IsOriginalSlot(slot) ? slot : 'A';

    /// <summary>
    /// A save for an extra slot or an autosave has no slot letter (<see cref="PorSaveLayout.Slot"/> null): an export to
    /// the DOS game's files must name one, A–J (<c>goldbox-import save-export SAVE.json OUTDIR SLOT</c>; the member
    /// files are named after it). A–J saves are left as they are.
    /// </summary>
    public static EngineSaveDocument Finish(EngineSaveDocument save, char slot) =>
        IsOriginalSlot(slot) ? save
        : save.Por is { } por ? save with { Por = por with { Slot = null } }
        : save.Pod is { } pod ? save with { Pod = pod with { Slot = null } }
        : save;

    /// <summary>Where a Save into <paramref name="slot"/> writes.</summary>
    public string WritePath(char slot) => PathIn(Folder, slot);

    /// <summary>The file of <paramref name="slot"/> below the save folder <paramref name="folder"/>.</summary>
    public static string PathIn(string folder, char slot) => slot switch
    {
        _ when IsAutosave(slot) => Path.Combine(folder, AutoFolder, $"auto-{slot}.json"),
        _ when IsMoreSlot(slot) => Path.Combine(folder, MoreFolder, PorEngineSave.FileName(slot)),
        _ => Path.Combine(folder, PorEngineSave.FileName(slot)),
    };

    /// <summary>The file a Load of <paramref name="slot"/> reads, or null when there is none.</summary>
    public string? PathOf(char slot)
    {
        if (IsOriginalSlot(slot))
            return OriginalSlot?.Invoke(char.ToUpperInvariant(slot)) ?? (File.Exists(WritePath(slot)) ? WritePath(slot) : null);
        if (IsMoreSlot(slot) || IsAutosave(slot))
            return File.Exists(WritePath(slot)) ? WritePath(slot) : null;
        return null;
    }

    // ---- writing ----------------------------------------------------------------------------------------------------

    /// <summary>The note for the backup the next <see cref="Write"/> makes (asked by the save page), or null.</summary>
    public string? PendingNote { get; set; }

    /// <summary>What the save being written is (<c>camp</c>, <c>hall</c>, <c>menu</c>, <c>anywhere</c>, <c>auto-area</c>,
    /// <c>auto-fight</c>) and its slot: the qol section <c>saves</c> (<see cref="QolSection"/>) while it is set.</summary>
    public (char Slot, string Kind)? Writing { get; set; }

    /// <summary>Set by the Save anywhere command while its save is written (the kind <c>anywhere</c>).</summary>
    public bool Anywhere { get; set; }

    /// <summary>
    /// Writes <paramref name="save"/> into <paramref name="slot"/>. A file already there (not an autosave) first moves to <c>backups/x.N.json</c> (N one more than the slot's highest) with <see cref="PendingNote"/>.
    /// Returns the path written.
    /// </summary>
    public string Write(char slot, EngineSaveDocument save)
    {
        var path = WritePath(slot);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (!IsAutosave(slot) && File.Exists(path))
                Backup(slot, path, PendingNote);
            PorEngineSave.Write(path, save);
            return path;
        }
        finally
        {
            PendingNote = null;
            Writing = null;
        }
    }

    /// <summary>The qol section <c>saves</c> for the save being written (null when no write is under way): <c>{"kind": …, "slot": …}</c>, the slot
    /// only for K–Z and autosaves.</summary>
    public JsonNode? QolSection()
    {
        if (Writing is not var (slot, kind))
            return null;
        var o = new JsonObject { ["kind"] = kind };
        if (!IsOriginalSlot(slot))
            o["slot"] = slot.ToString();
        return o;
    }

    /// <summary>Registers <see cref="QolKey"/>: written by <see cref="QolSection"/>; a Load needs nothing back.</summary>
    public void Register(QolSaveSections qol) => qol.Register(QolKey, QolSection, _ => { });

    // ---- autosaves --------------------------------------------------------------------------------------------------

    /// <summary>The autosave slot to write next: the first of 1..N with no file, else the oldest.</summary>
    public char NextAutosave()
    {
        int n = Math.Clamp(_settings.Autosaves, 1, 9);
        char oldest = '1';
        var when = DateTime.MaxValue;
        for (int i = 1; i <= n; i++)
        {
            char c = (char)('0' + i);
            var p = WritePath(c);
            if (!File.Exists(p))
                return c;
            var t = File.GetLastWriteTimeUtc(p);
            if (t < when)
            {
                when = t;
                oldest = c;
            }
        }
        return oldest;
    }

    // ---- the list ---------------------------------------------------------------------------------------------------

    /// <summary>The slots a Save may write: A–Z (K–Z standard since s207; an export to the DOS game names an A–J slot).</summary>
    public IEnumerable<char> SaveSlots() =>
        Enumerable.Range('A', 26).Select(i => (char)i);

    /// <summary>A slot's row for the Save page: the save there, or null when the slot is empty.</summary>
    public SaveEntry? Entry(char slot) => PathOf(slot) is { } p ? Describe(slot, p) : null;

    /// <summary>The saves Load offers: every slot that holds one (A–Z), then the autosaves, newest first.</summary>
    public IReadOnlyList<SaveEntry> LoadEntries()
    {
        var list = Enumerable.Range('A', 26).Select(i => (char)i).Select(Entry).OfType<SaveEntry>().ToList();
        list.AddRange(Autosaves());
        return list;
    }

    /// <summary>The autosave files present, newest first.</summary>
    public IEnumerable<SaveEntry> Autosaves() =>
        Enumerable.Range('1', 9).Select(i => (char)i).Select(c => PathOf(c) is { } p ? Describe(c, p) : null)
            .OfType<SaveEntry>().OrderByDescending(e => e.Written);

    /// <summary>A save file's row: its area and game time (from the save's cells), or UNREADABLE.</summary>
    public SaveEntry Describe(char slot, string path, int number = 0, string? note = null)
    {
        var written = File.GetLastWriteTime(path);
        try
        {
            var doc = PorEngineSave.IsEngineSave(path) ? PorEngineSave.Read(path) : null;
            if (doc is not null && GoldBox.Data.Module.Cotab.CotabEngineSave.IsCotab(doc))
                return DescribeCotab(slot, path, doc, written, note, number);
            if (doc is not null && GoldBox.Data.Module.Sotsb.SotsbEngineSave.IsSotsb(doc))
                return DescribeSotsb(slot, path, doc, written, note, number);
            if (doc is not null && GoldBox.Data.Module.Cok.CokEngineSave.IsCok(doc))
                return DescribeCok(slot, path, doc, written, note, number);
            if (doc is not null && GoldBox.Data.Module.Dkk.DkkEngineSave.IsDkk(doc))
                return DescribeDkk(slot, path, doc, written, note, number);
            if (doc is not null && GoldBox.Data.Module.Pod.PodEngineSave.IsPod(doc))
                return DescribePod(slot, path, doc, written, note, number);
            if (doc is not null && GoldBox.Data.Module.Dqk.DqkEngineSave.IsDqk(doc))
                return DescribeDqk(slot, path, doc, written, note, number);
            var sg = doc is not null ? PorEngineSave.ToSaveGame(doc) : new PorSaveGame(File.ReadAllBytes(path));
            // Phlan's own script is 0 too: the menu's save has no script loaded either (PorGame.UnstartedSave).
            return Row(slot, path, AreaName(sg.LocationType, sg.ScriptId, sg.CurrentBlock, ModuleArea),
                sg.InterfaceState == 0 && !sg.ScriptArea.Any(b => b != 0) ? sg.CurrentBlock : -1,
                i => sg.Area4900[GoldBox.Core.Explore.GameClock.FirstCell - 0x4900 + i] & 0xFF, written, note, number);
        }
        catch (Exception e) when (e is IOException or FormatException or JsonException or UnauthorizedAccessException
                                       or NotSupportedException or ArgumentException)
        {
            return new SaveEntry(slot, path, "UNREADABLE", "", written, note, number);
        }
    }

    /// <summary>
    /// The game clock of a save ($49C6–$49CC) as <c>Y.MM.DD HH:MM</c>: years elapsed, month, day, hour and minutes as
    /// the cells hold them (month and day count from 0, as the clock's carry does; the program shows no date).
    /// </summary>
    public static string Time(PorSaveGame sg) =>
        Time(i => sg.Area4900[GoldBox.Core.Explore.GameClock.FirstCell - 0x4900 + i] & 0xFF);

    /// <summary>The area column of a save made in the party menu before Begin.</summary>
    public const string NotStarted = "NOT STARTED";

    /// <summary>A save's row. Script <paramref name="script"/> 0 with every clock cell 0 is a party that has not begun: the
    /// game starts at its first script when the party begins, so the row says <see cref="NotStarted"/> and no time.</summary>
    private static SaveEntry Row(char slot, string path, string area, int script, Func<int, int> clock, DateTime written, string? note, int number) =>
        script == 0 && Enumerable.Range(0, 7).All(i => clock(i) == 0)
            ? new SaveEntry(slot, path, NotStarted, "", written, note, number)
            : new SaveEntry(slot, path, area, Time(clock), written, note, number);

    private static string Time(Func<int, int> cell) => string.Create(CultureInfo.InvariantCulture,
        $"{cell(6)}.{cell(5):00}.{cell(4):00} {cell(3):00}:{cell(2)}{cell(1)}");

    /// <summary>
    /// A Curse save's row (the engine save of <c>ecl-cotab-1.3</c>, whose cells PoR's layout does not hold): Curse keeps
    /// PoR's cells 0x200 higher, so the area is the module area of the current block $4BF2 (the script the loader
    /// enters) and the time the clock words $4BC6–$4BCC (<see cref="GoldBox.Core.Explore.GameClock"/>, PoR's order).
    /// Curse's areas have no map names nor an overland name (the location type is not used).
    /// </summary>
    private SaveEntry DescribeCotab(char slot, string path, EngineSaveDocument doc, DateTime written, string? note, int number)
    {
        var sg = new GoldBox.Data.Module.Cotab.CotabSaveGame(GoldBox.Data.Module.Cotab.CotabEngineSave.ToSavgam(doc));
        var cells = sg.Region("4B00");
        int Cell(int at) => cells[2 * (at - 0x4B00)] & 0xFF;
        return Row(slot, path, AreaName(0, Cell(0x4BC5), Cell(0x4BF2), ModuleArea), Cell(0x4BF2),
            i => Cell(0x4BC6 + i), written, note, number);
    }

    /// <summary>SotSB's new-game script: the area loop's start when $4BF2 = 0 (script 17 on disk 2).</summary>
    public const int NewGameScript = 17;

    /// <summary>
    /// A SotSB save's row (the engine save of <c>ecl-sotsb-1.3</c>): the module area of the map $4BC5 and the current
    /// block $4BF2 (the cells SotSB's loader reads, sotsb-save.md), and the time the clock words $4BC6–$4BCC (SotSB's
    /// clock <c>tpov_010c:033b</c>, Curse's order; its year limit 100 does not change the row).
    /// </summary>
    private SaveEntry DescribeSotsb(char slot, string path, EngineSaveDocument doc, DateTime written, string? note, int number)
    {
        var sg = new GoldBox.Data.Module.Sotsb.SotsbSaveGame(GoldBox.Data.Module.Sotsb.SotsbEngineSave.ToSavgam(doc));
        // $4BF2 = 0 is a new game (the shipped save A): the area loop starts script 17 (SotsbSaveGame.ScriptId), so the
        // row names that area, not "AREA 0" (s160).
        int block = sg.ScriptId == 0 ? NewGameScript : sg.ScriptId;
        return Row(slot, path, AreaName(0, sg.MapId, block, ModuleArea), sg.ScriptId,
            i => sg.Cell(0x4BC6 + i) & 0xFF, written, note, number);
    }

    /// <summary>
    /// A CoK save's row (the engine save of <c>ecl-cok-1.2</c>; SotSB's file layout, cok-save.md section 1): the module
    /// area of the map $4BC5 and the current block $4BF2 ($4BF2 = 0: a new game, the area loop's script 36 from the
    /// profile, tpov_003e:3c28), the time the clock words $4BC6–$4BCC (cok-explore.md, <c>tpov_00af:0549</c>).
    /// </summary>
    private SaveEntry DescribeCok(char slot, string path, EngineSaveDocument doc, DateTime written, string? note, int number)
    {
        var sg = new GoldBox.Data.Module.Cok.CokSaveGame(GoldBox.Data.Module.Cok.CokEngineSave.ToSavgam(doc));
        int block = sg.ScriptId == 0 ? GoldBox.Core.Ecl.Profiles.EclProfiles.Cok12.AreaLoop!.NewGameScript ?? 0 : sg.ScriptId;
        return Row(slot, path, AreaName(0, sg.MapId, block, ModuleArea), sg.ScriptId,
            i => sg.Cell(0x4BC6 + i) & 0xFF, written, note, number);
    }

    /// <summary>A Death Knights save's row (the engine save of <c>ecl-dkk-1.10</c>), as Champions': the map $4BC5, the current block
    /// $4BF2 (0: a new game, script 16) and the clock $4BC6-$4BCC.</summary>
    private SaveEntry DescribeDkk(char slot, string path, EngineSaveDocument doc, DateTime written, string? note, int number)
    {
        var sg = new GoldBox.Data.Module.Dkk.DkkSaveGame(GoldBox.Data.Module.Dkk.DkkEngineSave.ToPty(doc));
        int block = sg.ScriptId == 0 ? GoldBox.Core.Ecl.Profiles.EclProfiles.Dkk110.AreaLoop!.NewGameScript ?? 0 : sg.ScriptId;
        return Row(slot, path, AreaName(0, sg.MapId, block, ModuleArea), sg.ScriptId,
            i => sg.Cell(0x4BC6 + i) & 0xFF, written, note, number);
    }

    /// <summary>PoD's new-game script: the area loop's start when global byte 0x15 is 0 (script 16).</summary>
    public const int PodNewGameScript = 16;

    /// <summary>
    /// A PoD save's row (the engine save of <c>ecl-pod-1.10</c>; before s186 it read UNREADABLE, so the main menu had no
    /// CONTINUE): the module area of the script global byte 0x15 names (0: a new game, script 16) and the time the
    /// clock bytes 5..10 of the global area (<see cref="GoldBox.Core.Game.PodClock"/>, PoR's order).
    /// </summary>
    private SaveEntry DescribePod(char slot, string path, EngineSaveDocument doc, DateTime written, string? note, int number)
    {
        var sg = new GoldBox.Data.Module.Pod.PodSaveGame(GoldBox.Data.Module.Pod.PodEngineSave.ToPty(doc));
        var g = sg.Globals;
        int block = sg.ScriptId == 0 ? PodNewGameScript : sg.ScriptId;
        return Row(slot, path, AreaName(0, 0, block, ModuleArea), sg.ScriptId,
            i => g[GoldBox.Core.Game.PodClock.FirstGlobal + i], written, note, number);
    }

    /// <summary>The Dark Queen's row: Pools' global bytes in her own file.</summary>
    private SaveEntry DescribeDqk(char slot, string path, EngineSaveDocument doc, DateTime written, string? note, int number)
    {
        var g = GoldBox.Data.Module.Dqk.DqkEngineSave.ToSave(doc).GlobalBytes;
        int script = doc.Script.Key.Id;
        return Row(slot, path, AreaName(0, 0, script, ModuleArea), script,
            i => g[GoldBox.Core.Game.PodClock.FirstGlobal + i], written, note, number);
    }

    // ---- backups ----------------------------------------------------------------------------------------------------

    private string BackupDir => Path.Combine(Folder, BackupFolder);

    private static string BackupName(char slot, int n) => $"{char.ToLowerInvariant(slot)}.{n}.json";

    /// <summary>The numbers of a slot's backups, ascending.</summary>
    private List<int> BackupNumbers(char slot)
    {
        if (!Directory.Exists(BackupDir))
            return [];
        string prefix = char.ToLowerInvariant(slot) + ".";
        return [.. Directory.EnumerateFiles(BackupDir, prefix + "*.json")
            .Select(Path.GetFileName)
            .Select(n => n![prefix.Length..^5])
            .Select(s => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int k) ? k : 0)
            .Where(k => k > 0)
            .Order()];
    }

    /// <summary>The notes file (<c>backups/notes.json</c>): backup file name → note.</summary>
    public SortedDictionary<string, string> Notes()
    {
        var path = Path.Combine(BackupDir, NotesFile);
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) is { } d)
                return new SortedDictionary<string, string>(d, StringComparer.Ordinal);
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"save notes not read ({e.Message})");
        }
        return new SortedDictionary<string, string>(StringComparer.Ordinal);
    }

    private void WriteNotes(SortedDictionary<string, string> notes)
    {
        Directory.CreateDirectory(BackupDir);
        File.WriteAllText(Path.Combine(BackupDir, NotesFile),
            JsonSerializer.Serialize(notes, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>The backups a slot keeps without a note (s207 pruning rule): the newest ten; older ones without a note
    /// are removed when a new backup is made. A backup with a note is always kept (the player marked it).</summary>
    public const int BackupsKept = 10;

    /// <summary>Moves <paramref name="path"/> (the slot's save) to the slot's next numbered backup, with its note, then
    /// prunes the slot's backups (<see cref="BackupsKept"/>).</summary>
    private void Backup(char slot, string path, string? note)
    {
        Directory.CreateDirectory(BackupDir);
        int n = (BackupNumbers(slot) is [.., var last] ? last : 0) + 1;
        var name = BackupName(slot, n);
        File.Move(path, Path.Combine(BackupDir, name)); // keeps the old save's write time: when it was made
        var notes = Notes();
        if (note is { Length: > 0 })
        {
            notes[name] = note;
            WriteNotes(notes);
        }
        PruneBackups(slot, notes);
    }

    /// <summary>Removes the slot's backups without a note older than its newest <see cref="BackupsKept"/>.</summary>
    private void PruneBackups(char slot, SortedDictionary<string, string> notes)
    {
        var plain = BackupNumbers(slot).Where(k => !notes.ContainsKey(BackupName(slot, k))).ToList();
        foreach (int k in plain.Take(Math.Max(0, plain.Count - BackupsKept)))
        {
            var old = BackupName(slot, k);
            try
            {
                File.Delete(Path.Combine(BackupDir, old));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"old backup {old} not removed ({e.Message})");
            }
        }
    }

    /// <summary>A slot's backups, newest first.</summary>
    public IReadOnlyList<SaveEntry> Backups(char slot)
    {
        var notes = Notes();
        return [.. BackupNumbers(slot).AsEnumerable().Reverse().Select(n =>
            Describe(slot, Path.Combine(BackupDir, BackupName(slot, n)), n,
                notes.TryGetValue(BackupName(slot, n), out var t) ? t : null))];
    }

    /// <summary>
    /// Puts backup <paramref name="backup"/> back into its slot: the slot's save (if any) first becomes a backup itself
    /// (nothing is lost), then the backup is copied in. The backup stays.
    /// </summary>
    public void Restore(SaveEntry backup)
    {
        var path = WritePath(backup.Slot);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
            Backup(backup.Slot, path, $"BEFORE RESTORE OF {backup.Number}");
        File.Copy(backup.Path, path);
    }
}
