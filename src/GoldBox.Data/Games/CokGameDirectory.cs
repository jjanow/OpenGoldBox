using GoldBox.Data.Por;

namespace GoldBox.Data.Games;

/// <summary>
/// The player's Champions of Krynn (DOS) folder (docs/re/survey-cok.md): disks 1–3 through the shared DAX access, scripts
/// under <c>ecl-cok-1.2</c>, the wallsets, monsters, item, treasure and effect lists banked by disk (the VM profile's
/// <c>BankedKinds</c>; docs/re/cok-ecl.md section 5). The program has no PoR program tables, so
/// <see cref="Program"/> answers null.
/// </summary>
public sealed class CokGameDirectory(string root) : DaxGameDirectory(root, GameProfiles.Cok), IGameContent
{
    public override PorProgramData? Program() => null;

    private Dictionary<string, string>? _texts;
    private bool _textsRead;

    /// <summary>The program's texts by key as the importer writes them (<see cref="Cok.CokProgram.Texts"/>: the item
    /// words and the catalogued messages, <see cref="Cok.CokTextCatalog"/>); null without START.EXE.</summary>
    public IReadOnlyDictionary<string, string>? ModuleTexts()
    {
        if (!_textsRead)
        {
            _textsRead = true;
            _texts = Cok.CokProgram.Open(this)?.Texts();
        }
        return _texts;
    }

    private PorSound? _sound;
    private bool _soundRead;

    /// <summary>The program's sound driver and cue words (docs/re/sound.md section 13.5), or null without START.EXE.</summary>
    public PorSound? Sound()
    {
        if (!_soundRead)
        {
            _soundRead = true;
            _sound = Find("START.EXE") is { } exe ? Module.Sotsb.SotsbSound.FromProgram(File.ReadAllBytes(exe))?.Sound : null;
        }
        return _sound;
    }

    /// <summary>The title song from MIDI.DAX and SOUND.DAX; null (no music) when one is missing or damaged.</summary>
    public GoldBox.Core.Sound.CokMusicImage? CokMusic()
    {
        try
        {
            return Module.Cok.CokSound.MusicFrom(this);
        }
        catch (Exception e) when (e is IOException or FormatException or GoldBox.Data.Dax.DaxFormatException)
        {
            return null;
        }
    }

    private List<string>? _spellNames;

    /// <summary>The spell names from the program, as the importer writes them; null without START.EXE.</summary>
    public IReadOnlyList<string>? ModuleSpellNames() => _spellNames ??= Cok.CokProgram.Open(this)?.SpellNames();

    private Module.Por.PorRulesSet? _rules;
    private bool _rulesRead;

    /// <summary>The rules tables decoded from START.EXE / GAME.OVR as the importer writes them
    /// (<see cref="Module.Cok.CokProgramImport.Decode"/>), or null without START.EXE. The random item maker reads its
    /// table and scroll spell lists here (<see cref="Por.PorEncounterData.CokScrollSpells"/>); the fight kit reads the
    /// program itself (<see cref="Cok.CokFight.Kit(DaxGameDirectory)"/>), and every other caller of
    /// <see cref="IGameContent.RulesTables"/> gates on Curse, SotSB or PoD.</summary>
    public Module.Por.PorRulesSet? RulesTables()
    {
        if (!_rulesRead)
        {
            _rulesRead = true;
            _rules = Cok.CokProgram.Open(this) is { } p ? Module.Cok.CokProgramImport.Decode(p) : null;
        }
        return _rules;
    }

    /// <summary>
    /// The scripts whose off-map squares read 0 instead of wrapping (blocks 0 and 0x50, <see cref="Module.Cok.CokImporter.NoWrapScripts"/>).
    /// </summary>
    public override bool NoWrapOffMap(int script) => Module.Cok.CokImporter.NoWrapScripts.Contains(script);
}
