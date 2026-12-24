using GoldBox.Core.Game;
using GoldBox.Core.Ecl;
using GoldBox.Data.Module;

namespace GoldBox.Characters;

/// <summary>
/// The rules check Silver Blades and Pools of Darkness share (<see cref="SotsbRulesCheck"/>, <see cref="PodRulesCheck"/>): both
/// programs have Curse's creation, training and human class change on records and tables of their own. Checked: the
/// race, the classes creation offers it, the class's alignments, the ability limits by race and gender with the class
/// minimums (on the permanent set), exceptional strength, the levels the experience table reaches, the old classes of
/// a human who changed class, spell ids and item types. Each game's load recalculation then runs on a copy: what it
/// would change is a warning.
/// </summary>
public abstract class DualClassRulesCheck(byte[] ds) : IRulesCheck
{
    /// <summary>Where a game keeps what the check reads: record offsets (levels and old levels are seven bytes, cleric
    /// 0 .. thief 6) and data-segment tables (classes by race, 14 bytes a row, and alignments by class, 10 bytes a row:
    /// a count, then the codes; ability limits by race, 16 bytes a row; class minimums, 6 bytes a row).</summary>
    protected sealed record Layout(int RaceByte, int Levels, int OldLevels, int Human, int ImportedRace, int ClassesByRace,
        int AlignmentsByClass, int AbilityLimits, int ClassMinimums);

    /// <summary>The table rules' name (<c>sotsb</c>, <c>pod</c>).</summary>
    public abstract string Rules { get; }

    /// <summary>The game's name in the messages.</summary>
    protected abstract string Game { get; }
    protected abstract ICharacterCodec Codec { get; }
    protected abstract IReadOnlyList<string> Races { get; }
    protected abstract Layout At { get; }
    protected abstract int SpellCount { get; }

    /// <summary>The experience at which <paramref name="slot"/>'s class reaches <paramref name="level"/> (0 or less: the
    /// table has no such level).</summary>
    protected abstract int ExperienceFor(int slot, int level);

    /// <summary>The training routine's demi-human limit test: this level is not trained past.</summary>
    protected abstract bool AtRaceLimit(byte[] record, int slot, int level);

    /// <summary>The highest level the class's experience table reaches.</summary>
    public abstract int MaxLevel(int slot);

    /// <summary>The records the game's load may leave of <paramref name="n"/> (as the program runs it, and with the
    /// engine's fixes), with the derived bytes to compare.</summary>
    protected abstract IReadOnlyList<EclCharacter> Loaded(NativeCharacter n);
    protected abstract IReadOnlyList<(string Name, int Offset, int Length)> Derived { get; }

    private byte D(int at) => at >= 0 && at < ds.Length ? ds[at] : (byte)0;

    /// <summary>A counted list of the program (a count, then the codes; <paramref name="size"/> bytes in all).</summary>
    private List<int> List(int at, int size) => [.. Enumerable.Range(1, Math.Min((int)D(at), size - 1)).Select(k => (int)D(at + k))];

    private static readonly string[] AbilityNames = ["str", "int", "wis", "dex", "con", "cha"];

    public List<RuleIssue> Check(CharacterDocument c)
    {
        var issues = new List<RuleIssue>();
        void Error(string f, string m) => issues.Add(new("error", f, m));
        void Warn(string f, string m) => issues.Add(new("warning", f, m));
        if (c.Native is { } native && native.Format != Codec.Format)
        {
            Error("game", $"a {native.Format} character: transfer it to {Codec.Format} first");
            return issues;
        }
        int race = CharacterTerms.Code(Races, c.Race);
        int gender = CharacterTerms.Code(CharacterTerms.Genders, c.Gender);
        bool imported = race == At.ImportedRace;
        if (!imported && (race < 0 || race >= Races.Count || c.Race == "monster"))
        {
            Error("race", $"{c.Race} is not a {Game} race");
            return issues;
        }
        if (imported)
            Warn("race", $"race code {race} is not offered at creation: the game's import gives it to a half-orc (monsters have it too)");
        if (gender is not (0 or 1))
            Error("gender", $"{c.Gender} is not a {Game} gender");
        string classes = string.Join("/", c.Classes.Select(x => x.Class));
        byte cls;
        NativeCharacter n;
        try
        {
            cls = PorCharacterCodec.ClassCode([.. c.Classes.Select(x => x.Class)]);
            n = Codec.Encode(c);
        }
        catch (FormatException e)
        {
            Error("classes", e.Message);
            return issues;
        }
        if (cls == PorCharacterCodec.MonsterClass)
        {
            Error("classes", "no player class");
            return issues;
        }
        var r = n.Record;
        // the rows of a race creation does not offer are other tables' bytes
        if (!imported && RaceLimitCheat.NotOffered(cls, race, At.Human, Enumerable.Range(0, Races.Count).Where(k => k != At.ImportedRace && Races[k] != "monster"),
                k => List(At.ClassesByRace + 14 * k, 14)) is { } by)
            Error("classes", $"{classes} is not offered to a {c.Race}" + by);
        int align = CharacterTerms.Code(CharacterTerms.Alignments, c.Alignment);
        if (!List(At.AlignmentsByClass + 10 * cls, 10).Contains(align))
            Error("alignment", $"{c.Alignment} is not offered to a {classes}");
        CheckOldClasses(r, race, Error);
        if (!imported && gender is 0 or 1)
            CheckAbilities(c.Abilities.Original ?? c.Abilities, r, race, gender, cls, Error);
        foreach (var cl in c.Classes)
        {
            int slot = PorCharacterCodec.LevelSlots.ToList().IndexOf(cl.Class);
            string field = $"classes.{cl.Class}";
            if (cl.Level < 1)
            {
                Error(field, $"level {cl.Level}");
                continue;
            }
            if (slot is < 0 or > 6)
                continue; // no level slot: not offered, reported above
            int max = MaxLevel(slot);
            if (cl.Level > max)
                Error(field, $"level {cl.Level} is above {Game}'s {max}");
            else if (cl.Level > 1 && c.Experience < ExperienceFor(slot, cl.Level))
                Warn(field, $"level {cl.Level} needs {ExperienceFor(slot, cl.Level)} experience, the character has {c.Experience}");
            if (RaceLimitCheat.Stops(Enumerable.Range(1, Math.Min(cl.Level, 127) - 1).Any(l => AtRaceLimit(r, slot, l))))
                Warn(field, $"level {cl.Level} is above the {c.Race} limit (training does not stop an import)");
        }
        if (c.HitPoints.Current > c.HitPoints.Max)
            Error("hitPoints.current", $"{c.HitPoints.Current} is above the maximum {c.HitPoints.Max}");
        foreach (var cut in CharacterExport.HpCuts(c))
            Warn("hitPoints", cut + $" in a {Game} file (the engine keeps it whole)");
        if (c.Spells is { } sp)
            foreach (var id in sp.Known.Concat(sp.Memorized).Concat(sp.Pending))
                if (id < 1 || id > SpellCount)
                    Error("spells", $"spell id {id} is not a {Game} spell");
        for (int i = 0; i < c.Items.Count; i++)
            if (c.Items[i].Type is < 0 or > 127)
                Error($"items.{i}", $"item type {c.Items[i].Type} is not in the game's item table");
        if (c.Edited)
            Warn("edited", "changed by the editor outside the rules");
        if (issues.All(i => i.Severity != "error")) // levels or types outside the tables would read past them
            LoadRecalculation(n, Warn);
        return issues;
    }

