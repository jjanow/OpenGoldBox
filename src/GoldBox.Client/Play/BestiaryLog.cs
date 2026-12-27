using System.Text.Json.Nodes;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Games;

namespace GoldBox.Client.Play;

/// <summary>A monster the party has fought: its number, and the disk and picture it was first loaded with.</summary>
public sealed record MetMonster(byte Id, int Disk, byte Picture);

/// <summary>What the bestiary shows of a monster: the figures of the player's own monster record, with the gear it has ready.</summary>
public sealed record BestiaryEntry(MetMonster Met, string Name, int ArmourClass, int Thac0, int Move, int HitDice, int HitPoints,
    IReadOnlyList<string> Attacks, IReadOnlyList<int> Saves, int Experience)
{
    /// <summary>
    /// The record <paramref name="data"/> as a fight has it: with <paramref name="items"/> (the game's item types) the stat recalculation every
    /// creature gets as a fight starts (<see cref="StatRecalc"/>) counts its readied weapon and armour; without, the record's base values.
    /// Hit points are the record's, before a DIFFICULTY setting scales them. Experience is the record's own share (docs/re/character-format.md
    /// "XP award"), without what its magic items add.
    /// </summary>
    public static BestiaryEntry Of(MetMonster met, MonsterData data, BaseItemTable? items)
    {
        var c = new EclCharacter((byte[])data.Record.Clone());
        c.Items.AddRange(data.Items.Select(i => (byte[])i.Clone()));
        if (items is not null)
            StatRecalc.Recalculate(c, items);
        int Value(CreatureField derived, CreatureField own) => c[items is null ? own : derived];
        var attacks = new List<string>();
        for (int k = 0; k < 2; k++)
        {
            int twice = c[CreatureField.BaseAttacks + k];
            int dice = c[(items is null ? CreatureField.BaseDice : CreatureField.Dice) + k];
            int sides = c[(items is null ? CreatureField.BaseSides : CreatureField.Sides) + k];
            int bonus = (sbyte)c[(items is null ? CreatureField.BaseBonus : CreatureField.DamageBonus) + k];
            if (twice > 0)
                attacks.Add($"{(twice % 2 == 0 ? $"{twice / 2}" : $"{twice}/2")} FOR {dice}D{sides}{(bonus == 0 ? "" : bonus.ToString("+0;-0"))}");
        }
        return new(met, c.Name.Trim().ToUpperInvariant(), 60 - Value(CreatureField.Ac, CreatureField.AcBase),
            60 - Value(CreatureField.Thac0, CreatureField.Thac0Base), Value(CreatureField.Movement, CreatureField.MovementBase),
            c[CreatureField.LevelHighest], c[CreatureField.HpMax], attacks, [.. Enumerable.Range(0, 5).Select(k => (int)c[CreatureField.Saves + k])],
            c.Word(CreatureField.XpBase) + c[CreatureField.XpPerRolledHp] * c[CreatureField.HpRolled]);
    }
}

/// <summary>
/// The monsters this party has met in a fight (docs/journal.md "Bestiary"; ours, Pool of Radiance only). Kept in the engine save's
/// <c>qol.bestiary</c> section; an older save has none and starts empty. The logic thread writes, the window reads.
/// </summary>
public sealed class BestiaryLog
{
    public const string SectionKey = "bestiary";

    private volatile IReadOnlyList<MetMonster> _met = [];
    private Func<IGameSession?> _game = () => null;

    /// <summary>In the order first met, each number once.</summary>
    public IReadOnlyList<MetMonster> Met => _met;

    private IGameSession? Game => _game() is { } g && g.Content.Game == GameProfiles.Por ? g : null;

    /// <summary>A fight begins: every kind of monster in it is met. The party's own mirror image is none (a duel, DS:84D4).</summary>
    public void Fought(EncounterState state)
    {
        if (Game is not null)
            Add(state);
    }

    internal void Add(EncounterState state)
    {
        if (state.Duel)
            return;
        var met = _met.ToList();
        foreach (int slot in state.Monsters.Select(c => (int)c[CreatureField.IconOrder]).Distinct())
            if (state.LoadedFrom.TryGetValue(slot, out var from) && met.All(m => m.Id != from.Id))
                met.Add(new(from.Id, from.Disk, from.Picture));
        if (met.Count > _met.Count)
            _met = met;
    }

    /// <summary>The met ones by name, with the figures of the running game's records; one the content lacks is left out.</summary>
    public IReadOnlyList<BestiaryEntry> Entries()
    {
        if (Game is not { } g)
            return [];
        var items = g.Content.ItemTypes();
        return [.. _met.Select(m => g.Content.Monster(m.Disk, m.Id) is { } data ? BestiaryEntry.Of(m, data, items) : null)
            .OfType<BestiaryEntry>().OrderBy(e => e.Name, StringComparer.Ordinal).ThenBy(e => e.HitDice).ThenBy(e => e.Met.Id)];
    }

    /// <summary>Follows a player's game and keeps the list in its saves; a load or a new game takes the save's (or none).</summary>
    public void Follow(Func<IGameSession?> game, Data.Module.QolSaveSections sections)
    {
        _game = game;
        sections.Register(SectionKey, ToJson, Read);
    }

    private JsonNode? ToJson() => _met.Count == 0 ? null : new JsonObject
    {
        ["met"] = new JsonArray([.. _met.Select(m => (JsonNode)new JsonObject { ["id"] = (int)m.Id, ["disk"] = m.Disk, ["picture"] = (int)m.Picture })]),
    };

    private void Read(JsonNode? node)
    {
        static int? Number(JsonNode? n) => n is JsonValue v && v.TryGetValue<int>(out int i) ? i : null;
        var met = new List<MetMonster>();
        if (node is JsonObject o && o["met"] is JsonArray list)
            foreach (var item in list)
                if (item is JsonObject m && Number(m["id"]) is >= 0 and <= 255 and var id && Number(m["disk"]) is >= 1 and <= 8 and var disk
                    && Number(m["picture"]) is >= 0 and <= 255 and var picture && met.All(x => x.Id != id))
                    met.Add(new((byte)id, disk, (byte)picture));
        _met = met;
    }
}
