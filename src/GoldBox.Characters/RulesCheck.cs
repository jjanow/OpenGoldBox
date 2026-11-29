using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Por;

namespace GoldBox.Characters;

/// <summary>One finding of a rules check: <c>error</c> (the game could not have made this) or <c>warning</c>.</summary>
public sealed record RuleIssue(string Severity, string Field, string Message)
{
    public override string ToString() => $"{Severity}: {Field}: {Message}";
}

/// <summary>"Legal under rules X" (PLAN.md section 5): checks a character against one game's own rules tables.</summary>
public interface IRulesCheck
{
    /// <summary>The rules the check applies, e.g. <c>por</c>.</summary>
    string Rules { get; }
    List<RuleIssue> Check(CharacterDocument c);
}

/// <summary>
/// Pool of Radiance's rules, read from the player's program (<see cref="PorProgramData"/>, the same tables the party
/// menu's Create and the training hall use): races the race menu offers, classes by race (DS:3E17), alignments by
/// class (DS:3FE7), ability ranges by race and gender (DS:3DA3) and class minimums (DS:3F81) as Create clamps them,
/// exceptional strength only with Str 18 and a fighter level (Create 0x1AB7F), the levels experience reaches
/// (DS:409B; −1 = not reached), the race level limits (<see cref="LevelStats.RaceLimitStops"/>), spell ids 1..56 and
/// item types 0..127. Abilities a readied item or an effect changes are checked as stored `[?]`.
/// </summary>
public sealed class PorRulesCheck(PorProgramData program) : IRulesCheck
{
    public string Rules => "por";

    private readonly CreationTables _t = program.CreationTables()
        ?? throw new FormatException("the program is not Pool of Radiance DOS v1.3 (no Create tables)");
    private readonly int[]? _xp = program.ExperienceTable();