    /// <summary>The class change moves a human's one class level into the old levels and gives one new class: an old
    /// level of another race, of two classes, beside two current classes or of the current class cannot come of it.</summary>
    private void CheckOldClasses(byte[] r, int race, Action<string, string> error)
    {
        var old = Enumerable.Range(0, 7).Where(k => r[At.OldLevels + k] != 0).ToList();
        if (old.Count == 0)
            return;
        var now = Enumerable.Range(0, 7).Where(k => r[At.Levels + k] != 0).ToList();
        string names = string.Join("/", old.Select(k => PorCharacterCodec.LevelSlots[k]));
        if (race != At.Human)
            error("formerLevel", $"an old {names} level: only a human changes class");
        else if (old.Count > 1 || now.Count > 1)
            error("formerLevel", $"an old {names} level: a human changes class once, from one class to another");
        else if (now.SequenceEqual(old))
            error("formerLevel", $"an old {names} level beside the same class");
    }

    private void CheckAbilities(Abilities a, byte[] r, int race, int gender, byte cls, Action<string, string> error)
    {
        int lim = At.AbilityLimits + race * 16;
        int[] v = [a.Str, a.Int, a.Wis, a.Dex, a.Con, a.Cha];
        for (int k = 0; k < 6; k++)
        {
            int lo = D(k == 0 ? lim + gender : lim + 4 + 2 * k), hi = D(k == 0 ? lim + 2 + gender : lim + 5 + 2 * k);
            // the limits first, then the class minimum, and Wisdom 13 for a cleric of two or three classes
            int min = D(At.ClassMinimums + cls * 6 + k);
            if (k == 2 && cls is >= 8 and <= 12)
                min = Math.Max(min, 13);
            (lo, hi) = (Math.Max(lo, min), Math.Max(hi, min));
            if (v[k] < lo || v[k] > hi)
                error($"abilities.{AbilityNames[k]}", $"{v[k]} is outside {lo}..{hi}");
        }
        // fighter 2, paladin 3, ranger 4: the class now, or the one a human changed from
        bool fighter = Enumerable.Range(2, 3).Any(k => r[At.Levels + k] != 0 || r[At.OldLevels + k] != 0);
        int top = D(lim + 4 + gender);
        if (a.StrExc != 0 && (a.Str != 18 || !fighter))
            error("abilities.strExc", "exceptional strength needs Str 18 and a fighter, paladin or ranger level");
        else if (a.StrExc > top)
            error("abilities.strExc", $"{a.StrExc} is above the race's {top}");
    }

    private void LoadRecalculation(NativeCharacter n, Action<string, string> warn)
    {
        var loads = Loaded(n);
        // the items as the game lists them (a Silver Blades scroll bundle is one item, its pieces inside it)
        var before = Listed(n);
        for (int i = 0; i < before.Count && i < loads[0].Items.Count; i++)
            if (before[i][0x34] != 0 && loads[0].Items[i][0x34] == 0)
                warn($"items.{i}", $"item type {before[i][0x2E]} is readied but not usable by this character: the game unreadies it on load");
        var differ = Derived.Where(d => !loads.Any(l => n.Record.AsSpan(d.Offset, d.Length).SequenceEqual(l.Record.AsSpan(d.Offset, d.Length))))
            .Select(d => d.Name).ToList();
        if (differ.Count > 0)
            warn("derived", $"{string.Join(", ", differ)} differ from the game's load recalculation (it rebuilds them on load)");
    }

    /// <summary>The character's items as its game's list holds them.</summary>
    protected virtual IReadOnlyList<byte[]> Listed(NativeCharacter n) => n.Items;
}
