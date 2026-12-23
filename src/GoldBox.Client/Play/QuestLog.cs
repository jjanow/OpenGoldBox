using System.Text.Json.Nodes;
using GoldBox.Data.Games;
using GoldBox.Data.Por;

namespace GoldBox.Client.Play;

/// <summary>
/// Which of Pool of Radiance's commissions the council's clerk has told the party of (<see cref="PorQuests"/>;
/// docs/journal.md "Quests"): the scripts keep no cell for most, so his texts are read as they are printed. Kept in the
/// engine save's <c>qol.quests</c> section; an older save has none, and the clerk names the first three open ones again at
/// every visit. The logic thread writes, the window reads.
/// </summary>
public sealed class QuestLog
{
    public const string SectionKey = "quests";

    private volatile IReadOnlySet<string> _told = new HashSet<string>();
    private Func<IGameSession?> _game = () => null;

    public IReadOnlySet<string> Told => _told;

    /// <summary>The running game when it is Pool of Radiance (the only one whose commissions are read), else null.</summary>
    public IGameSession? Game => _game() is { } g && g.Content.Game == GameProfiles.Por ? g : null;

    /// <summary>A script text as printed.</summary>
    public void Printed(string text)
    {
        if (Game is { } g && g.Vm.CurrentScript == PorQuests.CouncilScript)
            Hear(text);
    }

    internal void Hear(string text)
    {
        var heard = PorQuests.Heard(text).Where(id => !_told.Contains(id)).ToList();
        if (heard.Count > 0)
            _told = new HashSet<string>([.. _told, .. heard]);
    }

    /// <summary>Follows a player's game and keeps the list in its saves; a load or a new game takes the save's (or none).</summary>
    public void Follow(Func<IGameSession?> game, Data.Module.QolSaveSections sections)
    {
        _game = game;
        sections.Register(SectionKey, ToJson, Read);
    }

    private JsonNode? ToJson() => _told.Count == 0 ? null
        : new JsonObject { ["told"] = new JsonArray([.. _told.Order(StringComparer.Ordinal).Select(id => (JsonNode)JsonValue.Create(id)!)]) };

    private void Read(JsonNode? node)
    {
        var told = new HashSet<string>();
        if (node is JsonObject o && o["told"] is JsonArray list)
            foreach (var item in list)
                if (item is JsonValue v && v.TryGetValue<string>(out var id) && PorQuests.Known(id))
                    told.Add(id);
        _told = told;
    }
}
