using GoldBox.Data.Module;
using GoldBox.Data.Module.Por;
using GoldBox.Data.Por;

namespace GoldBox.Characters;

/// <summary>
/// <c>goldbox-chars</c>: the character manager on the command line (docs/character-format.md "Tool"). The library
/// folder is <c>--library DIR</c> or <see cref="CharacterPaths.Library"/>. A KEY is a character's id (or the start of
/// it) or its name.
/// </summary>
public sealed class CharacterCli(TextWriter output, TextWriter error)
{
    public const string Usage = """
        usage: goldbox-chars [--library DIR] COMMAND …
          list                                    the library's characters
          show KEY [--json]                       one character (canonical JSON with --json)
          import FILE…                            characters from any file the manager reads: a character or party
                                                  file (.json), PoR CHRDATxn.SAV / NAME.CHA (+ .ITM/.SPC), SAVGAMx.DAT
                                                  (its party), the same files of PoR Amiga (.sav/.cha/.itm/.spc,
                                                  savgamX.dat), the Client's engine saves and party-menu roster files;
                                                  a game's folder: its SAVGAM, CHRDAT, .CHA, .GUY, .PC and .WHO
                                                  files (Amiga .cha), Death Knights' SAVGAMx.PTY and
                                                  CHRDATxn.GAM; .WHO is Silver Blades' or Champions of
                                                  Krynn's, told by its size
          export KEY OUTDIR [--format F] [--stem S] [--roster]
                                                  the game's own files: por-dos (default) S.SAV + .ITM/.SPC, or with
                                                  --roster the party menu's NAME.CHA (name added to CHARLIST.TXT);
                                                  cok-dos and sotsb-dos S.SAV + .STF/.SFX, or NAME.WHO;
                                                  pod-dos S.SAV + .THG/.EFX, or NAME.PC;
                                                  dkk-dos S.GAM + .WIZ/.JNK/.EFF, or NAME.PC;
                                                  cotab-dos and gtsf-dos S.SAV + .SWG/.FX, or
                                                  NAME.GUY; por-amiga S.sav + .itm/.spc, or NAME.cha (the name as the
                                                  Amiga stores it, added to charlist.txt); S defaults to the DOS name. The character must be in that
                                                  format already (transfer it first)
          to-roster KEY [DIR]                     into the Client's PoR party-menu roster (default its folder)
          check KEY (--game DIR | --module DIR)   legal under its game's rules (not The Dark Queen's), read from
                                                  that game's program (--module: not Curse)
          transfer KEY --to TARGET [--game DIR] [--apply]
                                                  the target's transfer rules (built in: cotab-dos, which needs the
                                                  player's Curse folder; por-amiga and por-dos, between PoR DOS and
                                                  Amiga, which need the Amiga folder with its 'program'; or a
                                                  transfer.json): preview, or store. Champions of Krynn takes no
                                                  other game's characters; its own go to dkk-dos only
          hillsfar FILE.HIL --game DIR [--into KEY] [--apply]
                                                  Curse's import of a Hillsfar character (DIR: the player's Curse
                                                  folder): merged into the Curse or PoR character of the same name
                                                  in the .HIL's folder (or into library character KEY) and trained,
                                                  or a new one; preview, or store with --apply
          edit KEY FIELD=VALUE… [--apply]         the editor (any field the record holds, not bound by the rules;
                                                  the character is marked edited): str int wis dex con cha strExc
                                                  age xp hp hpMax hpRolled status level.CLASS money.KIND
                                                  order deity robe (the Krynn games; a name or none)
                                                  spell+=ID spell-=ID spells=all|none memorized=none drain=none
                                                  item-=N item.N.plus|saveBonus|count|value|weight|readied|
                                                  identified|cursed effect-=N effect.N.minutes|param effects=none;
                                                  preview, or store with --apply
          history KEY | delete KEY | undo KEY
          party-save NAME KEY…                    a shareable party file in the library's parties/
          party-import FILE
          schemas DIR                             the JSON schemas of the character and party files
        """;