    public List<RuleIssue> Check(CharacterDocument c)
    {
        var issues = new List<RuleIssue>();
        void Error(string f, string m) => issues.Add(new("error", f, m));
        void Warn(string f, string m) => issues.Add(new("warning", f, m));

        int race = CharacterTerms.Code(PorCharacterCodec.Races, c.Race);
        if (race < 0 || race >= PorCharacterCodec.Races.Count)
            Error("race", $"{c.Race} is not a PoR race");
        else if (!CharacterCreation.RaceCodes.Contains(race))
            Error("race", $"{c.Race} cannot be created in PoR");
        int gender = CharacterTerms.Code(CharacterTerms.Genders, c.Gender);
        if (gender is not (0 or 1))
            Error("gender", $"{c.Gender} is not a PoR gender");
        byte cls;
        try
        {
            cls = PorCharacterCodec.ClassCode([.. c.Classes.Select(x => x.Class)]);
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
        if (race > 0 && race < PorCharacterCodec.Races.Count && !List(CreationTables.ClassesByRace + 12 * race, 12).Contains(cls))
            Error("classes", $"{string.Join("/", c.Classes.Select(x => x.Class))} is not offered to a {c.Race}");
        int align = CharacterTerms.Code(CharacterTerms.Alignments, c.Alignment);
        if (!List(CreationTables.AlignmentsByClass + 10 * cls, 10).Contains(align))
            Error("alignment", $"{c.Alignment} is not offered to a {string.Join("/", c.Classes.Select(x => x.Class))}");

        if (race > 0 && gender is 0 or 1)
        {
            byte R(int f) => _t.At(CreationTables.RaceLimits + race * 16 + f);
            byte Min(int stat) => _t.At(CreationTables.ClassMinimums + cls * 6 + stat);
            void Range(string name, int v, int lo, int hi, int stat)
            {
                lo = Math.Max(lo, Min(stat));
                if (v < lo || v > hi)
                    Error($"abilities.{name}", $"{v} is outside {lo}..{hi}");
            }
            var a = c.Abilities;
            Range("str", a.Str, R(gender), R(2 + gender), 0);
            Range("int", a.Int, R(6), R(7), 1);
            Range("wis", a.Wis, R(8), R(9), 2);
            Range("dex", a.Dex, R(10), R(11), 3);
            Range("con", a.Con, R(12), R(13), 4);
            Range("cha", a.Cha, R(14), R(15), 5);
            if (CharacterCreation.IsClericMulti(cls) && a.Wis < 13)
                Error("abilities.wis", $"{a.Wis} is below 13, the multi-class cleric minimum");
            bool fighter = c.Classes.Any(x => x.Class == "fighter" && x.Level > 0);
            if (a.StrExc != 0 && (a.Str != 18 || !fighter))
                Error("abilities.strExc", "exceptional strength needs Str 18 and a fighter level");
            else if (a.StrExc > R(4 + gender))
                Error("abilities.strExc", $"{a.StrExc} is above the race's {R(4 + gender)}");
        }

        foreach (var cl in c.Classes)
        {
            int slot = PorCharacterCodec.LevelSlots.ToList().IndexOf(cl.Class);
            if (cl.Level < 1)
            {
                Error($"classes.{cl.Class}", $"level {cl.Level}");
                continue;
            }
            int max = MaxLevel(slot);
            if (cl.Level > max)
                Error($"classes.{cl.Class}", $"level {cl.Level} is above PoR's {max}");
            if (race > 0 && RaceLimit(race, slot, c.Abilities.Str) is int lim && cl.Level > lim)
                Error($"classes.{cl.Class}", $"level {cl.Level} is above the {c.Race} limit {lim}");
            if (_xp is not null && cl.Level >= 2 && cl.Level <= 9 && _xp[slot * 14 + cl.Level] is var need and >= 0
                && c.Experience < need)
                Warn("experience", $"{c.Experience} is below the {need} a level-{cl.Level} {cl.Class} needs");
        }

        if (c.HitPoints.Current > c.HitPoints.Max)
            Error("hitPoints.current", $"{c.HitPoints.Current} is above the maximum {c.HitPoints.Max}");
        if (c.Spells is { } sp)
        {
            if (sp.Table != PorCharacterCodec.TableId)
                Error("spells", $"spell ids are {sp.Table}'s, not PoR's");
            foreach (var id in sp.Known.Concat(sp.Memorized).Concat(sp.Pending))
                if (id is < 1 or > PorCharacterCodec.SpellCount)
                    Error("spells", $"spell id {id} is not a PoR spell");
        }
        foreach (var it in c.Items)
            if (it.Table != PorCharacterCodec.TableId)
                Error("items", $"an item of {it.Table}'s table");
            else if (it.Type is < 0 or >= BaseItemTable.Count)
                Error("items", $"item type {it.Type} is not in PoR's table");
        foreach (var e in c.Effects)
            if (e.Table != PorCharacterCodec.TableId)
                Error("effects", $"an effect of {e.Table}'s numbering");
        if (c.Edited)
            Warn("edited", "changed by the editor outside the rules");
        return issues;
    }

    /// <summary>The highest level the experience table gives the class (levels 2..9 with an entry ≥ 0), 1 when none.</summary>
    public int MaxLevel(int slot)
    {
        if (_xp is null || slot < 0)
            return 1;
        int max = 1;
        for (int l = 2; l <= 9; l++)
            if (_xp[slot * 14 + l] >= 0)
                max = l;
        return max;
    }

    /// <summary>The level at which the race limit stops training (<see cref="LevelStats.RaceLimitStops"/>), or null.</summary>
    public static int? RaceLimit(int race, int slot, int str)
    {
        if (slot < 0)
            return null;
        var probe = new EclCharacter();
        probe[0x2E] = (byte)race;
        probe[0x10] = (byte)str;
        for (int l = 1; l <= 20; l++)
        {
            probe[0x96 + slot] = (byte)l;
            if (LevelStats.RaceLimitStops(probe, slot))
                return l;
        }
        return null;
    }

    private List<int> List(int at, int max)
    {
        int n = Math.Min((int)_t.At(at), max - 1);
        return [.. Enumerable.Range(1, n).Select(k => (int)_t.At(at + k))];
    }
}

/// <summary>
/// Curse of the Azure Bonds' rules, read from the player's program (<see cref="CotabProgram"/>; docs/re/cotab-por-import.md
/// "CotAB legality"): classes by race (DS:3FFA), alignments by class (DS:41DA), ability ranges by race and gender
/// (DS:3F88) and class minimums (DS:4174), exceptional strength only with Str 18 and a fighter level, the levels the
/// experience table reaches (DS:4293; −1 = not reached) and the demi-human level limits of the training routine. The
/// training tests are equalities, so a character above its race limit (an import) is not stopped: a warning, not an
/// error. Spell ids 1..100, item types 0..127. Thief skills are not checked (the program's own files carry its +7).
/// </summary>
public sealed class CotabRulesCheck(CotabProgram program) : IRulesCheck
{
    public string Rules => "cotab";

