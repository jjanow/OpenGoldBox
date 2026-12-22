using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Data.Cok;
using GoldBox.Data.Games;
using GoldBox.Data.Module;

namespace GoldBox.Characters;

/// <summary>
/// Champions of Krynn's rules, read from the player's program or an imported module (its data segment, the tables Create,
/// Train and K use; docs/re/cok-party.md): classes by race (DS:3A50), a cleric's deity (dwarves have one) and the
/// alignments class and deity leave (DS:3C45), the robe a mage's alignment gives, a knight's order and the ability
/// minimums the higher orders ask (DS:0B7E, DS:0B84), ability limits by race and gender (DS:39E0) and class (DS:3BDF),
/// exceptional strength with Str 18 for a fighter, ranger or knight, the levels the experience rows (DS:3C65) reach, the
/// kender's level limit, spell ids 1..107 and item types 0..127. Abilities are checked on the permanent set. The load
/// recalculation (<c>tpov_00e6:0d20</c>, <c>tpov_00f7:0433</c>) runs on a copy: what it would change is a warning.
/// </summary>
/// <param name="ds">CoK v1.2's data segment.</param>
/// <param name="recalc">The record recalculation, on the same segment with the item table.</param>
public sealed class CokRulesCheck(byte[] ds, CokRecalc recalc, CokTraining training) : IRulesCheck
{
    public string Rules => "cok";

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

    private int At(int o) => ds[o & 0xFFFF];

