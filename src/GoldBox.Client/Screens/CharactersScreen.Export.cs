using GoldBox.Characters;

namespace GoldBox.Client.Screens;

/// <summary>
/// The character manager's export to the DOS games' own files and import from a DOS game's folder
/// (docs/character-format.md section 8 "Client"). Export: the game (<see cref="CharacterExport.Targets"/>), the rules check of
/// that game with its messages, the kind of file (party-menu roster or save-game member), the folder (the folder
/// picker), then, when files of those names are there, a question listing them. The files are the tool's
/// (<see cref="CharacterExport"/>, the same code). A character of another game is sent to its transfer first.
/// Import: the folder picker, then every save game, save member and roster file in the folder.
/// </summary>
public sealed partial class CharactersScreen
{
    /// <summary>Where the folder picker starts, per format id (the games' folders); else the last folder used here,
    /// else the saves folder.</summary>
    public IReadOnlyDictionary<string, string> GameFolders { get; init; } = new Dictionary<string, string>();

    private string? _lastFolder;

    private string StartFolder(string? format) =>
        _lastFolder ?? (format is not null && GameFolders.TryGetValue(format, out var g) ? g : null) ?? _saves;

    /// <summary>The folder picker over this screen; <paramref name="chosen"/> runs on USE THIS FOLDER (before the
    /// picker closes), Cancel closes it with nothing done. <paramref name="gameFirst"/>: start in the game's own folder even
    /// after another was used (the games' save files share their names).</summary>
    private void PickFolder(string title, string? format, bool writable, Action<string> chosen, bool gameFirst = false) =>
        _host.Push(new FolderPickerScreen(_font, _host,
            gameFirst && format is not null && GameFolders.TryGetValue(format, out var own) ? own : StartFolder(format), dir =>
        {
            if (dir is null)
                return;
            _lastFolder = dir;
            chosen(dir);
        }, title, defaultLabel: null, newFolderName: "characters", writable: writable));

    /// <summary>The rules check of a game's characters; null when its program is not there.</summary>
    private IRulesCheck? RulesFor(string format)
    {
        switch (format)
        {
            case PorCharacterCodec.FormatId or PorAmigaCharacterCodec.FormatId:
                return _check;
            case CotabCharacterCodec.FormatId:
                return CotabCheck;
            case CokCharacterCodec.FormatId:
                if (!_cokAsked)
                    (_cokRules, _cokAsked) = (CokCheck?.Invoke(), true);
                return _cokRules;
            case GtsfCharacterCodec.FormatId: return Asked(format, GtsfCheck);
            case SotsbCharacterCodec.FormatId: return Asked(format, SotsbCheck);
            case PodCharacterCodec.FormatId: return Asked(format, PodCheck);
            case DkkCharacterCodec.FormatId: return Asked(format, DkkCheck);
            default:
                return null;
        }
    }

    /// <summary>A game's check, made when a page first needs it.</summary>
    private IRulesCheck? Asked(string format, Func<IRulesCheck?>? make) =>
        _askedRules.TryGetValue(format, out var known) ? known : _askedRules[format] = make?.Invoke();

    private Page ExportGames(CharacterDocument c) =>
        new("EXPORT: " + c.Name.ToUpperInvariant(), ["TO WHICH GAME'S FILES?"],
        [
            .. CharacterExport.Targets.Select(t => (t.Label, (Action)(() => Open(ExportKinds(c, t))))),
            ("BACK", Back),
        ]);

