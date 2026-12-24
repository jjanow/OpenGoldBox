using System.Globalization;

namespace GoldBox.Characters;

/// <summary>
/// The character editor (docs/character-format.md section 10; GBC's character editor and Save Game Editor, GBC.txt sections 6
/// and 9): field edits on a library character, each kept inside what the character's record can hold (<see
/// cref="EditLimits"/>), not inside the rules. Every change marks the character <see cref="CharacterDocument.Edited"/>
/// (the rules check then warns) and is listed for the history note. No original program has an editor.
/// <para>
/// An edit is <c>FIELD=VALUE</c>: <c>str int wis dex con cha strExc age xp hp hpMax hpRolled</c>, <c>level.CLASS</c>
/// (a class the character has), <c>money.KIND</c>, <c>status</c>, <c>spell+=ID</c> / <c>spell-=ID</c> (known),
/// <c>spells=all</c> / <c>spells=none</c> (every id of the table known / none), <c>memorized=none</c>,
/// <c>item-=N</c> (1-based), <c>item.N.FIELD</c> with FIELD <c>plus saveBonus count value weight readied identified
/// cursed</c>, <c>effect-=N</c>, <c>effect.N.minutes</c> / <c>effect.N.param</c>, <c>effects=none</c>,
/// <c>drain=none</c>; a Champions of Krynn character also <c>order</c>, <c>deity</c> and <c>robe</c> (a term of
/// <see cref="CharacterTerms"/>, or <c>none</c>).
/// </para>
/// </summary>
public static class CharacterEditor
{
    /// <summary>One edit's outcome: the field and its old and new values (as text), for the history and the preview.</summary>
    public sealed record Change(string Field, string Before, string After)
    {
        public override string ToString() => $"{Field}: {Before} -> {After}";
    }

    /// <summary>Applies <paramref name="edits"/> in order. Throws <see cref="ArgumentException"/> on an unknown field
    /// or a value outside the record's range; nothing is applied then.</summary>
    public static (CharacterDocument Character, List<Change> Changes) Apply(CharacterDocument c, IEnumerable<string> edits)
    {
        var changes = new List<Change>();
        foreach (var e in edits)
            c = ApplyOne(c, e, changes);
        if (changes.Count > 0)
            c = c with { Edited = true };
        return (c, changes);
    }

    /// <summary>The limits of the character's record (by its native format; PoR's when built here).</summary>
    public static EditLimits LimitsOf(CharacterDocument c) =>
        c.Native?.Format switch
        {
            CotabCharacterCodec.FormatId or GtsfCharacterCodec.FormatId => EditLimits.Cotab, // the same record
            SotsbCharacterCodec.FormatId => EditLimits.Sotsb,
            PodCharacterCodec.FormatId => EditLimits.Pod,
            CokCharacterCodec.FormatId => EditLimits.Cok,
            DkkCharacterCodec.FormatId => EditLimits.Dkk,
            DqkCharacterCodec.FormatId => EditLimits.Dqk,
            _ => EditLimits.Por,
        };

