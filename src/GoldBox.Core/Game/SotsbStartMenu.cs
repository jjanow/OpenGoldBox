using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>The thirteen entries of SotSB's start menu (DS:06C0 + 42·i, their enabled bytes DS:06E9 + 42·i).</summary>
public enum SotsbMenuEntry
{
    Create, Drop, Modify, Train, HumanChange, View, Add, Remove, Load, Save, Begin, InitializeMouse, Exit,
}

/// <summary>
/// Secret of the Silver Blades' start menu <c>tpov_00ef:01a1</c> (docs/re/sotsb-start-menu.md §2): the enabled bytes
/// written on every pass, the list of the enabled entries in the list routine <c>tpov_016b:13ee</c> (window rows
/// 12..22, column 9; the word <c>PartyMsg.SotsbMenuSelect</c>), the chosen entry's first letter as the key, and the rules of the entries the
/// routine runs itself (Remove, Begin, Exit). Not Curse's <see cref="CotabStartMenu"/>: a vertical list, thirteen
/// entries (Initialize Mouse/Joystick added), Train and H on one test with no race test, no end-game test on Begin.
/// </summary>
public static class SotsbStartMenu
{
    public const int Count = 13;

    /// <summary>The list window: rows 12..0x16 (11 rows), column 9 (the routine's arguments 0x16, 0x26, 0xc, 9).</summary>
    public const int FirstRow = 12, LastRow = 0x16, Column = 9;

    /// <summary>$7C00 + 0x550 = $7EA8, the training hall's flag (the area block's word the hall's script sets).</summary>
    public const ushort HallCell = 0x7EA8;

    /// <summary>
    /// The enabled bytes as the routine writes them before each menu (OVR <c>tpov_00ef:01d0</c>–<c>:02a8</c>). Create,
    /// Add (entries 0, 6) are never written (the image's 1, or <paramref name="previous"/>); Exit is set every pass.
    /// With nobody current: Load and Initialize Mouse/Joystick on, the rest off. With a current member: Drop, Modify,
    /// View, Remove, Save, Begin on; Train and H on when $7EA8 ≠ 0 or the free-training flag DS:8DBC; Load and
    /// Initialize off. The routine's own <c>tpov_0151:07c4</c> (the party list) runs then too.
    /// </summary>
    public static bool[] Enabled(bool current, bool hallOrFreeTraining, bool[]? previous = null)
    {
        var e = new bool[Count];
        e[(int)SotsbMenuEntry.Create] = previous?[(int)SotsbMenuEntry.Create] ?? true;
        e[(int)SotsbMenuEntry.Add] = previous?[(int)SotsbMenuEntry.Add] ?? true;
        e[(int)SotsbMenuEntry.Exit] = true;
        if (!current)
        {
            e[(int)SotsbMenuEntry.Load] = true;
            e[(int)SotsbMenuEntry.InitializeMouse] = true;
            return e;
        }
        e[(int)SotsbMenuEntry.Drop] = e[(int)SotsbMenuEntry.Modify] = true;
        e[(int)SotsbMenuEntry.Train] = e[(int)SotsbMenuEntry.HumanChange] = hallOrFreeTraining;
        e[(int)SotsbMenuEntry.View] = e[(int)SotsbMenuEntry.Remove] = true;
        e[(int)SotsbMenuEntry.Save] = e[(int)SotsbMenuEntry.Begin] = true;
        return e;
    }

    /// <summary>Add is off on the Amiga above this many player characters (NPCs not counted; <c>h0:17f5c</c>).</summary>
    public const int AmigaAddLimit = 5;

