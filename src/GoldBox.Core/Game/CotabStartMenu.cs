using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Curse's start-menu entries in the program's order (DS:0553 + 42·i: a string[40], then the enabled byte).</summary>
public enum CotabMenuEntry
{
    Create, Drop, Modify, Train, HumanChange, View, Add, Remove, Load, Save, Begin, Exit,
}

/// <summary>
/// Curse of the Azure Bonds' start menu (DOS v1.3 <c>tpov_00a7:01cc</c>, OVR 0x201B3; docs/re/cotab-start-menu.md):
/// the program's first screen after the title and again after every area loop, and the training hall's menu (PROGRAM 0,
/// with $7EA8 set). PoR's party menu 0x19AE0 with a twelfth entry (H, the human's class change) and other rules for
/// Begin, Load, Exit and Remove. The routine's decisions are here; its entries' screens are the host's.
/// </summary>
public static class CotabStartMenu
{
    public const int Count = 12;

    /// <summary>The hotkeys of the menu routine's line DS:052A: the twelve entries' letters and J (the program's line
    /// spaces them; the routine returns only these, a hidden entry's too).</summary>
    public const string Hotkeys = "CDMTHVARLSBEJ";

    /// <summary>$7EA8 (area 0x550 of $7C00): the training hall's flag the hall's script sets; Train and H are offered with
    /// it, and Begin clears it.</summary>
    public const ushort HallCell = 0x7EA8;

    /// <summary>$4CFD (area 0x3FA of $4B00): 255 after the end game (PROGRAM 8); Begin is refused while it is not 0,
    /// unless the demo runs.</summary>
    public const ushort EndGameCell = 0x4CFD;

    /// <summary>$4BF2 (area 0x1E4 of $4B00): the script id; 0 before a new game's first area.</summary>
    public const ushort ScriptCell = 0x4BF2;

    /// <summary>
    /// The enabled bytes as the routine sets them on each redraw (OVR 0x201D5–0x20279). Without a current member: Drop,
    /// Modify, Train, H, View, Remove, Save and Begin off, Load on. With one: Drop, Modify, View, Remove, Save, Begin on,
    /// Load off; Train on when <paramref name="hallOrDebug"/> ($7EA8 ≠ 0 or the debug flag DS:75A1), else as it was
    /// (never cleared in that branch); H on when <paramref name="hallOrDebug"/> and <see cref="HumanChangeOffered"/>,
    /// else off. Create, Add and Exit keep their bytes (<paramref name="previous"/>'s; the image's 1 in v1.3), never written.
    /// </summary>
    public static bool[] Enabled(EclCharacter? current, bool hallOrDebug, bool[]? previous = null)
    {
        var e = new bool[Count];
        foreach (var keep in (CotabMenuEntry[])[CotabMenuEntry.Create, CotabMenuEntry.Add, CotabMenuEntry.Exit])
            e[(int)keep] = previous?[(int)keep] ?? true;
        if (current is null)
        {
            e[(int)CotabMenuEntry.Load] = true;
            return e;
        }
        e[(int)CotabMenuEntry.Drop] = e[(int)CotabMenuEntry.Modify] = e[(int)CotabMenuEntry.View] = true;
        e[(int)CotabMenuEntry.Remove] = e[(int)CotabMenuEntry.Save] = e[(int)CotabMenuEntry.Begin] = true;
        e[(int)CotabMenuEntry.Train] = hallOrDebug || (previous?[(int)CotabMenuEntry.Train] ?? false);
        e[(int)CotabMenuEntry.HumanChange] = hallOrDebug && HumanChangeOffered(current);
        return e;
    }

    /// <summary>
    /// H's test: <c>tpov_00fe:13b2</c> (race byte 0x74 = 7, human) and <c>tpov_00fe:12aa</c> = 0x11: no class level byte
    /// 0x111..0x117 above 0 (the first non-zero one, or the byte after the seven, read as a signed byte, decides).
    /// </summary>
    public static bool HumanChangeOffered(EclCharacter c)
    {
        if (c.Record[0x74] != 7)
            return false;
        int k = 0;
        while (k < 7 && c.Record[0x111 + k] == 0)
            k++;
        return (sbyte)c.Record[0x111 + k] < 1;
    }

    /// <summary>
    /// Begin's test (OVR 0x2056A–0x20582): a party and $4CFD = 0, or the demo flag DS:4FD5. Then (the host's) DS:4FD3
    /// back to its value at the menu's entry, a redraw, $7EA8 = 0 and the routine returns.
    /// </summary>
    public static bool BeginAllowed(int partyCount, ushort endGame, bool demo) => (partyCount > 0 && endGame == 0) || demo;

    /// <summary>Any key that is not extended clears DS:5D0B (saved since) unless it is E or S (the set CS:015D = {E, S},
    /// OVR 0x2042B); extended keys leave it.</summary>
    public static bool ClearsSaved(char key) => key is not ('E' or 'S');