    public int Run(string[] args)
    {
        var a = args.ToList();
        string lib = CharacterPaths.Library;
        int li = a.IndexOf("--library");
        if (li >= 0)
        {
            if (li + 1 >= a.Count)
                return Bad();
            lib = a[li + 1];
            a.RemoveRange(li, 2);
        }
        if (a.Count == 0)
            return Bad();
        if (a is ["schemas", var schemaDir])
        {
            CharacterSchemas.WriteAll(schemaDir);
            output.WriteLine($"schemas written to {Path.GetFullPath(schemaDir)}");
            return 0;
        }
        var library = new CharacterLibrary(lib);
        try
        {
            return a[0] switch
            {
                "list" when a.Count == 1 => List(library),
                "show" when a.Count is 2 or 3 => Show(library, a[1], a.Contains("--json")),
                "import" when a.Count >= 2 => Import(library, a.Skip(1)),
                "export" when a.Count >= 3 => Export(library, a),
                "to-roster" when a.Count is 2 or 3 => ToRoster(library, a[1], a.Count == 3 ? a[2] : CharacterPaths.PorPartyRoster),
                "check" when a.Count == 4 => Check(library, a[1], a[2], a[3]),
                "transfer" when a.Count >= 4 && a[2] == "--to" => Transfer(library, a[1], a[3], Opt(a, "--game"), a.Contains("--apply")),
                "hillsfar" when a.Count >= 4 && Opt(a, "--game") is { } g => Hillsfar(library, a[1], g, Opt(a, "--into"), a.Contains("--apply")),
                "edit" when a.Count >= 3 => Edit(library, a[1], [.. a.Skip(2).Where(x => x != "--apply")], a.Contains("--apply")),
                "history" when a.Count == 2 => History(library, a[1]),
                "delete" when a.Count == 2 => Delete(library, a[1]),
                "undo" when a.Count == 2 => Undo(library, a[1]),
                "party-save" when a.Count >= 3 => PartySave(library, a[1], a.Skip(2)),
                "party-import" when a.Count == 2 => PartyImport(library, a[1]),
                _ => Bad(),
            };
        }
        catch (Exception e) when (e is IOException or FormatException or UnauthorizedAccessException or ArgumentException
                                      or System.Text.Json.JsonException or NotSupportedException or InvalidOperationException)
        {
            error.WriteLine($"goldbox-chars: {e.Message}");
            return 1;
        }
    }

    private int Bad()
    {
        error.WriteLine(Usage);
        return 2;
    }

    private CharacterDocument One(CharacterLibrary lib, string key)
    {
        var found = lib.Find(key);
        return found.Count switch
        {
            1 => found[0],
            0 => throw new ArgumentException($"no character '{key}' in {lib.Folder}"),
            _ => throw new ArgumentException($"'{key}' names {found.Count} characters: {string.Join(", ", found.Select(c => c.Id[..8]))}"),
        };
    }

    public static string Summary(CharacterDocument c) =>
        $"{c.Id[..8]}  {c.Name,-15}  {c.Race,-9} {string.Join("/", c.Classes.Select(x => $"{x.Class} {x.Level}")),-28} " +
        $"HP {c.HitPoints.Current}/{c.HitPoints.Max}  {c.Status}  ({c.Native?.Format ?? "built"})";

    private int List(CharacterLibrary lib)
    {
        foreach (var c in lib.List())
            output.WriteLine(Summary(c));
        return 0;
    }

    private int Show(CharacterLibrary lib, string key, bool json)
    {
        var c = One(lib, key);
        if (json)
        {
            output.WriteLine(CharacterLibrary.ToJson(c));
            return 0;
        }
        var ab = c.Abilities;
        output.WriteLine(Summary(c));
        output.WriteLine($"  {c.Gender}, {c.Alignment}, age {c.Age}, XP {c.Experience}");
        output.WriteLine($"  Str {ab.Str}{(ab.StrExc > 0 ? $"/{(ab.StrExc == 100 ? "00" : ab.StrExc.ToString("D2"))}" : "")} " +
                         $"Int {ab.Int} Wis {ab.Wis} Dex {ab.Dex} Con {ab.Con} Cha {ab.Cha}");
        if (c.Krynn is { } k)
            output.WriteLine($"  {string.Join(", ", KrynnTerms(k))}");
        output.WriteLine($"  money: {string.Join(", ", c.Money.Where(m => m.Value != 0).Select(m => $"{m.Key} {m.Value}"))}");
        output.WriteLine($"  {c.Items.Count} items, {c.Effects.Count} effects, {c.Spells?.Known.Count ?? 0} spells known");
        foreach (var h in c.History)
            output.WriteLine($"  {h.At} {h.Event} {h.Target} {h.Note}");
        return 0;
    }