    public List<RuleIssue> Check(CharacterDocument c)
    {
        var issues = new List<RuleIssue>();
        void Error(string f, string m) => issues.Add(new("error", f, m));
        void Warn(string f, string m) => issues.Add(new("warning", f, m));
        if (c.Native is { } native && native.Format != CokCharacterCodec.FormatId)
        {
            Error("game", $"a {native.Format} character: {Transfers.NoneToCok}");
            return issues;
        }
        int race = CharacterTerms.Code(CokCharacterCodec.Races, c.Race);
        int gender = CharacterTerms.Code(CharacterTerms.Genders, c.Gender);
        if (race is < 0 or >= CokCharacterCreation.RaceCount)
        {
            Error("race", $"{c.Race} is not a Champions of Krynn race");
            return issues;
        }
        if (gender is not (0 or 1))
            Error("gender", $"{c.Gender} is not a Champions of Krynn gender");
        string classes = string.Join("/", c.Classes.Select(x => x.Class));
        byte cls;
        NativeCharacter n;
        try
        {
            cls = CokCharacterCodec.ClassCode([.. c.Classes.Select(x => x.Class)]);
            n = new CokCharacterCodec().Encode(c);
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
        if (!CokCharacterCreation.ClassesFor(ds, race).Contains(cls))
            Error("classes", $"{classes} is not offered to a {c.Race}");
        var r = n.Record;
        bool Has(params string[] names) => c.Classes.Any(x => names.Contains(x.Class) && x.Level > 0);
        CheckKrynn(c, r, race, cls, Has("cleric"), Has("magic-user"), Has("knight"), Error);
        if (gender is 0 or 1)
            CheckAbilities(c.Abilities.Original ?? c.Abilities, race, gender, cls, Has("fighter", "ranger", "knight"), Error);
        foreach (var cl in c.Classes)
        {
            int slot = CokCharacterCodec.LevelSlots.ToList().IndexOf(cl.Class);
            string field = $"classes.{cl.Class}";
            if (cl.Level < 1)
            {
                Error(field, $"level {cl.Level}");
                continue;
            }
            if (CokTraining.ExperienceRow(r, slot) is not { } row)
                continue; // no row for the class: reported above (not offered, or a knight of no order)
            int max = MaxLevel(row);
            if (cl.Level > max)
                Error(field, $"level {cl.Level} is above Champions of Krynn's {max}");
            else if (cl.Level > 1 && c.Experience < training.Need(row, cl.Level))
                Warn(field, $"level {cl.Level} needs {training.Need(row, cl.Level)} experience, the character has {c.Experience}");
            if (Enumerable.Range(1, Math.Max(0, Math.Min(cl.Level, 40) - 1)).Any(l => CokTraining.AtRaceLimit(r, slot, l)))
                Error(field, $"level {cl.Level} is above the {c.Race} limit (Strength {r[0x10]})");
        }
        if (c.HitPoints.Current > c.HitPoints.Max)
            Error("hitPoints.current", $"{c.HitPoints.Current} is above the maximum {c.HitPoints.Max}");
        foreach (var cut in SavedHitPoints.Cuts(c.Name, c.HitPoints.Current, c.HitPoints.Max, c.HitPoints.Rolled))
            Warn("hitPoints", cut + " in a Champions of Krynn file (the engine keeps it whole)");
        if (c.Spells is { } sp)
            foreach (var id in sp.Known.Concat(sp.Memorized).Concat(sp.Pending))
                if (id is < 1 or > CokCharacterCodec.SpellCount)
                    Error("spells", $"spell id {id} is not a Champions of Krynn spell");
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
    /// a record that has a former level of the class may still hold its byte.
    /// </summary>
    private void CheckKrynn(CharacterDocument c, byte[] r, int race, byte cls, bool cleric, bool mage, bool knight, Action<string, string> error)
    {
        bool Former(string name) => (sbyte)new KrynnRecord(r)[CokRecordRules.OldLevels + CokCharacterCodec.LevelSlots.ToList().IndexOf(name)] > 0;
        // the deity and the alignments it leaves are creation's own steps, run on a blank record
        var pick = new CokCharacterCreation(ds, _ => 0, recalc, training);
        pick.Record[0x5A] = (byte)race;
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
            int min = Math.Max(order >= 2 ? At(CokTraining.CrownMinimums + k) : 0, order >= 3 ? At(CokTraining.SwordMinimums + k) : 0);
            if (v[k] < min)
                error($"abilities.{Names[k]}", $"{v[k]} is below the order of the {krynn.Order}'s {min}");
        }
    }

    private static readonly string[] Names = ["str", "int", "wis", "dex", "con", "cha"];

    private void CheckAbilities(Abilities a, int race, int gender, byte cls, bool fighter, Action<string, string> error)
    {
        int lim = CokCharacterCreation.AbilityLimits + race * 16;
        int[] v = [a.Str, a.Int, a.Wis, a.Dex, a.Con, a.Cha];
        for (int k = 0; k < 6; k++)
        {
            int lo = At(k == 0 ? lim + gender : lim + 4 + 2 * k), hi = At(k == 0 ? lim + 2 + gender : lim + 5 + 2 * k);
            // the limits first, then the class minimums (creation :1614), a cleric's second class with Wisdom 13
            int min = At(CokCharacterCreation.ClassMinimums + cls * 6 + k);
            if (k == 2 && cls is >= 8 and <= 12)
                min = Math.Max(min, 13);
            (lo, hi) = (Math.Max(lo, min), Math.Max(hi, min));
            if (v[k] < lo || v[k] > hi)
                error($"abilities.{Names[k]}", $"{v[k]} is outside {lo}..{hi}");
        }
        if (a.StrExc != 0 && (a.Str != 18 || !fighter))
            error("abilities.strExc", "exceptional strength needs Str 18 and a fighter, ranger or knight level");
        else if (a.StrExc > At(lim + 4 + gender))
            error("abilities.strExc", $"{a.StrExc} is above the race's {At(lim + 4 + gender)}");
    }

    /// <summary>The highest level experience row <paramref name="row"/> has an entry for (-1 ends it).</summary>
    public int MaxLevel(int row)
    {
        int max = 1;
        while (max < 23 && training.Need(row, max + 1) > 0)
            max++;
        return max;
    }

    private static readonly (string Name, int Offset, int Length)[] Derived =
    [
        ("THAC0 base", 0x59, 1), ("sweep level", 0xCE, 1), ("saves", 0xD0, 5), ("thief skills", 0xDB, 8),
        ("attacks", 0x10B, 1), ("usability", 0x11A, 1), ("spell slots", 0x11C, 20), ("item count", 0x142, 1), ("hands", 0x17B, 1),
        ("save bonus", 0x17C, 1), ("weight", 0x17D, 2), ("THAC0", 0x18C, 1), ("AC", 0x18D, 2), ("attack dice", 0x191, 6),
        ("movement", 0x198, 1),
    ];

    /// <summary>The recalculation the game runs on every record it loads, on a copy: the derived bytes it would change.</summary>
    private void LoadRecalculation(NativeCharacter n, Action<string, string> warn)
    {
        var e = new EclCharacter([.. n.Record], CokCharacterCodec.RecordSize, CreatureLayout.Cok);
        e.Items.AddRange(n.Items.Select(i => i.ToArray()));
        e.Effects.AddRange(n.Effects.Select(x => x.ToArray()));
        recalc.Load(e);
        for (int i = 0; i < n.Items.Count; i++)
            if (n.Items[i][0x34] != 0 && e.Items[i][0x34] == 0)
                warn($"items.{i}", $"item type {n.Items[i][0x2E]} is readied but not usable by this character: the game unreadies it on load");
        // the engine fixes the program's race rows and the stack residue it adds (original-bugs.md; 7 in the shipped
        // party): skills as the program itself leaves them are fine too
        if ((sbyte)n.Record[0xFF] > 0)
            foreach (byte residue in (byte[])[7, 0])
            {
                var program = n.Record.ToArray();
                new CokRecalc(ds) { FaithfulSpecialBonus = true, FaithfulThiefRaceRows = true, ThiefResidue = residue }
                    .ThiefSkills(program, n.Items);
                if (n.Record.AsSpan(0xDB, 8).SequenceEqual(program.AsSpan(0xDB, 8)))
                    program.AsSpan(0xDB, 8).CopyTo(e.Record.AsSpan(0xDB));
            }
        var differ = Derived.Where(d => !n.Record.AsSpan(d.Offset, d.Length).SequenceEqual(e.Record.AsSpan(d.Offset, d.Length)))
            .Select(d => d.Name).ToList();
        if (differ.Count > 0)
            warn("derived", $"{string.Join(", ", differ)} differ from the game's load recalculation (it rebuilds them on load)");
    }
}