    public List<RuleIssue> Check(CharacterDocument c)
    {
        var issues = new List<RuleIssue>();
        void Error(string f, string m) => issues.Add(new("error", f, m));
        void Warn(string f, string m) => issues.Add(new("warning", f, m));
        int race = CharacterTerms.Code(PorCharacterCodec.Races, c.Race);
        int gender = CharacterTerms.Code(CharacterTerms.Genders, c.Gender);
        if (race is < 1 or > 7)
        {
            Error("race", $"{c.Race} is not a Curse race");
            return issues;
        }
        if (gender is not (0 or 1))
            Error("gender", $"{c.Gender} is not a Curse gender");
        byte cls;
        try
        {
            cls = PorCharacterCodec.ClassCode([.. c.Classes.Select(x => x.Class)]);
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
        if (!List(CotabProgram.ClassesByRace + 14 * race, 14).Contains(cls))
            Error("classes", $"{string.Join("/", c.Classes.Select(x => x.Class))} is not offered to a {c.Race}");
        int align = CharacterTerms.Code(CharacterTerms.Alignments, c.Alignment);
        if (!List(CotabProgram.AlignmentsByClass + 10 * cls, 10).Contains(align))
            Error("alignment", $"{c.Alignment} is not offered to a {string.Join("/", c.Classes.Select(x => x.Class))}");
        if (gender is 0 or 1)
        {
            int lim = CotabProgram.RaceLimits + race * 16;
            byte R(int f) => program.At(lim + f);
            byte Min(int stat) => program.At(CotabProgram.ClassMinimums + cls * 6 + stat);
            void Range(string name, int v, int lo, int hi, int stat)
            {
                lo = Math.Max(lo, Min(stat));
                if (v < lo || v > hi)
                    Error($"abilities.{name}", $"{v} is outside {lo}..{hi}");
            }
            var a = c.Abilities;
            Range("str", a.Str, R(gender), R(2 + gender), 0);
            Range("int", a.Int, R(6), R(7), 1);
            Range("wis", a.Wis, R(8), R(9), 2);
            Range("dex", a.Dex, R(10), R(11), 3);
            Range("con", a.Con, R(12), R(13), 4);
            Range("cha", a.Cha, R(14), R(15), 5);
            // a fighter, paladin or ranger level: the shipped paladins carry 18/00 and 18/53; Curse's creation code
            // for this not read `[?]`
            bool fighter = c.Classes.Any(x => x.Class is "fighter" or "paladin" or "ranger" && x.Level > 0);
            if (a.StrExc != 0 && (a.Str != 18 || !fighter))
                Error("abilities.strExc", "exceptional strength needs Str 18 and a fighter level");
            else if (a.StrExc > R(4 + gender))
                Error("abilities.strExc", $"{a.StrExc} is above the race's {R(4 + gender)}");
        }
        foreach (var cl in c.Classes)
        {
            int slot = PorCharacterCodec.LevelSlots.ToList().IndexOf(cl.Class);
            if (cl.Level < 1)
            {
                Error($"classes.{cl.Class}", $"level {cl.Level}");
                continue;
            }
            int max = MaxLevel(slot);
            if (cl.Level > max)
                Error($"classes.{cl.Class}", $"level {cl.Level} is above Curse's {max}");
            if (RaceLimit(race, slot, c.Abilities.Str, c.Abilities.Int) is int l && cl.Level > l)
                Warn($"classes.{cl.Class}", $"level {cl.Level} is above the {c.Race} limit {l} (training does not stop an import)");
        }
        if (c.HitPoints.Current > c.HitPoints.Max)
            Error("hitPoints.current", $"{c.HitPoints.Current} is above the maximum {c.HitPoints.Max}");
        if (c.Spells is { } sp)
            foreach (var id in sp.Known.Concat(sp.Memorized).Concat(sp.Pending))
                if (id is < 1 or > CotabCharacterCodec.SpellCount)
                    Error("spells", $"spell id {id} is not a Curse spell");
        foreach (var it in c.Items)
            if (it.Table != CotabCharacterCodec.TableId)
                Error("items", $"an item of {it.Table}'s table");
        if (c.Edited)
            Warn("edited", "changed by the editor outside the rules");
        return issues;
    }

    /// <summary>The highest level the experience table gives the class (levels 2..12 with an entry ≥ 0), 1 when none.</summary>
    public int MaxLevel(int slot)
    {
        int max = 1;
        for (int l = 2; l <= 12; l++)
        {
            int at = CotabProgram.Experience + slot * 99 + l * 4;
            int xp = program.At(at) | program.At(at + 1) << 8 | program.At(at + 2) << 16 | program.At(at + 3) << 24;
            if (xp >= 0)
                max = l;
        }
        return max;
    }

    /// <summary>The demi-human level limits of the training routine (tpov_00a7:4d07, from 0x4DF9; read s74), or null.</summary>
    public static int? RaceLimit(int race, int slot, int str, int intel)
    {
        int ByStr(int top) => str >= 18 ? top : str == 17 ? top - 1 : top - 2;
        int ByInt(int top) => intel >= 18 ? top : intel == 17 ? top - 1 : top - 2;
        return (race, slot) switch
        {
            (1, 2) => ByStr(9),
            (2, 2) => ByStr(7),
            (2, 5) => ByInt(11),
            (3, 2) => str >= 18 ? 6 : 5,
            (4, 0) => 5,
            (4, 2) or (4, 4) => ByStr(8),
            (4, 5) => ByInt(8),
            (5, 2) => ByStr(6),
            _ => null,
        };
    }

    private List<int> List(int at, int max)
    {
        int n = Math.Min((int)program.At(at), max - 1);
        return [.. Enumerable.Range(1, n).Select(k => (int)program.At(at + k))];
    }
}
