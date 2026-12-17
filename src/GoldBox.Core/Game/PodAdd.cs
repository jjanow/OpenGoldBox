using GoldBox.Core.Ecl;
using GoldBox.Core.Shell;

namespace GoldBox.Core.Game;

/// <summary>
/// Pools of Darkness's Add, PoD <c>tpov_0075:34c0</c> (docs/re/pod-start-menu.md section 1.3), with its file scan
/// PoD <c>tpov_006e:0000</c> (through <c>tpov_006e:033c</c>, read whole s186 lane C: both lists cleared, the drive check
/// <c>:0450</c> (the "Put … disk in drive" loop on the volume label: a disk swap, rule (b), not copied), then by DS:AE83
/// the scan of DS:92D4 + "*.who" (mode 0) or DS:93D4 + "*.pc" (mode 1) with the mode's DS:09AC / 09AE / 09B2; any other
/// mode lists nothing, so Add ends). Confirmed by <c>tools/scripts/pod_add_oracle.py</c>
/// (<c>PodAddTests</c>); the scan was read from the disassembly (it runs on DOS's FindFirst, not under the oracle).
/// </summary>
public static class PodAdd
{
    public const int Ranger = 0x155, Npc = 0x147;

    /// <summary>One file of the list: the display name (the record's name padded to 15 with spaces) and the file name.</summary>
    public readonly record struct Entry(string Display, string File);

    /// <summary>The scan's per-mode tables (DS:09AC name offset, DS:09AE NPC byte offset, DS:09B2 file size): mode 0
    /// (Secret, <c>*.who</c> in DS:92D4) and 1 (Pools, <c>*.pc</c> in DS:93D4).</summary>
    public static (int NameAt, int NpcAt, int Size, string Pattern) Mode(byte mode) => mode == 0
        ? (0, 0xFF, 0x1B7, "*.who")
        : (0, 0x147, 0x1FE, "*.pc");

    /// <summary>
    /// PoD <c>tpov_006e:0000</c>: for each file of the pattern (directory order) whose size is the mode's, the name
    /// (16 bytes at the name offset, a string[15]) padded to 15 with spaces (DS:099C); the file is listed unless its NPC
    /// byte is above 0x7F or a party member's name, padded the same way, is equal.
    /// </summary>
    public static IReadOnlyList<Entry> Scan(byte mode, IEnumerable<(string File, byte[] Bytes)> files,
        IEnumerable<string> partyNames)
    {
        if (mode > 1)
            return []; // tpov_006e:033c scans only for DS:AE83 0 or 1
        var (nameAt, npcAt, size, _) = Mode(mode);
        var party = partyNames.Select(Pad).ToList();
        var list = new List<Entry>();
        foreach (var (file, bytes) in files)
        {
            if (bytes.Length != size)
                continue;
            int n = bytes[nameAt];
            string name = System.Text.Encoding.Latin1.GetString(bytes, nameAt + 1, Math.Min(n, 15));
            string padded = Pad(name);
            if (bytes[npcAt] > 0x7F || party.Contains(padded))
                continue;
            list.Add(new Entry(padded, file));
        }
        return list;
    }

    /// <summary>A name padded to 15 with spaces (the scan's <c>Copy(DS:099C, 1, 15 − Length)</c>).</summary>
    public static string Pad(string name) => name.Length >= 15 ? name : name + new string(' ', 15 - name.Length);

    /// <summary>
    /// The join test (PoD <c>tpov_0075:362a</c>–<c>:3714</c>): the party walked up to a member with the same name
    /// (the run-time library's string compare), counting the player characters (0x147 below 0x80) and the rangers
    /// (0x155 above 0) before it. With no such member, the record joins when it is a player character and fewer than 6
    /// were counted, or an NPC with the party size global byte 0x1F below 8, and is not a ranger with 3 rangers counted
    /// already. Otherwise it is freed, with the message CS:34A6 when it is a ranger and more than 2 were counted.
    /// An empty party sets the global byte 0x1F to 0 and always joins.
    /// </summary>
    public static (bool Joins, bool RangerMessage, int Pcs) Test(IReadOnlyList<EclCharacter> party, EclCharacter c,
        byte partySize)
    {
        if (party.Count == 0)
            return (true, false, 0);
        int pcs = 0, rangers = 0;
        bool same = false;
        foreach (var m in party)
        {
            if (SameName(m, c))
            {
                same = true;
                break;
            }
            if (m[Npc] < 0x80)
                pcs++;
            if (m[Ranger] > 0)
                rangers++;
        }
        bool room = c[Npc] < 0x80 ? pcs < 6 : partySize < 8;
        bool joins = !same && room && (c[Ranger] == 0 || rangers < 3);
        return (joins, !joins && c[Ranger] > 0 && rangers > 2, joins && c[Npc] < 0x80 ? pcs + 1 : pcs);
    }

    private static bool SameName(EclCharacter a, EclCharacter b)
    {
        int n = a.Record[0];
        if (n != b.Record[0])
            return false;
        return a.Record.AsSpan(1, n).SequenceEqual(b.Record.AsSpan(1, n));
    }

    /// <summary>The list goes on (PoD <c>tpov_0075:3748</c>–<c>:375f</c>) while at most 5 player characters were counted
    /// and the party size global byte 0x1F is at most 7.</summary>
    public static bool Continues(int pcs, byte partySize) => pcs <= 5 && partySize <= 7;

    /// <summary>
    /// A loaded pick in Add (PoD <c>tpov_0075:34c0</c>): with no party the party size := 0 and the join; else the join when
    /// <see cref="Test"/> passes (<see cref="PodJoin.Join"/>, the icon slot with it), or the refusal, with the message
    /// CS:34A6 (<paramref name="tooManyRangers"/>) for a fourth ranger. The loop round it is the shell's
    /// (<see cref="ShellAdd"/>).
    /// </summary>
    public static AddOutcome Join(EclParty party, EclCharacter c, Span<byte> globals, Action<EclCharacter>? classRecalc,
        string tooManyRangers)
    {
        if (party.Members.Count == 0)
            globals[PodJoin.PartySizeGlobal] = 0;
        var (joins, rangers, pcs) = Test(party.Members, c, globals[PodJoin.PartySizeGlobal]);
        if (joins)
            PodJoin.Join(party, c, globals, classRecalc);
        return new AddOutcome(joins, rangers ? tooManyRangers : null, !Continues(pcs, globals[PodJoin.PartySizeGlobal]));
    }
}
