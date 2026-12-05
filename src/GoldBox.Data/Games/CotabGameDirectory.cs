using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Curse of the Azure Bonds (DOS) folder (docs/re/survey-cotab.md): disks 1–6 through the shared DAX
/// access, scripts under <c>ecl-cotab-1.3</c> (docs/re/cotab-ecl.md). The program's tables, texts and sound are not
/// located yet (survey §8.10 `[?]`), so <see cref="Program"/> answers null, and with it the overland. The sound is
/// read from START.EXE (<see cref="Module.Cotab.CotabSound"/>, docs/re/sound.md §6).
/// </summary>
public sealed class CotabGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Cotab), IGameContent
{
    public override PorProgramData? Program() => null;

    private Module.Por.PorRulesSet? _rules;
    private bool _rulesRead;

    /// <summary>The rules tables decoded from START.EXE / GAME.OVR as the importer writes them
    /// (<see cref="Module.Cotab.CotabProgramImport.Decode"/>), or null without START.EXE.</summary>
    public Module.Por.PorRulesSet? RulesTables()
    {
        if (!_rulesRead)
        {
            _rulesRead = true;
            _rules = Cotab.CotabProgram.Open(this) is { } p ? Module.Cotab.CotabProgramImport.Decode(p) : null;
        }
        return _rules;
    }

    private Dictionary<string, string>? _texts;
    private List<string>? _spellNames;
    private string? _pagePrompt;
    private bool _textsRead;

    /// <summary>The text window's page prompt from the program, or null.</summary>
    public string? ModulePagePrompt()
    {
        ReadTexts();
        return _pagePrompt;
    }

    /// <summary>The class usability bits DS:3EA2 from the program (<see cref="Module.Cotab.CotabItemClassBits"/>), or null.</summary>
    public IReadOnlyList<int>? ItemClassBits() =>
        Find("START.EXE") is { } exe && Module.Cotab.CotabItemClassBits.Read(File.ReadAllBytes(exe)) is { Classes: { Count: 8 } c }
            ? [.. c.OrderBy(x => x.Class).Select(x => x.Bit)] : null;

    private void ReadTexts()
    {
        if (_textsRead)
            return;
        _textsRead = true;
        if (Cotab.CotabProgram.Open(this) is { } p)
        {
            _texts = p.Texts();
            _spellNames = p.SpellNames();
            _pagePrompt = p.PagePrompt();
        }
    }

    /// <summary>The program's texts by catalogue key (<see cref="Cotab.CotabTextCatalog"/>), as the importer writes
    /// them; null without START.EXE / GAME.OVR.</summary>
    public IReadOnlyDictionary<string, string>? ModuleTexts()
    {
        ReadTexts();
        return _texts;
    }

    /// <summary>The spell names from the program, as the importer writes them; null without the program.</summary>
    public IReadOnlyList<string>? ModuleSpellNames()
    {
        ReadTexts();
        return _spellNames;
    }

    private Module.WindowFrameDocument? _frame;
    private bool _frameRead;

    /// <summary>The stone frame's tables from the program (<see cref="Cotab.CotabWindowFrame"/>), or null.</summary>
    public Module.WindowFrameDocument? WindowFrame()
    {
        if (!_frameRead)
        {
            _frameRead = true;
            _frame = Cotab.CotabProgram.Open(this) is { } p ? Cotab.CotabWindowFrame.Read(p.Program) : null;
        }
        return _frame;
    }

    private Module.OverlandPictureDocument? _marker;
    private bool _markerRead;

    /// <summary>The overland marker's places from the program (<see cref="Cotab.CotabProgram.OverlandPicture"/>), or null.</summary>
    public Module.OverlandPictureDocument? OverlandPicture()
    {
        if (!_markerRead)
        {
            _markerRead = true;
            _marker = Cotab.CotabProgram.Open(this)?.OverlandPicture();
        }
        return _marker;
    }

    private PorViewTables? _view;
    private bool _viewRead;

    /// <summary>
    /// The 3D view's tables from START.EXE, found by structure as PoR's (<see cref="PorStartExe"/>): Curse's wall-piece
    /// layout is PoR's, value for value (cotab-program-tables.md §4). `[?]` The sky list read 102 bytes before it is
    /// PoR's position; Curse's redraw reads its sky list at DS:0A8A (cotab-program-tables.md §4b), not compared with it.
    /// Null without START.EXE or the table.
    /// </summary>
    public PorViewTables? ViewTables()
    {
        if (!_viewRead)
        {
            _viewRead = true;
            _view = Module.Cotab.CotabProgramImport.ViewTables(this);
        }
        return _view;
    }

    private PorSound? _sound;
    private bool _soundRead;

    /// <summary>The program's sound driver with Curse's cue words and sound unit, or null.</summary>
    public PorSound? Sound()
    {
        if (!_soundRead)
        {
            _soundRead = true;
            _sound = Find("START.EXE") is { } exe ? Module.Cotab.CotabSound.FromProgram(File.ReadAllBytes(exe))?.Sound : null;
        }
        return _sound;
    }

    /// <summary>[?] Curse's no-wrap script set is not read (survey-cotab.md §2; PoR's is 0 and 10, SotSB's 0 and 80): every script wraps.</summary>
    public override bool NoWrapOffMap(int script) => false;
}
