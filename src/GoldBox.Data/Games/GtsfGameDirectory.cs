using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Gateway to the Savage Frontier (DOS) folder (docs/re/survey-gtsf.md): disks 2-6 through the shared DAX access, scripts under
/// <c>ecl-gtsf-1.2</c>. Its program is GAME.EXE with GAME.OVR (no START.EXE) and its item table is <c>ITEMS.1</c>.
/// </summary>
public sealed class GtsfGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Gtsf), IGameContent
{
    public override PorProgramData? Program() => null;

    private readonly Lazy<Gtsf.GtsfProgram?> _program = new(() => Gtsf.GtsfProgram.Open(new GtsfGameDirectory(root)));

    /// <summary>The rules tables, texts and view tables as the importer writes them
    /// (<see cref="Module.Gtsf.GtsfProgramImport"/>), each null without the v1.2 program.</summary>
    public Module.Por.PorRulesSet? RulesTables() => _rules ??= _program.Value is { } p ? Module.Gtsf.GtsfProgramImport.Decode(p) : null;
    private Module.Por.PorRulesSet? _rules;

    public IReadOnlyDictionary<string, string>? ModuleTexts() => _texts ??= _program.Value?.Texts();
    private Dictionary<string, string>? _texts;

    public IReadOnlyList<string>? ModuleSpellNames() => _program.Value?.SpellNameList();

    public string? ModulePagePrompt() => _program.Value?.PagePrompt();

    public PorViewTables? ViewTables() => _view ??= _program.Value?.ViewTables();
    private PorViewTables? _view;

    public IReadOnlyList<int>? ItemClassBits() =>
        _program.Value is { } p ? [.. Module.Gtsf.GtsfProgramImport.ClassBits(p).Classes.Select(c => c.Bit)] : null;

    /// <summary>The first 16 bytes of each of <c>ITEMS.1</c>'s 24-byte types (docs/re/gtsf-tables.md section 5).</summary>
    public override Core.Game.BaseItemTable? ItemTypes() =>
        Find(Module.Gtsf.GtsfProgramImport.ItemsFile) is { } path
            ? new(Module.Por.PorModuleCodec.ItemTable(Module.Por.PorModuleCodec.ItemTypes(File.ReadAllBytes(path), entrySize: Gtsf.GtsfProgram.ItemTypeSize)))
            : null;

    /// <summary>No script has the off-map set (<c>tpov_0123:0966</c> tests for script 0, which does not exist).</summary>
    public override bool NoWrapOffMap(int script) => false;
}
