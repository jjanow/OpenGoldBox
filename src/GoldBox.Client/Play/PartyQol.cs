using System.Globalization;
using GoldBox.Core.Ecl;
using GoldBox.Core.Game;

namespace GoldBox.Client.Play;

/// <summary>
/// The item options and the Gold Box Companion's item cheats in play (docs/party-tools.md): the settings they read
/// (<see cref="Settings"/>, set once by the Client; null = every option off, as in the tests that do not set it), the
/// item details page and the party watch that auto-identifies, tops up ammunition and turns Quick off after a fight.
/// </summary>
public static class PartyQol
{
    /// <summary>The Client's settings (read live, so an OPTIONS change applies at once); null = all off.</summary>
    public static ClientSettings? Settings { get; set; }

    public static bool SortItems => Settings?.SortItems == true;

    /// <summary>The training option (<see cref="ClientSettings.KeepTrainingExperience"/>), for every game's hall.</summary>
    public static bool KeepTrainingExperience => Settings?.KeepTrainingExperience == true;

    /// <summary>The Items page's answer for the details page (not an entry of the program's menu).</summary>
    public const int DetailsAction = -20;

    /// <summary>The column of the DETAILS mark on the Items page's heading row 3 (a click there opens the page).</summary>
    public const int DetailsColumn = 31;
    public const string DetailsWord = "DETAILS";

    // ---- Item details page ------------------------------------------------------------------------------------------

    /// <summary>
    /// The details of <paramref name="item"/> (ours; GBC shows the same numbers in its editor): every field of the
    /// 63-byte record (docs/re/item-format.md) and its type's ITEMS entry, read-only. The numbers are the record's, so
    /// an unidentified item's plus shows too (the page says the item is not identified).
    /// </summary>
    public static List<string> DetailLines(byte[] item, BaseItemTable? types)
    {
        string N(int v) => v.ToString(CultureInfo.InvariantCulture);
        string S(int v) => (v >= 0 ? "+" : "") + N(v);
        int type = item[0x2E];
        var lines = new List<string>
        {
            $"TYPE {N(type)}  NAME WORDS {N(item[0x2F])} {N(item[0x30])} {N(item[0x31])}",
            $"PLUS {S((sbyte)item[0x32])}  SAVE BONUS {S((sbyte)item[0x33])}",
            $"READIED {(item[0x34] != 0 ? "YES" : "NO")}  CURSED {(item[0x36] != 0 ? "YES" : "NO")}",
            item[0x35] == 0 ? "IDENTIFIED" : $"NOT IDENTIFIED (HIDE MASK {N(item[0x35])})",
            $"WEIGHT {N(item[0x37] | item[0x38] << 8)}  COUNT {N(item[0x39])}  VALUE {N(item[0x3A] | item[0x3B] << 8)}",
            $"PROPS {N(item[0x3C])} {N(item[0x3D])} {N(item[0x3E])}  {PropsMeaning(item, types)}",
        };
        if (types is null)
            return lines;
        int B(int field) => types[type, field];
        lines.Add("");
        lines.Add($"ITEMS ENTRY {N(type)}:");
        lines.Add($"SLOT {N(B(BaseItemTable.Slot))}  HANDS {N(B(1))}  AC CODE {N(B(6))}");
        lines.Add($"DAMAGE L {N(B(2))}D{N(B(3))}{S((sbyte)B(4))}  S/M {N(B(9))}D{N(B(10))}{S((sbyte)B(11))}");
        lines.Add($"RATE {N(B(BaseItemTable.RateOfFire))}/2  RANGE {N(B(BaseItemTable.Range))}");
        lines.Add($"CLASS MASK {N(B(13))}  FLAGS {N(B(BaseItemTable.Flags))}");
        lines.Add($"BYTES 7, 8, 15: {N(B(7))} {N(B(8))} {N(B(15))}");
        return lines;
    }

    /// <summary>What props 0x3C–0x3E mean by the program's rules (item-format.md "props").</summary>
    private static string PropsMeaning(byte[] item, BaseItemTable? types)
    {
        if (types is not null && FightSpells.IsScroll(types, item))
            return "(SCROLL SPELLS)";
        if (item[0x3E] >= 0x80)
            return $"(WORN, HANDLER {item[0x3E].ToString(CultureInfo.InvariantCulture)})";
        if (item[0x3D] > 0)
            return item[0x3C] == 0 ? "(USE: UNLIMITED)" : $"(USE: {item[0x3C].ToString(CultureInfo.InvariantCulture)} CHARGES)";
        return "";
    }

