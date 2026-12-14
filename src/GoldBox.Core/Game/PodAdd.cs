using GoldBox.Core.Ecl;

namespace GoldBox.Core.Game;

/// <summary>What PoD's Add <c>tpov_0075:34c0</c> calls (the host draws and asks; the record loads go through
/// <see cref="Load"/>: the SotSB import <see cref="PodSotsbImport"/> for DS:AE83 = 0, PoD's own <c>.pc</c> for 1).</summary>
public interface IPodAddCalls
{
    /// <summary>root:1637(0x16, 0x26, 1, 1): the window cleared.</summary>
    void ClearWindow();

    /// <summary>PoD <c>tpov_0108 @00cb</c>(<paramref name="kind"/>).</summary>
    void Window(int kind);

    /// <summary>PoD <c>tpov_0108 @1009</c> with the prompt DS:1C58 and the words DS:2E1B (Pools, Secret, Exit):
    /// the answer and DS:AAE6 (an extended key).</summary>
    (int Answer, bool Extended) Source();

    /// <summary>PoD <c>tpov_006e @033c</c>: the two lists of <see cref="PodAdd.Scan"/> for DS:AE83 = <paramref name="mode"/>
    /// (empty when the drive check <c>tpov_006e @0450</c> fails or nothing is found).</summary>
    IReadOnlyList<PodAdd.Entry> List(byte mode);

    /// <summary>PoD <c>tpov_0108 @1d45</c> with the prompt DS:1C81 and the word DS:2E44 ("Add"), rows 2..0x16, right 0x26,
    /// on the display names: the answer (0 pick, 1 exit), DS:AAE6, and the picked position (kept between calls).</summary>
    (int Answer, bool Extended, int Index) Pick(IReadOnlyList<string> names, int index);

    /// <summary>PoD <c>tpov_0108 @167d</c>.</summary>
    void Picked();

    /// <summary>PoD <c>tpov_006e @10ba</c>(file, record, 0, 1): the character read from <paramref name="file"/>.</summary>
    EclCharacter Load(string file, byte mode);

    /// <summary>PoD <c>tpov_006e @1ea6</c> (<see cref="PodJoin.Join"/>) and <c>tpov_006e @07ff</c>(1), the icon.</summary>
    void Join(EclCharacter c);

    /// <summary>PoD <c>tpov_00ec @1aac</c>: the bottom-line message CS:34A6 (too many rangers).</summary>
    void TooManyRangers();

    /// <summary>The refused record freed (root:84a4).</summary>
    void Free(EclCharacter c);

    /// <summary>PoD <c>tpov_0108 @2363</c>: the lists freed.</summary>
    void FreeList();
}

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

    /// <summary>The list goes on (PoD <c>tpov_0075:3748</c>–<c>:375f</c>) while the answer is not Exit (1), at most 5
    /// player characters were counted, and the party size global byte 0x1F is at most 7.</summary>
    public static bool Continues(int answer, int pcs, byte partySize) => answer != 1 && pcs <= 5 && partySize <= 7;

    /// <summary>
    /// Add (PoD <c>tpov_0075:34c0</c>): the window, the source menu (Pools: DS:AE83 := 1; Secret: 0; Exit or an
    /// extended Escape: done; any other answer keeps DS:AE83), the list (none: done), then picks until
    /// <see cref="Continues"/> fails: a pick (answer 0) of a name not marked with '*' loads the file, marks its display
    /// name "* " + name (40 characters at most), and joins it (<see cref="Test"/>) or frees it. An extended Escape is
    /// Exit. The player-character count starts unset in the program (a stack local): the engine starts it at 0.
    /// </summary>
    public static void Run(IPodAddCalls calls, EclParty party, byte[] globals, ref byte ae83)
    {
        calls.ClearWindow();
        calls.Window(2);
        var (src, ext) = calls.Source();
        if (ext && src == 0x1B)
            src = 2;
        if (src == 0)
            ae83 = 1;
        else if (src == 1)
            ae83 = 0;
        else if (src == 2)
            return;
        var entries = calls.List(ae83);
        if (entries.Count == 0)
            return;
        var names = entries.Select(e => e.Display).ToList();
        int index = 0, pcs = 0;
        int answer;
        do
        {
            calls.Window(0);
            (answer, bool extended, index) = calls.Pick(names, index);
            if (extended && answer == 0x1B)
                answer = 1;
            if (answer == 0 && !(names[index].Length > 0 && names[index][0] == '*'))
            {
                calls.Picked();
                var c = calls.Load(entries[index].File, ae83);
                var marked = "* " + names[index];
                names[index] = marked.Length > 40 ? marked[..40] : marked;
                if (party.Members.Count == 0)
                {
                    globals[PodJoin.PartySizeGlobal] = 0;
                    pcs = 0;
                    calls.Join(c);
                }
                else
                {
                    var (joins, rangerMessage, counted) = Test(party.Members, c, globals[PodJoin.PartySizeGlobal]);
                    pcs = counted;
                    if (joins)
                        calls.Join(c);
                    else
                    {
                        if (rangerMessage)
                            calls.TooManyRangers();
                        calls.Free(c);
                    }
                }
            }
        }
        while (Continues(answer, pcs, globals[PodJoin.PartySizeGlobal]));
        calls.FreeList();
    }
}