    /// <summary>"order crown", "deity paladine", "robe white": what the character has of them.</summary>
    public static IEnumerable<string> KrynnTerms(KrynnInfo k)
    {
        if (k.Order is { } order)
            yield return $"order {order}";
        if (k.Deity is { } deity)
            yield return $"deity {deity}";
        if (k.Robe is { } robe)
            yield return $"robe {robe}";
    }

    private int Import(CharacterLibrary lib, IEnumerable<string> files)
    {
        foreach (var f in files)
            foreach (var (file, c) in Directory.Exists(f) ? CharacterImport.ReadGameFolder(f) : CharacterImport.Read(f).Select(c => (f, c)))
            {
                if (lib.FindSame(c) is { } same)
                {
                    output.WriteLine($"already in the library: {Summary(same)}");
                    continue;
                }
                output.WriteLine("imported " + Summary(lib.Put(c, "import", c.Native?.Format, Path.GetFileName(file))));
            }
        return 0;
    }

    private int Export(CharacterLibrary lib, List<string> a)
    {
        var c = One(lib, a[1]);
        string dir = a[2];
        string format = Opt(a, "--format") ?? c.Native?.Format ?? PorCharacterCodec.FormatId;
        var plan = CharacterExport.Plan(c, format, a.Contains("--roster") ? ExportKind.Roster : ExportKind.Save, dir, Opt(a, "--stem"));
        var written = CharacterExport.Write(plan, overwrite: false, lib);
        output.WriteLine($"{string.Join(", ", written)} written to {Path.GetFullPath(dir)}");
        foreach (var cut in plan.Cuts)
            output.WriteLine(cut);
        if (plan.Kind.ListFile is { } list && written.Contains(list))
            output.WriteLine($"'{c.Name}' added to {list} (the party menu's Add lists it)");
        return 0;
    }

    private int ToRoster(CharacterLibrary lib, string key, string dir)
    {
        var c = One(lib, key);
        PorCharacterFiles.WriteEngineRoster(dir, c);
        lib.Put(c, "export", "por-party-roster", dir);
        output.WriteLine($"{c.Name} added to the party-menu roster in {Path.GetFullPath(dir)}");
        return 0;
    }

    private int Check(CharacterLibrary lib, string key, string kind, string dir)
    {
        var c = One(lib, key);
        IRulesCheck check;
        if (c.Native?.Format == CotabCharacterCodec.FormatId)
        {
            if (kind != "--game")
                throw new ArgumentException("a Curse character is checked against the Curse game folder: --game DIR");
            check = new CotabRulesCheck(CotabProgram.Open(dir));
        }
        else if (c.Native?.Format == GtsfCharacterCodec.FormatId)
            check = new CotabRulesCheck(CotabProgram.FromContent(Content(kind, dir, d => new GoldBox.Data.Games.GtsfGameDirectory(d)))
                ?? throw new ArgumentException($"{dir}: the program's tables could not be read"));
        else if (c.Native?.Format == CokCharacterCodec.FormatId)
            check = kind switch
            {
                "--game" => CokRulesCheck.FromGame(dir),
                "--module" => CokRulesCheck.FromModule(GameModule.Open(dir)),
                _ => throw new ArgumentException($"check takes --game DIR or --module DIR, not {kind}"),
            };
        else if (c.Native?.Format == DkkCharacterCodec.FormatId)
            check = kind switch
            {
                "--game" => CokRulesCheck.DkkFromGame(dir),
                "--module" => CokRulesCheck.DkkFromModule(GameModule.Open(dir)),
                _ => throw new ArgumentException($"check takes --game DIR or --module DIR, not {kind}"),
            };
        else if (c.Native?.Format == SotsbCharacterCodec.FormatId)
            check = SotsbRulesCheck.For(Content(kind, dir, d => new GoldBox.Data.Games.SotsbGameDirectory(d)))
                ?? throw new FormatException($"{dir}: no Silver Blades program tables (START.EXE v1.30 and ITEMS, or a module of it)");
        else if (c.Native?.Format == PodCharacterCodec.FormatId)
            check = PodRulesCheck.For(Content(kind, dir, d => new GoldBox.Data.Games.PodGameDirectory(d)))
                ?? throw new FormatException($"{dir}: no Pools of Darkness program tables (GAME.EXE v1.10 and ITEMS, or a module of it)");
        else
        {
            PorProgramData? program = kind switch
            {
                "--game" => PorProgramData.Open(new PorGameDirectory(dir)),
                "--module" => GameModule.Open(dir).Program(),
                _ => throw new ArgumentException($"check takes --game DIR or --module DIR, not {kind}"),
            };
            var types = kind == "--game" ? new PorGameDirectory(dir).ItemTypes() : null;
            check = new PorRulesCheck(program ?? throw new FormatException($"{dir}: no PoR program"), types);
        }
        var issues = check.Check(c);
        foreach (var i in issues)
            output.WriteLine(i);
        int errors = issues.Count(i => i.Severity == "error");
        output.WriteLine(errors == 0 ? $"{c.Name}: legal under {check.Rules} rules" : $"{c.Name}: {errors} rule errors");
        return errors == 0 ? 0 : 3;
    }

