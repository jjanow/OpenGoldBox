using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Data.Dkk;
using GoldBox.Data.Games;
using GoldBox.Data.Module;
using F = GoldBox.Core.Ecl.CreatureField;

namespace GoldBox.Characters;

/// <summary>
/// Champions of Krynn's rules, read from the player's program or an imported module (its data segment, the tables Create,
/// Train and K use; docs/re/cok-party.md): classes by race (DS:3A50), a cleric's deity (dwarves have one) and the
/// alignments class and deity leave (DS:3C45), the robe a mage's alignment gives, a knight's order and the ability
/// minimums the higher orders ask (DS:0B7E, DS:0B84), ability limits by race and gender (DS:39E0) and class (DS:3BDF),
/// exceptional strength with Str 18 for a fighter, ranger or knight, the levels the experience rows (DS:3C65) reach, the
/// kender's level limit, spell ids 1..107 and item types 0..127. Abilities are checked on the permanent set. The load
/// recalculation (<c>tpov_00e6:0d20</c>, <c>tpov_00f7:0433</c>) runs on a copy: what it would change is a warning.
/// <para>
/// Death Knights of Krynn (docs/re/dkk-party.md sections 1 to 4) is the same check on its record and tables
/// (<see cref="KrynnTables.Dkk"/>, taken from <paramref name="recalc"/>): the paladin (a warrior for exceptional strength), level
/// limits by race and class (DS:82D4), spell ids 1..114, and the caster part a class must have.
/// </para>
/// </summary>
/// <param name="ds">The program's data segment (CoK v1.2 or DKoK v1.10).</param>
/// <param name="recalc">The record recalculation, on the same segment with the item table; its tables say which game.</param>
public sealed class CokRulesCheck(byte[] ds, CokRecalc recalc, CokTraining training) : IRulesCheck
{
    private readonly KrynnTables _tables = recalc.Tables;
    private bool IsDkk => _tables.Layout == CreatureLayout.Dkk;
    private string Game => IsDkk ? "Death Knights of Krynn" : "Champions of Krynn";
    private KrynnCharacterCodec Codec => IsDkk ? new DkkCharacterCodec() : new CokCharacterCodec();
    private int SpellCount => IsDkk ? DkkCharacterCodec.SpellCount : CokCharacterCodec.SpellCount;

    public string Rules => IsDkk ? DkkCharacterCodec.TableId : CokCharacterCodec.TableId;

    /// <summary>The check on the program of the game folder <paramref name="dir"/>.</summary>
    public static CokRulesCheck FromGame(string dir)
    {
        var game = new CokGameDirectory(dir);
        return CokProgram.Open(game) is { } program && CokFight.Kit(game) is { CokRecalc: { } recalc, CokTraining: { } training }
            ? new CokRulesCheck(program.Program.Ds.ToArray(), recalc, training)
            : throw new FormatException($"{dir}: no Champions of Krynn program (START.EXE v1.2) and ITEMS file");
    }

    /// <summary>The check on an imported Champions of Krynn module.</summary>
    public static CokRulesCheck FromModule(GameModule module) =>
        CokRecalcRules.SegmentOf(module) is { } ds && CokFight.Kit(module) is { CokRecalc: { } recalc, CokTraining: { } training }
            ? new CokRulesCheck(ds, recalc, training)
            : throw new FormatException("the module has no Champions of Krynn rules (import it again)");

    /// <summary>The Death Knights check on the program of the game folder <paramref name="dir"/>.</summary>
    public static CokRulesCheck DkkFromGame(string dir)
    {
        var game = new DkkGameDirectory(dir);
        return DkkRecalcRules.SegmentOf(game) is { } ds && DkkFight.Kit(game) is { CokRecalc: { } recalc, CokTraining: { } training }
            ? new CokRulesCheck(ds, recalc, training)
            : throw new FormatException($"{dir}: no Death Knights of Krynn program (START.EXE v1.10) and ITEMS file");
    }

    /// <summary>The check on an imported Death Knights of Krynn module.</summary>
    public static CokRulesCheck DkkFromModule(GameModule module) =>
        DkkRecalcRules.SegmentOf(module) is { } ds && DkkFight.Kit(module) is { CokRecalc: { } recalc, CokTraining: { } training }
            ? new CokRulesCheck(ds, recalc, training)
            : throw new FormatException("the module has no Death Knights of Krynn rules (import it again)");