    private static CharacterDocument ApplyOne(CharacterDocument c, string edit, List<Change> changes)
    {
        var lim = LimitsOf(c);
        string field, value;
        int eq = edit.IndexOf('=');
        if (eq <= 0)
            throw new ArgumentException($"'{edit}': an edit is FIELD=VALUE");
        bool add = edit[eq - 1] == '+', remove = edit[eq - 1] == '-';
        field = edit[..(add || remove ? eq - 1 : eq)].Trim();
        value = edit[(eq + 1)..].Trim();
        string f = field.ToLowerInvariant();

        int Num(int lo, int hi)
        {
            if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) || v < lo || v > hi)
                throw new ArgumentException($"{field}: '{value}' is not a number in {lo}..{hi}");
            return (int)v;
        }
        bool Flag() => value.ToLowerInvariant() switch
        {
            "yes" or "on" or "true" or "1" => true,
            "no" or "off" or "false" or "0" => false,
            _ => throw new ArgumentException($"{field}: '{value}' is not yes or no"),
        };
        void Note(object? before, object? after)
        {
            string b = Convert.ToString(before, CultureInfo.InvariantCulture) ?? "", a = Convert.ToString(after, CultureInfo.InvariantCulture) ?? "";
            if (b != a)
                changes.Add(new Change(field, b, a));
        }

        if (!add && !remove)
        {
            var ab = c.Abilities;
            Abilities? SetAbility(string name, int v) => name switch
            {
                "str" => ab with { Str = v, Original = ab.Original is { } o ? o with { Str = v } : null },
                "int" => ab with { Int = v, Original = ab.Original is { } o ? o with { Int = v } : null },
                "wis" => ab with { Wis = v, Original = ab.Original is { } o ? o with { Wis = v } : null },
                "dex" => ab with { Dex = v, Original = ab.Original is { } o ? o with { Dex = v } : null },
                "con" => ab with { Con = v, Original = ab.Original is { } o ? o with { Con = v } : null },
                "cha" => ab with { Cha = v, Original = ab.Original is { } o ? o with { Cha = v } : null },
                "strexc" => ab with { StrExc = v, Original = ab.Original is { } o ? o with { StrExc = v } : null },
                _ => null,
            };
            int AbilityOf(string name) => name switch
            {
                "str" => ab.Str, "int" => ab.Int, "wis" => ab.Wis, "dex" => ab.Dex, "con" => ab.Con, "cha" => ab.Cha,
                _ => ab.StrExc,
            };
            if (f is "str" or "int" or "wis" or "dex" or "con" or "cha" or "strexc")
            {
                int v = f == "strexc" ? Num(0, 100) : Num(lim.AbilityMin, lim.AbilityMax);
                Note(AbilityOf(f), v);
                return c with { Abilities = SetAbility(f, v)! };
            }
            switch (f)
            {
                case "age":
                {
                    int v = Num(0, lim.AgeMax);
                    Note(c.Age, v);
                    return c with { Age = v };
                }
                case "xp":
                {
                    int v = Num(0, int.MaxValue);
                    Note(c.Experience, v);
                    return c with { Experience = v };
                }
                case "hp":
                {
                    int v = Num(0, lim.HpMax);
                    Note(c.HitPoints.Current, v);
                    return c with { HitPoints = c.HitPoints with { Current = v } };
                }
                case "hpmax":
                {
                    int v = Num(0, lim.HpMax);
                    Note(c.HitPoints.Max, v);
                    return c with { HitPoints = c.HitPoints with { Max = v } };
                }
                case "hprolled":
                {
                    int v = Num(0, lim.HpMax);
                    Note(c.HitPoints.Rolled, v);
                    return c with { HitPoints = c.HitPoints with { Rolled = v } };
                }
                case "status":
                {
                    string s = value.ToLowerInvariant();
                    if (!CharacterTerms.Statuses.Contains(s))
                        throw new ArgumentException($"status: '{value}' is not one of {string.Join(", ", CharacterTerms.Statuses)}");
                    Note(c.Status, s);
                    return c with { Status = s };
                }
                case "order" or "deity" or "robe":
                {
                    if (c.Native?.Format is not (CokCharacterCodec.FormatId or DkkCharacterCodec.FormatId or DqkCharacterCodec.FormatId))
                        throw new ArgumentException($"{field}: only a character of the Krynn games has one");
                    var terms = f == "order" ? CharacterTerms.KnightOrders : f == "deity" ? CharacterTerms.Deities : CharacterTerms.Robes;
                    string? v = value.ToLowerInvariant();
                    if (v == "none")
                        v = null;
                    else if (!terms.Contains(v))
                        throw new ArgumentException($"{field}: '{value}' is not one of none, {string.Join(", ", terms)}");
                    var k = c.Krynn ?? new KrynnInfo();
                    Note((f == "order" ? k.Order : f == "deity" ? k.Deity : k.Robe) ?? "none", v ?? "none");
                    k = f == "order" ? k with { Order = v } : f == "deity" ? k with { Deity = v } : k with { Robe = v };
                    return c with { Krynn = k == new KrynnInfo() ? null : k };
                }
                case "drain" when value.Equals("none", StringComparison.OrdinalIgnoreCase):
                    Note(c.Drain is { } d ? $"{d.Levels} levels" : "none", "none");
                    return c with { Drain = null };
                case "effects" when value.Equals("none", StringComparison.OrdinalIgnoreCase):
                    Note(c.Effects.Count, 0);
                    return c with { Effects = [] };
                case "memorized" when value.Equals("none", StringComparison.OrdinalIgnoreCase):
                {
                    var sp = c.Spells ?? throw new ArgumentException("the character has no spell book");
                    Note(sp.Memorized.Count + sp.Pending.Count, 0);
                    return c with { Spells = sp with { Memorized = [], Pending = [] } };
                }
                case "spells":
                {
                    var sp = c.Spells ?? throw new ArgumentException("the character has no spell book");
                    List<int> known = value.ToLowerInvariant() switch
                    {
                        "all" => [.. Enumerable.Range(1, lim.SpellCount)],
                        "none" => [],
                        _ => throw new ArgumentException("spells: all or none (spell+=ID / spell-=ID for one)"),
                    };
                    Note(sp.Known.Count, known.Count);
                    return c with { Spells = sp with { Known = known } };
                }
            }
            if (f.StartsWith("level.", StringComparison.Ordinal))
            {
                string cls = f[6..];
                int i = c.Classes.FindIndex(x => x.Class == cls);
                if (i < 0)
                    throw new ArgumentException($"{field}: the character has no {cls} class ({string.Join(", ", c.Classes.Select(x => x.Class))})");
                int v = Num(0, lim.LevelMax);
                Note(c.Classes[i].Level, v);
                var classes = c.Classes.ToList();
                classes[i] = classes[i] with { Level = v };
                return c with { Classes = classes };
            }
            if (f.StartsWith("money.", StringComparison.Ordinal))
            {
                string kind = f[6..];
                if (!c.Money.ContainsKey(kind) && !lim.MoneyKinds.Contains(kind))
                    throw new ArgumentException($"{field}: no money kind {kind} in this game");
                int v = Num(0, lim.MoneyMax);
                Note(c.Money.GetValueOrDefault(kind), v);
                var money = new SortedDictionary<string, int>(c.Money) { [kind] = v };
                return c with { Money = money };
            }
            if (f.StartsWith("item.", StringComparison.Ordinal))
                return EditItem(c, field, f, Num, Flag, Note);
            if (f.StartsWith("effect.", StringComparison.Ordinal))
            {
                var parts = f.Split('.');
                int n = Index(parts.ElementAtOrDefault(1), c.Effects.Count, field);
                var e = c.Effects[n];
                var list = c.Effects.ToList();
                switch (parts.ElementAtOrDefault(2))
                {
                    case "minutes":
                    {
                        int v = Num(0, 65535);
                        Note(e.Minutes, v);
                        list[n] = e with { Minutes = v };
                        break;
                    }
                    case "param":
                    {
                        int v = Num(0, 255);
                        Note(e.Param, v);
                        list[n] = e with { Param = v };
                        break;
                    }
                    default:
                        throw new ArgumentException($"{field}: an effect's fields are minutes and param");
                }
                return c with { Effects = list };
            }
            throw new ArgumentException($"unknown field '{field}'");
        }

        switch (f)
        {
            case "spell":
            {
                var sp = c.Spells ?? throw new ArgumentException("the character has no spell book");
                int id = Num(1, lim.SpellCount);
                var known = sp.Known.ToList();
                if (add && !known.Contains(id))
                {
                    known.Add(id);
                    known.Sort();
                    changes.Add(new Change($"spell {id}", "not known", "known"));
                }
                else if (remove && known.Remove(id))
                    changes.Add(new Change($"spell {id}", "known", "not known"));
                return c with { Spells = sp with { Known = known } };
            }
            case "item" when remove:
            {
                int n = Index(value, c.Items.Count, field);
                changes.Add(new Change($"item {n + 1}", $"type {c.Items[n].Type}", "removed"));
                return c with { Items = WithoutItem(c.Items, n) };
            }
            case "effect" when remove:
            {
                int n = Index(value, c.Effects.Count, field);
                changes.Add(new Change($"effect {n + 1}", $"id {c.Effects[n].Id}", "removed"));
                var list = c.Effects.ToList();
                list.RemoveAt(n);
                return c with { Effects = list };
            }
        }
        throw new ArgumentException($"'{edit}': += / -= work on spell, item (-=) and effect (-=)");
    }

    private static int Index(string? text, int count, string field)
    {
        if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < 1 || n > count)
            throw new ArgumentException($"{field}: '{text}' is not 1..{count}");
        return n - 1;
    }

    /// <summary>A Silver Blades scroll bundle: as many of the items after it as its count are its contents
    /// (<see cref="GoldBox.Data.Module.Sotsb.SotsbSaveGame.ContainerType"/>).</summary>
    private static bool IsBundle(CharacterItem it) =>
        it.Table == SotsbCharacterCodec.TableId && it.Type == GoldBox.Data.Module.Sotsb.SotsbSaveGame.ContainerType;

    /// <summary>The list without item <paramref name="n"/>. A bundle goes with its scrolls; a scroll out of a bundle lowers the bundle's
    /// count, and the last one takes the empty bundle with it: else the game would take the next items for its contents.</summary>
    private static List<CharacterItem> WithoutItem(IReadOnlyList<CharacterItem> items, int n)
    {
        var list = items.ToList();
        for (int i = 0; i <= n; i++)
        {
            if (!IsBundle(list[i]))
                continue;
            int last = Math.Min(i + list[i].Count, list.Count - 1);
            if (i == n || n <= last && last == i + 1)
            {
                list.RemoveRange(i, last - i + 1);
                return list;
            }
            if (n <= last)
            {
                list[i] = list[i] with { Count = last - i - 1 };
                break;
            }
            i = last;
        }
        list.RemoveAt(n);
        return list;
    }

    private static CharacterDocument EditItem(CharacterDocument c, string field, string f, Func<int, int, int> num,
        Func<bool> flag, Action<object?, object?> note)
    {
        var parts = f.Split('.');
        int n = Index(parts.ElementAtOrDefault(1), c.Items.Count, field);
        var it = c.Items[n];
        CharacterItem changed;
        switch (parts.ElementAtOrDefault(2))
        {
            case "plus":
            {
                int v = num(-128, 127);
                note(it.Plus, v);
                changed = it with { Plus = v };
                break;
            }
            case "savebonus":
            {
                int v = num(-128, 127);
                note(it.SaveBonus, v);
                changed = it with { SaveBonus = v };
                break;
            }
            case "count":
            {
                if (IsBundle(it))
                    throw new ArgumentException($"{field}: a scroll bundle's count is the number of scrolls that follow it; remove those instead");
                int v = num(0, 255);
                note(it.Count, v);
                changed = it with { Count = v };
                break;
            }
            case "value":
            {
                int v = num(0, 65535);
                note(it.Value, v);
                changed = it with { Value = v };
                break;
            }
            case "weight":
            {
                int v = num(0, 65535);
                note(it.Weight, v);
                changed = it with { Weight = v };
                break;
            }
            case "readied":
            {
                bool v = flag();
                note(it.Readied ? "yes" : "no", v ? "yes" : "no");
                changed = it with { Readied = v };
                break;
            }
            case "identified":
            {
                bool v = flag();
                note(ItemIdentification.Identified(it) ? "yes" : "no", v ? "yes" : "no");
                // identified clears the hide mask; "no" keeps the item's own mask, or gives the one the item
                // generator gives its type (UnidentifiedMask)
                changed = it with { HiddenMask = ItemIdentification.WithIdentified(it, v) };
                break;
            }
            case "cursed":
            {
                bool v = flag();
                note(it.Cursed ? "yes" : "no", v ? "yes" : "no");
                changed = it with { Cursed = v };
                break;
            }
            default:
                throw new ArgumentException($"{field}: an item's fields are plus, saveBonus, count, value, weight, readied, identified, cursed");
        }
        var list = c.Items.ToList();
        list[n] = changed;
        return c with { Items = list };
    }
}

