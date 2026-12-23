using GoldBox.Core.Ecl;
using GoldBox.Core.Shell;

namespace GoldBox.Client.Play;

/// <summary>
/// The rules of the engine's character page (<see cref="ShellSheet"/>, backlog step 18b merge step 9) for the games of the
/// Client's own stack: what each program's page reads of its record. PoR and Curse (<see cref="Por"/>): GAME.OVR 0x21084
/// and Curse's copy, read s18 (name colour START 0x1816, gender 0x9E, race 0x2E, age 0x30, alignment 0xA0, class 0x2F, the
/// abilities and exceptional strength 0x16, the class levels 0x96.., experience 0xAC, and after the recalculation AC 60 −
/// 0x111, HP 0x11B / 0x32, THAC0 60 − 0x110, damage 0x115 d 0x117 + 0x119, encumbrance 0x102, movement 0x11C doubled with
/// Haste 0x27 and halved with Slow 0x2A (the programs: the other way round), the readied weapon and body armour, status 0x10C); SotSB (<see cref="Sotsb"/>):
/// <c>tpov_0100:0041</c>, read s157 (its own record places and a dual-class human's class line). The names are each game's
/// tables (<see cref="ClientResources"/>). The page's layout is the shell's (<see cref="ShellSheetPage"/>); the programs'
/// own pages (CombatSheet, SotsbSheet, the Amiga's) went with the merge.
/// </summary>
public static class SheetRules
{
    private static readonly string[] Genders = ["MALE", "FEMALE"];
    private static readonly string[] Statuses =
        ["OKAY", "ANIMATED", "TEMP GONE", "RUNNING", "UNCONSCIOUS", "DYING", "DEAD", "STONED", "GONE"];
    private static readonly string[] Coins = ["CP", "SP", "EP", "GP", "PP", "GEMS", "JEWELS"];

    private static string Or(string? s, string fallback) => (s ?? fallback).ToUpperInvariant();

    /// <summary>The name colour of START 0x1816: out of play light red, hostile yellow, else cyan.</summary>
    public static byte NameColour(EclCharacter c) =>
        c[CreatureField.InPlay] == 0 ? (byte)12 : c[CreatureField.Hostile] == 1 ? (byte)14 : (byte)11;

    /// <summary>The coin kinds the money shows, top to bottom (0x21547: kind 6 down to 0, amount above 0; CoK's
    /// tpov_00a8:0667 kinds 1 up to 6: <see cref="GoldBox.Core.Game.FightItemScreens.CoinOrder"/>).</summary>
    public static List<int> MoneyKinds(EclCharacter c) =>
        [.. GoldBox.Core.Game.FightItemScreens.CoinOrder(c).Where(k => GoldBox.Core.Game.FightItemScreens.Coins(c, k) > 0)];

    /// <summary>A coin kind's name (DS:0FFA table), upper case.</summary>
    public static string CoinName(ClientResources r, int kind) =>
        Or(r.SheetCoin(kind), kind is >= 0 and < 7 ? Coins[kind] : "?");

    /// <summary>The coin's name in Trade's and Drop's amount question (the Amiga's amount label under the Amiga art).</summary>
    public static string AmountCoinName(ClientResources r, int kind) =>
        CoinName(r, kind);

    /// <summary>The coin kind of a picked coin row: read back from the row's name (0x2581C,
    /// <see cref="GoldBox.Core.Game.CoinRows.KindOf"/>); the listed kind when it reads none. CoK's parser
    /// (tpov_00b3:0b95: G 5, P 3, B 2, S then I 0 else 4, C 1, J 6) reads each of its own names back as the listed kind.</summary>
    public static int PickedCoin(ClientResources? r, int listed, EclCharacter? c = null) =>
        c is not null && GoldBox.Core.Game.KrynnRecord.IsKrynn(c) ? listed :
        GoldBox.Core.Game.CoinRows.KindOf(CoinName(r ?? new ClientResources(), listed)) is var k and >= 0 ? k : listed;

