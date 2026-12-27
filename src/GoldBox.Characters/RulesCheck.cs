using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Module;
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
/// item types 0..127. Abilities are checked as PoR's own values: the effects that change Strength (Enlarge 12, Strength
/// and the gauntlets' 38) and Charisma (Friends 14) keep the value they replaced in their parameter, so the engine's
/// handlers remove them (last first, as their removal runs) and what is left is checked; a stored value that differs
/// is a warning. With the game's <c>ITEMS</c> table, the stat recalculation START 0x1758 (<see cref="StatRecalc"/>,
/// which PoR runs before every View, fight turn and item change) is run on the record: derived bytes it would change
/// are warnings.
/// </summary>
public sealed class PorRulesCheck(PorProgramData program, BaseItemTable? items = null) : IRulesCheck
{
    /// <summary>The effects whose record holds the ability value they replaced: Enlarge 12, Friends 14, Strength 38
    /// (also the gauntlets', item kind 131). Their removal handlers put it back (0xF115, 0xF231).</summary>
    public static readonly byte[] AbilityEffects = [12, 14, 38];

    /// <summary>The character as PoR's engine holds it (record, items, effects).</summary>
    private static EclCharacter Ecl(CharacterDocument c)
    {
        var n = new PorCharacterCodec().Encode(c);
        var e = new EclCharacter(n.Record.ToArray());
        e.Items.AddRange(n.Items.Select(i => i.ToArray()));
        e.Effects.AddRange(n.Effects.Select(x => x.ToArray()));
        CharacterExport.WideHp(c)?.ApplyTo(e); // the record holds 255
        return e;
    }

    /// <summary>The abilities left when every ability effect is removed by its own handler, last record first.</summary>
    public static Abilities NaturalAbilities(CharacterDocument c)
    {
        if (!c.Effects.Any(e => AbilityEffects.Contains((byte)e.Id)) || c.Native?.Format != PorCharacterCodec.FormatId)
            return c.Abilities;
        var e = Ecl(c);
        var handlers = new EffectHandlers(_ => 0);
        for (int i = e.Effects.Count - 1; i >= 0; i--)
            if (i < e.Effects.Count && AbilityEffects.Contains(e.Effects[i][0]))
                handlers.RemoveEffect(e, e.Effects[i][0], e.Effects[i]);
        return c.Abilities with
        {
            Str = e[EffectHandlers.Str], StrExc = e[EffectHandlers.StrExc], Cha = e[EffectHandlers.Cha],
        };
    }

    private static readonly (string Name, int Offset, int Length)[] Derived =
    [
        ("sweep level", 0x6B, 1), ("item count", 0xC7, 1), ("hands", 0x100, 1), ("save bonus", 0x101, 1),
        ("weight", 0x102, 2), ("THAC0", 0x110, 1), ("AC", 0x111, 2), ("attack dice", 0x115, 6), ("movement", 0x11C, 1),
    ];

    public string Rules => "por";

