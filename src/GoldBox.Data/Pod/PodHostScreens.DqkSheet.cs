using GoldBox.Core.Ecl;
using GoldBox.Core.Game;
using GoldBox.Core.Shell;
using GoldBox.Data.Cok;
using GoldBox.Data.Cotab;

namespace GoldBox.Data.Pod;

/// <summary>
/// The Dark Queen's View, Items and character page: Pools' screens without Pools' program, on her record
/// (<see cref="PodRecordView"/>) and her module's words (0x5CBB0 draws the page, 0x5D6BC its menu).
/// </summary>
public static partial class PodHostScreens
{
    /// <summary>The hooks Pools takes from its program (<see cref="AttachItems"/>), for a Dark Queen module.</summary>
    public static void AttachDqk(PodHooks hooks, IReadOnlyList<string>? spellNames)
    {
        SpellNames = spellNames;
        hooks.View ??= g => View(g, null);
        hooks.Cast ??= Cast;
        hooks.FightView ??= (g, c) => FightView(g, null, c);
        hooks.FightUse ??= (g, c) => FightItems(g, null, c);
    }

    /// <summary>Pools' name tables on the character page, and the module's keys for the same words.</summary>
    private static readonly (int Table, int Width, string Key)[] DqkSheetNames =
    [
        (PodSheet.ClassNames, 27, CotabTextCatalog.ClassKey), (PodSheet.RaceNames, 9, CotabTextCatalog.RaceKey),
        (PodSheet.AlignmentNames, 17, CotabTextCatalog.AlignmentKey), (PodSheet.GenderNames, 7, CotabTextCatalog.GenderKey),
        (PodSheet.CoinNames, 11, DqkCoinKey), (PodSheet.StatusNames, 13, CotabTextCatalog.StatusKey),
    ];

    private const string DqkCoinKey = "Coin";
    private static readonly string[] DqkCoins = ["Steel", "Gems", "Jewelry"];

    private static string DqkSheetName(PodGame g, int at)
    {
        var (table, width, key) = DqkSheetNames.Where(t => t.Table <= at).MaxBy(t => t.Table);
        int k = (at - table) / width;
        return key == DqkCoinKey ? DqkCoins[k] : Text(g, key + k, "");
    }

    /// <summary>Her class line (0x5CBB0): a cleric's deity before the class, a mage's robe before "Mage", a knight's order after.</summary>
    private static ShellSheet DqkSheet(PodGame g, EclCharacter c, ShellSheet s)
    {
        string cls = s.Class;
        if (c[CreatureField.Levels] != 0 && c[CreatureField.Deity] is var d and not 0)
            cls = $"{Text(g, CokTextCatalog.DeityKey + d, "")} {cls}".TrimStart();
        if (c[CreatureField.Levels + 5] != 0 && Text(g, CokTextCatalog.RobeKey + c[CreatureField.Robe], "") is { Length: > 0 } robe)
            cls = cls.IndexOf("Mage", StringComparison.Ordinal) is >= 0 and var at ? cls.Insert(at, robe + " ") : $"{cls} {robe}";
        if (c[CreatureField.Levels + 1] != 0)
            cls += Text(g, CokTextCatalog.OrderKey + c[CreatureField.KnightOrder], "");
        return s with { Class = cls, Npc = c[CreatureField.Npc] > 0x7F };
    }
}