    /// <summary>The page of PoR's or Curse's record (<paramref name="weapon"/> / <paramref name="armour"/>: equipment slots 0
    /// and 2; <paramref name="spare"/>: ours, option WEAPON SETS).</summary>
    public static ShellSheet Por(ClientResources r, EclCharacter c, byte[]? weapon, byte[]? armour, Func<byte[], string> itemName,
        (string Label, byte[] Item)? spare = null, SheetNames? names = null)
    {
        Func<int, string?> race = k => names?.Race(k) ?? r.Race(k), gender = k => names?.Gender(k) ?? r.Gender(k),
            alignment = k => names?.Alignment(k) ?? r.Alignment(k), className = k => names?.ClassName(k) ?? r.ClassName(k);
        var levels = new List<string>();
        for (int k = 0; k < (c.Layout?.Count(CreatureField.Levels) ?? 8); k++)
            if ((sbyte)c[CreatureField.Levels + k] > 0)
                levels.Add(c[CreatureField.Levels + k].ToString(System.Globalization.CultureInfo.InvariantCulture));
        bool cok = GoldBox.Core.Game.KrynnRecord.IsKrynn(c);
        if (cok)
            levels = CokLevels(c);
        string cls = Or(className(c[CreatureField.Class]), "CLASS " + c[CreatureField.Class]);
        byte move = c[CreatureField.Movement];
        bool dkk = c.Layout == CreatureLayout.Dkk; // Death Knights' recalculation counts the effects in (tpov_00cf:1241)
        // Haste 0x27 doubles, Slow 0x2A halves, as they do to the movement itself (handlers 39 and 42). The programs' pages
        // have the two the wrong way round: an original bug, fixed (docs/re/original-bugs.md)
        if (!dkk && c.HasEffect(0x27))
            move = (byte)(move << 1);
        if (!dkk && c.HasEffect(0x2A))
            move = (byte)(move >> 1);
        byte st = c[CreatureField.Status];
        return new ShellSheet
        {
            Name = c.Name.ToUpperInvariant(),
            NameColour = NameColour(c),
            Npc = c[CreatureField.Npc] > 0x7F,
            Gender = Or(gender(c[CreatureField.Gender]), c[CreatureField.Gender] < 2 ? Genders[c[CreatureField.Gender]] : "?"),
            Race = Or(race(c[CreatureField.Race]), "RACE " + c[CreatureField.Race]),
            Age = c.Word(CreatureField.Age),
            Alignment = Or(alignment(c[CreatureField.Alignment]), "ALIGNMENT " + c[CreatureField.Alignment]),
            Class = cok ? CokClassLine(r, c, cls) : cls,
            Abilities = [.. Enumerable.Range(0, 6).Select(i => new ShellAbility(c[CreatureField.Abilities + i],
                i == 0 ? c[CreatureField.StrengthExceptional] : 0, cok && CokChanged(c, i)))],
            Money = [.. MoneyKinds(c).Select(k => (CoinName(r, k), (long)GoldBox.Core.Game.FightItemScreens.Coins(c, k)))],
            Levels = string.Join("/", levels),
            Experience = c.DWord(CreatureField.Experience),
            ArmourClass = 60 - c[CreatureField.Ac],
            Hp = c.Hp,
            HpMax = c.HpMax,
            Thac0 = dkk ? 60 - c[CreatureField.Thac0] : (byte)(60 - c[CreatureField.Thac0]), // Death Knights' tpov_0092:0751 writes it signed
            Damage = ShellSheetPage.DamageText(c[CreatureField.Dice], c[CreatureField.Sides], (sbyte)c[CreatureField.DamageBonus]),
            Encumbrance = c.Word(CreatureField.Encumbrance),
            Movement = move,
            Weapon = weapon is null ? null : itemName(weapon),
            Armour = armour is null ? null : itemName(armour),
            Spare = spare is { } s ? (s.Label, itemName(s.Item)) : null,
            Status = Or(r.StatusName(st), st < Statuses.Length ? Statuses[st] : st.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        };
    }

    /// <summary>CoK's class line (<c>tpov_00a8:00a3</c>): a cleric (level 0xF9) has the deity's name before the class, a
    /// mage (0xFE) the robe's before "Mage" (the first "M?g"; at the end without one), a knight (0x100) the order's after.</summary>
    private static string CokClassLine(ClientResources r, EclCharacter c, string cls)
    {
        if ((sbyte)c[CreatureField.Levels] > 0 && r.CokDeity(c[CreatureField.Deity]) is { Length: > 0 } deity)
            cls = deity.ToUpperInvariant() + " " + cls;
        if ((sbyte)c[CreatureField.Levels + 5] > 0 && r.CokRobe(c[CreatureField.Robe]) is { Length: > 0 } robe)
        {
            int at = 0;
            while (at + 2 < cls.Length && !(cls[at] == 'M' && cls[at + 2] == 'G'))
                at++;
            cls = cls.Insert(at + 2 < cls.Length ? at : cls.Length, robe.ToUpperInvariant() + " ");
        }
        if ((sbyte)c[CreatureField.Levels + 7] > 0 && c[CreatureField.KnightOrder] is >= 1 and <= 3 && r.CokOrder(c[CreatureField.KnightOrder]) is { } order)
            cls += order.ToUpperInvariant();
        return cls;
    }

    /// <summary>CoK's levels (<c>tpov_00a8:00a3</c>, the loop over the eight classes): current (0xF9 + k) + former
    /// (0x101 + k), for a class with a current level or a former one below the human's first current level
    /// (<c>tpov_00f7:0eab</c>).</summary>
    private static List<string> CokLevels(EclCharacter c)
    {
        // Death Knights (tpov_0092:006e): the levels above 0, "0" without one.
        if (ReferenceEquals(c.Layout, CreatureLayout.Dkk))
            return Enumerable.Range(0, 8).Select(k => (sbyte)c[CreatureField.Levels + k]).Where(l => l > 0)
                .Select(l => l.ToString(System.Globalization.CultureInfo.InvariantCulture)).DefaultIfEmpty("0").ToList();
        int first = 0;
        if (c[0x5A] == 6)
            first = (sbyte)c[0xF9 + (Enumerable.Range(0, 7).Where(k => c[0xF9 + k] != 0).Select(k => (int?)k).FirstOrDefault() ?? 7)];
        return [.. Enumerable.Range(0, 8)
            .Where(k => (sbyte)c[0xF9 + k] > 0 || ((sbyte)c[0x101 + k] > 0 && (sbyte)c[0x101 + k] < first))
            .Select(k => ((byte)(c[0xF9 + k] + c[0x101 + k])).ToString(System.Globalization.CultureInfo.InvariantCulture))];
    }

    /// <summary>CoK's mark before a score (<c>tpov_00a8:0b50</c>): current (0x11 + 2i) and own (0x10 + 2i) differ, for
    /// strength the exceptional ones (0x1D, 0x1C) too.</summary>
    private static bool CokChanged(EclCharacter c, int i) =>
        c[CreatureField.Abilities + i] != c[CreatureField.AbilitiesPermanent + i]
        || (i == 0 && c[CreatureField.StrengthExceptional] != c[CreatureField.StrengthExceptionalPermanent]);

    /// <summary>The page of SotSB's record (<c>tpov_0100:0041</c>'s places; <paramref name="equipment"/> the record's
    /// equipment pointers, <paramref name="gameMode"/> DS:880C for the name's colour).</summary>
    public static ShellSheet Sotsb(ClientResources r, EclCharacter c, byte gameMode, byte[]?[] equipment, Func<byte[], string> itemName)
    {
        var rec = c.Record;
        string Up(string? s) => (s ?? "?").ToUpperInvariant();
        string N(long v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
        bool human = rec[0x6B] == 6;
        int current = 0;
        if (human)
            for (int k = 0; k < 7; k++)
                if (rec[0x111 + k] != 0 || k == 6)
                {
                    current = rec[0x111 + k];
                    break;
                }
        string cls = Up(r.ClassName(rec[0x6C]));
        bool dual = false;
        if (human)
            for (int k = 0; k <= 6; k++)
                if ((sbyte)rec[0x118 + k] > 0)
                {
                    dual = true;
                    if ((sbyte)rec[0x118 + k] < (sbyte)current)
                    {
                        cls = cls + "/" + Up(r.ClassName(k));
                        break;
                    }
                }
        string levels = "";
        if (!dual)
        {
            for (int k = 0; k <= 6; k++)
                if ((sbyte)rec[0x111 + k] > 0)
                    levels = (levels.Length > 0 ? levels + "/" : "") + N((byte)(rec[0x111 + k] + rec[0x118 + k]));
        }
        else
        {
            for (int k = 0; k <= 6; k++)
                if ((sbyte)rec[0x111 + k] > 0)
                {
                    levels += N(rec[0x111 + k]);
                    break;
                }
            for (int k = 0; k <= 6; k++)
                if ((sbyte)rec[0x118 + k] < (sbyte)current && (sbyte)rec[0x118 + k] > 0)
                {
                    levels += "/" + N(rec[0x118 + k]);
                    break;
                }
        }
        var money = new List<(string, long)>();
        for (int k = 0; k <= 6; k++)
            if (c.Word(0x103 + 2 * k) is var amount and > 0)
                money.Add((Up(r.SheetCoin(k)), amount));
        return new ShellSheet
        {
            Name = c.Name.ToUpperInvariant(),
            NameColour = rec[0x1A7] == 0 ? (byte)12 : rec[0x1A8] == 1 && gameMode == 5 ? (byte)14 : (byte)11,
            Gender = Up(r.Gender(rec[0x11F])),
            Age = c.Word(0x6E),
            Alignment = Up(r.Alignment(rec[0x120])),
            Race = Up(r.Race(rec[0x6B])),
            Class = cls,
            Levels = levels,
            Experience = (uint)(c.Word(0x12C) | c.Word(0x12E) << 16),
            Abilities = [.. Enumerable.Range(0, 6).Select(k => new ShellAbility(rec[0x11 + 2 * k], k == 0 ? rec[0x1C] : 0,
                rec[0x11 + 2 * k] != rec[0x10 + 2 * k] || (k == 0 && rec[0x1D] != rec[0x1C])))],
            Money = money,
            Hp = c.Hp,
            HpMax = c.HpMax,
            ArmourClass = 0x3C - rec[0x1AB],
            Encumbrance = c.Word(0x19B),
            Thac0 = 0x3C - rec[0x1AA],
            Movement = rec[0x1B6],
            Damage = ShellSheetPage.DamageText(rec[0x1AF], rec[0x1B1], (sbyte)rec[0x1B3]),
            Weapon = equipment.Length > 0 && equipment[0] is { } w ? itemName(w) : null,
            Armour = equipment.Length > 2 && equipment[2] is { } a ? itemName(a) : null,
            Status = Up(r.StatusName(rec[0x1A6])),
        };
    }
}

/// <summary>
/// Name lookups that stand in for <see cref="ClientResources"/>' own on a sheet: CoK's race, gender, class and alignment
/// names from its program's tables (the module's texts carry none).
/// </summary>
public sealed record SheetNames(Func<int, string?> Race, Func<int, string?> Gender, Func<int, string?> ClassName,
    Func<int, string?> Alignment);