    private int At(int o) => ds[o & 0xFFFF];

    public List<RuleIssue> Check(CharacterDocument c)
    {
        var issues = new List<RuleIssue>();
        void Error(string f, string m) => issues.Add(new("error", f, m));
        void Warn(string f, string m) => issues.Add(new("warning", f, m));
        var codec = Codec;
        if (c.Native is { } native && native.Format != codec.Format)
        {
            Error("game", $"a {native.Format} character: " + (!IsDkk ? Transfers.NoneToCok
                : native.Format == CokCharacterCodec.FormatId ? $"transfer it to {codec.Format} first" : Transfers.NoneToDkk));
            return issues;
        }
        int race = CharacterTerms.Code(CokCharacterCodec.Races, c.Race);
        int gender = CharacterTerms.Code(CharacterTerms.Genders, c.Gender);
        if (race is < 0 or >= CokCharacterCreation.RaceCount)
        {
            Error("race", $"{c.Race} is not a {Game} race");
            return issues;
        }
        if (gender is not (0 or 1))
            Error("gender", $"{c.Gender} is not a {Game} gender");
        string classes = string.Join("/", c.Classes.Select(x => x.Class));
        byte cls;
        NativeCharacter n;
        try
        {
            cls = CokCharacterCodec.ClassCode([.. c.Classes.Select(x => x.Class)]);
            n = codec.Encode(c);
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
        if (RaceLimitCheat.NotOffered(cls, race, 6, Enumerable.Range(0, CokCharacterCreation.RaceCount), k => CokCharacterCreation.ClassesFor(ds, k, _tables)) is { } by)
            Error("classes", $"{classes} is not offered to a {c.Race}" + by);
        KrynnRecord r = n.Record;
        bool Has(params string[] names) => c.Classes.Any(x => names.Contains(x.Class) && x.Level > 0);
        CheckKrynn(c, r, race, cls, Has("cleric"), Has("magic-user"), Has("knight"), Error, Warn);
        if (gender is 0 or 1)
            CheckAbilities(c.Abilities.Original ?? c.Abilities, race, gender, cls, c.Classes.Any(x => (x.Class is "fighter" or "ranger" or "knight" || IsDkk && x.Class == "paladin")
                && (x.Level > 0 || IsDkk && x.FormerLevel > 0)), Error, Warn); // a drain leaves the strength
        foreach (var cl in c.Classes)
        {
            int slot = CokCharacterCodec.LevelSlots.ToList().IndexOf(cl.Class);
            string field = $"classes.{cl.Class}";
            if (IsDkk && cl is { Level: 0, FormerLevel: > 0 })
            {
                Warn(field, $"every level is drained (it had {cl.FormerLevel})"); // tpov_0068:14c7
                continue;
            }
            if (cl.Level < 1)
            {
                Error(field, $"level {cl.Level}");
                continue;
            }
            if (CokTraining.ExperienceRow(r, slot) is not { } row)
                continue; // no row for the class: reported above (not offered, or a knight of no order)
            int max = MaxLevel(row);
            if (cl.Level > max)
                Error(field, $"level {cl.Level} is above {Game}'s {max}");
            else if (cl.Level > 1 && c.Experience < training.Need(row, cl.Level))
                Warn(field, $"level {cl.Level} needs {training.Need(row, cl.Level)} experience, the character has {c.Experience}");
            if (Enumerable.Range(1, Math.Max(0, Math.Min(cl.Level, 40) - 1)).Any(l => training.AtLimit(r, slot, l))) // the human's with IGNORE RACE LIMITS
                (IsDkk && slot == 6 && cl.Level <= ChampionsThief ? (Action<string, string>)Warn : Error)(field, $"level {cl.Level} is above the {c.Race} limit" + (IsDkk ? "" : $" (Strength {r[F.AbilitiesPermanent]})")
                    + (IsDkk && slot == 6 && cl.Level <= ChampionsThief ? FromChampions : race == 6 || RaceLimitCheat.Ignored ? "" : RaceLimitCheat.AllowsIt));
        }
        if (c.HitPoints.Current > c.HitPoints.Max)
            Error("hitPoints.current", $"{c.HitPoints.Current} is above the maximum {c.HitPoints.Max}");
        foreach (var cut in CharacterExport.HpCuts(c))
            Warn("hitPoints", cut + $" in a {Game} file (the engine keeps it whole)");
        if (c.Spells is { } sp)
            foreach (var id in sp.Known.Concat(sp.Memorized).Concat(sp.Pending))
                if (id < 1 || id > SpellCount)
                    Error("spells", $"spell id {id} is not a {Game} spell");
        if (IsDkk)
            CheckCasterPart(r, cls, classes, c.Npc is null ? Error : Warn, Warn); // an NPC is a monster record, with what MON1WIZ holds
        for (int i = 0; i < c.Items.Count; i++)
            if (c.Items[i].Type is < 0 or > 127)
                Error($"items.{i}", $"item type {c.Items[i].Type} is not in the game's item table");
        if (c.Edited)
            Warn("edited", "changed by the editor outside the rules");
        LoadRecalculation(n, Warn);
        return issues;
    }

    /// <summary>
    /// The deity, the robe and the order a class asks for. CoK v1.2 has no class change (nothing in the program stores to
    /// the former levels 0x101..0x108 or to 0xD7), and only creation and K write the three bytes, so nothing clears them:
    /// a record that has a former level of the class may still hold its byte. Death Knights' level drain (<c>tpov_0068:14c7</c>) keeps
    /// the level lost there, so a class drained to 0 keeps its byte too. Its petition page offers "Change" even to a knight it has
    /// just called unqualified (<c>tpov_0061:4ea4</c>, docs/re/original-bugs.md), so low abilities are only a warning there.
    /// </summary>
    private void CheckKrynn(CharacterDocument c, KrynnRecord r, int race, byte cls, bool cleric, bool mage, bool knight,
        Action<string, string> error, Action<string, string> warn)
    {
        byte[] bytes = r.Bytes;
        bool Former(string name) => (sbyte)new KrynnRecord(bytes)[F.LevelsOld + CokCharacterCodec.LevelSlots.ToList().IndexOf(name)] > 0;
        // the deity and the alignments it leaves are creation's own steps, run on a blank record
        var pick = new CokCharacterCreation(ds, _ => 0, recalc, training);
        pick.Record[_tables.Layout.Offset(F.Race)] = (byte)race;
        pick.PickClass(cls);
        var krynn = c.Krynn ?? new KrynnInfo();
        int deity = krynn.Deity is { } d ? CharacterTerms.Deities.ToList().IndexOf(d) + 1 : 0;
        if (cleric && !pick.DeityChoices().Contains(deity))
            error("krynn.deity", krynn.Deity is null ? "a cleric needs a deity" : $"{krynn.Deity} takes no {c.Race} clerics");
        else if (cleric)
            pick.PickDeity(deity);
        else if (krynn.Deity is not null && !Former("cleric"))
            error("krynn.deity", "only a cleric has a deity");
        int align = CharacterTerms.Code(CharacterTerms.Alignments, c.Alignment);
        if (!pick.AlignmentChoices().Contains(align))
            error("alignment", $"{c.Alignment} is not offered to a {string.Join("/", c.Classes.Select(x => x.Class))}"
                + (cleric && krynn.Deity is { } of ? $" of {of}" : ""));
        // creation :12a6 gives good mages the White robe, neutral ones the Red
        string? robe = !mage ? null : align is 0 or 3 or 6 ? "white" : align is 1 or 4 or 7 ? "red" : krynn.Robe;
        if (krynn.Robe != robe && (mage || !Former("magic-user")))
            error("krynn.robe", robe is null ? "only a magic-user wears a robe" : $"a {c.Alignment} magic-user wears the {robe} robe");
        int order = krynn.Order is { } o ? CharacterTerms.KnightOrders.ToList().IndexOf(o) + 1 : 0;
        if (knight && order == 0)
            error("krynn.order", "a knight belongs to the order of the crown, sword or rose");
        else if (!knight && krynn.Order is not null && !Former("knight"))
            error("krynn.order", "only a knight has an order");
        if (!knight)
            return;
        var a = c.Abilities.Original ?? c.Abilities;
        int[] v = [a.Str, a.Int, a.Wis, a.Dex, a.Con, a.Cha];
        for (int k = 0; k < 6; k++)
        {
            int min = Math.Max(order >= 2 ? At(_tables.CrownMinimums + k) : 0, order >= 3 ? At(_tables.SwordMinimums + k) : 0);
            if (v[k] < min)
                (IsDkk ? warn : error)($"abilities.{Names[k]}", $"{v[k]} is below the order of the {krynn.Order}'s {min}");
        }
    }

    /// <summary>Death Knights' caster part (<c>.WIZ</c>): Create (<c>tpov_0061:05c7</c>) and the import (<c>tpov_005a:13bd</c>) give
    /// one to every class but fighter, thief and fighter / thief; without it the class recalculation gives no slots.</summary>
    private static void CheckCasterPart(KrynnRecord r, byte cls, string classes, Action<string, string> error, Action<string, string> warn)
    {
        bool casts = cls is not (2 or 6 or 14), has = DkkRecord.HasCaster(r.Bytes);
        if (casts && !has)
            error("spells", $"a {classes} without the spell part of the record (.WIZ)");
        else if (!casts && has)
            warn("spells", $"the game makes no spell part (.WIZ) for a {classes}");
    }

    private static readonly string[] Names = ["str", "int", "wis", "dex", "con", "cha"];

    private const string FromChampions = " (only a character from Champions of Krynn has it)";

    /// <summary>
    /// Where Champions' own rules (CoK v1.2 DS:3C65, DS:39E0, DS:3BDF) let a character be that Death Knights' Create and Train would
    /// not make; the import changes neither levels nor abilities. The thief's top level (a mountain dwarf stops at 8 here), the
    /// Qualinesti elf's least Wisdom, and by class code the abilities (bit 0 Strength .. 5 Charisma) without a class minimum there.
    /// DkkCharacterTests compares them with the two programs.
    /// </summary>
    public const int ChampionsThief = 9, ChampionsWisdom = 3;
    public static ReadOnlySpan<byte> ChampionsNoMinimum =>
        [0x30, 0, 0x20, 0, 0x28, 0x31, 0x30, 0x20, 0x3A, 0x38, 0x29, 0x39, 0x33, 0x3C, 0x36, 0x34, 0x35];

    private void CheckAbilities(Abilities a, int race, int gender, byte cls, bool fighter, Action<string, string> error,
        Action<string, string> warn)
    {
        int lim = _tables.AbilityLimits + race * 16;
        int[] v = [a.Str, a.Int, a.Wis, a.Dex, a.Con, a.Cha];
        for (int k = 0; k < 6; k++)
        {
            int lo = At(k == 0 ? lim + gender : lim + 4 + 2 * k), hi = At(k == 0 ? lim + 2 + gender : lim + 5 + 2 * k);
            // the limits first, then the class minimums (creation :1614), a cleric's second class with Wisdom 13
            int min = At(_tables.ClassMinimums + cls * 6 + k);
            if (k == 2 && cls is >= 8 and <= 12)
                min = Math.Max(min, 13);
            // the least Champions left a character that comes over: no import raises it
            int over = !IsDkk || cls >= ChampionsNoMinimum.Length ? lo
                : Math.Max(race == 1 && k == 2 ? ChampionsWisdom : lo, (ChampionsNoMinimum[cls] >> k & 1) != 0 ? 0 : min);
            (lo, hi) = (Math.Max(lo, min), Math.Max(hi, min));
            if (IsDkk && v[k] < lo && v[k] >= over)
                warn($"abilities.{Names[k]}", $"{v[k]} is outside {lo}..{hi}{FromChampions}");
            else if (v[k] < lo || v[k] > hi)
                error($"abilities.{Names[k]}", $"{v[k]} is outside {lo}..{hi}");
        }
        if (a.StrExc != 0 && (a.Str != 18 || !fighter))
            error("abilities.strExc", "exceptional strength needs Str 18 and a fighter, " + (IsDkk ? "paladin, " : "") + "ranger or knight level");
        else if (a.StrExc > At(lim + 4 + gender))
            error("abilities.strExc", $"{a.StrExc} is above the race's {At(lim + 4 + gender)}");
    }

    /// <summary>The highest level experience row <paramref name="row"/> has an entry for (-1 ends it).</summary>
    public int MaxLevel(int row)
    {
        int max = 1;
        while (max < (IsDkk ? CokTraining.TopLevel : 23) && training.Need(row, max + 1) > 0)
            max++;
        return max;
    }

    /// <summary>The derived fields a load writes: name, first field, bytes. Death Knights' load works out the strength in force and
    /// the highest level too.</summary>
    private IEnumerable<(string Name, CreatureRef Field, int Length)> Derived()
    {
        yield return ("THAC0 base", F.Thac0Base, 1);
        if (_tables.Layout.Has(F.SweepLevel))
            yield return ("sweep level", F.SweepLevel, 1);
        if (IsDkk)
        {
            yield return ("strength", F.Abilities, 1);
            yield return ("exceptional strength", F.StrengthExceptional, 1);
            yield return ("highest level", F.LevelHighest, 1);
        }
        yield return ("saves", F.Saves, 5);
        yield return ("thief skills", F.ThiefSkills, 8);
        yield return ("attacks", F.BaseAttacks, 1);
        yield return ("usability", F.ItemUsability, 1);
        yield return ("spell slots", F.ClericSlots, 4 * _tables.SlotLevels);
        yield return ("item count", F.ItemCount, 1);
        yield return ("hands", F.HandsUsed, 1);
        yield return ("save bonus", F.SaveBonus, 1);
        yield return ("weight", F.Encumbrance, 2);
        yield return ("THAC0", F.Thac0, 1);
        yield return ("AC", F.Ac, 2);
        yield return ("attack dice", F.Dice, 6);
        yield return ("movement", F.Movement, 1);
    }

    /// <summary>The recalculation the game runs on every record it loads, on a copy: the derived bytes it would change.</summary>
    private void LoadRecalculation(NativeCharacter n, Action<string, string> warn)
    {
        var e = new EclCharacter([.. n.Record], _tables.Layout.RecordSize, _tables.Layout);
        e.Items.AddRange(n.Items.Select(i => i.ToArray()));
        e.Effects.AddRange(n.Effects.Select(x => x.ToArray()));
        if (IsDkk)
            DkkCokImport.Recalculations(recalc)(e); // the strength between the two
        else
            recalc.Load(e);
        for (int i = 0; i < n.Items.Count; i++)
            if (n.Items[i][0x34] != 0 && e.Items[i][0x34] == 0)
                warn($"items.{i}", $"item type {n.Items[i][0x2E]} is readied but not usable by this character: the game unreadies it on load");
        // the engine fixes the program's race rows and the stack residue it adds (original-bugs.md; 7 in the shipped
        // party): skills as the program itself leaves them are fine too
        int thief = _tables.Layout.Offset(F.Levels + 6), skills = _tables.Layout.Offset(F.ThiefSkills);
        if ((sbyte)n.Record[thief] > 0)
            foreach (byte residue in (byte[])(IsDkk ? [0] : [7, 0]))
            {
                var program = n.Record.ToArray();
                new CokRecalc(ds, _tables) { FaithfulSpecialBonus = true, FaithfulThiefRaceRows = true, FaithfulThiefWrap = true, ThiefDexAsProgram = true, ThiefResidue = residue }
                    .ThiefSkills(program, n.Items);
                if (n.Record.AsSpan(skills, 8).SequenceEqual(program.AsSpan(skills, 8)))
                    program.AsSpan(skills, 8).CopyTo(e.Record.AsSpan(skills));
            }
        var differ = Derived().Select(d => (d.Name, At: _tables.Layout.Offset(d.Field), d.Length))
            .Where(d => !n.Record.AsSpan(d.At, d.Length).SequenceEqual(e.Record.AsSpan(d.At, d.Length)))
            .Select(d => d.Name).ToList();
        if (differ.Count > 0)
            warn("derived", $"{string.Join(", ", differ)} differ from the game's load recalculation (it rebuilds them on load)");
    }
}