/// <summary>
/// What a game's character record can hold, which bounds the editor (not the rules: the rules check reports those).
/// Abilities stop at 25, the end of the program's ability tables (the Constitution hit-point table DS:408E and the
/// others are indexed by the ability up to 25); levels at 40, GBC's own top (its Levels.txt), below the signed byte the
/// record holds. Hit points have no bound here (wide HP, docs/re/wide-hp.md section 3 point 9): the engine keeps any
/// value; exporting to a one-byte DOS format writes 255 and reports it (<see cref="CharacterExport.HpCuts"/>).
/// </summary>
public sealed record EditLimits(int AbilityMin, int AbilityMax, int LevelMax, int HpMax, int AgeMax, int MoneyMax,
    IReadOnlyList<string> MoneyKinds, int SpellCount)
{
    private static readonly IReadOnlyList<string> PorMoney = [.. CharacterTerms.Money.Take(7)];

    public static readonly EditLimits Por = new(1, 25, 40, int.MaxValue, 65535, 65535, PorMoney, PorCharacterCodec.SpellCount);
    public static readonly EditLimits Cotab = new(1, 25, 40, int.MaxValue, 65535, 65535, PorMoney, CotabCharacterCodec.SpellCount);
    public static readonly EditLimits Sotsb = new(1, 25, 40, int.MaxValue, 65535, 65535, PorMoney, SotsbCharacterCodec.SpellCount);
    public static readonly EditLimits Pod = new(1, 25, 40, int.MaxValue, 65535, 65535, PodCharacterCodec.MoneyKinds, PodCharacterCodec.SpellCount);
    public static readonly EditLimits Cok = new(1, 25, 40, int.MaxValue, 65535, 65535, CokCharacterCodec.MoneyKinds, CokCharacterCodec.SpellCount);
    public static readonly EditLimits Dkk = new(1, 25, 40, int.MaxValue, 65535, 65535, DkkCharacterCodec.MoneyKinds, DkkCharacterCodec.SpellCount);
    public static readonly EditLimits Dqk = new(1, 25, 40, int.MaxValue, 65535, 65535, DkkCharacterCodec.MoneyKinds, DqkCharacterCodec.SpellIds);
}

