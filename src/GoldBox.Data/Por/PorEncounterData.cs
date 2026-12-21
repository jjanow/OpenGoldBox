using GoldBox.Core.Game;
using GoldBox.Data.Games;

namespace GoldBox.Data.Por;

/// <summary>
/// Monster and treasure-list data for <see cref="EncounterHost"/>: <c>MON&lt;d&gt;CHA/ITM/SPC</c>
/// (docs/re/character-format.md) and <c>ITEM&lt;d&gt;</c> (docs/re/item-format.md) from the content (the player's
/// DAX files or an imported module); the random item array and ADDNPC's portrait tables from the program's tables
/// (<see cref="IGameContent.Program"/>). The disk digit is the current disk (DS:5376), as in the program.
/// </summary>
public sealed class PorEncounterData(IGameContent content) : IEncounterData
{

    public MonsterData? Monster(int disk, int id) => content.Monster(disk, id);

    private ushort[]? _randomTable;
    private bool _randomTableRead;

    /// <summary>The random item array (<see cref="PorProgramData.RandomItemTable"/>), or null.</summary>
    public IReadOnlyList<ushort>? RandomItemTable
    {
        get
        {
            if (!_randomTableRead)
            {
                _randomTableRead = true;
                _randomTable = content.Program()?.RandomItemTable() ?? RulesRandomItems();
            }
            return _randomTable;
        }
    }

    public IReadOnlyList<byte[]>? ItemList(int disk, int id) => content.TreasureList(disk, id);

    /// <summary>CoK's scroll spell lists from <c>rules/randomItems.json</c>, or null.</summary>
    public IReadOnlyList<byte>? CokScrollSpells =>
        content.RulesTables()?.RandomItems?.ScrollSpells is { } s ? [.. s.Select(b => (byte)b)] : null;

    /// <summary>The random item array rebuilt from <c>rules/randomItems.json</c> when the content has no program data
    /// segment (SotSB's game folder and modules): words from the document's base, as the program indexes them.</summary>
    private ushort[]? RulesRandomItems()
    {
        if (content.RulesTables()?.RandomItems is not { } doc)
            return null;
        var bytes = Module.Por.PorRulesTables.Encode(doc);
        var words = new ushort[Core.Game.TreasureMaker.TableWords];
        for (int i = 0; i < words.Length; i++)
        {
            int o = doc.DsOffset + 2 * i;
            words[i] = (ushort)((bytes.TryGetValue(o, out byte lo) ? lo : 0) | (bytes.TryGetValue(o + 1, out byte hi) ? hi : 0) << 8);
        }
        return words;
    }

    /// <summary>ADDNPC's portrait table bytes (<see cref="PorProgramData.NpcPortraitByte"/>), or null.</summary>
    public byte? NpcPortraitByte(int dsOffset) => content.Program()?.NpcPortraitByte(dsOffset);

    /// <summary>A program text from the content's texts (<see cref="IGameContent.ModuleTexts"/>), or null.</summary>
    public string? ProgramText(string key) => content.ModuleTexts()?.GetValueOrDefault(key);
}
