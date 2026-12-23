namespace GoldBox.Client.Play;

/// <summary>One message a fight printed: the creature it names first ("" when none) in the colour its name had, and the words.</summary>
public sealed record CombatLogEntry(string Name, byte NameColour, string Text);

/// <summary>
/// COMBAT LOG (ours, docs/info-panels.md; no original has it): every message the fight printed, in order, for
/// <see cref="Screens.CombatLogScreen"/>. Written by the logic thread (<see cref="CombatChooser"/>) and read by the window, so
/// every use is locked. Emptied at the start of a fight; the oldest message goes once <see cref="Limit"/> are kept.
/// </summary>
public sealed class CombatLog
{
    /// <summary>The messages kept.</summary>
    public const int Limit = 1000;

    private readonly Queue<CombatLogEntry> _entries = new();
    private readonly Lock _lock = new();

    /// <summary>The messages, the oldest first (a copy).</summary>
    public IReadOnlyList<CombatLogEntry> Entries
    {
        get
        {
            lock (_lock)
                return [.. _entries];
        }
    }

    public void Clear()
    {
        lock (_lock)
            _entries.Clear();
    }

    /// <summary>Adds a message; one with no words is not kept.</summary>
    public void Add(string name, byte nameColour, string text)
    {
        text = text.Trim();
        if (text.Length == 0)
            return;
        lock (_lock)
        {
            _entries.Enqueue(new(name.Trim(), nameColour, text));
            while (_entries.Count > Limit)
                _entries.Dequeue();
        }
    }
}