    private Page ExportKinds(CharacterDocument c, ExportTarget t)
    {
        string title = $"{t.Format.ToUpperInvariant()}: {c.Name.TrimEnd().ToUpperInvariant()}";
        if (CharacterExport.NeedsTransfer(c, t.Format) is { } why)
        {
            var rows = new List<(string, Action)>();
            if (Transfers.Offered(t.Format, c.Native?.Format))
                rows.Add(($"TRANSFER TO {t.Format.ToUpperInvariant()}", () => Open(TransferPage(c, t.Format))));
            rows.Add(("BACK", Back));
            return new Page(title, [.. Wrap(why.ToUpperInvariant())], rows);
        }
        var (lines, all) = RulesLines(c, t.Format);
        var kinds = new List<(string, Action)>();
        foreach (var k in t.Kinds)
            kinds.Add((k.Label, () => PickFolder("EXPORT TO WHICH FOLDER?", t.Format, true, dir =>
            {
                if (k.Id == ExportKind.Save)
                    Open(SaveMembersPage(c, t, k, dir));
                else
                    Export(c, t, k, dir);
            })));
        if (all is not null)
            kinds.Add(("ALL THE RULES MESSAGES", () => Open(new Page($"{t.Format.ToUpperInvariant()} RULES", [],
                [.. all.Select(l => (l, (Action)(() => { }))), ("BACK", Back)]))));
        kinds.Add(("BACK", Back));
        return new Page(title, lines, kinds);
    }

    /// <summary>The rules check's lines for the export page (at most 8; <c>all</c> the whole list when cut, else null).</summary>
    private (List<string> Lines, List<string>? All) RulesLines(CharacterDocument c, string format)
    {
        if (RulesFor(format) is not { } check)
            return ([.. Wrap(format switch
            {
                CotabCharacterCodec.FormatId => "RULES NOT CHECKED: NO CURSE PROGRAM (START WITH --COTAB DIR).",
                CokCharacterCodec.FormatId => "RULES NOT CHECKED: CHAMPIONS OF KRYNN IS NOT IN THE GAME LIBRARY.",
                GtsfCharacterCodec.FormatId => "RULES NOT CHECKED: GATEWAY TO THE SAVAGE FRONTIER IS NOT IN THE GAME LIBRARY.",
                SotsbCharacterCodec.FormatId => "RULES NOT CHECKED: SECRET OF THE SILVER BLADES IS NOT IN THE GAME LIBRARY.",
                PodCharacterCodec.FormatId => "RULES NOT CHECKED: POOLS OF DARKNESS IS NOT IN THE GAME LIBRARY.",
                DkkCharacterCodec.FormatId => "RULES NOT CHECKED: DEATH KNIGHTS OF KRYNN IS NOT IN THE GAME LIBRARY.",
                _ => "RULES NOT CHECKED: NO POR PROGRAM.",
            }), "WRITE AS:"], null);
        var issues = check.Check(c);
        int errors = issues.Count(i => i.Severity == "error"), warnings = issues.Count - errors;
        if (issues.Count == 0)
            return ([$"LEGAL UNDER {check.Rules.ToUpperInvariant()} RULES.", "WRITE AS:"], null);
        var head = Wrap($"{check.Rules.ToUpperInvariant()} RULES: {errors} ERROR{(errors == 1 ? "" : "S")}, {warnings} WARNING{(warnings == 1 ? "" : "S")}"
                        + (errors > 0 ? " (THE GAME COULD NOT HAVE MADE IT)" : "") + ".").ToList();
        var messages = issues.SelectMany(i => Wrap($"{i.Severity.ToUpperInvariant()}: {i.Field.ToUpperInvariant()}: {i.Message.ToUpperInvariant()}")).ToList();
        const int max = 8;
        var lines = head.Concat(messages).ToList();
        if (lines.Count <= max)
            return ([.. lines, "WRITE AS:"], null);
        return ([.. lines.Take(max - 1), "... (ALL THE RULES MESSAGES BELOW)", "WRITE AS:"], messages);
    }

    /// <summary>
    /// A save-game member export: the members of the folder's save games of this game, each by the file name its save
    /// stores (<c>CHRDATxn</c>) with the name in its record, to replace; or a new file under the character's own name.
    /// </summary>
    private Page SaveMembersPage(CharacterDocument c, ExportTarget t, ExportKind k, string dir)
    {
        var members = CharacterExport.SaveMembers(t.Format, dir);
        var rows = new List<(string, Action)>();
        foreach (var m in members)
        {
            string save = Path.GetFileNameWithoutExtension(m.SaveFile).ToUpperInvariant();
            string slot = save.StartsWith("SAVGAM", StringComparison.Ordinal) && save.Length > 6 ? save[6..] : save;
            rows.Add(($"{slot}: {m.Stem.ToUpperInvariant(),-9}{(m.Name ?? "(NO FILE)").ToUpperInvariant()}",
                () => Export(c, t, k, dir, m.Stem)));
        }
        string stem = t.DefaultStem(c);
        rows.Add(($"NEW FILE ({stem}.{k.RecordExtension})", () => Export(c, t, k, dir)));
        rows.Add(("BACK", Back));
        var lines = members.Count == 0
            ? new List<string> { "NO SAVE GAMES OF THIS GAME HERE.", "WRITE AS:" }
            : ["REPLACE WHICH SAVE GAME MEMBER?", "(SAVE: FILE  NAME)"];
        return new Page("SAVE MEMBER: " + c.Name.ToUpperInvariant(), lines, rows);
    }