    /// <summary>
    /// SotSB Amiga v1.0's gadget bytes A4 −0x4cde.. −0x4cd3 as <c>h0:17e7e</c> writes them before each wait
    /// (<c>h0:17ed4</c>–<c>17fa8</c>, read s163). Twelve gadgets, no Initialize (its entry stays off here). Create and Exit
    /// are never written (the image's 1). With a current member: Drop, Modify, View, Remove, Load, Save, Begin on; Train
    /// and H on the hall word or the free-training flag; Add on while at most <see cref="AmigaAddLimit"/> members are
    /// player characters (the count skips members with the NPC bit, <c>+0x9a</c> bit 7 = DOS's record 0xFF). With nobody:
    /// Add and Load on, the rest off. Unlike DOS, Load stays on with a party (<see cref="AmigaLoadAsks"/>).
    /// </summary>
    public static bool[] AmigaEnabled(bool current, bool hallOrFreeTraining, int playerCharacters)
    {
        var e = new bool[Count];
        e[(int)SotsbMenuEntry.Create] = e[(int)SotsbMenuEntry.Exit] = true;
        e[(int)SotsbMenuEntry.Load] = true;
        if (!current)
        {
            e[(int)SotsbMenuEntry.Add] = true;
            return e;
        }
        e[(int)SotsbMenuEntry.Drop] = e[(int)SotsbMenuEntry.Modify] = true;
        e[(int)SotsbMenuEntry.Train] = e[(int)SotsbMenuEntry.HumanChange] = hallOrFreeTraining;
        e[(int)SotsbMenuEntry.View] = e[(int)SotsbMenuEntry.Remove] = true;
        e[(int)SotsbMenuEntry.Add] = playerCharacters <= AmigaAddLimit;
        e[(int)SotsbMenuEntry.Save] = e[(int)SotsbMenuEntry.Begin] = true;
        return e;
    }

    /// <summary>
    /// The Amiga's Load (<c>h0:18172</c>) asks "Game not saved.  Load anyway?" (<c>h0:188e8</c>, the yes / no <c>h0:29404</c>)
    /// only with a current member and the saved flag A4 −0x2d93 clear; any answer but Y leaves the menu as it was.
    /// </summary>
    public static bool AmigaLoadAsks(bool current, bool saved) => current && !saved;

    /// <summary>The routine's key is the chosen entry's first letter (<c>*(entry + 1)</c>): C D M T H V A R L S B I E.</summary>
    public const string Letters = "CDMTHVARLSBIE";

    /// <summary>The key's entry, or null for a letter no entry has (the routine then runs nothing).</summary>
    public static SotsbMenuEntry? EntryOf(char key)
    {
        int i = Letters.IndexOf(char.ToUpperInvariant(key));
        return i < 0 ? null : (SotsbMenuEntry)i;
    }

    /// <summary>Every key but E and S clears the "saved" flag DS:7523 (the set CS:0132 = {E, S}).</summary>
    public static bool ClearsSaved(char key) => char.ToUpperInvariant(key) is not ('E' or 'S');

    /// <summary>
    /// SotSB Amiga v1.0's start menu <c>h0:17e7e</c> (read s163) clears its saved flag A4 −0x2d93 only after Drop
    /// (<c>h0:17ff0</c>), Modify (<c>:18002</c>), Train (<c>:1801e</c>), Human Change Class (<c>:180e2</c>), Add
    /// (<c>:18112</c>), Remove (<c>:1816a</c>) and Begin (<c>:182ae</c>); Create, View, Load, Save and Exit keep it.
    /// </summary>
    public static bool AmigaClearsSaved(SotsbMenuEntry e) => e is SotsbMenuEntry.Drop or SotsbMenuEntry.Modify
        or SotsbMenuEntry.Train or SotsbMenuEntry.HumanChange or SotsbMenuEntry.Add or SotsbMenuEntry.Remove
        or SotsbMenuEntry.Begin;

    /// <summary>
    /// B: the routine leaves its loop on B (the entry's own byte tested: only an enabled Begin is in the list) and returns
    /// only with a party or the demo flag DS:67E9; otherwise DS:A601 = 1 and the menu goes on.
    /// </summary>
    public static bool BeginReturns(int partyCount, bool demo) => partyCount > 0 || demo;

    /// <summary>
    /// E: <c>PartyMsg.QuitToDos</c> (Y / N); on Y with a party and the game not saved since (DS:7523 = 0),
    /// <c>PartyMsg.SotsbQuitUnsaved</c>: its N runs the save writer <c>tpov_00f8:2fab</c> and stays; its Y quits (root:6ef0). Curse's rule.
    /// </summary>
    public static CotabExit Exit(bool quit, int partyCount, bool saved, bool? quitUnsaved) =>
        CotabStartMenu.Exit(quit, partyCount, saved, quitUnsaved);

    /// <summary>Remove of an NPC (record 0xFF ≥ 0x80) is Drop <c>tpov_00ef:23bb</c>.</summary>
    public static bool RemoveDrops(EclCharacter c) => c.Record[0xFF] >= 0x80;