    private readonly CreationTables _t = program.Play.CreationTables()
        ?? throw new FormatException("the program is not Pool of Radiance DOS v1.3 (no Create tables)");
    private readonly int[]? _xp = program.Play.ExperienceTable();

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
        if (race > 0 && race < PorCharacterCodec.Races.Count && RaceLimitCheat.NotOffered(cls, race, 7, CharacterCreation.RaceCodes, k => PorKnights.Offer(k, List(CreationTables.ClassesByRace + 12 * k, 12))) is { } by)
            Error("classes", $"{string.Join("/", c.Classes.Select(x => x.Class))} is not offered to a {c.Race}"
                + (by == "" && PorKnights.ClassesOf(race).Contains(cls) ? PorKnights.AllowsIt : by));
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
            var a = NaturalAbilities(c);
            if (a.Str != c.Abilities.Str || a.StrExc != c.Abilities.StrExc)
                Warn("abilities.str", $"{c.Abilities.Str}/{c.Abilities.StrExc} comes from effects (Enlarge, Strength, gauntlets); "
                    + $"PoR's own value, checked here, is {a.Str}/{a.StrExc}");
            if (a.Cha != c.Abilities.Cha)
                Warn("abilities.cha", $"{c.Abilities.Cha} comes from Friends; PoR's own value, checked here, is {a.Cha}");
            Range("str", a.Str, R(gender), R(2 + gender), 0);
            Range("int", a.Int, R(6), R(7), 1);
            Range("wis", a.Wis, R(8), R(9), 2);
            Range("dex", a.Dex, R(10), R(11), 3);
            Range("con", a.Con, R(12), R(13), 4);
            Range("cha", a.Cha, R(14), R(15), 5);
            if (CharacterCreation.IsClericMulti(cls) && a.Wis < 13)
                Error("abilities.wis", $"{a.Wis} is below 13, the multi-class cleric minimum");
            bool fighter = c.Classes.Any(x => x.Class is "fighter" or "paladin" or "ranger" && x.Level > 0);
            if (a.StrExc != 0 && (a.Str != 18 || !fighter))
                Error("abilities.strExc", "exceptional strength needs Str 18 and a fighter, paladin or ranger level");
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
            if (race > 0 && RaceLimit(race, slot, c.Abilities.Str) is int lim && RaceLimitCheat.Stops(cl.Level > lim))
                Error($"classes.{cl.Class}", $"level {cl.Level} is above the {c.Race} limit {lim}" + RaceLimitCheat.AllowsIt);
            if (_xp is not null && cl.Level >= 2 && cl.Level <= 9 && _xp[slot * 14 + cl.Level] is var need and >= 0
                && c.Experience < need)
                Warn("experience", $"{c.Experience} is below the {need} a level-{cl.Level} {cl.Class} needs");
        }

        if (c.HitPoints.Current > c.HitPoints.Max)
            Error("hitPoints.current", $"{c.HitPoints.Current} is above the maximum {c.HitPoints.Max}");
        foreach (var cut in CharacterExport.HpCuts(c))
            Warn("hitPoints", cut + " in a PoR file (the engine and its saves keep it whole)");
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
        if (items is not null && c.Native?.Format == PorCharacterCodec.FormatId
            && c.Items.All(i => i.Table == PorCharacterCodec.TableId))
        {
            var e = Ecl(c);
            var before = e.Record.ToArray();
            StatRecalc.Recalculate(e, items);
            var differ = Derived.Where(d => !before.AsSpan(d.Offset, d.Length).SequenceEqual(e.Record.AsSpan(d.Offset, d.Length)))
                .Select(d => d.Name).ToList();
            if (differ.Count > 0)
                Warn("derived", $"{string.Join(", ", differ)} differ from PoR's stat recalculation (the game rebuilds them before it shows or uses them)");
        }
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
/// error. Spell ids 1..100, item types 0..127. With the game's <c>ITEMS</c> file and a Curse record, the load
/// recalculation (<see cref="CotabPorImport.RecalcLoad"/>, items included) is run: a readied item Curse would unready
/// (its class mask misses the character's usability, not cursed) and derived bytes that differ from what the load
/// rebuilds are warnings (the game rebuilds them anyway); a character as the program's load or the manager's fixed one
/// leaves it passes. An exceptional percentage above the race's limit is a warning (Curse's own import keeps one).
/// </summary>
public sealed class CotabRulesCheck(CotabProgram program) : IRulesCheck
{
    /// <summary>The game whose tables <paramref name="program"/> holds: Curse's or Gateway's, which has the same rules, its own
    /// class limits (<see cref="CotabProgram.TrainingLimits"/>) and its own ids.</summary>
    public string Rules => program.IsGateway ? "gtsf" : "cotab";

    private string Game => program.IsGateway ? "Gateway" : "Curse";