    private void Export(CharacterDocument c, ExportTarget t, ExportKind k, string dir, string? stem = null)
    {
        ExportPlan plan;
        try
        {
            plan = CharacterExport.Plan(c, t.Format, k.Id, dir, stem);
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Open(new Page("EXPORT", [.. Wrap(e.Message.ToUpperInvariant())], [("BACK", Back)]));
            return;
        }
        if (!plan.Overwrites)
        {
            Write(plan, false, stem is null);
            return;
        }
        var lines = new List<string> { "THESE FILES ARE THERE:" };
        foreach (var f in plan.Files.Where(f => f.Existing is not null))
            lines.Add("  " + Fit(Path.GetFileName(f.Existing!).ToUpperInvariant(), 20) + " REPLACED");
        foreach (var s in plan.Stale)
            lines.Add("  " + Fit(Path.GetFileName(s).ToUpperInvariant(), 20) + " REMOVED");
        lines.Add("IN " + FolderBrowser.Shorten(dir, 33));
        Open(new Page("REPLACE THEM?", lines, [("YES, REPLACE THEM", () => Write(plan, true, stem is null)), ("NO", Back)]));
    }

    /// <summary>Writes the plan; <paramref name="ownName"/>: written under the character's own name (then the kind's
    /// hint is shown).</summary>
    private void Write(ExportPlan plan, bool overwrite, bool ownName)
    {
        var c = plan.Character!;
        List<string> written;
        try
        {
            written = CharacterExport.Write(plan, overwrite, _lib);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Open(new Page("NOT WRITTEN", [.. Wrap(e.Message.ToUpperInvariant())], [("BACK", Back)]));
            return;
        }
        Refresh(c.Id); // back on the character's page, its history showing the export
        var lines = new List<string> { "WRITTEN TO", FolderBrowser.Shorten(plan.Folder, 36) };
        lines.AddRange(Wrap(string.Join(" ", written)));
        foreach (var cut in plan.Cuts)
            lines.AddRange(Wrap(cut.ToUpperInvariant()));
        if (plan.Kind.ListFile is { } list && written.Contains(list))
            lines.AddRange(Wrap($"{c.Name.TrimEnd()} ADDED TO {list}: THE PARTY MENU'S ADD LISTS IT.".ToUpperInvariant()));
        if (ownName && plan.Kind.Hint is { } hint)
            lines.AddRange(Wrap(hint(c).ToUpperInvariant()));
        Open(new Page("EXPORTED: " + c.Name.ToUpperInvariant(), lines, [("BACK", Back)]));
    }

    private void ImportGameFolder() =>
        PickFolder("TAKE IN WHICH GAME FOLDER?", null, false, dir =>
        {
            _takenNow.Clear();
            int n = 0, same = 0;
            List<(string File, CharacterDocument Character)> found;
            try
            {
                found = CharacterImport.ReadGameFolder(dir);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _note = Fit(e.Message.ToUpperInvariant(), 37);
                return;
            }
            foreach (var (file, c) in found)
                n += Take(c, Path.GetFileName(file), ref same);
            Refresh(null);
            var hils = HillsfarFiles(dir);
            _note = found.Count == 0 && hils.Count == 0 ? "NO CHARACTER FILES THERE." : $"{n} TAKEN IN, {same} ALREADY THERE.";
            if (hils.Count > 0)
                Open(HillsfarList(hils));
        });
}