    /// <summary>
    /// After Remove: with the party empty and DS:67F6 = 0, DS:67F5 := 1 (the "members removed" flag the area loop reads,
    /// sotsb-party.md). DS:67F6: 0 while PROGRAM 0 <c>tpov_0050:3596</c> runs the menu, 1 after it, 0 at a new game
    /// (<c>tpov_00a1:09ea</c>; read s157). Returns the new DS:67F5.
    /// </summary>
    public static bool RemoveSetsEmptyFlag(int partyCountAfter, bool ds67F6) => partyCountAfter == 0 && !ds67F6;

    /// <summary>
    /// Add's join test (<c>tpov_00ef:34d7</c>, OVR <c>:3693</c>–<c>:3870</c>): Curse's rules on SotSB's record (NPC byte
    /// 0xFF, ranger level 0x115, paladin level 0x114, alignment 0x120, monster id 0x12B, the name), party count $7F3E.
    /// The walk stops at a member with the same name and monster id (already in: no join, no message).
    /// </summary>
    public static (bool Joins, AddRefusal? Refusal, string? ConflictName) AddTest(IReadOnlyList<EclCharacter> party,
        EclCharacter c, int partySize)
    {
        int pcs = 0, rangers = 0;
        bool evil = false, paladin = false, matched = false;
        string? paladinName = null;
        foreach (var m in party)
        {
            if (m.Name == c.Name && m.Record[0x12B] == c.Record[0x12B])
            {
                matched = true;
                break;
            }
            if (m.Record[0xFF] < 0x80)
                pcs++;
            if ((sbyte)m.Record[0x115] > 0)
                rangers++;
            if (((sbyte)m.Record[0x120] + 1) % 3 == 0)
                evil = true;
            if ((sbyte)m.Record[0x114] > 0)
            {
                paladin = true;
                paladinName = m.Name;
            }
        }
        if (!matched)
        {
            bool size = c.Record[0xFF] < 0x80 ? pcs < 6 : partySize < 8;
            if (size && (c.Record[0x114] == 0 || !evil) && (c.Record[0x115] == 0 || rangers < 3)
                && (((sbyte)c.Record[0x120] + 1) % 3 != 0 || !paladin))
                return (true, null, null);
        }
        AddRefusal? why = (sbyte)c.Record[0x114] >= 1 && evil ? AddRefusal.SecondOfKind
            : (sbyte)c.Record[0x115] >= 1 && rangers >= 3 ? AddRefusal.TooMany
            : ((sbyte)c.Record[0x120] + 1) % 3 == 0 && paladin ? AddRefusal.Conflict
            : null;
        return (false, why, why == AddRefusal.Conflict ? paladinName : null);
    }
}

/// <summary>
/// Add's sources (DS:8DBA, the words <c>PartyMsg.SotsbAddSources</c>): S = 1, SotSB's own roster files; C = 0, Curse's. The scan
/// <c>tpov_00f8:0016</c> (Curse's <c>tpov_00a1:008b</c>) through <c>tpov_00f8:0397</c>: the pattern (CS:038B
/// <c>*.guy</c>, CS:0390 <c>*.who</c>), the file size DS:09D4 + 2·mode (422, 439), the NPC byte's offset DS:09D0 +
/// 2·mode (0x84, 0xFF), the name's offset DS:09CE + mode (0, 0).
/// </summary>
public static class SotsbAddSources
{
    public enum Mode { Curse = 0, Secret = 1 }

    public static string Pattern(Mode m) => m == Mode.Curse ? "*.guy" : "*.who";

    public static int Size(Mode m) => m == Mode.Curse ? 422 : 439;

    /// <summary>
    /// The NPC byte the scan tests (above 0x7F: left out). The program's table holds 0x84 for Curse's files, PoR's
    /// <c>.CHA</c> offset (a byte of Curse's known-spell list), so Curse NPCs were listed: an original bug, fixed here
    /// to Curse's NPC byte 0xF7 (docs/re/original-bugs.md). <paramref name="faithful"/> gives the program's 0x84.
    /// </summary>
    public static int NpcByte(Mode m, bool faithful = false) => m == Mode.Secret ? 0xFF : faithful ? 0x84 : 0xF7;
}
