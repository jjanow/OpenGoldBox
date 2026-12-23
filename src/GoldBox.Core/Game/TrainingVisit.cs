using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>
/// One visit to a training hall, for every game: what becomes of the experience above one level when a character trains.
/// The programs cut the total to one point below the level after next (on the total all classes of a multi-class
/// character share). With <see cref="KeepExperience"/> (a player option, on by default) the record keeps it; the visit
/// then remembers the total the program would have left, and every later check of the same visit counts only that, so
/// nobody rises further in one visit than the program allows. The next visit counts the whole total again.
/// <para>Without the option the total is cut when the character trains (on Yes), never on a refusal or on No.</para>
/// </summary>
public sealed class TrainingVisit(Func<bool>? keep = null)
{
    private sealed record Trained(EclCharacter Who, string Name, string Levels, int Xp, int Counted);

    private readonly List<Trained> _trained = [];

    /// <summary>The player option, read when a character trains.</summary>
    public bool KeepExperience => keep?.Invoke() ?? false;

    /// <summary>
    /// The experience the hall counts for <paramref name="c"/>: the record's, or, once trained in this visit with the
    /// rest kept, what the program would have left. A character removed and added again is known by name, levels and
    /// experience; one whose experience changed since is counted in full.
    /// </summary>
    public int Counted(EclCharacter c) => Find(c)?.Counted ?? Xp(c);

    /// <summary>On Yes, before the levels rise: the cut to <paramref name="cap"/> (0: none), unless it is kept.</summary>
    public void Cut(EclCharacter c, int cap)
    {
        if (cap > 0 && !KeepExperience)
            SetXp(c, cap);
    }

    /// <summary>After the levels rose: remembers what the program would have left (<paramref name="cap"/>, or with no cut
    /// the <paramref name="counted"/> experience the check used) where the record holds more.</summary>
    public void Done(EclCharacter c, int cap, int counted)
    {
        if (Find(c) is { } old)
            _trained.Remove(old);
        _trained.RemoveAll(t => ReferenceEquals(t.Who, c));
        int left = cap > 0 ? cap : counted;
        if (left < Xp(c))
            _trained.Add(new(c, c.Name, LevelsOf(c), Xp(c), left));
    }

    private Trained? Find(EclCharacter c)
    {
        int xp = Xp(c);
        return _trained.Find(t => t.Xp == xp && (ReferenceEquals(t.Who, c) || (t.Name == c.Name && t.Levels == LevelsOf(c))));
    }

    private static string LevelsOf(EclCharacter c) =>
        string.Join(',', Enumerable.Range(0, c.Layout.Count(CreatureField.Levels)).Select(i => c[CreatureField.Levels + i]));

    private static int Xp(EclCharacter c) =>
        c[CreatureField.Experience] | c[CreatureField.Experience + 1] << 8 | c[CreatureField.Experience + 2] << 16
        | c[CreatureField.Experience + 3] << 24;

    private static void SetXp(EclCharacter c, int xp)
    {
        for (int i = 0; i < 4; i++)
            c[CreatureField.Experience + i] = (byte)(xp >> (8 * i));
    }
}