    /// <summary>The game folder (<c>--game</c>) or the imported module (<c>--module</c>) a check reads.</summary>
    private static GoldBox.Data.Games.IGameContent Content(string kind, string dir, Func<string, GoldBox.Data.Games.IGameContent> game) => kind switch
    {
        "--game" => game(dir),
        "--module" => GameModule.Open(dir),
        _ => throw new ArgumentException($"check takes --game DIR or --module DIR, not {kind}"),
    };

    private int Transfer(CharacterLibrary lib, string key, string target, string? game, bool apply)
    {
        var c = One(lib, key);
        var context = new TransferContext
        {
            Cotab = game is not null && target == CotabCharacterCodec.FormatId ? CotabProgram.Open(game) : null,
            SotsbDs = game is not null && target == SotsbCharacterCodec.FormatId
                ? GoldBox.Data.Sotsb.SotsbProgram.Open(new GoldBox.Data.Games.SotsbGameDirectory(game))?.Program.Ds.ToArray() : null,
            SotsbRecalc = game is not null && target == SotsbCharacterCodec.FormatId
                ? GoldBox.Data.Sotsb.SotsbProgram.RecalcFor(new GoldBox.Data.Games.SotsbGameDirectory(game)) : null,
            PodRecalcs = game is not null && target == PodCharacterCodec.FormatId
                ? GoldBox.Data.Pod.PodProgram.RecalcFor(game)?.ImportRecalcs() : null, // PoD tpov_006e:10ba's recalculations
            DkkRecalc = game is not null && target == DkkCharacterCodec.FormatId
                ? DkkCharacterFiles.RecalculationsOf(GoldBox.Data.Dkk.DkkFight.Kit(new GoldBox.Data.Games.DkkGameDirectory(game))) : null,
            DqkRecalc = game is not null && target == DqkCharacterCodec.FormatId
                && GoldBox.Data.Pod.PodProgram.RecalcFor(new GoldBox.Data.Games.DqkGameDirectory(game)) is { } dqk
                ? GoldBox.Core.Game.DqkDkkImport.Recalculations(dqk) : null,
            AmigaIconPairs = game is not null && target is PorAmigaCharacterCodec.FormatId or PorCharacterCodec.FormatId
                ? PorAmigaCharacterFiles.IconPairs(game) : null,
        };
        var result = Transfers.Apply(c, target, context);
        foreach (var ch in result.Changes)
            output.WriteLine(ch);
        if (!apply)
        {
            output.WriteLine($"preview only: {result.Changes.Count} changes (--apply stores them)");
            return 0;
        }
        lib.Put(result.Character, "transfer", target, $"{result.Changes.Count} changes");
        output.WriteLine($"{c.Name} transferred to {target}");
        return 0;
    }