    public List<RuleIssue> Check(CharacterDocument c)
    {
        var issues = new List<RuleIssue>();
        void Error(string f, string m) => issues.Add(new("error", f, m));
        void Warn(string f, string m) => issues.Add(new("warning", f, m));
        int race = CharacterTerms.Code(PorCharacterCodec.Races, c.Race);
        int gender = CharacterTerms.Code(CharacterTerms.Genders, c.Gender);
        if (race is < 1 or > 7)
        {
            Error("race", $"{c.Race} is not a {Game} race");
            return issues;
        }
        if (gender is not (0 or 1))
            Error("gender", $"{c.Gender} is not a {Game} gender");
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
        if (RaceLimitCheat.NotOffered(cls, race, 7, CotabCharacterCreation.RaceCodes, k => List(CotabProgram.ClassesByRace + 14 * k, 14)) is { } by)
            Error("classes", $"{string.Join("/", c.Classes.Select(x => x.Class))} is not offered to a {c.Race}" + by);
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
                if (lo > hi && v == lo) // only a class the race is not offered asks for more than the race has: creation gives its least
                {
                    if (RaceLimitCheat.Stops(true))
                        Error($"abilities.{name}", $"{v} is above the race's {hi}" + RaceLimitCheat.AllowsIt);
                }
                else if (v < lo || v > hi)
                    Error($"abilities.{name}", $"{v} is outside {lo}..{hi}");
            }
            var a = c.Abilities;
            Range("str", a.Str, R(gender), R(2 + gender), 0);
            Range("int", a.Int, R(6), R(7), 1);
            Range("wis", a.Wis, R(8), R(9), 2);
            Range("dex", a.Dex, R(10), R(11), 3);
            Range("con", a.Con, R(12), R(13), 4);
            Range("cha", a.Cha, R(14), R(15), 5);
            // a fighter, paladin or ranger level (creation tpov_00a7:17cf rolls 1d100, capped at the race's limit,
            // only for Str 18 with one of these; its ability screen tpov_00a7:2830 raises it under the same test)
            bool fighter = c.Classes.Any(x => x.Class is "fighter" or "paladin" or "ranger" && x.Level > 0);
            if (a.StrExc != 0 && (a.Str != 18 || !fighter))
                Error("abilities.strExc", "exceptional strength needs Str 18 and a fighter level");
            else if (a.StrExc > R(4 + gender))
                // Curse's own import copies a PoR percentage uncapped (its cap slipped, an original bug); the
                // manager's transfer caps it and creation never rolls above it
                Warn("abilities.strExc", $"{a.StrExc} is above the race's {R(4 + gender)}: {Game}'s creation caps it there (the manager's transfer does too)");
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
                Error($"classes.{cl.Class}", $"level {cl.Level} is above {Game}'s {max}");
            if (RaceLimit(race, slot, c.Abilities.Str, c.Abilities.Int) is int l && RaceLimitCheat.Stops(cl.Level > l))
                Warn($"classes.{cl.Class}", $"level {cl.Level} is above the {c.Race} limit {l} (training does not stop an import)");
        }
        if (c.HitPoints.Current > c.HitPoints.Max)
            Error("hitPoints.current", $"{c.HitPoints.Current} is above the maximum {c.HitPoints.Max}");
        foreach (var cut in CharacterExport.HpCuts(c))
            Warn("hitPoints", cut + $" in a {Game} file (the engine keeps it whole)");
        if (c.Spells is { } sp)
            foreach (var id in sp.Known.Concat(sp.Memorized).Concat(sp.Pending))
                if (id is < 1 or > CotabCharacterCodec.SpellCount)
                    Error("spells", $"spell id {id} is not a {Game} spell");
        foreach (var it in c.Items)
            if (it.Table != (program.IsGateway ? GtsfCharacterCodec.TableId : CotabCharacterCodec.TableId))
                Error("items", $"an item of {it.Table}'s table");
        if (c.Edited)
            Warn("edited", "changed by the editor outside the rules");
        LoadRecalculation(c, Warn);
        return issues;
    }

    private static readonly (string Name, int Offset, int Length)[] Derived =
    [
        ("THAC0 base", 0x73, 1), ("sweep level", 0xDD, 1), ("saves", 0xDF, 5), ("usability", 0x12B, 1),
        ("spell slots", 0x12D, 15), ("attacks", 0x11C, 1), ("item count", 0x14C, 1), ("hands", 0x185, 1),
        ("save bonus", 0x186, 1), ("weight", 0x187, 2), ("THAC0", 0x199, 1), ("AC", 0x19A, 2),
        ("attack dice", 0x19E, 6), ("movement", 0x1A5, 1),
    ];

    /// <summary>Curse's load recalculation on the character's own record (and items): what the game would change.</summary>
    private void LoadRecalculation(CharacterDocument c, Action<string, string> warn)
    {
        if (program.IsGateway && c.Native is { Format: GtsfCharacterCodec.FormatId })
            c = GtsfCharacterCodec.AsCurse(c);
        if (c.Native is not { Format: CotabCharacterCodec.FormatId } || program.BaseItems is null)
            return;
        NativeCharacter n;
        try
        {
            n = new CotabCharacterCodec().Encode(c);
        }
        catch (FormatException)
        {
            return;
        }
        // the program's own load, and the manager's with its original bugs fixed (docs/re/original-bugs.md): a
        // character matching either is as one of them leaves it
        var faithful = CotabPorImport.RecalcLoad(n, program.AsProgram(), CotabPorImport.LoadFixes.Faithful);
        var managed = CotabPorImport.RecalcLoad(n, program, CotabPorImport.LoadFixes.Fixed);
        for (int i = 0; i < n.Items.Count; i++)
            if (n.Items[i][0x34] != 0 && faithful.Items[i][0x34] == 0)
                warn($"items.{i}", $"item type {n.Items[i][0x2E]} is readied but not usable by this character: {Game} unreadies it on load");
        bool Same(NativeCharacter x, int at, int len) => n.Record.AsSpan(at, len).SequenceEqual(x.Record.AsSpan(at, len));
        var differ = Derived.Where(d => !Same(faithful, d.Offset, d.Length) && !Same(managed, d.Offset, d.Length))
            .Select(d => d.Name).ToList();
        var residue7 = CotabPorImport.RecalcLoad(n, program.AsProgram(), CotabPorImport.LoadFixes.Fixed with { ThiefResidue = 7 });
        if (!Same(faithful, 0xEA, 8) && !Same(managed, 0xEA, 8) && !Same(residue7, 0xEA, 8))
            differ.Add("thief skills");
        if (differ.Count > 0)
            warn("derived", $"{string.Join(", ", differ)} differ from {Game}'s load recalculation (the game rebuilds them on load)");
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
        return program.TrainingLimits is { } limits && slot < limits.Length ? Math.Min(max, limits[slot]) : max;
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
