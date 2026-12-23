using System.Text.Json.Nodes;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>
/// The races the race hack (<see cref="PartyTools.RaceHack"/>) took, so RESTORE RACES can put them back after a Save
/// and Load: the engine save's QoL section <c>raceHack</c> (docs/party-tools.md), <c>{"members": [{"name": "…",
/// "race": 2}]}</c>, by member name. Never written into the original save files.
/// </summary>
public sealed class RaceHackStore
{
    public const string Key = "raceHack";

    private readonly List<(string Name, byte Race)> _members = [];

    public IReadOnlyList<(string Name, byte Race)> Members => _members;

    public bool Any => _members.Count > 0;

    /// <summary>A store registered with <paramref name="qol"/>.</summary>
    public static RaceHackStore For(GoldBox.Data.Module.QolSaveSections qol)
    {
        var store = new RaceHackStore();
        store.Register(qol);
        return store;
    }

    /// <summary>Registers the section with the session's QoL save sections.</summary>
    public void Register(GoldBox.Data.Module.QolSaveSections qol) => qol.Register(Key, Write, Read, renamed: Renamed);

    private void Renamed(string old, string now)
    {
        for (int i = 0; i < _members.Count; i++)
            if (_members[i].Name == old)
                _members[i] = (now, _members[i].Race);
    }

    /// <summary>The hack on every demi-human of <paramref name="party"/>; returns the members changed.</summary>
    public int Hack(EclParty party)
    {
        int n = 0;
        foreach (var c in party.Members)
            if (PartyTools.RaceHack(c) is { } race)
            {
                _members.RemoveAll(m => m.Name == c.Name);
                _members.Add((c.Name, race));
                n++;
            }
        return n;
    }

    /// <summary>Puts back the races of the members still in <paramref name="party"/> that are human now; returns them.</summary>
    public int Restore(EclParty party)
    {
        int n = 0;
        foreach (var c in party.Members)
        {
            int i = _members.FindIndex(m => m.Name == c.Name);
            if (i < 0)
                continue;
            if (c[PartyTools.Race] == PartyTools.HumanOf(c))
            {
                PartyTools.RestoreRace(c, _members[i].Race);
                n++;
            }
            _members.RemoveAt(i);
        }
        return n;
    }

    public JsonNode? Write()
    {
        if (_members.Count == 0)
            return null;
        var list = new JsonArray();
        foreach (var (name, race) in _members)
            list.Add(new JsonObject { ["name"] = name, ["race"] = (int)race });
        return new JsonObject { ["members"] = list };
    }

    public void Read(JsonNode? node)
    {
        _members.Clear();
        if (node?["members"] is not JsonArray list)
            return;
        foreach (var m in list)
            if (m?["name"]?.GetValue<string>() is { } name && m["race"]?.GetValue<int>() is int race and >= 0 and <= 255)
                _members.Add((name, (byte)race));
    }
}
