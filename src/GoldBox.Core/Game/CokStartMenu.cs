using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>Champions of Krynn's start-menu entries in the program's order (DS:0878 + 42·i: a string[40], then the
/// enabled byte DS:08A1 + 42·i). K is the knights' order change, I the mouse and joystick setup (cok-party.md).</summary>
public enum CokMenuEntry
{
    Create, Drop, Modify, Train, K, View, Add, Remove, Load, Save, Begin, I, Exit,
}

/// <summary>
/// Champions of Krynn's start menu / party hall (DOS v1.2 <c>tpov_00a4:01b4</c>; docs/re/cok-ecl.md section 7.13):
/// Curse's <see cref="CotabStartMenu"/> with thirteen entries (K and I in place of Curse's H), Load and I offered only
/// without a current member, and no end-game test in Begin. The routine's decisions are here; its entries' screens are
/// the host's.
/// </summary>
public static partial class CokStartMenu
{
    public const int Count = 13;

    /// <summary>The entries' letters in order, then J (the command-line word compare).</summary>
    public const string Hotkeys = "CDMTKVARLSBIEJ";

    /// <summary>$7EA8 (area +0x550 of $7C00): the training hall's flag; K and Train are offered with it (or the debug
    /// flag DS:7140), and the routine clears it on the way out.</summary>
    public const ushort HallCell = 0x7EA8;

    /// <summary>
    /// The enabled bytes as the routine sets them on each redraw. With a current member (DS:6096/6098): Drop, Modify,
    /// View, Remove, Save, Begin on; K and Train (a copy of K's byte) on when <paramref name="hallOrDebug"/>, else off;
    /// Load and I off. Without one: all of those off, Load and I on. Create, Add and Exit are never written
    /// (<paramref name="previous"/>'s bytes; on at start: the image's bytes are 1, as Curse's).
    /// </summary>
    public static bool[] Enabled(bool hasCurrent, bool hallOrDebug, bool[]? previous = null)
    {
        var e = new bool[Count];
        foreach (var keep in (CokMenuEntry[])[CokMenuEntry.Create, CokMenuEntry.Add, CokMenuEntry.Exit])
            e[(int)keep] = previous?[(int)keep] ?? true;
        e[(int)CokMenuEntry.Drop] = e[(int)CokMenuEntry.Modify] = e[(int)CokMenuEntry.View] = hasCurrent;
        e[(int)CokMenuEntry.Remove] = e[(int)CokMenuEntry.Save] = e[(int)CokMenuEntry.Begin] = hasCurrent;
        e[(int)CokMenuEntry.K] = e[(int)CokMenuEntry.Train] = hasCurrent && hallOrDebug;
        e[(int)CokMenuEntry.Load] = e[(int)CokMenuEntry.I] = !hasCurrent;
        return e;
    }

    /// <summary>B leaves the loop when Begin is on and the party list is not empty or the demo flag DS:4B4B is set: no
    /// $4CFD (end game) test, unlike Curse's.</summary>
    public static bool BeginAllowed(int partyCount, bool demo) => partyCount > 0 || demo;

    /// <summary>Any key other than E clears DS:5885 (saved since); S does too, unlike Curse's set {E, S}.</summary>
    public static bool ClearsSaved(char key) => key != 'E';

    /// <summary>The NPC byte (CoK record +0xE7) is 0x80 or above.</summary>
    public static bool IsNpc(EclCharacter c) => c[CreatureField.Npc] >= 0x80;

    /// <summary>R (<c>tpov_00a4:01b4</c>): a PC is written to the roster (<c>tpov_009e:0bed</c>) and removed
    /// (<c>:3b0a</c>(1, 0)); an NPC goes to Drop (<c>:2668</c>) instead, which asks first.</summary>
    public static bool RemoveDrops(EclCharacter c) => IsNpc(c);

    /// <summary>Drop's notice after both answers are Y (<c>tpov_00a4:2668</c>): "You dump NAME out back." while the
    /// in-play byte +0x189 is 0, else "NAME bids you farewell."; either way the roster file is erased
    /// (<c>tpov_009e:0a80</c>) and the member removed (<c>:3b0a</c>(1, 0)). Any N: "NAME breathes a sigh of relief.".</summary>
    public enum DropNotice { Dump, Farewell, Relief }

    public static DropNotice Drop(EclCharacter c, bool sure) =>
        !sure ? DropNotice.Relief : c[CreatureField.InPlay] == 0 ? DropNotice.Dump : DropNotice.Farewell;

    /// <summary>What Add carries from one pick to the next within one Add (<c>tpov_00a4:37a2</c>'s locals, set before
    /// its loop): an evil member seen, a paladin seen and the last one's name (its Pascal string, up to 40 bytes).
    /// The ranger and PC counts start over at every pick.</summary>
    public sealed class AddState
    {
        public bool Evil, Paladin;
        public byte[] PaladinName = [0];
    }

    /// <summary>
    /// Add's join test (<c>tpov_00a4:37a2</c>), Curse's rules on Krynn's record (NPC byte 0xE7, paladin level 0xFC,
    /// ranger level 0xFD, alignment 0x10A, id byte 0x115), party size $7F3E. With an empty party the pick joins without a
    /// test ($7F3E := 0 first; <paramref name="emptyParty"/> true). Otherwise the walk counts PCs and rangers and stops at
    /// a member with the same name (the whole Pascal string) and id byte (already in: no join); the evil and paladin flags
    /// and the paladin's name stay set from earlier picks (<paramref name="state"/>), so after a stop the refusal can name
    /// a paladin the walk did not reach. A refused pick gets the first message that applies: a paladin (+0xFC at least 1)
    /// with evil seen, a ranger (+0xFD at least 1) with three rangers, an evil pick with a paladin seen (named), else none.
    /// <c>Pcs</c>: the PCs counted (plus the pick when a PC joins); the list ends at 6, or at $7F3E 8.
    /// </summary>
    public static (bool Joins, AddRefusal? Refusal, byte[]? ConflictName, int Pcs) AddTest(IReadOnlyList<EclCharacter> party,
        EclCharacter c, int partySize, AddState state)
    {
        if (party.Count == 0)
            return (true, null, null, 0);
        int pcs = 0, rangers = 0;
        bool matched = false;
        KrynnRecord r = c.Record;
        foreach (var m in party)
        {
            if (SameName(m.Record, c.Record) && m[CreatureField.RandomByte] == r[CreatureField.RandomByte])
            {
                matched = true;
                break;
            }
            if (m[CreatureField.Npc] < 0x80)
                pcs++;
            if ((sbyte)m[CreatureField.Levels + 4] > 0)
                rangers++;
            if (Evil(m.Record))
                state.Evil = true;
            if ((sbyte)m[CreatureField.Levels + 3] > 0)
            {
                state.Paladin = true;
                state.PaladinName = m.Record.AsSpan(0, Math.Min((int)m.Record[0], 40) + 1).ToArray();
            }
        }
        if (!matched)
        {
            bool size = r[CreatureField.Npc] < 0x80 ? pcs < 6 : partySize < 8;
            if (size && (r[CreatureField.Levels + 3] == 0 || !state.Evil) && (r[CreatureField.Levels + 4] == 0 || rangers < 3) && (!Evil(r) || !state.Paladin))
                return (true, null, null, r[CreatureField.Npc] < 0x80 ? pcs + 1 : pcs);
        }
        AddRefusal? why = (sbyte)r[CreatureField.Levels + 3] >= 1 && state.Evil ? AddRefusal.SecondOfKind
            : (sbyte)r[CreatureField.Levels + 4] >= 1 && rangers >= 3 ? AddRefusal.TooMany
            : Evil(r) && state.Paladin ? AddRefusal.Conflict
            : null;
        return (false, why, why == AddRefusal.Conflict ? state.PaladinName : null, pcs);
    }

    private static bool Evil(KrynnRecord r) => ((sbyte)r[CreatureField.Alignment] + 1) % 3 == 0;

    private static bool SameName(byte[] a, byte[] b) => a.AsSpan(0, a[0] + 1).SequenceEqual(b.AsSpan(0, b[0] + 1));

    /// <summary>
    /// The roster list's NPC byte (<c>tpov_009e:0453</c>, the offset DS:0869): files whose byte is 0x80 or above are left
    /// out. The program's table holds 0xF7, the low byte of the jewelry count (PoR's and Curse's NPC offset), so Krynn's
    /// NPCs were listed and characters with 128 jewels or more were not: an original bug, fixed here to the NPC byte 0xE7
    /// (docs/re/original-bugs.md). <paramref name="faithful"/> gives the program's 0xF7.
    /// </summary>
    public static int RosterNpcByte(bool faithful = false, CreatureLayout? layout = null) =>
        faithful ? 0xF7 : (layout ?? CreatureLayout.Cok).Offset(CreatureField.Npc);
}
