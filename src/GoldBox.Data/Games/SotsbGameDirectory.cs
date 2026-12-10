using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Secret of the Silver Blades (DOS) folder (docs/re/survey-sotsb.md): disks 1–3 through the shared DAX
/// access, scripts under <c>ecl-sotsb-1.3</c>, monsters always from <c>MON1</c> (the VM profile does not bank them). The
/// program's tables, texts and sound are not read here yet, so <see cref="Program"/> answers null; the 3D view's
/// tables are (<see cref="ViewTables"/>).
/// </summary>
public sealed class SotsbGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Sotsb), IGameContent
{
    public override PorProgramData? Program() => null;

    private Module.Por.PorRulesSet? _rules;
    private bool _rulesRead;

    /// <summary>The rules tables decoded from START.EXE / GAME.OVR as the importer writes them
    /// (<see cref="Module.Sotsb.SotsbProgramImport.Decode"/>), or null without START.EXE.</summary>
    public Module.Por.PorRulesSet? RulesTables()
    {
        if (!_rulesRead)
        {
            _rulesRead = true;
            _rules = Sotsb.SotsbProgram.Open(this) is { } p ? Module.Sotsb.SotsbProgramImport.Decode(p) : null;
        }
        return _rules;
    }

    // ItemClassBits: left to IGameContent's null, as GameModule.ItemClassBits answers null for SotSB's seven classes
    // (it wants eight). The module's records/itemTypes.json carries the seven (Module.Sotsb.SotsbItemClassBits);
    // SotSB's usability tests read them through its recalculation (DS:4C92), not this hook (Curse's kit only).

    private PorViewTables? _view;
    private bool _viewRead;

    /// <summary>
    /// The 3D view's tables from the expanded START.EXE image (<see cref="Sotsb.SotsbProgram.ViewTables"/>,
    /// docs/re/sotsb-view3d.md), or null without START.EXE or the table.
    /// </summary>
    public PorViewTables? ViewTables()
    {
        if (!_viewRead)
        {
            _viewRead = true;
            _view = Sotsb.SotsbProgram.Open(this)?.ViewTables();
        }
        return _view;
    }

    private Module.LineFrameDocument? _frame;
    private bool _frameRead;

    /// <summary>The frame symbols from the program (<see cref="Sotsb.SotsbWindowFrame"/>), or null.</summary>
    public Module.LineFrameDocument? LineFrame()
    {
        if (!_frameRead)
        {
            _frameRead = true;
            _frame = Sotsb.SotsbProgram.Open(this) is { } p ? Sotsb.SotsbWindowFrame.Read(p.Program) : null;
        }
        return _frame;
    }

    /// <summary>
    /// Off-map squares read 0 instead of wrapping only while the running script is 0 or 80 (survey-sotsb.md §9 item 5;
    /// PoR's set is 0 and 10).
    /// </summary>
    public override bool NoWrapOffMap(int script) => Module.Sotsb.SotsbImporter.NoWrapScripts.Contains(script);
}