    /// <summary>
    /// Exit (OVR 0x20618): "Quit to DOS" yes/no; on yes with a party and DS:5D0B = 0 a second question (the game not
    /// saved: quit anyway?), whose No runs the save writer and leaves the menu up, whose Yes quits. Returns what follows.
    /// </summary>
    public static CotabExit Exit(bool quit, int partyCount, bool saved, bool? quitUnsaved)
    {
        if (!quit)
            return CotabExit.Stay;
        if (partyCount == 0 || saved)
            return CotabExit.Quit;
        return quitUnsaved == true ? CotabExit.Quit : CotabExit.SaveAndStay;
    }

    /// <summary>Exit's second question is asked (a party and nothing saved since the last other key).</summary>
    public static bool AsksQuitUnsaved(int partyCount, bool saved) => partyCount > 0 && !saved;

    /// <summary>Remove (OVR 0x20523): an NPC (record 0xF7 ≥ 0x80) goes through Drop instead; a player character is written
    /// to the roster (<c>tpov_00a1:0dfc</c> with no stem) and taken out (<c>tpov_00a7:3a25(1, 0)</c>).</summary>
    public static bool RemoveDrops(EclCharacter c) => c.Record[0xF7] >= 0x80;

    /// <summary>
    /// Add's join test (<c>tpov_00a7:3648</c>, OVR 0x2373F–0x2391E) for a loaded character <paramref name="c"/>. The party
    /// is walked, counting player characters (0xF7 &lt; 0x80), 0x10D characters and noting whether a member has
    /// (0x11B + 1) mod 3 = 0 or 0x10C above 0 (the last such member's name is kept), until a member with the same name and
    /// icon byte 0x126 (already in: no join). Without a match it joins: a player character while fewer than 6 were
    /// counted, an NPC while $7F3E (<paramref name="partySize"/>) &lt; 8; and only when (0x10C = 0 or no (0x11B + 1) mod 3
    /// = 0 member), (0x10D = 0 or fewer than 3 such), ((0x11B + 1) mod 3 ≠ 0 or no 0x10C member). Otherwise the refusal
    /// message is picked in that order (signed tests ≥ 1); none for a full party or a match. Returns whether it joins,
    /// the message, the 0x10C member's name (for <see cref="AddRefusal.Conflict"/>) and the player characters counted
    /// (the loop goes on while fewer than 6 and $7F3E &lt; 8). The three bytes (cotab-start-menu.md, Add): 0x10C the
    /// paladin level, 0x10D the ranger level, 0x11B the alignment ((0x11B + 1) mod 3 = 0: an evil one, 2, 5, 8).
    /// </summary>
    public static (bool Joins, AddRefusal? Refusal, string? ConflictName, int PlayerCharacters) AddTest(EclParty party,
        EclCharacter c, int partySize)
    {
        int pcs = 0, tens = 0;
        bool third = false, twelve = false, matched = false;
        string? twelveName = null;
        foreach (var m in party.Members)
        {
            if (m.Name == c.Name && m.Record[0x126] == c.Record[0x126])
            {
                matched = true;
                break;
            }
            if (m.Record[0xF7] < 0x80)
                pcs++;
            if ((sbyte)m.Record[0x10D] > 0)
                tens++;
            if (((sbyte)m.Record[0x11B] + 1) % 3 == 0)
                third = true;
            if ((sbyte)m.Record[0x10C] > 0)
            {
                twelve = true;
                twelveName = m.Name;
            }
        }
        if (!matched)
        {
            bool size = c.Record[0xF7] < 0x80 ? pcs < 6 : partySize < 8;
            if (size && (c.Record[0x10C] == 0 || !third) && (c.Record[0x10D] == 0 || tens < 3)
                && (((sbyte)c.Record[0x11B] + 1) % 3 != 0 || !twelve))
                return (true, null, null, c.Record[0xF7] < 0x80 ? pcs + 1 : pcs);
        }
        AddRefusal? why = (sbyte)c.Record[0x10C] >= 1 && third ? AddRefusal.SecondOfKind
            : (sbyte)c.Record[0x10D] >= 1 && tens >= 3 ? AddRefusal.TooMany
            : ((sbyte)c.Record[0x11B] + 1) % 3 == 0 && twelve ? AddRefusal.Conflict
            : null;
        return (false, why, why == AddRefusal.Conflict ? twelveName : null, pcs);
    }
}

/// <summary>What Exit leads to (<see cref="CotabStartMenu.Exit"/>).</summary>
public enum CotabExit { Stay, Quit, SaveAndStay }

/// <summary>Why Add did not take a character (<see cref="CotabStartMenu.AddTest"/>).</summary>
public enum AddRefusal { SecondOfKind, TooMany, Conflict }
