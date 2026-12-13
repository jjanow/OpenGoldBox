using GoldBox.Core.Ecl;

namespace GoldBox.Core.Explore;

/// <summary>
/// Pools of Darkness v1.10's menu helpers in <c>tpov_0055</c> (docs/re/pod-explore.md section 12): the '~' line
/// <c>tpov_0055:0e45</c>, the one-line wait menu <c>tpov_0055:0f49</c> and the vertical menu's call
/// <c>tpov_0055:1031</c>. The menus themselves (<c>tpov_0108:00cb</c> the window, <c>:1009</c> the horizontal menu,
/// <c>:1d45</c> the list) are the menus lane's: the callers pass them in. Confirmed under emulation
/// (<c>tools/scripts/pod_menu_helpers_oracle.py</c>).
/// </summary>
public static class PodMenuHelpers
{
    // PoD tpov_0055:0e45 the '~' line (TildeLine)
    // PoD tpov_0055:0f49 the one-line wait menu (Wait)
    // PoD tpov_0055:1031 the vertical menu's call (VerticalCall)

    /// <summary>The hotkey string's size (String[40]).</summary>
    public const int HotkeysMax = 40;

    /// <summary>The prompt <c>tpov_0055:1031</c> passes the list routine in place of its own line (DS:2B8D).</summary>
    public const string VerticalPromptKey = "PodExplore.VerticalMenuSelect";

    /// <summary>
    /// PoD <c>tpov_0055:0e45</c>(var line, var hotkeys, var count): hotkeys := '', count := 0; for i := 1 to the
    /// line's length <b>as it was on entry</b>: a digit or capital (the set CS:0E25: '0'–'9', 'A'–'Z') + 0x20; then a
    /// '~' is deleted (System.Delete(line, i, 1)), the character now at i upper-cased (System.UpCase) and appended to
    /// the hotkeys (kept to 40), count + 1 (a byte, not capped). The loop does not shorten with the deletions, so it
    /// reads past the new end into the old bytes (a '~' there: Delete does nothing, '~' is the hotkey):
    /// <paramref name="line"/> is the whole 256-byte String buffer.
    /// </summary>
    public static (byte[] Hotkeys, byte Count) TildeLine(byte[] line)
    {
        if (line.Length < 256)
            throw new ArgumentException("the 256-byte String buffer", nameof(line));
        var hot = new List<byte>();
        byte count = 0;
        int len = line[0];
        for (int i = 1; i <= len; i++)
        {
            byte c = line[i];
            if (c is >= (byte)'0' and <= (byte)'9' or >= (byte)'A' and <= (byte)'Z')
                line[i] = (byte)(c + 0x20);
            if (line[i] != (byte)'~')
                continue;
            Delete(line, i);
            byte u = line[i];
            if (u is >= (byte)'a' and <= (byte)'z')
                u = (byte)(u - 0x20);
            line[i] = u;
            if (hot.Count < HotkeysMax)
                hot.Add(u);
            count++;
        }
        return ([.. hot], count);
    }

    /// <summary>System.Delete(s, index, 1) on a String buffer: nothing when index is past the length.</summary>
    private static void Delete(byte[] s, int index)
    {
        int len = s[0];
        if (index > len)
            return;
        Array.Copy(s, index + 1, s, index, len - index);
        s[0] = (byte)(len - 1);
    }

    /// <summary>A Pascal string as its 256-byte buffer (the bytes past the length zero).</summary>
    public static byte[] Buffer(string text)
    {
        var b = new byte[256];
        int n = Math.Min(text.Length, 255);
        b[0] = (byte)n;
        for (int i = 0; i < n; i++)
            b[i + 1] = (byte)text[i];
        return b;
    }

    /// <summary>
    /// PoD <c>tpov_0055:0f49</c>(prompt, line, escape, arg): the line copied (String[255]) and put through
    /// <see cref="TildeLine"/>, the window <c>tpov_0108:00cb</c>(count − 1) (<paramref name="window"/>), then the
    /// horizontal menu <c>tpov_0108:1009</c>(prompt, the line, 1, arg) (<paramref name="pick"/>: the answer and DS:AAE6)
    /// until the answer is below count, or Escape (0x1B) when <paramref name="escape"/>. With DS:AAE6 set, the game
    /// mode DS:880C not 3 and the global byte 0x21 = 1, the answer goes to the member keys <c>tpov_00aa:2f7b</c> between
    /// <c>tpov_00ec:0987</c>(0, member) and (1, member) (<paramref name="memberKeys"/>; default
    /// <see cref="PodMemberKeys.Apply"/>) and the menu asks again. Returns the answer, Escape as 0. Callers: PARTYSTR
    /// <c>tpov_0040:1641</c> and JOURNAL <c>tpov_0040:23fd</c> (the line DS:0E34, escape on, arg DS:C584), HMENU
    /// <c>tpov_0040:0fe1</c> (the choices, escape off).
    /// </summary>
    /// <param name="line">The 256-byte line buffer (changed by <see cref="TildeLine"/> as the program's copy is).</param>
    /// <param name="pick">The menu <c>tpov_0108:1009</c> on the processed line: (answer, DS:AAE6).</param>
    public static byte Wait(EclMemory memory, byte[] line, bool escape, Func<byte[], (byte Answer, bool Extended)> pick,
        Action<int>? window = null, Action<byte>? memberKeys = null)
    {
        var (_, count) = TildeLine(line);
        window?.Invoke(count - 1);
        while (true)
        {
            var (r, ext) = pick(line);
            if (ext && memory.GameMode != 3 && memory.PodGlobals.Length > 0x21 && memory.PodGlobals[0x21] == 1)
            {
                if (memberKeys is not null)
                    memberKeys(r);
                else if (memory.Party is { } party)
                    PodMemberKeys.Apply(party, r);
                r = 0xFF;
            }
            if (r < count || (r == 0x1B && escape))
                return r == 0x1B ? (byte)0 : r;
        }
    }

    /// <summary>
    /// PoD <c>tpov_0055:1031</c>(prompt, line, column, row, right, bottom, list, start, var a, var b, var c): the line
    /// copied and put through <see cref="TildeLine"/> (the result unused: dead work), the window
    /// <c>tpov_0108:00cb</c>(1), then the list <c>tpov_0108:1d45</c>(prompt, DS:2B8D "Select", column, row, right,
    /// bottom, list, start, 0, a, b, c); its answer is dropped (the var parameters carry the pick). VMENU
    /// <c>tpov_0040:0e35</c> is the one caller (prompt and line empty, column 1, row DS:9D93 + 1, right 0x26, bottom
    /// 0x16). Returns what the list routine is given after the window.
    /// </summary>
    public static (int Window, string Prompt, string SelectKey, byte Extra) VerticalCall(string prompt) =>
        (1, prompt.Length > 40 ? prompt[..40] : prompt, VerticalPromptKey, 0);
}