    private int Hillsfar(CharacterLibrary lib, string file, string game, string? into, bool apply)
    {
        var prog = CotabProgram.Open(game);
        CharacterDocument? target = into is null ? null : One(lib, into);
        CotabHillsfarImport.Result result;
        if (target is null)
            result = CotabHillsfarImport.FromFolder(file, prog);
        else
        {
            var (cotab, por) = target.Native?.Format switch
            {
                CotabCharacterCodec.FormatId => (new CotabCharacterCodec().Encode(target), (NativeCharacter?)null),
                PorCharacterCodec.FormatId => ((NativeCharacter?)null, new PorCharacterCodec().Encode(target)),
                _ => throw new ArgumentException($"{target.Name}: a Hillsfar character merges into a Curse or PoR character only"),
            };
            result = CotabHillsfarImport.Import(File.ReadAllBytes(file), prog, cotab, por);
        }
        var after = new CotabCharacterCodec().Decode(result.Character, target?.Id);
        if (target is not null)
            after = TransferRules.KeepWideHillsfarHp(target, after with { History = target.History, Edited = target.Edited });
        output.WriteLine(result.Path switch
        {
            CotabHillsfarImport.ImportPath.Guy => $"merged into the Curse character {after.Name} and trained",
            CotabHillsfarImport.ImportPath.Cha => $"merged into the Pool of Radiance character {after.Name} (converted) and trained",
            _ => $"a new character {after.Name}, trained",
        });
        foreach (var n in result.Notes)
            output.WriteLine(n);
        if (target is not null)
            foreach (var d in TransferRules.Differences(target, after))
                output.WriteLine(d);
        output.WriteLine(Summary(after));
        if (!apply)
        {
            output.WriteLine("preview only (--apply stores it)");
            return 0;
        }
        output.WriteLine("stored " + Summary(lib.Put(after, "import", CotabCharacterCodec.FormatId, "hillsfar " + Path.GetFileName(file))));
        return 0;
    }

    private int Edit(CharacterLibrary lib, string key, List<string> edits, bool apply)
    {
        var c = One(lib, key);
        var (edited, changes) = CharacterEditor.Apply(c, edits);
        foreach (var ch in changes)
            output.WriteLine(ch);
        if (!apply)
        {
            output.WriteLine($"preview only: {changes.Count} changes (--apply stores them)");
            return 0;
        }
        if (changes.Count == 0)
        {
            output.WriteLine("nothing changes");
            return 0;
        }
        lib.Put(edited, "edit", c.Native?.Format, string.Join("; ", changes));
        output.WriteLine($"{c.Name} edited ({changes.Count} changes; marked edited)");
        return 0;
    }

    private int History(CharacterLibrary lib, string key)
    {
        var c = One(lib, key);
        foreach (var h in c.History)
            output.WriteLine($"{h.At} {h.Event} {h.Target} {h.Note}");
        output.WriteLine($"{lib.Versions(c.Id).Count} earlier versions kept");
        return 0;
    }

    private int Delete(CharacterLibrary lib, string key)
    {
        var c = One(lib, key);
        lib.Delete(c.Id);
        output.WriteLine($"{c.Name} moved to the backups (undo {c.Id[..8]} brings it back)");
        return 0;
    }

    private int Undo(CharacterLibrary lib, string key)
    {
        // a deleted character is not listed: the key must then be its id (start)
        var found = lib.Find(key);
        string id = found.Count == 1 ? found[0].Id : FindBackupId(lib, key);
        var back = lib.Undo(id) ?? throw new ArgumentException($"nothing to undo for {key}");
        output.WriteLine("restored " + Summary(back));
        return 0;
    }

    private static string FindBackupId(CharacterLibrary lib, string key)
    {
        var dir = Path.Combine(lib.Folder, "backups");
        var ids = Directory.Exists(dir)
            ? Directory.EnumerateDirectories(dir).Select(Path.GetFileName).Where(n => n!.StartsWith(key, StringComparison.OrdinalIgnoreCase)).ToList()
            : [];
        return ids.Count == 1 ? ids[0]! : throw new ArgumentException($"'{key}' matches {ids.Count} backed-up characters");
    }

    private int PartySave(CharacterLibrary lib, string name, IEnumerable<string> keys)
    {
        var path = lib.SaveParty(name, keys.Select(k => One(lib, k)));
        output.WriteLine($"party written to {path}");
        return 0;
    }

    private int PartyImport(CharacterLibrary lib, string file)
    {
        foreach (var c in lib.ImportParty(CharacterLibrary.ReadParty(file), Path.GetFileName(file)))
            output.WriteLine("imported " + Summary(c));
        return 0;
    }

    private static string? Opt(List<string> a, string name)
    {
        int i = a.IndexOf(name);
        return i >= 0 && i + 1 < a.Count ? a[i + 1] : null;
    }
}