/// <summary>What "not identified" means for an item the editor marks so.</summary>
public static class ItemIdentification
{
    /// <summary>
    /// The bits of the hide byte (+0x35) that hide name words: Champions of Krynn keeps a mage scroll's robe in the bits
    /// above them (0x10 red, 0x20 white), and its Identify clears the low three only (AND 0xF8); the other games' whole byte.
    /// </summary>
    public static int MaskBits(CharacterItem item) => Krynn(item) ? 7 : 0xFF;

    /// <summary>Champions' or Death Knights' item (its Identify <c>tpov_0092</c> has the same AND 0xF8).</summary>
    private static bool Krynn(CharacterItem item) => item.Table is CokCharacterCodec.TableId or DkkCharacterCodec.TableId;

    public static bool Identified(CharacterItem item) => (item.HiddenMask & MaskBits(item)) == 0;

    /// <summary>The hide byte with the item identified, or not: then its own mask, else the one the game's item generator
    /// gives its type.</summary>
    public static int WithIdentified(CharacterItem item, bool identified)
    {
        int bits = MaskBits(item), kept = item.HiddenMask & ~bits, mask = item.HiddenMask & bits;
        return identified ? kept : mask != 0 ? item.HiddenMask
            : kept | (Krynn(item) ? CokUnidentifiedMask(item.Type) : UnidentifiedMask(item.Type));
    }

    /// <summary>Champions of Krynn's own (<c>CokTreasureMaker</c>): 6, but 4 for the armours 0x1F..0x24 and the scrolls
    /// 0x27 and 0x28.</summary>
    public static int CokUnidentifiedMask(int type) => type is >= 0x1F and <= 0x24 or 0x27 or 0x28 ? 4 : 6;

    /// <summary>
    /// The hide mask PoR's per-type item generator (GAME.OVR 0x25C99; docs/re/item-format.md "Per-type generator") gives
    /// a new item of <paramref name="type"/>: 6 (the words at 0x2F and 0x30 hidden, the type word at 0x31 shown), but 4
    /// for the armours 50-58, whose plus word is at 0x2F (0x25DD3, 0x25E0A, 0x25E45). Curse's generator holds the same
    /// code byte for byte (GAME.OVR 0x2CCF1, 0x2CDDA, 0x2CE11, 0x2CE4C). These are the generators' only stores of a
    /// non-zero mask (by search of both programs); Identify and a read scroll clear it.
    /// </summary>
    public static int UnidentifiedMask(int type) => type is >= 50 and <= 58 ? 4 : 6;
}
