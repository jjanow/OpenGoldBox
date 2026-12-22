using GoldBox.Core.Ecl;
using GoldBox.Data.Module.Dkk;
using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Death Knights of Krynn (DOS v1.10) folder (docs/re/survey-dkk.md): files 1-3 through the shared DAX access,
/// scripts under <c>ecl-dkk-1.10</c>. The program has no PoR program tables, so <see cref="Program"/> answers null.
/// </summary>
public sealed class DkkGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Dkk), IGameContent
{
    public override PorProgramData? Program() => null;

    /// <summary>The 3D view's tables of START.EXE (<see cref="Dkk.DkkView"/>).</summary>
    public PorViewTables? ViewTables() => Dkk.DkkView.Read(this);

    /// <summary><c>ITEM0.DAX</c> block 1: 96 item templates of 17 bytes (an item's bytes 0x2E-0x3E), or null without the file.</summary>
    public byte[]? ItemTemplates() => Dax("ITEM0.DAX")?.Block(1);

    private Dkk.DkkProgram? _program;
    private bool _programRead;

    private Dkk.DkkProgram? Texts110()
    {
        if (!_programRead)
        {
            _programRead = true;
            _program = Dkk.DkkProgram.Open(this) is { Offsets: not null } p ? p : null;
        }
        return _program;
    }

    private Dictionary<string, string>? _texts;
    private List<string>? _spellNames;
    private Module.Por.PorRulesSet? _rules;

    /// <summary>The program's texts by key as the importer writes them; null without v1.10's program.</summary>
    public IReadOnlyDictionary<string, string>? ModuleTexts() => _texts ??= Texts110()?.Texts();

    /// <summary>The spell names as the importer writes them; null without v1.10's program.</summary>
    public IReadOnlyList<string>? ModuleSpellNames() => _spellNames ??= Texts110()?.SpellNames();

    /// <summary>The rules tables as the importer writes them; null without v1.10's program.</summary>
    public Module.Por.PorRulesSet? RulesTables() => _rules ??= Texts110() is { } p ? DkkProgramImport.Decode(p) : null;

    /// <summary><c>MON1CHA</c>'s 216 bytes joined with the 220 of <c>MON1WIZ</c>'s block of the same id, if there is one
    /// (monster loader <c>tpov_005a:19a2</c>; <see cref="DkkRecord"/>).</summary>
    public override byte[]? MonsterRecord(int disk, int id) =>
        Dax($"MON{disk}CHA.DAX")?.Block(id) is { } cha ? DkkRecord.Join(cha, Dax($"MON{disk}WIZ.DAX")?.Block(id)) : null;

    /// <summary>Off the map the readers <c>tpov_00f7:03e4</c> / <c>:0513</c> / <c>:0616</c> give 0 while the ECL block DS:DB6C is
    /// 0 or 0x50, else wrap: Champions' rule (<see cref="DkkImporter.NoWrapScripts"/>).</summary>
    public override bool NoWrapOffMap(int script) => DkkImporter.NoWrapScripts.Contains(script);
}