    /// <summary>The details page as a character page (the Items page's frame: braid rows 0, 2, 23; the name on row 1).</summary>
    public static CombatPage DetailsPage(EclCharacter c, byte[] item, string name, BaseItemTable? types)
    {
        var lines = DetailLines(item, types);
        var page = new CombatPage
        {
            FrameRows = [0, 2, 23],
            Rows = [.. lines.Select(l => l.Length > 37 ? l[..37] : l)],
            RowCol = 1,
            FirstRow = 4,
            LastRow = 22,
            ShowSelection = false,
        };
        page.Texts.Add((1, 1, name.Length > 37 ? name[..37] : name, 15));
        page.Texts.Add((1, 3, "ITEM DETAILS (THE RECORD'S NUMBERS)", 10));
        return page;
    }

    /// <summary>Shows the details of <paramref name="item"/> and waits for Exit (the Items page then comes back).</summary>
    public static void ShowDetails(TradeContext t, EclCharacter c, byte[] item)
    {
        var page = DetailsPage(c, item, t.ItemName(item), t.ItemTypes);
        string exit = t.CombatTexts[CombatMsg.ViewExit].Trim();
        t.Dialog.Ask(new CharacterPageRequest(page, [exit.Length > 0 ? exit : "EXIT"], null, 0) { Details = true });
    }

    /// <summary>The Items page's sort (option SORT ITEMS): <see cref="PartyTools.SortItems"/>.</summary>
    public static void SortIfOn(TradeContext t, EclCharacter c)
    {
        if (SortItems && t.ItemTypes is { } types)
            PartyTools.SortItems(c, types);
    }
}

/// <summary>
/// Watches the party between the game's steps (the UI thread, while the logic is parked) for the item cheats: a
/// member's pack whose item count changed since the last tick is identified (AUTO-IDENTIFY), ammunition is topped up outside fights
/// (AUTO-AMMO), and when a fight ends Quick is turned off (QUICK OFF AFTER FIGHTS). Every option off: nothing is read
/// or written.
/// </summary>
public sealed class PartyWatch
{
    private readonly Dictionary<EclCharacter, int> _counts = new(ReferenceEqualityComparer.Instance);
    private bool _wasInCombat;

    /// <summary>What the last tick changed (tests and the log).</summary>
    public int Identified { get; private set; }
    public int ToppedUp { get; private set; }
    public int QuickCleared { get; private set; }

    /// <param name="recalculate">Curse's record recalculation (<c>tpov_00ed:0c20</c>) or SotSB's (<c>tpov_0151:2141</c>)
    /// after an ammunition top-up; null = PoR's weight word as START 0x1758 rebuilds it.</param>
    public void Tick(EclParty? party, bool inCombat, ClientSettings? s, Action<EclCharacter>? recalculate = null)
    {
        Identified = ToppedUp = QuickCleared = 0;
        if (s is null || party is null)
        {
            _wasInCombat = inCombat;
            return;
        }
        if (_wasInCombat && !inCombat && s.QuickOffAfterFight)
            QuickCleared = PartyTools.QuickOff(party.Members);
        _wasInCombat = inCombat;
        if (s.AutoIdentify)
        {
            foreach (var c in party.Members)
            {
                bool seen = _counts.TryGetValue(c, out int before);
                _counts[c] = c.Items.Count;
                if (seen && before != c.Items.Count)
                    Identified += PartyTools.IdentifyAll(c);
            }
        }
        else
            _counts.Clear();
        if (s.AutoAmmoAmount > 0 && !inCombat)
            foreach (var c in party.Members)
                if (PartyTools.TopUpAmmo(c, s.AutoAmmoAmount, s.AutoAmmoMaxPlus) is var n and > 0)
                {
                    ToppedUp += n;
                    if (recalculate is not null)
                        recalculate(c); // Curse, SotSB: its own recalculation (the weight word and the rest)
                    else
                        Carrying.RecalculateWeight(c); // the weight word 0x102, as START 0x1758 would rebuild it
                }
    }
}
